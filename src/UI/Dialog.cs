using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TweakLedger.UI
{
    internal enum DialogKind { Standard, Danger, Info }

    internal sealed class Notice
    {
        public string Text;
        public bool Warning;
        public Notice(string text, bool warning) { Text = text; Warning = warning; }
    }

    internal sealed class DialogExtra
    {
        public string Text;
        public Action Handler;
        public bool Closes;
        public DialogExtra(string text, Action handler, bool closes) { Text = text; Handler = handler; Closes = closes; }
    }

    /// <summary>Contenido de un diálogo (ux-spec 8.7 y 9.7; visual-spec 5.24).</summary>
    internal sealed class DialogSpec
    {
        public DialogKind Kind = DialogKind.Standard;
        public string Title, Body;
        public List<Row> Items;                                 // cuadro de lista: cabeceras (Group) y elementos
        public Func<List<Row>> ExpandItems;                     // lista completa al pulsar "y {n} más"
        public List<Notice> Notices = new List<Notice>();
        public string CheckText, CheckHelper;
        public bool CheckValue;
        public string Action;                                   // botón de acción; null en diálogos informativos
        public string Cancel = "Cancelar";
        public List<DialogExtra> Extras = new List<DialogExtra>();   // botones fantasma a la izquierda (informativos)
        public Func<bool> CanAct;                               // la acción solo se habilita mientras devuelva true

        public DialogSpec Warn(string text) { Notices.Add(new Notice(text, true)); return this; }
        public DialogSpec Note(string text) { Notices.Add(new Notice(text, false)); return this; }
    }

    internal sealed class DialogAnswer
    {
        public int Result = -1;     // 1 acción, 0 botón de cancelar, -1 descartado con Esc
        public bool Checked;
        public bool Confirmed { get { return Result == 1; } }
    }

    /// <summary>
    /// Diálogo modal oscuro que sustituye a MessageBox: una ventana sin borde sobre el área cliente que pinta,
    /// en una sola superficie, la captura de la ventana, el velo y la tarjeta (esquinas y sombra perfectas).
    /// </summary>
    internal sealed class DialogForm : Form
    {
        private readonly DialogSpec spec;
        private readonly Bitmap backdrop;
        private readonly bool passive;
        private readonly FButton action, cancel;
        private readonly List<FButton> extras = new List<FButton>();
        private readonly FCheck check;
        private readonly VList list;
        private readonly Timer poll = new Timer();
        private readonly bool fading;
        private Rectangle card, well;
        private int titleY, titleH, bodyY, bodyH, noticesY;
        public readonly DialogAnswer Answer = new DialogAnswer();

        public DialogForm(DialogSpec spec, Bitmap backdrop, Rectangle screenBounds, bool passive)
        {
            this.spec = spec;
            this.backdrop = backdrop;
            this.passive = passive;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = screenBounds;
            BackColor = Tk.Canvas;
            ForeColor = Tk.T1;
            Font = Tk.FBody;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            fading = !passive && Ui.Animate;
            if (fading) Opacity = 0.05;

            if (spec.Items != null)
            {
                list = new VList();
                list.Embedded = true;
                list.BackColor = Tk.Canvas;
                list.PadBottom = 0;
                list.SetRows(spec.Items);
                list.RowClicked += r =>
                {
                    if (spec.ExpandItems == null) return;
                    list.SetRows(spec.ExpandItems());
                    Arrange();
                    Invalidate();
                };
                Controls.Add(list);
            }
            if (spec.CheckText != null)
            {
                check = new FCheck(spec.CheckText);
                check.Helper = spec.CheckHelper;
                check.Checked = spec.CheckValue;
                check.BackColor = Tk.Raised;
                Controls.Add(check);
            }
            foreach (DialogExtra x in spec.Extras)
            {
                DialogExtra ex = x;
                FButton b = new FButton(ex.Text, BtnKind.Ghost);
                b.BackColor = Tk.Raised;
                b.Click += (s, e) =>
                {
                    if (ex.Handler != null) ex.Handler();
                    if (ex.Closes) Finish(-1);
                };
                extras.Add(b);
                Controls.Add(b);
            }
            cancel = new FButton(spec.Cancel, BtnKind.Secondary);
            cancel.BackColor = Tk.Raised;
            cancel.Click += (s, e) => Finish(0);
            Controls.Add(cancel);
            if (spec.Action != null)
            {
                action = new FButton(spec.Action, spec.Kind == DialogKind.Danger ? BtnKind.DangerSolid : BtnKind.Primary);
                action.BackColor = Tk.Raised;
                action.Click += (s, e) => Finish(1);
                Controls.Add(action);
                if (spec.CanAct != null)
                {
                    action.Enabled = spec.CanAct();
                    poll.Interval = 1000;
                    poll.Tick += (s, e) => { try { action.Enabled = spec.CanAct(); } catch { } };
                    if (!passive) poll.Start();
                }
            }
            Arrange();
        }

        protected override bool ShowWithoutActivation { get { return passive; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                if (passive) cp.ExStyle |= 0x08000000 | 0x00000080;   // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return cp;
            }
        }

        private void Finish(int result)
        {
            Answer.Result = result;
            Answer.Checked = check != null && check.Checked;
            poll.Stop();
            if (!passive) Close();
        }

        /// <summary>Calcula la tarjeta y coloca los controles (visual-spec 5.24).</summary>
        private void Arrange()
        {
            try
            {
                int pad = Tk.S(Tk.DialogPad);
                int cw = Math.Min(Tk.S(Tk.DialogW), ClientSize.Width - Tk.S(48));
                int inner = cw - 2 * pad;
                int y = pad;
                titleH = Math.Min(Gfx.WrapH(spec.Title, Tk.FTitle, inner), Tk.S(Tk.TitleH) * 2);
                int tY = y;
                y += titleH;
                int bY = 0;
                bodyH = 0;
                if (!string.IsNullOrEmpty(spec.Body))
                {
                    y += Tk.S(8);
                    bY = y;
                    bodyH = Gfx.WrapH(spec.Body, Tk.FRow, inner);
                    y += bodyH;
                }
                int listY = 0, listH = 0;
                if (list != null)
                {
                    y += Tk.S(16);
                    listY = y;
                    list.Width = inner - 2;
                    list.Reflow();
                    listH = Math.Min(Tk.S(Tk.DialogListMaxH), list.ContentHeight + Tk.S(12));
                    y += listH;
                }
                int nY = 0;
                if (spec.Notices.Count > 0)
                {
                    y += Tk.S(12);
                    nY = y;
                    for (int i = 0; i < spec.Notices.Count; i++)
                    {
                        if (i > 0) y += Tk.S(6);
                        y += Math.Max(Tk.S(16), Gfx.WrapH(spec.Notices[i].Text, Tk.FBody, inner - Tk.S(14)));
                    }
                }
                int cY = 0;
                if (check != null)
                {
                    y += Tk.S(16);
                    cY = y;
                    y += check.Preferred.Height;
                }
                y += Tk.S(24);
                int btnY = y;
                y += Tk.S(Tk.BtnM) + pad;

                int cardH = y;
                int cx = (ClientSize.Width - cw) / 2;
                int cyTop = Math.Max(Tk.S(24), (ClientSize.Height - cardH) / 2 - Tk.S(16));
                card = new Rectangle(cx, cyTop, cw, cardH);
                titleY = cyTop + tY;
                bodyY = cyTop + bY;
                noticesY = cyTop + nY;
                if (list != null)
                {
                    well = new Rectangle(cx + pad, cyTop + listY, inner, listH);
                    list.Bounds = new Rectangle(well.X + 1, well.Y + Tk.S(6), inner - 2, listH - Tk.S(12));
                }
                if (check != null) check.Place(cx + pad, cyTop + cY, Math.Min(inner, check.Preferred.Width), check.Preferred.Height);

                int right = cx + cw - pad, bh = Tk.S(Tk.BtnM), minW = Tk.S(Tk.BtnMinDialogW);
                if (action != null)
                {
                    int w = Math.Max(minW, action.WidthFor(Tk.BtnM));
                    action.Place(right - w, cyTop + btnY, w, bh);
                    right -= w + Tk.S(8);
                }
                int cwid = Math.Max(minW, cancel.WidthFor(Tk.BtnM));
                cancel.Place(right - cwid, cyTop + btnY, cwid, bh);
                right -= cwid + Tk.S(8);
                for (int i = extras.Count - 1; i >= 0; i--)
                {
                    int w = extras[i].WidthFor(Tk.BtnM);
                    extras[i].Place(right - w, cyTop + btnY, w, bh);
                    right -= w + Tk.S(4);
                }
            }
            catch (Exception ex) { Ui.Warn("diálogo: colocar", ex); }
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            try
            {
                Graphics g = e.Graphics;
                Gfx.Prep(g);
                g.Clear(Tk.Canvas);
                if (backdrop != null) g.DrawImageUnscaled(backdrop, 0, 0);
                Gfx.Fill(g, Tk.Black(Tk.ScrimA), ClientRectangle);
                Kit.Floating(g, card, Tk.R12, Tk.ShadowDialogA);
                int pad = Tk.S(Tk.DialogPad), x = card.X + pad, inner = card.Width - 2 * pad;
                Gfx.Wrap(g, spec.Title, Tk.FTitle, Tk.T1, x, titleY, inner, titleH + Tk.S(4));
                if (bodyH > 0) Gfx.Wrap(g, spec.Body, Tk.FRow, Tk.T2, x, bodyY, inner, bodyH + Tk.S(4));
                if (list != null)
                {
                    Gfx.FillRR(g, Tk.Canvas, well, Tk.S(Tk.R6));
                    Gfx.StrokeRR(g, Tk.BorderSubtle, well, Tk.S(Tk.R6));
                }
                int y = noticesY;
                for (int i = 0; i < spec.Notices.Count; i++)
                {
                    Notice n = spec.Notices[i];
                    if (i > 0) y += Tk.S(6);
                    int h = Math.Max(Tk.S(16), Gfx.WrapH(n.Text, Tk.FBody, inner - Tk.S(14)));
                    if (n.Warning) Gfx.Icon(g, Tk.IcWarning, Tk.IconS, Tk.Warning, x - Tk.S(2), y + Tk.S(2));
                    else Gfx.Dot(g, Tk.T3, x + Tk.S(2), y + Tk.S(6), Tk.S(4));
                    Gfx.Wrap(g, n.Text, Tk.FBody, Tk.T2, x + Tk.S(14), y, inner - Tk.S(14), h + Tk.S(2));
                    y += h;
                }
            }
            catch (Exception ex) { Ui.Warn("diálogo: pintar", ex); }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (passive) return;
            try
            {
                // Foco inicial: en los diálogos de peligro, en "Cancelar"; en el resto, en la acción.
                FButton first = (spec.Kind == DialogKind.Danger || action == null || !action.Enabled) ? cancel : action;
                Ui.KeyboardMode = true;
                first.Focus();
                if (!fading) return;
                // Aparece en 120 ms. Si algo fallara, un temporizador de seguridad lo deja opaco: nunca puede quedar invisible.
                long start = Anim.Now;
                Timer safety = new Timer();
                safety.Interval = 400;
                safety.Tick += (s, a) => { safety.Stop(); safety.Dispose(); if (!IsDisposed && Opacity < 1.0) Opacity = 1.0; };
                safety.Start();
                Anim.Run(() =>
                {
                    if (IsDisposed) return false;
                    float t = (Anim.Now - start) / (float)Tk.MotionMs;
                    try { Opacity = Math.Min(1.0, Math.Max(0.05, t)); }
                    catch { Opacity = 1.0; return false; }
                    return t < 1f;
                });
            }
            catch (Exception ex) { Ui.Warn("diálogo: mostrar", ex); try { Opacity = 1.0; } catch { } }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) { e.Handled = true; Finish(-1); }
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Enter && !passive)
            {
                // Enter confirma en los diálogos estándar e informativos; en los de peligro nunca dispara la acción.
                if (spec.Kind == DialogKind.Standard && action != null && action.Enabled) { Finish(1); return true; }
                if (spec.Kind == DialogKind.Info) { Finish(0); return true; }
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) poll.Dispose();
            base.Dispose(disposing);
        }
    }
}
