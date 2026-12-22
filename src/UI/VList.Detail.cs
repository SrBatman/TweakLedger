using System;
using System.Collections.Generic;
using System.Drawing;
using TweakLedger.Core;

namespace TweakLedger.UI
{
    internal sealed partial class VList
    {
        /// <summary>Mide (g == null) o pinta el detalle desplegado (visual-spec 5.11). Devuelve su alto total.</summary>
        private int DetailPass(Graphics g, Row r, int index, int x, int top, int w)
        {
            int y = top + Tk.S(Tk.DetailTop);
            int line = Tk.S(16);
            bool any = false;
            DKind prev = DKind.Para;
            if (r.Details != null)
            {
                int echo = -1;   // -1 sin calcular, 0 la segunda línea sale recortada, 1 cabe entera
                // La columna de los nombres es la de siempre, o más ancha si alguno no cabe (hay idiomas más largos).
                int kw = Tk.S(Tk.DetailKeyW);
                foreach (Detail d in r.Details) if (d.Kind == DKind.KeyValue) kw = Math.Max(kw, Gfx.W(d.A, Tk.FCap) + Tk.S(8));
                kw = Math.Min(kw, w / 3);
                foreach (Detail d in r.Details)
                {
                    // El párrafo que repite la segunda línea de la fila solo hace falta cuando esa línea sale recortada, o cuando la
                    // traducción dice en dos frases lo que en español es una: la fila enseña solo la primera.
                    if (d.Echo)
                    {
                        if (echo < 0) echo = Lang.T(d.A) == Lang.T(r.Sub) && SubFits(r) ? 1 : 0;
                        if (echo == 1) continue;
                    }
                    if (any) y += Tk.S(prev == DKind.Heading ? 4 : (d.Kind == DKind.Step && prev == DKind.Step ? 6 : Tk.DetailGap));
                    switch (d.Kind)
                    {
                        case DKind.Heading:
                            if (g != null) Gfx.Left(g, d.A, Tk.FCap, Tk.T3, x, y, w, line);
                            y += line;
                            break;
                        case DKind.Para:
                            {
                                int h = Math.Max(line, Gfx.WrapH(d.A, Tk.FBody, w));
                                if (g != null) Gfx.Wrap(g, d.A, Tk.FBody, d.Tone == Tone.Neutral ? Tk.T2 : Tk.ToneColor(d.Tone), x, y, w, h + Tk.S(2));
                                y += h;
                                break;
                            }
                        case DKind.Facts:
                            if (g != null)
                            {
                                int fx = x;
                                for (int k = 0; k < d.Parts.Count; k++)
                                {
                                    string t = d.Parts[k].Key;
                                    int pw = Gfx.W(t, Tk.FCap);
                                    Gfx.Left(g, t, Tk.FCap, Tk.ToneColor(d.Parts[k].Value), fx, y, pw + Tk.S(2), line);
                                    fx += pw;
                                    if (k < d.Parts.Count - 1) fx += Gfx.MidDot(g, Tk.FCap, Tk.T3, fx, y, line);
                                }
                            }
                            y += line;
                            break;
                        case DKind.KeyValue:
                            {
                                List<string> lines = Gfx.MonoWrap(Lang.T(d.B), w - kw);
                                if (g != null)
                                {
                                    Gfx.Left(g, d.A, Tk.FCap, Tk.T3, x, y, kw - Tk.S(6), line);
                                    for (int k = 0; k < lines.Count; k++) Gfx.Raw(g, lines[k], Tk.FMono, Tk.T2, x + kw, y + k * line, w - kw + Tk.S(4), line);
                                }
                                y += Math.Max(1, lines.Count) * line;
                                break;
                            }
                        case DKind.Well:
                            {
                                int n = d.Pairs == null ? 0 : d.Pairs.Count;
                                int bh = n * line + Tk.S(16);
                                if (g != null)
                                {
                                    Rectangle box = new Rectangle(x, y, w, bh);
                                    Gfx.FillRR(g, Tk.Canvas, box, Tk.S(Tk.R6));
                                    Gfx.StrokeRR(g, Tk.BorderSubtle, box, Tk.S(Tk.R6));
                                    int keyW = 0;
                                    for (int k = 0; k < n; k++) keyW = Math.Max(keyW, Gfx.W(d.Pairs[k][0], Tk.FMono));
                                    keyW = Math.Min(keyW + Tk.S(16), w / 2);
                                    for (int k = 0; k < n; k++)
                                    {
                                        int ly = y + Tk.S(8) + k * line;
                                        Gfx.Left(g, d.Pairs[k][0], Tk.FMono, Tk.T3, x + Tk.S(12), ly, keyW - Tk.S(8), line);
                                        Gfx.Left(g, d.Pairs[k][1], Tk.FMono, Tk.T2, x + Tk.S(12) + keyW, ly, w - Tk.S(24) - keyW, line);
                                    }
                                }
                                y += bh;
                                break;
                            }
                        case DKind.Step:
                            {
                                int nw = Tk.S(20);
                                int h = Math.Max(line, Gfx.WrapH(d.B, Tk.FBody, w - nw));
                                if (g != null)
                                {
                                    Gfx.Left(g, d.A + ".", Tk.FBody, Tk.T3, x, y, nw, line);
                                    Gfx.Wrap(g, d.B, Tk.FBody, Tk.T2, x + nw, y, w - nw, h + Tk.S(2));
                                }
                                y += h;
                                break;
                            }
                    }
                    any = true;
                    prev = d.Kind;
                }
            }
            if (r.Links != null && r.Links.Count > 0)
            {
                if (any) y += Tk.S(Tk.DetailGap);
                int lh = Tk.S(20), lx = x;
                foreach (RowAction a in r.Links)
                {
                    int lw = Kit.ButtonWidth(a.Text, BtnKind.Link, 0);
                    // El enlace que no cabe en la línea pasa a la siguiente (se mide igual que se pinta).
                    if (lx > x && lx + lw > x + w) { lx = x; y += lh + Tk.S(8); }
                    if (g != null)
                    {
                        Rectangle lr = new Rectangle(lx, y, lw, lh);
                        bool lHot = IsHot(index, ZKind.Link, a.Key, 0);
                        BtnState st = lHot && IsDown(index, ZKind.Link, a.Key, 0) ? BtnState.Pressed : (lHot ? BtnState.Hover : BtnState.Normal);
                        Kit.Button(g, lr, a.Text, BtnKind.Link, st, IsFocus(index, a.Key), false, 0f);
                        AddZone(index, ZKind.Link, a.Key, 0, Rectangle.Inflate(lr, Tk.S(4), Tk.S(6)), true, null);
                    }
                    lx += lw + Tk.S(16);
                }
                y += lh;
            }
            y += Tk.S(Tk.DetailBottom);
            return y - top;
        }

