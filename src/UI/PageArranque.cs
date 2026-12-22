using System;
using System.Collections.Generic;
using System.Drawing;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Arranque (ux-spec 6, visual-spec 7.5): programas con interruptor y servicios con Automático / Manual.
    /// Los cambios se aplican al instante; la recomendación se expresa agrupando.
    /// </summary>
    internal sealed class PageArranque : Page
    {
        private static readonly string[] Groups = { "Conviene desactivar", "Activos", "Desactivados", "Protegidos" };
        private static readonly string[] Modes = { "Automático", "Manual" };
        private static readonly bool[] ModeAct = { false, true };

        private readonly Dictionary<StartupItem, int> groupOf = new Dictionary<StartupItem, int>();
        private readonly Dictionary<string, string> errors = new Dictionary<string, string>();
        private readonly HashSet<string> working = new HashSet<string>();
        private List<StartupItem> grouped;
        private bool showLocked, loading;

        public PageArranque(MainForm app)
            : base(app, "arranque", "Arranque", "Elige qué se inicia junto con Windows", Tk.IcPower)
        {
            UseTabs(new[] { "Programas", "Servicios" });
            List.Toggled += OnToggled;
            List.SegChanged += OnSegChanged;
            List.Expanding += FillDetail;
            List.RowClicked += r => { if (r.Id == "svc-office") { App.Navigate(App.Apps.Key); App.Apps.ShowTab(1); } };
            List.DisclosureClicked += r => { showLocked = !showLocked; Rebuild(); };
            List.Action += (r, id) =>
            {
                if (id == "button") DisableSuggested();
                else if (id == "empty") Reload();
                else if (id == "svc-stop" || id == "svc-start") RunService(r.Data as ServiceItem, id == "svc-stop");
            };
        }

        protected override void OnTabChanged() { List.ScrollToTop(); Rebuild(); }

        public void ShowTab(int index)
        {
            Tabs.Selected = index;
            OnTabChanged();
        }

        public override void Shown()
        {
            // Una fila solo cambia de grupo cuando la página se vuelve a mostrar, nunca bajo el puntero.
            grouped = null;
            Rebuild();
        }

        public override void Reload()
        {
            if (loading) return;
            loading = true;
            grouped = null;
            App.LoadStartup(() => { loading = false; });
        }

        public override void DataChanged() { if (Visible) Rebuild(); }

        private void Regroup()
        {
            if (grouped == App.StartupItems) return;
            grouped = App.StartupItems;
            groupOf.Clear();
            if (grouped == null) return;
            foreach (StartupItem it in grouped)
            {
                string line;
                groupOf[it] = Copy.StartupGroup(it, out line);
            }
        }

        private static string RowKey(StartupItem it) { return "run-" + it.ApprovedHive + "|" + it.ApprovedPath + "|" + it.Name; }

        private void Rebuild()
        {
            Regroup();
            List<Row> rows = new List<Row>();
            int nPrograms = App.StartupItems == null ? -1 : App.StartupItems.Count;
            int nServices = App.ServiceItems == null ? -1 : App.ServiceItems.Count;
            Tabs.SetCounts(new[] { nPrograms < 0 ? null : nPrograms.ToString(), nServices < 0 ? null : nServices.ToString() });
            if (Tabs.Selected == 0) BuildPrograms(rows); else BuildServices(rows);
            List.SetRows(rows);
        }

        private static Row Intro(string text)
        {
            return Row.Block("intro", w => Math.Max(Tk.S(Tk.IntroH), Gfx.WrapH(text, Tk.FBody, w) + Tk.S(16)), (im, r) =>
            {
                int h = Gfx.WrapH(text, Tk.FBody, r.Width);
                Gfx.Wrap(im.G, text, Tk.FBody, Tk.T2, r.X, r.Y + (r.Height - h) / 2, r.Width, h + Tk.S(2));
            });
        }

        // ------------------------------------------------------------------ programas

        private void BuildPrograms(List<Row> rows)
        {
            rows.Add(Intro("Los cambios se aplican al instante y se notan en el próximo arranque de Windows."));
            if (App.StartupItems == null)
            {
                if (App.StartupFailed) rows.Add(Row.EmptyState(Tk.IcWarning, "No se pudo leer la lista.", "Reintentar", true));
                else for (int i = 0; i < 5; i++) rows.Add(Row.Bone());
                return;
            }
            if (App.StartupItems.Count == 0)
            {
                rows.Add(Row.EmptyState(Tk.IcPower, "Ningún programa arranca con Windows.", null, false));
                return;
            }
            for (int g = 0; g < Groups.Length; g++)
            {
                List<StartupItem> items = new List<StartupItem>();
                foreach (StartupItem it in App.StartupItems)
                {
                    int og;
                    if (groupOf.TryGetValue(it, out og) && og == g) items.Add(it);
                }
                if (items.Count == 0) continue;
                Row head = Row.Section(Groups[g], null);
                if (g == 0)
                {
                    bool any = false;
                    foreach (StartupItem it in items) if (it.Enabled) any = true;
                    head.Button = "Desactivar sugeridos";
                    head.ButtonKind = BtnKind.Secondary;
                    head.Disabled = !any || !App.CanChange;
                }
                rows.Add(head);
                foreach (StartupItem it in items)
                {
                    string line;
                    Copy.StartupGroup(it, out line);
                    Row r = Row.Item(RowKey(it), Copy.StartupName(it), line);
                    r.Data = it;
                    r.Expandable = true;
                    if (it.Locked)
                    {
                        r.Trail = Trail.Lock;
                        r.Tip = Copy.LockTip;
                        r.Dim = true;
                    }
                    else
                    {
                        r.Trail = Trail.Toggle;
                        r.On = it.Enabled;
                        r.Disabled = !App.CanChange;
                    }
                    string err;
                    if (errors.TryGetValue(r.Id, out err)) r.Error = err;
                    rows.Add(r);
                }
            }
        }

        private bool SetProgram(StartupItem it, bool enabled, string rowId)
        {
            if (Ui.Static) return false;
            string err = StartupManager.SetEnabled(it, enabled);
            if (err != null)
            {
                errors[rowId] = Lang.F("No se pudo cambiar: {0}", Copy.Reason(err));
                Logger.Warn("Arranque: {0}: {1}", it.Name, err);
                return false;
            }
            errors.Remove(rowId);
            return true;
        }

        private void OnToggled(Row r)
        {
            StartupItem it = r.Data as StartupItem;
            if (it == null) return;
            bool want = r.On;
            if (!SetProgram(it, want, r.Id)) { Rebuild(); return; }
            string name = Copy.StartupName(it);
            App.ToastMsg(want ? Lang.F("{0} vuelve a arrancar con Windows", name) : Lang.F("{0} ya no arranca con Windows", name), "Deshacer", () =>
            {
                SetProgram(it, !want, RowKey(it));
                Rebuild();
            });
            App.NotifyData();
        }

        private void DisableSuggested()
        {
            if (App.StartupItems == null || Ui.Static || !App.CanChange) return;
            List<StartupItem> changed = new List<StartupItem>();
            foreach (StartupItem it in App.StartupItems)
            {
                int g;
                if (!groupOf.TryGetValue(it, out g) || g != 0 || !it.Enabled) continue;
                if (SetProgram(it, false, RowKey(it))) changed.Add(it);
            }
            App.NotifyData();
            if (changed.Count == 0) return;
            App.ToastMsg(Copy.N(changed.Count, "{0} programa ya no arranca con Windows", "{0} programas ya no arrancan con Windows"), "Deshacer", () =>
            {
                foreach (StartupItem it in changed) SetProgram(it, true, RowKey(it));
                App.NotifyData();
            });
        }

        // ------------------------------------------------------------------ servicios

        private void BuildServices(List<Row> rows)
        {
            rows.Add(Intro("En manual, el servicio se inicia solo cuando su programa lo necesita. Cambiar el modo no para uno que ya está en ejecución: " +
                            "despliega la fila y pulsa «Detener ahora»."));
            if (App.ServiceItems == null)
            {
                if (App.StartupFailed) rows.Add(Row.EmptyState(Tk.IcWarning, "No se pudo leer la lista.", "Reintentar", true));
                else for (int i = 0; i < 5; i++) rows.Add(Row.Bone());
                return;
            }
            List<ServiceItem> open = new List<ServiceItem>(), locked = new List<ServiceItem>();
            foreach (ServiceItem s in App.ServiceItems)
            {
                if (s.Locked && !Copy.IsOfficeService(s)) locked.Add(s); else open.Add(s);
            }
            if (open.Count == 0 && locked.Count == 0)
            {
                rows.Add(Row.EmptyState(Tk.IcPower, "No hay servicios de terceros que arranquen solos.", null, false));
                return;
            }
            foreach (ServiceItem s in open) rows.Add(ServiceRow(s));
            if (locked.Count > 0)
            {
                rows.Add(Row.Disclose("locked", Copy.N(locked.Count, "{0} servicio protegido: drivers, audio, seguridad y anti-cheat.", "{0} servicios protegidos: drivers, audio, seguridad y anti-cheat."), showLocked));
                if (showLocked)
                {
                    foreach (ServiceItem s in locked)
                    {
                        Row r = Row.Item(null, string.IsNullOrEmpty(s.Display) ? s.Name : s.Display, null);
                        r.Meta = s.Running ? "En ejecución" : "Detenido";
                        r.Dim = true;
                        r.Static = true;
                        rows.Add(r);
                    }
                }
            }
        }

        private Row ServiceRow(ServiceItem s)
        {
            string id = "svc-" + s.Name;
            Row r = Row.Item(id, string.IsNullOrEmpty(s.Display) ? s.Name : s.Display, Copy.ServiceLine(s));
            r.Data = s;
            if (Copy.IsOfficeService(s))
            {
                // Office se gestiona en Apps: aquí la fila solo enlaza.
                r.Id = "svc-office";
                r.Clickable = true;
                return r;
            }
            r.Expandable = true;
            r.Note = s.Running ? "En ejecución" : "Detenido";
            if (working.Contains(id)) r.Busy = true;
            else if (s.Start == 2 || s.Start == 3)
            {
                r.Trail = Trail.Segmented;
                r.Segs = Modes;
                r.SegAction = ModeAct;
                r.Seg = s.Start == 3 ? 1 : 0;
                r.Disabled = !App.CanChange;
            }
            else r.Note = Services.Describe(s.Start, s.Delayed);
            string err;
            if (errors.TryGetValue(id, out err)) r.Error = err;
            return r;
        }

        private void OnSegChanged(Row r)
        {
            ServiceItem s = r.Data as ServiceItem;
            if (s == null) return;
            SetService(s, r.Seg == 1, true);
        }

        /// <summary>Cambia el modo de inicio de un servicio en segundo plano (sc tarda unas décimas) y avisa con opción de deshacer.</summary>
        private void SetService(ServiceItem s, bool manual, bool offerUndo)
        {
            if (Ui.Static || App.Busy) { Rebuild(); return; }
            string id = "svc-" + s.Name;
            string name = string.IsNullOrEmpty(s.Display) ? s.Name : s.Display;
            working.Add(id);
            Rebuild();
            string err = null;
            App.RunRead("servicio " + s.Name, () => { err = StartupManager.SetServiceManual(s, manual); }, error =>
            {
                working.Remove(id);
                if (error != null) err = error.Message;
                if (err != null)
                {
                    errors[id] = Lang.F("No se pudo cambiar: {0}", Copy.Reason(err));
                    Logger.Warn("Servicio {0}: {1}", s.Name, err);
                }
                else
                {
                    errors.Remove(id);
                    // Pasar a manual no para lo que ya está en marcha: si sigue en ejecución, el aviso ofrece detenerlo.
                    if (offerUndo && manual && s.Running)
                        App.ToastMsg(Lang.F("{0} pasa a manual y sigue en marcha", name), "Detener ahora", () => RunService(s, true));
                    else if (offerUndo)
                        App.ToastMsg(manual ? Lang.F("{0} pasa a inicio manual", name) : Lang.F("{0} vuelve a inicio automático", name), "Deshacer", () => SetService(s, !manual, false));
                }
                App.NotifyData();
            });
        }

        /// <summary>
        /// Detiene o inicia un servicio en el momento. No cambia cómo arranca con Windows: eso lo decide Automático / Manual.
        /// </summary>
        private void RunService(ServiceItem s, bool stop)
        {
            if (s == null || Ui.Static || App.Busy || !App.CanChange) return;
            string id = "svc-" + s.Name;
            if (working.Contains(id)) return;
            string name = string.IsNullOrEmpty(s.Display) ? s.Name : s.Display;
            working.Add(id);
            Rebuild();
            string err = null;
            App.RunRead("servicio " + s.Name, () => { err = stop ? StartupManager.StopService(s) : StartupManager.StartService(s); }, error =>
            {
                working.Remove(id);
                if (error != null) err = Lang.F("Windows rechazó la orden: {0}", error.Message);
                if (err != null)
                {
                    errors[id] = Lang.Text(stop ? "No se pudo detener." : "No se pudo iniciar.", err);
                    Logger.Warn("Servicio {0}: {1}", s.Name, err);
                }
                else
                {
                    errors.Remove(id);
                    if (stop) App.ToastMsg(Lang.F(s.Start == 2 ? "{0} detenido hasta el próximo arranque" : "{0} detenido", name), "Iniciar", () => RunService(s, false));
                    else App.ToastMsg(Lang.F("{0} iniciado", name));
                }
                App.NotifyData();
            });
        }

        /// <summary>Para las capturas: despliega el primer servicio que se puede cambiar.</summary>
        internal void ExpandFirstServiceForShot()
        {
            if (App.ServiceItems == null) return;
            foreach (ServiceItem s in App.ServiceItems)
            {
                if (s.Locked || Copy.IsOfficeService(s)) continue;
                List.ExpandedId = "svc-" + s.Name;
                Rebuild();
                return;
            }
        }

        private void FillDetail(Row r)
        {
            List<Detail> d = new List<Detail>();
            StartupItem it = r.Data as StartupItem;
            ServiceItem s = r.Data as ServiceItem;
            if (it != null)
            {
                d.Add(Detail.KeyValue("Origen", it.Source));
                d.Add(Detail.KeyValue("Comando", it.Command));
            }
            else if (s != null)
            {
                d.Add(Detail.KeyValue("Servicio", s.Name));
                d.Add(Detail.KeyValue("Ruta", s.Path));
                d.Add(Detail.KeyValue("Arranque", Services.Describe(s.Start, s.Delayed)));
                d.Add(Detail.KeyValue("Estado", s.Running ? (s.Start == 3 ? "En ejecución hasta que lo detengas o reinicies" : "En ejecución") : "Detenido"));
                // Automático / Manual decide cómo arranca; esto lo para o lo inicia en el momento.
                if (App.CanChange && !s.Locked && !Copy.IsOfficeService(s) && !working.Contains("svc-" + s.Name))
                {
                    r.Links = new List<RowAction>();
                    r.Links.Add(s.Running ? new RowAction("svc-stop", "Detener ahora") : new RowAction("svc-start", "Iniciar ahora"));
                }
            }
            r.Details = d;
        }
    }
}
