using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using TweakLedger.Core;

namespace TweakLedger.UI
{
    /// <summary>Estado global de la interfaz.</summary>
    internal static class Ui
    {
        /// <summary>True cuando el foco se mueve con el teclado: solo entonces se dibuja el anillo de foco.</summary>
        public static bool KeyboardMode;

        /// <summary>Modo captura: sin animaciones, sin diálogos modales y sin tocar el sistema.</summary>
        public static bool Static;

        /// <summary>False si Windows tiene desactivadas las animaciones de las ventanas (lo hace el propio ajuste "Windows sin animaciones").</summary>
        public static bool Motion = true;

        /// <summary>Las transiciones de estado se animan; las esperas (anillo, línea indeterminada) giran siempre.</summary>
        public static bool Animate { get { return !Static && Motion; } }

        public static void ReadMotion()
        {
            try
            {
                bool? on = Spi.Get(Spi.ClientAreaAnimation);
                Motion = !on.HasValue || on.Value;
            }
            catch { Motion = true; }
        }

        private static ToolTip tip;
        private static readonly Dictionary<Control, string> tips = new Dictionary<Control, string>();       // en español

        public static void Warn(string where, Exception ex)
        {
            Logger.Warn("UI {0}: {1}", where, ex.Message);
        }

        /// <summary>Información sobre herramientas con el tema oscuro (5.26).</summary>
        public static void SetTip(Control c, string text)
        {
            try
            {
                if (tip == null)
                {
                    tip = new ToolTip();
                    tip.OwnerDraw = true;
                    tip.InitialDelay = 500;
                    tip.ReshowDelay = 200;
                    tip.AutoPopDelay = 12000;
                    tip.Popup += (s, e) =>
                    {
                        string t = tip.GetToolTip(e.AssociatedControl);
                        int w = Math.Min(Tk.S(280), Gfx.W(t, Tk.FBody) + Tk.S(2));
                        int h = Gfx.WrapH(t, Tk.FBody, w);
                        e.ToolTipSize = new Size(w + Tk.S(20), h + Tk.S(12));
                    };
                    tip.Draw += (s, e) =>
                    {
                        Gfx.Fill(e.Graphics, Tk.Hover, e.Bounds);
                        using (Pen p = new Pen(Tk.BorderStrong)) e.Graphics.DrawRectangle(p, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
                        Gfx.Wrap(e.Graphics, e.ToolTipText, Tk.FBody, Tk.T1, Tk.S(10), Tk.S(6), e.Bounds.Width - Tk.S(18), e.Bounds.Height - Tk.S(8));
                    };
                }
                string cur;
                tips.TryGetValue(c, out cur);
                if ((cur ?? "") == (text ?? "")) return;
                if (string.IsNullOrEmpty(text)) tips.Remove(c); else tips[c] = text;
                tip.SetToolTip(c, string.IsNullOrEmpty(text) ? null : Lang.T(text));
            }
            catch (Exception ex) { Warn("tooltip", ex); }
        }

        /// <summary>Pone las ayudas en el idioma nuevo (ver MainForm.ShowLanguage).</summary>
        public static void TranslateTips()
        {
            foreach (KeyValuePair<Control, string> t in tips) tip.SetToolTip(t.Key, Lang.T(t.Value));
        }
    }

    /// <summary>Reloj compartido para las animaciones (interruptores, esperas, línea de progreso).</summary>
    internal static class Anim
    {
        private static readonly List<Func<bool>> Ticks = new List<Func<bool>>();
        private static Timer timer;

        /// <summary>Llama a tick en cada fotograma hasta que devuelva false.</summary>
        public static void Run(Func<bool> tick)
        {
            if (Ui.Static) { try { tick(); } catch { } return; }
            if (timer == null)
            {
                timer = new Timer();
                timer.Interval = Tk.TimerMs;
                timer.Tick += OnTick;
            }
            Ticks.Add(tick);
            if (!timer.Enabled) timer.Start();
        }

        private static void OnTick(object sender, EventArgs e)
        {
            for (int i = Ticks.Count - 1; i >= 0; i--)
            {
                bool more;
                try { more = Ticks[i](); }
                catch (Exception ex) { Ui.Warn("animación", ex); more = false; }
                if (!more && i < Ticks.Count) Ticks.RemoveAt(i);
            }
            if (Ticks.Count == 0) timer.Stop();
        }