        /// <summary>Fila compacta de las listas de los diálogos (visual-spec 5.12 fila 13 y 5.24).</summary>
        private void PaintEmbeddedItem(Graphics g, Row r, int i, int y)
        {
            int x0 = colX, cw = colW;
            if (!string.IsNullOrEmpty(r.Sub))
            {
                if (r.Glyph != '\0') Gfx.Icon(g, r.Glyph, Tk.IconM, Tk.ToneColor(r.GlyphTone), x0 + Tk.S(12), y + Tk.S(6));
                Gfx.Left(g, r.Title, Tk.FBody, Tk.T1, x0 + Tk.S(36), y + Tk.S(5), cw - Tk.S(52), Tk.S(16));
                Gfx.Left(g, r.Sub, Tk.FCap, Tk.T3, x0 + Tk.S(36), y + Tk.S(23), cw - Tk.S(52), Tk.S(16));
                return;
            }
            int right = x0 + cw - Tk.S(14);
            if (r.Tags != null && r.Tags.Count > 0)
            {
                int w = Kit.TagWidth(r.Tags[0].Text);
                Kit.Tag(g, r.Tags[0].Text, r.Tags[0].Tone, right - w, y + (r.H - Tk.S(Tk.TagH)) / 2);
                right -= w + Tk.S(8);
            }
            int tx = x0 + Tk.S(24);
            if (r.Clickable)
            {
                int lw = Kit.ButtonWidth(r.Title, BtnKind.Link, 0);
                bool lHot = IsHot(i, ZKind.Row, null, 0);
                Kit.Button(g, new Rectangle(tx, y, lw, r.H), r.Title, BtnKind.Link, lHot ? BtnState.Hover : BtnState.Normal, false, false, 0f);
                AddZone(i, ZKind.Row, null, 0, new Rectangle(x0, y, cw, r.H), true, null);
                if (focusRow == i && ShowFocus) Kit.FocusInside(g, new Rectangle(x0 + Tk.S(12), y, cw - Tk.S(24), r.H));
            }
            else Gfx.Left(g, r.Title, Tk.FBody, Tk.T1, tx, y, right - tx, r.H);
        }

