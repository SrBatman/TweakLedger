using System;
using System.Collections.Generic;
using System.Diagnostics;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>Modelo compartido por las páginas: análisis, estado de cada ajuste, cambios preparados y datos de otras páginas.</summary>
    public sealed partial class MainForm
    {
        internal bool Elevated;
        private bool showElevated;

        internal bool Analyzing, AnalysisFailed;
        internal SystemReport Report;
        /// <summary>Cambia cuando los avisos de Inicio deben redactarse de nuevo sin otro análisis (marca de BIOS elegida, sesión de juego nueva).</summary>
        internal int AdviceStamp;
        internal CatalogEnv Env;
        internal List<Tweak> Tweaks = new List<Tweak>();
        internal Dictionary<string, TweakState> States = new Dictionary<string, TweakState>();
        internal HashSet<string> Backed = new HashSet<string>();                    // ajustes con valores originales guardados
        internal Dictionary<string, string> AppliedAt = new Dictionary<string, string>();

        /// <summary>Cambios preparados en Optimizar: id -> true (activar) o false (revertir). No se guarda entre sesiones.</summary>
        internal readonly Dictionary<string, bool> Staged = new Dictionary<string, bool>();
        internal readonly Dictionary<string, string> RowErrors = new Dictionary<string, string>();
        internal string BusyId;                 // ajuste que la tarea está procesando ahora
        internal bool BusyReverting;
        internal int BatchStep, BatchTotal;     // avance del lote en curso (para el bloque de Inicio)
        internal string BatchTitle = "";

        // datos que también usa Inicio › Siguientes pasos
        internal List<StartupItem> StartupItems;
        internal List<ServiceItem> ServiceItems;
        internal bool StartupFailed;
        internal List<CleanTarget> CleanTargets;
        internal readonly Dictionary<string, long> CleanSizes = new Dictionary<string, long>();
        internal bool CleanScanning, CleanScanned, CleanFailed;
        internal List<AppxInfo> AppList;
        internal bool AppsLoading, AppsLoaded;
        internal string AppsError;
        internal OfficeInfo OfficeInfo;
        internal int OfficeLevel;
        internal bool SharedLoaded;

        /// <summary>False cuando TweakLedger se abrió sin permisos de administrador: los controles que cambian el sistema se desactivan.</summary>
        internal bool CanChange { get { return showElevated; } }

        private void InitModel()
        {
            LoadRestartState();
            sidebar.RestartPending = RestartPending;
            try { AppliedAt = Backup.AppliedTweaks(); } catch (Exception ex) { Ui.Warn("respaldo", ex); }
        }

        internal TweakState StateOf(string id)
        {
            TweakState s;
            return States.TryGetValue(id, out s) ? s : TweakState.Unknown;
        }

        internal Tweak Find(string id)
        {
            foreach (Tweak t in Tweaks) if (t.Id == id) return t;
            return null;
        }

        /// <summary>Activo gracias a TweakLedger (se puede revertir).</summary>
        internal bool IsOurs(string id) { return StateOf(id) == TweakState.Applied && Backed.Contains(id); }

        /// <summary>Ya estaba así en Windows: activo, sin respaldo, nada que revertir.</summary>
        internal bool IsNative(string id) { return StateOf(id) == TweakState.Applied && !Backed.Contains(id); }

        internal static bool InOptimizar(Tweak t) { return t.Category != Catalog.CatOffice && !t.Hidden; }

        /// <summary>Los ajustes de un juego concreto se muestran en la página Juegos, no en Optimizar.</summary>
        internal static bool InOptimizarPage(Tweak t) { return InOptimizar(t) && t.Game == null; }

        /// <summary>Nombre del juego que hay que cerrar antes de tocar este ajuste, o null si no hay ninguno abierto.</summary>
        internal static string BlockerName(Tweak t)
        {
            if (t == null) return null;
            string exe = t.RunningBlocker();
            if (exe == null) return null;
            GameDef d = GameProfiles.DefOfExe(exe);
            return d != null ? d.Name : System.IO.Path.GetFileNameWithoutExtension(exe);
        }

        /// <summary>Avisa a todas las páginas y a la barra lateral de que el modelo cambió.</summary>
        internal void NotifyData()
        {
            try { SettleObserved(); }
            catch (Exception ex) { Ui.Warn("ajustes activos", ex); }
            try
            {
                // Los cambios preparados se cuentan en la página donde está cada ajuste.
                int games = 0;
                foreach (string id in Staged.Keys)
                {
                    Tweak t = Find(id);
                    if (t != null && t.Game != null) games++;
                }
                sidebar.SetCount(Optimizar.Key, Staged.Count - games);
                sidebar.SetCount(Juegos.Key, games);
                sidebar.SetDot(Boost.Key, Boost.Active);
                UpdateTray();
            }
            catch (Exception ex) { Ui.Warn("barra lateral", ex); }
            foreach (Page p in pages)
            {
                try { p.DataChanged(); }
                catch (Exception ex) { Logger.Error("Actualizar página {0}: {1}", p.Key, ex.ToString()); }
            }
        }

        internal void UpdateBanners()
        {
            foreach (Page p in pages)
            {
                if (!showElevated)
                    p.SetBanner(true, "TweakLedger se abrió sin permisos de administrador. Puedes ver el diagnóstico, pero los cambios fallarán.", "Reabrir con permisos", Relaunch);
                else if (p == Inicio && RestartPending)
                    p.SetBanner(false, Copy.N(Math.Max(1, RebootIds.Count), "Reinicia Windows para completar {0} cambio.", "Reinicia Windows para completar {0} cambios."), "Reiniciar ahora", AskRestart);
                else p.SetBanner(false, null, null, null);
            }
        }

        private void OnLogLine(string line)
        {
            PostUi(() => Historial.AddLogLine(line));
        }

        // ------------------------------------------------------------------ análisis

        private static Dictionary<string, TweakState> CheckAll(List<Tweak> list)
        {
            Dictionary<string, TweakState> d = new Dictionary<string, TweakState>();
            Amd.Invalidate();   // el driver AMD se vuelve a consultar una vez por lectura, aquí, fuera del hilo de la interfaz
            GameProfiles.Invalidate();   // y los perfiles de NVIDIA de cada juego, igual
            foreach (Tweak t in list) d[t.Id] = t.SafeCheck();
            return d;
        }

        private static HashSet<string> BackedOf(List<Tweak> list)
        {
            HashSet<string> h = new HashSet<string>();
            foreach (Tweak t in list) if (Backup.HasEntries(t.Id)) h.Add(t.Id);
            return h;
        }

        internal void StartAnalysis()
        {
            if (Analyzing || Busy) return;
            Analyzing = true;
            AnalysisFailed = false;
            NotifyData();
            SystemReport r = null;
            CatalogEnv env = null;
            List<Tweak> list = null;
            Dictionary<string, TweakState> st = null;
            HashSet<string> backed = null;
            Dictionary<string, string> applied = null;
            RunRead("análisis", () =>
            {
                r = Analyzer.Run();
                env = CatalogEnv.Detect(r != null ? r.Hw : null);
                list = Catalog.Build(env);
                st = CheckAll(list);
                backed = BackedOf(list);
                applied = Backup.AppliedTweaks();
            }, error =>
            {
                Analyzing = false;
                if (error != null || list == null) AnalysisFailed = true;
                else
                {
                    Report = r;
                    Env = env;
                    Tweaks = list;
                    States = st;
                    Backed = backed;
                    AppliedAt = applied;
                    foreach (string id in new List<string>(Staged.Keys)) if (Find(id) == null) Staged.Remove(id);
                }
                NotifyData();
                LoadShared();
            });
        }

        /// <summary>Vuelve a leer el estado real de cada ajuste (F5, y al terminar cada tarea).</summary>
        internal void RefreshStates(Action then)
        {
            // A mitad de una tarea la lectura competiría con ella y dejaría estados a medias; la tarea ya los relee al terminar.
            if (Tweaks.Count == 0 || Busy) { if (then != null) then(); return; }
            List<Tweak> list = Tweaks;
            Dictionary<string, TweakState> st = null;
            HashSet<string> backed = null;
            Dictionary<string, string> applied = null;
            RunRead("estados", () => { st = CheckAll(list); backed = BackedOf(list); applied = Backup.AppliedTweaks(); }, error =>
            {
                if (error == null && list == Tweaks)
                {
                    States = st;
                    Backed = backed;
                    AppliedAt = applied;
                    UnstageSettled();
                }
                NotifyData();
                if (then != null) then();
            });
        }

        /// <summary>Si el estado real ya coincide con lo preparado, el cambio se retira en silencio (ux-spec 2.3).</summary>
        private void UnstageSettled()
        {
            foreach (string id in new List<string>(Staged.Keys))
            {
                bool wantOn = Staged[id];
                TweakState s = StateOf(id);
                if ((wantOn && s == TweakState.Applied) || (!wantOn && s != TweakState.Applied) || s == TweakState.NotAvailable) Staged.Remove(id);
            }
        }

        // ------------------------------------------------------------------ lecturas compartidas (solo lectura)

        /// <summary>Tras el análisis: arranque, Office, tamaños de limpieza y apps, una detrás de otra para no competir con el juego.</summary>
        private void LoadShared()
        {
            LoadStartup(() => ScanCleaner(() => LoadApps(() =>
            {
                SharedLoaded = true;
                NotifyData();
                if (Ui.Static) BeginCapture();
            })));
        }

        internal void LoadStartup(Action then)
        {
            List<StartupItem> items = null;
            List<ServiceItem> services = null;
            OfficeInfo office = null;
            int level = 0;
            RunRead("arranque", () =>
            {
                items = StartupManager.List();
                services = StartupManager.ThirdPartyServices();
                office = Office.Detect();
                level = Catalog.OfficeLevel();
            }, error =>
            {
                StartupFailed = error != null;
                if (error == null)
                {
                    StartupItems = items;
                    ServiceItems = services;
                    OfficeInfo = office;
                    OfficeLevel = level;
                }
                NotifyData();
                if (then != null) then();
            });
        }

        internal void ScanCleaner(Action then)
        {
            if (CleanScanning) { if (then != null) then(); return; }
            CleanScanning = true;
            CleanFailed = false;
            NotifyData();
            List<CleanTarget> targets = null;
            Dictionary<string, long> sizes = new Dictionary<string, long>();
            RunRead("espacio recuperable", () =>
            {
                targets = Cleaner.Targets();
                foreach (CleanTarget t in targets)
                {
                    long v;
                    try { v = t.Measure(); }
                    catch (Exception ex) { Logger.Warn("No se pudo medir {0}: {1}", t.Id, ex.Message); v = -1; }
                    sizes[t.Id] = v;
                }
            }, error =>
            {
                CleanScanning = false;
                CleanFailed = error != null || targets == null;
                if (!CleanFailed)
                {
                    CleanTargets = targets;
                    CleanSizes.Clear();
                    foreach (KeyValuePair<string, long> kv in sizes) CleanSizes[kv.Key] = kv.Value;
                    CleanScanned = true;
                }
                NotifyData();
                if (then != null) then();
            });
        }

        internal void LoadApps(Action then)
        {
            if (AppsLoading) { if (then != null) then(); return; }
            AppsLoading = true;
            NotifyData();
            List<AppxInfo> list = null;
            string err = null;
            RunRead("apps instaladas", () => { list = Debloat.ListInstalled(out err); }, error =>
            {
                AppsLoading = false;
                AppsLoaded = true;
                AppsError = error != null ? error.Message : err;
                AppList = list ?? new List<AppxInfo>();
                NotifyData();
                if (then != null) then();
            });
        }

        // ------------------------------------------------------------------ puntuación (ux-spec 3.1)

        /// <summary>Ajustes recomendados activos y disponibles en este equipo.</summary>
        internal void Score(out int active, out int available)
        {
            active = 0;
            available = 0;
            foreach (Tweak t in Tweaks)
            {
                if (!t.Recommended || !InOptimizar(t)) continue;
                TweakState s = StateOf(t.Id);
                if (s == TweakState.NotAvailable) continue;
                available++;
                if (s == TweakState.Applied) active++;
            }
        }

        /// <summary>Recomendados disponibles que no están activos, por impacto.</summary>
        internal List<Tweak> PendingRecommended()
        {
            List<Tweak> l = new List<Tweak>();
            foreach (Tweak t in Tweaks)
            {
                if (!t.Recommended || !InOptimizar(t)) continue;
                TweakState s = StateOf(t.Id);
                if (s != TweakState.NotAvailable && s != TweakState.Applied) l.Add(t);
            }
            List<Tweak> order = new List<Tweak>(l);
            l.Sort((a, b) =>
            {
                int c = Copy.ImpactRank(a.Impact).CompareTo(Copy.ImpactRank(b.Impact));
                return c != 0 ? c : order.IndexOf(a).CompareTo(order.IndexOf(b));
            });
            return l;
        }

        /// <summary>Ajustes que llegaron a quedar activos del todo con TweakLedger (se guarda entre sesiones): solo esos pueden "desactivarse".</summary>
        private HashSet<string> settled;

        private HashSet<string> Settled()
        {
            if (settled == null)
            {
                settled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string id in Recall("settled", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) settled.Add(id);
            }
            return settled;
        }

        private void SaveSettled() { Persist("settled", string.Join(",", new List<string>(Settled()).ToArray())); }

        /// <summary>Al revertir un ajuste deja de contar como "activado por TweakLedger".</summary>
        internal void ForgetSettled(string id)
        {
            if (Settled().Remove(id)) SaveSettled();
        }

        /// <summary>Anota cada ajuste aplicado por TweakLedger que ahora está activo del todo.</summary>
        private void SettleObserved()
        {
            HashSet<string> s = Settled();
            bool changed = false;
            foreach (Tweak t in Tweaks)
                if (AppliedAt.ContainsKey(t.Id) && StateOf(t.Id) == TweakState.Applied && s.Add(t.Id)) changed = true;
            if (changed) SaveSettled();
        }

        /// <summary>
        /// Ajustes que TweakLedger dejó activos y ya no lo están (tras una actualización de Windows o de un driver, por ejemplo).
        /// No cuentan los que nunca llegaron a quedar activos del todo ni los que esperan un reinicio.
        /// </summary>
        internal List<Tweak> Drifted()
        {
            List<Tweak> l = new List<Tweak>();
            HashSet<string> s = Settled();
            foreach (Tweak t in Tweaks)
            {
                if (!InOptimizar(t) || t.NoDrift || !AppliedAt.ContainsKey(t.Id) || !s.Contains(t.Id) || RebootIds.Contains(t.Id)) continue;
                TweakState st = StateOf(t.Id);
                if (st == TweakState.NotApplied || st == TweakState.Partial) l.Add(t);
            }
            return l;
        }

        internal int DriftCount() { return Drifted().Count; }
    }
}