        public static long Now { get { return System.Diagnostics.Stopwatch.GetTimestamp() * 1000L / System.Diagnostics.Stopwatch.Frequency; } }

        public static float EaseOut(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            float u = 1f - t;
            return 1f - u * u * u;
        }
    }

    /// <summary>Base de todos los controles: pintado propio con doble búfer, sin parpadeo.</summary>
    internal class FControl : Control
    {
        /// <summary>Margen invisible alrededor de la cara del control, donde cabe el anillo de foco.</summary>
        public int Halo;

        protected bool Hot, Down;

        public FControl()
        {
            // CacheText: Text devuelve el mismo objeto que se le dio. Sin él sería una copia, y los textos con datos no se podrían traducir.
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.CacheText, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Tk.Canvas;
            ForeColor = Tk.T1;
            TabStop = false;
        }

        /// <summary>El nombre del control para los lectores de pantalla, en el idioma puesto.</summary>
        private sealed class Spoken : ControlAccessibleObject
        {
            public Spoken(Control owner) : base(owner) { }
            public override string Name { get { return Lang.T(base.Name); } set { base.Name = value; } }
        }

        protected override AccessibleObject CreateAccessibilityInstance() { return new Spoken(this); }

        /// <summary>Parte visible del control (sin el margen del anillo de foco).</summary>
        public Rectangle Face { get { return new Rectangle(Halo, Halo, Math.Max(0, Width - 2 * Halo), Math.Max(0, Height - 2 * Halo)); } }

        /// <summary>Coloca la cara del control en el rectángulo indicado.</summary>
        public void Place(int x, int y, int w, int h)
        {
            Rectangle b = new Rectangle(x - Halo, y - Halo, Math.Max(0, w) + 2 * Halo, Math.Max(0, h) + 2 * Halo);
            if (Bounds != b) Bounds = b;
        }

        protected bool ShowFocus { get { return Focused && Ui.KeyboardMode; } }

        protected BtnState State { get { return !Enabled ? BtnState.Disabled : (Down && Hot ? BtnState.Pressed : (Hot ? BtnState.Hover : BtnState.Normal)); } }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            try
            {
                Graphics g = e.Graphics;
                Gfx.Prep(g);
                g.Clear(BackColor);
                Render(g);
            }
            catch (Exception ex) { Ui.Warn("pintar " + GetType().Name, ex); }
        }

        protected virtual void Render(Graphics g) { }