        private BtnState ZoneState(int i, string id, bool enabled)
        {
            if (!enabled) return BtnState.Disabled;
            bool h = IsHot(i, ZKind.Custom, id, 0);
            return h && IsDown(i, ZKind.Custom, id, 0) ? BtnState.Pressed : (h ? BtnState.Hover : BtnState.Normal);
        }

        /// <summary>Cabecera de sección (5.13): etiqueta, contador y, a la derecha, texto, enlace, botón S o botón de icono.</summary>
        private void PaintGroup(Graphics g, Row r, int i, int y)
        {
            int x0 = colX, cw = colW, h = r.MainH;
            if (Embedded)
            {
                Gfx.Left(g, r.Title, Tk.FLabel, Tk.T2, x0 + Tk.S(12), y, cw - Tk.S(24), h);
                return;
            }
            int tw = Gfx.W(r.Title, Tk.FLabel);
            Gfx.Left(g, r.Title, Tk.FLabel, Tk.T2, x0, y, tw + Tk.S(4), h);
            if (!string.IsNullOrEmpty(r.Count)) Gfx.Left(g, r.Count, Tk.FCap, Tk.T3, x0 + tw + Tk.S(8), y + Tk.S(1), cw / 2, h);
            int right = x0 + cw;
            bool on = !locked && !r.Disabled;
            if (r.Icon != '\0')
            {
                int s = Tk.S(Tk.BtnS);
                Rectangle ir = new Rectangle(right - s, y + (h - s) / 2, s, s);
                Kit.IconButton(g, ir, r.Icon, Tk.IconM, ZoneState(i, "icon", !locked), IsFocus(i, "icon"));
                AddZone(i, ZKind.Custom, "icon", 0, ir, !locked, r.IconTip);
                right = ir.X - Tk.S(8);
            }
            if (!string.IsNullOrEmpty(r.Button))
            {
                int bh = Tk.S(Tk.BtnS), bw = Kit.ButtonWidth(r.Button, r.ButtonKind, Tk.BtnS);
                Rectangle br = new Rectangle(right - bw, y + (h - bh) / 2, bw, bh);
                Kit.Button(g, br, r.Button, r.ButtonKind, ZoneState(i, "button", on), IsFocus(i, "button"), false, 0f);
                AddZone(i, ZKind.Custom, "button", 0, Rectangle.Inflate(br, 0, Tk.S(2)), on, r.Tip);
                right = br.X - Tk.S(12);
            }
            if (!string.IsNullOrEmpty(r.Link))
            {
                int lw = Kit.ButtonWidth(r.Link, BtnKind.Link, 0);
                Rectangle lr = new Rectangle(right - lw, y + (h - Tk.S(20)) / 2, lw, Tk.S(20));
                Kit.Button(g, lr, r.Link, BtnKind.Link, ZoneState(i, "link", on), IsFocus(i, "link"), false, 0f);
                AddZone(i, ZKind.Custom, "link", 0, Rectangle.Inflate(lr, Tk.S(4), Tk.S(6)), on, null);
                right = lr.X - Tk.S(12);
            }
            if (!string.IsNullOrEmpty(r.Right))
            {
                int rw = Gfx.W(r.Right, Tk.FCap) + Tk.S(2);
                Gfx.Right(g, r.Right, Tk.FCap, Tk.T3, right - rw, y + Tk.S(1), rw, h);
            }
        }

