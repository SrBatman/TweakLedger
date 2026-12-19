using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Windows.Forms;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Inicio (ux-spec 3, visual-spec 7.1): un bloque de estado con una sola acción principal, los siguientes
    /// pasos dentro de la app, lo que solo se puede hacer a mano y tres líneas desplegables.
    /// </summary>
    internal sealed class PageInicio : Page
    {
        private readonly FIconButton more;
        private readonly HashSet<string> open = new HashSet<string>();
        private readonly List<Advice> advice = new List<Advice>();
        private SystemReport adviceFor;
        private int adviceStamp;

        public PageInicio(MainForm app)
            : base(app, "inicio", "Inicio", "El estado de tu PC para jugar", Tk.IcHome)
        {
            more = new FIconButton(Tk.IcMore, Tk.IconM, "Más opciones");
            more.Click += (s, e) => App.OpenMenu(more,
                new[] { "Analizar de nuevo", "Guardar informe…" },
                new Action[] { () => App.StartAnalysis(), SaveReport });
            UseSlot(more, Tk.BtnM);

            List.Action += OnAction;
            List.RowClicked += OnRowClicked;
            List.DisclosureClicked += r => { if (!open.Remove(r.Id)) open.Add(r.Id); Rebuild(); };
            List.Expanding += FillDetail;
        }

        public override void Shown() { Rebuild(); }
        public override void DataChanged() { Rebuild(); }

        /// <summary>Solo para las capturas: despliega el primer elemento manual y "Tu equipo".</summary>
        public void ExpandForShot(bool on)
        {
            open.Clear();
            List.ExpandedId = null;
            if (on)
            {
                open.Add("pc");
                Classify();
                for (int i = 0; i < advice.Count; i++)
                    if (advice[i].Section == 0 && advice[i].Steps.Count > 0) { List.ExpandedId = "advice-" + i; break; }
            }
            Rebuild();
        }

        /// <summary>Solo para las capturas: despliega el primer aviso que se explica en la página Equipo.</summary>
        public void ExpandEquipForShot()
        {
            open.Clear();
            Classify();
            for (int i = 0; i < advice.Count; i++)
            {
                if (advice[i].Section != 0 || advice[i].Go != EquipmentReport.PageKey) continue;
                List.ExpandedId = "advice-" + i;
                Rebuild();
                List.EnsureVisible(List.Find("advice-" + i));
                return;
            }
        }

        public void OpenMenuForShot()
        {
            App.OpenMenu(more, new[] { "Analizar de nuevo", "Guardar informe…" }, new Action[] { null, null });
        }
        public override void Reload() { App.StartAnalysis(); }

        public override void BusyChanged()
        {
            base.BusyChanged();
            Rebuild();
        }

        // ------------------------------------------------------------------ estado del bloque principal (ux-spec 3.3)

        private sealed class Hero
        {
            public string Headline, Line, Top, Lead, Button, ButtonId, Link, LinkId;
            public bool Busy, Active, Disabled, NoScore;
        }

        private bool FirstRun()
        {
            return App.AppliedAt.Count == 0 && App.Recall("firstApplyDone", null) == null && App.Recall("firstRunDone", null) == null;
        }

        private Hero HeroState()
        {
            Hero h = new Hero();
            int active, available;
            App.Score(out active, out available);
            if (App.Analyzing && App.Report == null)
            {
                h.Headline = "Analizando tu PC…";
                h.Line = "Hardware, Windows, red y juegos.";
                h.Button = "Aplicar recomendados";
                h.Busy = true;
                h.NoScore = true;
                h.Disabled = true;
                return h;
            }
            if (App.Report == null)
            {
                h.Headline = "No se pudo analizar el equipo.";
                h.Line = "El resto de las páginas sigue funcionando.";
                h.Button = "Reintentar";
                h.ButtonId = "analyze";
                h.NoScore = true;
                return h;
            }
            if (App.Boost.Active)
            {
                h.Headline = "Game Boost está activo";
                h.Line = App.Boost.ActiveSummary();
                h.Button = "Desactivar Game Boost";
                h.ButtonId = "boost-off";
                h.Active = true;
                h.Disabled = App.Busy || !App.CanChange;
                return h;
            }
            if (App.Busy && App.BatchTotal > 0)
            {
                h.Headline = "Aplicando ajustes…";
                h.Line = App.BatchStep + " de " + App.BatchTotal + " · " + App.BatchTitle;
                h.Button = "Aplicar recomendados";
                h.Busy = true;
                h.Disabled = true;
                return h;
            }
            List<Tweak> pending = App.PendingRecommended();
            List<Tweak> drifted = App.Drifted();
            if (drifted.Count > 0 || (pending.Count > 0 && FirstRun()))
            {
                List<Tweak> shown;
                if (drifted.Count > 0)
                {
                    // Cualquier ajuste que TweakLedger activó y Windows deshizo, sea recomendado u opcional.
                    shown = drifted;
                    h.Headline = Copy.N(drifted.Count, "{0} ajuste que activaste se desactivó", "{0} ajustes que activaste se desactivaron");
                    h.Line = "Puede pasar tras actualizar Windows o un driver, o al reconectar un dispositivo.";
                    h.Button = "Volver a aplicar";
                    h.ButtonId = "reapply";
                }
                else
                {
                    shown = pending;
                    h.Headline = Copy.N(pending.Count, "{0} ajuste recomendado por aplicar", "{0} ajustes recomendados por aplicar");
                    h.Line = "Son reversibles: TweakLedger guarda el valor original de cada cambio.";
                    h.Button = "Aplicar recomendados";
                    h.ButtonId = "apply-rec";
                }
                h.Link = "Ver ajustes";
                h.LinkId = "see";
                h.Lead = drifted.Count > 0 ? "Se desactivaron:" : TopPrefix;
                StringBuilder top = new StringBuilder(h.Lead + " ");
                for (int i = 0; i < Math.Min(3, shown.Count); i++)
                {
                    if (i > 0) top.Append(" · ");
                    top.Append(Meta.Title(shown[i]));
                }
                if (shown.Count > 3) top.Append(" · y " + (shown.Count - 3) + " más");
                h.Top = top.ToString();
                h.Disabled = App.Busy || !App.CanChange;
                return h;
            }
            h.Headline = "Todo listo para jugar";
            h.Line = active + " de " + available + " ajustes recomendados activos.";
            h.Button = "Activar Game Boost";
            h.ButtonId = "boost-on";
            if (active < available)
            {
                h.Link = Copy.N(available - active, "Ver {0} ajuste sin activar", "Ver {0} ajustes sin activar");
                h.LinkId = "see";
            }
            h.Disabled = App.Busy || !App.CanChange;
            return h;
        }

        private const string TopPrefix = "Lo más importante:";

        private int HeroTextHeight(Hero h, int w)
        {
            int y = Math.Min(Gfx.WrapH(h.Headline, Tk.FTitle, w), Tk.S(Tk.TitleH) * 2);
            y += Tk.S(4) + Math.Min(Gfx.WrapH(h.Line, Tk.FBody, w), Tk.S(34));
            if (h.Top != null) y += Tk.S(10) + Math.Min(Gfx.WrapH(h.Top, Tk.FBody, w), Tk.S(34));
            return y;
        }

        private int ActionsWidth(Hero h)
        {
            int w = Kit.ButtonWidth(h.Button, BtnKind.Primary, Tk.BtnL);
            if (h.Link != null) w += Kit.ButtonWidth(h.Link, BtnKind.Link, 0) + Tk.S(16);
            return w;
        }

        private bool Stacked(int cw) { return cw < Tk.S(820); }

        private int MeasureHero(int cw)
        {
            Hero h = HeroState();
            if (!Stacked(cw)) return Tk.S(Tk.HeroMinH);
            int textW = cw - Tk.S(176) - Tk.S(Tk.CardPad);
            return Math.Max(Tk.S(Tk.HeroMinH), Tk.S(Tk.CardPad) + HeroTextHeight(h, textW) + Tk.S(16) + Tk.S(Tk.BtnL) + Tk.S(Tk.CardPad));
        }

        private void DrawHero(Im im, Rectangle r)
        {
            Graphics g = im.G;
            Hero h = HeroState();
            if (h.Active) Kit.ContainerActive(g, r); else Kit.Container(g, r);

            // anillo de puntuación: el par "activos de disponibles", nunca un porcentaje
            int active, available;
            App.Score(out active, out available);
            int ring = Tk.S(96), stroke = Tk.S(6);
            RectangleF box = new RectangleF(r.X + Tk.S(36) + stroke / 2f, r.Y + Tk.S(24) + stroke / 2f, ring - stroke, ring - stroke);
            using (Pen track = new Pen(Tk.BorderDefault, stroke)) g.DrawEllipse(track, box);
            if (h.Busy)
            {
                using (Pen p = new Pen(Tk.AccentText, stroke))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    g.DrawArc(p, box, im.Spin() * 360f - 90f, 90f);
                }
            }
            else if (!h.NoScore && available > 0 && active > 0)
            {
                using (Pen p = new Pen(Tk.Accent, stroke))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    g.DrawArc(p, box, -90f, 360f * active / available);
                }
            }
            int rx = r.X + Tk.S(36), ry = r.Y + Tk.S(24);
            if (h.NoScore) Kit.Bone(g, rx + (ring - Tk.S(40)) / 2, ry + (ring - Tk.S(12)) / 2, Tk.S(40), Tk.S(12), Tk.R4);
            else
            {
                using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
                using (SolidBrush b = new SolidBrush(Tk.T1))
                {
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(active.ToString(), Tk.FHero, b, new RectangleF(rx, ry + Tk.S(19), ring, Tk.S(44)), sf);
                }
                Gfx.Center(g, "de " + available, Tk.FCap, Tk.T3, rx, ry + Tk.S(58), ring, Tk.S(16));
            }
            Gfx.WrapCenter(g, "ajustes recomendados activos", Tk.FCap, Tk.T3, r.X + Tk.S(24), r.Y + Tk.S(128), Tk.S(120), Tk.S(32));

            // texto y acciones
            bool stacked = Stacked(r.Width);
            int actionsW = ActionsWidth(h);
            int tx = r.X + Tk.S(176);
            int textW = stacked ? r.Right - Tk.S(Tk.CardPad) - tx : r.Right - Tk.S(Tk.CardPad) - actionsW - Tk.S(24) - tx;
            int textH = HeroTextHeight(h, textW);
            int ty = stacked ? r.Y + Tk.S(Tk.CardPad) : r.Y + (r.Height - textH) / 2;
            int hh = Math.Min(Gfx.WrapH(h.Headline, Tk.FTitle, textW), Tk.S(Tk.TitleH) * 2);
            Gfx.Wrap(g, h.Headline, Tk.FTitle, Tk.T1, tx, ty, textW, hh);
            ty += hh + Tk.S(4);
            int lh = Math.Min(Gfx.WrapH(h.Line, Tk.FBody, textW), Tk.S(34));
            Gfx.Wrap(g, h.Line, Tk.FBody, Tk.T2, tx, ty, textW, lh);
            ty += lh;
            if (h.Top != null)
            {
                ty += Tk.S(10);
                int th = Math.Min(Gfx.WrapH(h.Top, Tk.FBody, textW), Tk.S(34));
                Gfx.Wrap(g, h.Top, Tk.FBody, Tk.T2, tx, ty, textW, th);
                Gfx.Left(g, h.Lead ?? TopPrefix, Tk.FBody, Tk.T3, tx, ty, Gfx.W(h.Lead ?? TopPrefix, Tk.FBody) + Tk.S(2), Gfx.LineH(Tk.FBody));
                ty += th;
            }
            int bh = Tk.S(Tk.BtnL), bw = Kit.ButtonWidth(h.Button, BtnKind.Primary, Tk.BtnL);
            int by = stacked ? ty + Tk.S(16) : r.Y + (r.Height - bh) / 2;
            int bx = r.Right - Tk.S(Tk.CardPad) - bw;
            im.Button("hero", new Rectangle(bx, by, bw, bh), h.Button, h.Active ? BtnKind.Secondary : BtnKind.Primary,
                      !h.Disabled && h.ButtonId != null, false, im.Locked ? Copy.BusyTip : null);
            if (h.Link != null)
            {
                int lw = Kit.ButtonWidth(h.Link, BtnKind.Link, 0);
                im.Link("hero-link", bx - Tk.S(16) - lw, by, bh, h.Link, true);
            }
        }

        // ------------------------------------------------------------------ filas

        private void Classify()
        {
            // La lista se rehace con cada análisis y cuando cambia lo que cuentan los avisos (la marca de BIOS elegida, una sesión de juego nueva).
            if (adviceFor == App.Report && adviceStamp == App.AdviceStamp) return;
            adviceFor = App.Report;
            adviceStamp = App.AdviceStamp;
            advice.Clear();
            if (App.Report == null) return;
            foreach (Finding f in App.Report.Findings)
            {
                Advice a = Copy.Classify(f, App.Report);
                if (a.Section >= 0) advice.Add(a);
            }
        }

        private void Rebuild()
        {
            Classify();
            List<Row> rows = new List<Row>();
            rows.Add(Row.Block("hero", MeasureHero, DrawHero, "hero-link", "hero"));

            if (App.Report != null)
            {
                List<Row> next = NextSteps();
                if (next.Count > 0)
                {
                    rows.Add(Row.Section("Siguientes pasos", null));
                    rows.AddRange(next);
                }
                List<Row> manual = new List<Row>(), tips = new List<Row>(), passed = new List<Row>();
                for (int i = 0; i < advice.Count; i++)
                {
                    Advice a = advice[i];
                    Row r = Row.Item("advice-" + i, a.Title, a.Section == 2 ? null : a.Line);
                    r.Data = a;
                    if (a.Section == 0)
                    {
                        r.Prefix = a.Severity;
                        r.PrefixTone = a.Severity == "Crítico" ? Tone.Danger : Tone.Warning;
                        if (a.Place != null) r.Tag(a.Place, Tone.Neutral);
                        // Se despliega si hay algo que enseñar: pasos, el texto completo o el enlace a la página Equipo.
                        r.Expandable = a.Steps.Count > 0 || !string.IsNullOrEmpty(a.Full) || a.Go == EquipmentReport.PageKey;
                        r.Static = !r.Expandable;
                        manual.Add(r);
                    }
                    else if (a.Section == 1)
                    {
                        r.Expandable = !string.IsNullOrEmpty(a.Full) && a.Full != a.Line;
                        r.Static = !r.Expandable;
                        tips.Add(r);
                    }
                    else
                    {
                        r.Lead = Lead.Glyph;
                        r.Glyph = Tk.IcCheck;
                        r.GlyphTone = Tone.Success;
                        r.Static = true;
                        passed.Add(r);
                    }
                }
                if (manual.Count > 0)
                {
                    Row head = Row.Section("Por hacer a mano", null);
                    head.Right = "TweakLedger no puede hacerlo por ti";
                    rows.Add(head);
                    rows.AddRange(manual);
                }
                if (tips.Count > 0)
                {
                    rows.Add(Row.Disclose("tips", "Consejos (" + tips.Count + ")", open.Contains("tips")));
                    if (open.Contains("tips")) rows.AddRange(tips);
                }
                if (passed.Count > 0)
                {
                    rows.Add(Row.Disclose("passed", "Comprobaciones correctas (" + passed.Count + ")", open.Contains("passed")));
                    if (open.Contains("passed")) rows.AddRange(passed);
                }
                rows.Add(Row.Disclose("pc", "Tu equipo", open.Contains("pc")));
                if (open.Contains("pc")) rows.Add(Row.Block("pc-grid", MeasureGrid, DrawGrid));
            }
            List.SetRows(rows);
        }

        /// <summary>Hasta tres filas, en orden de prioridad, solo cuando su dato ya está medido (ux-spec 3.4).</summary>
        private List<Row> NextSteps()
        {
            List<Row> l = new List<Row>();
            if (App.StartupItems != null)
            {
                int n = 0;
                foreach (StartupItem it in App.StartupItems)
                {
                    string line;
                    if (Copy.StartupGroup(it, out line) == 0) n++;
                }
                if (n > 0) l.Add(Step("arranque", "Revisa qué arranca con Windows", Copy.N(n, "{0} programa que conviene desactivar", "{0} programas que conviene desactivar")));
            }
            if (App.CleanScanned && App.CleanTargets != null)
            {
                long total = 0;
                foreach (CleanTarget t in App.CleanTargets)
                {
                    long v;
                    if (Meta.CleanDefault(t) && App.CleanSizes.TryGetValue(t.Id, out v) && v > 0) total += v;
                }
                if (total >= 1L << 30) l.Add(Step("limpieza", "Libera espacio en disco", Copy.Size(total) + " recuperables"));
            }
            if (App.AppList != null)
            {
                int n = 0;
                foreach (AppxInfo a in App.AppList) if (a.Recommended && !a.Locked) n++;
                if (n > 0) l.Add(Step("apps", "Quita apps que no usas", Copy.N(n, "{0} app preinstalada sugerida", "{0} apps preinstaladas sugeridas")));
            }
            if (App.OfficeInfo != null && App.OfficeInfo.Installed && App.OfficeLevel == 0)
                l.Add(Step("office", "Office trabaja siempre de fondo", "Puedes dejarlo en reposo"));
            if (l.Count > 3) l.RemoveRange(3, l.Count - 3);
            return l;
        }

        private static Row Step(string id, string title, string fact)
        {
            Row r = Row.Item("step-" + id, title, null);
            r.Fact = fact;
            r.Clickable = true;
            return r;
        }

        private void OnRowClicked(Row r)
        {
            if (r.Id == "step-arranque") App.Navigate(App.Arranque.Key);
            else if (r.Id == "step-limpieza") App.Navigate(App.Limpieza.Key);
            else if (r.Id == "step-apps") { App.Navigate(App.Apps.Key); App.Apps.ShowTab(0); }
            else if (r.Id == "step-office") { App.Navigate(App.Apps.Key); App.Apps.ShowTab(1); }
        }

        private void OnAction(Row r, string id)
        {
            if (id == "hero")
            {
                Hero h = HeroState();
                if (h.ButtonId == "apply-rec") App.ApplyRecommended();
                else if (h.ButtonId == "reapply") App.ReapplyDrifted();
                else if (h.ButtonId == "boost-on") App.Boost.Activate();
                else if (h.ButtonId == "boost-off") App.Boost.Deactivate();
                else if (h.ButtonId == "analyze") App.StartAnalysis();
            }
            else if (id == "hero-link") App.Navigate(App.Optimizar.Key);
            else if (id == "copy")
            {
                Advice a = r.Data as Advice;
                if (a == null) return;
                StringBuilder sb = new StringBuilder(a.Title);
                sb.AppendLine();
                for (int i = 0; i < a.Steps.Count; i++) sb.AppendLine((i + 1) + ". " + a.Steps[i]);
                if (a.Note != null) sb.AppendLine(a.Note);
                if (a.Caveat != null) sb.AppendLine(a.Caveat);
                if (a.Verify != null) sb.AppendLine(a.Verify);
                MainForm.CopyText(sb.ToString());
                App.ToastMsg("Pasos copiados");
            }
            else if (id == "go")
            {
                // El aviso se explica con detalle en otra página (Equipo): se abre con su fila desplegada.
                Advice a = r.Data as Advice;
                if (a == null || a.Go != EquipmentReport.PageKey) return;
                App.Navigate(App.Equipo.Key);
                App.Equipo.Reveal(a.GoAnchor);
            }
        }

        private void FillDetail(Row r)
        {
            Advice a = r.Data as Advice;
            if (a == null) return;
            List<Detail> d = new List<Detail>();
            if (a.Steps.Count > 0)
            {
                for (int i = 0; i < a.Steps.Count; i++) d.Add(Detail.Step(i + 1, a.Steps[i]));
                if (a.Note != null) d.Add(Detail.Para(a.Note));
                if (a.Caveat != null) d.Add(Detail.Para(a.Caveat));
                if (a.Verify != null) d.Add(Detail.Para(a.Verify));
                r.Links = new List<RowAction>();
                r.Links.Add(new RowAction("copy", "Copiar pasos"));
            }
            else
            {
                r.Links = null;
                foreach (string para in (a.Full ?? "").Replace("\r", "").Split('\n'))
                    if (para.Trim().Length > 0) d.Add(Detail.Para(para.Trim()));
                // El primer párrafo suele ser la frase que ya se lee como segunda línea de la fila. Si debajo hay algo más
                // (otros párrafos o el enlace a Equipo), la lista lo omite mientras esa línea quepa entera; si es lo único
                // que hay, se queda: es el texto completo del consejo.
                if (d.Count > 0 && d[0].A == r.Sub && (d.Count > 1 || a.Go == EquipmentReport.PageKey)) d[0].Echo = true;
            }
            if (a.Go == EquipmentReport.PageKey)
            {
                if (r.Links == null) r.Links = new List<RowAction>();
                r.Links.Add(new RowAction("go", "Ver en Equipo"));
            }
            r.Details = d;
        }

        // ------------------------------------------------------------------ Tu equipo (visual-spec 5.19)

        private List<string[]> Specs()
        {
            List<string[]> l = new List<string[]>();
            SystemReport rp = App.Report;
            if (rp == null) return l;
            Add(l, "Procesador", Clean(rp.Cpu).Replace(" (", " · ").Replace(" / ", ", ").TrimEnd(')'));
            Add(l, "Tarjeta gráfica", string.IsNullOrEmpty(rp.GpuDriver) ? rp.Gpu : rp.Gpu + " · driver " + rp.GpuDriver);
            Add(l, "Memoria", (rp.Ram ?? "").Replace(" @ ", " a "));
            StringBuilder mon = new StringBuilder();
            if (rp.DisplayList != null)
            {
                List<DisplayInfo> ds = new List<DisplayInfo>(rp.DisplayList);
                ds.Sort((a, b) => b.Primary.CompareTo(a.Primary));
                foreach (DisplayInfo d in ds)
                {
                    if (mon.Length > 0) mon.Append(" · ");
                    mon.Append(d.Width + " × " + d.Height + " a " + d.Hz + " Hz");
                }
            }
            Add(l, "Monitores", mon.ToString());
            if (rp.Nic != null) Add(l, "Red", Clean(rp.Nic.Description) + " · " + (rp.Nic.SpeedBps / 1000000) + " Mbps");
            StringBuilder disks = new StringBuilder();
            foreach (string part in (rp.Disks ?? "").Split('|'))
            {
                string p = part.Trim();
                int par = p.IndexOf(" (", StringComparison.Ordinal);
                if (par > 0) p = p.Substring(0, par);
                if (p.Length == 0) continue;
                if (disks.Length > 0) disks.Append(" · ");
                disks.Append(p);
            }
            Add(l, "Discos", disks.ToString());
            Add(l, "Windows", Clean(rp.Os));
            Add(l, "Plan de energía", rp.PowerPlan);
            Add(l, "Fortnite", rp.FortniteDir);
            Add(l, "Valorant", rp.ValorantDir);
            return l;
        }

        private static string Clean(string s)
        {
            s = (s ?? "").Replace("8-Core Processor", "").Replace("(R)", "").Replace("(TM)", "").Trim();
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            return s;
        }

        private static void Add(List<string[]> l, string label, string value)
        {
            if (!string.IsNullOrEmpty(value) && value.Trim().Length > 0) l.Add(new[] { label, value.Trim() });
        }

        private int MeasureGrid(int cw) { return ((Specs().Count + 1) / 2) * Tk.S(Tk.KvCellH); }

        private void DrawGrid(Im im, Rectangle r)
        {
            Graphics g = im.G;
            List<string[]> specs = Specs();
            Kit.Container(g, r);
            int half = r.Width / 2, ch = Tk.S(Tk.KvCellH);
            int rowsN = (specs.Count + 1) / 2;
            Gfx.VLine(g, Tk.BorderSubtle, r.X + half, r.Y + 1, r.Bottom - 1);
            for (int i = 0; i < specs.Count; i++)
            {
                int cx = r.X + (i % 2) * half, cy = r.Y + (i / 2) * ch;
                int w = half - Tk.S(32);
                Gfx.Left(g, specs[i][0], Tk.FCap, Tk.T3, cx + Tk.S(16), cy + Tk.S(9), w, Tk.S(16));
                Gfx.Left(g, specs[i][1], Tk.FRow, Tk.T1, cx + Tk.S(16), cy + Tk.S(26), w, Tk.S(18));
                if (Gfx.W(specs[i][1], Tk.FRow) > w) im.Area("spec" + i, new Rectangle(cx, cy, half, ch), false, specs[i][1]);
            }
            for (int k = 1; k < rowsN; k++) Gfx.HLine(g, Tk.BorderSubtle, r.X + 1, r.Right - 1, r.Y + k * ch);
        }

        // ------------------------------------------------------------------ informe

        private void SaveReport()
        {
            if (Ui.Static || App.Report == null) return;
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Title = "Guardar informe";
                d.Filter = "Texto (*.txt)|*.txt";
                d.FileName = "TweakLedger-informe-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".txt";
                d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (d.ShowDialog(App) != DialogResult.OK) return;
                try
                {
                    StringBuilder sb = new StringBuilder(App.Report.ToText());
                    sb.AppendLine();
                    sb.AppendLine("==== Estado de los ajustes ====");
                    foreach (Tweak t in App.Tweaks)
                    {
                        if (!MainForm.InOptimizar(t)) continue;
                        TweakState s = App.StateOf(t.Id);
                        string state = s == TweakState.Applied ? (App.Backed.Contains(t.Id) ? "Activo" : "Ya estaba así")
                                     : (s == TweakState.Partial ? "Parcial" : (s == TweakState.NotAvailable ? "No disponible" : (s == TweakState.Unknown ? "Sin verificar" : "Inactivo")));
                        sb.AppendLine("[" + state + "] " + Meta.Title(t) + " (" + Meta.Topic(t) + ", " + Copy.Risk(t.Risk).ToLowerInvariant() + ")");
                    }
                    // Con los permisos normales del usuario: donde elija guardarlo puede haber un enlace que lleve a otro sitio.
                    UTF8Encoding utf8 = new UTF8Encoding(true);
                    List<byte> bytes = new List<byte>(utf8.GetPreamble());
                    bytes.AddRange(utf8.GetBytes(sb.ToString()));
                    UserRights.Write(d.FileName, bytes.ToArray());
                    string folder = Path.GetDirectoryName(d.FileName);
                    App.ToastMsg("Informe guardado", "Abrir carpeta", () => MainForm.OpenFolder(folder));
                }
                catch (Exception ex)
                {
                    Logger.Error("No se pudo guardar el informe: {0}", ex.Message);
                    App.ShowResult(Tone.Danger, "No se pudo guardar el informe. Elige otra carpeta.", false, false);
                }
            }
        }
    }
}