        protected override void OnMouseEnter(EventArgs e) { Hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hot = false; Down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { Down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { Down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Hot = false; Down = false; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    }

    /// <summary>Botón de texto (5.4). Su tamaño S/M/L lo da la altura con que se coloca.</summary>
    internal class FButton : FControl
    {
        private BtnKind kind;
        private bool busy;
        private bool spinning;

        public FButton(string text, BtnKind kind)
        {
            this.kind = kind;
            Text = text;
            Halo = Tk.S(Tk.FocusGap + Tk.FocusW);
            SetStyle(ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = text;
        }

        public BtnKind Kind { get { return kind; } set { if (kind != value) { kind = value; Invalidate(); } } }

        /// <summary>Muestra una espera antes del texto y deja el botón sin respuesta.</summary>
        public bool Busy
        {
            get { return busy; }
            set
            {
                if (busy == value) return;
                busy = value;
                Invalidate();
                if (busy && !spinning && !Ui.Static)
                {
                    spinning = true;
                    Anim.Run(() =>
                    {
                        if (IsDisposed || !busy) { spinning = false; return false; }
                        if (Visible) Invalidate();
                        return true;
                    });
                }
            }
        }

        public string Tip { set { Ui.SetTip(this, value); } }

        public int WidthFor(int height) { return Kit.ButtonWidth(Text, kind, height); }

        protected override void Render(Graphics g)
        {
            BtnState st = busy ? BtnState.Disabled : State;
            Kit.Button(g, Face, Text, kind, st, ShowFocus, busy, Kit.SpinPhase());
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            base.OnEnabledChanged(e);
        }

        protected override void OnTextChanged(EventArgs e) { AccessibleName = Text; base.OnTextChanged(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && CanFocus) Focus();
            base.OnMouseDown(e);
        }

        protected override void OnClick(EventArgs e)
        {
            if (busy) return;
            base.OnClick(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if ((keyData & Keys.KeyCode) == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                OnClick(EventArgs.Empty);
                return;
            }
            base.OnKeyDown(e);
        }
    }

    /// <summary>Botón de icono (5.3): 32 x 32 o 28 x 28, siempre con ayuda.</summary>
    internal sealed class FIconButton : FButton
    {
        private readonly char glyph;
        private readonly int glyphPx;

        public FIconButton(char glyph, int glyphPx, string tip) : base(tip, BtnKind.Ghost)
        {
            this.glyph = glyph;
            this.glyphPx = glyphPx;
            Ui.SetTip(this, tip);
        }

        protected override void Render(Graphics g)
        {
            Kit.IconButton(g, Face, glyph, glyphPx, State, ShowFocus);
        }
    }

    /// <summary>Casilla con etiqueta y, opcionalmente, una línea de ayuda debajo (5.6).</summary>
    internal sealed class FCheck : FControl
    {
        private bool on;
        public string Helper;
        public event EventHandler CheckedChanged;

        public FCheck(string text)
        {
            Text = text;
            Halo = Tk.S(Tk.FocusGap + Tk.FocusW);
            SetStyle(ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.CheckButton;
            AccessibleName = text;
        }

        public bool Checked
        {
            get { return on; }
            set { if (on != value) { on = value; Invalidate(); } }
        }

        public Size Preferred
        {
            get
            {
                int w = Tk.S(Tk.Check + 8) + Math.Max(Gfx.W(Text, Tk.FRow), Gfx.W(Helper, Tk.FCap)) + Tk.S(4);
                return new Size(w, string.IsNullOrEmpty(Helper) ? Tk.S(20) : Tk.S(38));
            }
        }

        protected override void Render(Graphics g)
        {
            Rectangle f = Face;
            int s = Tk.S(Tk.Check), lineH = Tk.S(20);
            int cy = f.Y + (lineH - s) / 2;
            Kit.Check(g, f.X, cy, on, Hot && Enabled, Down && Hot, !Enabled);
            if (ShowFocus) Kit.FocusRing(g, new Rectangle(f.X, cy, s, s), Tk.R4);
            int tx = f.X + s + Tk.S(8);
            Gfx.Left(g, Text, Tk.FRow, Enabled ? Tk.T1 : Tk.T4, tx, f.Y, f.Width - s - Tk.S(8), lineH);
            if (!string.IsNullOrEmpty(Helper))
                Gfx.Left(g, Helper, Tk.FCap, Enabled ? Tk.T3 : Tk.T4, tx, f.Y + lineH, f.Width - s - Tk.S(8), Tk.S(18));
        }

        private void Flip()
        {
            if (!Enabled) return;
            on = !on;
            Invalidate();
            EventHandler h = CheckedChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && CanFocus) Focus();
            base.OnMouseDown(e);
        }

        protected override void OnClick(EventArgs e) { Flip(); base.OnClick(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space) { e.Handled = true; Flip(); return; }
            base.OnKeyDown(e);
        }
    }

    /// <summary>Segmentado en su variante de pestañas subrayadas, con contador opcional (5.8).</summary>
    internal sealed class FTabs : FControl
    {
        private string[] labels = new string[0];
        private string[] counts = new string[0];
        private int selected;
        private int hover = -1;
        private bool dimmed;
        private float fromX, fromW;
        private long animStart = -1;
        public event EventHandler SelectedChanged;

        public FTabs()
        {
            SetStyle(ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            AccessibleRole = AccessibleRole.PageTabList;
        }

        public void SetTabs(string[] tabLabels, string[] tabCounts)
        {
            labels = tabLabels ?? new string[0];
            counts = tabCounts ?? new string[labels.Length];
            if (selected >= labels.Length) selected = 0;
            Invalidate();
        }

        public void SetCounts(string[] tabCounts)
        {
            counts = tabCounts ?? new string[labels.Length];
            Invalidate();
        }

        public int Selected
        {
            get { return selected; }
            set { if (value >= 0 && value < Math.Max(1, labels.Length) && value != selected) { selected = value; animStart = -1; Invalidate(); } }
        }

        /// <summary>Atenuadas mientras hay una búsqueda activa.</summary>
        public bool Dimmed { get { return dimmed; } set { if (dimmed != value) { dimmed = value; Invalidate(); } } }

        private Rectangle TabRect(int index)
        {
            int x = 0;
            for (int i = 0; i < labels.Length; i++)
            {
                int lw = Gfx.W(labels[i], Tk.FLabel);
                string c = (!dimmed && i < counts.Length) ? counts[i] : null;
                int cw = string.IsNullOrEmpty(c) ? 0 : Gfx.W(c, Tk.FCap) + Tk.S(6);
                if (i == index) return new Rectangle(x, 0, lw + cw, Tk.S(Tk.TabsH - 2));
                x += lw + cw + Tk.S(24);
            }
            return Rectangle.Empty;
        }

        protected override void Render(Graphics g)
        {
            int h = Tk.S(Tk.TabsH);
            Gfx.HLine(g, Tk.BorderSubtle, 0, Width, h - 1);
            for (int i = 0; i < labels.Length; i++)
            {
                Rectangle r = TabRect(i);
                int lw = Gfx.W(labels[i], Tk.FLabel);
                bool sel = i == selected && !dimmed;
                Color fg = dimmed ? Tk.T4 : (sel ? Tk.T1 : (i == hover ? (Down ? Tk.T1 : Tk.T2) : Tk.T3));
                Gfx.Left(g, labels[i], Tk.FLabel, fg, r.X, 0, lw + Tk.S(2), r.Height);
                string c = (!dimmed && i < counts.Length) ? counts[i] : null;
                if (!string.IsNullOrEmpty(c)) Gfx.Left(g, c, Tk.FCap, Tk.T3, r.X + lw + Tk.S(6), Tk.S(1), r.Width - lw, r.Height);
                if (i == selected && ShowFocus) Kit.FocusRing(g, new Rectangle(r.X, Tk.S(8), r.Width, r.Height - Tk.S(14)), 1);
            }
            if (!dimmed && labels.Length > 0)
            {
                Rectangle t = TabRect(selected);
                float x = t.X, w = t.Width;
                if (animStart >= 0)
                {
                    float k = Anim.EaseOut((Anim.Now - animStart) / (float)Tk.MotionMs);
                    x = fromX + (t.X - fromX) * k;
                    w = fromW + (t.Width - fromW) * k;
                }
                Gfx.FillRR(g, Tk.Accent, x, h - Tk.S(2), w, Tk.S(2), Tk.Sf(1f));
            }
        }

        private int HitTab(Point p)
        {
            if (dimmed) return -1;
            for (int i = 0; i < labels.Length; i++)
            {
                Rectangle r = TabRect(i);
                r.Inflate(Tk.S(10), 0);
                r.Height = Height;
                if (r.Contains(p)) return i;
            }
            return -1;
        }

        private void Choose(int i)
        {
            if (dimmed || i < 0 || i >= labels.Length || i == selected) return;
            Rectangle from = TabRect(selected);
            fromX = from.X;
            fromW = from.Width;
            selected = i;
            if (Ui.Animate)
            {
                animStart = Anim.Now;
                Anim.Run(() =>
                {
                    if (IsDisposed || animStart < 0) return false;
                    bool more = Anim.Now - animStart < Tk.MotionMs;
                    if (!more) animStart = -1;
                    Invalidate();
                    return more;
                });
            }
            Invalidate();
            EventHandler h = SelectedChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = HitTab(e.Location);
            if (i != hover) { hover = i; Invalidate(); }
            Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hover = -1; base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (CanFocus) Focus();
                Choose(HitTab(e.Location));
            }
            base.OnMouseDown(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Left || k == Keys.Right) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) { Choose(selected - 1); e.Handled = true; return; }
            if (e.KeyCode == Keys.Right) { Choose(selected + 1); e.Handled = true; return; }
            base.OnKeyDown(e);
        }
    }

    /// <summary>Segmentado en caja suelto (5.9): filtro del registro.</summary>
    internal sealed class FSegmented : FControl
    {
        private readonly string[] labels;
        private readonly bool[] action;
        private int selected;
        private int hover = -1;
        public event EventHandler SelectedChanged;

        public FSegmented(string[] labels, bool[] action)
        {
            this.labels = labels;
            this.action = action;
            Halo = Tk.S(Tk.FocusGap + Tk.FocusW);
            SetStyle(ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        public int Selected { get { return selected; } set { if (selected != value) { selected = value; Invalidate(); } } }

        public Size Preferred { get { return new Size(Kit.SegmentedWidth(labels), Tk.S(Tk.SegH)); } }

        protected override void Render(Graphics g)
        {
            Rectangle f = Face;
            Kit.Segmented(g, f.X, f.Y, labels, action, selected, hover, Down, !Enabled);
            if (ShowFocus) Kit.FocusRing(g, new Rectangle(f.X, f.Y, Kit.SegmentedWidth(labels), Tk.S(Tk.SegH)), Tk.R6);
        }

        private int Hit(Point p)
        {
            int segW = Kit.SegWidth(labels);
            int x = p.X - Halo - Tk.S(2);
            if (x < 0) return -1;
            int i = x / Math.Max(1, segW);
            return i < labels.Length ? i : -1;
        }

        private void Choose(int i)
        {
            if (!Enabled || i < 0 || i >= labels.Length || i == selected) return;
            selected = i;
            Invalidate();
            EventHandler h = SelectedChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = Hit(e.Location);
            if (i != hover) { hover = i; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hover = -1; base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (CanFocus) Focus();
                Choose(Hit(e.Location));
            }
            base.OnMouseDown(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Left || k == Keys.Right) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) { Choose(selected - 1); e.Handled = true; return; }
            if (e.KeyCode == Keys.Right) { Choose(selected + 1); e.Handled = true; return; }
            base.OnKeyDown(e);
        }
    }

    /// <summary>Campo de búsqueda (5.28): marco propio y un TextBox nativo sin borde solo mientras se escribe.</summary>
    internal sealed class FSearchBox : FControl
    {
        private readonly TextBox box;
        public string Placeholder = "";
        public event EventHandler QueryChanged;

        public FSearchBox()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.IBeam;
            box = new TextBox();
            box.BorderStyle = BorderStyle.None;
            box.BackColor = Tk.Surface;
            box.ForeColor = Tk.T1;
            box.Visible = false;
            box.TabStop = false;
            box.TextChanged += (s, e) =>
            {
                Invalidate();
                EventHandler h = QueryChanged;
                if (h != null) h(this, EventArgs.Empty);
            };
            box.LostFocus += (s, e) => { if (box.TextLength == 0) box.Visible = false; Invalidate(); };
            box.GotFocus += (s, e) => Invalidate();
            box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    Clear();
                }
            };
            Controls.Add(box);
        }

        public string Query { get { return box.Text.Trim(); } }

        /// <summary>Escribe una búsqueda por código (atajos y pruebas).</summary>
        public void SetQuery(string text)
        {
            box.Visible = !string.IsNullOrEmpty(text) || box.Focused;
            box.Text = text ?? "";
        }

        public void Clear()
        {
            box.Text = "";
            if (!box.Focused) box.Visible = false;
            Invalidate();
        }

        public void FocusInput()
        {
            if (!Enabled) return;
            box.Visible = true;
            box.Focus();
            box.SelectAll();
        }

        private Rectangle ClearRect { get { return new Rectangle(Width - Tk.S(30), (Height - Tk.S(24)) / 2, Tk.S(24), Tk.S(24)); } }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            try
            {
                if (box == null) return;        // el constructor base ya dispara un primer OnLayout
                int th = box.PreferredHeight;
                box.SetBounds(Tk.S(34), (Height - th) / 2, Math.Max(10, Width - Tk.S(34) - Tk.S(34)), th);
            }
            catch (Exception ex) { Ui.Warn("campo", ex); }
        }

        protected override void Render(Graphics g)
        {
            Rectangle f = ClientRectangle;
            bool focus = box.Focused;
            Gfx.FillRR(g, Tk.Surface, f, Tk.S(Tk.R6));
            Gfx.StrokeRR(g, !Enabled ? Tk.BorderSubtle : (focus ? Tk.AccentText : (Hot ? Tk.BorderStrong : Tk.BorderDefault)), f, Tk.S(Tk.R6));
            Gfx.Icon(g, Tk.IcSearch, Tk.IconM, Enabled ? Tk.T3 : Tk.T4, Tk.S(10), (Height - Tk.S(Tk.IconM)) / 2f);
            if (!box.Visible)
                Gfx.Left(g, Placeholder, Tk.FBody, Enabled ? Tk.T3 : Tk.T4, Tk.S(34), 0, Width - Tk.S(44), Height);
            if (box.TextLength > 0) Gfx.IconIn(g, Tk.IcClose, Tk.IconS, Tk.T3, ClearRect);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Cursor = (box.TextLength > 0 && ClearRect.Contains(e.Location)) ? Cursors.Hand : Cursors.IBeam;
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled) return;
            if (box.TextLength > 0 && ClearRect.Contains(e.Location)) { Clear(); return; }
            FocusInput();
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            FocusInput();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            box.Enabled = Enabled;
            base.OnEnabledChanged(e);
        }
    }
}
