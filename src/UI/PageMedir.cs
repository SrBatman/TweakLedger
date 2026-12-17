using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Medir: los FPS reales del juego antes y después de cambiar algo. Cada medición se guarda y se compara con la de
    /// referencia de ese mismo juego, para que "va mejor" sea un dato y no una sensación.
    /// </summary>
    internal sealed class PageMedir : Page
    {
        private static readonly string[] Durations = { "30 s", "60 s", "120 s" };
        private static readonly int[] DurationSeconds = { 30, 60, 120 };
        private static readonly bool[] NoAction = { false, false, false };
        private static readonly CultureInfo Es = new CultureInfo("es-ES");
        private const int Countdown = 10;

        private int duration = 1;
        private List<FrameRun> sample;      // solo para las capturas de pantalla

        public PageMedir(MainForm app)
            : base(app, "medir", "Medir", "Comprueba con datos si un cambio mejora tu juego", Tk.IcMeasure)
        {
            int saved;
            if (int.TryParse(app.Recall("medir-duracion", "1"), out saved) && saved >= 0 && saved < Durations.Length) duration = saved;
            List.ButtonClicked += r => { if (r.Id == "run") Start(); };
            List.SegChanged += r =>
            {
                if (r.Id != "dur") return;
                duration = r.Seg;
                App.Persist("medir-duracion", duration.ToString(CultureInfo.InvariantCulture));
                Rebuild();
            };
            List.Expanding += FillDetail;
            List.Action += OnAction;
        }

        public override void Shown() { Rebuild(); }
        public override void DataChanged() { if (Visible) Rebuild(); }

        public override void BusyChanged()
        {
            base.BusyChanged();
            if (Visible) Rebuild();
        }

        /// <summary>Para las capturas: muestra tres mediciones de ejemplo y despliega la más reciente.</summary>
        internal void ShowSampleForShot()
        {
            sample = new List<FrameRun>();
            sample.Add(Example("2026-11-20 21:40", 187.3, 121.6, 84.2, 14.8, 24));
            sample.Add(Example("2026-11-20 21:05", 171.9, 104.3, 66.0, 21.3, 12));
            sample.Add(Example("2026-11-19 22:10", 163.4, 96.8, 61.5, 27.9, 3));
            sample[2].Reference = true;
            List.ExpandedId = "m-0";
            Rebuild();
        }

        internal void HideSampleForShot()
        {
            sample = null;
            List.ExpandedId = null;
            Rebuild();
        }

        private static FrameRun Example(string when, double avg, double low1, double low01, double maxMs, int tweaks)
        {
            FrameRun r = new FrameRun();
            r.When = when; r.Process = "FortniteClient-Win64-Shipping"; r.Seconds = 60; r.Frames = (int)(avg * 60);
            r.Avg = avg; r.Low1 = low1; r.Low01 = low01; r.MaxMs = maxMs; r.ActiveTweaks = tweaks; r.Foreground = true;
            return r;
        }

        private List<FrameRun> Runs() { return sample ?? FrameMeter.Runs(); }

        /// <summary>Nombre del juego para mostrar: el conocido, o el del proceso sin la coletilla de Unreal Engine.</summary>
        private static string Game(string process)
        {
            string p = process ?? "";
            if (p.StartsWith("FortniteClient", StringComparison.OrdinalIgnoreCase)) return "Fortnite";
            if (p.StartsWith("VALORANT", StringComparison.OrdinalIgnoreCase)) return "Valorant";
            if (string.Equals(p, "cs2", StringComparison.OrdinalIgnoreCase)) return "Counter-Strike 2";
            foreach (string tail in new[] { "-Win64-Shipping", "-WinGDK-Shipping" })
                if (p.EndsWith(tail, StringComparison.OrdinalIgnoreCase)) return p.Substring(0, p.Length - tail.Length);
            return p;
        }

        private static string Fps(double v) { return v.ToString(v >= 100 ? "0" : "0.0", Es); }

        private static string Signed(double percent)
        {
            double r = Math.Round(percent);
            if (r == 0) return "igual";
            return (r > 0 ? "+" : "-") + Math.Abs(r).ToString("0", Es) + " %";
        }

        private static string Versus(double now, double before)
        {
            return before > 0 ? "  (" + Signed(FrameMeter.Percent(now, before)) + ")" : "";
        }

        private static string WhenText(string when)
        {
            DateTime d;
            if (DateTime.TryParseExact(when, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d.ToString("d MMM, HH:mm", Es);
            return when ?? "";
        }

        private void Rebuild()
        {
            List<Row> rows = new List<Row>();
            rows.Add(Row.Section("Nueva medición", null));
            Row run = Row.Item("run", "Medir el juego",
                "Pulsa Medir y cambia al juego. Suena un aviso al empezar, a los " + Countdown + " segundos, y otro al terminar.");
            run.Expandable = true;
            run.Trail = Trail.Button;
            run.Button = "Medir";
            run.ButtonKind = BtnKind.Primary;
            run.Disabled = !App.CanChange || App.Busy;
            rows.Add(run);

            Row dur = Row.Item("dur", "Duración", "Más tiempo da un resultado más fiable. Mide siempre la misma escena.");
            dur.Trail = Trail.Segmented;
            dur.Segs = Durations;
            dur.SegAction = NoAction;
            dur.Seg = duration;
            dur.Disabled = App.Busy;
            rows.Add(dur);

            List<FrameRun> runs = Runs();
            rows.Add(Row.Section("Mediciones", runs.Count > 0 ? runs.Count.ToString(CultureInfo.InvariantCulture) : null));
            if (runs.Count == 0)
                rows.Add(Row.EmptyState(Tk.IcMeasure, "Aún no hay mediciones. Haz una antes de cambiar nada y otra después.", null, false));
            for (int i = 0; i < runs.Count; i++) rows.Add(RunRow(runs[i], runs, i));
            rows.Add(Row.Foot("FPS de media: fotogramas entre tiempo. Mínimos del 1% y del 0,1%: FPS medios del 1% y del 0,1% de fotogramas más lentos, " +
                              "que son los que se notan como tirones. Una diferencia de menos del 3% entra en la variación normal entre dos partidas."));
            List.SetRows(rows);
        }

        private Row RunRow(FrameRun run, List<FrameRun> all, int index)
        {
            Row r = Row.Item("m-" + index.ToString(CultureInfo.InvariantCulture), Game(run.Process) + " · " + WhenText(run.When),
                Fps(run.Avg) + " FPS de media · mínimos del 1%: " + Fps(run.Low1) + " · del 0,1%: " + Fps(run.Low01));
            r.Data = run;
            r.Expandable = true;
            FrameRun reference = FrameMeter.ReferenceFor(run, all);
            if (run.Reference) { r.Note = "Referencia"; r.NoteTone = Tone.Accent; }
            else if (reference != null)
            {
                double d = FrameMeter.Percent(run.Avg, reference.Avg);
                r.Note = Signed(d) + (Math.Round(d) == 0 ? " que la referencia" : " de media");
                r.NoteTone = d >= 3 ? Tone.Success : (d <= -3 ? Tone.Warning : Tone.Neutral);
            }
            return r;
        }

        private void FillDetail(Row r)
        {
            List<Detail> d = new List<Detail>();
            FrameRun run = r.Data as FrameRun;
            if (r.Id == "run")
            {
                d.Add(Detail.Heading("Cómo se mide"));
                d.Add(Detail.Para("TweakLedger escucha en Windows cada fotograma que presenta el juego y calcula el tiempo entre uno y el siguiente. Es el mismo método " +
                                  "que usan PresentMon y CapFrameX. No toca el juego ni le inyecta nada."));
                d.Add(Detail.Heading("Para que la comparación valga"));
                d.Add(Detail.Step(1, "Abre el juego y ve a una escena que puedas repetir: una repetición, un mapa de práctica o el campo de tiro."));
                d.Add(Detail.Step(2, "Pulsa Medir, cambia al juego antes del primer aviso y juega igual que siempre hasta el segundo."));
                d.Add(Detail.Step(3, "Cambia una sola cosa (un ajuste, una opción de la BIOS, un driver) y repite la misma escena."));
                d.Add(Detail.Para("Funciona con juegos DirectX 9, 10, 11 y 12. Los que usan Vulkan u OpenGL sin pasar por DirectX todavía no se pueden medir."));
            }
            else if (run != null)
            {
                FrameRun reference = FrameMeter.ReferenceFor(run, Runs());
                d.Add(Detail.KeyValue("Proceso", run.Process + (run.Foreground ? "" : " (no estaba en primer plano)")));
                d.Add(Detail.KeyValue("Duración", run.Seconds.ToString(CultureInfo.InvariantCulture) + " s · " + run.Frames.ToString("N0", Es) + " fotogramas"));
                d.Add(Detail.KeyValue("Media", Fps(run.Avg) + Versus(run.Avg, reference != null ? reference.Avg : 0)));
                d.Add(Detail.KeyValue("Mín. 1 %", Fps(run.Low1) + Versus(run.Low1, reference != null ? reference.Low1 : 0)));
                d.Add(Detail.KeyValue("Mín. 0,1 %", Fps(run.Low01) + Versus(run.Low01, reference != null ? reference.Low01 : 0)));
                d.Add(Detail.KeyValue("Más lento", run.MaxMs.ToString("0.0", Es) + " ms"));
                if (run.Pauses > 0)
                    d.Add(Detail.KeyValue("Pausas", Copy.N(run.Pauses, "{0} hueco de más de 2 s que no se contó", "{0} huecos de más de 2 s que no se contaron")));
                d.Add(Detail.KeyValue("Ajustes", Copy.N(run.ActiveTweaks, "{0} activo al medir", "{0} activos al medir")));
                if (reference != null)
                    d.Add(Detail.Para("Comparada con la medición del " + WhenText(reference.When) + (reference.Reference ? ", tu referencia." : ", la más antigua de este juego.")));
                if (sample == null)
                {
                    r.Links = new List<RowAction>();
                    r.Links.Add(run.Reference ? new RowAction("unref", "Quitar como referencia") : new RowAction("ref", "Usar como referencia"));
                    r.Links.Add(new RowAction("del", "Borrar"));
                }
            }
            r.Details = d;
        }

        private void OnAction(Row r, string id)
        {
            FrameRun run = r.Data as FrameRun;
            if (run == null || Ui.Static) return;
            if (id == "ref")
            {
                FrameMeter.SetReference(run, true);
                App.ToastMsg("Las mediciones de " + Game(run.Process) + " se comparan ahora con esta");
            }
            else if (id == "unref") FrameMeter.SetReference(run, false);
            else if (id == "del")
            {
                int index = FrameMeter.Remove(run);
                List.ExpandedId = null;
                if (index >= 0) App.ToastMsg("Medición borrada", "Deshacer", () => { FrameMeter.InsertAt(index, run); Rebuild(); });
            }
            Rebuild();
        }

        private static void Beep()
        {
            try { System.Media.SystemSounds.Asterisk.Play(); }
            catch { }
        }

        /// <summary>Cuenta atrás para que dé tiempo a cambiar al juego, medición y resultado. Se puede detener.</summary>
        private void Start()
        {
            if (Ui.Static || App.Busy || !App.CanChange) return;
            int seconds = DurationSeconds[duration];
            int active = 0;
            foreach (KeyValuePair<string, TweakState> s in App.States) if (s.Value == TweakState.Applied) active++;
            CaptureResult result = null;
            bool cancelledEarly = false;
            App.RunTask("Empieza en " + Countdown + " s. Cambia al juego.", ctx =>
            {
                ctx.Stoppable = true;
                for (int i = Countdown; i > 0; i--)
                {
                    if (ctx.StopRequested) { cancelledEarly = true; return; }
                    ctx.Report("Empieza en " + i + " s. Cambia al juego y juega con normalidad.", Countdown - i, Countdown);
                    Thread.Sleep(1000);
                }
                Beep();
                result = FrameMeter.Capture(seconds, () => ctx.StopRequested, s => ctx.Report("Midiendo: " + s + " de " + seconds + " s. Sigue jugando.", s, seconds));
                Beep();
            }, ctx =>
            {
                if (cancelledEarly)
                {
                    App.HideActivity();
                    App.ToastMsg("Medición cancelada");
                }
                else if (ctx.Error != null || result == null || result.Error != null)
                {
                    string why = ctx.Error != null ? ctx.Error.Message : (result != null ? result.Error : "No se pudo medir.");
                    List<string[]> lines = new List<string[]>();
                    lines.Add(new[] { "error", "Medición", why });
                    App.SetDetails("No se pudo medir.", lines);
                    App.ShowResult(Tone.Warning, why.Length > 90 ? "No se pudo medir. Mira los detalles." : why, true, false);
                }
                else
                {
                    result.Run.ActiveTweaks = active;
                    FrameMeter.Add(result.Run);
                    App.ShowResult(Tone.Success, Game(result.Run.Process) + ": " + Fps(result.Run.Avg) + " FPS de media, mínimos del 1%: " + Fps(result.Run.Low1) + ".", false, false);
                }
                Rebuild();
            });
            Rebuild();
        }
    }
}
