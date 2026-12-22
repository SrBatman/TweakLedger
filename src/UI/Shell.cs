using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using TweakLedger.Core;

namespace TweakLedger.UI
{
    /// <summary>Barra lateral (visual-spec 5.2): marca, siete páginas, aviso de reinicio y versión.</summary>
    internal sealed class Sidebar : FControl
    {
        private sealed class NavItem
        {
            public string Key, Label;
            public char Glyph;
            public int Top;
            public int Count;
            public bool Dot;
        }

        private readonly List<NavItem> items = new List<NavItem>();
        private int selected, hover = -1, focus = -1;
        private bool pillHover, pillDown, restartPending;
        private int dividerY = -1;
        private float fromY;
        private long animStart = -1;

        public event Action<string> Navigate;
        public event EventHandler RestartClicked;

        /// <summary>El globo del pie, que abre el menú de idiomas. Está siempre a la vista: nadie se queda en un idioma que no entiende.</summary>
        public readonly FIconButton Globe = new FIconButton(Tk.IcGlobe, Tk.IconM, "Idioma (Language)");

        public Sidebar()
        {
            BackColor = Tk.Base;
            Globe.BackColor = Tk.Base;
            Controls.Add(Globe);
            SetStyle(ControlStyles.Selectable, true);
            SetStyle(ControlStyles.StandardDoubleClick, false);
            TabStop = true;
            AccessibleRole = AccessibleRole.MenuBar;
            AccessibleName = "Páginas";
        }

        public void Add(string key, string label, char glyph, bool dividerBefore)
        {
            NavItem it = new NavItem();
            it.Key = key;
            it.Label = label;
            it.Glyph = glyph;
            int top = items.Count == 0 ? Tk.NavFirstY : items[items.Count - 1].Top + Tk.NavPitch;
            if (dividerBefore)
            {
                dividerY = top + 6;
                top += Tk.NavDividerGap;
            }
            it.Top = top;
            items.Add(it);
        }

