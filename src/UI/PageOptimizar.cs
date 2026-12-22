using System;
using System.Collections.Generic;
using System.Drawing;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Optimizar (ux-spec 2, visual-spec 7.3): cada ajuste es una fila con interruptor que prepara el cambio;
    /// nada toca el sistema hasta "Revisar y aplicar". Niveles en pestañas, temas como cabeceras, detalle en la propia fila.
    /// </summary>
    internal sealed class PageOptimizar : Page
    {
        /// <summary>Prefijo del id de las filas de la búsqueda que enlazan a un ajuste de la página Juegos.</summary>
        private const string GameLink = "juego:";

        private readonly FSearchBox search;
        private readonly FButton discard, review;
        private int level;
        private bool levelChosen, showUnavailable;

        public PageOptimizar(MainForm app)
            : base(app, "optimizar", "Optimizar", "Ajustes reversibles de Windows, la GPU y la red", Tk.IcTune)
        {
            search = new FSearchBox();
            search.Placeholder = "Buscar ajuste";
            search.QueryChanged += (s, e) => { List.ScrollToTop(); Rebuild(); };
            UseSlot(search, Tk.FieldW);
            UseTabs(Meta.Levels);
            UseBar();
            discard = new FButton("Descartar", BtnKind.Ghost);
            discard.Click += (s, e) => App.DiscardStaged();
            review = new FButton("Revisar y aplicar", BtnKind.Primary);
            review.Click += (s, e) => App.ReviewStaged();
            Bar.AddButton(discard);
            Bar.AddButton(review);

            List.Toggled += r => { Tweak t = r.Data as Tweak; if (t != null) App.ToggleStage(t); };
            List.Expanding += r => TweakRows.FillDetail(App, r);
            List.DisclosureClicked += r => { showUnavailable = !showUnavailable; Rebuild(); };
            List.RowClicked += OnRowClicked;
            List.Action += OnAction;
        }

        public void FocusSearch() { search.FocusInput(); }

        /// <summary>Solo para las capturas: escribe una búsqueda.</summary>
        public void SearchForShot(string text) { search.SetQuery(text); }

        /// <summary>Solo para las capturas: deja una fila con el aspecto de tener el puntero encima.</summary>
        public void HoverForShot(string id) { List.DebugHover(id); }

        /// <summary>Abre la pestaña del ajuste, lo despliega y lo deja a la vista (enlace desde Limpieza).</summary>
        public void Reveal(string id)
        {
            Tweak t = App.Find(id);
            if (t == null) return;
            search.Clear();
            level = Meta.Level(t);
            levelChosen = true;
            Tabs.Selected = level;
            // un ajuste que este equipo no admite está en el grupo plegado del final: se abre para que se vea el motivo
            if (App.StateOf(id) == TweakState.NotAvailable) showUnavailable = true;
            List.ExpandedId = id;
            Rebuild();
            List.EnsureVisible(List.Find(id));
        }

        protected override void OnTabChanged()
        {
            level = Tabs.Selected;
            levelChosen = true;
            App.Persist("optTab", level.ToString());
            List.ScrollToTop();
            Rebuild();
        }

        public override void Shown()
        {
            if (!levelChosen && App.Tweaks.Count > 0)
            {
                // Recomendados mientras quede alguno por activar; si no, la última pestaña usada.
                int last;
                if (App.PendingRecommended().Count == 0 && int.TryParse(App.Recall("optTab", "0"), out last) && last >= 0 && last < 3) level = last;
                Tabs.Selected = level;
                levelChosen = true;
            }
            Rebuild();
        }

        public override void Reload() { App.RefreshStates(null); }

        public override void DataChanged() { Rebuild(); }

        public override void BusyChanged()
        {
            base.BusyChanged();
            discard.Enabled = !App.Busy;
            review.Enabled = !App.Busy && App.CanChange;
            discard.Tip = App.Busy ? Copy.BusyTip : null;
            review.Tip = App.Busy ? Copy.BusyTip : null;
        }

        private void OnAction(Row r, string id)
        {
            if (id == "apply-rec") App.ApplyRecommended();
            else if (id == "retry")
            {
                Tweak t = r.Data as Tweak;
                if (t == null) return;
                App.RowErrors.Remove(t.Id);
                if (!App.Staged.ContainsKey(t.Id)) App.ToggleStage(t); else App.NotifyData();
            }
            else if (id == "empty")
            {
                if (search.Query.Length > 0) search.Clear(); else App.StartAnalysis();
            }
        }

        /// <summary>Un resultado de la búsqueda que vive en Juegos: abre ese juego con el ajuste desplegado.</summary>
        private void OnRowClicked(Row r)
        {
            Tweak t = r.Data as Tweak;
            if (t == null || t.Game == null) return;
            App.Navigate(App.Juegos.Key);
            App.Juegos.Reveal(t.Id);
        }

        // ------------------------------------------------------------------ filas

        private void Rebuild()
        {
            List<Row> rows = new List<Row>();
            bool loading = App.Tweaks.Count == 0 && App.Analyzing;
            string q = Meta.Fold(search.Query);
            search.Enabled = App.Tweaks.Count > 0;
            Tabs.Dimmed = q.Length > 0;

            if (loading)
            {
                Tabs.SetCounts(null);
                rows.Add(IntroRow(Meta.LevelIntro[level], false));
                for (int i = 0; i < 6; i++) rows.Add(Row.Bone());
            }
            else if (App.Tweaks.Count == 0)
            {
                Tabs.SetCounts(null);
                rows.Add(Row.EmptyState(Tk.IcWarning, "No se pudieron leer los ajustes.", "Reintentar", true));
            }
            else
            {
                UpdateCounts();
                if (q.Length > 0) BuildSearch(rows, q); else BuildLevel(rows);
            }
            List.SetRows(rows);
            UpdateBar();
        }

        private void UpdateCounts()
        {
            int[] active = new int[3], avail = new int[3];
            foreach (Tweak t in App.Tweaks)
            {
                if (!MainForm.InOptimizarPage(t)) continue;
                TweakState s = App.StateOf(t.Id);
                if (s == TweakState.NotAvailable) continue;
                int l = Meta.Level(t);
                avail[l]++;
                if (s == TweakState.Applied) active[l]++;
            }
            Tabs.SetCounts(new[] { active[0] + "/" + avail[0], active[1] + "/" + avail[1], active[2] + "/" + avail[2] });
        }

        private void UpdateBar()
        {
            int on = 0, off = 0;
            foreach (KeyValuePair<string, bool> kv in App.Staged) { if (kv.Value) on++; else off++; }
            int n = on + off;
            if (n > 0)
            {
                Bar.SetText(Copy.N(n, "{0} cambio pendiente", "{0} cambios pendientes"), TweakRows.StagedDetail(on, off));
            }
            ShowBar(n > 0);
        }

        private Row IntroRow(string text, bool button)
        {
            return Row.Block("intro", w => Tk.S(Tk.IntroH), (im, r) =>
            {
                int right = r.Right;
                if (button)
                {
                    // Primario mientras no haya nada preparado; con la barra de página visible baja a secundario.
                    BtnKind kind = BarShown ? BtnKind.Secondary : BtnKind.Primary;
                    int bw = Kit.ButtonWidth("Aplicar recomendados", kind, Tk.BtnM);
                    im.Button("apply-rec", new Rectangle(r.Right - bw, r.Y, bw, Tk.S(Tk.BtnM)), "Aplicar recomendados", kind,
                              !im.Locked && App.CanChange, false, im.Locked ? Copy.BusyTip : null);
                    right -= bw + Tk.S(16);
                }
                Gfx.Left(im.G, text, Tk.FBody, Tk.T2, r.X, r.Y, right - r.X, r.Height);
            }, button ? new[] { "apply-rec" } : new string[0]);
        }

        private void BuildLevel(List<Row> rows)
        {
            bool pendingRec = App.PendingRecommended().Count > 0;
            string intro = Meta.LevelIntro[level];
            if (level == 0 && !pendingRec) intro = "Todos los ajustes recomendados están activos.";
            rows.Add(IntroRow(intro, level == 0 && pendingRec));

            List<Tweak> unavailable = new List<Tweak>();
            foreach (string topic in Meta.Topics)
            {
                List<Tweak> inTopic = new List<Tweak>();
                int active = 0;
                foreach (Tweak t in App.Tweaks)
                {
                    if (!MainForm.InOptimizarPage(t) || Meta.Level(t) != level || Meta.Topic(t) != topic) continue;
                    TweakState s = App.StateOf(t.Id);
                    if (s == TweakState.NotAvailable) { unavailable.Add(t); continue; }
                    inTopic.Add(t);
                    if (s == TweakState.Applied) active++;
                }
                if (inTopic.Count == 0) continue;
                Row head = Row.Section(topic, null);
                head.Right = TweakRows.ActiveOf(active, inTopic.Count);
                rows.Add(head);
                foreach (Tweak t in inTopic) rows.Add(TweakRows.Build(App, t, false, null));
            }
            if (unavailable.Count > 0)
            {
                rows.Add(Row.Disclose("unavailable", Copy.N(unavailable.Count, "{0} ajuste no disponible en este equipo", "{0} ajustes no disponibles en este equipo"), showUnavailable));
                if (showUnavailable) foreach (Tweak t in unavailable) rows.Add(TweakRows.Build(App, t, false, null));
            }
        }

        private void BuildSearch(List<Row> rows, string q)
        {
            List<Row> found = new List<Row>(), dim = new List<Row>();
            foreach (Tweak t in App.Tweaks)
            {
                if (!MainForm.InOptimizarPage(t) || Meta.SearchText(t).IndexOf(q, StringComparison.Ordinal) < 0) continue;
                Row r = TweakRows.Build(App, t, true, null);
                if (App.StateOf(t.Id) == TweakState.NotAvailable) dim.Add(r); else found.Add(r);
            }
            // Los ajustes de cada juego están en la página Juegos. Aquí salen como enlaces, para que quien los busque en
            // Optimizar llegue a ellos en vez de leer "ningún ajuste coincide".
            List<Row> games = new List<Row>();
            foreach (Tweak t in App.Tweaks)
            {
                if (t.Game == null || !GameInstalled(t.Game) || Meta.SearchText(t).IndexOf(q, StringComparison.Ordinal) < 0) continue;
                games.Add(GameLinkRow(t));
            }
            int here = found.Count + dim.Count;
            if (here + games.Count == 0)
            {
                // Lo que escribió el usuario se enseña tal cual, aunque coincida con un texto de TweakLedger.
                const string none = "Ningún ajuste coincide con “{0}”.";
                string typed = search.Query;
                rows.Add(Row.EmptyState(Tk.IcSearch, Lang.Made(string.Format(none, typed), () => string.Format(Lang.T(none), typed)), "Borrar búsqueda", false));
                return;
            }
            if (here > 0)
            {
                rows.Add(Row.Section(Copy.N(here, "{0} resultado", "{0} resultados"), null));
                rows.AddRange(found);
                rows.AddRange(dim);
            }
            if (games.Count > 0)
            {
                Row head = Row.Section("En la página Juegos", null);
                head.Right = Copy.N(games.Count, "{0} resultado", "{0} resultados");
                rows.Add(head);
                rows.AddRange(games);
            }
        }

        private bool GameInstalled(string key)
        {
            if (App.Env == null || App.Env.Games == null) return false;
            foreach (GameInfo g in App.Env.Games) if (g.Def.Key == key) return g.Installed;
            return false;
        }

        /// <summary>Enlace a un ajuste de Juegos: se cambia allí, junto al resto del perfil del juego, así que aquí no lleva interruptor.</summary>
        private Row GameLinkRow(Tweak t)
        {
            Row r = Row.Item(GameLink + t.Id, Meta.Title(t), Meta.Benefit(t));
            r.Data = t;
            r.Clickable = true;
            TweakState s = App.StateOf(t.Id);
            bool target;
            if (App.Staged.TryGetValue(t.Id, out target)) { r.Note = target ? "Se activará" : "Se revertirá"; r.NoteTone = Tone.Accent; }
            else if (s == TweakState.NotAvailable) { r.Dim = true; r.Note = "No disponible"; }
            else if (s == TweakState.Applied) r.Note = "Activo";
            else if (s == TweakState.Partial) { r.Note = "Parcial"; r.NoteTone = Tone.Warning; }
            return r;
        }
    }
}
