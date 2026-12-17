using System;
using System.Collections.Generic;
using System.Windows.Forms;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Desinstalar un juego desde su tarjeta (menú de los tres puntos de la página Juegos). TweakLedger no borra nada del
    /// juego: tras pedir confirmación abre, sin permisos de administrador, el desinstalador que el propio juego o su
    /// lanzador registraron en Windows (o la ventana de Steam), y es ese programa el que desinstala. Antes ofrece revertir
    /// lo que TweakLedger cambió para ese juego; después vigila que el juego desaparezca del disco para quitar la tarjeta.
    /// Si no hay desinstalador que abrir, explica los pasos y lleva al sitio donde se hace.
    /// </summary>
    public sealed partial class MainForm
    {
        /// <summary>Un juego cuya desinstalación se pidió: se mira su carpeta hasta que desaparezca o pase el plazo.</summary>
        private sealed class UninstallWatch
        {
            public GameDef Def;
            public DateTime Until;
            /// <summary>El programa del juego cuando se pidió desinstalar: mientras siga en el disco, el juego sigue instalado.</summary>
            public string Exe;
            /// <summary>Comprobaciones seguidas en las que el juego ya no apareció.</summary>
            public int Misses;
        }

        private const int UninstallPollMs = 4000;
        private const int UninstallWatchMinutes = 30;
        /// <summary>Veces seguidas que el juego tiene que faltar para darlo por desinstalado: una sola puede ser una lectura
        /// fallida (un lanzador que tenía abierto su archivo de bibliotecas, por ejemplo).</summary>
        private const int UninstallMisses = 2;
        private readonly List<UninstallWatch> uninstalls = new List<UninstallWatch>();
        private Timer uninstallTimer;
        private bool uninstallChecking;

        /// <summary>¿Está abierto alguno de los programas del juego?</summary>
        internal static bool GameRunning(GameDef d)
        {
            foreach (string exe in d.Exes)
            {
                try { if (Catalog.IsRunning(exe)) return true; }
                catch { /* sin permiso para listar procesos: se da por cerrado */ }
            }
            return false;
        }

        /// <summary>Ajustes de un juego que TweakLedger activó y todavía puede deshacer.</summary>
        private List<Tweak> OursOf(string gameKey)
        {
            List<Tweak> l = new List<Tweak>();
            foreach (Tweak t in Tweaks) if (t.Game == gameKey && Backed.Contains(t.Id)) l.Add(t);
            return l;
        }

        /// <summary>"Desinstalar…" del menú de una tarjeta. En modo captura no hace nada.</summary>
        internal void UninstallGame(GameInfo g)
        {
            if (Ui.Static || g == null) return;
            if (Busy || Analyzing) { ToastMsg(Copy.BusyTip); return; }
            GameDef def = g.Def;
            UninstallPlan plan;
            try { plan = GameUninstall.Plan(g, Env != null ? Env.Library : null); }
            catch (Exception ex)
            {
                Logger.Error("Desinstalar {0}: {1}", def.Name, ex.ToString());
                ShowResult(Tone.Warning, "No se pudo consultar cómo se desinstala " + def.Name + ".", false, false);
                return;
            }
            if (plan.Direct && GameRunning(def))
            {
                DialogSpec open = new DialogSpec();
                open.Kind = DialogKind.Info;
                open.Title = def.Name + " está abierto";
                open.Body = "Ciérralo y vuelve a elegir Desinstalar.";
                open.Cancel = "Entendido";
                Ask(open);
                return;
            }
            List<Tweak> ours = OursOf(def.Key);
            DialogSpec d = BuildUninstallDialog(g, plan, ours.Count);
            DialogAnswer ans = Ask(d);
            if (!ans.Confirmed) return;
            if (d.CheckText != null && ans.Checked && ours.Count > 0) RevertThenUninstall(g, plan, ours);
            else StartUninstall(g, plan);
        }

        /// <summary>
        /// El diálogo previo a desinstalar. Con desinstalador: es la confirmación; dice qué se va a abrir, que es ese programa
        /// el que borra y que puede no volver a preguntar. Sin él: el motivo, los pasos y un botón que lleva al sitio donde se hace.
        /// </summary>
        /// <param name="ours">Cuántos cambios de TweakLedger para este juego se pueden revertir antes.</param>
        internal DialogSpec BuildUninstallDialog(GameInfo g, UninstallPlan plan, int ours)
        {
            GameDef def = g.Def;
            DialogSpec d = new DialogSpec();
            d.Title = "Desinstalar " + def.Name;
            if (plan.Direct)
            {
                bool steam = plan.Via == "Steam";
                d.Kind = DialogKind.Danger;
                // No se promete una segunda confirmación: Windows pregunta antes de abrir un desinstalador desde «Aplicaciones
                // instaladas», y por eso algunos no vuelven a preguntar. Aquí esa pregunta es este diálogo.
                d.Body = (steam
                    ? "Se abrirá Steam con su ventana para desinstalar " + def.Name + ", y será Steam quien borre el juego."
                    : "Se abrirá " + plan.Via + ", el mismo que abre «Aplicaciones instaladas» de Windows, y será él quien borre el juego.")
                    + " Lo habitual es que pida confirmación antes de empezar, pero no todos lo hacen: continúa solo si quieres desinstalar " + def.Name + "."
                    + " TweakLedger no borra ningún archivo del juego.";
                d.Action = steam ? "Abrir Steam" : "Abrir desinstalador";
                d.CanAct = () => !GameRunning(def);     // si el juego se abre con el diálogo delante, el botón se desactiva
            }
            else
            {
                d.Kind = DialogKind.Standard;
                System.Text.StringBuilder body = new System.Text.StringBuilder(plan.Why);
                if (plan.Steps.Length > 0) body.Append("\n");
                for (int i = 0; i < plan.Steps.Length; i++) body.Append("\n").Append(i + 1).Append(". ").Append(plan.Steps[i]);
                d.Body = body.ToString();
                d.Action = plan.OpenText;
                if (d.Action == null) d.Cancel = "Cerrar";
            }
            if (def.UninstallNote.Length > 0) d.Note(def.UninstallNote);
            if (ours > 0 && CanChange)
            {
                d.CheckText = Copy.N(ours, "Revertir antes el cambio que TweakLedger hizo para este juego", "Revertir antes los {0} cambios que TweakLedger hizo para este juego");
                d.CheckHelper = "Si lo dejas sin marcar, podrás revertirlos después desde Historial.";
                d.CheckValue = true;
            }
            else if (ours > 0)
            {
                d.Note(Copy.N(ours, "TweakLedger hizo {0} cambio para este juego.", "TweakLedger hizo {0} cambios para este juego.") +
                       " Para revertirlos, abre TweakLedger como administrador y ve a Historial.");
            }
            return d;
        }

        /// <summary>Revierte lo que TweakLedger cambió para el juego y, solo si todo volvió a su sitio, abre el desinstalador.</summary>
        private void RevertThenUninstall(GameInfo g, UninstallPlan plan, List<Tweak> ours)
        {
            List<Step> steps = new List<Step>();
            foreach (Tweak t in ours)
            {
                Staged.Remove(t.Id);
                steps.Add(MakeStep(t, true));
            }
            RunSteps(steps, false, true, ok =>
            {
                if (ok) { StartUninstall(g, plan); return; }
                // Lo que falló queda en los detalles del resultado. No se abre el desinstalador con cambios a medio revertir.
                ShowResult(Tone.Warning, "No se abrió el desinstalador de " + g.Def.Name + ": antes hay que revertir sus cambios.", true, false);
            });
        }

        /// <summary>Abre el desinstalador (o el sitio donde se desinstala) con los permisos normales del usuario y empieza a vigilar.</summary>
        private void StartUninstall(GameInfo g, UninstallPlan plan)
        {
            if (Ui.Static) return;
            GameDef def = g.Def;
            string file = plan.Direct ? plan.File : plan.OpenTarget, args = plan.Direct ? plan.Args : "";
            if (string.IsNullOrEmpty(file)) return;
            // El juego pudo abrirse después de la primera comprobación, mientras se revertían sus cambios.
            if (plan.Direct && GameRunning(def))
            {
                ShowResult(Tone.Warning, def.Name + " está abierto: ciérralo y vuelve a elegir Desinstalar.", false, false);
                return;
            }
            string what = plan.Direct ? plan.Via : (plan.Via == "Windows" ? "Aplicaciones de Windows" : plan.Via);
            Logger.Info("Desinstalar {0}: se abre {1} {2}", def.Name, file, args);
            string error = null;
            RunRead("abrir " + what, () => { error = Unelevated.Start(file, args, null); }, ex =>
            {
                if (ex != null) error = ex.Message;
                if (error != null)
                {
                    Logger.Warn("Desinstalar {0}: no se pudo abrir {1}: {2}", def.Name, file, error);
                    string title = "No se pudo abrir " + what + ".";
                    List<string[]> lines = new List<string[]>();
                    lines.Add(new[] { "error", Up(what), Copy.Reason(error) });
                    lines.Add(new[] { "info", "Qué puedes hacer", "Desinstala " + def.Name + " desde Configuración de Windows > Aplicaciones, o desde el lanzador con el que lo instalaste." });
                    SetDetails(title, lines);
                    ShowResult(Tone.Warning, title, true, false);
                    return;
                }
                ToastMsg("Se abrió " + what + ". Sigue ahí los pasos para desinstalar " + def.Name + ".");
                // Solo se vigila una carpeta que existe: sin ella, la primera comprobación ya daría el juego por desinstalado.
                if (g.InstallDir != null) WatchUninstall(def, g.ExePath);
            });
        }

        private static string Up(string s)
        {
            return string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);
        }

        // ------------------------------------------------------------------ vigilar que el juego desaparezca

        private void WatchUninstall(GameDef def, string exe)
        {
            foreach (UninstallWatch w in uninstalls)
            {
                if (w.Def != def) continue;
                w.Until = DateTime.UtcNow.AddMinutes(UninstallWatchMinutes);
                w.Exe = exe;
                w.Misses = 0;
                return;
            }
            UninstallWatch add = new UninstallWatch();
            add.Def = def;
            add.Exe = exe;
            add.Until = DateTime.UtcNow.AddMinutes(UninstallWatchMinutes);
            uninstalls.Add(add);
            if (uninstallTimer != null) return;
            uninstallTimer = new Timer();
            uninstallTimer.Interval = UninstallPollMs;
            uninstallTimer.Tick += (s, e) => UninstallTick();
            uninstallTimer.Start();
        }

        private void UninstallTick()
        {
            try
            {
                DateTime now = DateTime.UtcNow;
                uninstalls.RemoveAll(w => now > w.Until);
                if (uninstalls.Count == 0) { StopUninstallWatch(); return; }
                if (uninstallChecking || Busy || Analyzing) return;     // se mira en la próxima vuelta
                // Copia de lo que se mira: la lista de vigilancia solo se toca en el hilo de la interfaz.
                List<UninstallWatch> watched = new List<UninstallWatch>(uninstalls);
                List<string> exes = new List<string>();
                foreach (UninstallWatch w in watched) exes.Add(w.Exe);
                List<UninstallWatch> missing = new List<UninstallWatch>();
                uninstallChecking = true;
                RunRead("comprobar desinstalaciones", () =>
                {
                    GameLibrary lib = GameLibrary.Detect();
                    for (int i = 0; i < watched.Count; i++)
                    {
                        // Con su programa todavía en el disco el juego sigue instalado, diga lo que diga la búsqueda.
                        if (exes[i] != null && System.IO.File.Exists(exes[i])) continue;
                        if (GameProfiles.Locate(watched[i].Def, lib).InstallDir == null) missing.Add(watched[i]);
                    }
                }, error =>
                {
                    uninstallChecking = false;
                    if (error != null) return;
                    List<GameDef> gone = new List<GameDef>();
                    foreach (UninstallWatch w in watched)
                    {
                        if (!missing.Contains(w)) { w.Misses = 0; continue; }
                        w.Misses++;
                        if (w.Misses >= UninstallMisses && uninstalls.Contains(w)) gone.Add(w.Def);
                    }
                    if (gone.Count == 0) return;
                    foreach (GameDef d in gone)
                    {
                        uninstalls.RemoveAll(w => w.Def == d);
                        // El archivo de ajustes suele quedarse en el disco: sin esta nota bastaría para seguir dando el juego por instalado.
                        GameLibrary.RememberGone(d.Key, true);
                        Logger.Info("{0} ya no está instalado", d.Name);
                    }
                    if (uninstalls.Count == 0) StopUninstallWatch();
                    ToastMsg(gone.Count == 1 ? gone[0].Name + " se desinstaló" : gone.Count + " juegos se desinstalaron");
                    StartAnalysis();
                });
            }
            catch (Exception ex) { Ui.Warn("vigilar desinstalación", ex); }
        }

        private void StopUninstallWatch()
        {
            try
            {
                if (uninstallTimer != null)
                {
                    uninstallTimer.Stop();
                    uninstallTimer.Dispose();
                    uninstallTimer = null;
                }
            }
            catch (Exception ex) { Ui.Warn("vigilar desinstalación", ex); }
            uninstalls.Clear();
        }
    }
}