        public void Select(string key)
        {
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i].Key != key || i == selected) continue;
                fromY = IndicatorY(selected);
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
            }
        }

        public void SetCount(string key, int count)
        {
            foreach (NavItem it in items) if (it.Key == key && it.Count != count) { it.Count = count; Invalidate(); }
        }

        public void SetDot(string key, bool on)
        {
            foreach (NavItem it in items) if (it.Key == key && it.Dot != on) { it.Dot = on; Invalidate(); }
        }

        public bool RestartPending
        {
            get { return restartPending; }
            set { if (restartPending != value) { restartPending = value; Invalidate(); } }
        }

        private Rectangle ItemRect(int i) { return new Rectangle(Tk.S(Tk.NavX), Tk.S(items[i].Top), Tk.S(Tk.NavW), Tk.S(Tk.NavH)); }

        private float IndicatorY(int i) { return Tk.S(items[i].Top) + Tk.S(9); }

        private Rectangle PillRect { get { return new Rectangle(Tk.S(16), Height - Tk.S(68), Tk.S(176), Tk.S(28)); } }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            int s = Tk.S(Tk.BtnS);
            Globe.Place(Tk.S(192) - s, Height - Tk.S(24) - s / 2, s, s);
        }

        protected override void Render(Graphics g)
        {
            Gfx.VLine(g, Tk.BorderSubtle, Width - 1, 0, Height);

            // marca: cuadrado de acento con dos barras inclinadas y el nombre en un solo color
            Brand(g, Tk.S(Tk.BrandX), Tk.S(Tk.BrandY), Tk.S(Tk.BrandSize));
            Gfx.Left(g, AppInfo.Name, Tk.FBrand, Tk.T1, Tk.S(Tk.NavTextX), Tk.S(18), Tk.S(150), Tk.S(20));

            for (int i = 0; i < items.Count; i++)
            {
                NavItem it = items[i];
                Rectangle r = ItemRect(i);
                bool sel = i == selected, hot = i == hover;
                Color icon = Tk.T3, label = Tk.T2;
                if (sel) { Gfx.FillRR(g, Tk.Raised, r, Tk.S(Tk.R6)); icon = Tk.T1; label = Tk.T1; }
                else if (hot) { Gfx.FillRR(g, Tk.White(Down ? Tk.PressOverlayA : Tk.HoverOverlayA), r, Tk.S(Tk.R6)); icon = Tk.T2; label = Tk.T1; }
                Gfx.Icon(g, it.Glyph, Tk.IconM, icon, Tk.S(Tk.NavIconX), r.Y + Tk.S(9));
                Gfx.Left(g, it.Label, Tk.FRow, label, Tk.S(Tk.NavTextX), r.Y, r.Width - Tk.S(80), r.Height);
                if (it.Count > 0)
                {
                    string n = it.Count.ToString();
                    int bw = Math.Max(Tk.S(18), Gfx.W(n, Tk.FCap) + Tk.S(10)), bh = Tk.S(18);
                    Rectangle b = new Rectangle(r.Right - Tk.S(10) - bw, r.Y + (r.Height - bh) / 2, bw, bh);
                    Gfx.FillRR(g, Tk.A(Tk.Accent, Tk.AccentSubtleA), b, bh / 2f);
                    Gfx.Center(g, n, Tk.FCap, Tk.AccentText, b.X, b.Y, b.Width, b.Height);
                }
                else if (it.Dot)
                {
                    int d = Tk.S(6);
                    Gfx.Dot(g, Tk.AccentText, r.Right - Tk.S(13) - d / 2f, r.Y + (r.Height - d) / 2f, d);
                }
                if (i == focus && ShowFocus) Kit.FocusRing(g, r, Tk.R6);
            }
            if (items.Count > 0)
            {
                float y = IndicatorY(selected);
                if (animStart >= 0) y = fromY + (y - fromY) * Anim.EaseOut((Anim.Now - animStart) / (float)Tk.MotionMs);
                Gfx.FillRR(g, Tk.Accent, Tk.S(Tk.NavX), y, Tk.S(3), Tk.S(16), Tk.Sf(1.5f));
            }
            if (dividerY >= 0) Gfx.HLine(g, Tk.BorderSubtle, Tk.S(16), Tk.S(192), Tk.S(dividerY));

            if (restartPending)
            {
                Rectangle p = PillRect;
                Gfx.FillRR(g, Tk.A(Tk.Warning, pillDown ? 46 : (pillHover ? 56 : Tk.SubtleA)), p, Tk.S(Tk.R6));
                Gfx.Icon(g, Tk.IcRestart, Tk.IconS, Tk.Warning, p.X + Tk.S(10), p.Y + (p.Height - Tk.S(Tk.IconS)) / 2);
                Gfx.Left(g, "Reinicio pendiente", Tk.FCap, Tk.Warning, p.X + Tk.S(28), p.Y, p.Width - Tk.S(32), p.Height);
                if (focus == items.Count && ShowFocus) Kit.FocusRing(g, p, Tk.R6);
            }
            Gfx.Left(g, "v" + AppInfo.Version, Tk.FCap, Tk.T3, Tk.S(16), Height - Tk.S(32), Tk.S(120), Tk.S(16));
        }

        /// <summary>Dibuja la marca en un cuadrado de lado size (también sirve para el icono de la ventana).</summary>
        public static void Brand(Graphics g, float x, float y, float size)
        {
            float k = size / 20f;
            Gfx.FillRR(g, Tk.Accent, x, y, size, size, 6f * k);
            using (SolidBrush w = new SolidBrush(Tk.OnAccent))
            {
                g.FillPolygon(w, new[] { new PointF(x + 4 * k, y + 15 * k), new PointF(x + 7 * k, y + 15 * k), new PointF(x + 11 * k, y + 5 * k), new PointF(x + 8 * k, y + 5 * k) });
                g.FillPolygon(w, new[] { new PointF(x + 9 * k, y + 15 * k), new PointF(x + 12 * k, y + 15 * k), new PointF(x + 16 * k, y + 5 * k), new PointF(x + 13 * k, y + 5 * k) });
            }
        }

        private int HitItem(Point p)
        {
            for (int i = 0; i < items.Count; i++) if (ItemRect(i).Contains(p)) return i;
            return -1;
        }

        private void Go(int i)
        {
            if (i < 0 || i >= items.Count) return;
            Action<string> h = Navigate;
            if (h != null) h(items[i].Key);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = HitItem(e.Location);
            bool ph = restartPending && PillRect.Contains(e.Location);
            if (i != hover || ph != pillHover) { hover = i; pillHover = ph; Invalidate(); }
            Cursor = (i >= 0 || ph) ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hover = -1; pillHover = false; pillDown = false; base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (restartPending && PillRect.Contains(e.Location)) { pillDown = true; Invalidate(); return; }
            Go(HitItem(e.Location));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (pillDown)
            {
                pillDown = false;
                Invalidate();
                if (PillRect.Contains(e.Location)) { EventHandler h = RestartClicked; if (h != null) h(this, EventArgs.Empty); }
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Up || k == Keys.Down || k == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnGotFocus(EventArgs e) { focus = selected; base.OnGotFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            int max = items.Count - 1 + (restartPending ? 1 : 0);
            if (e.KeyCode == Keys.Down) { focus = Math.Min(max, focus + 1); Invalidate(); e.Handled = true; }
            else if (e.KeyCode == Keys.Up) { focus = Math.Max(0, focus - 1); Invalidate(); e.Handled = true; }
            else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                if (focus == items.Count) { EventHandler h = RestartClicked; if (h != null) h(this, EventArgs.Empty); }
                else Go(focus);
            }
            base.OnKeyDown(e);
        }
    }

    /// <summary>Aviso fijo bajo la cabecera (5.21): sin permisos de administrador o reinicio pendiente.</summary>
    internal sealed class Banner : FControl
    {
        private readonly FButton button;
        private bool warning;
        private char glyph;
        public event EventHandler ActionClicked;

        public Banner()
        {
            button = new FButton("", BtnKind.Secondary);
            button.Click += (s, e) => { EventHandler h = ActionClicked; if (h != null) h(this, EventArgs.Empty); };
            Controls.Add(button);
        }

        public void Set(bool warningRole, string text, string action)
        {
            warning = warningRole;
            glyph = warningRole ? Tk.IcShield : Tk.IcRestart;
            Text = text;
            button.Text = action;
            button.BackColor = warningRole ? Tk.Over(Tk.Warning, Tk.BannerFillA, Tk.Canvas) : Tk.Raised;
            Invalidate();
        }

        private int TextWidth(int width) { return width - Tk.S(40) - button.WidthFor(Tk.BtnS) - Tk.S(8) - Tk.S(16); }

        /// <summary>44 px, o 60 si el texto necesita dos líneas.</summary>
        public int HeightFor(int width)
        {
            return Gfx.W(Text, Tk.FBody) > TextWidth(width) ? Tk.S(60) : Tk.S(Tk.BannerMinH);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            try
            {
                if (button == null) return;     // el constructor base ya dispara un primer OnLayout
                int bw = button.WidthFor(Tk.BtnS);
                button.Place(Width - Tk.S(8) - bw, (Height - Tk.S(Tk.BtnS)) / 2, bw, Tk.S(Tk.BtnS));
            }
            catch (Exception ex) { Ui.Warn("aviso", ex); }
        }

        protected override void Render(Graphics g)
        {
            Rectangle r = ClientRectangle;
            int rad = Tk.S(Tk.R10);
            if (warning)
            {
                Gfx.FillRR(g, Tk.A(Tk.Warning, Tk.BannerFillA), r, rad);
                Gfx.StrokeRR(g, Tk.A(Tk.Warning, Tk.BannerBorderA), r, rad);
            }
            else
            {
                Gfx.FillRR(g, Tk.Raised, r, rad);
                Gfx.StrokeRR(g, Tk.BorderStrong, r, rad);
            }
            Gfx.Icon(g, glyph, Tk.IconM, warning ? Tk.Warning : Tk.T2, Tk.S(14), (Height - Tk.S(Tk.IconM)) / 2);
            int tw = TextWidth(Width);
            if (Height > Tk.S(Tk.BannerMinH)) Gfx.Wrap(g, Text, Tk.FBody, Tk.T1, Tk.S(40), Tk.S(14), tw, Height - Tk.S(20));
            else Gfx.Left(g, Text, Tk.FBody, Tk.T1, Tk.S(40), 0, tw, Height);
        }
    }

    /// <summary>Barra de página (5.20): cambios pendientes en Optimizar, selección en Apps.</summary>
    internal sealed class PageBar : FControl
    {
        private readonly List<FButton> buttons = new List<FButton>();
        private string main = "", detail = "";

        public void AddButton(FButton b)
        {
            b.BackColor = Tk.Raised;
            buttons.Add(b);
            Controls.Add(b);
        }

        public void SetText(string mainText, string detailText)
        {
            main = mainText ?? "";
            detail = detailText ?? "";
            Invalidate();
        }

        private Rectangle Bar
        {
            get
            {
                int x, w;
                Column.Of(Width, out x, out w);
                return new Rectangle(x, Tk.S(12), w, Tk.S(Tk.PageBarH));
            }
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            try
            {
                Rectangle bar = Bar;
                int right = bar.Right - Tk.S(10), h = Tk.S(Tk.BtnM);
                for (int i = buttons.Count - 1; i >= 0; i--)
                {
                    int w = buttons[i].WidthFor(Tk.BtnM);
                    buttons[i].Place(right - w, bar.Y + (bar.Height - h) / 2, w, h);
                    right -= w + Tk.S(4);
                }
            }
            catch (Exception ex) { Ui.Warn("barra de página", ex); }
        }

        protected override void Render(Graphics g)
        {
            Rectangle bar = Bar;
            Kit.Floating(g, bar, Tk.R10, Tk.ShadowA);
            int left = bar.X + Tk.S(16);
            int limit = bar.Right - Tk.S(10);
            foreach (FButton b in buttons) limit = Math.Min(limit, b.Left + b.Halo);
            limit -= Tk.S(16);
            int mw = Gfx.W(main, Tk.FRow);
            Gfx.Left(g, main, Tk.FRow, Tk.T1, left, bar.Y, Math.Min(mw + Tk.S(4), limit - left), bar.Height);
            int dx = left + mw + Tk.S(8);
            if (detail.Length > 0 && dx + Gfx.W(detail, Tk.FCap) <= limit)
                Gfx.Left(g, detail, Tk.FCap, Tk.T3, dx, bar.Y + Tk.S(1), limit - dx, bar.Height);
        }
    }
}
