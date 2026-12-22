using System;
using System.Collections.Generic;
using System.Drawing;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Juegos: una tarjeta con su carátula por cada juego conocido que está en el equipo. Al pulsar una tarjeta se abre la
    /// vista de ese juego: los ajustes que tiene ahora en su archivo, cómo lo tiene configurado el driver de NVIDIA y lo que
    /// Windows hace con él (optimizaciones de pantalla completa, prioridad), con los mismos interruptores que en Optimizar:
    /// preparan el cambio y nada toca el sistema hasta "Revisar y aplicar". El botón de los tres puntos de cada tarjeta abre
    /// su menú: ver sus ajustes, abrir su carpeta o desinstalarlo.
    /// </summary>
    internal sealed class PageJuegos : Page
    {
        private const string GridId = "grid", BackId = "back", HeroId = "hero", HeroMore = "hero-more";
        private const string CardZone = "card:", MoreZone = "more:";
        private const string FootText = "TweakLedger solo cambia opciones que el menú de cada juego ofrece y guarda el valor anterior de cada una. No modifica el programa ni los datos del juego.";

        /// <summary>Una tabla de solo lectura: cabecera, filas y, si hace falta, una línea al pie.</summary>
        private sealed class Table
        {
            public string[] Head;
            public List<string[]> Body = new List<string[]>();
            public List<bool> Quiet = new List<bool>();     // la última celda de la fila va atenuada
            public string Caption;
        }

        /// <summary>Medidas de la cuadrícula de tarjetas para un ancho de columna.</summary>
        private struct Grid
        {
            public int Cols, CardW, CoverH, CardH, Gap, RowGap;
        }

        /// <summary>Reparto del ancho de una tabla entre sus columnas, en tantos por ciento.</summary>
        private static readonly int[] TableParts = { 40, 30, 30 };

        private readonly FButton discard, review;
        private readonly GameCovers covers;
        private readonly List<GameInfo> cards = new List<GameInfo>();   // juegos de la cuadrícula, en su orden
        private bool showMissing;
        private string selected;        // clave del juego abierto; null = la cuadrícula
        private bool sample;            // solo capturas: todos los juegos conocidos como tarjetas
        private int gridScroll;         // dónde estaba la cuadrícula al abrir un juego, para volver al mismo sitio

        // Tabla "cómo está ahora" del juego abierto. Se vuelve a leer cuando cambian los estados (otro análisis, un cambio aplicado).
        private string nowKey;
        private object nowStamp;
        private Table nowTable;

        // Perfil del driver de NVIDIA del juego abierto: se lee en segundo plano, con la misma regla.
        private string nvKey;
        private object nvStamp;
        private GameProfiles.NvView nvView;
        private bool nvLoading;
        private int nvTicket;

        public PageJuegos(MainForm app)
            : base(app, "juegos", "Juegos", "El perfil competitivo de cada juego que tienes instalado", Tk.IcGames)
        {
            UseBar();
            discard = new FButton("Descartar", BtnKind.Ghost);
            discard.Click += (s, e) => App.DiscardStaged();
            review = new FButton("Revisar y aplicar", BtnKind.Primary);
            review.Click += (s, e) => App.ReviewStaged();
            Bar.AddButton(discard);
            Bar.AddButton(review);

            covers = new GameCovers(app, CoversChanged);
            Disposed += (s, e) => covers.Dispose();

            List.Toggled += r => { Tweak t = r.Data as Tweak; if (t != null) App.ToggleStage(t); };
            List.Expanding += OnExpanding;
            List.DisclosureClicked += r => { showMissing = !showMissing; Rebuild(); };
            List.ButtonClicked += r => { GameInfo g = r.Data as GameInfo; if (g != null) ShowAgain(g); };
            List.Action += OnAction;
            List.Context += OnContext;
            List.Back += () => { if (selected != null) BackToGrid(); };
        }

        // ------------------------------------------------------------------ navegación

        /// <summary>Abre la vista de un juego de la cuadrícula.</summary>
        public void Open(string key)
        {
            if (Game(key) == null) return;
            if (selected == null) gridScroll = List.ScrollOffset;
            selected = key;
            List.ExpandedId = null;
            Rebuild();
            List.ScrollToTop();
            List.SetFocus(BackId, BackId);
        }

        private void BackToGrid()
        {
            string key = selected;
            selected = null;
            List.ExpandedId = null;
            Rebuild();
            List.ScrollTo(gridScroll);
            if (key != null) List.SetFocus(GridId, CardZone + key);
        }

        /// <summary>Abre el juego de un ajuste, lo despliega y lo deja a la vista (resultados de la búsqueda de Optimizar).</summary>
        public void Reveal(string id)
        {
            if (id == null) return;
            string key = null;
            if (id.StartsWith("guide-", StringComparison.Ordinal)) key = id.Substring(6);
            else
            {
                Tweak t = App.Find(id);
                if (t != null) key = t.Game;
            }
            if (key != null && key != selected)
            {
                if (selected == null) gridScroll = List.ScrollOffset;
                selected = key;
            }
            List.ExpandedId = id;
            Rebuild();
            Row row = List.Find(id);
            if (row == null) List.ExpandedId = null;    // el juego no está en este equipo: se queda la cuadrícula
            else List.EnsureVisible(row);
        }

        private string FirstInstalled()
        {
            if (App.Env == null) return null;
            foreach (GameInfo g in App.Env.Games) if (g.Installed) return g.Def.Key;
            return null;
        }

        /// <summary>Solo para las capturas: despliega, del primer juego instalado, el ajuste cuyo id termina así (null = su guía de menú).</summary>
        public void RevealFirstForShot(string suffix)
        {
            string key = FirstInstalled();
            if (key == null) return;
            Reveal(suffix == null ? "guide-" + key : "game-" + key + suffix);
        }

        /// <summary>
        /// Solo para las capturas: como RevealFirstForShot, pero con el primer juego instalado en el que ese ajuste está
        /// disponible (el primero puede no admitirlo); si no lo está en ninguno, con el primero.
        /// </summary>
        public void RevealAvailableForShot(string suffix)
        {
            if (App.Env == null) return;
            foreach (GameInfo g in App.Env.Games)
            {
                string id = "game-" + g.Def.Key + suffix;
                if (!g.Installed || App.Find(id) == null || App.StateOf(id) == TweakState.NotAvailable) continue;
                Reveal(id);
                return;
            }
            RevealFirstForShot(suffix);
        }

        /// <summary>Solo para las capturas: abre el primer juego instalado. Devuelve false si no hay ninguno.</summary>
        public bool OpenFirstForShot()
        {
            string key = FirstInstalled();
            if (key == null) return false;
            if (selected != key) Open(key);
            return true;
        }

        /// <summary>Solo para las capturas: lleva la vista del juego abierto hasta una de sus filas.</summary>
        public void ScrollToForShot(string id)
        {
            Row row = List.Find(id);
            if (row != null) List.ScrollTo(row.Y - Tk.S(8));
        }

        /// <summary>Solo para las capturas: vuelve a la cuadrícula.</summary>
        public void GridForShot()
        {
            selected = null;
            List.ExpandedId = null;
            Rebuild();
            List.ScrollToTop();
        }

        /// <summary>Solo para las capturas: enseña como tarjetas todos los juegos conocidos, estén o no instalados.</summary>
        public void SampleForShot(bool on)
        {
            sample = on;
            GridForShot();
        }

        /// <summary>Solo para las capturas: la primera tarjeta, como con el puntero encima.</summary>
        public void HoverFirstForShot()
        {
            if (cards.Count > 0) List.DebugHover(GridId, CardZone + cards[0].Def.Key);
        }

        /// <summary>Solo para las capturas: hay una tarjeta de un juego instalado que pulsar.</summary>
        public bool HasCardForShot { get { return selected == null && IndexOf(FirstInstalled()) >= 0; } }

        /// <summary>
        /// Solo para las capturas: pulsa la primera tarjeta instalada (what 0), su botón de los tres puntos (1) o hace clic
        /// derecho sobre ella (2) por el mismo camino que el ratón: la zona que la lista registró bajo ese punto al pintarse.
        /// Devuelve false si había tarjeta y el clic no hizo lo que debía (abrir el juego, en el primer caso).
        /// </summary>
        public bool ClickFirstForShot(int what)
        {
            string key = FirstInstalled();
            Row r = List.Find(GridId);
            int at = IndexOf(key);
            if (key == null || r == null || at < 0) return true;        // sin juegos instalados no hay nada que pulsar
            Rectangle cover, title, dots;
            CardRects(GridFor(List.ColumnW), new Rectangle(List.ColumnX, r.Y - List.ScrollOffset, List.ColumnW, r.H), at, out cover, out title, out dots);
            Rectangle hit = what == 1 ? dots : cover;
            if (!List.DebugClickAt(new Point(hit.X + hit.Width / 2, hit.Y + hit.Height / 2), what == 2)) return false;
            return what != 0 || selected == key;
        }

        /// <summary>Solo para las capturas: pulsa «Todos los juegos» por el camino de un clic. false si no devolvió a la cuadrícula.</summary>
        public bool ClickBackForShot()
        {
            Row r = List.Find(BackId);
            if (r == null) return selected == null;
            List.DebugClickAt(new Point(List.ColumnX + Tk.S(48), r.Y - List.ScrollOffset + r.H / 2), false);
            return selected == null;
        }

        /// <summary>Solo para las capturas: la vista abierta, desde arriba.</summary>
        public void TopForShot() { List.ScrollToTop(); }

        /// <summary>Solo para las capturas: ya no queda ninguna imagen ni ningún perfil por leer.</summary>
        public bool ReadyForShot { get { return covers.Idle && !nvLoading; } }

        public override void Shown()
        {
            selected = null;
            List.ExpandedId = null;
            covers.Recheck();
            Rebuild();
            List.ScrollToTop();
        }

        /// <summary>Pulsar "Juegos" en la barra lateral estando ya aquí: vuelve a la lista de juegos.</summary>
        public override void Reselected()
        {
            if (selected != null) BackToGrid(); else List.ScrollToTop();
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

        // ------------------------------------------------------------------ acciones

        private GameInfo Game(string key)
        {
            if (key == null) return null;
            foreach (GameInfo g in cards) if (g.Def.Key == key) return g;
            return null;
        }

        private int IndexOf(string key)
        {
            for (int i = 0; i < cards.Count; i++) if (cards[i].Def.Key == key) return i;
            return -1;
        }

        private void OnAction(Row r, string id)
        {
            if (id == null) return;
            if (id == "retry")
            {
                Tweak t = r.Data as Tweak;
                if (t == null) return;
                App.RowErrors.Remove(t.Id);
                if (!App.Staged.ContainsKey(t.Id)) App.ToggleStage(t); else App.NotifyData();
            }
            else if (id == "empty") App.StartAnalysis();
            else if (id == BackId) BackToGrid();
            else if (id == HeroMore)
            {
                GameInfo g = Game(selected);
                Rectangle anchor;
                if (g != null && HeroMoreAnchor(out anchor)) ShowMenu(g, anchor, false);
            }
            else if (id.StartsWith(CardZone, StringComparison.Ordinal)) Open(id.Substring(CardZone.Length));
            else if (id.StartsWith(MoreZone, StringComparison.Ordinal))
            {
                string key = id.Substring(MoreZone.Length);
                GameInfo g = Game(key);
                Rectangle anchor;
                if (g != null && MoreAnchor(key, out anchor)) ShowMenu(g, anchor, false);
            }
        }

        /// <summary>Clic derecho sobre una tarjeta (el menú nace en el puntero) o tecla de menú con una tarjeta enfocada.</summary>
        private void OnContext(Row r, string id, Rectangle rect, bool atPoint)
        {
            if (id == null) return;
            string key;
            if (id.StartsWith(CardZone, StringComparison.Ordinal)) key = id.Substring(CardZone.Length);
            else if (id.StartsWith(MoreZone, StringComparison.Ordinal)) key = id.Substring(MoreZone.Length);
            else if (id == HeroMore) key = selected;
            else return;
            GameInfo g = Game(key);
            if (g == null) return;
            if (atPoint) { ShowMenu(g, rect, true); return; }
            Rectangle anchor;
            if (id == HeroMore ? HeroMoreAnchor(out anchor) : MoreAnchor(key, out anchor)) ShowMenu(g, anchor, false);
        }

        /// <summary>Opciones del menú de un juego. Devuelve cuántas hay.</summary>
        private int MenuOf(GameInfo g, List<string> items, List<Action> acts)
        {
            string key = g.Def.Key;
            int n = 0;
            if (selected == null)
            {
                n++;
                if (items != null) { items.Add("Ver ajustes"); acts.Add(() => Open(key)); }
            }
            string dir = g.RootDir ?? g.InstallDir;
            if (dir != null)
            {
                n++;
                if (items != null) { items.Add("Abrir la carpeta del juego"); acts.Add(() => MainForm.OpenFolder(dir)); }
            }
            if (g.InstallDir != null)
            {
                n++;
                if (items != null) { items.Add("Desinstalar…"); acts.Add(() => App.UninstallGame(g)); }
            }
            else if (g.Installed)
            {
                // Se reconoce solo por su archivo de ajustes: no hay nada que desinstalar, pero la tarjeta se puede quitar.
                n++;
                if (items != null) { items.Add("Quitar de esta lista"); acts.Add(() => HideGame(g)); }
            }
            return n;
        }

        /// <param name="anchor">Rectángulo del botón (o punto del clic derecho) en coordenadas de la lista.</param>
        private void ShowMenu(GameInfo g, Rectangle anchor, bool atPoint)
        {
            List<string> items = new List<string>();
            List<Action> acts = new List<Action>();
            if (MenuOf(g, items, acts) == 0) return;
            // El menú no sale de la columna de la página: el de la primera tarjeta, alineado a la derecha, taparía la barra lateral.
            Rectangle column = List.RectangleToScreen(new Rectangle(List.ColumnX, 0, List.ColumnW, List.Height));
            App.OpenMenuAt(List.RectangleToScreen(anchor), items.ToArray(), acts.ToArray(), atPoint, column);
        }

        /// <summary>Quita de la lista un juego que solo se reconoce por el archivo de ajustes que dejó en el disco.</summary>
        private void HideGame(GameInfo g)
        {
            if (Ui.Static) return;
            if (App.Busy || App.Analyzing) { App.ToastMsg(Copy.BusyTip); return; }
            string key = g.Def.Key;
            GameLibrary.RememberGone(key, true);
            if (selected == key) BackToGrid();
            App.StartAnalysis();
            App.ToastMsg(Lang.F("{0} ya no aparece en Juegos", g.Def.Name), "Deshacer", () =>
            {
                GameLibrary.RememberGone(key, false);
                App.StartAnalysis();
            });
        }

        private void ShowAgain(GameInfo g)
        {
            if (Ui.Static) return;
            if (App.Busy || App.Analyzing) { App.ToastMsg(Copy.BusyTip); return; }
            GameLibrary.RememberGone(g.Def.Key, false);
            App.StartAnalysis();
        }

        private void OnExpanding(Row r)
        {
            GameDef d = r.Data as GameDef;
            if (d == null) { TweakRows.FillDetail(App, r); return; }
            List<Detail> l = new List<Detail>();
            if (d.Settings.Length == 0 && !string.IsNullOrEmpty(d.ConfigWhyNot))
            {
                l.Add(Detail.Heading("Por qué TweakLedger no lo cambia por ti"));
                l.Add(Detail.Para(d.ConfigWhyNot));
            }
            l.Add(Detail.Heading("En el menú de ajustes del juego"));
            for (int i = 0; i < d.MenuGuide.Length; i++) l.Add(Detail.Step(i + 1, d.MenuGuide[i]));
            l.Add(Detail.Para("Son recomendaciones para competir: priorizan fotogramas y respuesta sobre calidad de imagen. Los nombres pueden variar un poco con cada actualización del juego."));
            r.Details = l;
        }

        // ------------------------------------------------------------------ filas

        private void Rebuild()
        {
            List<Row> rows = new List<Row>();
            cards.Clear();
            bool loading = App.Tweaks.Count == 0 && App.Analyzing;
            if (loading)
            {
                selected = null;
                rows.Add(Row.Block("grid-wait", MeasureBones, DrawBones));
            }
            else if (App.Tweaks.Count == 0 || App.Env == null)
            {
                selected = null;
                rows.Add(Row.EmptyState(Tk.IcWarning, "No se pudieron leer los juegos.", "Reintentar", true));
            }
            else
            {
                GameInfo open = null;
                foreach (GameInfo g in App.Env.Games)
                {
                    if (!g.Installed && !sample) continue;
                    cards.Add(g);
                    if (g.Def.Key == selected) open = g;
                }
                RequestCovers();
                if (open == null) selected = null;      // el juego abierto ya no está en el equipo: vuelve la lista
                if (open != null) BuildGame(rows, open); else BuildGrid(rows);
            }
            List.SetRows(rows);
            UpdateBar();
        }

        /// <summary>Las imágenes solo se leen cuando la página está a la vista: al abrir TweakLedger no hacen falta.</summary>
        private void RequestCovers()
        {
            if (App.Current != this || App.Env == null || cards.Count == 0) return;
            covers.Request(cards, App.Env.Library);
        }

        private void CoversChanged()
        {
            RequestCovers();    // una instalación que cambió mientras se leía su imagen se pide otra vez
            List.Invalidate();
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

        /// <summary>Ajustes de un juego: cuántos están activos, cuántos se pueden usar aquí y cuántos tienen un cambio preparado.</summary>
        private void Count(GameDef d, out int active, out int available, out int staged)
        {
            active = 0;
            available = 0;
            staged = 0;
            foreach (Tweak t in App.Tweaks)
            {
                if (t.Game != d.Key) continue;
                if (App.Staged.ContainsKey(t.Id)) staged++;
                TweakState s = App.StateOf(t.Id);
                if (s == TweakState.NotAvailable) continue;
                available++;
                if (s == TweakState.Applied) active++;
            }
        }

        // ------------------------------------------------------------------ cuadrícula de juegos

        private static Grid GridFor(int width)
        {
            Grid k = new Grid();
            k.Gap = Tk.S(Tk.CoverGap);
            k.RowGap = Tk.S(Tk.CoverRowGap);
            k.Cols = Math.Max(1, (width + k.Gap) / (Tk.S(Tk.CoverMinW) + k.Gap));
            k.CardW = Math.Max(1, (width - (k.Cols - 1) * k.Gap) / k.Cols);
            k.CoverH = (int)Math.Round(k.CardW * Tk.CoverRatio);
            k.CardH = k.CoverH + Tk.S(Tk.CoverTitleGap) + Tk.S(Tk.CoverTitleH) + Tk.S(Tk.CoverCaptionH);
            return k;
        }

        /// <summary>Dónde va cada parte de la tarjeta número index: la carátula, el título y el botón de los tres puntos.</summary>
        private static void CardRects(Grid k, Rectangle block, int index, out Rectangle cover, out Rectangle title, out Rectangle more)
        {
            int x = block.X + (index % k.Cols) * (k.CardW + k.Gap);
            int y = block.Y + (index / k.Cols) * (k.CardH + k.RowGap);
            cover = new Rectangle(x, y, k.CardW, k.CoverH);
            int ty = cover.Bottom + Tk.S(Tk.CoverTitleGap), th = Tk.S(Tk.CoverTitleH), b = Tk.S(Tk.BtnS);
            more = new Rectangle(x + k.CardW - b, ty + (th - b) / 2, b, b);
            title = new Rectangle(x, ty, k.CardW - b - Tk.S(4), th);
        }

        /// <summary>El botón de los tres puntos de una tarjeta, en coordenadas de la lista tal como está desplazada ahora.</summary>
        private bool MoreAnchor(string key, out Rectangle rect)
        {
            rect = Rectangle.Empty;
            Row r = List.Find(GridId);
            int at = IndexOf(key);
            if (r == null || at < 0) return false;
            Rectangle cover, title;
            CardRects(GridFor(List.ColumnW), new Rectangle(List.ColumnX, r.Y - List.ScrollOffset, List.ColumnW, r.H), at, out cover, out title, out rect);
            return true;
        }

        private void BuildGrid(List<Row> rows)
        {
            if (cards.Count == 0)
            {
                rows.Add(Row.EmptyState(Tk.IcGames, "No se encontró instalado ninguno de los juegos que TweakLedger conoce.", null, false));
            }
            else
            {
                string[] stops = new string[cards.Count];
                for (int i = 0; i < cards.Count; i++) stops[i] = CardZone + cards[i].Def.Key;
                int count = cards.Count;
                Row grid = null;
                grid = Row.Block(GridId, cw =>
                {
                    Grid k = GridFor(cw);
                    grid.StopCols = k.Cols;     // las flechas arriba y abajo saltan una línea de tarjetas
                    int lines = (count + k.Cols - 1) / k.Cols;
                    return lines * k.CardH + (lines - 1) * k.RowGap;
                }, DrawGrid, stops);
                rows.Add(grid);
            }

            List<GameInfo> missing = new List<GameInfo>();
            foreach (GameInfo g in App.Env.Games) if (!g.Installed && !sample) missing.Add(g);
            if (missing.Count > 0)
            {
                bool open = showMissing || cards.Count == 0;
                Row more = Row.Disclose("missing", Copy.N(missing.Count, "{0} juego compatible que no está instalado", "{0} juegos compatibles que no están instalados"), open);
                if (cards.Count > 0) more.GapBefore = Tk.CoverRowGap;
                rows.Add(more);
                if (open) foreach (GameInfo g in missing) rows.Add(MissingRow(g));
            }
            rows.Add(Row.Foot(Lang.Text(FootText, "Las carátulas salen de archivos que ya están en tu disco: TweakLedger no descarga imágenes.")));
        }

        private Row MissingRow(GameInfo g)
        {
            // Un juego que el usuario quitó de la lista (o desinstaló desde aquí) y que dejó su archivo de ajustes: se puede volver a mostrar.
            bool hidden = g.ConfigFile != null && App.Env.Library != null && App.Env.Library.Gone.Contains(g.Def.Key);
            Row r = Row.Item("missing-" + g.Def.Key, g.Def.Name,
                hidden ? "Se quitó de esta lista. Su archivo de ajustes sigue en el disco."
                       : "Cuando lo instales y lo abras una vez, aparecerá aquí con su perfil.");
            if (hidden)
            {
                r.Data = g;
                r.Trail = Trail.Button;
                r.Button = "Mostrar";
            }
            else
            {
                r.Dim = true;
                r.Static = true;
            }
            return r;
        }

        private void DrawGrid(Im im, Rectangle r)
        {
            Graphics g = im.G;
            Grid k = GridFor(r.Width);
            int radius = Tk.S(Tk.R10), viewH = List.Height;
            for (int i = 0; i < cards.Count; i++)
            {
                GameInfo info = cards[i];
                string cardId = CardZone + info.Def.Key, moreId = MoreZone + info.Def.Key;
                Rectangle cover, title, more;
                CardRects(k, r, i, out cover, out title, out more);
                bool visible = cover.Y + k.CardH > 0 && cover.Y < viewH;
                if (visible)
                {
                    bool hot = im.Hot(cardId), down = hot && im.Down(cardId);
                    covers.Draw(g, info.Def.Key, cover, Tk.R10);
                    if (hot) Gfx.FillRR(g, Tk.White(down ? Tk.CoverPressA : Tk.CoverHoverA), cover, radius);
                    Gfx.StrokeRR(g, hot ? Tk.T3 : Tk.BorderDefault, cover, radius);
                    if (im.Focus(cardId)) Kit.FocusRing(g, cover, Tk.R10);
                    Gfx.Left(g, info.Def.Name, Tk.FRow, Tk.T1, title);
                    int active, available, staged;
                    Count(info.Def, out active, out available, out staged);
                    string caption;
                    if (staged > 0) caption = Copy.N(staged, "{0} cambio pendiente", "{0} cambios pendientes");
                    else if (available == 0) caption = info.Installed ? "Sin ajustes disponibles" : "No instalado";
                    else caption = TweakRows.ActiveOf(active, available);
                    Gfx.Left(g, caption, Tk.FCap, staged > 0 ? Tk.AccentText : Tk.T3, cover.X, title.Bottom, k.CardW, Tk.S(Tk.CoverCaptionH));
                }
                // Las zonas se registran aunque la tarjeta no se vea todavía: el teclado puede llevar el foco hasta ella.
                im.Area(cardId, new Rectangle(cover.X, cover.Y, k.CardW, title.Bottom - cover.Y), true, null);
                if (visible) im.IconButton(moreId, more, Tk.IcMore, Tk.IconM, true, "Más opciones");
                else im.Area(moreId, more, true, "Más opciones");
            }
        }

        private static int MeasureBones(int cw) { return GridFor(cw).CardH; }

        /// <summary>Mientras se analiza el equipo por primera vez: el hueco de unas cuantas tarjetas.</summary>
        private static void DrawBones(Im im, Rectangle r)
        {
            Grid k = GridFor(r.Width);
            for (int i = 0; i < Math.Min(k.Cols, 4); i++)
            {
                Rectangle cover, title, more;
                CardRects(k, r, i, out cover, out title, out more);
                Kit.Bone(im.G, cover.X, cover.Y, cover.Width, cover.Height, Tk.R10);
                Kit.Bone(im.G, title.X, title.Y + (title.Height - Tk.S(12)) / 2, title.Width * 2 / 3, Tk.S(12), Tk.R4);
            }
        }

        // ------------------------------------------------------------------ vista de un juego

        private void BuildGame(List<Row> rows, GameInfo g)
        {
            GameDef d = g.Def;
            rows.Add(Row.Block(BackId, cw => Tk.S(Tk.BtnM), DrawBack, BackId));
            Row hero = Row.Block(HeroId, cw => Tk.S(Tk.GameHeadCoverH) + 2 * Tk.S(Tk.GameHeadPad), (im, rect) => DrawHero(im, rect, g), HeroMore);
            hero.GapBefore = 4;
            rows.Add(hero);

            string nvId = "game-" + d.Key + "-nvidia", fsoId = "game-" + d.Key + "-fso", prioId = "prio-" + d.Key;
            List<Tweak> inGame = new List<Tweak>(), inWindows = new List<Tweak>();
            Tweak nv = null;
            foreach (Tweak t in App.Tweaks)
            {
                if (t.Game != d.Key) continue;
                if (t.Id == nvId) nv = t;
                else if (t.Id == fsoId || t.Id == prioId) inWindows.Add(t);
                else inGame.Add(t);
            }

            // Lo que el juego guarda en su propio archivo de ajustes, y lo que hay que poner a mano en su menú.
            if (inGame.Count > 0 || d.MenuGuide.Length > 0)
            {
                rows.Add(Row.Section("En el juego", null));
                foreach (Tweak t in inGame) rows.Add(TweakRows.Build(App, t, false, t.Short));
                // Justo debajo de su ajuste: lo que el archivo del juego tiene ahora, opción por opción.
                Table now = CurrentSettings(g, inGame);
                if (now != null) rows.Add(TableRow("now", now));
                if (d.MenuGuide.Length > 0)
                {
                    Row guide = Row.Item("guide-" + d.Key, "Qué poner en el menú del juego",
                        d.Settings.Length == 0 && !string.IsNullOrEmpty(d.ConfigWhyNot)
                            ? "TweakLedger no edita los ajustes de este juego: aquí tienes qué cambiar a mano."
                            : "Lo que conviene ajustar a mano para competir.");
                    guide.Data = d;
                    guide.Expandable = true;
                    guide.Note = Copy.N(d.MenuGuide.Length, "{0} paso", "{0} pasos");
                    if (now != null) guide.GapBefore = 8;
                    rows.Add(guide);
                }
            }

            // Cómo tiene el driver de NVIDIA configurado este juego.
            if (nv != null)
            {
                rows.Add(Row.Section("En el driver de NVIDIA", null));
                rows.Add(TweakRows.Build(App, nv, false, nv.Short));
                if (g.Installed && App.Env.Hw != null && App.Env.Hw.HasNvidia) rows.Add(NvRow(d));
            }

            // Lo que Windows hace con el programa del juego.
            if (inWindows.Count > 0)
            {
                rows.Add(Row.Section("En Windows", null));
                foreach (Tweak t in inWindows) rows.Add(TweakRows.Build(App, t, false, t.Short));
            }
            rows.Add(Row.Foot(FootText));
        }

        private void DrawBack(Im im, Rectangle r)
        {
            int icon = Tk.S(Tk.IconM), gap = Tk.S(4);
            Gfx.IconIn(im.G, Tk.IcChevronLeft, Tk.IconS, Tk.AccentText, new Rectangle(r.X, r.Y, icon, r.Height));
            im.Area(BackId, new Rectangle(r.X, r.Y, icon + gap, r.Height), true, null);
            im.Link(BackId, r.X + icon + gap, r.Y, r.Height, "Todos los juegos", true);
        }

        private static Rectangle HeroMoreRect(Rectangle hero)
        {
            int pad = Tk.S(Tk.GameHeadPad), b = Tk.S(Tk.BtnM);
            return new Rectangle(hero.Right - pad - b, hero.Y + pad, b, b);
        }

        private bool HeroMoreAnchor(out Rectangle rect)
        {
            rect = Rectangle.Empty;
            Row r = List.Find(HeroId);
            if (r == null) return false;
            rect = HeroMoreRect(new Rectangle(List.ColumnX, r.Y - List.ScrollOffset, List.ColumnW, r.H));
            return true;
        }

        /// <summary>Cabecera del juego: su carátula en pequeño, el nombre, dónde está instalado, el resumen de sus ajustes y su menú.</summary>
        private void DrawHero(Im im, Rectangle r, GameInfo info)
        {
            Graphics g = im.G;
            GameDef d = info.Def;
            int pad = Tk.S(Tk.GameHeadPad);
            Kit.Container(g, r);
            Rectangle thumb = new Rectangle(r.X + pad, r.Y + pad, Tk.S(Tk.GameHeadCoverW), Tk.S(Tk.GameHeadCoverH));
            covers.Draw(g, d.Key, thumb, Tk.R6);
            Gfx.StrokeRR(g, Tk.BorderDefault, thumb, Tk.S(Tk.R6));

            Rectangle more = HeroMoreRect(r);
            int x = thumb.Right + pad, wide = r.Right - pad - x, nameH = Tk.S(28), lineH = Tk.S(20), gap = Tk.S(4);
            int y = thumb.Y + (thumb.Height - (nameH + 2 * (lineH + gap))) / 2;
            Gfx.Left(g, d.Name, Tk.FTitle, Tk.T1, x, y, more.X - Tk.S(8) - x, nameH);
            y += nameH + gap;

            string dir = info.RootDir ?? info.InstallDir, where;
            if (dir != null) where = Lang.F("Instalado en {0}", dir);
            else if (info.Installed) where = "Reconocido por su archivo de ajustes: no se encontró su carpeta de instalación.";
            else where = "No está instalado en este equipo.";
            Gfx.Left(g, where, Tk.FBody, Tk.T3, x, y, wide, lineH);
            y += lineH + gap;

            int active, available, staged;
            Count(d, out active, out available, out staged);
            string status = available == 0 ? "Sin ajustes disponibles" : Lang.N(available, "{0} de {1} ajuste activo", "{0} de {1} ajustes activos", active, available);
            int sw = Gfx.W(status, Tk.FBody);
            Gfx.Left(g, status, Tk.FBody, Tk.T2, x, y, wide, lineH);
            if (staged > 0)
            {
                int sx = x + sw;
                sx += Gfx.MidDot(g, Tk.FBody, Tk.T3, sx, y, lineH);
                Gfx.Left(g, Copy.N(staged, "{0} cambio pendiente", "{0} cambios pendientes"), Tk.FBody, Tk.AccentText, sx, y, r.Right - pad - sx, lineH);
            }
            im.IconButton(HeroMore, more, Tk.IcMore, Tk.IconM, MenuOf(info, null, null) > 0, "Más opciones");
        }

        /// <summary>
        /// Los ajustes que el juego tiene ahora en su archivo, junto a lo que TweakLedger pondría. Sale de la vista previa de
        /// los ajustes del juego, así que solo existe para los juegos cuyo archivo TweakLedger sabe leer.
        /// </summary>
        private Table CurrentSettings(GameInfo g, List<Tweak> inGame)
        {
            GameDef d = g.Def;
            if (nowKey == d.Key && ReferenceEquals(nowStamp, App.States)) return nowTable;
            nowKey = d.Key;
            nowStamp = App.States;
            nowTable = null;
            Table t = new Table();
            t.Head = new[] { "Opción del juego", "Ahora", "Recomendado" };
            foreach (Tweak tw in inGame)
            {
                if (tw.Preview == null || App.StateOf(tw.Id) == TweakState.NotAvailable) continue;
                List<string[]> list = null;
                try { list = tw.Preview(); }
                catch (Exception ex) { Ui.Warn("ajustes de " + d.Name, ex); }
                if (list == null) continue;
                foreach (string[] p in list)
                {
                    if (p == null || p.Length < 3) continue;
                    t.Body.Add(new[] { p[0], p[1], p[2] ?? "Ya está así" });
                    t.Quiet.Add(p[2] == null);
                }
            }
            if (t.Body.Count == 0) return null;
            string file = null;
            try { if (!string.IsNullOrEmpty(g.ConfigFile)) file = System.IO.Path.GetFileName(g.ConfigFile); }
            catch (ArgumentException) { }
            t.Caption = string.IsNullOrEmpty(file)
                ? Lang.F("Leído ahora del archivo donde {0} guarda sus ajustes.", d.Name)
                : Lang.F("Leído ahora de {0}, el archivo donde {1} guarda sus ajustes.", file, d.Name);
            nowTable = t;
            return nowTable;
        }

        /// <summary>El perfil del driver para el juego: tabla, o el aviso de que se está leyendo, de que no hay perfil o de por qué no se pudo leer.</summary>
        private Row NvRow(GameDef d)
        {
            if (nvKey != d.Key || !ReferenceEquals(nvStamp, App.States)) LoadNv(d);
            GameProfiles.NvView v = nvView;
            if (v == null) return MessageRow("nv-view", "Leyendo el perfil del driver…", true);
            if (v.Error != null)
            {
                // El motivo puede ser una frase entera (con su punto) o lo que devolvió una función del driver (sin él).
                string why = v.Error.EndsWith(".", StringComparison.Ordinal) ? v.Error : Lang.F("{0}.", v.Error);
                return MessageRow("nv-view", Lang.F("No se pudo leer el perfil del driver de NVIDIA: {0}", why), false);
            }
            if (v.Profile == null || v.Rows.Count == 0)
                return MessageRow("nv-view", Lang.F("El driver de NVIDIA no trae un perfil para {0}: con este juego rige su configuración global.", d.Name), false);
            Table t = new Table();
            t.Head = new[] { "Ajuste del driver", "Valor para este juego", "De dónde sale" };
            foreach (string[] p in v.Rows)
            {
                if (p == null || p.Length < 3) continue;
                t.Body.Add(p);
                t.Quiet.Add(true);
            }
            t.Caption = Lang.F("Perfil del driver: {0}. Es el mismo que ves en el Panel de control de NVIDIA, en «Configuración de programa».", v.Profile);
            return TableRow("nv-view", t);
        }

        private void LoadNv(GameDef d)
        {
            if (nvKey != d.Key) nvView = null;      // con otro juego, la tabla anterior no vale; con el mismo, se ve hasta que llegue la nueva
            nvKey = d.Key;
            nvStamp = App.States;
            nvLoading = true;
            int ticket = ++nvTicket;
            GameProfiles.NvView read = null;
            App.RunRead("perfil de NVIDIA de " + d.Name, () => { read = GameProfiles.NvProfileView(d); }, error =>
            {
                if (ticket != nvTicket) return;     // entretanto se pidió otra lectura
                nvLoading = false;
                if (read == null)
                {
                    read = new GameProfiles.NvView();
                    read.Error = error != null ? Copy.Reason(error.Message) : "el driver no respondió";
                }
                nvView = read;
                if (selected == d.Key) Rebuild();
            });
        }

        // ------------------------------------------------------------------ bloques de solo lectura

        private static Row TableRow(string id, Table t)
        {
            Row r = Row.Block(id, cw => TablePass(null, new Rectangle(0, 0, cw, 0), t), (im, rect) => TablePass(im, rect, t));
            r.GapBefore = 8;
            return r;
        }

        /// <summary>Mide (im == null) o pinta una tabla. Una celda que no cabe en una línea se parte en varias.</summary>
        private static int TablePass(Im im, Rectangle r, Table t)
        {
            Graphics g = im != null ? im.G : null;
            int pad = Tk.S(Tk.TablePadX), gap = Tk.S(16), n = t.Head.Length;
            int inner = r.Width - 2 * pad - (n - 1) * gap;
            int[] xs = new int[n], ws = new int[n], hs = new int[n];
            int x = r.X + pad;
            for (int i = 0; i < n; i++)
            {
                ws[i] = Math.Max(Tk.S(40), inner * TableParts[Math.Min(i, TableParts.Length - 1)] / 100);
                xs[i] = x;
                x += ws[i] + gap;
            }
            int y = r.Y, headH = Tk.S(Tk.TableHeadH);
            if (g != null)
            {
                Kit.Container(g, r);
                for (int i = 0; i < n; i++) Gfx.Left(g, t.Head[i], Tk.FCap, Tk.T3, xs[i], y, ws[i], headH);
            }
            y += headH;
            for (int k = 0; k < t.Body.Count; k++)
            {
                string[] cells = t.Body[k];
                int rowH = Tk.S(Tk.TableRowH);
                for (int i = 0; i < n; i++)
                {
                    hs[i] = i < cells.Length ? Gfx.WrapH(cells[i], Tk.FBody, ws[i]) : 0;
                    rowH = Math.Max(rowH, hs[i] + Tk.S(12));
                }
                if (g != null)
                {
                    Gfx.HLine(g, Tk.BorderSubtle, r.X + 1, r.Right - 1, y);
                    for (int i = 0; i < n && i < cells.Length; i++)
                    {
                        Color c = i == 0 ? Tk.T2 : (i == n - 1 && t.Quiet[k] ? Tk.T3 : Tk.T1);
                        Gfx.Wrap(g, cells[i], Tk.FBody, c, xs[i], y + (rowH - hs[i]) / 2, ws[i], hs[i] + Tk.S(2));
                    }
                }
                y += rowH;
            }
            if (!string.IsNullOrEmpty(t.Caption))
            {
                int cw = r.Width - 2 * pad, ch = Gfx.WrapH(t.Caption, Tk.FCap, cw);
                if (g != null)
                {
                    Gfx.HLine(g, Tk.BorderSubtle, r.X + 1, r.Right - 1, y);
                    Gfx.Wrap(g, t.Caption, Tk.FCap, Tk.T3, r.X + pad, y + Tk.S(8), cw, ch + Tk.S(2));
                }
                y += ch + Tk.S(16);
            }
            return y - r.Y;
        }

        private static Row MessageRow(string id, string text, bool busy)
        {
            Row r = Row.Block(id, cw => MessagePass(null, new Rectangle(0, 0, cw, 0), text, busy), (im, rect) => MessagePass(im, rect, text, busy));
            r.GapBefore = 8;
            return r;
        }

        /// <summary>Mide (im == null) o pinta un aviso de una frase dentro de un contenedor, con la espera delante si hace falta.</summary>
        private static int MessagePass(Im im, Rectangle r, string text, bool busy)
        {
            int pad = Tk.S(Tk.TablePadX), icon = Tk.S(Tk.IconM), lead = busy ? icon + Tk.S(8) : 0;
            int w = r.Width - 2 * pad - lead, th = Gfx.WrapH(text, Tk.FBody, w);
            int h = Math.Max(Tk.S(Tk.RowOneH), th + Tk.S(20));
            if (im != null)
            {
                Kit.Container(im.G, r);
                if (busy) Kit.Spinner(im.G, new Rectangle(r.X + pad, r.Y + (h - icon) / 2, icon, icon), 2f, im.Spin());
                Gfx.Wrap(im.G, text, Tk.FBody, Tk.T2, r.X + pad + lead, r.Y + (h - th) / 2, w, th + Tk.S(2));
            }
            return h;
        }
    }
}
