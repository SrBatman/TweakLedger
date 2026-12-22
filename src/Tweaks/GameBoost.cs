using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Management;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    /// <summary>Qué hace Game Boost con una app mientras juegas.</summary>
    public enum BoostAction { Ignore = 0, Limit = 1, Close = 2 }

    public sealed class ProcInfo
    {
        public string Name;
        public int Count;
        public long WorkingSet;
        public bool Protected;
        public bool Running = true;
        public BoostAction Action;
    }

    public sealed class BoostResult
    {
        public List<string> Log = new List<string>();
        public int ClosedApps, LimitedApps, LimitedProcesses;
        public long TrimmedBytes;
    }

    /// <summary>
    /// Modo "Game Boost": se activa antes de jugar y se desactiva al terminar.
    ///  - Cerrar: cierra las apps que el usuario eligió.
    ///  - Limitar: baja a "por debajo de lo normal" la prioridad de los procesos SECUNDARIOS de las apps de
    ///    fondo y, si se pide, los confina a los núcleos menos rápidos; opcionalmente recorta su RAM en uso.
    ///    El proceso principal de cada app nunca se toca: es el que lanza otros programas y Windows hace que
    ///    un proceso hijo herede la prioridad baja y la afinidad (un juego abierto desde un navegador limitado
    ///    quedaría limitado).
    ///  - Nunca toca juegos, lanzadores, anti-cheat, audio, drivers, procesos del sistema ni apps desconocidas.
    /// Todo se anota en settings.json ANTES de cambiarlo, para poder devolverlo a su estado aunque se cierre
    /// TweakLedger. Al desactivar solo se revierte lo que sigue tal como Game Boost lo dejó.
    /// </summary>
    public static class GameBoost
    {
        /// <summary>
        /// Apps de fondo conocidas (navegadores, herramientas, sincronización, ofimática): las únicas que se
        /// limitan por defecto. No incluye apps de llamadas o voz ni componentes que otras apps incrustan.
        /// </summary>
        private static readonly HashSet<string> KnownBackground = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "chrome", "msedge", "firefox", "brave", "opera", "vivaldi",
            "Code", "node", "bun", "devenv", "idea64", "pycharm64", "rider64", "MongoDBCompass", "Postman", "Docker Desktop",
            "Notion", "Obsidian", "OneDrive", "Dropbox", "GoogleDriveFS", "qbittorrent", "Thunderbird",
            "OUTLOOK", "olk", "WINWORD", "EXCEL", "POWERPNT", "ONENOTE", "Acrobat", "AcroRd32", "PhoneExperienceHost", "YourPhone"
        };

        public static string PreviousPlan
        {
            get { lock (UserSettings.Gate) return UserSettings.Current.BoostPreviousPlan; }
        }

        public static bool Active
        {
            get { lock (UserSettings.Gate) return UserSettings.Current.BoostActive; }
        }

        // ------------------------------------------------------------------ política por app

        /// <summary>
        /// Procesos que Game Boost nunca cierra ni limita: sistema, drivers, audio, anti-cheat y lanzadores (lista fija), más
        /// cualquier juego que TweakLedger conoce y los que el usuario añadió al modo automático.
        /// </summary>
        public static bool IsProtected(string name)
        {
            if (Games.Protected.Contains(name)) return true;
            if (GameProfiles.DefOfExe(name + ".exe") != null) return true;
            return BoostAuto.IsCustomGame(name);
        }

        public static BoostAction DefaultActionFor(string name)
        {
            if (IsProtected(name)) return BoostAction.Ignore;
            return KnownBackground.Contains(name) ? BoostAction.Limit : BoostAction.Ignore;
        }

        public static BoostAction ActionFor(string name)
        {
            if (IsProtected(name)) return BoostAction.Ignore;
            lock (UserSettings.Gate)
            {
                int v;
                if (UserSettings.Current.BoostActions.TryGetValue(name, out v) && v >= 0 && v <= 2) return (BoostAction)v;
            }
            return DefaultActionFor(name);
        }

        public static void SetAction(string name, BoostAction action)
        {
            if (IsProtected(name)) return;
            lock (UserSettings.Gate)
            {
                UserSettings s = UserSettings.Current;
                if (action == DefaultActionFor(name)) s.BoostActions.Remove(name);
                else s.BoostActions[name] = (int)action;
                s.Save();
            }
        }

        // ------------------------------------------------------------------ núcleos para las apps de fondo

        /// <summary>
        /// Rendimiento máximo que el firmware declara para cada procesador lógico (evento 55 de
        /// Kernel-Processor-Power, que Windows escribe en cada arranque). En los Ryzen refleja el ranking
        /// CPPC: los núcleos con el valor más alto son los "preferidos" donde Windows pone los hilos del juego.
        /// </summary>
        public static Dictionary<int, int> CorePerformance()
        {
            Dictionary<int, int> d = new Dictionary<int, int>();
            try
            {
                System.Diagnostics.Eventing.Reader.EventLogQuery q = new System.Diagnostics.Eventing.Reader.EventLogQuery(
                    "System", System.Diagnostics.Eventing.Reader.PathType.LogName,
                    "*[System[Provider[@Name='Microsoft-Windows-Kernel-Processor-Power'] and (EventID=55)]]");
                q.ReverseDirection = true;   // los más recientes primero
                int n = Environment.ProcessorCount;
                using (System.Diagnostics.Eventing.Reader.EventLogReader reader = new System.Diagnostics.Eventing.Reader.EventLogReader(q))
                {
                    for (int read = 0; read < n * 4 && d.Count < n; read++)
                    {
                        using (System.Diagnostics.Eventing.Reader.EventRecord rec = reader.ReadEvent())
                        {
                            if (rec == null) break;
                            if (rec.Properties.Count < 6) continue;
                            int group = Convert.ToInt32(rec.Properties[0].Value, CultureInfo.InvariantCulture);
                            int number = Convert.ToInt32(rec.Properties[1].Value, CultureInfo.InvariantCulture);
                            int perf = Convert.ToInt32(rec.Properties[5].Value, CultureInfo.InvariantCulture);
                            if (group == 0 && number >= 0 && number < n && !d.ContainsKey(number)) d[number] = perf;
                        }
                    }
                }
            }
            catch (Exception ex) { Logger.Warn("No se pudo leer el ranking de núcleos: {0}", ex.Message); }
            return d;
        }

        /// <summary>
        /// Máscara de afinidad para las apps limitadas: un cuarto de los núcleos físicos, eligiendo los MENOS
        /// rápidos según el ranking del procesador (así no ocupan los núcleos preferidos por el juego). Sin
        /// ranking se usan los últimos. Devuelve 0 si no conviene (menos de 6 hilos o más de 62).
        /// </summary>
        public static long BackgroundMask(out string threads)
        {
            threads = "";
            int n = Environment.ProcessorCount;
            if (n < 6 || n > 62) return 0;
            Dictionary<int, int> perf = CorePerformance();

            // ¿los hilos van en parejas (SMT)? Sí cuando cada pareja (2c, 2c+1) declara el mismo valor.
            bool ranked = perf.Count == n;
            bool smt = n % 2 == 0;
            if (ranked && smt)
            {
                for (int c = 0; c < n / 2; c++) if (perf[2 * c] != perf[2 * c + 1]) { smt = false; break; }
            }
            int width = smt ? 2 : 1;                 // hilos por núcleo
            int cores = n / width;
            int take = Math.Max(1, cores / 4);       // núcleos que se ceden a las apps de fondo
            if (!smt) take = Math.Max(2, take);

            List<int> order = new List<int>();
            for (int c = 0; c < cores; c++) order.Add(c);
            if (ranked)
            {
                // de menor a mayor rendimiento; a igualdad, primero el de índice más alto
                order.Sort((a, b) =>
                {
                    int pa = perf[a * width], pb = perf[b * width];
                    return pa != pb ? pa.CompareTo(pb) : b.CompareTo(a);
                });
            }
            else order.Reverse();                    // sin ranking: los últimos núcleos

            long mask = 0;
            List<int> lps = new List<int>();
            for (int i = 0; i < take && i < order.Count; i++)
            {
                for (int t = 0; t < width; t++)
                {
                    int lp = order[i] * width + t;
                    mask |= 1L << lp;
                    lps.Add(lp);
                }
            }
            lps.Sort();
            threads = string.Join(", ", lps.ConvertAll(x => x.ToString(CultureInfo.InvariantCulture)).ToArray());
            return mask;
        }

        public static string DescribeCores()
        {
            string threads;
            long mask = BackgroundMask(out threads);
            int n = Environment.ProcessorCount;
            if (mask == 0) return "Este procesador tiene pocos hilos para reservar núcleos: solo se baja la prioridad.";
            return string.Format("Las apps limitadas solo podrán usar los hilos {0} de {1} (los núcleos menos rápidos de tu procesador); el resto queda libre para el juego.",
                                 threads, n);
        }

        private static long FullMask()
        {
            int n = Environment.ProcessorCount;
            if (n <= 0 || n > 62) return 0;
            return (1L << n) - 1L;
        }

        // ------------------------------------------------------------------ qué procesos se pueden tocar

        /// <summary>
        /// True si el ejecutable está en una biblioteca de juegos (carpetas "...Games", steamapps) o si
        /// Windows no deja consultarlo (procesos protegidos por anti-cheat o del sistema): no se toca.
        /// </summary>
        private static bool LooksLikeGame(Process p)
        {
            string path;
            try { path = p.MainModule.FileName; }
            catch { return true; }
            foreach (string seg in path.Split('\\'))
            {
                string s = seg.ToLowerInvariant();
                if (s.EndsWith("games") || s == "steamapps" || s == "steamlibrary") return true;
            }
            return false;
        }

        /// <summary>
        /// PIDs de los procesos "raíz" de cada app (su padre no es otro proceso de la misma app). Son los que
        /// lanzan otros programas, así que nunca se limitan. Devuelve null si no se pudo consultar.
        /// </summary>
        private static HashSet<int> RootProcesses()
        {
            try
            {
                Dictionary<int, int> parent = new Dictionary<int, int>();
                Dictionary<int, string> name = new Dictionary<int, string>();
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT ProcessId, ParentProcessId, Name FROM Win32_Process"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        int pid = Convert.ToInt32(mo["ProcessId"], CultureInfo.InvariantCulture);
                        parent[pid] = Convert.ToInt32(mo["ParentProcessId"], CultureInfo.InvariantCulture);
                        name[pid] = Convert.ToString(mo["Name"], CultureInfo.InvariantCulture) ?? "";
                    }
                }
                HashSet<int> roots = new HashSet<int>();
                foreach (KeyValuePair<int, int> kv in parent)
                {
                    string parentName;
                    if (!name.TryGetValue(kv.Value, out parentName) ||
                        !string.Equals(parentName, name[kv.Key], StringComparison.OrdinalIgnoreCase))
                    {
                        roots.Add(kv.Key);
                    }
                }
                return roots;
            }
            catch (Exception ex)
            {
                Logger.Warn("No se pudo leer el árbol de procesos: {0}", ex.Message);
                return null;
            }
        }

        // ------------------------------------------------------------------ lista de apps

        /// <summary>Apps del usuario en ejecución agrupadas por nombre, con la acción que les tocaría.</summary>
        public static List<ProcInfo> RunningApps()
        {
            Dictionary<string, ProcInfo> map = new Dictionary<string, ProcInfo>(StringComparer.OrdinalIgnoreCase);
            int self;
            using (Process me = Process.GetCurrentProcess()) self = me.SessionId;
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    if (p.SessionId != self || p.Id == 0 || p.Id == 4) continue;
                    ProcInfo pi;
                    if (!map.TryGetValue(p.ProcessName, out pi))
                    {
                        pi = new ProcInfo();
                        pi.Name = p.ProcessName;
                        pi.Protected = IsProtected(p.ProcessName);
                        pi.Action = ActionFor(p.ProcessName);
                        map[p.ProcessName] = pi;
                    }
                    pi.Count++;
                    pi.WorkingSet += p.WorkingSet64;
                }
                catch { }
                finally { p.Dispose(); }
            }
            // apps marcadas para cerrar que ahora no están abiertas (para poder cambiarlas)
            List<string> toClose = new List<string>();
            lock (UserSettings.Gate)
            {
                foreach (KeyValuePair<string, int> kv in UserSettings.Current.BoostActions)
                    if (kv.Value == (int)BoostAction.Close) toClose.Add(kv.Key);
            }
            foreach (string name in toClose)
            {
                if (map.ContainsKey(name)) continue;
                ProcInfo ghost = new ProcInfo();
                ghost.Name = name;
                ghost.Running = false;
                ghost.Action = BoostAction.Close;
                map[name] = ghost;
            }
            List<ProcInfo> l = new List<ProcInfo>(map.Values);
            l.Sort((a, b) => b.WorkingSet.CompareTo(a.WorkingSet));
            return l;
        }

        // ------------------------------------------------------------------ acciones sobre procesos

        public static int CloseByName(string name, List<string> log)
        {
            if (IsProtected(name))
            {
                log.Add(Lang.F("Protegido, no se cierra: {0}", name));
                return 0;
            }
            int closed = 0;
            Process[] ps;
            try { ps = Process.GetProcessesByName(name); }
            catch (Exception ex) { log.Add(Lang.F("No se pudo buscar {0}: {1}", name, ex.Message)); return 0; }
            foreach (Process p in ps)
            {
                try
                {
                    bool graceful = false;
                    try { graceful = p.CloseMainWindow() && p.WaitForExit(3000); } catch { }
                    if (!graceful && !p.HasExited)
                    {
                        p.Kill();
                        p.WaitForExit(3000);
                    }
                    closed++;
                }
                catch (Exception ex) { log.Add(Lang.F("No se pudo cerrar {0}: {1}", name, ex.Message)); }
                finally { p.Dispose(); }
            }
            return closed;
        }

        private static long StartTicks(Process p)
        {
            try { return p.StartTime.ToUniversalTime().Ticks; } catch { return 0; }
        }

        /// <summary>
        /// Limita un proceso secundario. Primero lo anota en "touched" y solo después lo cambia; cada cambio
        /// va por separado para que un fallo en uno no deje el proceso sin registrar. false = no se tocó.
        /// </summary>
        private static bool Limit(Process p, UserSettings s, long mask, Dictionary<int, BoostProcState> touched, ref long trimmed)
        {
            if (LooksLikeGame(p)) return false;
            long start = StartTicks(p);
            BoostProcState st;
            bool known = touched.TryGetValue(p.Id, out st) && st.StartTicks == start &&
                         string.Equals(st.Name, p.ProcessName, StringComparison.OrdinalIgnoreCase);
            if (!known)
            {
                st = new BoostProcState();
                st.Pid = p.Id;
                st.Name = p.ProcessName;
                st.StartTicks = start;
                st.Priority = (int)p.PriorityClass;                 // si Windows no deja leerlo, lanza y no se toca
                st.Affinity = p.ProcessorAffinity.ToInt64();
                touched[p.Id] = st;
            }

            // Solo se baja lo que está en prioridad Normal: si una app eligió otra (Chrome pone sus pestañas de
            // fondo en Baja, otras suben la suya) se respeta su decisión.
            if (s.BoostLowPriority)
            {
                try
                {
                    if (p.PriorityClass == ProcessPriorityClass.Normal)
                    {
                        p.PriorityClass = ProcessPriorityClass.BelowNormal;
                        st.PrioChanged = true;
                    }
                }
                catch { }
            }
            if (s.BoostAffinity && mask != 0)
            {
                try
                {
                    long cur = p.ProcessorAffinity.ToInt64();
                    if (cur != mask)
                    {
                        if (!st.AffChanged) st.Affinity = cur;       // el valor justo antes de nuestro cambio
                        p.ProcessorAffinity = (IntPtr)mask;
                        st.AffChanged = true;
                        st.SetAffinity = mask;
                    }
                }
                catch { }
            }
            if (s.BoostTrimMemory)
            {
                try
                {
                    long before = p.WorkingSet64;
                    if (Native.EmptyWorkingSet(p.Handle))
                    {
                        p.Refresh();
                        trimmed += Math.Max(0, before - p.WorkingSet64);
                    }
                }
                catch { }
            }
            return true;
        }

        private static void Persist(UserSettings s, Dictionary<int, BoostProcState> touched, HashSet<string> names)
        {
            lock (UserSettings.Gate)
            {
                s.BoostTouched = new List<BoostProcState>(touched.Values);
                s.BoostLimitedNames = new List<string>(names);
                s.Save();
            }
        }

        // ------------------------------------------------------------------ activar / desactivar

        public static BoostResult Activate(UserSettings s) { return Activate(s, null); }

        /// <param name="closeOnly">
        /// null = cierra todas las apps marcadas "Cerrar" (el usuario acaba de confirmarlo). Con una lista, solo cierra las que
        /// están en ella: el modo automático no puede preguntar, así que solo cierra lo que el usuario ya confirmó alguna vez.
        /// </param>
        public static BoostResult Activate(UserSettings s, ICollection<string> closeOnly)
        {
            BoostResult res = new BoostResult();
            List<string> log = res.Log;
            Logger.Info("Game Boost: activando");

            string threads = "";
            long mask = 0;
            try { if (s.BoostAffinity) mask = BackgroundMask(out threads); }
            catch (Exception ex) { Logger.Warn("Máscara de núcleos: {0}", ex.Message); mask = 0; }

            Dictionary<int, BoostProcState> touched = new Dictionary<int, BoostProcState>();
            HashSet<string> limitedNames;
            lock (UserSettings.Gate)
            {
                foreach (BoostProcState old in s.BoostTouched) touched[old.Pid] = old;   // re-activar conserva lo ya anotado
                limitedNames = new HashSet<string>(s.BoostLimitedNames, StringComparer.OrdinalIgnoreCase);
                s.BoostActive = true;              // desde ya: si algo falla a mitad, Desactivar sabe que hay algo que restaurar
                if (mask != 0) s.BoostMask = mask; // nunca se borra hasta Desactivar (los hijos pueden conservarla)
                s.Save();
            }

            try
            {
                bool limiting = s.BoostLowPriority || (s.BoostAffinity && mask != 0) || s.BoostTrimMemory;
                HashSet<int> roots = limiting ? RootProcesses() : null;
                if (limiting && roots == null) log.Add("No se pudo leer el árbol de procesos: por seguridad no se limita ninguna app.");

                List<ProcInfo> apps;
                try { apps = RunningApps(); }
                catch (Exception ex) { apps = new List<ProcInfo>(); log.Add(Lang.F("No se pudo leer la lista de apps: {0}", ex.Message)); }

                foreach (ProcInfo app in apps)
                {
                    if (!app.Running || app.Protected) continue;
                    try
                    {
                        if (app.Action == BoostAction.Close)
                        {
                            if (closeOnly != null && !closeOnly.Contains(app.Name))
                            {
                                log.Add(Lang.F("No se cerró {0}: todavía no has confirmado su cierre. Activa Game Boost a mano una vez y el modo automático lo cerrará las siguientes.", app.Name));
                            }
                            else if (CloseByName(app.Name, log) > 0)
                            {
                                res.ClosedApps++;
                                log.Add(Lang.F("Cerrada: {0}", app.Name));
                            }
                        }
                        else if (app.Action == BoostAction.Limit && limiting && roots != null)
                        {
                            int n = 0;
                            foreach (Process p in Process.GetProcessesByName(app.Name))
                            {
                                try
                                {
                                    if (roots.Contains(p.Id)) continue;   // el proceso principal no se limita (lanza otros programas)
                                    if (Limit(p, s, mask, touched, ref res.TrimmedBytes)) n++;
                                }
                                catch { /* proceso protegido o ya cerrado: se omite */ }
                                finally { p.Dispose(); }
                            }
                            if (n > 0)
                            {
                                res.LimitedApps++;
                                res.LimitedProcesses += n;
                                limitedNames.Add(app.Name);
                                Persist(s, touched, limitedNames);   // se guarda app por app
                            }
                        }
                    }
                    catch (Exception ex) { log.Add(Lang.F("{0}: {1}", app.Name, ex.Message)); }
                }

                if (res.LimitedApps > 0)
                {
                    string how = mask == 0 ? "con prioridad baja"
                               : Lang.F(s.BoostLowPriority ? "confinados a los hilos {0} y con prioridad baja" : "confinados a los hilos {0}", threads);
                    log.Add(Lang.F("Limitadas {0} apps ({1} procesos secundarios), {2}", res.LimitedApps, res.LimitedProcesses, how));
                }
                if (s.BoostTrimMemory && res.TrimmedBytes > 0) log.Add(Lang.F("RAM recortada de apps de fondo: {0}", Fmt.Bytes(res.TrimmedBytes)));

                if (s.BoostPowerPlan)
                {
                    try
                    {
                        string cur = PowerPlans.Active();
                        string target = PowerPlans.Exists(PowerPlans.TweakLedgerPlan) ? PowerPlans.TweakLedgerPlan : PowerPlans.HighPerformance;
                        if (cur != null && !string.Equals(cur, target, StringComparison.OrdinalIgnoreCase))
                        {
                            lock (UserSettings.Gate)
                            {
                                if (s.BoostPreviousPlan == null) s.BoostPreviousPlan = cur;   // se anota antes de cambiar
                                s.Save();
                            }
                            ShellResult r = PowerPlans.Cfg("/setactive " + target);
                            log.Add(r.Ok ? "Plan de energía de alto rendimiento activado" : "No se pudo cambiar el plan de energía");
                        }
                        else log.Add("Plan de energía: ya estaba en alto rendimiento");
                    }
                    catch (Exception ex) { log.Add(Lang.F("Plan de energía: {0}", ex.Message)); }
                }

                if (s.BoostPurgeStandby)
                {
                    try
                    {
                        string err;
                        log.Add(MemoryOps.PurgeStandby(out err) ? "Memoria en espera liberada" : Lang.F("No se pudo liberar la memoria en espera: {0}", err));
                    }
                    catch (Exception ex) { log.Add(Lang.F("Memoria en espera: {0}", ex.Message)); }
                }

                if (s.BoostFlushDns)
                {
                    try
                    {
                        ShellResult r = Shell.Run(Shell.Sys("ipconfig.exe"), "/flushdns", 30000);
                        log.Add(r.Ok ? "Caché DNS limpiada" : "No se pudo limpiar la caché DNS");
                    }
                    catch (Exception ex) { log.Add(Lang.F("Caché DNS: {0}", ex.Message)); }
                }
            }
            finally
            {
                Persist(s, touched, limitedNames);
            }

            foreach (string l in log) Logger.Info("  Game Boost: {0}", l);
            return res;
        }

        public static BoostResult Deactivate()
        {
            BoostResult res = new BoostResult();
            List<string> log = res.Log;
            UserSettings s = UserSettings.Current;
            long full = FullMask();

            List<BoostProcState> touched;
            HashSet<string> names;
            long mask;
            string prevPlan;
            lock (UserSettings.Gate)
            {
                touched = new List<BoostProcState>(s.BoostTouched);
                names = new HashSet<string>(s.BoostLimitedNames, StringComparer.OrdinalIgnoreCase);
                mask = s.BoostMask;
                prevPlan = s.BoostPreviousPlan;
            }

            // 1) procesos anotados: se revierte solo lo que sigue tal como lo dejó Game Boost
            //    (si la app o el usuario lo cambiaron después, se respeta).
            int restored = 0;
            HashSet<int> handled = new HashSet<int>();
            foreach (BoostProcState st in touched)
            {
                Process p;
                try { p = Process.GetProcessById(st.Pid); }
                catch { continue; }                                   // ya no existe
                try
                {
                    if (!string.Equals(p.ProcessName, st.Name, StringComparison.OrdinalIgnoreCase)) continue;
                    long start = StartTicks(p);
                    if (st.StartTicks != 0 && start != 0 && start != st.StartTicks) continue;   // el PID se reutilizó
                    handled.Add(st.Pid);
                    bool any = false;
                    if (st.PrioChanged)
                    {
                        try
                        {
                            if (p.PriorityClass == ProcessPriorityClass.BelowNormal)
                            {
                                p.PriorityClass = ProcessPriorityClass.Normal;
                                any = true;
                            }
                        }
                        catch { }
                    }
                    if (st.AffChanged)
                    {
                        try
                        {
                            if (p.ProcessorAffinity.ToInt64() == st.SetAffinity)
                            {
                                long back = st.Affinity != 0 ? st.Affinity : full;
                                if (back != 0)
                                {
                                    p.ProcessorAffinity = (IntPtr)back;
                                    any = true;
                                }
                            }
                        }
                        catch { }
                    }
                    if (any) restored++;
                }
                catch { }
                finally { p.Dispose(); }
            }

            // 2) herencia: los procesos creados durante el Boost por una app limitada heredan su prioridad
            //    y su afinidad. Se normaliza cualquier proceso de la sesión que conserve nuestra máscara, y la
            //    prioridad "por debajo de lo normal" de los procesos nuevos de las apps limitadas.
            int swept = 0;
            int session;
            using (Process me = Process.GetCurrentProcess()) session = me.SessionId;
            Process[] all;
            try { all = Process.GetProcesses(); } catch { all = new Process[0]; }
            foreach (Process p in all)
            {
                try
                {
                    if (p.SessionId != session || handled.Contains(p.Id)) continue;
                    bool hadMask = false, changed = false;
                    if (mask != 0 && full != 0)
                    {
                        try
                        {
                            if (p.ProcessorAffinity.ToInt64() == mask)
                            {
                                p.ProcessorAffinity = (IntPtr)full;
                                hadMask = true;
                                changed = true;
                            }
                        }
                        catch { }
                    }
                    if (hadMask || names.Contains(p.ProcessName))
                    {
                        try
                        {
                            if (p.PriorityClass == ProcessPriorityClass.BelowNormal)
                            {
                                p.PriorityClass = ProcessPriorityClass.Normal;
                                changed = true;
                            }
                        }
                        catch { }
                    }
                    if (changed) swept++;
                }
                catch { }
                finally { p.Dispose(); }
            }
            if (restored + swept > 0) log.Add(Lang.N(restored + swept, "{0} proceso devuelto a su prioridad y núcleos normales", "{0} procesos devueltos a su prioridad y núcleos normales"));

            if (prevPlan != null)
            {
                bool ok = false;
                try
                {
                    ok = PowerPlans.Exists(prevPlan) && PowerPlans.Cfg("/setactive " + prevPlan).Ok;
                    if (!ok) ok = PowerPlans.Cfg("/setactive " + PowerPlans.Balanced).Ok;
                }
                catch { }
                log.Add(ok ? "Plan de energía anterior restaurado" : "No se pudo restaurar el plan de energía (cámbialo en Opciones de energía)");
            }

            lock (UserSettings.Gate)
            {
                s.BoostPreviousPlan = null;
                s.BoostTouched = new List<BoostProcState>();
                s.BoostLimitedNames = new List<string>();
                s.BoostMask = 0;
                s.BoostActive = false;
                s.Save();
            }
            log.Add("Las apps que se cerraron no se vuelven a abrir solas.");
            foreach (string l in log) Logger.Info("  Game Boost: {0}", l);
            return res;
        }
    }
}
