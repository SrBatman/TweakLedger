using System;
using System.Collections.Generic;
using System.Threading;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>Lo que una tarea en segundo plano puede decirle a la interfaz.</summary>
    internal sealed class TaskCtx
    {
        private readonly MainForm app;
        public volatile bool StopRequested;
        public bool Stoppable;
        public Exception Error;

        internal TaskCtx(MainForm app) { this.app = app; }

        /// <summary>Texto y avance de la barra de actividad. total &lt;= 0 = duración desconocida.</summary>
        public void Report(string text, int step, int total)
        {
            bool stop = Stoppable;
            app.PostUi(() => app.ShowProgress(text, step, total, stop));
        }

        public void Post(Action a) { app.PostUi(a); }
    }

    public sealed partial class MainForm
    {
        private TaskCtx currentTask;

        /// <summary>True mientras corre una tarea exclusiva (aplicar, revertir, limpiar, quitar apps, Office, Game Boost).</summary>
        internal bool Busy;

        private void SetBusy(bool on)
        {
            Busy = on;
            foreach (Page p in pages)
            {
                try { p.BusyChanged(); }
                catch (Exception ex) { Ui.Warn("ocupado " + p.Key, ex); }
            }
        }

        /// <summary>
        /// Tarea exclusiva que cambia el sistema. Solo una a la vez; su progreso y su resultado viven en la barra
        /// de actividad. En modo captura no arranca nunca: las capturas no pueden tocar el equipo.
        /// </summary>
        internal bool RunTask(string firstText, Action<TaskCtx> work, Action<TaskCtx> done)
        {
            if (Ui.Static || Busy) return false;
            TaskCtx ctx = new TaskCtx(this);
            currentTask = ctx;
            SetBusy(true);
            activity.Progress(firstText, 0, 0, null, null);
            Thread th = new Thread(() =>
            {
                try { work(ctx); }
                catch (Exception ex)
                {
                    ctx.Error = ex;
                    Logger.Error("Tarea '{0}': {1}", firstText, ex.ToString());
                }
                PostUi(() =>
                {
                    currentTask = null;
                    BusyId = null;
                    Ui.ReadMotion();    // la tarea pudo cambiar las animaciones de Windows
                    SetBusy(false);
                    try { done(ctx); }
                    catch (Exception ex) { Logger.Error("Fin de tarea '{0}': {1}", firstText, ex.ToString()); }
                    NotifyData();
                });
            });
            th.IsBackground = true;
            th.Start();
            return true;
        }

        /// <summary>Lectura en segundo plano (listas, tamaños, análisis). No bloquea nada y puede coincidir con otras.</summary>
        internal void RunRead(string what, Action work, Action<Exception> done)
        {
            Thread th = new Thread(() =>
            {
                Exception error = null;
                try { work(); }
                catch (Exception ex)
                {
                    error = ex;
                    Logger.Error("Lectura '{0}': {1}", what, ex.ToString());
                }
                PostUi(() => done(error));
            });
            th.IsBackground = true;
            th.Start();
        }

        internal void ShowProgress(string text, int step, int total, bool stoppable)
        {
            if (!Busy) return;
            bool stopping = currentTask != null && currentTask.StopRequested;
            activity.Progress(stopping ? "Deteniendo después de este paso…" : text, step, total, stoppable && !stopping ? "stop" : null, "Detener");
        }

        /// <summary>Resultado de una tarea en la barra de actividad (ux-spec 8.4).</summary>
        internal void ShowResult(Tone tone, string text, bool details, bool restart)
        {
            if (restart) activity.Result(tone, text, "restart", "Reiniciar ahora", "later", "Más tarde", false);
            else if (details) activity.Result(tone, text, "details", "Ver detalles", null, null, false);
            else activity.Result(tone, text, null, null, null, null, tone == Tone.Success);
        }

        internal void HideActivity() { activity.Dismiss(); }

        private void OnActivityAction(string key)
        {
            try
            {
                if (key == "stop")
                {
                    if (currentTask != null) currentTask.StopRequested = true;
                    activity.Progress("Deteniendo después de este paso…", 0, 0, null, null);
                }
                else if (key == "restart") AskRestart();
                else if (key == "later") activity.Dismiss();
                else if (key == "details") ShowDetails();
            }
            catch (Exception ex) { Ui.Warn("acción de la barra", ex); }
        }

        // ------------------------------------------------------------------ detalles del último resultado (D12)

        private string detailsTitle = "";
        private readonly List<string[]> details = new List<string[]>();   // { nivel (ok|warn|error|info), título, motivo }

        internal void SetDetails(string title, List<string[]> lines)
        {
            detailsTitle = title;
            details.Clear();
            if (lines != null) details.AddRange(lines);
        }

        internal void ShowDetails()
        {
            DialogSpec d = new DialogSpec();
            d.Kind = DialogKind.Info;
            d.Title = detailsTitle;
            d.Cancel = "Cerrar";
            d.Items = new List<Row>();
            System.Text.StringBuilder sb = new System.Text.StringBuilder(Lang.T(detailsTitle));
            sb.AppendLine();
            foreach (string[] l in details)
            {
                Row r = Row.Item(null, l[1], string.IsNullOrEmpty(l[2]) ? " " : l[2]);
                r.Lead = Lead.Glyph;
                r.Glyph = l[0] == "ok" ? Tk.IcSuccess : (l[0] == "warn" ? Tk.IcWarning : (l[0] == "error" ? Tk.IcError : Tk.IcInfo));
                r.GlyphTone = l[0] == "ok" ? Tone.Success : (l[0] == "warn" ? Tone.Warning : (l[0] == "error" ? Tone.Danger : Tone.Info));
                r.Static = true;
                d.Items.Add(r);
                sb.AppendLine(Lang.Say("{0}: {1}", l[1], l[2]));
            }
            string text = sb.ToString();
            d.Extras.Add(new DialogExtra("Copiar detalles", () => CopyText(text), false));
            d.Extras.Add(new DialogExtra("Abrir registro", () => { Navigate(Historial.Key); Historial.ShowLog(); }, true));
            Ask(d);
        }

        // ------------------------------------------------------------------ reinicio (ux-spec 8.6)

        internal bool RestartPending;
        internal readonly HashSet<string> RebootIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private void LoadRestartState()
        {
            try
            {
                UserSettings s = UserSettings.Current;
                string at = s.GetUi("restartPendingAt", null);
                DateTime t;
                if (at == null || !Copy.TryParseStamp(at, out t)) return;
                if (SystemState.LastBootTime() > t)
                {
                    // Windows ya se reinició después del cambio: el aviso se limpia solo.
                    Persist("restartPendingAt", null);
                    Persist("rebootIds", null);
                    return;
                }
                RestartPending = true;
                foreach (string id in s.GetUi("rebootIds", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) RebootIds.Add(id);
            }
            catch (Exception ex) { Ui.Warn("estado de reinicio", ex); }
        }

        internal void MarkRestartNeeded(IEnumerable<string> ids)
        {
            foreach (string id in ids) RebootIds.Add(id);
            RestartPending = true;
            Persist("restartPendingAt", Copy.Stamp(DateTime.Now));
            Persist("rebootIds", string.Join(",", new List<string>(RebootIds).ToArray()));
            sidebar.RestartPending = true;
            UpdateBanners();
        }

        /// <summary>D8. TweakLedger nunca reinicia por su cuenta: solo tras esta confirmación.</summary>
        internal void AskRestart()
        {
            if (Ui.Static) return;
            DialogSpec d = new DialogSpec();
            d.Kind = DialogKind.Danger;
            d.Title = "Reiniciar Windows";
            d.Body = "Guarda tu trabajo antes de continuar. Se cerrarán todas las apps.";
            d.Action = "Reiniciar ahora";
            if (!Ask(d).Confirmed) return;
            try
            {
                Logger.Info("Reinicio de Windows solicitado por el usuario");
                Shell.Start(Shell.Sys("shutdown.exe"), "/r /t 5 /c \"" + Lang.T("TweakLedger: reinicio para completar los cambios") + "\"");
            }
            catch (Exception ex)
            {
                Logger.Error("No se pudo reiniciar: {0}", ex.Message);
                ShowResult(Tone.Danger, "No se pudo reiniciar Windows. Reinícialo desde el menú Inicio.", false, false);
            }
        }

        /// <summary>Guarda un dato propio de la interfaz. En modo captura no se escribe nada.</summary>
        internal void Persist(string key, string value)
        {
            if (Ui.Static) return;
            try { UserSettings.Current.SetUi(key, value); }
            catch (Exception ex) { Ui.Warn("guardar " + key, ex); }
        }

        internal string Recall(string key, string fallback)
        {
            try { return UserSettings.Current.GetUi(key, fallback); }
            catch { return fallback; }
        }

        private void Relaunch()
        {
            if (Ui.Static) return;
            if (!SystemState.RelaunchElevated()) return;
            exiting = true;     // salir de verdad: con Game Boost automático, cerrar la ventana solo la ocultaría junto al reloj
            try { Close(); }
            finally { exiting = false; }
        }
    }
}
