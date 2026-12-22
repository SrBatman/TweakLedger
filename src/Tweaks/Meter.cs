using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    public sealed class FrameStats
    {
        public int Frames, Pauses;
        public double Seconds, Avg, Low1, Low01, MaxMs;
    }

    public sealed class CaptureResult
    {
        public string Error;
        public FrameRun Run;
        /// <summary>Todos los procesos que presentaron fotogramas, del que más al que menos: sirve para diagnosticar.</summary>
        public List<string> Seen = new List<string>();
    }

    /// <summary>
    /// Medición de FPS: escucha en Windows cada fotograma que presenta un juego durante unos segundos y calcula la media y
    /// los mínimos. Es el mismo método que PresentMon: el tiempo entre una presentación y la siguiente.
    /// </summary>
    public static class FrameMeter
    {
        public const string SessionName = "TweakLedger-Medicion";
        /// <summary>Menos fotogramas que estos no son un juego en marcha.</summary>
        public const int MinFrames = 30;
        /// <summary>Un hueco mayor es una pausa (carga, Alt+Tab), no un tirón: se descarta.</summary>
        public const double PauseMs = 2000;
        public const int MaxRuns = 30;

        /// <summary>Procesos de Windows que presentan fotogramas pero nunca son el juego.</summary>
        private static readonly HashSet<string> NotGames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "dwm", "csrss", "explorer", "ApplicationFrameHost", "TextInputHost", "SearchApp", "SearchHost", "StartMenuExperienceHost",
            "ShellExperienceHost", "LockApp", "SystemSettings", "TweakLedger", "Idle", "System"
        };

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        // ------------------------------------------------------------------ cálculo

        /// <summary>
        /// Estadísticas a partir de los instantes de presentación (unidades de 100 ns). La media es fotogramas entre tiempo;
        /// los mínimos del 1% y del 0,1% son los FPS medios del 1% y del 0,1% de fotogramas más lentos. Devuelve null si no hay datos.
        /// </summary>
        public static FrameStats Compute(List<long> times)
        {
            if (times == null || times.Count < 2) return null;
            List<long> t = new List<long>(times);
            t.Sort();
            List<double> ms = new List<double>(t.Count);
            FrameStats s = new FrameStats();
            double total = 0;
            for (int i = 1; i < t.Count; i++)
            {
                double d = (t[i] - t[i - 1]) / 10000.0;
                if (d <= 0) continue;                       // dos eventos con la misma marca de tiempo
                if (d > PauseMs) { s.Pauses++; continue; }
                ms.Add(d);
                total += d;
            }
            if (ms.Count == 0 || total <= 0) return null;
            s.Frames = ms.Count;
            s.Seconds = total / 1000.0;
            s.Avg = ms.Count / s.Seconds;
            ms.Sort();                                      // de más rápido a más lento
            s.MaxMs = ms[ms.Count - 1];
            s.Low1 = Slowest(ms, 0.01);
            s.Low01 = Slowest(ms, 0.001);
            return s;
        }

        /// <summary>FPS medios de la fracción más lenta de los fotogramas (al menos uno).</summary>
        private static double Slowest(List<double> sortedMs, double fraction)
        {
            int n = Math.Max(1, (int)Math.Ceiling(sortedMs.Count * fraction));
            double sum = 0;
            for (int i = sortedMs.Count - n; i < sortedMs.Count; i++) sum += sortedMs[i];
            return sum > 0 ? 1000.0 * n / sum : 0;
        }

        /// <summary>
        /// Elige qué se midió: de los procesos con suficientes fotogramas, el que más tiempo estuvo en primer plano; si
        /// ninguno lo estuvo, el que más fotogramas presentó. Devuelve la clave del grupo (proceso y cadena de intercambio) o null.
        /// </summary>
        public static Tuple<int, ulong> Pick(Dictionary<Tuple<int, ulong>, List<long>> groups, Dictionary<int, int> foreground,
                                             Func<int, string> nameOf, out bool wasForeground)
        {
            Tuple<int, ulong> best = null;
            int bestFg = -1, bestFrames = -1;
            foreach (KeyValuePair<Tuple<int, ulong>, List<long>> g in groups)
            {
                if (g.Value.Count < MinFrames) continue;
                string name = nameOf(g.Key.Item1);
                if (name != null && NotGames.Contains(name)) continue;
                int fg;
                if (foreground == null || !foreground.TryGetValue(g.Key.Item1, out fg)) fg = 0;
                if (fg > bestFg || (fg == bestFg && g.Value.Count > bestFrames))
                {
                    best = g.Key; bestFg = fg; bestFrames = g.Value.Count;
                }
            }
            wasForeground = best != null && bestFg > 0;
            return best;
        }

        // ------------------------------------------------------------------ captura

        /// <summary>
        /// Mide durante los segundos indicados. cancel puede cortar antes; onSecond avisa del progreso. Bloquea el hilo
        /// que llama, así que se usa desde una tarea en segundo plano.
        /// </summary>
        public static CaptureResult Capture(int seconds, Func<bool> cancel, Action<int> onSecond)
        {
            CaptureResult res = new CaptureResult();
            Dictionary<Tuple<int, ulong>, List<long>> groups = new Dictionary<Tuple<int, ulong>, List<long>>();
            object gate = new object();
            string error;
            Etw.Session session = Etw.Session.Start(SessionName, new[] { Etw.Dxgi, Etw.D3D9 }, e =>
            {
                bool present = (e.Provider == 0 && (e.Id == Etw.DxgiPresentStart || e.Id == Etw.DxgiPresentOverlayStart)) ||
                               (e.Provider == 1 && e.Id == Etw.D3D9PresentStart);
                if (!present) return;
                Tuple<int, ulong> key = Tuple.Create(e.ProcessId, e.FirstPointer);
                lock (gate)
                {
                    List<long> l;
                    if (!groups.TryGetValue(key, out l)) { l = new List<long>(4096); groups[key] = l; }
                    l.Add(e.Time);
                }
            }, out error);
            if (session == null) { res.Error = error; return res; }

            Dictionary<int, int> foreground = new Dictionary<int, int>();
            Dictionary<int, string> names = new Dictionary<int, string>();
            Stopwatch sw = Stopwatch.StartNew();
            int lastSecond = -1;
            bool cancelled = false;
            try
            {
                while (sw.ElapsedMilliseconds < seconds * 1000L)
                {
                    Thread.Sleep(250);
                    uint pid;
                    GetWindowThreadProcessId(GetForegroundWindow(), out pid);
                    if (pid != 0)
                    {
                        int n;
                        foreground.TryGetValue((int)pid, out n);
                        foreground[(int)pid] = n + 1;
                        if (!names.ContainsKey((int)pid)) names[(int)pid] = NameOf((int)pid);
                    }
                    int second = (int)(sw.ElapsedMilliseconds / 1000);
                    if (second != lastSecond) { lastSecond = second; if (onSecond != null) onSecond(Math.Min(second, seconds)); }
                    if (cancel != null && cancel()) { cancelled = true; break; }
                }
            }
            finally { session.Stop(); }

            double elapsed = sw.ElapsedMilliseconds / 1000.0;
            if (cancelled && elapsed < 10) { res.Error = "Medición cancelada."; return res; }

            Dictionary<Tuple<int, ulong>, List<long>> snapshot;
            lock (gate) snapshot = new Dictionary<Tuple<int, ulong>, List<long>>(groups);
            Func<int, string> nameOf = pid =>
            {
                string n;
                if (!names.TryGetValue(pid, out n)) { n = NameOf(pid); names[pid] = n; }
                return n;
            };

            List<KeyValuePair<Tuple<int, ulong>, List<long>>> ordered = new List<KeyValuePair<Tuple<int, ulong>, List<long>>>(snapshot);
            ordered.Sort((a, b) => b.Value.Count.CompareTo(a.Value.Count));
            foreach (KeyValuePair<Tuple<int, ulong>, List<long>> g in ordered)
            {
                if (res.Seen.Count >= 8) break;
                FrameStats st = Compute(g.Value);
                res.Seen.Add(st == null ? Lang.F("{0} (pid {1}): {2} fotogramas", nameOf(g.Key.Item1) ?? "proceso cerrado", g.Key.Item1, g.Value.Count)
                    : Lang.F("{0} (pid {1}): {2} fotogramas, {3} FPS de media", nameOf(g.Key.Item1) ?? "proceso cerrado", g.Key.Item1, g.Value.Count,
                             st.Avg.ToString("0.0", CultureInfo.InvariantCulture)));
            }

            bool wasForeground;
            Tuple<int, ulong> chosen = Pick(snapshot, foreground, nameOf, out wasForeground);
            FrameStats stats = chosen != null ? Compute(snapshot[chosen]) : null;
            if (stats == null)
            {
                res.Error = "No se detectó ningún juego presentando fotogramas. Ábrelo antes de medir y déjalo en primer plano. " +
                            "Los juegos que usan Vulkan u OpenGL sin pasar por DirectX todavía no se pueden medir.";
                return res;
            }
            FrameRun run = new FrameRun();
            run.When = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            run.Process = nameOf(chosen.Item1) ?? "PID " + chosen.Item1.ToString(CultureInfo.InvariantCulture);
            run.Seconds = (int)Math.Round(elapsed);
            run.Frames = stats.Frames;
            run.Pauses = stats.Pauses;
            run.Avg = Math.Round(stats.Avg, 1);
            run.Low1 = Math.Round(stats.Low1, 1);
            run.Low01 = Math.Round(stats.Low01, 1);
            run.MaxMs = Math.Round(stats.MaxMs, 1);
            run.Foreground = wasForeground;
            res.Run = run;
            return res;
        }

        private static string NameOf(int pid)
        {
            try { using (Process p = Process.GetProcessById(pid)) return p.ProcessName; }
            catch { return null; }
        }

        // ------------------------------------------------------------------ mediciones guardadas

        /// <summary>Copia de la lista guardada, de la más reciente a la más antigua.</summary>
        public static List<FrameRun> Runs()
        {
            lock (UserSettings.Gate)
            {
                UserSettings s = UserSettings.Current;
                return s.Measurements == null ? new List<FrameRun>() : new List<FrameRun>(s.Measurements);
            }
        }

        public static void Add(FrameRun run)
        {
            lock (UserSettings.Gate)
            {
                UserSettings s = UserSettings.Current;
                if (s.Measurements == null) s.Measurements = new List<FrameRun>();
                s.Measurements.Insert(0, run);
                // al recortar se conservan las referencias: son con lo que se compara todo lo demás
                for (int i = s.Measurements.Count - 1; i >= 0 && s.Measurements.Count > MaxRuns; i--)
                    if (!s.Measurements[i].Reference) s.Measurements.RemoveAt(i);
                s.Save();
            }
        }

        /// <summary>Borra una medición y devuelve la posición que ocupaba, o -1 si no estaba.</summary>
        public static int Remove(FrameRun run)
        {
            lock (UserSettings.Gate)
            {
                UserSettings s = UserSettings.Current;
                int index = s.Measurements == null ? -1 : s.Measurements.IndexOf(run);
                if (index < 0) return -1;
                s.Measurements.RemoveAt(index);
                s.Save();
                return index;
            }
        }

        /// <summary>Devuelve una medición borrada a su sitio.</summary>
        public static void InsertAt(int index, FrameRun run)
        {
            lock (UserSettings.Gate)
            {
                UserSettings s = UserSettings.Current;
                if (s.Measurements == null) s.Measurements = new List<FrameRun>();
                s.Measurements.Insert(Math.Max(0, Math.Min(index, s.Measurements.Count)), run);
                s.Save();
            }
        }

        /// <summary>Marca (o desmarca) una medición como la referencia de su juego; solo puede haber una por juego.</summary>
        public static void SetReference(FrameRun run, bool on)
        {
            lock (UserSettings.Gate)
            {
                UserSettings s = UserSettings.Current;
                if (s.Measurements == null) return;
                foreach (FrameRun r in s.Measurements)
                    if (string.Equals(r.Process, run.Process, StringComparison.OrdinalIgnoreCase)) r.Reference = false;
                run.Reference = on;
                s.Save();
            }
        }

        /// <summary>
        /// Con qué se compara una medición: la marcada como referencia de ese juego; si no hay ninguna, la más antigua.
        /// Devuelve null si es ella misma o no hay otra.
        /// </summary>
        public static FrameRun ReferenceFor(FrameRun run, List<FrameRun> all)
        {
            FrameRun marked = null, oldest = null;
            foreach (FrameRun r in all)     // la lista va de reciente a antigua
            {
                if (!string.Equals(r.Process, run.Process, StringComparison.OrdinalIgnoreCase)) continue;
                if (r.Reference) marked = r;
                oldest = r;
            }
            FrameRun reference = marked ?? oldest;
            return (reference == null || ReferenceEquals(reference, run)) ? null : reference;
        }

        /// <summary>Diferencia en tanto por ciento de un valor frente a su referencia.</summary>
        public static double Percent(double now, double before)
        {
            return before > 0 ? (now - before) / before * 100.0 : 0;
        }
    }
}
