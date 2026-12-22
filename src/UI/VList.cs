using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TweakLedger.UI
{
    /// <summary>
    /// Lista virtual: mide y pinta sus propias filas (cabeceras de sección, filas con interruptor, casilla,
    /// segmentado, tamaño o botón, detalle desplegable, bloques libres, estados vacíos y esqueletos), con
    /// resalte bajo el puntero, teclado, rueda del mouse y una barra de desplazamiento fina propia.
    /// Es la única región que se desplaza en cada página.
    /// </summary>
    internal sealed partial class VList : FControl
    {
        private struct Stop
        {
            public int Row;
            public string Id;
        }

        private readonly List<Row> rows = new List<Row>();
        private readonly List<Zone> zones = new List<Zone>();
        private readonly Im im;

        private int scroll, contentH, colX, colW;
        private Zone hot, down;
        private bool hasHot, hasDown;
        private int focusRow = -1;
        private string focusId;
        private bool dragging;
        private int dragOffset;
        private bool locked;
        private bool spinWanted, spinRunning, toggleRunning, rehit;

        /// <summary>Dentro de un diálogo: sin contenedores y con filas compactas.</summary>
        public bool Embedded;

        /// <summary>Reserva el hueco de la flecha en todas las filas para que los controles formen una columna.</summary>
        public bool ChevronSlot = true;

        /// <summary>Id de la fila desplegada (solo una a la vez). Sobrevive a SetRows.</summary>
        public string ExpandedId;

        public string LockedTip;
        public int PadTop;
        public int PadBottom = Tk.S(Tk.BodyPadBottom);

        public event Action<Row> Toggled, CheckChanged, SegChanged, ButtonClicked, RowClicked, DisclosureClicked;
        /// <summary>Justo antes de desplegar una fila, para que la página rellene Details y Links.</summary>
        public event Action<Row> Expanding;
        /// <summary>Enlaces del detalle, acciones de cabecera ("link", "button", "icon"), "retry", "empty" y zonas de bloques.</summary>
        public event Action<Row, string> Action;
        public event EventHandler ScrollChanged;
        /// <summary>Volver atrás: Escape (si no había nada desplegado), Retroceso o el botón "atrás" del mouse.</summary>
        public event Action Back;
        /// <summary>
        /// Menú contextual de una zona de un bloque: clic derecho (el rectángulo es el punto del clic y el último dato es true)
        /// o la tecla de menú / Mayús+F10 sobre la zona que tiene el foco (su rectángulo). En coordenadas de la lista.
        /// </summary>
        public event Action<Row, string, Rectangle, bool> Context;

        public VList()
        {
            im = new Im(this);
            SetStyle(ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            AccessibleRole = AccessibleRole.List;
        }

        // ------------------------------------------------------------------ datos

        public IList<Row> Rows { get { return rows; } }

        /// <summary>Una tarea está en curso: los controles de las filas no responden.</summary>
        public bool Locked
        {
            get { return locked; }
            set { if (locked != value) { locked = value; Invalidate(); } }
        }

        public void SetRows(IEnumerable<Row> list)
        {
            // Una animación de interruptor en curso sobrevive a la reconstrucción de la lista (misma fila, mismo id).
            Dictionary<string, Row> moving = null;
            foreach (Row old in rows)
            {
                if (old.AnimStart < 0 || old.Id == null) continue;
                if (moving == null) moving = new Dictionary<string, Row>();
                moving[old.Id] = old;
            }
            // El foco del teclado sigue a su fila (por id), no a su posición: al reconstruir, la lista puede reordenarse.
            string focusKey = (focusRow >= 0 && focusRow < rows.Count) ? rows[focusRow].Id : null;
            rows.Clear();
            if (list != null) rows.AddRange(list);
            foreach (Row r in rows)
            {
                Row was;
                if (moving != null && r.Id != null && r.Trail == Trail.Toggle && moving.TryGetValue(r.Id, out was))
                {
                    r.AnimStart = was.AnimStart;
                    r.AnimFrom = was.AnimFrom;
                }
                else r.AnimStart = -1;
                if (r.Kind == RowKind.Item && r.Expandable && r.Id != null && r.Id == ExpandedId)
                {
                    r.Expanded = true;
                    Fire(Expanding, r);
                }
            }
            hasDown = false;
            rehit = true;
            if (focusKey != null)
            {
                int at = -1;
                for (int i = 0; i < rows.Count; i++) if (rows[i].Id == focusKey) { at = i; break; }
                if (at < 0) focusId = null;
                focusRow = at;
            }
            else if (focusRow >= rows.Count) { focusRow = -1; focusId = null; }
            Reflow();
        }

        /// <summary>Tras reconstruir las filas, vuelve a resolver qué hay bajo el puntero (sin esperar a que se mueva).</summary>
        private void Rehit()
        {
            try
            {
                if (IsDisposed || !IsHandleCreated || !Visible || dragging) return;
                Point p = PointToClient(Cursor.Position);
                if (!ClientRectangle.Contains(p) || FromHandle(MainForm.HwndAt(Cursor.Position)) != this)
                {
                    if (hasHot) { hasHot = false; Invalidate(); }
                    return;
                }
                UpdateHot(p);
            }
            catch (Exception ex) { Ui.Warn("lista: puntero", ex); }
        }

        private void UpdateHot(Point p)
        {
            Zone z;
            bool found = ZoneAt(p, out z);
            if (found != hasHot || (found && !z.Same(hot)))
            {
                hasHot = found;
                hot = z;
                Invalidate();
            }
            Ui.SetTip(this, TipAt(p));
            Cursor = (found && z.Enabled && z.Kind != ZKind.Thumb && z.Kind != ZKind.Lane) ? Cursors.Hand : Cursors.Default;
        }

        /// <summary>Solo para las capturas: marca una fila como si tuviera el puntero encima.</summary>
        public void DebugHover(string id)
        {
            hasHot = false;
            for (int i = 0; i < rows.Count; i++)
            {
                if (id == null || rows[i].Id != id) continue;
                hot = new Zone();
                hot.Row = i;
                hot.Kind = ZKind.Row;
                hasHot = true;
            }
            Invalidate();
        }

        /// <summary>Solo para las capturas: marca una zona de un bloque como si tuviera el puntero encima.</summary>
        public void DebugHover(string rowId, string zoneId)
        {
            hasHot = false;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rowId == null || rows[i].Id != rowId) continue;
                hot = new Zone();
                hot.Row = i;
                hot.Kind = ZKind.Custom;
                hot.Id = zoneId;
                hasHot = true;
            }
            Invalidate();
        }

        /// <summary>Pone el foco del teclado en una fila o en una zona de un bloque (al entrar en una vista o al volver de ella).</summary>
        public void SetFocus(string rowId, string zoneId)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Id != rowId) continue;
                focusRow = i;
                focusId = zoneId;
                Invalidate();
                return;
            }
        }

        /// <summary>Solo para la prueba automática: acciona una zona de una fila igual que un clic.</summary>
        public bool DebugClick(string rowId, ZKind kind, string id)
        {
            Row r = Find(rowId);
            if (r == null) return false;
            Activate(r, kind, id, kind == ZKind.Seg ? (r.Seg + 1) % Math.Max(1, r.Segs == null ? 1 : r.Segs.Length) : 0);
            return true;
        }

        /// <summary>
        /// Solo para las capturas: acciona lo que haya bajo ese punto por el mismo camino que un clic del ratón (o que el clic
        /// derecho, con context), es decir, buscando la zona que la lista registró ahí la última vez que se pintó.
        /// Devuelve false si bajo el punto no hay nada que accionar.
        /// </summary>
        public bool DebugClickAt(Point p, bool context)
        {
            Zone z;
            if (!ZoneAt(p, out z) || !z.Enabled || z.Row < 0 || z.Row >= rows.Count) return false;
            if (!context) { Activate(rows[z.Row], z.Kind, z.Id, z.Index); return true; }
            Action<Row, string, Rectangle, bool> menu = Context;
            if (menu == null || z.Kind != ZKind.Custom) return false;
            menu(rows[z.Row], z.Id, new Rectangle(p.X, p.Y, 1, 1), true);
            return true;
        }

        /// <summary>Solo para la prueba automática: primera fila que cumple la condición.</summary>
        public Row DebugFirst(Predicate<Row> match)
        {
            foreach (Row r in rows) if (match(r)) return r;
            return null;
        }

        public Row Find(string id)
        {
            foreach (Row r in rows) if (r.Id == id) return r;
            return null;
        }

        /// <summary>Dónde se pintó por última vez el botón de una fila, para abrir un menú bajo él.</summary>
        public Rectangle ButtonRect(Row r)
        {
            foreach (Zone z in zones) if (z.Kind == ZKind.Button && z.Row >= 0 && z.Row < rows.Count && rows[z.Row] == r) return z.Rect;
            return Rectangle.Empty;
        }

        public int ContentHeight { get { return contentH; } }
        public int ScrollOffset { get { return scroll; } }
        public int ColumnX { get { return colX; } }
        public int ColumnW { get { return colW; } }

        private int MaxScroll { get { return Math.Max(0, contentH - Height); } }

        private static bool InRun(Row r) { return r.Kind == RowKind.Item || r.Kind == RowKind.Skeleton; }

        // ------------------------------------------------------------------ medidas

        private int GapBetween(Row prev, Row r, bool afterOpenDisclosure)
        {
            if (r.GapBefore >= 0) return Tk.S(r.GapBefore);
            if (prev == null || Embedded || r.Kind == RowKind.Gap || prev.Kind == RowKind.Gap) return 0;
            switch (r.Kind)
            {
                case RowKind.Group:
                    return Tk.S(Tk.BlockGap);
                case RowKind.Item:
                case RowKind.Skeleton:
                    if (InRun(prev) || prev.Kind == RowKind.Group) return 0;
                    return Tk.S(4);
                case RowKind.Disclosure:
                    if (prev.Kind == RowKind.Disclosure) return 0;
                    return Tk.S(afterOpenDisclosure ? 12 : 16);
                case RowKind.Note:
                    return Tk.S(16);
                case RowKind.Empty:
                    return prev.Kind == RowKind.Group ? 0 : Tk.S(4);
                default:
                    if (prev.Kind == RowKind.Group) return 0;
                    if (prev.Kind == RowKind.Disclosure) return Tk.S(4);
                    return Tk.S(Tk.BlockGap);
            }
        }

        /// <summary>Recalcula la posición y el alto de cada fila.</summary>
        public void Reflow()
        {
            try
            {
                if (Embedded) { colX = 0; colW = Width; }
                else Column.Of(Width, out colX, out colW);
                int y = PadTop;
                bool afterOpen = false;
                for (int i = 0; i < rows.Count; i++)
                {
                    Row r = rows[i];
                    Row prev = i > 0 ? rows[i - 1] : null;
                    Row next = i < rows.Count - 1 ? rows[i + 1] : null;
                    bool run = InRun(r);
                    r.First = run && (prev == null || !InRun(prev));
                    r.Last = run && (next == null || !InRun(next));
                    y += GapBetween(prev, r, afterOpen);
                    switch (r.Kind)
                    {
                        case RowKind.Group:
                            r.MainH = Tk.S(Embedded ? Tk.DialogItemH : Tk.SectionH);
                            afterOpen = false;
                            break;
                        case RowKind.Item:
                            {
                                bool two = !string.IsNullOrEmpty(r.Sub) || !string.IsNullOrEmpty(r.Error);
                                if (Embedded) r.MainH = Tk.S(two ? 44 : Tk.DialogItemH);
                                else r.MainH = Tk.S(two ? Tk.RowH : Tk.RowOneH) + SubExtra(r);
                                break;
                            }
                        case RowKind.Skeleton:
                            r.MainH = Tk.S(Tk.RowH);
                            break;
                        case RowKind.Disclosure:
                            r.MainH = Tk.S(Tk.DisclosureH);
                            afterOpen = r.Open;
                            break;
                        case RowKind.Note:
                            r.MainH = Gfx.WrapH(r.Title, Tk.FCap, colW);
                            break;
                        case RowKind.Empty:
                            r.MainH = r.Height > 0 ? Tk.S(r.Height) : (next == null ? Math.Max(Tk.S(200), Height - y - PadBottom) : Tk.S(200));
                            break;
                        case RowKind.Block:
                            r.MainH = r.Measure != null ? r.Measure(colW) : 0;
                            break;
                        default:
                            r.MainH = Tk.S(r.Height);
                            break;
                    }
                    r.Y = y;
                    r.H = r.MainH;
                    if (r.Kind == RowKind.Item && r.Expanded) r.H += DetailPass(null, r, i, 0, 0, DetailWidth(r));
                    y += r.H;
                }
                contentH = y + PadBottom;
                if (scroll > MaxScroll) SetScroll(MaxScroll);
            }
            catch (Exception ex) { Ui.Warn("lista: medir", ex); }
            Invalidate();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            Reflow();
        }

        // ------------------------------------------------------------------ zonas

        internal void AddZone(int row, ZKind kind, string id, int index, Rectangle rect, bool enabled, string tip)
        {
            Zone z = new Zone();
            z.Row = row;
            z.Kind = kind;
            z.Id = id;
            z.Index = index;
            z.Rect = rect;
            z.Enabled = enabled;
            z.Tip = tip;
            zones.Add(z);
        }

        private bool ZoneAt(Point p, out Zone found)
        {
            for (int i = zones.Count - 1; i >= 0; i--)
            {
                if (zones[i].Kind != ZKind.None && zones[i].Rect.Contains(p)) { found = zones[i]; return true; }
            }
            found = new Zone();
            return false;
        }

        private string TipAt(Point p)
        {
            for (int i = zones.Count - 1; i >= 0; i--)
            {
                Zone z = zones[i];
                if (!z.Rect.Contains(p)) continue;
                if (z.Kind == ZKind.Row || z.Kind == ZKind.Thumb || z.Kind == ZKind.Lane) return null;
                if (locked && !z.Enabled && z.Kind != ZKind.None && !string.IsNullOrEmpty(LockedTip)) return LockedTip;
                return z.Tip;
            }
            return null;
        }

        internal bool IsHot(int row, ZKind kind, string id, int index)
        {
            return hasHot && !dragging && hot.Row == row && hot.Kind == kind && hot.Id == id && hot.Index == index;
        }

        internal bool IsDown(int row, ZKind kind, string id, int index)
        {
            return hasDown && down.Row == row && down.Kind == kind && down.Id == id && down.Index == index;
        }

        internal bool IsFocus(int row, string id)
        {
            return ShowFocus && focusRow == row && focusId == id;
        }

        private bool RowHot(int row) { return hasHot && !dragging && hot.Row == row && hot.Kind != ZKind.Thumb && hot.Kind != ZKind.Lane; }

        // ------------------------------------------------------------------ animación

        /// <summary>Fase de la espera; pedirla mantiene viva la animación mientras la lista se pinte.</summary>
        internal float Spin()
        {
            spinWanted = true;
            return Kit.SpinPhase();
        }

        private void EnsureSpin()
        {
            if (spinRunning || Ui.Static) return;
            spinRunning = true;
            Anim.Run(() =>
            {
                if (IsDisposed || !spinWanted) { spinRunning = false; return false; }
                spinWanted = false;
                Invalidate();
                return true;
            });
        }

        private void StartToggleAnim(Row r, ToggleLook from)
        {
            if (!Ui.Animate) { r.AnimStart = -1; return; }
            r.AnimFrom = from;
            r.AnimStart = Anim.Now;
            if (toggleRunning) return;
            toggleRunning = true;
            Anim.Run(() =>
            {
                if (IsDisposed) { toggleRunning = false; return false; }
                bool any = false;
                long now = Anim.Now;
                foreach (Row x in rows)
                {
                    if (x.AnimStart < 0) continue;
                    if (now - x.AnimStart >= Tk.MotionMs) x.AnimStart = -1; else any = true;
                }
                Invalidate();
                if (!any) toggleRunning = false;
                return any;
            });
        }

        // ------------------------------------------------------------------ desplazamiento

        private Rectangle ThumbRect()
        {
            int max = MaxScroll;
            if (max <= 0) return Rectangle.Empty;
            int trackTop = Tk.S(4), trackH = Height - Tk.S(8);
            int th = Math.Max(Tk.S(Tk.ScrollMinThumb), (int)((long)trackH * Height / Math.Max(1, contentH)));
            th = Math.Min(th, trackH);
            int ty = trackTop + (int)((long)(trackH - th) * scroll / max);
            return new Rectangle(Width - Tk.S(Tk.ScrollEdge) - Tk.S(Tk.ScrollW), ty, Tk.S(Tk.ScrollW), th);
        }

        private void SetScroll(int v)
        {
            bool was = scroll > 0;
            scroll = v;
            if (was != (scroll > 0))
            {
                EventHandler h = ScrollChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public void ScrollTo(int value)
        {
            int v = Math.Max(0, Math.Min(MaxScroll, value));
            if (v == scroll) return;
            SetScroll(v);
            Invalidate();
            if (IsHandleCreated && Visible && !Ui.Static) Update();
        }

        public void ScrollToTop() { ScrollTo(0); }

        public bool CanScroll { get { return MaxScroll > 0; } }

        /// <summary>Desplaza con la rueda (lo llama también el filtro de mensajes de la ventana).</summary>
        public void Wheel(int delta)
        {
            if (MaxScroll <= 0) return;
            ScrollTo(scroll - (int)Math.Round(delta / 120.0 * Tk.S(Tk.WheelStep)));
        }

        public void EnsureVisible(Row r)
        {
            if (r == null) return;
            int pad = Tk.S(8);
            if (r.Y - pad < scroll) ScrollTo(r.Y - pad);
            else if (r.Y + r.H + pad > scroll + Height) ScrollTo(Math.Min(r.Y - pad, r.Y + r.H + pad - Height));
        }

        // ------------------------------------------------------------------ puntero

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            try
            {
                if (dragging)
                {
                    int trackTop = Tk.S(4), trackH = Height - Tk.S(8);
                    int range = Math.Max(1, trackH - ThumbRect().Height);
                    ScrollTo((int)((long)(e.Y - dragOffset - trackTop) * MaxScroll / range));
                    return;
                }
                UpdateHot(e.Location);
            }
            catch (Exception ex) { Ui.Warn("lista: puntero", ex); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hasHot = false;
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.XButton1)
            {
                try { FireBack(); }
                catch (Exception ex) { Ui.Warn("lista: atrás", ex); }
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            try
            {
                if (CanFocus) Focus();
                Zone z;
                hasDown = ZoneAt(e.Location, out z);
                down = z;
                if (!hasDown) return;
                if (z.Kind == ZKind.Thumb)
                {
                    dragging = true;
                    dragOffset = e.Y - ThumbRect().Y;
                    Capture = true;
                }
                else if (z.Kind == ZKind.Lane)
                {
                    ScrollTo(scroll + (e.Y < ThumbRect().Y ? -1 : 1) * (Height - Tk.S(40)));
                }
                else
                {
                    focusRow = z.Row;
                    focusId = (z.Kind == ZKind.Custom || z.Kind == ZKind.Link) ? z.Id : null;
                }
                Invalidate();
            }
            catch (Exception ex) { Ui.Warn("lista: clic", ex); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            try
            {
                bool wasDown = hasDown;
                Zone d = down;
                hasDown = false;
                Invalidate();
                if (dragging) { dragging = false; Capture = false; return; }
                if (e.Button == MouseButtons.Right)
                {
                    // Clic derecho sobre una zona de un bloque (la tarjeta de un juego): su menú, donde está el puntero.
                    Zone c;
                    Action<Row, string, Rectangle, bool> menu = Context;
                    if (menu != null && ZoneAt(e.Location, out c) && c.Kind == ZKind.Custom && c.Enabled && c.Row >= 0 && c.Row < rows.Count)
                        menu(rows[c.Row], c.Id, new Rectangle(e.X, e.Y, 1, 1), true);
                    return;
                }
                if (e.Button != MouseButtons.Left || !wasDown) return;
                Zone z;
                if (!ZoneAt(e.Location, out z) || !z.Same(d) || !z.Enabled) return;
                if (z.Row < 0 || z.Row >= rows.Count) return;
                Activate(rows[z.Row], z.Kind, z.Id, z.Index);
            }
            catch (Exception ex) { Ui.Warn("lista: soltar", ex); }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Wheel(e.Delta);
        }

        // ------------------------------------------------------------------ acciones

        private static void Fire(Action<Row> h, Row r) { if (h != null) h(r); }

        private void FireAction(Row r, string id)
        {
            Action<Row, string> h = Action;
            if (h != null) h(r, id);
        }

        /// <summary>Despliega o recoge una fila (solo una abierta a la vez).</summary>
        public void SetExpanded(Row r, bool open)
        {
            if (r == null || !r.Expandable) return;
            foreach (Row x in rows) if (x != r && x.Expanded) x.Expanded = false;
            r.Expanded = open;
            ExpandedId = open ? r.Id : null;
            if (open) Fire(Expanding, r);
            Reflow();
            if (open) EnsureVisible(r);
        }

        private void Activate(Row r, ZKind kind, string id, int index)
        {
            bool off = r.Disabled || locked;
            switch (kind)
            {
                case ZKind.Toggle:
                    if (off || r.Busy) return;
                    {
                        ToggleLook from = ToggleLook.For(r.On, r.Staged, true, false, false);
                        r.On = !r.On;
                        StartToggleAnim(r, from);
                        Invalidate();
                        Fire(Toggled, r);
                    }
                    break;
                case ZKind.Check:
                    if (off) return;
                    r.Checked = !r.Checked;
                    Invalidate();
                    Fire(CheckChanged, r);
                    break;
                case ZKind.Seg:
                    if (off || index < 0 || index == r.Seg) return;
                    r.Seg = index;
                    Invalidate();
                    Fire(SegChanged, r);
                    break;
                case ZKind.Button:
                    if (off) return;
                    Fire(ButtonClicked, r);
                    break;
                case ZKind.Link:
                case ZKind.Custom:
                    FireAction(r, id);
                    break;
                case ZKind.Row:
                    if (r.Kind == RowKind.Disclosure) Fire(DisclosureClicked, r);
                    else if (r.Expandable) SetExpanded(r, !r.Expanded);
                    else if (r.Clickable) Fire(RowClicked, r);
                    else if (r.Lead == Lead.Check && !off) { r.Checked = !r.Checked; Invalidate(); Fire(CheckChanged, r); }
                    break;
            }
        }

        // ------------------------------------------------------------------ teclado

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up:
                case Keys.Down:
                case Keys.Left:
                case Keys.Right:
                case Keys.Enter:
                case Keys.Home:
                case Keys.End:
                case Keys.PageUp:
                case Keys.PageDown:
                    return true;
            }
            return base.IsInputKey(keyData);
        }

        private List<Stop> Stops()
        {
            List<Stop> l = new List<Stop>();
            for (int i = 0; i < rows.Count; i++)
            {
                Row r = rows[i];
                switch (r.Kind)
                {
                    case RowKind.Item:
                        if (!r.Static) AddStop(l, i, null);
                        break;
                    case RowKind.Disclosure:
                        AddStop(l, i, null);
                        break;
                    case RowKind.Group:
                        if (!string.IsNullOrEmpty(r.Link)) AddStop(l, i, "link");
                        if (!string.IsNullOrEmpty(r.Button)) AddStop(l, i, "button");
                        if (r.Icon != '\0') AddStop(l, i, "icon");
                        break;
                    case RowKind.Block:
                        if (r.Stops != null) foreach (string id in r.Stops) AddStop(l, i, id);
                        break;
                    case RowKind.Empty:
                        if (!string.IsNullOrEmpty(r.Button)) AddStop(l, i, "empty");
                        break;
                }
            }
            return l;
        }

        private static void AddStop(List<Stop> l, int row, string id)
        {
            Stop s = new Stop();
            s.Row = row;
            s.Id = id;
            l.Add(s);
        }

        private void MoveFocus(int dir) { MoveFocus(dir, false); }

        /// <param name="vertical">Flecha arriba o abajo: dentro de una cuadrícula (Row.StopCols) salta una línea entera.</param>
        private void MoveFocus(int dir, bool vertical)
        {
            List<Stop> stops = Stops();
            if (stops.Count == 0) return;
            int cur = -1;
            for (int i = 0; i < stops.Count; i++)
                if (stops[i].Row == focusRow && stops[i].Id == focusId) { cur = i; break; }
            int n = cur < 0 ? (dir > 0 ? 0 : stops.Count - 1) : cur + dir;
            if (vertical && cur >= 0 && rows[focusRow].Kind == RowKind.Block && rows[focusRow].StopCols > 1)
            {
                int cols = rows[focusRow].StopCols, first = cur, last = cur;
                while (first > 0 && stops[first - 1].Row == focusRow) first--;
                while (last < stops.Count - 1 && stops[last + 1].Row == focusRow) last++;
                int target = cur + dir * cols;
                if (target >= first && target <= last) n = target;
                else if (dir < 0) n = first - 1;
                else n = (cur - first) / cols < (last - first) / cols ? last : last + 1;   // la línea de abajo es más corta: su última zona
            }
            if (n < 0 || n >= stops.Count) return;
            focusRow = stops[n].Row;
            focusId = stops[n].Id;
            RevealFocus();
            Invalidate();
        }

        /// <summary>Rectángulo, tal como se pintó por última vez, de la zona que tiene el foco del teclado.</summary>
        private bool FocusZone(out Rectangle rect)
        {
            foreach (Zone z in zones)
            {
                if (z.Row != focusRow || z.Id != focusId || (z.Kind != ZKind.Custom && z.Kind != ZKind.Link)) continue;
                rect = z.Rect;
                return true;
            }
            rect = Rectangle.Empty;
            return false;
        }

        /// <summary>Deja a la vista lo que tiene el foco. En un bloque más alto que la lista, la zona enfocada y no el bloque entero.</summary>
        private void RevealFocus()
        {
            if (focusRow < 0 || focusRow >= rows.Count) return;
            Row r = rows[focusRow];
            int pad = Tk.S(8);
            if (focusId == null || r.Kind != RowKind.Block || r.H + 2 * pad <= Height) { EnsureVisible(r); return; }
            Rectangle zr;
            if (!FocusZone(out zr))
            {
                // El bloque estaba fuera de la vista y aún no ha registrado sus zonas: se trae y se pinta para conocerlas.
                EnsureVisible(r);
                if (IsHandleCreated && Visible && !Ui.Static) Update();
                if (!FocusZone(out zr)) return;
            }
            int top = zr.Top + scroll - pad, bottom = zr.Bottom + scroll + pad;
            if (top < scroll) ScrollTo(top);
            else if (bottom > scroll + Height) ScrollTo(bottom - Height);
        }

        private bool FireBack()
        {
            Action h = Back;
            if (h == null) return false;
            h();
            return true;
        }

        /// <summary>Tecla de menú o Mayús+F10: el menú contextual de la zona que tiene el foco.</summary>
        private bool FireContext()
        {
            Action<Row, string, Rectangle, bool> h = Context;
            Rectangle zr;
            if (h == null || focusId == null || focusRow < 0 || focusRow >= rows.Count || !FocusZone(out zr)) return false;
            h(rows[focusRow], focusId, zr, false);
            return true;
        }

        private bool ZoneEnabled(int row, string id)
        {
            foreach (Zone z in zones)
                if (z.Row == row && z.Id == id && (z.Kind == ZKind.Custom || z.Kind == ZKind.Link)) return z.Enabled;
            return true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            try
            {
                Row r = (focusRow >= 0 && focusRow < rows.Count) ? rows[focusRow] : null;
                switch (e.KeyCode)
                {
                    case Keys.Down: MoveFocus(1, true); e.Handled = true; break;
                    case Keys.Up: MoveFocus(-1, true); e.Handled = true; break;
                    case Keys.PageDown: ScrollTo(scroll + Height - Tk.S(40)); e.Handled = true; break;
                    case Keys.PageUp: ScrollTo(scroll - Height + Tk.S(40)); e.Handled = true; break;
                    case Keys.Home: ScrollTo(0); e.Handled = true; break;
                    case Keys.End: ScrollTo(MaxScroll); e.Handled = true; break;
                    case Keys.Space:
                    case Keys.Enter:
                        if (r == null) break;
                        e.Handled = true;
                        if (focusId != null)
                        {
                            if (ZoneEnabled(focusRow, focusId)) FireAction(r, focusId);
                        }
                        else if (r.Kind == RowKind.Disclosure) Activate(r, ZKind.Row, null, 0);
                        else if (e.KeyCode == Keys.Space && r.Trail == Trail.Toggle) Activate(r, ZKind.Toggle, null, 0);
                        else if (e.KeyCode == Keys.Space && r.Lead == Lead.Check) Activate(r, ZKind.Check, null, 0);
                        else if (e.KeyCode == Keys.Space && r.Trail == Trail.Button) Activate(r, ZKind.Button, null, 0);
                        else Activate(r, ZKind.Row, null, 0);
                        break;
                    case Keys.Right:
                        if (r == null) break;
                        if (focusId != null) MoveFocus(1);      // zonas de un bloque (tarjetas, botones en línea): la siguiente
                        else if (r.Trail == Trail.Segmented) Activate(r, ZKind.Seg, null, Math.Min(r.Segs.Length - 1, r.Seg + 1));
                        else if (r.Expandable && !r.Expanded) SetExpanded(r, true);
                        e.Handled = true;
                        break;
                    case Keys.Left:
                        if (r == null) break;
                        if (focusId != null) MoveFocus(-1);
                        else if (r.Trail == Trail.Segmented) Activate(r, ZKind.Seg, null, Math.Max(0, r.Seg - 1));
                        else if (r.Expanded) SetExpanded(r, false);
                        e.Handled = true;
                        break;
                    case Keys.Escape:
                        if (r != null && r.Expanded) { SetExpanded(r, false); e.Handled = true; }
                        else if (FireBack()) e.Handled = true;
                        break;
                    case Keys.Back:
                        if (FireBack()) e.Handled = true;
                        break;
                    case Keys.Apps:
                        if (FireContext()) e.Handled = true;
                        break;
                    case Keys.F10:
                        if (e.Shift && FireContext()) { e.Handled = true; e.SuppressKeyPress = true; }
                        break;
                }
            }
            catch (Exception ex) { Ui.Warn("lista: teclado", ex); }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            if (focusRow < 0 && Ui.KeyboardMode) MoveFocus(1);
            base.OnGotFocus(e);
        }
    }
}
