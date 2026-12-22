using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TweakLedger.UI
{
    /// <summary>
    /// Barra de actividad (visual-spec 5.22): única superficie de progreso y resultados de las tareas.
    /// Solo existe mientras una tarea corre o informa; ocupa el borde inferior del área de contenido.
    /// </summary>
    internal sealed class ActivityBar : FControl
    {
        private readonly FButton first, second;
        private readonly FIconButton close;
        private readonly Timer hideTimer = new Timer();
        private bool running, animating, shown, firstOn, secondOn, closeOn;
        private int step, total;
        private Tone tone = Tone.Neutral;
        private string firstKey, secondKey;
        private int textLimit;

        /// <summary>Clic en una de las acciones (su clave).</summary>
        public event Action<string> ActionClicked;
        /// <summary>La barra apareció o desapareció: la ventana debe recolocar el contenido.</summary>
        public event EventHandler ShownChanged;

        public ActivityBar()
        {
            BackColor = Tk.Raised;
            Visible = false;
            first = new FButton("", BtnKind.Secondary);
            second = new FButton("", BtnKind.Ghost);
            close = new FIconButton(Tk.IcClose, Tk.IconS, "Cerrar");
            foreach (FButton b in new[] { first, second, close })
            {
                b.BackColor = Tk.Raised;
                b.Visible = false;
                Controls.Add(b);
            }
            first.Click += (s, e) => Fire(firstKey);
            second.Click += (s, e) => Fire(secondKey);
            close.Click += (s, e) => Dismiss();
            hideTimer.Tick += (s, e) => Dismiss();
        }

        private void Fire(string key)
        {
            Action<string> h = ActionClicked;
            if (h != null && key != null) h(key);
        }

        public bool Running { get { return running; } }

        /// <summary>La barra está a la vista (propio, no depende de que la ventana sea visible).</summary>
        public bool Shown { get { return shown; } }

        /// <summary>Tarea en curso. total &lt;= 0 = duración desconocida (línea indeterminada).</summary>
        public void Progress(string text, int stepNow, int stepTotal, string actionKey, string actionText)
        {
            hideTimer.Stop();
            running = true;
            Text = text;
            step = stepNow;
            total = stepTotal;
            SetActions(actionKey, actionText, null, null, false);
            Reveal();
            if (!animating && !Ui.Static)
            {
                animating = true;
                Anim.Run(() =>
                {
                    if (IsDisposed || !running || !shown) { animating = false; return false; }
                    Invalidate();
                    return true;
                });
            }
        }

        /// <summary>Resultado de una tarea. Un éxito limpio se oculta solo; lo demás espera al usuario.</summary>
        public void Result(Tone resultTone, string text, string key1, string text1, string key2, string text2, bool autoHide)
        {
            running = false;
            tone = resultTone;
            Text = text;
            SetActions(key1, text1, key2, text2, true);
            Reveal();
            hideTimer.Stop();
            if (autoHide && !Ui.Static)
            {
                hideTimer.Interval = Tk.ResultHideMs;
                hideTimer.Start();
            }
        }

        public void Dismiss()
        {
            hideTimer.Stop();
            running = false;
            if (!shown) return;
            shown = false;
            Visible = false;
            EventHandler h = ShownChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        private void Reveal()
        {
            PerformLayout();
            Invalidate();
            if (shown) return;
            shown = true;
            Visible = true;
            EventHandler h = ShownChanged;
            if (h != null) h(this, EventArgs.Empty);
        }

        private void SetActions(string key1, string text1, string key2, string text2, bool closable)
        {
            firstKey = key1;
            secondKey = key2;
            firstOn = key1 != null;
            secondOn = key2 != null;
            closeOn = closable;
            first.Visible = firstOn;
            second.Visible = secondOn;
            close.Visible = closeOn;
            if (key1 != null) first.Text = text1;
            if (key2 != null) second.Text = text2;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            try
            {
                if (close == null) return;      // el constructor base ya dispara un primer OnLayout
                int x, w;
                Column.Of(Width, out x, out w);
                int right = x + w, s = Tk.S(Tk.BtnS), y = Tk.S(2) + (Height - Tk.S(2) - s) / 2;
                if (closeOn) { close.Place(right - s, y, s, s); right -= s + Tk.S(4); }
                if (secondOn) { int bw = second.WidthFor(Tk.BtnS); second.Place(right - bw, y, bw, s); right -= bw + Tk.S(4); }
                if (firstOn) { int bw = first.WidthFor(Tk.BtnS); first.Place(right - bw, y, bw, s); right -= bw; }
                textLimit = right - Tk.S(16);
            }
            catch (Exception ex) { Ui.Warn("barra de actividad", ex); }
        }

        protected override void Render(Graphics g)
        {
            int x, w;
            Column.Of(Width, out x, out w);
            int line = Tk.S(2);
            if (running)
            {
                Gfx.Fill(g, Tk.BorderStrong, 0, 0, Width, line);
                if (total > 0) Gfx.Fill(g, Tk.Accent, 0, 0, (int)((long)Width * Math.Min(step, total) / total), line);
                else
                {
                    int seg = Math.Max(Tk.S(120), Width * 3 / 10);
                    float phase = Ui.Static ? 0.35f : (Anim.Now % Tk.IndeterminateMs) / (float)Tk.IndeterminateMs;
                    int sx = (int)(-seg + (Width + seg) * phase);
                    Rectangle r = new Rectangle(sx, 0, seg, line);
                    using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(sx - 1, 0, seg + 2, line), Color.Empty, Color.Empty, 0f))
                    {
                        ColorBlend cb = new ColorBlend(3);
                        cb.Colors = new[] { Tk.A(Tk.Accent, 0), Tk.AccentText, Tk.A(Tk.Accent, 0) };
                        cb.Positions = new[] { 0f, 0.5f, 1f };
                        b.InterpolationColors = cb;
                        g.FillRectangle(b, r);
                    }
                }
            }
            else Gfx.Fill(g, Tk.ToneColor(tone), 0, 0, Width, line);

            int s16 = Tk.S(Tk.IconM), cy = line + (Height - line - s16) / 2;
            if (running) Kit.Spinner(g, new Rectangle(x, cy, s16, s16), 2f, Kit.SpinPhase());
            else Gfx.Icon(g, tone == Tone.Danger ? Tk.IcError : (tone == Tone.Warning ? Tk.IcWarning : Tk.IcSuccess), Tk.IconM, Tk.ToneColor(tone), x, cy);
            Gfx.LeftFit(g, Text, Tk.FBody, Tk.T1, x + s16 + Tk.S(8), line, textLimit - (x + s16 + Tk.S(8)), Height - line);
        }
    }

    /// <summary>Aviso breve (5.23) para acciones instantáneas y reversibles; uno a la vez, con una acción opcional.</summary>
    internal sealed class Toast : FControl
    {
        private readonly Timer timer = new Timer();
        private string action;
        private Action onAction;
        private bool linkHot, linkDown;
        private const int Edge = 4;

        public Toast()
        {
            Visible = false;
            timer.Tick += (s, e) => HideToast();
        }

        /// <summary>Muestra el aviso centrado en la columna, con su borde inferior en bottom.</summary>
        public void ShowToast(string text, string actionText, Action onActionClick, int columnX, int columnW, int bottom)
        {
            Text = text;
            action = actionText;
            onAction = onActionClick;
            int m = Tk.S(Edge);
            int aw = string.IsNullOrEmpty(action) ? 0 : Gfx.W(action, Tk.FLabel) + Tk.S(16);
            int full = Gfx.W(text, Tk.FBody) + aw + Tk.S(32) + Tk.S(2), most = Tk.S(Tk.ToastMaxW);
            int w = Math.Max(Tk.S(Tk.ToastMinW), Math.Min(most, full));
            int h = Tk.S(Tk.ToastH) + (full > most ? Gfx.LineH(Tk.FBody) : 0);      // si no cabe en una línea, crece para dos
            Bounds = new Rectangle(columnX + (columnW - w) / 2 - m, bottom - h - m, w + 2 * m, h + 2 * m);
            using (GraphicsPath p = Gfx.RR(1, 1, Width - 2, Height - 2, Tk.S(Tk.R10) + m - 1)) Region = new Region(p);
            Visible = true;
            BringToFront();
            Invalidate();
            timer.Stop();
            if (!Ui.Static)
            {
                timer.Interval = string.IsNullOrEmpty(action) ? Tk.ToastMs : Tk.ToastActionMs;
                timer.Start();
            }
            if (Ui.Animate)
            {
                // Entra subiendo 8 px en 150 ms.
                int target = Top, rise = Tk.S(8);
                long start = Anim.Now;
                Top = target + rise;
                Anim.Run(() =>
                {
                    if (IsDisposed || !Visible) return false;
                    float t = (Anim.Now - start) / 150f;
                    Top = target + (int)Math.Round(rise * (1f - Anim.EaseOut(t)));
                    return t < 1f;
                });
            }
        }

        public void HideToast()
        {
            timer.Stop();
            Visible = false;
            onAction = null;
        }

        private Rectangle Face4 { get { int m = Tk.S(Edge); return new Rectangle(m, m, Width - 2 * m, Height - 2 * m); } }

        private Rectangle LinkRect
        {
            get
            {
                if (string.IsNullOrEmpty(action)) return Rectangle.Empty;
                Rectangle f = Face4;
                int aw = Gfx.W(action, Tk.FLabel) + Tk.S(2);
                return new Rectangle(f.Right - Tk.S(16) - aw, f.Y, aw, f.Height);
            }
        }

        protected override void Render(Graphics g)
        {
            Rectangle f = Face4;
            Kit.Floating(g, f, Tk.R10, Tk.ShadowA);
            Rectangle l = LinkRect;
            int textRight = l.IsEmpty ? f.Right - Tk.S(16) : l.X - Tk.S(16);
            Gfx.LeftFit(g, Text, Tk.FBody, Tk.T1, f.X + Tk.S(16), f.Y, textRight - f.X - Tk.S(16), f.Height);
            if (!l.IsEmpty)
                Gfx.Left(g, action, linkHot ? Tk.FLabelUnderline : Tk.FLabel, linkDown ? Tk.T1 : Tk.AccentText, l.X, l.Y, l.Width + Tk.S(4), l.Height);
        }

        protected override void OnMouseEnter(EventArgs e) { timer.Stop(); base.OnMouseEnter(e); }

        protected override void OnMouseLeave(EventArgs e)
        {
            linkHot = false;
            linkDown = false;
            if (Visible && !Ui.Static) timer.Start();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool h = LinkRect.Contains(e.Location);
            if (h != linkHot) { linkHot = h; Invalidate(); }
            Cursor = h ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && LinkRect.Contains(e.Location)) { linkDown = true; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            bool was = linkDown;
            linkDown = false;
            if (was && LinkRect.Contains(e.Location))
            {
                Action a = onAction;
                HideToast();
                if (a != null) a();
            }
        }
    }

    /// <summary>Menú "Más opciones" (5.25): texto plano, sin iconos.</summary>
    internal sealed class MenuPopup : FControl
    {
        private readonly List<string> labels = new List<string>();
        private readonly List<Action> actions = new List<Action>();
        private int hover = -1, marked = -1;
        private const int Edge = 4;

        public MenuPopup()
        {
            Visible = false;
            SetStyle(ControlStyles.Selectable, true);
        }

        public bool IsOpen { get { return Visible; } }

        /// <summary>Abre el menú 4 px bajo el ancla, alineado a su borde derecho. Las coordenadas son del padre del menú.</summary>
        /// <param name="atPoint">El ancla es el punto de un clic derecho: el menú nace ahí, hacia la derecha y hacia abajo.</param>
        /// <param name="within">
        /// Franja del padre de la que el menú no debe salirse por los lados (vacía: toda la ventana). La usan los botones que
        /// no están pegados al borde derecho de su página: su menú, alineado a la derecha, taparía la barra lateral.
        /// </param>
        /// <param name="mark">La opción que ya está puesta, con una marca al final de su línea; -1 si el menú no es de elegir una.</param>
        public void Open(Rectangle anchor, string[] items, Action[] handlers, bool atPoint, Rectangle within, int mark)
        {
            labels.Clear();
            actions.Clear();
            labels.AddRange(items);
            actions.AddRange(handlers);
            marked = mark;
            int m = Tk.S(Edge);
            int w = Tk.S(Tk.MenuMinW);
            foreach (string s in items) w = Math.Max(w, Gfx.W(s, Tk.FBody) + Tk.S(24) + Tk.S(Tk.MenuPad) * 2 + (mark < 0 ? 0 : MarkW));
            int h = items.Length * Tk.S(Tk.MenuItemH) + Tk.S(Tk.MenuPad) * 2;
            int gap = atPoint ? 0 : Tk.S(4);
            int x = atPoint ? anchor.X - m : anchor.Right - w - m;
            int y = anchor.Bottom + gap - m;
            if (Parent != null)
            {
                // Nunca se sale de la ventana: si no cabe por debajo del ancla se abre por encima, y se arrima a los lados.
                Size room = Parent.ClientSize;
                if (y + h + 2 * m > room.Height)
                {
                    int above = anchor.Top - gap - h - m;
                    y = above >= 0 ? above : Math.Max(0, room.Height - h - 2 * m);
                }
                if (within.Width >= w) x = Math.Max(within.Left - m, Math.Min(x, within.Right - w - m));
                x = Math.Max(0, Math.Min(x, room.Width - w - 2 * m));
            }
            Bounds = new Rectangle(x, y, w + 2 * m, h + 2 * m);
            using (GraphicsPath p = Gfx.RR(1, 1, Width - 2, Height - 2, Tk.S(Tk.R10) + m - 1)) Region = new Region(p);
            hover = -1;
            Visible = true;
            BringToFront();
            Focus();
            Invalidate();
        }

        public void CloseMenu()
        {
            if (Visible) Visible = false;
        }

        /// <summary>Lo que ocupa la marca de la opción puesta, con su separación.</summary>
        private static int MarkW { get { return Tk.S(Tk.IconS) + Tk.S(16); } }

        private Rectangle ItemRect(int i)
        {
            int m = Tk.S(Edge), pad = Tk.S(Tk.MenuPad);
            return new Rectangle(m + pad, m + pad + i * Tk.S(Tk.MenuItemH), Width - 2 * m - 2 * pad, Tk.S(Tk.MenuItemH));
        }

        protected override void Render(Graphics g)
        {
            int m = Tk.S(Edge);
            Kit.Floating(g, new Rectangle(m, m, Width - 2 * m, Height - 2 * m), Tk.R10, Tk.ShadowA);
            for (int i = 0; i < labels.Count; i++)
            {
                Rectangle r = ItemRect(i);
                if (i == hover) Gfx.FillRR(g, Tk.White(Down ? Tk.PressOverlayA : Tk.HoverOverlayA), r, Tk.S(Tk.R6));
                Gfx.Left(g, labels[i], Tk.FBody, Tk.T1, r.X + Tk.S(12), r.Y, r.Width - Tk.S(24), r.Height);
                if (i == marked) Gfx.Icon(g, Tk.IcCheck, Tk.IconS, Tk.AccentText, r.Right - Tk.S(12) - Tk.S(Tk.IconS), r.Y + (r.Height - Tk.S(Tk.IconS)) / 2);
            }
        }

        private int Hit(Point p)
        {
            for (int i = 0; i < labels.Count; i++) if (ItemRect(i).Contains(p)) return i;
            return -1;
        }

        private void Choose(int i)
        {
            if (i < 0 || i >= actions.Count) return;
            Action a = actions[i];
            CloseMenu();
            if (a != null) a();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = Hit(e.Location);
            if (i != hover) { hover = i; Invalidate(); }
            Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left) Choose(Hit(e.Location));
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            CloseMenu();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Up || k == Keys.Down || k == Keys.Enter || k == Keys.Escape) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down) { hover = Math.Min(labels.Count - 1, hover + 1); Invalidate(); e.Handled = true; }
            else if (e.KeyCode == Keys.Up) { hover = Math.Max(0, hover - 1); Invalidate(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { Choose(hover); e.Handled = true; }
            else if (e.KeyCode == Keys.Escape) { CloseMenu(); e.Handled = true; }
            base.OnKeyDown(e);
        }
    }
}
