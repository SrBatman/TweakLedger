using System;
using System.Collections.Generic;
using System.Drawing;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Historial (ux-spec 7, visual-spec 7.7): "Cambios" lista lo que TweakLedger cambió y todavía puede revertir;
    /// "Registro técnico" muestra el registro. Las dos responden a "qué hizo TweakLedger".
    /// </summary>
    internal sealed class PageHistorial : Page
    {
        private sealed class Change
        {
            public string Id, Title;
            public DateTime When;
            public int Values;
            public Tweak Tweak;
        }

        private readonly FSegmented filter;
        private readonly FButton copy, folder;
        private readonly LogView log;
        private readonly List<Change> changes = new List<Change>();
        private bool readFailed;
        private Rectangle moreRect;
        private int noteY;

        public PageHistorial(MainForm app)
            : base(app, "historial", "Historial", "Todo lo que TweakLedger cambió en tu PC, listo para revertir", Tk.IcHistory)
        {
            UseTabs(new[] { "Cambios", "Registro técnico" });
            filter = new FSegmented(new[] { "Todo", "Avisos y errores" }, null);
            copy = new FButton("Copiar registro", BtnKind.Ghost);
            folder = new FButton("Abrir carpeta", BtnKind.Ghost);
            log = new LogView();
            foreach (System.Windows.Forms.Control c in new System.Windows.Forms.Control[] { filter, copy, folder, log })
            {
                c.Visible = false;
                Controls.Add(c);
            }
            filter.SelectedChanged += (s, e) => log.OnlyIssues = filter.Selected == 1;
            copy.Click += (s, e) => { MainForm.CopyText(log.AllText()); App.ToastMsg("Registro copiado"); };
            folder.Click += (s, e) => MainForm.OpenFolder(AppInfo.LogDir);
            log.LoadFiles();

            List.ButtonClicked += r => { Change c = r.Data as Change; if (c != null) App.RevertOne(c.Id, c.Title); };
            List.Expanding += FillDetail;
            List.Action += OnAction;
        }

        /// <summary>Línea nueva del registro (llega ya en el hilo de la interfaz).</summary>
        public void AddLogLine(string line)
        {
            LogEntry e = LogView.Parse(line, DateTime.Now);
            if (e != null) log.Add(e);
        }

        public void ShowLog()
        {
            Tabs.Selected = 1;
            OnTabChanged();
        }

        protected override void OnTabChanged()
        {
            bool logTab = Tabs.Selected == 1;
            ShowList(!logTab);
            filter.Visible = copy.Visible = folder.Visible = log.Visible = logTab;
            Arrange();
            if (!logTab) Rebuild();
        }

        protected override int ArrangeBody(int y)
        {
            if (Tabs.Selected != 1) return y;
            // Fila de 32 px con el filtro a la izquierda y dos botones fantasma a la derecha; debajo, el pozo del registro.
            Size fs = filter.Preferred;
            filter.Place(ColX, y + (Tk.S(32) - fs.Height) / 2, fs.Width, fs.Height);
            int bh = Tk.S(Tk.BtnS), right = ColX + ColW;
            int fw = folder.WidthFor(Tk.BtnS);
            folder.Place(right - fw, y + (Tk.S(32) - bh) / 2, fw, bh);
            int cw = copy.WidthFor(Tk.BtnS);
            copy.Place(right - fw - Tk.S(4) - cw, y + (Tk.S(32) - bh) / 2, cw, bh);
            noteY = y + Tk.S(40);
            int top = noteY + (LogNote ? Tk.S(24) : 0);
            log.SetBounds(ColX, top, ColW, Math.Max(Tk.S(240), Height - top - Tk.S(Tk.BodyPadBottom)));
            return y;
        }

        /// <summary>El registro no se traduce: a quien usa otro idioma se le dice, para que no parezca un descuido.</summary>
        private static bool LogNote { get { return Lang.Current.Code != Lang.Source; } }

        protected override void Render(Graphics g)
        {
            base.Render(g);
            if (Tabs.Selected == 1 && LogNote)
                Gfx.Left(g, "Este registro se escribe siempre en español, sea cual sea el idioma de TweakLedger.", Tk.FCap, Tk.T3, ColX, noteY, ColW, Tk.S(16));
        }

        public override void Shown() { OnTabChanged(); }
        public override void Reload() { App.RefreshStates(null); }
        public override void DataChanged() { if (Visible && Tabs.Selected == 0) Rebuild(); else UpdateCount(); }

        // ------------------------------------------------------------------ cambios

        /// <summary>Un cambio = un id con valores originales guardados. Si el id ya no está en el catálogo se muestra tal cual y se puede revertir igual.</summary>
        private void ReadChanges()
        {
            changes.Clear();
            readFailed = false;
            try
            {
                foreach (KeyValuePair<string, string> kv in Backup.AppliedTweaks())
                {
                    int n = Backup.EntriesFor(kv.Key).Count;
                    if (n == 0) continue;
                    Change c = new Change();
                    c.Id = kv.Key;
                    c.Tweak = App.Find(kv.Key);
                    c.Title = c.Tweak != null ? Meta.Title(c.Tweak) : Meta.TitleOf(kv.Key, kv.Key);
                    c.Values = n;
                    if (!Copy.TryParseStamp(kv.Value, out c.When)) c.When = DateTime.MinValue;
                    changes.Add(c);
                }
                changes.Sort((a, b) => b.When.CompareTo(a.When));
            }
            catch (Exception ex)
            {
                readFailed = true;
                Logger.Error("No se pudo leer el respaldo de cambios: {0}", ex.Message);
            }
        }

        private void UpdateCount()
        {
            int n = 0;
            try { foreach (KeyValuePair<string, string> kv in Backup.AppliedTweaks()) if (Backup.HasEntries(kv.Key)) n++; }
            catch { }
            Tabs.SetCounts(new[] { n > 0 ? n.ToString() : null, null });
        }

        private static int DayGroup(DateTime t)
        {
            DateTime today = DateTime.Today;
            if (t.Date == today) return 0;
            if (t.Date == today.AddDays(-1)) return 1;
            return t.Date > today.AddDays(-7) ? 2 : 3;
        }

        private static readonly string[] DayNames = { "Hoy", "Ayer", "Esta semana", "Anteriores" };

        private void Rebuild()
        {
            ReadChanges();
            Tabs.SetCounts(new[] { changes.Count > 0 ? changes.Count.ToString() : null, null });
            List<Row> rows = new List<Row>();
            if (readFailed) rows.Add(Row.EmptyState(Tk.IcWarning, "No se pudo leer el respaldo de cambios.", "Abrir carpeta", true));
            else if (changes.Count == 0)
                rows.Add(Row.EmptyState(Tk.IcHistory, "Aún no hay cambios. Cuando apliques ajustes aparecerán aquí, listos para revertir.", null, false));
            else
            {
                rows.Add(Row.Block("count", w => Tk.S(32), DrawCountRow, "revert-all", "more"));
                Row intro = Row.Block("intro", w => Tk.S(20), (im, r) =>
                    Gfx.Left(im.G, "TweakLedger guarda el valor original antes de cada cambio. Revertir lo restaura.", Tk.FBody, Tk.T3, r.X, r.Y, r.Width, r.Height));
                intro.GapBefore = 0;
                rows.Add(intro);
                int group = -1;
                foreach (Change c in changes)
                {
                    int g = DayGroup(c.When);
                    if (g != group)
                    {
                        group = g;
                        Row head = Row.Section(DayNames[g], null);
                        if (rows.Count == 2) head.GapBefore = 4;
                        rows.Add(head);
                    }
                    rows.Add(ChangeRow(c, g));
                }
            }
            List.SetRows(rows);
        }

        private void DrawCountRow(Im im, Rectangle r)
        {
            Gfx.Left(im.G, Copy.N(changes.Count, "{0} cambio activo", "{0} cambios activos"), Tk.FRow, Tk.T1, r.X, r.Y, r.Width / 2, r.Height);
            int s = Tk.S(Tk.BtnS), y = r.Y + (r.Height - s) / 2;
            moreRect = new Rectangle(r.Right - s, y, s, s);
            im.IconButton("more", moreRect, Tk.IcMore, Tk.IconM, true, "Más opciones");
            int bw = Kit.ButtonWidth("Revertir todo", BtnKind.Danger, Tk.BtnS);
            im.Button("revert-all", new Rectangle(moreRect.X - Tk.S(8) - bw, y, bw, s), "Revertir todo", BtnKind.Danger,
                      !im.Locked && App.CanChange, false, im.Locked ? Copy.BusyTip : null);
        }

        private Row ChangeRow(Change c, int group)
        {
            string meta = Copy.N(c.Values, "{0} valor guardado", "{0} valores guardados");
            if (c.When != DateTime.MinValue) meta = Lang.F("{0} · {1}", group <= 1 ? Copy.Clock(c.When) : Copy.Day(c.When), meta);
            Row r = Row.Item("chg-" + c.Id, c.Title, meta);
            r.Data = c;
            r.Expandable = true;
            if (App.BusyId == c.Id) r.Busy = true;
            else
            {
                r.Trail = Trail.Button;
                r.Button = "Revertir";
                r.ButtonKind = BtnKind.Ghost;
                r.Disabled = !App.CanChange;
                r.Tip = App.Busy ? Copy.BusyTip : null;
            }
            if (c.Tweak != null)
            {
                TweakState s = App.StateOf(c.Id);
                if (s == TweakState.Applied && App.RebootIds.Contains(c.Id)) r.Tag("Se activa al reiniciar", Tone.Neutral);
                else if (App.States.ContainsKey(c.Id) && s != TweakState.Applied && s != TweakState.Unknown) r.Tag("Ya no está activo", Tone.Warning);
            }
            string err;
            if (App.RowErrors.TryGetValue(c.Id, out err)) { r.Error = err; r.ErrorAction = "Reintentar"; }
            return r;
        }

        private static string KindName(string kind)
        {
            switch (kind)
            {
                case "reg": return "Registro";
                case "regkey": return "Clave nueva";
                case "service": return "Servicio";
                case "task": return "Tarea";
                case BoostAuto.TaskKind: return "Tarea";
                case BoostAuto.CopyKind: return "Copia";
                case "bcd": return "Arranque";
                case "power": return "Energía";
                case "file": return "Archivo";
                case "nvdrs": return "NVIDIA";
                case "display": return "Pantalla";
                case "wmipower": return "Dispositivo";
                case "netshcmd": return "Red";
                case "hibernate": return "Hibernación";
                default: return "Windows";
            }
        }

        private void FillDetail(Row r)
        {
            Change c = r.Data as Change;
            if (c == null) return;
            List<Detail> d = new List<Detail>();
            List<string[]> pairs = new List<string[]>();
            try
            {
                List<UndoEntry> entries = Backup.EntriesFor(c.Id);
                int show = Math.Min(entries.Count, 10);
                for (int i = 0; i < show; i++)
                {
                    UndoEntry e = entries[i];
                    // Una clave nueva no tiene más nombre que el suyo: en Name lleva una nota para el registro.
                    string name = e.Kind == "regkey" ? null : e.Name;
                    string what = (string.IsNullOrEmpty(e.Target) ? "" : e.Target + (string.IsNullOrEmpty(name) ? "" : "\\")) + (name ?? "");
                    string orig = e.Existed ? (string.IsNullOrEmpty(e.Data) ? "(vacío)" : e.Data) : "(no existía)";
                    pairs.Add(new[] { KindName(e.Kind), Lang.F("{0}  =  {1}", what, orig) });
                }
                if (entries.Count > show) pairs.Add(new[] { "", Lang.F("… y {0} más", entries.Count - show) });
            }
            catch (Exception ex) { Ui.Warn("detalle de cambio", ex); }
            d.Add(Detail.Heading("Valores originales guardados"));
            d.Add(Detail.Well(pairs));
            if (c.Tweak == null && Meta.TitleOf(c.Id, null) == null)
                d.Add(Detail.Para("Este cambio lo hizo una versión anterior de TweakLedger. Se puede revertir igual."));
            if (c.Tweak != null && App.States.ContainsKey(c.Id) && App.StateOf(c.Id) != TweakState.Applied && App.StateOf(c.Id) != TweakState.Unknown && MainForm.InOptimizar(c.Tweak))
            {
                r.Links = new List<RowAction>();
                r.Links.Add(new RowAction("reapply", "Activar de nuevo"));
            }
            r.Details = d;
        }

        private void OnAction(Row r, string id)
        {
            Change c = r.Data as Change;
            if (id == "revert-all")
            {
                List<string> ids = new List<string>();
                Dictionary<string, string> titles = new Dictionary<string, string>();
                foreach (Change x in changes) { ids.Add(x.Id); titles[x.Id] = x.Title; }
                App.RevertAll(ids, titles);
            }
            else if (id == "more")
            {
                App.OpenMenuAt(List.RectangleToScreen(moreRect),
                    new[] { "Crear punto de restauración de Windows", "Abrir carpeta de respaldo" },
                    new Action[] { CreateRestorePoint, () => MainForm.OpenFolder(AppInfo.DataDir) });
            }
            else if (id == "empty") MainForm.OpenFolder(AppInfo.DataDir);
            else if (id == "retry" && c != null) { App.RowErrors.Remove(c.Id); App.RevertOne(c.Id, c.Title); }
            else if (id == "reapply" && c != null && c.Tweak != null)
            {
                // "Activar de nuevo" prepara el ajuste y lleva a la revisión, igual que su interruptor en Optimizar.
                if (!App.Staged.ContainsKey(c.Id)) App.ToggleStage(c.Tweak);
                App.ReviewStaged();
            }
        }

        private void CreateRestorePoint()
        {
            if (Ui.Static || App.Busy) return;
            bool ok = false;
            string msg = "";
            App.RunTask("Creando punto de restauración de Windows… Tarda de 1 a 2 minutos.", ctx =>
            {
                ok = RestorePoint.Create(Lang.T("TweakLedger - punto manual"), out msg);
                Logger.Info(msg);
            }, ctx =>
            {
                if (ok)
                {
                    App.Persist("lastRestorePoint", Copy.Stamp(DateTime.Now));
                    App.ShowResult(Tone.Success, "Punto de restauración creado", false, false);
                }
                else App.ShowResult(Tone.Danger, "No se pudo crear el punto de restauración.", false, false);
            });
        }
    }
}
