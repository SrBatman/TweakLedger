using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Equipo: lo que el hardware puede dar y no está dando (memoria mal repartida, perfil de memoria apagado, Resizable BAR),
    /// la guía de BIOS de la marca de la placa, la salud de los discos y la temperatura de la gráfica.
    /// Solo lee: ninguna fila cambia nada del sistema. La única acción, reiniciar para entrar en la BIOS, pide confirmación
    /// y no modifica ningún ajuste.
    /// </summary>
    internal sealed class PageEquipo : Page
    {
        private const string RestartText = "Reiniciar y entrar en la BIOS…";

        private readonly FIconButton refresh;
        private readonly Dictionary<string, string> steps = new Dictionary<string, string>();   // fila -> pasos listos para copiar
        private readonly string[] stops;         // zonas del bloque de BIOS que reciben el foco del teclado
        private EquipmentReport sample;          // datos de ejemplo, solo para las capturas
        private string sampleBrand;              // marca elegida sobre los datos de ejemplo (no se guarda)
        private string pending;                  // fila que hay que enseñar en cuanto haya datos
        private bool reading, restarting;
        private Timer live;

        public PageEquipo(MainForm app)
            : base(app, EquipmentReport.PageKey, "Equipo", "Hardware desaprovechado, salud de los discos y temperaturas", Tk.IcDevice)
        {
            refresh = new FIconButton(Tk.IcRefresh, Tk.IconM, "Leer el equipo de nuevo");
            refresh.Click += (s, e) => Reload();
            UseSlot(refresh, Tk.BtnM);

            List<string> z = new List<string>();
            foreach (string id in BiosGuide.Ids) z.Add("brand-" + id);
            z.Add("bios-restart");
            stops = z.ToArray();

            List.Expanding += FillDetail;
            List.Action += OnAction;
        }

        private EquipmentReport Data
        {
            get { return sample ?? (App.Report != null ? App.Report.Equip : null); }
        }

        /// <summary>Marca cuyos menús se muestran: la elegida por el usuario, la detectada o la general.</summary>
        private string Brand(EquipmentReport e)
        {
            if (sample != null) return sampleBrand ?? e.Brand ?? BiosGuide.Other;
            return e.GuideBrand();
        }

        // ------------------------------------------------------------------ ciclo de vida

        public override void Shown() { Rebuild(); SyncLive(); }

        public override void DataChanged() { Rebuild(); SyncLive(); }

        public override void BusyChanged()
        {
            base.BusyChanged();
            List.Invalidate();
        }

        /// <summary>F5 y el botón de la cabecera: vuelve a leer el equipo (sin repetir el análisis completo).</summary>
        public override void Reload()
        {
            if (Ui.Static || reading || sample != null || App.Analyzing) return;
            if (App.Report == null) { App.StartAnalysis(); return; }
            reading = true;
            refresh.Enabled = false;
            HardwareInfo hw = App.Report.Hw;
            EquipmentReport fresh = null;
            App.RunRead("equipo", () => { fresh = EquipmentReport.Detect(hw); }, error =>
            {
                reading = false;
                refresh.Enabled = true;
                if (error != null || fresh == null)
                {
                    App.ToastMsg("No se pudo leer el equipo de nuevo.");
                    return;
                }
                App.SetEquip(fresh);        // avisa a todas las páginas: esta se rehace en DataChanged
                App.ToastMsg("Equipo leído de nuevo");
            });
        }

        /// <summary>Despliega una fila y la deja a la vista (enlaces desde Inicio y desde los avisos). Si aún no hay datos, lo hace al llegar.</summary>
        public void Reveal(string anchor)
        {
            pending = anchor;
            Rebuild();
        }

        /// <summary>Solo para las capturas: datos de ejemplo con los estados de aviso que el equipo real puede no tener.</summary>
        public void SampleForShot(bool on, string brand)
        {
            sample = on ? BuildSample() : null;
            sampleBrand = on ? brand : null;
            pending = null;
            List.ExpandedId = null;
            Rebuild();
            List.ScrollToTop();
        }

        /// <summary>Solo para las capturas: deja a la vista una fila o el bloque de la guía de BIOS.</summary>
        public void ScrollToForShot(string id)
        {
            Row r = List.Find(id);
            if (r != null) List.EnsureVisible(r);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            SyncLive();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && live != null) { live.Stop(); live.Dispose(); live = null; }
            base.Dispose(disposing);
        }

        // ------------------------------------------------------------------ temperatura en vivo

        /// <summary>La temperatura solo se refresca mientras la página está a la vista.</summary>
        private void SyncLive()
        {
            if (Ui.Static || IsDisposed) return;
            EquipmentReport e = Data;
            bool on = Visible && sample == null && e != null && e.Thermals.Count > 0;
            if (on && live == null)
            {
                live = new Timer();
                live.Interval = 2500;
                live.Tick += (s, ev) => LiveTick();
            }
            if (live != null && live.Enabled != on) live.Enabled = on;
        }

        private void LiveTick()
        {
            try
            {
                EquipmentReport e = Data;
                if (e == null || sample != null || !Visible) { SyncLive(); return; }
                List<GpuThermal> now = App.SampleThermals();
                if (now.Count == 0) return;                 // una lectura fallida no borra la última buena
                bool same = now.Count == e.Thermals.Count;
                e.Thermals = now;
                if (!same) { Rebuild(); return; }
                // Las filas se actualizan en su sitio: rehacer la lista cancelaría un clic a medias.
                bool reflow = false;
                for (int i = 0; i < now.Count; i++)
                {
                    Row r = List.Find("gpu-" + i);
                    if (r == null) { Rebuild(); return; }
                    FillThermalRow(r, now[i]);
                    if (r.Expanded) { FillDetail(r); reflow = true; }
                }
                if (reflow) List.Reflow();
                List.Invalidate();
            }
            catch (Exception ex) { Logger.Warn("Temperatura en vivo: {0}", ex.Message); }
        }

        // ------------------------------------------------------------------ acciones

        private void OnAction(Row r, string id)
        {
            if (id == null) return;
            if (id == "empty")
            {
                if (App.Report == null) App.StartAnalysis(); else Reload();
            }
            else if (id == "copy")
            {
                string text;
                if (r == null || r.Id == null || !steps.TryGetValue(r.Id, out text)) return;
                MainForm.CopyText(text);
                App.ToastMsg("Pasos copiados");
            }
            else if (id == "brand")
            {
                Row b = List.Find("bios");
                if (b != null) List.EnsureVisible(b);
            }
            else if (id == "medir") App.Navigate(App.Medir.Key);
            else if (id == "bios-restart") RestartToBios();
            else if (id.StartsWith("brand-", StringComparison.Ordinal)) ChooseBrand(id.Substring(6));
        }

        private void ChooseBrand(string id)
        {
            EquipmentReport e = Data;
            if (e == null || !BiosGuide.Known(id) || id == Brand(e)) return;
            if (sample != null)
            {
                sampleBrand = id;
                Rebuild();
                return;
            }
            App.Persist(EquipmentReport.BrandKey, id);
            App.BrandChanged();     // los pasos de Inicio también cambian; DataChanged rehace esta página
        }

        /// <summary>
        /// Reinicia Windows pidiéndole que abra la configuración de la BIOS. Es un atajo para quien no llega a pulsar la tecla
        /// a tiempo: no cambia ningún ajuste, y nunca ocurre sin que el usuario lo confirme.
        /// </summary>
        private void RestartToBios()
        {
            EquipmentReport e = Data;
            if (Ui.Static || sample != null || restarting || App.Busy || !App.CanChange || e == null || e.Uefi != true) return;
            DialogSpec d = new DialogSpec();
            d.Kind = DialogKind.Danger;
            d.Title = "Reiniciar y entrar en la BIOS";
            d.Body = "Windows se reiniciará y, en lugar de arrancar, el PC abrirá la configuración de la BIOS. Guarda tu trabajo antes de continuar: se cerrarán todas las apps.";
            d.Note("TweakLedger no cambia nada en la BIOS. Si entras y no quieres tocar nada, sal sin guardar y Windows arrancará como siempre.");
            d.Action = "Reiniciar ahora";
            if (!App.Ask(d).Confirmed) return;
            restarting = true;
            List.Invalidate();
            string key = e.GuideFor(Brand(e)).Key, why = null;
            bool ok = false;
            Logger.Info("Reinicio para entrar en la BIOS solicitado por el usuario");
            App.RunRead("reinicio a la BIOS", () => { ok = Firmware.RestartToSetup(5, out why); }, error =>
            {
                restarting = false;
                List.Invalidate();
                if (ok)
                {
                    App.ToastMsg("Windows se reinicia en unos segundos y abrirá la BIOS.");
                    return;
                }
                Logger.Error("Reinicio a la BIOS: {0}", why ?? (error != null ? error.Message : "sin respuesta"));
                App.ShowResult(Tone.Warning, Lang.F("Windows no pudo preparar el reinicio a la BIOS. Reinicia desde el menú Inicio y entra con la tecla de tu placa: {0}.", key), false, false);
            });
        }

        // ------------------------------------------------------------------ filas

        private static string RowFor(EquipmentReport e, string anchor)
        {
            if (anchor == "temps") return e.LastSession != null ? "session" : "gpu-0";
            if (anchor == "disks") return e.Disks.Count > 0 ? "disk-" + e.Disks[0].Number : null;
            return anchor;
        }

        /// <summary>Icono de estado al principio de la fila: 0 bien, 1 consejo, 2 aviso, 3 grave, otro valor = sin dato.</summary>
        private static void Mark(Row r, int level)
        {
            r.Lead = Lead.Glyph;
            switch (level)
            {
                case 0: r.Glyph = Tk.IcSuccess; r.GlyphTone = Tone.Success; break;
                case 1: r.Glyph = Tk.IcInfo; r.GlyphTone = Tone.Info; break;
                case 2: r.Glyph = Tk.IcWarning; r.GlyphTone = Tone.Warning; break;
                case 3: r.Glyph = Tk.IcError; r.GlyphTone = Tone.Danger; break;
                default: r.Glyph = Tk.IcInfo; r.GlyphTone = Tone.Neutral; break;
            }
        }

        private void Rebuild()
        {
            EquipmentReport e = Data;
            string show = null;
            if (e != null && pending != null)
            {
                show = RowFor(e, pending);
                pending = null;
                List.ExpandedId = show;
            }
            steps.Clear();
            List<Row> rows = new List<Row>();
            if (e == null)
            {
                // Sin lectura todavía: o el análisis está en marcha (o a punto de empezar), o falló.
                if (App.Analyzing || (App.Report == null && !App.AnalysisFailed)) for (int i = 0; i < 7; i++) rows.Add(Row.Bone());
                else rows.Add(Row.EmptyState(Tk.IcWarning, "No se pudo leer el equipo.", "Reintentar", true));
                List.SetRows(rows);
                return;
            }

            if (sample != null) rows.Add(Row.Foot("Datos de ejemplo para las capturas: no describen ningún equipo real."));
            // Un disco que avisa es lo más urgente de la página: su sección pasa al principio.
            bool disksFirst = DiskRules.Worst(e.Disks) != null;
            if (disksFirst) AddDisks(rows, e);
            AddHardware(rows, e);
            Row guide = Row.Section("Guía de BIOS", null);
            guide.Right = "Para el perfil de memoria y Resizable BAR";
            rows.Add(guide);
            rows.Add(Row.Block("bios", MeasureBios, DrawBios, stops));
            if (!disksFirst) AddDisks(rows, e);
            AddTemps(rows, e);
            rows.Add(Row.Foot("Esta página solo lee tu equipo: no cambia nada."));
            List.SetRows(rows);
            if (show != null)
            {
                Row r = List.Find(show);
                if (r != null) List.EnsureVisible(r);
            }
        }

        private void AddHardware(List<Row> rows, EquipmentReport e)
        {
            List<Row> l = new List<Row>();
            int todo = 0;

            // Reparto de la memoria entre los canales
            RamAdvice a = e.Ram;
            Row ram = Row.Item("ram-channels", a.Title(), a.Line());
            int level;
            switch (a.Verdict)
            {
                case RamVerdict.Balanced: level = 0; break;
                case RamVerdict.SameChannel:
                case RamVerdict.UnevenFixable: level = 2; break;
                case RamVerdict.Uneven:
                case RamVerdict.Single: level = 1; break;
                default: level = -1; break;
            }
            Mark(ram, level);
            if (level >= 1) todo++;
            ram.Expandable = e.Modules.Count > 0;
            ram.Static = !ram.Expandable;
            l.Add(ram);

            // Perfil de velocidad de la memoria
            RamProfile p = e.Profile;
            Row prof = Row.Item("ram-profile", p.Title(), p.Line(e.Laptop));
            switch (p.State)
            {
                case ProfileState.On: level = 0; break;
                case ProfileState.Off: level = e.Laptop ? 1 : 2; break;
                case ProfileState.Base: level = 1; break;
                default: level = -1; break;
            }
            Mark(prof, level);
            if (level >= 1) todo++;
            if (p.State == ProfileState.Off && !e.Laptop) prof.Tag("BIOS", Tone.Neutral);
            prof.Expandable = p.Configured > 0;
            prof.Static = !prof.Expandable;
            l.Add(prof);

            // Resizable BAR
            RebarInfo b = e.Rebar;
            if (b != null)
            {
                Row bar = Row.Item("rebar", b.Title(), b.Line(e.Laptop));
                switch (b.State)
                {
                    case RebarState.On: level = 0; break;
                    case RebarState.Off: level = (b.Required && !e.Laptop) ? 2 : 1; break;
                    default: level = -1; break;
                }
                Mark(bar, level);
                if (level >= 1) todo++;
                if (b.State == RebarState.Off && !e.Laptop) bar.Tag("BIOS", Tone.Neutral);
                bar.Expandable = b.State == RebarState.On || b.State == RebarState.Off;
                bar.Static = !bar.Expandable;
                bar.Dim = b.State == RebarState.NotSupported;
                l.Add(bar);
            }

            Row head = todo > 0 ? Row.Section("Hardware desaprovechado", todo.ToString(CultureInfo.CurrentCulture)) : Row.Section("Aprovechamiento del hardware", null);
            head.Right = todo > 0 ? "Se corrige a mano: TweakLedger te guía" : null;
            rows.Add(head);
            rows.AddRange(l);
        }

        private void AddDisks(List<Row> rows, EquipmentReport e)
        {
            rows.Add(Row.Section("Salud de los discos", e.Disks.Count > 0 ? e.Disks.Count.ToString(CultureInfo.CurrentCulture) : null));
            if (e.Disks.Count == 0)
            {
                Row none = Row.Item("disk-none", "Windows no entregó la lista de discos", "Sin ella no se puede leer su salud. Prueba a leer el equipo de nuevo.");
                Mark(none, -1);
                none.Static = true;
                rows.Add(none);
                return;
            }
            foreach (DiskInfo k in e.Disks)
            {
                List<string> sub = new List<string>();
                sub.Add(k.Kind);
                if (k.Bytes > 0) sub.Add(Capacity(k.Bytes));
                if (k.Letters.Length > 0) sub.Add(k.Letters);
                Row r = Row.Item("disk-" + k.Number, k.Name, Lang.Join(" · ", sub));
                r.Data = k;
                switch (k.Verdict.Level)
                {
                    case DiskLevel.Ok: Mark(r, 0); r.Tag(k.Verdict.Word, Tone.Success); break;
                    case DiskLevel.Warn: Mark(r, 2); r.Tag(k.Verdict.Word, Tone.Warning); break;
                    case DiskLevel.Bad: Mark(r, 3); r.Tag(k.Verdict.Word, Tone.Danger); break;
                    default: Mark(r, -1); r.Tag(k.Verdict.Word, Tone.Neutral); break;
                }
                if (k.Health != null && k.Health.TempC > 0) r.Fact = k.Health.TempC.ToString(CultureInfo.CurrentCulture) + " °C";
                r.Expandable = true;
                rows.Add(r);
            }
            rows.Add(Row.Foot("«Sano» significa que el disco no avisa de nada, no que no pueda fallar: ten siempre una copia de lo que no quieras perder."));
        }

        private void AddTemps(List<Row> rows, EquipmentReport e)
        {
            rows.Add(Row.Section("Temperaturas", null));
            if (e.Thermals.Count == 0)
            {
                Row none = Row.Item("gpu-none", "La tarjeta gráfica no publica su temperatura",
                                    "TweakLedger la lee de Windows, sin instalar nada. Con este driver no está disponible.");
                Mark(none, -1);
                none.Static = true;
                rows.Add(none);
            }
            for (int i = 0; i < e.Thermals.Count; i++)
            {
                Row r = Row.Item("gpu-" + i, null, null);
                FillThermalRow(r, e.Thermals[i]);
                rows.Add(r);
            }

            ThermalSession s = e.LastSession;
            Row last;
            if (s == null)
            {
                last = Row.Item("session", "Aún no hay ninguna sesión de juego medida",
                                e.Thermals.Count > 0 ? "Con TweakLedger abierto se guarda la temperatura máxima de la gráfica en cada partida." : null);
                Mark(last, -1);
                last.Static = true;
            }
            else
            {
                last = Row.Item("session", Lang.F("Última sesión de juego: {0}", s.Game), Lang.F("{0} · {1}", Copy.When(s.When), Duration(s.Minutes)));
                last.Fact = Lang.F("máx. {0}", EquipText.Degrees(s.PeakC));
                Mark(last, s.Level >= 2 ? 3 : (s.Level == 1 ? 2 : 0));
                last.Expandable = true;
            }
            rows.Add(last);
            rows.Add(Row.Foot(EquipText.CpuTemp));
        }

        private void FillThermalRow(Row r, GpuThermal t)
        {
            int level = ThermalRules.Level(t.Celsius, t.WarnC);
            r.Data = t;
            r.Title = string.IsNullOrEmpty(t.Name) ? "Tarjeta gráfica" : t.Name;
            List<string> sub = new List<string> { Lang.F("Empieza a frenarse a {0}", EquipText.Degrees(ThermalRules.Limit(t.WarnC))) };
            if (t.FanRpm > 0) sub.Add(Lang.F("ventilador a {0}", EquipText.Fan(t.FanRpm)));
            else if (t.MaxFanRpm > 0) sub.Add("ventilador parado");
            r.Sub = Lang.Join(" · ", sub);
            r.Fact = EquipText.Degrees(t.Celsius);
            Mark(r, level >= 2 ? 3 : (level == 1 ? 2 : 0));
            r.Expandable = true;
        }

        // ------------------------------------------------------------------ detalle de cada fila

        private static List<RowAction> Links(params string[] keyAndText)
        {
            List<RowAction> l = new List<RowAction>();
            for (int i = 0; i + 1 < keyAndText.Length; i += 2) l.Add(new RowAction(keyAndText[i], keyAndText[i + 1]));
            return l;
        }

        private static void AddSteps(List<Detail> d, List<string> todo)
        {
            for (int i = 0; i < todo.Count; i++) d.Add(Detail.Step(i + 1, todo[i]));
        }

        private static string StepsText(string title, List<string> todo, List<string> notes)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Lang.T(title));
            for (int i = 0; i < todo.Count; i++) sb.AppendLine((i + 1) + ". " + Lang.T(todo[i]));
            if (notes != null) foreach (string n in notes) sb.AppendLine(Lang.T(n));
            return sb.ToString();
        }

        private void FillDetail(Row r)
        {
            EquipmentReport e = Data;
            if (e == null || r == null || r.Id == null) return;
            List<Detail> d = new List<Detail>();
            r.Links = null;
            if (r.Id == "ram-channels") FillRam(e, r, d);
            else if (r.Id == "ram-profile") FillProfile(e, r, d);
            else if (r.Id == "rebar") FillRebar(e, r, d);
            else if (r.Id == "session") FillSession(e.LastSession, d);
            else if (r.Id.StartsWith("disk-", StringComparison.Ordinal)) FillDisk(r.Data as DiskInfo, d);
            else if (r.Id.StartsWith("gpu-", StringComparison.Ordinal)) FillGpu(r.Data as GpuThermal, d);
            r.Details = d;
        }

        private void FillRam(EquipmentReport e, Row r, List<Detail> d)
        {
            RamAdvice a = e.Ram;
            bool uneven = a.Verdict == RamVerdict.UnevenFixable || a.Verdict == RamVerdict.Uneven;
            if (a.Verdict == RamVerdict.UnevenFixable || a.Verdict == RamVerdict.SameChannel)
            {
                List<string> todo = new List<string>();
                todo.Add("Apaga el PC y desenchúfalo.");
                todo.Add(a.Verdict == RamVerdict.UnevenFixable ? a.Fix()
                    : "Pasa uno de los módulos a una ranura del otro canal. El manual de la placa indica cuáles usar; con dos módulos suelen ser la segunda y la cuarta contando desde el procesador (A2 y B2).");
                todo.Add("Enciende el PC y vuelve a esta página: el reparto debe salir igualado.");
                List<string> notes = new List<string>();
                notes.Add("Si al encender no reconoce toda la memoria o aparecen errores, vuelve a dejar los módulos como estaban.");
                d.Add(Detail.Heading("Cómo arreglarlo"));
                AddSteps(d, todo);
                d.Add(Detail.Para(notes[0]));
                steps[r.Id] = StepsText(a.Title(), todo, notes);
                r.Links = Links("copy", "Copiar pasos", "medir", "Medir antes y después");
            }
            else if (a.Verdict == RamVerdict.Uneven)
                d.Add(Detail.Para("Con estos módulos no hay forma de dejar la misma cantidad en los dos canales: no hay nada que mover."));
            else if (a.Verdict == RamVerdict.Single)
                d.Add(Detail.Para("Para trabajar en doble canal hace falta un segundo módulo de la misma capacidad (mejor, del mismo modelo) en la ranura del otro canal."));

            d.Add(Detail.Heading(e.Slots > 0 ? Lang.F("Módulos instalados ({0} de {1} ranuras)", e.Modules.Count, e.Slots) : "Módulos instalados"));
            List<string[]> pairs = new List<string[]>();
            foreach (RamModule m in e.Modules)
            {
                List<string> parts = new List<string>();
                parts.Add(Lang.F("{0} GB", m.Gb));
                parts.Add(m.Channel != null ? Lang.F("canal {0}", m.Channel) : "canal desconocido");
                string type = RamLayout.TypeName(m.MemType);
                if (m.Configured > 0) parts.Add((type.Length > 0 ? type + " " : "") + m.Configured + " MHz");
                else if (type.Length > 0) parts.Add(type);
                if (!string.IsNullOrWhiteSpace(m.Part)) parts.Add(m.Part.Trim());
                pairs.Add(new[] { m.Locator.Length > 0 ? m.Locator : "Ranura", Lang.Join(" · ", parts) });
            }
            d.Add(Detail.Well(pairs));
            if (a.MixedKits && e.Modules.Count > 1)
                d.Add(Detail.Para("Hay módulos de modelos distintos. Suelen funcionar juntos, pero todos trabajan a la velocidad del más lento."));

            if (a.Problem || a.Verdict == RamVerdict.Single)
            {
                d.Add(Detail.Heading("Por qué importa"));
                d.Add(Detail.Para(uneven ? EquipText.WhyUneven : EquipText.WhyChannels));
                d.Add(Detail.Para(EquipText.GainChannels));
            }
        }

        private void FillProfile(EquipmentReport e, Row r, List<Detail> d)
        {
            RamProfile p = e.Profile;
            bool act = !e.Laptop && p.State != ProfileState.On;
            if (act)
            {
                if (p.State != ProfileState.Off)
                    d.Add(Detail.Para("Mira la etiqueta de los módulos o su caja: si indica una velocidad mayor que la actual, activa el perfil de memoria."));
                BiosGuide g = e.GuideFor(Brand(e));
                List<string> todo = g.MemorySteps(), notes = new List<string>();
                string rated = p.Rated > 0 ? p.Rated.ToString(CultureInfo.InvariantCulture) : "";
                if (g.MemoryNote != null) notes.Add(g.MemoryNote);
                string caveat = Copy.MemoryCaveat(e.Modules.Count, rated);
                if (caveat != null) notes.Add(caveat);
                notes.Add(Copy.MemoryVerify(rated));
                d.Add(Detail.Heading(g.GenericMemory ? "Cómo activarlo (pasos generales)" : Lang.F("Cómo activarlo en una BIOS de {0}", g.Name)));
                AddSteps(d, todo);
                foreach (string n in notes) d.Add(Detail.Para(n));
                steps[r.Id] = StepsText(p.Title(), todo, notes);
                r.Links = Links("copy", "Copiar pasos", "brand", g.Id == BiosGuide.Other ? "Elegir la marca de tu placa" : "Cambiar de marca");
            }
            else if (e.Laptop && p.State != ProfileState.On)
                d.Add(Detail.Para("En un portátil la velocidad de la memoria la fija el fabricante y su BIOS casi nunca deja cambiarla. Si la tuya tiene una opción de perfil de memoria (XMP), actívala; si no, no hay nada que hacer."));

            List<string[]> facts = new List<string[]>();
            if (p.Configured > 0) facts.Add(new[] { "Velocidad actual", p.Configured + " MHz" });
            if (p.Rated > 0) facts.Add(new[] { "Velocidad del modelo", p.Rated + " MHz" });
            if (p.MilliVolts > 0) facts.Add(new[] { "Voltaje", (p.MilliVolts / 1000.0).ToString("0.00", CultureInfo.CurrentCulture) + " V" });
            if (p.TypeName.Length > 0) facts.Add(new[] { "Tipo", p.TypeName });
            if (facts.Count > 0)
            {
                d.Add(Detail.Heading("Lo que se ha leído"));
                d.Add(Detail.Well(facts));
            }
            d.Add(Detail.Heading("Por qué importa"));
            d.Add(Detail.Para(EquipText.WhyProfile));
            if (act) d.Add(Detail.Para(EquipText.ProfileCare));
        }

        private void FillRebar(EquipmentReport e, Row r, List<Detail> d)
        {
            RebarInfo b = e.Rebar;
            if (b == null) return;
            if (b.State == RebarState.Off && e.Laptop)
                d.Add(Detail.Para("En un portátil esta opción la decide el fabricante y casi nunca aparece en la BIOS. Si la tuya tiene «Resizable BAR» o «Above 4G Decoding», actívalas; si no, no hay nada que hacer."));
            else if (b.State == RebarState.Off && e.Uefi == false)
            {
                // Con arranque heredado los pasos de siempre (desactivar CSM) dejarían Windows sin arrancar: no se muestran.
                d.Add(Detail.Para(EquipText.LegacyBoot, Tone.Warning));
                d.Add(Detail.Para("Antes habría que convertir el disco de Windows a GPT (Windows incluye la herramienta MBR2GPT) y pasar el arranque a UEFI. " +
                                  "Es un cambio delicado: si no lo has hecho nunca, deja Resizable BAR como está; la mejora es pequeña."));
            }
            else if (b.State == RebarState.Off)
            {
                BiosGuide g = e.GuideFor(Brand(e));
                List<string> todo = g.RebarSteps(), notes = new List<string>();
                if (g.RebarNote != null) notes.Add(g.RebarNote);
                if (b.EarlyRtx30) notes.Add(EquipText.RebarEarly);
                notes.Add("Al volver a Windows, esta página debe decir «Resizable BAR activado».");
                d.Add(Detail.Heading(g.GenericRebar ? "Cómo activarlo (pasos generales)" : Lang.F("Cómo activarlo en una BIOS de {0}", g.Name)));
                AddSteps(d, todo);
                foreach (string n in notes) d.Add(Detail.Para(n));
                steps[r.Id] = StepsText(b.Title(), todo, notes);
                r.Links = Links("copy", "Copiar pasos", "brand", g.Id == BiosGuide.Other ? "Elegir la marca de tu placa" : "Cambiar de marca");
            }

            List<string[]> facts = new List<string[]>();
            if (b.GpuName.Length > 0) facts.Add(new[] { "Tarjeta gráfica", b.GpuName });
            if (b.LargestMb > 0) facts.Add(new[] { "Mayor rango de memoria", b.State == RebarState.Off ? Lang.F("{0} (el tamaño clásico)", EquipText.Mb(b.LargestMb)) : EquipText.Mb(b.LargestMb) });
            if (e.Uefi != null) facts.Add(new[] { "Arranque de Windows", e.Uefi == true ? "UEFI" : "heredado (BIOS/CSM)" });
            if (e.SystemGpt != null) facts.Add(new[] { "Disco de Windows", e.SystemGpt == true ? "GPT" : "MBR" });
            if (facts.Count > 0)
            {
                d.Add(Detail.Heading("Lo que se ha leído"));
                d.Add(Detail.Well(facts));
            }
            d.Add(Detail.Heading("Por qué importa"));
            d.Add(Detail.Para(EquipText.WhyRebar));
            if (b.Vendor == GpuInfo.Nvidia) d.Add(Detail.Para(EquipText.RebarNvidia));
            else if (b.Required) d.Add(Detail.Para("Las Intel Arc están pensadas para trabajar con Resizable BAR: sin él pierden mucho rendimiento."));
        }

        private static void FillDisk(DiskInfo k, List<Detail> d)
        {
            if (k == null) return;
            Tone tone = k.Verdict.Level == DiskLevel.Bad ? Tone.Danger : Tone.Warning;
            foreach (string p in k.Verdict.Problems) d.Add(Detail.Para(p, tone));
            string advice = k.Advice();
            if (advice.Length > 0) d.Add(Detail.Para(advice));
            List<string[]> facts = k.Facts();
            if (facts.Count > 0)
            {
                d.Add(Detail.Heading("Lo que dice el disco"));
                d.Add(Detail.Well(facts));
            }
            foreach (string n in k.Verdict.Notes) d.Add(Detail.Para(n));
        }

        private void FillGpu(GpuThermal t, List<Detail> d)
        {
            if (t == null) return;
            CultureInfo c = CultureInfo.CurrentCulture;
            int level = ThermalRules.Level(t.Celsius, t.WarnC);
            if (level >= 1)
            {
                d.Add(Detail.Para(EquipText.HotNow(t), level >= 2 ? Tone.Danger : Tone.Warning));
                d.Add(Detail.Para(EquipText.HotGpu));
            }
            List<string[]> facts = new List<string[]>();
            facts.Add(new[] { "Ahora", EquipText.Degrees(t.Celsius) });
            double peak = sample != null ? 0 : App.ThermalPeak(t.Name);
            if (peak > 0) facts.Add(new[] { "Máxima vista", EquipText.Degrees(peak) });
            string limit = EquipText.Degrees(ThermalRules.Limit(t.WarnC));
            facts.Add(new[] { "Empieza a frenarse", t.WarnC > 0 ? limit : Lang.F("{0} (valor habitual: el driver no indica el suyo)", limit) });
            if (t.MaxC > 0) facts.Add(new[] { "Máxima admitida", EquipText.Degrees(t.MaxC) });
            if (t.MaxFanRpm > 0 || t.FanRpm > 0)
                facts.Add(new[] { "Ventilador", t.MaxFanRpm > 0 ? Lang.F("{0} (máximo {1} rpm)", EquipText.Fan(t.FanRpm), t.MaxFanRpm.ToString("N0", c)) : EquipText.Fan(t.FanRpm) });
            d.Add(Detail.Well(facts));
            d.Add(Detail.Para("Al llegar a su límite la tarjeta baja su rendimiento para protegerse, y eso se nota como tirones. " +
                              "La temperatura que importa es la que alcanza jugando: TweakLedger la mide mientras hay un juego abierto, avisa si llega al límite y guarda la máxima de cada sesión."));
        }

        private static void FillSession(ThermalSession s, List<Detail> d)
        {
            if (s == null) return;
            if (s.Level >= 1)
            {
                d.Add(Detail.Para(EquipText.HotSession(s), s.Level >= 2 ? Tone.Danger : Tone.Warning));
                d.Add(Detail.Para(EquipText.HotGpu));
            }
            else d.Add(Detail.Para("La gráfica se quedó por debajo de su límite: no bajó su rendimiento por calor."));
            List<string[]> facts = new List<string[]>();
            facts.Add(new[] { "Juego", s.Game });
            facts.Add(new[] { "Cuándo", Copy.When(s.When) });
            facts.Add(new[] { "Duración", Duration(s.Minutes) });
            facts.Add(new[] { "Temperatura máxima", EquipText.Degrees(s.PeakC) });
            facts.Add(new[] { "Límite de la tarjeta", EquipText.Degrees(ThermalRules.Limit(s.WarnC)) });
            if (!string.IsNullOrEmpty(s.Gpu)) facts.Add(new[] { "Tarjeta gráfica", s.Gpu });
            d.Add(Detail.Well(facts));
        }

        /// <summary>Capacidad como la anuncia el fabricante (en unidades decimales): "1 TB", "500 GB".</summary>
        private static string Capacity(long bytes)
        {
            CultureInfo c = CultureInfo.CurrentCulture;
            double gb = bytes / 1e9;
            if (gb >= 1000) return Lang.F("{0} TB", (gb / 1000).ToString("0.#", c));
            return Lang.F("{0} GB", Math.Round(gb).ToString("0", c));
        }

        private static string Duration(int minutes)
        {
            if (minutes < 60) return Copy.N(Math.Max(1, minutes), "{0} minuto", "{0} minutos");
            return Lang.F("{0} h {1} min", minutes / 60, minutes % 60);
        }

        // ------------------------------------------------------------------ bloque de la guía de BIOS

        private static string BrandCaption(EquipmentReport e, string brand)
        {
            if (e.Brand != null)
                return brand == e.Brand ? Lang.F("Detectada en tu equipo: {0}. Los pasos de esta página usan sus menús.", BiosGuide.NameOf(e.Brand))
                                        : Lang.F("En tu equipo se detectó {0}, pero has elegido otra. Los pasos de esta página usan la que elijas.", BiosGuide.NameOf(e.Brand));
            return brand == BiosGuide.Other ? "Tu placa no indica su marca. Elige la tuya y los pasos de esta página usarán sus menús."
                                            : "Elegida por ti. Los pasos de esta página usan sus menús.";
        }

        /// <summary>Coloca los botones de marca en líneas dentro del ancho dado. Devuelve el alto que ocupan.</summary>
        private static int LayChips(int x, int y, int width, List<Rectangle> rects)
        {
            int h = Tk.S(Tk.BtnS), gap = Tk.S(8), cx = x, cy = y;
            foreach (string id in BiosGuide.Ids)
            {
                int w = Kit.ButtonWidth(BiosGuide.ShortName(id), BtnKind.Secondary, Tk.BtnS);
                if (cx > x && cx + w > x + width) { cx = x; cy += h + gap; }
                if (rects != null) rects.Add(new Rectangle(cx, cy, w, h));
                cx += w + gap;
            }
            return cy + h - y;
        }

        private int MeasureBios(int cw) { return BiosPass(null, new Rectangle(0, 0, cw, 0)); }

        private void DrawBios(Im im, Rectangle r) { BiosPass(im, r); }

        /// <summary>Mide (im == null) o pinta el bloque: marca, tecla para entrar y el atajo para reiniciar dentro de la BIOS.</summary>
        private int BiosPass(Im im, Rectangle r)
        {
            EquipmentReport e = Data;
            if (e == null) return 0;
            Graphics g = im != null ? im.G : null;
            string brand = Brand(e);
            BiosGuide guide = e.GuideFor(brand);
            int pad = Tk.S(16), inner = Math.Max(Tk.S(120), r.Width - 2 * pad), ix = r.X + pad, y = r.Y + pad;
            if (g != null) Kit.Container(g, r);

            if (g != null) Gfx.Left(g, "Marca de tu placa o de tu equipo", Tk.FRow, Tk.T1, ix, y, inner, Tk.S(20));
            y += Tk.S(22);
            string caption = BrandCaption(e, brand);
            int ch = Gfx.WrapH(caption, Tk.FCap, inner);
            if (g != null) Gfx.Wrap(g, caption, Tk.FCap, Tk.T3, ix, y, inner, ch + Tk.S(2));
            y += ch + Tk.S(12);

            List<Rectangle> rects = im != null ? new List<Rectangle>() : null;
            int chipsH = LayChips(ix, y, inner, rects);
            if (im != null)
            {
                int rad = Tk.S(Tk.R6);
                for (int i = 0; i < BiosGuide.Ids.Length; i++)
                {
                    string id = BiosGuide.Ids[i], zone = "brand-" + id, name = BiosGuide.ShortName(id);
                    Rectangle rc = rects[i];
                    if (id == brand)
                    {
                        // La marca elegida: tinte y contorno de acento, como las tarjetas activas.
                        Gfx.FillRR(g, Tk.Raised, rc, rad);
                        Gfx.FillRR(g, Tk.A(Tk.Accent, Tk.AccentTintA), rc, rad);
                        Gfx.StrokeRR(g, Tk.A(Tk.Accent, Tk.AccentBorderA), rc, rad);
                        Gfx.Center(g, name, Tk.FBody, Tk.T1, rc);
                        if (im.Focus(zone)) Kit.FocusRing(g, rc, Tk.R6);
                        im.Area(zone, rc, true, null);
                    }
                    else im.Button(zone, rc, name, BtnKind.Secondary, true, false, Lang.F("Ver los menús de {0}", BiosGuide.NameOf(id)));
                }
            }
            y += chipsH + Tk.S(14);
            if (g != null) Gfx.HLine(g, Tk.BorderSubtle, r.X + 1, r.Right - 1, y);
            y += 1 + Tk.S(12);

            // Tecla para entrar y, con arranque UEFI, el atajo que reinicia directamente dentro de la BIOS.
            bool canRestart = e.Uefi == true;
            int bh = Tk.S(Tk.BtnM), bw = canRestart ? Kit.ButtonWidth(RestartText, BtnKind.Secondary, Tk.BtnM) : 0;
            bool stacked = canRestart && inner < bw + Tk.S(16) + Tk.S(260);
            int tw = canRestart && !stacked ? inner - bw - Tk.S(16) : inner;
            int kh = Math.Max(Tk.S(16), Gfx.WrapH(guide.Key, Tk.FBody, tw));
            int th = Tk.S(18) + kh;
            if (g != null)
            {
                Gfx.Left(g, guide.Id == BiosGuide.Other ? "Tecla para entrar en la BIOS" : Lang.F("Tecla para entrar en la BIOS de {0}", guide.Name), Tk.FCap, Tk.T3, ix, y, tw, Tk.S(16));
                Gfx.Wrap(g, guide.Key, Tk.FBody, Tk.T1, ix, y + Tk.S(18), tw, kh + Tk.S(2));
            }
            if (canRestart)
            {
                Rectangle br = stacked ? new Rectangle(ix, y + th + Tk.S(10), bw, bh)
                                       : new Rectangle(ix + inner - bw, y + (Math.Max(th, bh) - bh) / 2, bw, bh);
                if (im != null)
                {
                    bool can = sample != null || (App.CanChange && !im.Locked);
                    string tip = can ? "No cambia ningún ajuste: solo abre la BIOS al reiniciar." : (App.CanChange ? Copy.BusyTip : "Hacen falta permisos de administrador.");
                    im.Button("bios-restart", br, RestartText, BtnKind.Secondary, can, restarting, tip);
                }
                y += stacked ? th + Tk.S(10) + bh : Math.Max(th, bh);
            }
            else y += th;
            y += pad;
            return y - r.Y;
        }

        // ------------------------------------------------------------------ datos de ejemplo (capturas)

        private static RamModule SampleModule(string locator, int gb, int speed, string part)
        {
            RamModule m = new RamModule();
            m.Locator = locator;
            m.Bank = "BANK " + locator.Substring(locator.Length - 1);
            m.Bytes = (long)gb << 30;
            m.Configured = speed;
            m.Rated = speed;
            m.MilliVolts = 1350;
            m.MemType = 34;         // DDR5
            m.FormFactor = 8;       // DIMM
            m.Part = part;
            m.Channel = RamLayout.ChannelOf(m.Locator, m.Bank);
            m.Socket = RamLayout.SocketOf(m.Locator, m.Bank);
            return m;
        }

        private static DiskInfo SampleDisk(int number, string name, string kind, bool hdd, string letters, long gb, DiskHealth h)
        {
            DiskInfo k = new DiskInfo();
            k.Number = number;
            k.Name = name;
            k.Kind = kind;
            k.Hdd = hdd;
            k.Letters = letters;
            k.Bytes = gb * 1000000000L;
            k.WindowsHealth = h.PredictFailure ? 2 : 0;
            k.Health = h;
            k.Verdict = DiskRules.Evaluate(hdd, k.WindowsHealth, h);
            return k;
        }

        /// <summary>
        /// Un equipo inventado con lo que el real puede no tener: memoria en un solo canal, Resizable BAR apagado en una tarjeta
        /// que lo necesita, un disco con desgaste, otro que avisa de fallo y una gráfica en su límite. Los veredictos salen de
        /// las mismas reglas que con datos reales.
        /// </summary>
        private static EquipmentReport BuildSample()
        {
            EquipmentReport e = new EquipmentReport();
            e.Uefi = true;
            e.SystemGpt = true;
            e.BoardMaker = "Micro-Star International Co., Ltd.";
            e.BoardModel = "Placa de ejemplo";
            e.Brand = BiosGuide.DetectBrand(e.BoardMaker, null);
            e.Slots = 4;
            e.Modules.Add(SampleModule("DIMM_A1", 16, 6000, "EJEMPLO-6000C30-16G"));
            e.Modules.Add(SampleModule("DIMM_A2", 16, 6000, "EJEMPLO-6000C30-16G"));
            e.Ram = RamLayout.Analyze(e.Modules, e.Slots);
            e.Profile = RamLayout.Profile(e.Modules);

            RebarInfo b = new RebarInfo();
            b.GpuName = "Intel Arc A750";
            b.Vendor = GpuInfo.Intel;
            b.Required = true;
            b.LargestMb = RebarRules.ClassicMb;
            b.State = RebarRules.StateOf(RebarRules.Supports(b.Vendor, b.GpuName, false), b.LargestMb);
            e.Rebar = b;

            DiskHealth nvme = new DiskHealth();
            nvme.Nvme = true;
            nvme.TempC = 41;
            nvme.PowerOnHours = 2104;
            nvme.UsedPct = 3;
            nvme.SparePct = 100;
            nvme.SpareThresholdPct = 10;
            nvme.WrittenTB = 12.4;
            nvme.MediaErrors = 0;
            e.Disks.Add(SampleDisk(0, "SSD NVMe de ejemplo", "SSD NVMe", false, "C:", 2000, nvme));

            DiskHealth worn = new DiskHealth();
            worn.Smart = true;
            worn.TempC = 38;
            worn.PowerOnHours = 31870;
            worn.LifeLeftPct = 8;
            worn.Reallocated = 12;
            worn.Pending = 0;
            worn.Uncorrectable = 0;
            worn.CrcErrors = 0;
            e.Disks.Add(SampleDisk(1, "SSD SATA de ejemplo", "SSD", false, "D:", 1000, worn));

            DiskHealth failing = new DiskHealth();
            failing.Smart = true;
            failing.PredictFailure = true;
            failing.TempC = 44;
            failing.PowerOnHours = 41200;
            failing.Reallocated = 312;
            failing.Pending = 48;
            failing.Uncorrectable = 3;
            failing.CrcErrors = 0;
            e.Disks.Add(SampleDisk(2, "Disco duro de ejemplo", "Disco duro (HDD)", true, "E:", 2000, failing));

            GpuThermal t = new GpuThermal();
            t.Name = "Intel Arc A750";
            t.Celsius = 84.4;
            t.WarnC = 87;
            t.MaxC = 95;
            t.FanRpm = 2350;
            t.MaxFanRpm = 3400;
            e.Thermals.Add(t);

            ThermalSession s = new ThermalSession();
            s.Game = "Apex Legends";
            s.Gpu = t.Name;
            s.When = DateTime.Now.AddHours(-2);
            s.PeakC = 88.2;
            s.WarnC = 87;
            s.Minutes = 52;
            e.LastSession = s;
            return e;
        }
    }
}
