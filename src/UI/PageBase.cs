using System;
using System.Drawing;
using System.Windows.Forms;

namespace TweakLedger.UI
{
    /// <summary>
    /// Marco común de una página (visual-spec 4.2 y 7.0): cabecera fija de 96 px, aviso opcional, pestañas
    /// opcionales, un cuerpo que es la única región que se desplaza y, si hace falta, una barra de página.
    /// </summary>
    internal abstract class Page : FControl
    {
        protected readonly MainForm App;
        public readonly string Key, Title, Subtitle;
        public readonly char Glyph;

        protected readonly VList List = new VList();
        protected FTabs Tabs;
        protected PageBar Bar;
        private FControl slot;
        private int slotW;
        private Banner banner;
        private Action bannerAction;
        // Visibilidad propia de cada pieza: Control.Visible devuelve false mientras la página está oculta.
        private bool barShown, bannerShown, tabsShown, listShown = true;
        protected int ColX, ColW;

        protected Page(MainForm app, string key, string title, string subtitle, char glyph)
        {
            App = app;
            Key = key;
            Title = title;
            Subtitle = subtitle;
            Glyph = glyph;
            Visible = false;
            List.LockedTip = Copy.BusyTip;
            List.ScrollChanged += (s, e) => Invalidate(new Rectangle(0, Tk.S(Tk.HeaderH) - 2, Width, 3));
            Controls.Add(List);
        }

        /// <summary>Borde inferior del cuerpo, en coordenadas de la página (el aviso breve se coloca 16 px por encima).</summary>
        public int BodyBottom { get { return listShown ? List.Bottom : Height - (barShown ? Tk.S(Tk.PageBarRegionH) : 0); } }
        public int ColumnX { get { return ColX; } }
        public int ColumnW { get { return ColW; } }

        // ------------------------------------------------------------------ piezas opcionales

        protected void UseTabs(string[] labels)
        {
            Tabs = new FTabs();
            Tabs.SetTabs(labels, null);
            Tabs.SelectedChanged += (s, e) => { try { OnTabChanged(); } catch (Exception ex) { Ui.Warn("pestaña", ex); } };
            tabsShown = true;
            Controls.Add(Tabs);
        }

        /// <summary>Oculta o muestra la tira de pestañas (Apps sin Office); el cuerpo sube o baja.</summary>
        protected void ShowTabs(bool on)
        {
            if (Tabs == null || tabsShown == on) return;
            tabsShown = on;
            Tabs.Visible = on;
            Arrange();
        }

        protected bool TabsShown { get { return tabsShown; } }

        /// <summary>Muestra u oculta la lista (Historial la cambia por la vista del registro).</summary>
        protected void ShowList(bool on)
        {
            listShown = on;
            List.Visible = on;
        }

        /// <summary>Control del hueco derecho de la cabecera (campo de búsqueda o botón de icono), de 32 px de alto.</summary>
        protected void UseSlot(FControl control, int width)
        {
            slot = control;
            slotW = width;
            Controls.Add(control);
        }

        protected void UseBar()
        {
            Bar = new PageBar();
            Bar.Visible = false;
            Controls.Add(Bar);
        }

        protected void ShowBar(bool on)
        {
            if (Bar == null || barShown == on) return;
            barShown = on;
            Bar.Visible = on;
            Arrange();
        }

        protected bool BarShown { get { return barShown; } }

        /// <summary>Aviso fijo bajo la cabecera; null lo quita.</summary>
        public void SetBanner(bool warning, string text, string action, Action onClick)
        {
            if (text == null)
            {
                if (bannerShown) { bannerShown = false; banner.Visible = false; Arrange(); }
                return;
            }
            if (banner == null)
            {
                banner = new Banner();
                banner.ActionClicked += (s, e) => { if (bannerAction != null) bannerAction(); };
                Controls.Add(banner);
            }
            bannerAction = onClick;
            banner.Set(warning, text, action);
            bannerShown = true;
            banner.Visible = true;
            Arrange();
        }

        public bool HasBanner { get { return bannerShown; } }

        // ------------------------------------------------------------------ ciclo de vida

        /// <summary>La página pasa a ser la visible.</summary>
        public virtual void Shown() { }

        /// <summary>Cambió el modelo: análisis, estados, datos de otra página.</summary>
        public virtual void DataChanged() { }

        /// <summary>Empezó o terminó una tarea exclusiva.</summary>
        public virtual void BusyChanged() { List.Locked = App.Busy; }

        /// <summary>F5.</summary>
        public virtual void Reload() { }

        /// <summary>Cambió el idioma: los textos miden otra cosa.</summary>
        public void Remeasure()
        {
            Arrange();
            List.Reflow();
        }

        /// <summary>El usuario eligió en la barra lateral la página que ya está viendo (una vista interior vuelve a su principio).</summary>
        public virtual void Reselected() { }

        protected virtual void OnTabChanged() { }

        /// <summary>Coloca lo que la página fija entre las pestañas y la lista. Devuelve la y donde empieza el cuerpo.</summary>
        protected virtual int ArrangeBody(int y) { return y; }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            Arrange();
        }

        public void Arrange()
        {
            try
            {
                if (Width <= 0 || Height <= 0) return;
                Column.Of(Width, out ColX, out ColW);
                if (slot != null)
                {
                    int sw = Math.Min(Tk.S(slotW), ColW / 2);
                    if (slotW == Tk.FieldW && Width < Tk.S(Tk.NarrowBelow)) sw = Tk.S(Tk.FieldMinW);
                    slot.Place(ColX + ColW - sw, Tk.S(Tk.HeaderSlotY), sw, Tk.S(Tk.BtnM));
                }
                int y = Tk.S(Tk.HeaderH);
                if (bannerShown)
                {
                    int bh = banner.HeightFor(ColW);
                    banner.SetBounds(ColX, y, ColW, bh);
                    y += bh + Tk.S(Tk.BannerGap);
                }
                if (tabsShown)
                {
                    Tabs.SetBounds(ColX, y - Tk.S(Tk.HeaderH - Tk.TabsY), ColW, Tk.S(Tk.TabsH));
                    y += Tk.S(Tk.BodyWithTabsY - Tk.HeaderH);
                }
                y = ArrangeBody(y);
                int bottom = Height - (barShown ? Tk.S(Tk.PageBarRegionH) : 0);
                List.SetBounds(0, y, Width, Math.Max(0, bottom - y));
                if (Bar != null) Bar.SetBounds(0, bottom, Width, Tk.S(Tk.PageBarRegionH));
                Invalidate();
            }
            catch (Exception ex) { Ui.Warn("colocar " + Key, ex); }
        }

        protected override void Render(Graphics g)
        {
            int right = ColX + ColW - (slot != null ? slot.Width + Tk.S(16) : 0);
            Gfx.Left(g, Title, Tk.FTitle, Tk.T1, ColX, Tk.S(Tk.TitleY), right - ColX, Tk.S(Tk.TitleH));
            Gfx.Left(g, Subtitle, Tk.FBody, Tk.T2, ColX, Tk.S(Tk.SubtitleY), right - ColX, Tk.S(Tk.SubtitleH));
            if (!tabsShown && !bannerShown && listShown && List.ScrollOffset > 0 && List.Top <= Tk.S(Tk.HeaderH))
                Gfx.HLine(g, Tk.BorderSubtle, 0, Width, Tk.S(Tk.HeaderH) - 1);
        }
    }
}
