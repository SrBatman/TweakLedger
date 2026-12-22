using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace TweakLedger.UI
{
    internal sealed partial class VList
    {
        protected override void Render(Graphics g)
        {
            zones.Clear();
            spinWanted = false;
            if (rows.Count > 0)
            {
                int first = FirstVisible();
                if (!Embedded) PaintContainers(g, first);
                for (int i = first; i < rows.Count; i++)
                {
                    Row r = rows[i];
                    int y = r.Y - scroll;
                    if (y >= Height) break;
                    try
                    {
                        switch (r.Kind)
                        {
                            case RowKind.Item:
                                if (Embedded) PaintEmbeddedItem(g, r, i, y); else PaintItem(g, r, i, y);
                                break;
                            case RowKind.Group: PaintGroup(g, r, i, y); break;
                            case RowKind.Disclosure: PaintDisclosure(g, r, i, y); break;
                            case RowKind.Note: Gfx.Wrap(g, r.Title, Tk.FCap, Tk.T3, colX, y, colW, r.H + Tk.S(2)); break;
                            case RowKind.Skeleton: PaintSkeleton(g, r, y); break;
                            case RowKind.Empty: PaintEmpty(g, r, i, y); break;
                            case RowKind.Block:
                                if (r.Draw != null)
                                {
                                    im.G = g;
                                    im.RowIndex = i;
                                    r.Draw(im, new Rectangle(colX, y, colW, r.H));
                                }
                                break;
                        }
                    }
                    catch (Exception ex) { Ui.Warn("lista: fila " + (r.Id ?? r.Kind.ToString()), ex); }
                }
            }
            Rectangle t = ThumbRect();
            if (!t.IsEmpty)
            {
                int lane = Tk.S(Tk.ScrollLaneW);
                AddZone(-1, ZKind.Lane, null, 0, new Rectangle(Width - lane, 0, lane, Height), true, null);
                AddZone(-1, ZKind.Thumb, null, 0, new Rectangle(Width - lane, t.Y, lane, t.Height), true, null);
                Kit.ScrollThumb(g, t, hasHot && hot.Kind == ZKind.Thumb, dragging);
            }
            if (spinWanted) EnsureSpin();
            if (rehit)
            {
                rehit = false;
                if (IsHandleCreated && !Ui.Static) BeginInvoke((Action)Rehit);
            }
        }

        private int FirstVisible()
        {
            int lo = 0, hi = rows.Count - 1, ans = 0;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                if (rows[mid].Y + rows[mid].H - scroll > 0) { ans = mid; hi = mid - 1; }
                else lo = mid + 1;
            }
            return ans;
        }

        /// <summary>Un contenedor por cada tramo de filas seguidas.</summary>
        private void PaintContainers(Graphics g, int first)
        {
            int i = first;
            while (i > 0 && InRun(rows[i]) && !rows[i].First) i--;
            while (i < rows.Count && rows[i].Y - scroll < Height)
            {
                if (rows[i].First)
                {
                    int j = i;
                    while (j < rows.Count - 1 && !rows[j].Last) j++;
                    int top = rows[i].Y - scroll, bottom = rows[j].Y + rows[j].H - scroll;
                    if (bottom > 0) Kit.Container(g, new Rectangle(colX, top, colW, bottom - top));
                    i = j + 1;
                }
                else i++;
            }
        }

        private int TextX(Row r) { return colX + Tk.S(Tk.RowPadX) + (r.Lead != Lead.None ? Tk.S(Tk.Check + Tk.RowLeadGap) : 0); }

        private int DetailWidth(Row r) { return Math.Max(Tk.S(160), Math.Min(Tk.S(Tk.DetailMaxW), colX + colW - Tk.S(Tk.RowPadX) - TextX(r))); }

        /// <summary>
        /// Ancho que le queda al título y a la segunda línea de una fila. Es la misma cuenta que hace PaintItem, pero sin pintar,
        /// para que la medida (Reflow) y el pintado decidan igual si la segunda línea cabe entera.
        /// </summary>
        private int TextWidth(Row r)
        {
            int textX = colX + Tk.S(Tk.RowPadX);
            if (r.Lead == Lead.Check || r.Lead == Lead.Glyph) textX += Tk.S(Tk.Check) + Tk.S(Tk.RowLeadGap);
            int right = colX + colW - Tk.S(Tk.RowPadX);
            if (ChevronSlot) right -= Tk.S(Tk.IconS) + Tk.S(Tk.ChevronGap);
            int gap = Tk.S(Tk.ControlGap);
            bool noteUsed = false;
            if (r.Busy) right -= Tk.S(Tk.ToggleW) + gap;
            else
            {
                switch (r.Trail)
                {
                    case Trail.Toggle:
                    case Trail.Mark:
                    case Trail.Lock:
                        right -= Tk.S(Tk.ToggleW) + gap;
                        break;
                    case Trail.Segmented:
                        right -= Kit.SegmentedWidth(r.Segs) + gap;
                        break;
                    case Trail.Button:
                        right -= Kit.ButtonWidth(r.Button, r.ButtonKind, Tk.BtnS) + gap;
                        break;
                    case Trail.Size:
                        noteUsed = string.IsNullOrEmpty(r.Size) && !string.IsNullOrEmpty(r.Note);
                        right -= Tk.S(Tk.SizeSlotW) + gap;
                        break;
                }
            }
            if (!string.IsNullOrEmpty(r.Fact)) right -= Gfx.W(r.Fact, Tk.FBody) + Tk.S(2) + gap;
            if (!noteUsed && !string.IsNullOrEmpty(r.Note)) right -= Kit.NoteWidth(r.Note) + Tk.S(Tk.TagGap);
            if (r.Tags != null)
            {
                int n = r.Tags.Count, total = 0;
                for (int k = 0; k < n; k++) total += Kit.TagWidth(r.Tags[k].Text) + Tk.S(Tk.TagGap);
                while (n > 0 && right - total - Tk.S(16) - textX < Tk.S(200))
                {
                    n--;
                    total -= Kit.TagWidth(r.Tags[n].Text) + Tk.S(Tk.TagGap);
                }
                right -= total;
            }
            return Math.Max(Tk.S(40), right - Tk.S(16) - textX);
        }

        /// <summary>True si la segunda línea de la fila se lee entera (no acaba en puntos suspensivos ni la sustituye un error).</summary>
        private bool SubFits(Row r)
        {
            if (string.IsNullOrEmpty(r.Sub) || !string.IsNullOrEmpty(r.Error) || !string.IsNullOrEmpty(r.SubTail)) return false;
            return Gfx.W(r.Sub, Tk.FBody) + Tk.S(2) <= TextWidth(r);
        }

        /// <summary>
        /// Lo que crece la fila para escribir la segunda línea en dos cuando no cabe en una. Solo las que no se despliegan: en las
        /// demás, el texto entero ya está en el detalle.
        /// </summary>
        private int SubExtra(Row r)
        {
            if (r.Expandable || string.IsNullOrEmpty(r.Sub) || !string.IsNullOrEmpty(r.Error) || !string.IsNullOrEmpty(r.SubTail)) return 0;
            return Gfx.FitExtra(r.Sub, Tk.FBody, TextWidth(r) - Tk.S(2));
        }

        private void FillRowBg(Graphics g, Row r, int y, Color c)
        {
            int top = y + (r.First ? 1 : 0);
            int bottom = y + r.MainH - (r.Expanded ? 0 : 1);
            float rad = Tk.S(Tk.R10) - 1f;
            using (GraphicsPath p = Gfx.RRPartial(colX + 1, top, colW - 2, bottom - top, rad, r.First, r.Last && !r.Expanded))
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        private void PaintItem(Graphics g, Row r, int i, int y)
        {
            int x0 = colX, cw = colW, mainH = r.MainH;
            bool two = !string.IsNullOrEmpty(r.Sub) || !string.IsNullOrEmpty(r.Error);
            bool rowHot = !r.Static && RowHot(i);
            bool off = r.Disabled || locked;
            bool rowAct = !r.Static && (r.Expandable || r.Clickable || (r.Lead == Lead.Check && !off));

            if (rowHot)
            {
                bool pressed = rowAct && IsDown(i, ZKind.Row, null, 0) && IsHot(i, ZKind.Row, null, 0);
                FillRowBg(g, r, y, pressed ? Tk.Hover : Tk.Raised);
            }
            if (!r.Last) Gfx.HLine(g, Tk.BorderSubtle, x0 + 1, x0 + cw - 1, y + r.H - 1);
            if (r.Staged) Gfx.FillRR(g, Tk.Accent, x0 + 1, y + (mainH - Tk.S(20)) / 2f, Tk.S(3), Tk.S(20), Tk.Sf(1.5f));
            AddZone(i, ZKind.Row, null, 0, new Rectangle(x0, y, cw, mainH), rowAct, null);

            int cy = y + mainH / 2;
            int left = x0 + Tk.S(Tk.RowPadX);
            int s16 = Tk.S(Tk.Check);
            if (r.Lead == Lead.Check)
            {
                bool cHot = !off && (IsHot(i, ZKind.Check, null, 0) || (!r.Expandable && !r.Clickable && IsHot(i, ZKind.Row, null, 0)));
                Kit.Check(g, left, cy - s16 / 2, r.Checked, cHot, cHot && hasDown && down.Row == i, off);
                if (r.Expandable || r.Clickable)
                    AddZone(i, ZKind.Check, null, 0, new Rectangle(x0, y, left + s16 + Tk.S(8) - x0, mainH), !off, r.Tip);
                left += s16 + Tk.S(Tk.RowLeadGap);
            }
            else if (r.Lead == Lead.Glyph)
            {
                Gfx.Icon(g, r.Glyph, Tk.IconM, Tk.ToneColor(r.GlyphTone), left, cy - s16 / 2);
                left += s16 + Tk.S(Tk.RowLeadGap);
            }
            int textX = left;

            // de derecha a izquierda: flecha, control, dato, nota, etiquetas
            int right = x0 + cw - Tk.S(Tk.RowPadX);
            if (ChevronSlot)
            {
                int s12 = Tk.S(Tk.IconS);
                if (r.Expandable) Gfx.Icon(g, r.Expanded ? Tk.IcChevronUp : Tk.IcChevronDown, Tk.IconS, rowHot ? Tk.T2 : Tk.T3, right - s12, cy - s12 / 2);
                else if (r.Clickable) Gfx.Icon(g, Tk.IcChevronRight, Tk.IconS, rowHot ? Tk.T1 : Tk.T3, right - s12, cy - s12 / 2);
                right -= s12 + Tk.S(Tk.ChevronGap);
            }
            bool noteUsed;
            right = PaintControl(g, r, i, y, cy, right, off, out noteUsed);
            if (!string.IsNullOrEmpty(r.Fact))
            {
                int w = Gfx.W(r.Fact, Tk.FBody) + Tk.S(2);
                Gfx.Right(g, r.Fact, Tk.FBody, Tk.T2, right - w, y, w, mainH);
                right -= w + Tk.S(Tk.ControlGap);
            }
            if (!noteUsed && !string.IsNullOrEmpty(r.Note))
            {
                int w = Kit.NoteWidth(r.Note);
                Kit.Note(g, r.Note, r.NoteTone, right - w, y, mainH);
                right -= w + Tk.S(Tk.TagGap);
            }
            if (r.Tags != null)
            {
                int n = r.Tags.Count, total = 0;
                for (int k = 0; k < n; k++) total += Kit.TagWidth(r.Tags[k].Text) + Tk.S(Tk.TagGap);
                while (n > 0 && right - total - Tk.S(16) - textX < Tk.S(200))
                {
                    n--;
                    total -= Kit.TagWidth(r.Tags[n].Text) + Tk.S(Tk.TagGap);
                }
                int tagY = cy - Tk.S(Tk.TagH) / 2;
                for (int k = n - 1; k >= 0; k--)
                {
                    int w = Kit.TagWidth(r.Tags[k].Text);
                    Kit.Tag(g, r.Tags[k].Text, r.Tags[k].Tone, right - w, tagY);
                    right -= w + Tk.S(Tk.TagGap);
                }
            }
            int textW = Math.Max(Tk.S(40), right - Tk.S(16) - textX);
            // En el modo de capturas se comprueba que la medida sin pintar (TextWidth) reparte la fila igual que este método.
            if (Ui.Static && TextWidth(r) != textW)
                Ui.Warn("lista: medida del texto de la fila " + (r.Id ?? r.Title), new InvalidOperationException(TextWidth(r) + " px medidos y " + textW + " px pintados"));
            PaintTexts(g, r, i, y, textX, textW, two);
            if (focusRow == i && focusId == null && ShowFocus) Kit.FocusInside(g, new Rectangle(x0, y, cw, mainH));
            if (r.Expanded) DetailPass(g, r, i, textX, y + mainH, DetailWidth(r));
        }

        /// <summary>Pinta lo que ocupa el hueco de control y devuelve el nuevo borde derecho libre.</summary>
        private int PaintControl(Graphics g, Row r, int i, int y, int cy, int right, bool off, out bool noteUsed)
        {
            noteUsed = false;
            int tw = Tk.S(Tk.ToggleW), th = Tk.S(Tk.ToggleH), s16 = Tk.S(Tk.IconM), gap = Tk.S(Tk.ControlGap);
            if (r.Busy)
            {
                Kit.Spinner(g, new Rectangle(right - tw + (tw - s16) / 2, cy - s16 / 2, s16, s16), 2f, Spin());
                return right - tw - gap;
            }
            switch (r.Trail)
            {
                case Trail.Toggle:
                    {
                        Rectangle slot = new Rectangle(right - tw, cy - th / 2, tw, th);
                        bool tHot = !off && IsHot(i, ZKind.Toggle, null, 0);
                        ToggleLook look = ToggleLook.For(r.On, r.Staged, tHot, tHot && IsDown(i, ZKind.Toggle, null, 0), off);
                        if (r.AnimStart >= 0)
                            look = ToggleLook.Lerp(r.AnimFrom, look, Anim.EaseOut((Anim.Now - r.AnimStart) / (float)Tk.MotionMs));
                        Kit.Toggle(g, slot.X, slot.Y, look);
                        AddZone(i, ZKind.Toggle, null, 0, Rectangle.Inflate(slot, Tk.S(6), Tk.S(6)), !off, r.Tip);
                        return slot.X - gap;
                    }
                case Trail.Mark:
                case Trail.Lock:
                    {
                        Rectangle slot = new Rectangle(right - tw, cy - th / 2, tw, th);
                        Gfx.IconIn(g, r.Trail == Trail.Mark ? Tk.IcCheck : Tk.IcLock, Tk.IconM, Tk.T3, slot);
                        if (!string.IsNullOrEmpty(r.Tip)) AddZone(i, ZKind.None, null, 0, Rectangle.Inflate(slot, 0, Tk.S(6)), false, r.Tip);
                        return slot.X - gap;
                    }
                case Trail.Segmented:
                    {
                        int w = Kit.SegmentedWidth(r.Segs), h = Tk.S(Tk.SegH), segW = Kit.SegWidth(r.Segs);
                        Rectangle box = new Rectangle(right - w, cy - h / 2, w, h);
                        int hov = (!off && hasHot && hot.Row == i && hot.Kind == ZKind.Seg) ? hot.Index : -1;
                        Kit.Segmented(g, box.X, box.Y, r.Segs, r.SegAction, r.Seg, hov, hov >= 0 && hasDown && down.Kind == ZKind.Seg, off);
                        for (int k = 0; k < r.Segs.Length; k++)
                            AddZone(i, ZKind.Seg, null, k, new Rectangle(box.X + Tk.S(2) + k * segW, cy - Tk.S(Tk.HitMin) / 2, segW, Tk.S(Tk.HitMin)), !off,
                                    (r.SegTips != null && k < r.SegTips.Length) ? r.SegTips[k] : r.Tip);
                        return box.X - gap;
                    }
                case Trail.Button:
                    {
                        int h = Tk.S(Tk.BtnS), w = Kit.ButtonWidth(r.Button, r.ButtonKind, Tk.BtnS);
                        Rectangle br = new Rectangle(right - w, cy - h / 2, w, h);
                        bool bHot = IsHot(i, ZKind.Button, null, 0);
                        BtnState st = off ? BtnState.Disabled : (bHot && IsDown(i, ZKind.Button, null, 0) ? BtnState.Pressed : (bHot ? BtnState.Hover : BtnState.Normal));
                        Kit.Button(g, br, r.Button, r.ButtonKind, st, false, false, 0f);
                        AddZone(i, ZKind.Button, null, 0, Rectangle.Inflate(br, 0, Tk.S(2)), !off, r.Tip);
                        return br.X - gap;
                    }
                case Trail.Size:
                    {
                        int w = Tk.S(Tk.SizeSlotW);
                        if (!string.IsNullOrEmpty(r.Size)) Gfx.Right(g, r.Size, Tk.FRow, r.Dim ? Tk.T3 : Tk.T1, right - w, y, w, r.MainH);
                        else if (!string.IsNullOrEmpty(r.Note))
                        {
                            Gfx.Right(g, r.Note, Tk.FCap, Tk.ToneColor(r.NoteTone), right - w, y, w, r.MainH);
                            noteUsed = true;
                        }
                        return right - w - gap;
                    }
            }
            return right;
        }

        private void PaintTexts(Graphics g, Row r, int i, int y, int textX, int textW, bool two)
        {
            Color titleC = r.Dim ? Tk.T3 : Tk.T1;
            int tx = textX, ty = two ? y + Tk.S(Tk.RowTitleY) : y, tH = two ? Tk.S(Tk.RowTitleH) : r.MainH;
            if (!string.IsNullOrEmpty(r.Prefix))
            {
                int pw = Gfx.W(r.Prefix, Tk.FRow);
                Gfx.Left(g, r.Prefix, Tk.FRow, Tk.ToneColor(r.PrefixTone), tx, ty, pw + Tk.S(2), tH);
                tx += pw + Gfx.MidDot(g, Tk.FRow, Tk.T3, tx + pw, ty, tH);
            }
            int titleW = textW - (tx - textX);
            Gfx.Left(g, r.Title, Tk.FRow, titleC, tx, ty, titleW, tH);
            if (!two && !string.IsNullOrEmpty(r.Meta))
            {
                int used = Gfx.W(r.Title, Tk.FRow) + Tk.S(10);
                Gfx.Left(g, r.Meta, Tk.FCap, Tk.T3, tx + used, ty + Tk.S(1), titleW - used, tH);
            }
            if (!two) return;
            int sy = y + Tk.S(Tk.RowSubY), sh = Tk.S(Tk.RowSubH);
            if (!string.IsNullOrEmpty(r.Error))
            {
                int linkW = string.IsNullOrEmpty(r.ErrorAction) ? 0 : Kit.ButtonWidth(r.ErrorAction, BtnKind.Link, 0) + Tk.S(12);
                int ew = Math.Min(Gfx.W(r.Error, Tk.FBody) + Tk.S(2), textW - linkW);
                Gfx.Left(g, r.Error, Tk.FBody, Tk.Danger, textX, sy, ew, sh);
                if (linkW > 0)
                {
                    Rectangle lr = new Rectangle(textX + ew + Tk.S(12), sy, linkW - Tk.S(12), sh);
                    bool lHot = IsHot(i, ZKind.Link, "retry", 0);
                    Kit.Button(g, lr, r.ErrorAction, BtnKind.Link, lHot ? BtnState.Hover : BtnState.Normal, false, false, 0f);
                    AddZone(i, ZKind.Link, "retry", 0, Rectangle.Inflate(lr, Tk.S(4), Tk.S(6)), true, null);
                }
                return;
            }
            Color subC = r.Dim ? Tk.T3 : Tk.T2;
            int extra = r.MainH - Tk.S(Tk.RowH);
            if (extra > 0) Gfx.LeftFit(g, r.Sub, Tk.FBody, subC, textX, sy, textW, sh + extra);
            else if (string.IsNullOrEmpty(r.SubTail)) Gfx.Left(g, r.Sub, Tk.FBody, subC, textX, sy, textW, sh);
            else
            {
                int sw = Gfx.W(r.Sub, Tk.FBody);
                Gfx.Left(g, r.Sub, Tk.FBody, subC, textX, sy, sw + Tk.S(2), sh);
                sw += Gfx.MidDot(g, Tk.FBody, subC, textX + sw, sy, sh);
                Gfx.Left(g, r.SubTail, Tk.FBody, Tk.T1, textX + sw, sy, textW - sw, sh);
            }
        }
    }
}
