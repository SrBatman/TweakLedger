using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using TweakLedger.Core;

namespace TweakLedger.UI
{
    internal sealed class LogEntry
    {
        public DateTime Time;
        public int Level;       // 0 información, 1 aviso, 2 error
        public string Message;
    }

    /// <summary>Vista del registro técnico (visual-spec 5.30): pozo oscuro, líneas monoespaciadas, lo más nuevo arriba.</summary>
    internal sealed class LogView : FControl
    {
        private struct Line
        {
            public int Kind;        // 0 cabecera de día, 1 primera línea de una entrada, 2 continuación
            public string Text;
            public LogEntry Entry;
            public int Y, H;
        }

        private const int MaxEntries = 4000;
        private readonly List<LogEntry> all = new List<LogEntry>();
        private readonly List<Line> lines = new List<Line>();
        private int scroll, contentH;
        private bool onlyIssues, dragging, thumbHot, dirty = true;
        private int dragOffset;

        public LogView()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
        }

        public int Count { get { return all.Count; } }

        public bool OnlyIssues
        {
            get { return onlyIssues; }
            set { if (onlyIssues != value) { onlyIssues = value; scroll = 0; dirty = true; Invalidate(); } }
        }

        public void Add(LogEntry e)
        {
            all.Add(e);
            if (all.Count > MaxEntries) all.RemoveRange(0, all.Count - MaxEntries);
            dirty = true;
            if (Visible) Invalidate();
        }

        /// <summary>Interpreta una línea "HH:mm:ss [NIVEL] mensaje" del registro.</summary>
        public static LogEntry Parse(string line, DateTime day)
        {
            if (line == null || line.Length < 11 || line[2] != ':' || line[5] != ':') return null;
            TimeSpan t;
            if (!TimeSpan.TryParseExact(line.Substring(0, 8), "hh\\:mm\\:ss", CultureInfo.InvariantCulture, out t)) return null;
            int a = line.IndexOf('['), b = line.IndexOf(']');
            if (a < 0 || b < a) return null;
            string level = line.Substring(a + 1, b - a - 1);
            LogEntry e = new LogEntry();
            e.Time = day.Date + t;
            e.Level = level == "ERROR" ? 2 : (level == "AVISO" ? 1 : 0);
            e.Message = line.Substring(Math.Min(line.Length, b + 2)).TrimEnd();
            return e;
        }

        /// <summary>Carga los registros de hoy y de ayer que ya están en disco.</summary>
        public void LoadFiles()
        {
            try
            {
                for (int back = 1; back >= 0; back--)
                {
                    DateTime day = DateTime.Today.AddDays(-back);
                    string file = Path.Combine(AppInfo.LogDir, "tweakledger-" + day.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".log");
                    if (!File.Exists(file)) continue;
                    string[] rows;
                    using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
                        rows = sr.ReadToEnd().Replace("\r", "").Split('\n');
                    int from = Math.Max(0, rows.Length - 1500);
                    for (int i = from; i < rows.Length; i++)
                    {
                        LogEntry e = Parse(rows[i], day);
                        if (e != null) all.Add(e);
                        else if (rows[i].Trim().Length > 0 && all.Count > 0 && i > from) all[all.Count - 1].Message += " " + rows[i].Trim();
                    }
                }
            }
            catch (Exception ex) { Ui.Warn("leer registro", ex); }
            dirty = true;
            Invalidate();
        }

        public string AllText()
        {
            StringBuilder sb = new StringBuilder();
            foreach (LogEntry e in all)
            {
                if (onlyIssues && e.Level == 0) continue;
                sb.Append(e.Time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                sb.Append(e.Level == 2 ? " [ERROR] " : (e.Level == 1 ? " [AVISO] " : " [INFO] "));
                sb.AppendLine(e.Message);
            }
            return sb.ToString();
        }

        private int MaxScroll { get { return Math.Max(0, contentH - (Height - Tk.S(16))); } }

        private void Layout2()
        {
            lines.Clear();
            int y = 0;
            int textW = Width - Tk.S(104) - Tk.S(24);
            DateTime day = DateTime.MinValue;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                LogEntry e = all[i];
                if (onlyIssues && e.Level == 0) continue;
                if (e.Time.Date != day)
                {
                    day = e.Time.Date;
                    Line h = new Line();
                    h.Kind = 0;
                    h.Text = Copy.Day(e.Time);
                    h.Y = y;
                    h.H = Tk.S(28);
                    lines.Add(h);
                    y += h.H;
                }
                List<string> parts = Gfx.MonoWrap(e.Message, textW);
                for (int k = 0; k < parts.Count; k++)
                {
                    Line l = new Line();
                    l.Kind = k == 0 ? 1 : 2;
                    l.Text = parts[k];
                    l.Entry = e;
                    l.Y = y;
                    l.H = k == 0 ? Tk.S(Tk.LogLineH) : Tk.S(16);
                    if (k > 0 && k == parts.Count - 1) l.H += Tk.S(3);
                    lines.Add(l);
                    y += l.H;
                }
            }
            contentH = y;
            if (scroll > MaxScroll) scroll = MaxScroll;
            dirty = false;
        }

