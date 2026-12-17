using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace TweakLedger.UI
{
    internal enum BtnKind { Primary, Secondary, Ghost, Danger, DangerSolid, Link }

    internal enum BtnState { Normal, Hover, Pressed, Disabled }

    /// <summary>Aspecto de un interruptor en un instante (permite animar entre dos estados).</summary>
    internal struct ToggleLook
    {
        public Color Fill, Outline, Knob;
        public float KnobX, KnobD;

        public static ToggleLook For(bool on, bool staged, bool hover, bool pressed, bool disabled)
        {
            ToggleLook k = new ToggleLook();
            k.KnobX = on ? 26f : 10f;
            k.KnobD = on ? Tk.KnobOn : Tk.KnobOff;
            Color none = Color.FromArgb(0, 0, 0, 0);
            if (disabled)
            {
                k.Fill = on ? Tk.AccentDisabled : none;
                k.Outline = on ? none : Tk.BorderStrong;
                k.Knob = on ? Tk.T3 : Tk.T4;
            }
            else if (staged)
            {
                k.Fill = on ? Tk.A(Tk.Accent, Tk.AccentStagedA) : none;
                k.Outline = Tk.AccentText;
                k.Knob = on ? Tk.OnAccent : (hover ? Tk.T1 : Tk.AccentText);
            }
            else if (on)
            {
                k.Fill = pressed ? Tk.AccentPressed : (hover ? Tk.AccentHover : Tk.Accent);
                k.Outline = none;
                k.Knob = Tk.OnAccent;
            }
            else
            {
                k.Fill = pressed ? Tk.White(Tk.PressOverlayA) : none;
                k.Outline = hover ? Tk.T3 : Tk.BorderControl;
                k.Knob = hover ? Tk.T1 : Tk.T2;
            }
            return k;
        }

        public static ToggleLook Lerp(ToggleLook a, ToggleLook b, float t)
        {
            ToggleLook k = new ToggleLook();
            k.Fill = Tk.MixA(Zero(a.Fill, b.Fill), Zero(b.Fill, a.Fill), t);
            k.Outline = Tk.MixA(Zero(a.Outline, b.Outline), Zero(b.Outline, a.Outline), t);
            k.Knob = Tk.MixA(a.Knob, b.Knob, t);
            k.KnobX = a.KnobX + (b.KnobX - a.KnobX) * t;
            k.KnobD = a.KnobD + (b.KnobD - a.KnobD) * t;
            return k;
        }

        /// <summary>Un color totalmente transparente toma el tono del otro extremo, para que la mezcla no pase por el negro.</summary>
        private static Color Zero(Color c, Color other) { return c.A == 0 ? Color.FromArgb(0, other.R, other.G, other.B) : c; }
    }

    /// <summary>Pintores de componentes (visual-spec.md, sección 5), compartidos por controles y listas.</summary>
    internal static class Kit
    {
        // ------------------------------------------------------------------ 5.1 foco

        /// <summary>Anillo de foco del teclado: 2 px, a 2 px del control.</summary>
        public static void FocusRing(Graphics g, Rectangle r, float radius)
        {
            int o = Tk.S(Tk.FocusGap + Tk.FocusW);
            Gfx.StrokeRR(g, Tk.AccentText, Rectangle.Inflate(r, o, o), Tk.Sf(radius + 3), Tk.Sf(Tk.FocusW));
        }

        /// <summary>Foco de una fila: anillo por dentro.</summary>
        public static void FocusInside(Graphics g, Rectangle r)
        {
            Gfx.StrokeRR(g, Tk.AccentText, Rectangle.Inflate(r, -Tk.S(2), -Tk.S(2)), Tk.S(Tk.R6), Tk.Sf(Tk.FocusW));
        }

        // ------------------------------------------------------------------ 5.4 botones y enlaces

        public static Font ButtonFont(BtnKind kind)
        {
            return (kind == BtnKind.Primary || kind == BtnKind.DangerSolid) ? Tk.FLabel : Tk.FBody;
        }

        public static int ButtonPad(int height)
        {
            return Tk.S(height >= Tk.BtnL ? Tk.BtnPadL : (height >= Tk.BtnM ? Tk.BtnPadM : Tk.BtnPadS));
        }

        /// <summary>Ancho de un botón de texto para la altura dada (28, 32 o 40).</summary>
        public static int ButtonWidth(string text, BtnKind kind, int height)
        {
            if (kind == BtnKind.Link) return Gfx.W(text, Tk.FBody) + Tk.S(2);
            return Math.Max(Tk.S(Tk.BtnMinW), Gfx.W(text, ButtonFont(kind)) + 2 * ButtonPad(height));
        }

        public static void Button(Graphics g, Rectangle r, string text, BtnKind kind, BtnState st, bool focus, bool busy, float spin)
        {
            int rad = Tk.S(Tk.R6);
            Color fg = Tk.T1;
            bool off = st == BtnState.Disabled;
            switch (kind)
            {
                case BtnKind.Primary:
                case BtnKind.DangerSolid:
                    if (off) { Gfx.StrokeRR(g, Tk.BorderSubtle, r, rad); fg = Tk.T4; }
                    else
                    {
                        Color f;
                        if (kind == BtnKind.Primary) f = st == BtnState.Hover ? Tk.AccentHover : (st == BtnState.Pressed ? Tk.AccentPressed : Tk.Accent);
                        else f = st == BtnState.Hover ? Tk.DangerSolidHover : (st == BtnState.Pressed ? Tk.DangerSolidPressed : Tk.DangerSolid);
                        Gfx.FillRR(g, f, r, rad);
                        fg = Tk.OnAccent;
                    }
                    break;
                case BtnKind.Secondary:
                case BtnKind.Danger:
                    if (off) { Gfx.StrokeRR(g, Tk.BorderSubtle, r, rad); fg = Tk.T4; }
                    else if (kind == BtnKind.Secondary)
                    {
                        Gfx.FillRR(g, st == BtnState.Hover ? Tk.Hover : (st == BtnState.Pressed ? Tk.Pressed : Tk.Raised), r, rad);
                        Gfx.StrokeRR(g, st == BtnState.Normal ? Tk.BorderDefault : Tk.BorderStrong, r, rad);
                    }
                    else
                    {
                        Gfx.FillRR(g, Tk.Raised, r, rad);
                        if (st == BtnState.Hover) Gfx.FillRR(g, Tk.A(Tk.Danger, Tk.SubtleA), r, rad);
                        else if (st == BtnState.Pressed) Gfx.FillRR(g, Tk.A(Tk.Danger, Tk.DangerPressA), r, rad);
                        Gfx.StrokeRR(g, st == BtnState.Normal ? Tk.BorderDefault : Tk.A(Tk.Danger, Tk.DangerBorderA), r, rad);
                        fg = Tk.Danger;
                    }
                    break;
                case BtnKind.Ghost:
                    fg = Tk.T2;
                    if (off) fg = Tk.T4;
                    else if (st == BtnState.Hover) { Gfx.FillRR(g, Tk.White(Tk.HoverOverlayA), r, rad); fg = Tk.T1; }
                    else if (st == BtnState.Pressed) { Gfx.FillRR(g, Tk.White(Tk.PressOverlayA), r, rad); fg = Tk.T1; }
                    break;
                case BtnKind.Link:
                    fg = off ? Tk.T4 : (st == BtnState.Pressed ? Tk.T1 : Tk.AccentText);
                    if (focus) FocusRing(g, r, 1);
                    Gfx.Left(g, text, st == BtnState.Hover || st == BtnState.Pressed ? Tk.FBodyUnderline : Tk.FBody, fg, r.X, r.Y, r.Width + Tk.S(4), r.Height);
                    return;
            }
            if (focus) FocusRing(g, r, Tk.R6);
            Font font = ButtonFont(kind);
            if (busy)
            {
                int s = Tk.S(Tk.IconM), tw = Gfx.W(text, font);
                int sx = r.X + (r.Width - (s + Tk.S(8) + tw)) / 2;
                Spinner(g, new Rectangle(sx, r.Y + (r.Height - s) / 2, s, s), 2f, spin);
                Gfx.Left(g, text, font, fg, sx + s + Tk.S(8), r.Y, tw + Tk.S(4), r.Height);
            }
            else Gfx.Center(g, text, font, fg, r.X, r.Y, r.Width, r.Height);
        }

        /// <summary>Botón de icono (5.3): 32 o 28 px, sin contorno.</summary>
        public static void IconButton(Graphics g, Rectangle r, char glyph, int glyphPx, BtnState st, bool focus)
        {
            int rad = Tk.S(Tk.R6);
            Color fg = Tk.T2;
            if (st == BtnState.Disabled) fg = Tk.T4;
            else if (st == BtnState.Hover) { Gfx.FillRR(g, Tk.White(Tk.HoverOverlayA), r, rad); fg = Tk.T1; }
            else if (st == BtnState.Pressed) { Gfx.FillRR(g, Tk.White(Tk.PressOverlayA), r, rad); fg = Tk.T1; }
            if (focus) FocusRing(g, r, Tk.R6);
            Gfx.IconIn(g, glyph, glyphPx, fg, r);
        }

        // ------------------------------------------------------------------ 5.5 interruptor

        public static void Toggle(Graphics g, int x, int y, ToggleLook k)
        {
            int w = Tk.S(Tk.ToggleW), h = Tk.S(Tk.ToggleH);
            Rectangle r = new Rectangle(x, y, w, h);
            if (k.Fill.A > 0) Gfx.FillRR(g, k.Fill, r, h / 2f);
            if (k.Outline.A > 0) Gfx.StrokeRR(g, k.Outline, r, h / 2f);
            float d = Tk.Sf(k.KnobD);
            Gfx.Dot(g, k.Knob, x + Tk.Sf(k.KnobX) - d / 2f, y + (h - d) / 2f, d);
        }

        // ------------------------------------------------------------------ 5.6 casilla y 5.7 opción

        public static void Check(Graphics g, int x, int y, bool on, bool hover, bool pressed, bool disabled)
        {
            int s = Tk.S(Tk.Check);
            Rectangle r = new Rectangle(x, y, s, s);
            int rad = Tk.S(Tk.R4);
            if (!on)
            {
                if (pressed && !disabled) Gfx.FillRR(g, Tk.White(Tk.PressOverlayA), r, rad);
                Gfx.StrokeRR(g, disabled ? Tk.BorderStrong : (hover ? Tk.T2 : Tk.BorderControl), r, rad);
                return;
            }
            Gfx.FillRR(g, disabled ? Tk.BorderStrong : (pressed ? Tk.AccentPressed : (hover ? Tk.AccentHover : Tk.Accent)), r, rad);
            Gfx.CheckMark(g, disabled ? Tk.T3 : Tk.OnAccent, x, y, s);
        }

        public static void Radio(Graphics g, int x, int y, bool on, bool hover, bool disabled)
        {
            int s = Tk.S(Tk.Check);
            if (!on)
            {
                Gfx.Ring(g, disabled ? Tk.BorderStrong : (hover ? Tk.T2 : Tk.BorderControl), x, y, s, 1f);
                return;
            }
            Gfx.Dot(g, disabled ? Tk.BorderStrong : (hover ? Tk.AccentHover : Tk.Accent), x, y, s);
            float d = Tk.Sf(6f);
            Gfx.Dot(g, disabled ? Tk.T3 : Tk.OnAccent, x + (s - d) / 2f, y + (s - d) / 2f, d);
        }

        // ------------------------------------------------------------------ 5.10 etiqueta y nota

        public static int TagWidth(string text) { return Gfx.W(text, Tk.FCap) + Tk.S(Tk.TagPadX) * 2; }

        public static void Tag(Graphics g, string text, Tone tone, int x, int y)
        {
            int w = TagWidth(text), h = Tk.S(Tk.TagH);
            Color fill = Tk.White(Tk.HoverOverlayA), fg = Tk.T2;
            if (tone == Tone.Accent) { fill = Tk.A(Tk.Accent, Tk.AccentSubtleA); fg = Tk.AccentText; }
            else if (tone != Tone.Neutral) { fg = Tk.ToneColor(tone); fill = Tk.A(fg, Tk.SubtleA); }
            Gfx.FillRR(g, fill, new Rectangle(x, y, w, h), Tk.S(Tk.R4));
            Gfx.Center(g, text, Tk.FCap, fg, x, y, w, h);
        }

        public static int NoteWidth(string text) { return Gfx.W(text, Tk.FCap) + Tk.S(2); }

        public static void Note(Graphics g, string text, Tone tone, int x, int y, int h)
        {
            Gfx.Left(g, text, Tk.FCap, Tk.ToneColor(tone), x, y, NoteWidth(text) + Tk.S(2), h);
        }

        // ------------------------------------------------------------------ 5.9 segmentado en caja

        public static int SegWidth(string[] labels)
        {
            int m = Tk.S(Tk.SegMinW);
            foreach (string s in labels) m = Math.Max(m, Gfx.W(s, Tk.FCap) + Tk.S(Tk.SegPad));
            return m;
        }

        public static int SegmentedWidth(string[] labels) { return SegWidth(labels) * labels.Length + Tk.S(4); }

        /// <summary>action[i] = el segmento hace que TweakLedger actúe (se marca con el acento).</summary>
        public static void Segmented(Graphics g, int x, int y, string[] labels, bool[] action, int sel, int hover, bool pressed, bool disabled)
        {
            int segW = SegWidth(labels), h = Tk.S(Tk.SegH), n = labels.Length;
            Rectangle box = new Rectangle(x, y, n * segW + Tk.S(4), h);
            Gfx.FillRR(g, Tk.Canvas, box, Tk.S(Tk.R6));
            Gfx.StrokeRR(g, disabled ? Tk.BorderSubtle : Tk.BorderDefault, box, Tk.S(Tk.R6));
            for (int i = 0; i < n; i++)
            {
                int sx = x + Tk.S(2) + i * segW;
                Rectangle seg = new Rectangle(sx, y + Tk.S(2), segW, Tk.S(Tk.SegThumbH));
                Color fg = Tk.T3;
                if (i == sel)
                {
                    bool act = action != null && i < action.Length && action[i];
                    Gfx.FillRR(g, disabled ? Tk.BorderSubtle : (act ? Tk.A(Tk.Accent, Tk.AccentThumbA) : Tk.Pressed), seg, Tk.S(Tk.R4));
                    fg = Tk.T1;
                }
                else if (i == hover && !disabled)
                {
                    Gfx.FillRR(g, Tk.White(pressed ? Tk.PressOverlayA : Tk.HoverOverlayA), seg, Tk.S(Tk.R4));
                    fg = Tk.T1;
                }
                if (disabled) fg = Tk.T4;
                Gfx.Center(g, labels[i], Tk.FCap, fg, sx, y, segW, h);
            }
        }

        // ------------------------------------------------------------------ 5.11 contenedor, superficies flotantes

        public static void Container(Graphics g, Rectangle r) { Container(g, r, Tk.Surface, Tk.BorderDefault); }

        public static void Container(Graphics g, Rectangle r, Color fill, Color outline)
        {
            Gfx.FillRR(g, fill, r, Tk.S(Tk.R10));
            Gfx.StrokeRR(g, outline, r, Tk.S(Tk.R10));
        }

        /// <summary>Tarjeta en estado activo: tinte de acento sobre la superficie y contorno de acento.</summary>
        public static void ContainerActive(Graphics g, Rectangle r)
        {
            Gfx.FillRR(g, Tk.Surface, r, Tk.S(Tk.R10));
            Gfx.FillRR(g, Tk.A(Tk.Accent, Tk.AccentTintA), r, Tk.S(Tk.R10));
            Gfx.StrokeRR(g, Tk.A(Tk.Accent, Tk.AccentBorderA), r, Tk.S(Tk.R10));
        }

        /// <summary>Superficie flotante: sombra de tres trazos, relleno elevado y contorno fuerte.</summary>
        public static void Floating(Graphics g, Rectangle r, int radius, int[] shadow)
        {
            int rad = Tk.S(radius);
            for (int i = 0; i < shadow.Length; i++)
                Gfx.StrokeRR(g, Tk.Black(shadow[i]), Rectangle.Inflate(r, i + 1, i + 1), rad + i + 1);
            Gfx.FillRR(g, Tk.Raised, r, rad);
            Gfx.StrokeRR(g, Tk.BorderStrong, r, rad);
        }

        // ------------------------------------------------------------------ 5.22 espera y 5.27 esqueleto

        /// <summary>Anillo con un arco de 90° que gira. phase: 0..1.</summary>
        public static void Spinner(Graphics g, Rectangle r, float stroke, float phase)
        {
            float pw = Tk.Sf(stroke);
            RectangleF b = new RectangleF(r.X + pw / 2f, r.Y + pw / 2f, r.Width - pw, r.Height - pw);
            using (Pen p = new Pen(Tk.BorderDefault, pw)) g.DrawEllipse(p, b);
            using (Pen p = new Pen(Tk.AccentText, pw))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawArc(p, b, phase * 360f - 90f, 90f);
            }
        }

        public static float SpinPhase()
        {
            if (Ui.Static) return 0.1f;
            return (Anim.Now % Tk.SpinnerTurnMs) / (float)Tk.SpinnerTurnMs;
        }

        public static void Bone(Graphics g, int x, int y, int w, int h, int radius)
        {
            Gfx.FillRR(g, Tk.Hover, new Rectangle(x, y, w, h), Tk.S(radius));
        }

        public static void ScrollThumb(Graphics g, Rectangle r, bool hover, bool drag)
        {
            if (r.IsEmpty) return;
            Gfx.FillRR(g, Tk.White(drag ? Tk.ScrollDragA : (hover ? Tk.ScrollHoverA : Tk.ScrollIdleA)), r, r.Width / 2f);
        }
    }
}