        /// <summary>Línea desplegable (5.14).</summary>
        private void PaintDisclosure(Graphics g, Row r, int i, int y)
        {
            int x0 = colX;
            bool hotRow = IsHot(i, ZKind.Row, null, 0);
            int s = Tk.S(Tk.IconS);
            Gfx.Icon(g, r.Open ? Tk.IcChevronDown : Tk.IcChevronRight, Tk.IconS, hotRow ? Tk.T1 : Tk.T3, x0, y + (r.H - s) / 2);
            int lw = Gfx.W(r.Title, Tk.FRow);
            Gfx.Left(g, r.Title, Tk.FRow, hotRow ? Tk.T1 : Tk.T2, x0 + Tk.S(20), y, colW - Tk.S(20), r.H);
            AddZone(i, ZKind.Row, null, 0, new Rectangle(x0, y, colW, r.H), true, null);
            if (focusRow == i && ShowFocus)
                Gfx.StrokeRR(g, Tk.AccentText, new Rectangle(x0 - Tk.S(6), y + Tk.S(4), lw + Tk.S(34), r.H - Tk.S(8)), Tk.S(Tk.R6), Tk.Sf(Tk.FocusW));
        }

        /// <summary>Fila de esqueleto (5.27): tres barras estáticas dentro del contenedor real.</summary>
        private void PaintSkeleton(Graphics g, Row r, int y)
        {
            int x0 = colX, cw = colW;
            Kit.Bone(g, x0 + Tk.S(16), y + Tk.S(14), Tk.S(180), Tk.S(10), Tk.R4);
            Kit.Bone(g, x0 + Tk.S(16), y + Tk.S(34), Math.Min(Tk.S(320), cw - Tk.S(140)), Tk.S(8), Tk.R4);
            int right = x0 + cw - Tk.S(Tk.RowPadX) - (ChevronSlot ? Tk.S(Tk.IconS + Tk.ChevronGap) : 0);
            Kit.Bone(g, right - Tk.S(Tk.ToggleW), y + (r.H - Tk.S(Tk.ToggleH)) / 2, Tk.S(Tk.ToggleW), Tk.S(Tk.ToggleH), 10);
            if (!r.Last) Gfx.HLine(g, Tk.BorderSubtle, x0 + 1, x0 + cw - 1, y + r.H - 1);
        }

        /// <summary>Estado vacío o de error (5.27): icono, frase y un botón opcional, centrados en un contenedor.</summary>
        private void PaintEmpty(Graphics g, Row r, int i, int y)
        {
            int x0 = colX, cw = colW;
            Kit.Container(g, new Rectangle(x0, y, cw, r.H));
            int textW = Math.Min(cw - Tk.S(48), Tk.S(380));
            int textH = Math.Min(Gfx.WrapH(r.Title, Tk.FBody, textW), Tk.S(34));
            bool btn = !string.IsNullOrEmpty(r.Button);
            int total = Tk.S(Tk.IconL) + Tk.S(12) + textH + (btn ? Tk.S(16) + Tk.S(Tk.BtnM) : 0);
            int cy = y + (r.H - total) / 2;
            Gfx.Icon(g, r.Glyph, Tk.IconL, r.IsError ? Tk.Warning : Tk.T3, x0 + (cw - Tk.S(Tk.IconL)) / 2, cy);
            cy += Tk.S(Tk.IconL) + Tk.S(12);
            Gfx.WrapCenter(g, r.Title, Tk.FBody, r.IsError ? Tk.T1 : Tk.T2, x0 + (cw - textW) / 2, cy, textW, textH + Tk.S(2));
            cy += textH + Tk.S(16);
            if (!btn) return;
            int bw = Kit.ButtonWidth(r.Button, BtnKind.Secondary, Tk.BtnM);
            Rectangle br = new Rectangle(x0 + (cw - bw) / 2, cy, bw, Tk.S(Tk.BtnM));
            Kit.Button(g, br, r.Button, BtnKind.Secondary, ZoneState(i, "empty", true), IsFocus(i, "empty"), false, 0f);
            AddZone(i, ZKind.Custom, "empty", 0, br, true, null);
        }
    }
}