        protected override void OnSizeChanged(EventArgs e) { dirty = true; base.OnSizeChanged(e); }

        private Rectangle ThumbRect()
        {
            int max = MaxScroll;
            if (max <= 0) return Rectangle.Empty;
            int trackTop = Tk.S(8), trackH = Height - Tk.S(16);
            int th = Math.Max(Tk.S(Tk.ScrollMinThumb), (int)((long)trackH * trackH / Math.Max(1, contentH)));
            th = Math.Min(th, trackH);
            return new Rectangle(Width - Tk.S(Tk.ScrollEdge) - Tk.S(Tk.ScrollW) - 1, trackTop + (int)((long)(trackH - th) * scroll / max), Tk.S(Tk.ScrollW), th);
        }

        protected override void Render(Graphics g)
        {
            if (dirty) Layout2();
            Rectangle box = ClientRectangle;
            Kit.Container(g, box, Tk.Base, Tk.BorderDefault);
            if (lines.Count == 0)
            {
                int cy = Height / 2 - Tk.S(30);
                Gfx.Icon(g, Tk.IcTerminal, Tk.IconL, Tk.T3, (Width - Tk.S(Tk.IconL)) / 2, cy);
                Gfx.Center(g, "El registro está vacío.", Tk.FBody, Tk.T2, 0, cy + Tk.S(Tk.IconL + 12), Width, Tk.S(18));
                return;
            }
            int pad = Tk.S(8);
            Gfx.BeginClip(g, new Rectangle(1, pad, Width - 2, Height - 2 * pad));
            foreach (Line l in lines)
            {
                int y = pad + l.Y - scroll;
                if (y + l.H < pad) continue;
                if (y > Height - pad) break;
                if (l.Kind == 0) { Gfx.Left(g, l.Text, Tk.FCap, Tk.T3, Tk.S(16), y, Tk.S(300), l.H); continue; }
                int lh = l.Kind == 1 ? l.H : Tk.S(16);
                if (l.Kind == 1)
                {
                    Gfx.Left(g, l.Entry.Time.ToString("HH:mm:ss", CultureInfo.InvariantCulture), Tk.FMono, Tk.T3, Tk.S(16), y, Tk.S(66), lh);
                    if (l.Entry.Level > 0)
                        Gfx.Icon(g, l.Entry.Level == 2 ? Tk.IcError : Tk.IcWarning, Tk.IconS, l.Entry.Level == 2 ? Tk.Danger : Tk.Warning, Tk.S(84), y + (lh - Tk.S(Tk.IconS)) / 2);
                }
                Gfx.Left(g, l.Text, Tk.FMono, l.Entry.Level == 2 ? Tk.T1 : Tk.T2, Tk.S(104), y, Width - Tk.S(104) - Tk.S(20), lh);
            }
            Gfx.EndClip(g);
            Kit.ScrollThumb(g, ThumbRect(), thumbHot, dragging);
        }

        private void ScrollTo(int v)
        {
            v = Math.Max(0, Math.Min(MaxScroll, v));
            if (v == scroll) return;
            scroll = v;
            Invalidate();
        }

        public void Wheel(int delta) { ScrollTo(scroll - (int)Math.Round(delta / 120.0 * Tk.S(Tk.WheelStep))); }

        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Wheel(e.Delta); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging)
            {
                int trackTop = Tk.S(8), trackH = Height - Tk.S(16);
                int range = Math.Max(1, trackH - ThumbRect().Height);
                ScrollTo((int)((long)(e.Y - dragOffset - trackTop) * MaxScroll / range));
                return;
            }
            Rectangle t = ThumbRect();
            bool h = !t.IsEmpty && e.X >= Width - Tk.S(Tk.ScrollLaneW) - 1 && e.Y >= t.Y && e.Y < t.Bottom;
            if (h != thumbHot) { thumbHot = h; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { thumbHot = false; base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (CanFocus) Focus();
            Rectangle t = ThumbRect();
            if (t.IsEmpty || e.X < Width - Tk.S(Tk.ScrollLaneW) - 1) return;
            if (e.Y >= t.Y && e.Y < t.Bottom) { dragging = true; dragOffset = e.Y - t.Y; Capture = true; }
            else ScrollTo(scroll + (e.Y < t.Y ? -1 : 1) * (Height - Tk.S(40)));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragging) { dragging = false; Capture = false; Invalidate(); }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Up: case Keys.Down: case Keys.PageUp: case Keys.PageDown: case Keys.Home: case Keys.End: return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            switch (e.KeyCode)
            {
                case Keys.Down: ScrollTo(scroll + Tk.S(Tk.LogLineH) * 2); break;
                case Keys.Up: ScrollTo(scroll - Tk.S(Tk.LogLineH) * 2); break;
                case Keys.PageDown: ScrollTo(scroll + Height - Tk.S(40)); break;
                case Keys.PageUp: ScrollTo(scroll - Height + Tk.S(40)); break;
                case Keys.Home: ScrollTo(0); break;
                case Keys.End: ScrollTo(MaxScroll); break;
            }
        }
    }
}
