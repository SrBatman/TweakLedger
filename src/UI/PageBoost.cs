using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Game Boost (ux-spec 4, visual-spec 7.2): tarjeta de estado con el botón, las opciones, el modo automático y la lista
    /// de apps abiertas con un control de tres posiciones. Nunca toca lo que el usuario no eligió.
    /// </summary>
    internal sealed class PageBoost : Page
    {
        private static readonly string[] Segs = { "Cerrar", "Limitar", "Ignorar" };
        private static readonly bool[] SegAct = { true, true, false };
        private static readonly string[] TipsPlain =
        {
            "Cierra la app al activar Game Boost. Guarda tu trabajo antes.",
            "Deja la app abierta y baja la prioridad de sus procesos secundarios. El juego usa el resto.",
            "Game Boost no la toca."
        };
        private static readonly string[] TipsCores =
        {
            TipsPlain[0],
            "Deja la app abierta, baja la prioridad de sus procesos secundarios y los confina a los núcleos más lentos. El juego usa el resto.",
            TipsPlain[2]
        };

        // Núcleos para las apps limitadas: se calcula una sola vez fuera del hilo de la interfaz (lee el registro de eventos).
        private static bool coresKnown, coresAvailable = true;
        private static string coresTip;

        /// <summary>Ayuda de cada segmento; "Limitar" cambia cuando está marcada la opción de reservar núcleos.</summary>
        private static string[] SegTips { get { return UserSettings.Current.BoostAffinity && coresAvailable ? TipsCores : TipsPlain; } }

        private static void ReadCores()
        {
            if (coresKnown) return;
            try
            {
                string threads;
                coresAvailable = GameBoost.BackgroundMask(out threads) != 0;
                coresTip = GameBoost.DescribeCores();
            }
            catch (Exception ex) { Logger.Warn("Núcleos para apps limitadas: {0}", ex.Message); }
            coresKnown = true;
        }

        private bool sampleActive, sampleAuto;
        private string autostartWhy;

        /// <summary>Game Boost está activo (o se muestra así en la captura de muestra).</summary>
        public bool Active { get { return sampleActive || GameBoost.Active; } }

        /// <summary>El modo automático está encendido (o se muestra así en la captura de muestra).</summary>
        private bool Auto { get { return sampleAuto || App.AutoBoost; } }

        /// <summary>Solo para las capturas: enseña el modo automático encendido sin encenderlo.</summary>
        public void AutoForShot(bool on)
        {
            sampleAuto = on;
            List.ExpandedId = on ? "auto-games" : null;
            Rebuild();
            if (on) List.EnsureVisible(List.Find("auto-games"));
        }

        /// <summary>Solo para las capturas: enseña el aspecto "activo" sin activar nada.</summary>
        public void ActiveForShot(bool on)
        {
            sampleActive = on;
            Rebuild();
        }
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private List<ProcInfo> apps;
        private bool loading, failed, working, showSmall, showRules, showProtected;
        private int problems;

        public PageBoost(MainForm app)
            : base(app, "boost", "Game Boost", "Prepara el PC antes de jugar y déjalo como estaba al terminar", Tk.IcBoost)
        {
            List.Action += OnAction;
            List.Expanding += r =>
            {
                if (r.Id == "auto-games") { FillAutoGames(r); return; }
                ProcInfo p = r.Data as ProcInfo;
                if (p == null) return;
                r.Details = new List<Detail>();
                r.Details.Add(Detail.KeyValue("Proceso", p.Name + ".exe"));
                r.Details.Add(Detail.Para(Lang.F("Cerrar: {0}", SegTips[0])));
                r.Details.Add(Detail.Para(Lang.F("Limitar: {0}", SegTips[1])));
                r.Details.Add(Detail.Para(Lang.F("Ignorar: {0}", SegTips[2])));
            };
            List.SegChanged += OnSegChanged;
            List.DisclosureClicked += r =>
            {
                if (r.Id == "small") showSmall = !showSmall;
                else if (r.Id == "rules") showRules = !showRules;
                else showProtected = !showProtected;
                Rebuild();
            };
        }

        /// <summary>La lista de apps ya se leyó (o falló): el modo captura espera a esto.</summary>
        public bool Loaded { get { return apps != null || failed; } }

        public override void Shown()
        {
            // Valor inicial de "Liberar RAM": marcado solo en equipos con 16 GB o menos, y solo la primera vez.
            if (!Ui.Static && App.Env != null && App.Env.RamBytes > 0 && App.Recall("boostTrimInit", null) == null)
            {
                App.Persist("boostTrimInit", "1");
                UserSettings s = UserSettings.Current;
                if (App.Env.RamBytes <= 17L << 30 && !s.BoostTrimMemory && !GameBoost.Active)
                {
                    s.BoostTrimMemory = true;
                    s.BoostPurgeStandby = true;
                    s.Save();
                }
            }
            Rebuild();
            LoadApps();
        }
        public override void Reload() { LoadApps(); }
        public override void DataChanged() { if (Visible) Rebuild(); }

        public override void BusyChanged()
        {
            base.BusyChanged();
            if (Visible) Rebuild();
        }

        // ------------------------------------------------------------------ datos

        private static string Describe(string process)
        {
            string name;
            lock (Names) { if (Names.TryGetValue(process, out name)) return name; }
            name = process;
            try
            {
                Process[] ps = Process.GetProcessesByName(process);
                try
                {
                    foreach (Process p in ps)
                    {
                        try
                        {
                            string d = p.MainModule.FileVersionInfo.FileDescription;
                            if (!string.IsNullOrEmpty(d) && d.Trim().Length > 1) { name = d.Trim(); break; }
                        }
                        catch { }
                    }
                }
                finally { foreach (Process p in ps) p.Dispose(); }
            }
            catch { }
            lock (Names) Names[process] = name;
            return name;
        }

        private void LoadApps()
        {
            if (loading) return;
            loading = true;
            if (apps == null) Rebuild();
            List<ProcInfo> list = null;
            App.RunRead("apps abiertas", () =>
            {
                list = GameBoost.RunningApps();
                foreach (ProcInfo p in list) if (!p.Protected && p.Running) Describe(p.Name);
                ReadCores();
            }, error =>
            {
                loading = false;
                failed = error != null || list == null;
                if (!failed) apps = list;
                Rebuild();
            });
        }

        private static bool Big(ProcInfo p) { return p.WorkingSet >= 150L * 1024 * 1024 || p.Action != BoostAction.Ignore; }

        private void Counts(out int close, out int limit)
        {
            close = 0;
            limit = 0;
            if (apps == null) return;
            foreach (ProcInfo p in apps)
            {
                if (p.Protected || !p.Running) continue;
                if (p.Action == BoostAction.Close) close++;
                else if (p.Action == BoostAction.Limit) limit++;
            }
        }

        // ------------------------------------------------------------------ tarjeta de estado (5.17)

        private string InactiveSummary(out bool nothing)
        {
            UserSettings s = UserSettings.Current;
            int c, l;
            Counts(out c, out l);
            List<string> parts = new List<string>();
            if (c > 0) parts.Add(Copy.N(c, "cerrará {0} app", "cerrará {0} apps"));
            if (l > 0) parts.Add(Copy.N(l, "limitará {0} app", "limitará {0} apps"));
            if (l > 0 && s.BoostAffinity && coresAvailable) parts.Add("reservará núcleos para el juego");
            if (s.BoostPowerPlan) parts.Add("usará el plan de alto rendimiento");
            if (s.BoostFlushDns) parts.Add("vaciará la caché DNS");
            if (s.BoostTrimMemory) parts.Add("liberará RAM");
            nothing = parts.Count == 0;
            if (nothing) return "Al activarlo no cambiará nada. Elige una acción para alguna app o marca una opción.";
            return Lang.F(Auto ? "Al abrir un juego: {0}." : "Al activarlo: {0}.", Lang.And(parts));
        }

        /// <summary>"Desde las 21:04 · 2 apps cerradas · 6 limitadas" (también para el bloque de Inicio).</summary>
        public string ActiveSummary()
        {
            List<string> parts = new List<string>();
            if (App.AutoOwned && !string.IsNullOrEmpty(App.AutoGame)) parts.Add(Lang.F("Se desactivará al cerrar {0}", App.AutoGame));
            DateTime since;
            if (Copy.TryParseStamp(App.Recall("boostSince", ""), out since)) parts.Add(Copy.Since(since));
            int c, l;
            int.TryParse(App.Recall("boostClosed", "0"), out c);
            int.TryParse(App.Recall("boostLimited", "0"), out l);
            parts.Add(Copy.N(c, "{0} app cerrada", "{0} apps cerradas"));
            parts.Add(Copy.N(l, "{0} limitada", "{0} limitadas"));
            return Lang.Join(" · ", parts);
        }

        private const string ActiveCaption = "Al desactivarlo vuelve tu plan de energía y las apps limitadas recuperan su prioridad. Las apps cerradas no se abren de nuevo.";

        private string CardSummary(out bool nothing)
        {
            nothing = false;
            if (working) return "";
            if (!Active) return InactiveSummary(out nothing);
            string s = ActiveSummary();
            return UserSettings.Current.BoostPowerPlan ? Lang.F("{0} · plan de alto rendimiento", s) : s;
        }

        private int CardTextWidth(int cw)
        {
            int buttons = Kit.ButtonWidth(Active ? "Desactivar" : "Activar Game Boost", BtnKind.Primary, Tk.BtnL);
            if (Active && !working) buttons += Kit.ButtonWidth("Aplicar de nuevo", BtnKind.Link, 0) + Tk.S(16);
            return cw - Tk.S(80) - Tk.S(Tk.CardPad) - buttons - Tk.S(24);
        }

        private int MeasureCard(int cw)
        {
            bool nothing;
            string summary = CardSummary(out nothing);
            int lines = Math.Max(1, (Gfx.WrapH(summary, Tk.FBody, CardTextWidth(cw)) + Tk.S(4)) / Tk.S(16));
            int h = Tk.S(Tk.StateCardH) + (lines - 1) * Tk.S(16);
            if (Active && !working) h += Tk.S(8) + Gfx.WrapH(ActiveCaption, Tk.FCap, cw);
            return h;
        }

        private void DrawCard(Im im, Rectangle r)
        {
            Graphics g = im.G;
            bool active = Active, nothing;
            string summary = CardSummary(out nothing);
            int textW = CardTextWidth(r.Width);
            int lines = Math.Max(1, (Gfx.WrapH(summary, Tk.FBody, textW) + Tk.S(4)) / Tk.S(16));
            Rectangle card = new Rectangle(r.X, r.Y, r.Width, Tk.S(Tk.StateCardH) + (lines - 1) * Tk.S(16));
            if (active && !working) Kit.ContainerActive(g, card); else Kit.Container(g, card);

            // icono de estado: contorno en reposo, anillo girando durante la tarea, relleno de acento si está activo
            Rectangle circle = new Rectangle(card.X + Tk.S(24), card.Y + Tk.S(32), Tk.S(40), Tk.S(40));
            if (working) Kit.Spinner(g, circle, 2f, im.Spin());
            else if (active)
            {
                Gfx.Dot(g, Tk.Accent, circle.X, circle.Y, circle.Width);
                Gfx.IconIn(g, Tk.IcBoost, Tk.IconM, Tk.OnAccent, circle);
            }
            else
            {
                Gfx.Ring(g, Tk.BorderControl, circle.X, circle.Y, circle.Width, 1f);
                Gfx.IconIn(g, Tk.IcBoost, Tk.IconM, Tk.T2, circle);
            }

            string headline = working ? (active ? "Desactivando Game Boost…" : "Activando Game Boost…")
                            : (active ? ActiveTitle()
                                      : (Auto ? "Game Boost espera a que abras un juego" : "Game Boost está desactivado"));
            int tx = card.X + Tk.S(80);
            Gfx.Left(g, headline, Tk.FTitle, Tk.T1, tx, card.Y + Tk.S(24), textW, Tk.S(Tk.TitleH));
            Gfx.Wrap(g, summary, Tk.FBody, Tk.T2, tx, card.Y + Tk.S(56), textW, lines * Tk.S(16) + Tk.S(2));
            if (active && problems > 0 && !working)
            {
                int sw = lines == 1 ? Gfx.W(summary, Tk.FBody) + Tk.S(8) : 0;
                im.Link("details", tx + sw, card.Y + Tk.S(54) + (lines - 1) * Tk.S(16) + (lines == 1 ? 0 : Tk.S(16)), Tk.S(20), "Ver detalles", true);
            }

            int bh = Tk.S(Tk.BtnL);
            string label = active ? "Desactivar" : "Activar Game Boost";
            int bw = Kit.ButtonWidth(label, BtnKind.Primary, Tk.BtnL);
            Rectangle br = new Rectangle(card.Right - Tk.S(Tk.CardPad) - bw, card.Y + (card.Height - bh) / 2, bw, bh);
            bool can = !im.Locked && App.CanChange && !working && (active || !nothing) && (active || apps != null);
            im.Button("toggle", br, label, active ? BtnKind.Secondary : BtnKind.Primary, can, working, im.Locked && !working ? Copy.BusyTip : null);
            if (active && !working)
            {
                int lw = Kit.ButtonWidth("Aplicar de nuevo", BtnKind.Link, 0);
                im.Link("again", br.X - Tk.S(16) - lw, br.Y, bh, "Aplicar de nuevo", !im.Locked && App.CanChange);
                Gfx.Wrap(g, ActiveCaption, Tk.FCap, Tk.T3, r.X, card.Bottom + Tk.S(8), r.Width, r.Bottom - card.Bottom);
            }
        }

        // ------------------------------------------------------------------ opciones (4.5)

        // Orden de lectura: plan | núcleos en la primera fila, DNS | RAM en la segunda.
        private static readonly string[] OptLabel = { "Plan de alto rendimiento al jugar", "Reservar núcleos para el juego", "Vaciar la caché DNS", "Liberar RAM de apps en segundo plano" };
        private static readonly string[] OptHelp =
        {
            "Vuelve a tu plan al desactivar Game Boost.", "Las apps limitadas usan solo los núcleos más lentos.",
            "Ayuda si un juego no conecta. No baja el ping.", "Útil con 16 GB o menos."
        };

        private static bool OptValue(int i)
        {
            UserSettings s = UserSettings.Current;
            switch (i)
            {
                case 0: return s.BoostPowerPlan;
                case 1: return s.BoostAffinity;
                case 2: return s.BoostFlushDns;
                default: return s.BoostTrimMemory;
            }
        }

        /// <summary>Dos columnas; si algún texto no cabe en la suya (depende del idioma y del ancho), una sola.</summary>
        private static bool OptStacked(int cw)
        {
            int room = cw / 2 - Tk.S(Tk.Check) - Tk.S(40);      // 16 de margen a cada lado y 8 entre la casilla y el texto
            Predicate<string> title = s => Gfx.W(s, Tk.FRow) > room, help = s => Gfx.W(s, Tk.FCap) > room;
            return Array.Exists(OptLabel, title) || Array.Exists(OptHelp, help) || Array.Exists(AutoLabel, title) || Array.Exists(AutoHelp, help);
        }

        private int MeasureOptions(int cw) { return OptStacked(cw) ? 4 * Tk.S(52) : 2 * Tk.S(Tk.RowH); }

        private void DrawOptions(Im im, Rectangle r)
        {
            Graphics g = im.G;
            Kit.Container(g, r);
            bool stacked = OptStacked(r.Width);
            bool enabled = !Active && !im.Locked && App.CanChange;
            int rowH = Tk.S(stacked ? 52 : Tk.RowH), half = r.Width / 2;
            for (int i = 0; i < 4; i++)
            {
                int col = stacked ? 0 : i % 2, row = stacked ? i : i / 2;
                int cx = r.X + col * half, cy = r.Y + row * rowH;
                if (row > 0 && col == 0) Gfx.HLine(g, Tk.BorderSubtle, r.X + 1, r.Right - 1, cy);
                // La opción de núcleos se desactiva en procesadores con pocos hilos; su ayuda explica el motivo.
                bool on = enabled && (i != 1 || coresAvailable);
                im.Check("opt" + i, cx + Tk.S(16), cy + (rowH - Tk.S(38)) / 2, OptLabel[i], OptHelp[i], OptValue(i), on, i == 1 ? coresTip : null);
            }
            if (!stacked) Gfx.VLine(g, Tk.BorderSubtle, r.X + half, r.Y + 1, r.Bottom - 1);
        }

        // ------------------------------------------------------------------ automático

        private static readonly string[] AutoLabel = { "Activarlo solo al abrir un juego", BoostAuto.AutostartTitle };
        private static readonly string[] AutoHelp =
        {
            "Y se desactiva solo al cerrarlo.", "Sin ventana, junto al reloj.",
            "Su tarea no está como debe: márcala de nuevo.", "No disponible con esta cuenta de Windows."
        };

        private string ActiveTitle()
        {
            return problems > 0 ? Copy.N(problems, "Game Boost está activo, con {0} aviso", "Game Boost está activo, con {0} avisos") : "Game Boost está activo";
        }

        private int MeasureAuto(int cw) { return OptStacked(cw) ? 2 * Tk.S(52) : Tk.S(Tk.RowH); }

        private void DrawAuto(Im im, Rectangle r)
        {
            Graphics g = im.G;
            Kit.Container(g, r);
            bool stacked = OptStacked(r.Width);
            int rowH = Tk.S(stacked ? 52 : Tk.RowH), half = r.Width / 2;
            bool can = !im.Locked && App.CanChange, auto = Auto;
            im.Check("auto0", r.X + Tk.S(16), r.Y + (rowH - Tk.S(38)) / 2, AutoLabel[0], AutoHelp[0], auto, can, null);

            // Abrir con Windows: es un ajuste del diario (se ve y se revierte también en Historial); su estado viene del análisis.
            TweakState st = App.StateOf(BoostAuto.TweakId);
            bool known = App.States.ContainsKey(BoostAuto.TweakId), unavailable = st == TweakState.NotAvailable;
            string help = AutoHelp[st == TweakState.Partial ? 2 : (unavailable ? 3 : 1)];
            string tip = unavailable ? autostartWhy : (auto ? null : Lang.F("Marca primero «{0}».", AutoLabel[0]));
            int cx = stacked ? r.X : r.X + half, cy = stacked ? r.Y + rowH : r.Y;
            if (stacked) Gfx.HLine(g, Tk.BorderSubtle, r.X + 1, r.Right - 1, cy);
            else Gfx.VLine(g, Tk.BorderSubtle, r.X + half, r.Y + 1, r.Bottom - 1);
            im.Check("auto1", cx + Tk.S(16), cy + (rowH - Tk.S(38)) / 2, AutoLabel[1], help, st == TweakState.Applied, can && auto && known && !unavailable, tip);
        }

        private Row AutoGamesRow()
        {
            int custom = BoostAuto.CustomGames().Count;
            int known = GameProfiles.Defs.Count;
            Row r = Row.Item("auto-games", "Juegos que lo activan", custom == 0 ? Lang.F("Los {0} juegos que TweakLedger conoce.", known)
                : Lang.F("Los {0} juegos que TweakLedger conoce y {1} que añadiste.", known, custom));
            r.Expandable = true;
            return r;
        }

        private void FillAutoGames(Row r)
        {
            List<Detail> d = new List<Detail>();
            List<string> names = new List<string>();
            foreach (GameDef g in GameProfiles.Defs) names.Add(g.Name);
            d.Add(Detail.Heading("Juegos que TweakLedger conoce"));
            d.Add(Detail.Para(Lang.F("{0}. Se reconocen por su proceso, estén donde estén instalados.", Lang.Join(", ", names))));
            List<string> custom = BoostAuto.CustomGames();
            d.Add(Detail.Heading("Añadidos por ti"));
            if (custom.Count == 0) d.Add(Detail.Para("Ninguno. Elige el archivo .exe de cualquier otro juego y también activará Game Boost."));
            else foreach (string exe in custom) d.Add(Detail.KeyValue(Path.GetFileNameWithoutExtension(exe), exe));
            d.Add(Detail.Para("En automático, Game Boost solo cierra las apps cuyo cierre ya confirmaste alguna vez al activarlo a mano; el resto de lo que marcaste se aplica igual. Nunca cierra ni limita estos juegos."));
            r.Details = d;
            r.Links = new List<RowAction>();
            r.Links.Add(new RowAction("add-game", "Añadir un juego…"));
            foreach (string exe in custom) r.Links.Add(new RowAction("del-game:" + exe, Lang.F("Quitar {0}", exe)));
        }

        private void AddGame()
        {
            if (Ui.Static) return;
            using (System.Windows.Forms.OpenFileDialog d = new System.Windows.Forms.OpenFileDialog())
            {
                d.Title = Lang.T("Elige el programa del juego");
                d.Filter = Lang.T("Programas") + " (*.exe)|*.exe";
                d.CheckFileExists = true;
                if (d.ShowDialog(App) != System.Windows.Forms.DialogResult.OK) return;
                string why = BoostAuto.AddGame(d.FileName);
                if (why != null) { App.ToastMsg(why); return; }
                App.ToastMsg(Lang.F("Añadido: {0}", Path.GetFileName(d.FileName)));
            }
            Rebuild();
            LoadApps();
        }

        // ------------------------------------------------------------------ filas

        private const string GroupGames = "Juegos, lanzadores y anti-cheat";

        private static readonly HashSet<string> Launchers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "steam", "steamwebhelper", "steamservice", "gameoverlayui", "gameoverlayui64", "battle.net", "upc", "ubisoftconnect", "uplaywebcore",
            "ubisoftgamelauncher", "eadesktop", "eabackgroundservice", "ealauncher", "origin", "originwebhelperservice", "galaxyclient", "epicwebhelper"
        };

        private static string ProtectedGroup(string name)
        {
            string n = name.ToLowerInvariant();
            if (Launchers.Contains(name) || GameProfiles.DefOfExe(name + ".exe") != null || BoostAuto.IsCustomGame(name)) return GroupGames;
            foreach (string k in new[] { "vgc", "vgtray", "vgk", "vgm", "beservice", "eac", "anticheat", "easyanti", "battleye", "faceit", "vanguard", "riot", "valorant", "fortnite", "epicgames" })
                if (n.Contains(k)) return GroupGames;
            foreach (string k in new[] { "nvidia", "nvcontainer", "nvdisplay", "nvsphelper", "radeon", "amdrs", "igfx", "audio", "rtk", "realtek", "nahimic", "dolby", "lghub" })
                if (n.Contains(k)) return "Drivers y audio";
            foreach (string k in new[] { "defender", "securityhealth", "msmpeng", "nissrv", "smartscreen" })
                if (n.Contains(k)) return "Seguridad";
            return "Sistema de Windows";
        }

        private Row AppRow(ProcInfo p, bool active)
        {
            string name;
            lock (Names) { if (!Names.TryGetValue(p.Name, out name)) name = p.Name; }
            Row r = Row.Item("app-" + p.Name, name, null);
            r.Data = p;
            if (p.Running)
            {
                string count = Copy.N(p.Count, "{0} proceso", "{0} procesos"), size = Copy.Size(p.WorkingSet);
                r.Sub = p.WorkingSet >= 1L << 30 ? count : Lang.F("{0} · {1}", count, size);
                if (p.WorkingSet >= 1L << 30) r.SubTail = size;
            }
            else r.Sub = "No está abierta";
            if (active)
            {
                // Con Game Boost activo, el control deja paso al resultado de cada app.
                bool limited = UserSettings.Current.BoostLimitedNames.Contains(p.Name);
                r.Trail = Trail.Size;
                r.Note = !p.Running && p.Action == BoostAction.Close ? "Cerrada" : (limited ? "Limitada" : "Sin cambios");
                r.Static = true;
                return r;
            }
            r.Expandable = p.Running;
            r.Trail = Trail.Segmented;
            r.Segs = Segs;
            r.SegAction = SegAct;
            r.SegTips = SegTips;
            r.Seg = p.Action == BoostAction.Close ? 0 : (p.Action == BoostAction.Limit ? 1 : 2);
            r.Disabled = !App.CanChange;
            return r;
        }

        private void Rebuild()
        {
            bool active = Active;
            List<Row> rows = new List<Row>();
            rows.Add(Row.Block("card", MeasureCard, DrawCard, "again", "toggle"));
            rows.Add(Row.Section("Opciones", null));
            rows.Add(Row.Block("options", MeasureOptions, DrawOptions, "opt0", "opt1", "opt2", "opt3"));
            Tweak start = App.Find(BoostAuto.TweakId);
            autostartWhy = start != null && App.StateOf(start.Id) == TweakState.NotAvailable ? start.UnavailableReason() : null;
            rows.Add(Row.Section("Automático", null));
            rows.Add(Row.Block("auto", MeasureAuto, DrawAuto, "auto0", "auto1"));
            rows.Add(AutoGamesRow());

            List<ProcInfo> shown = new List<ProcInfo>(), small = new List<ProcInfo>(), rules = new List<ProcInfo>(), prot = new List<ProcInfo>();
            if (apps != null)
            {
                foreach (ProcInfo p in apps)
                {
                    if (p.Protected) prot.Add(p);
                    else if (!p.Running) rules.Add(p);
                    else if (Big(p)) shown.Add(p);
                    else small.Add(p);
                }
            }
            Row head = Row.Section("Apps abiertas", apps == null ? null : shown.Count.ToString());
            if (!active && apps != null)
            {
                head.Link = "Usar sugerencias";
                head.Disabled = !App.CanChange;
            }
            head.Icon = Tk.IcRefresh;
            head.IconTip = "Actualizar lista";
            rows.Add(head);

            if (apps == null)
            {
                if (failed) rows.Add(Row.EmptyState(Tk.IcWarning, "No se pudo leer la lista de apps.", "Reintentar", true));
                else for (int i = 0; i < 4; i++) rows.Add(Row.Bone());
            }
            else if (shown.Count + small.Count == 0)
            {
                Row empty = Row.EmptyState(Tk.IcBoost, "No hay otras apps abiertas. Game Boost solo aplicará las opciones marcadas.", null, false);
                empty.Height = 200;
                rows.Add(empty);
            }
            else
            {
                foreach (ProcInfo p in shown) rows.Add(AppRow(p, active));
                if (shown.Count == 0) showSmall = true;
            }
            if (apps != null)
            {
                bool cores = UserSettings.Current.BoostAffinity && coresAvailable;
                rows.Add(Row.Foot(Lang.Text(cores ? "Limitar baja la prioridad de los procesos secundarios de una app y los deja en los núcleos más lentos."
                                                  : "Limitar solo baja la prioridad de los procesos secundarios de una app.",
                                            "Abre el juego desde su lanzador, no desde una app limitada.")));
                if (small.Count > 0)
                {
                    rows.Add(Row.Disclose("small", Copy.N(small.Count, "Mostrar {0} proceso pequeño", "Mostrar {0} procesos pequeños"), showSmall));
                    if (showSmall) foreach (ProcInfo p in small) rows.Add(AppRow(p, active));
                }
                if (rules.Count > 0)
                {
                    rows.Add(Row.Disclose("rules", Copy.N(rules.Count, "{0} regla guardada para una app que no está abierta", "{0} reglas guardadas para apps que no están abiertas"), showRules));
                    if (showRules) foreach (ProcInfo p in rules) rows.Add(AppRow(p, active));
                }
                if (prot.Count > 0)
                {
                    rows.Add(Row.Disclose("protected", Copy.N(prot.Count, "{0} proceso protegido que Game Boost nunca toca", "{0} procesos protegidos que Game Boost nunca toca"), showProtected));
                    if (showProtected)
                    {
                        foreach (string group in new[] { GroupGames, "Sistema de Windows", "Drivers y audio", "Seguridad" })
                        {
                            foreach (ProcInfo p in prot)
                            {
                                if (ProtectedGroup(p.Name) != group) continue;
                                Row r = Row.Item(null, p.Name, null);
                                r.Meta = group;
                                r.Dim = true;
                                r.Static = true;
                                rows.Add(r);
                            }
                        }
                    }
                }
            }
            rows.Add(Row.Foot("Los juegos, sus lanzadores y los anti-cheat nunca se tocan."));
            List.SetRows(rows);
        }

        // ------------------------------------------------------------------ acciones

        private void OnSegChanged(Row r)
        {
            ProcInfo p = r.Data as ProcInfo;
            if (p == null || Ui.Static) return;
            p.Action = r.Seg == 0 ? BoostAction.Close : (r.Seg == 1 ? BoostAction.Limit : BoostAction.Ignore);
            GameBoost.SetAction(p.Name, p.Action);
            List.Invalidate();
        }

        private void OnAction(Row r, string id)
        {
            if (id == "toggle") { if (Active) Deactivate(); else Activate(); }
            else if (id == "again") Activate();
            else if (id == "details") App.ShowDetails();
            else if (id == "icon") LoadApps();
            else if (id == "empty") LoadApps();
            else if (id == "link") UseSuggestions();
            else if (id == "auto0") App.SetAutoBoost(!App.AutoBoost);
            else if (id == "auto1") App.SetAutostart(App.StateOf(BoostAuto.TweakId) != TweakState.Applied);
            else if (id == "add-game") AddGame();
            else if (id.StartsWith("del-game:"))
            {
                if (Ui.Static) return;
                BoostAuto.RemoveGame(id.Substring("del-game:".Length));
                Rebuild();
                LoadApps();
            }
            else if (id.StartsWith("opt")) FlipOption(id[3] - '0');
        }

        private void FlipOption(int i)
        {
            if (Ui.Static || Active) return;
            UserSettings s = UserSettings.Current;
            if (i == 0) s.BoostPowerPlan = !s.BoostPowerPlan;
            else if (i == 1)
            {
                if (!coresAvailable) return;
                s.BoostAffinity = !s.BoostAffinity;
            }
            else if (i == 2) s.BoostFlushDns = !s.BoostFlushDns;
            else
            {
                s.BoostTrimMemory = !s.BoostTrimMemory;
                s.BoostPurgeStandby = s.BoostTrimMemory;   // la memoria en espera va con la misma casilla (ux-spec 1.2)
            }
            s.Save();
            Rebuild();
        }

        private void UseSuggestions()
        {
            if (Ui.Static || apps == null) return;
            Dictionary<string, BoostAction> before = new Dictionary<string, BoostAction>(StringComparer.OrdinalIgnoreCase);
            foreach (ProcInfo p in apps)
            {
                if (p.Protected) continue;
                before[p.Name] = p.Action;
                p.Action = GameBoost.DefaultActionFor(p.Name);
                GameBoost.SetAction(p.Name, p.Action);
            }
            Rebuild();
            App.ToastMsg("Sugerencias aplicadas", "Deshacer", () =>
            {
                foreach (ProcInfo p in apps)
                {
                    BoostAction a;
                    if (!before.TryGetValue(p.Name, out a)) continue;
                    p.Action = a;
                    GameBoost.SetAction(p.Name, a);
                }
                Rebuild();
            });
        }

        /// <summary>Activa Game Boost. Solo pregunta (D7) cuando va a cerrar una app que nunca había cerrado.</summary>
        public void Activate()
        {
            if (Ui.Static || App.Busy || !App.CanChange) return;
            if (apps == null)
            {
                // Desde Inicio, antes de haber abierto esta página: primero hay que saber qué se cerraría.
                List<ProcInfo> list = null;
                App.RunRead("apps abiertas", () => { list = GameBoost.RunningApps(); foreach (ProcInfo p in list) if (!p.Protected && p.Running) Describe(p.Name); },
                    error => { if (error == null && list != null) { apps = list; Activate(); } });
                return;
            }
            List<string> closing = new List<string>(), fresh = new List<string>();
            HashSet<string> confirmed = Confirmed();
            foreach (ProcInfo p in apps)
            {
                if (p.Protected || !p.Running || p.Action != BoostAction.Close) continue;
                closing.Add(p.Name);
                if (!confirmed.Contains(p.Name)) fresh.Add(p.Name);
            }
            if (fresh.Count > 0)
            {
                DialogSpec d = new DialogSpec();
                d.Kind = DialogKind.Danger;
                d.Title = "Activar Game Boost";
                d.Body = "Se cerrarán estas apps. Guarda tu trabajo antes de continuar.";
                d.Items = new List<Row>();
                foreach (string n in closing)
                {
                    string shown;
                    lock (Names) { if (!Names.TryGetValue(n, out shown)) shown = n; }
                    Row it = Row.Item(n, shown, null);
                    it.Static = true;
                    d.Items.Add(it);
                }
                d.Note("Las apps cerradas no se abren de nuevo al desactivar Game Boost.");
                d.Action = "Cerrar apps y activar";
                if (!App.Ask(d).Confirmed) return;
                foreach (string n in closing) confirmed.Add(n);
                App.Persist(UserSettings.BoostConfirmedKey, string.Join("|", new List<string>(confirmed).ToArray()));
            }
            BoostResult res = null;
            working = true;
            bool started = App.RunTask("Activando Game Boost…", ctx => { res = GameBoost.Activate(UserSettings.Current); }, ctx => FinishActivate(ctx, res));
            if (!started) working = false;
            Rebuild();
        }

        /// <summary>Apps cuyo cierre el usuario ya confirmó alguna vez.</summary>
        private HashSet<string> Confirmed()
        {
            return new HashSet<string>(App.Recall(UserSettings.BoostConfirmedKey, "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Activación por el modo automático: sin diálogos, porque el usuario está abriendo un juego. Solo cierra las apps cuyo
        /// cierre ya se confirmó alguna vez; las demás se quedan abiertas y se avisa en los detalles.
        /// </summary>
        public bool ActivateAuto(string game, Action<bool> done)
        {
            if (Ui.Static || App.Busy || !App.CanChange) return false;
            HashSet<string> confirmed = Confirmed();
            BoostResult res = null;
            working = true;
            bool started = App.RunTask(Lang.F("Activando Game Boost para {0}…", game), ctx => { res = GameBoost.Activate(UserSettings.Current, confirmed); }, ctx =>
            {
                bool ok = FinishActivate(ctx, res);
                if (done != null) done(ok);
            });
            if (!started) working = false;
            Rebuild();
            return started;
        }

        /// <summary>Resultado de una activación (manual o automática) en la tarjeta y en los detalles. Devuelve si terminó bien.</summary>
        private bool FinishActivate(TaskCtx ctx, BoostResult res)
        {
            working = false;
            List<string[]> lines = new List<string[]>();
            problems = 0;
            if (res != null)
            {
                foreach (string l in res.Log)
                {
                    bool bad = l.StartsWith("No se ", StringComparison.OrdinalIgnoreCase);
                    if (bad) problems++;
                    lines.Add(new[] { bad ? "warn" : "ok", l, "" });
                }
                App.Persist("boostSince", Copy.Stamp(DateTime.Now));
                App.Persist("boostClosed", res.ClosedApps.ToString());
                App.Persist("boostLimited", res.LimitedApps.ToString());
            }
            bool ok = ctx.Error == null && res != null;
            if (!ok)
            {
                lines.Add(new[] { "error", "Game Boost", Copy.Reason(ctx.Error != null ? ctx.Error.Message : "") });
                App.SetDetails("No se pudo completar la tarea.", lines);
                App.ShowResult(Tone.Danger, "No se pudo completar la tarea.", true, false);
            }
            else
            {
                App.SetDetails(ActiveTitle(), lines);
                App.HideActivity();
            }
            LoadApps();
            return ok;
        }

        public void Deactivate() { Deactivate(null, null); }

        /// <summary>Desactivación por el modo automático, al cerrarse el juego.</summary>
        public bool DeactivateAuto(string game, Action<bool> done) { return Deactivate(game ?? "el juego", done); }

        private bool Deactivate(string closedGame, Action<bool> done)
        {
            if (Ui.Static || App.Busy) return false;
            bool plan = UserSettings.Current.BoostPowerPlan;
            BoostResult res = null;
            working = true;
            bool started = App.RunTask("Desactivando Game Boost…", ctx => { res = GameBoost.Deactivate(); }, ctx =>
            {
                working = false;
                problems = 0;
                if (ctx.Error != null || res == null)
                {
                    List<string[]> lines = new List<string[]>();
                    lines.Add(new[] { "error", "Game Boost", Copy.Reason(ctx.Error != null ? ctx.Error.Message : "") });
                    App.SetDetails("No se pudo completar la tarea.", lines);
                    App.ShowResult(Tone.Danger, "No se pudo completar la tarea.", true, false);
                }
                else
                {
                    App.HideActivity();
                    string what = closedGame != null ? Lang.F("Game Boost desactivado al cerrar {0}.", closedGame) : "Game Boost desactivado.";
                    App.ToastMsg(plan ? Lang.F("{0} Volvió tu plan de energía.", what) : what);
                }
                LoadApps();
                if (done != null) done(ctx.Error == null && res != null);
            });
            if (!started) working = false;
            Rebuild();
            return started;
        }
    }
}
