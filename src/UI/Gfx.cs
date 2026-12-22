using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using TweakLedger.Core;

namespace TweakLedger.UI
{
    /// <summary>
    /// Primitivas de dibujo (GDI+ para formas e iconos, GDI para el texto). Aquí es donde los textos se traducen: los reciben en
    /// español, y tanto lo que dibujan como lo que miden es ya el idioma puesto. Solo Raw y MonoWrap los toman tal cual.
    /// </summary>
    internal static class Gfx
    {
        private const TextFormatFlags BaseFlags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        private const TextFormatFlags LineFlags = BaseFlags | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
        private static TextFormatFlags clip = TextFormatFlags.Default;

        /// <summary>Los textos que no caben donde se dibujan. Solo se apuntan mientras alguien los pida (las capturas).</summary>
        internal static HashSet<string> Cut;

        /// <summary>Recorta formas y texto al rectángulo dado hasta EndClip (el texto GDI necesita pedirlo expresamente).</summary>
        public static void BeginClip(Graphics g, Rectangle r) { g.SetClip(r); clip = TextFormatFlags.PreserveGraphicsClipping; }

        public static void EndClip(Graphics g) { g.ResetClip(); clip = TextFormatFlags.Default; }

        public static void Prep(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }

        // ------------------------------------------------------------------ formas

        public static GraphicsPath RR(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            r = Math.Min(r, Math.Min(w / 2f, h / 2f));
            if (r <= 0.01f || w <= 0 || h <= 0)
            {
                p.AddRectangle(new RectangleF(x, y, Math.Max(0, w), Math.Max(0, h)));
                return p;
            }
            float d = r * 2f;
            p.AddArc(x, y, d, d, 180, 90);
            p.AddArc(x + w - d, y, d, d, 270, 90);
            p.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            p.AddArc(x, y + h - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        /// <summary>Rectángulo redondeado solo por arriba o solo por abajo (para el primer y el último elemento de un contenedor).</summary>
        public static GraphicsPath RRPartial(float x, float y, float w, float h, float r, bool top, bool bottom)
        {
            GraphicsPath p = new GraphicsPath();
            r = Math.Min(r, Math.Min(w / 2f, h / 2f));
            float d = r * 2f;
            if (top && r > 0.01f) { p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90); }
            else { p.AddLine(x, y, x + w, y); }
            if (bottom && r > 0.01f) { p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90); }
            else { p.AddLine(x + w, y + h, x, y + h); }
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, Color c, int x, int y, int w, int h)
        {
            if (w <= 0 || h <= 0) return;
            using (SolidBrush b = new SolidBrush(c)) g.FillRectangle(b, x, y, w, h);
        }

        public static void Fill(Graphics g, Color c, Rectangle r) { Fill(g, c, r.X, r.Y, r.Width, r.Height); }

        public static void FillRR(Graphics g, Color c, Rectangle r, float radius)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (GraphicsPath p = RR(r.X, r.Y, r.Width, r.Height, radius))
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void FillRR(Graphics g, Color c, float x, float y, float w, float h, float radius)
        {
            if (w <= 0 || h <= 0) return;
            using (GraphicsPath p = RR(x, y, w, h, radius))
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        /// <summary>Contorno nítido de 1 px (o del grosor indicado) por dentro del rectángulo.</summary>
        public static void StrokeRR(Graphics g, Color c, Rectangle r, float radius, float pw)
        {
            if (r.Width <= 1 || r.Height <= 1) return;
            float half = pw / 2f;
            using (GraphicsPath p = RR(r.X + half, r.Y + half, r.Width - pw, r.Height - pw, Math.Max(0, radius - half)))
            using (Pen pen = new Pen(c, pw)) g.DrawPath(pen, p);
        }

        public static void StrokeRR(Graphics g, Color c, Rectangle r, float radius) { StrokeRR(g, c, r, radius, 1f); }

        public static void Dot(Graphics g, Color c, float x, float y, float d)
        {
            using (SolidBrush b = new SolidBrush(c)) g.FillEllipse(b, x, y, d, d);
        }

        public static void Ring(Graphics g, Color c, float x, float y, float d, float pw)
        {
            using (Pen pen = new Pen(c, pw)) g.DrawEllipse(pen, x + pw / 2f, y + pw / 2f, d - pw, d - pw);
        }

        /// <summary>Línea horizontal de 1 px exacto.</summary>
        public static void HLine(Graphics g, Color c, int x1, int x2, int y) { Fill(g, c, x1, y, x2 - x1, 1); }

        public static void VLine(Graphics g, Color c, int x, int y1, int y2) { Fill(g, c, x, y1, 1, y2 - y1); }

        // ------------------------------------------------------------------ texto

        /// <summary>Una línea, centrada en vertical, con puntos suspensivos si no cabe.</summary>
        public static void Left(Graphics g, string s, Font f, Color c, int x, int y, int w, int h) { Raw(g, Lang.T(s), f, c, x, y, w, h); }

        /// <summary>Como Left, sin traducir: lo que ya se tradujo antes de cortarlo y el registro técnico, que siempre está en español.</summary>
        public static void Raw(Graphics g, string s, Font f, Color c, int x, int y, int w, int h) { Line(g, s, f, c, x, y, w, h, TextFormatFlags.Left); }

        public static void Right(Graphics g, string s, Font f, Color c, int x, int y, int w, int h) { Line(g, Lang.T(s), f, c, x, y, w, h, TextFormatFlags.Right); }

        public static void Center(Graphics g, string s, Font f, Color c, int x, int y, int w, int h) { Line(g, Lang.T(s), f, c, x, y, w, h, TextFormatFlags.HorizontalCenter); }

        private static void Line(Graphics g, string s, Font f, Color c, int x, int y, int w, int h, TextFormatFlags side)
        {
            if (string.IsNullOrEmpty(s) || w <= 0) return;
            if (Cut != null && RawW(s, f) > w) Cut.Add(s);
            TextRenderer.DrawText(g, s, f, new Rectangle(x, y, w, h), c, LineFlags | side | clip);
        }

        public static void Left(Graphics g, string s, Font f, Color c, Rectangle r) { Left(g, s, f, c, r.X, r.Y, r.Width, r.Height); }
        public static void Center(Graphics g, string s, Font f, Color c, Rectangle r) { Center(g, s, f, c, r.X, r.Y, r.Width, r.Height); }

        /// <summary>En una línea o, si no cabe, en dos (con puntos suspensivos si tampoco); centrado en vertical.</summary>
        public static void LeftFit(Graphics g, string s, Font f, Color c, int x, int y, int w, int h)
        {
            if (W(s, f) <= w) { Left(g, s, f, c, x, y, w, h); return; }
            int th = Math.Min(WrapH(s, f, w), 2 * LineH(f));
            Block(g, s, f, c, x, y + (h - th) / 2, w, th, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }

        /// <summary>Lo que hay que añadir al alto de una línea para que LeftFit pueda escribir el texto en dos.</summary>
        public static int FitExtra(string s, Font f, int w) { return W(s, f) <= w ? 0 : LineH(f); }

        /// <summary>Texto en varias líneas (corta por palabras), alineado arriba a la izquierda.</summary>
        public static void Wrap(Graphics g, string s, Font f, Color c, int x, int y, int w, int h) { Block(g, s, f, c, x, y, w, h, TextFormatFlags.Left); }

        public static void WrapCenter(Graphics g, string s, Font f, Color c, int x, int y, int w, int h) { Block(g, s, f, c, x, y, w, h, TextFormatFlags.HorizontalCenter); }

        private static void Block(Graphics g, string s, Font f, Color c, int x, int y, int w, int h, TextFormatFlags side)
        {
            if (string.IsNullOrEmpty(s) || w <= 0) return;
            if (Cut != null && WrapH(s, f, w) > h) Cut.Add(Lang.T(s));
            TextRenderer.DrawText(g, Lang.T(s), f, new Rectangle(x, y, w, h), c, BaseFlags | TextFormatFlags.WordBreak | side | TextFormatFlags.Top | clip);
        }

        // Medir sin un Graphics añade un relleno de varios píxeles aunque se pida NoPadding: siempre se mide sobre este.
        private static readonly Graphics Meter = Graphics.FromImage(new Bitmap(1, 1));
        private static readonly Dictionary<Font, Dictionary<string, int>> WidthCache = new Dictionary<Font, Dictionary<string, int>>();
        private static readonly Dictionary<Font, Dictionary<string, int>> HeightCache = new Dictionary<Font, Dictionary<string, int>>();

        /// <summary>Olvida lo medido: al cambiar de letra, las medidas de la anterior ya no sirven.</summary>
        public static void ForgetSizes() { WidthCache.Clear(); HeightCache.Clear(); }

        /// <summary>Ancho de una línea de texto (con caché).</summary>
        public static int W(string s, Font f) { return RawW(Lang.T(s), f); }

        private static int RawW(string s, Font f)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            Dictionary<string, int> d;
            if (!WidthCache.TryGetValue(f, out d)) { d = new Dictionary<string, int>(); WidthCache[f] = d; }
            int w;
            if (d.TryGetValue(s, out w)) return w;
            w = TextRenderer.MeasureText(Meter, s, f, new Size(8000, 200), BaseFlags | TextFormatFlags.SingleLine).Width;
            if (d.Count > 4000) d.Clear();
            d[s] = w;
            return w;
        }

        /// <summary>Alto que ocupa el texto al cortarlo al ancho dado (con caché).</summary>
        public static int WrapH(string s, Font f, int width)
        {
            if (string.IsNullOrEmpty(s) || width <= 0) return 0;
            s = Lang.T(s);
            Dictionary<string, int> d;
            if (!HeightCache.TryGetValue(f, out d)) { d = new Dictionary<string, int>(); HeightCache[f] = d; }
            string key = width + "|" + s;
            int h;
            if (d.TryGetValue(key, out h)) return h;
            h = TextRenderer.MeasureText(Meter, s, f, new Size(width, 100000), BaseFlags | TextFormatFlags.WordBreak).Height;
            if (d.Count > 2000) d.Clear();
            d[key] = h;
            return h;
        }

        /// <summary>Alto de una línea. Font.Height se queda corto con la letra del chino y con algunas escalas: por eso también se mide.</summary>
        public static int LineH(Font f)
        {
            return Math.Max(f.Height, TextRenderer.MeasureText(Meter, "Ag", f, new Size(8000, 200), BaseFlags | TextFormatFlags.SingleLine).Height);
        }

        /// <summary>Ancho de un espacio entre dos palabras (medir una cadena que acaba en espacio no es fiable).</summary>
        public static int SpaceW(Font f) { return Math.Max(1, RawW("a a", f) - RawW("aa", f)); }

        /// <summary>Dibuja el separador " · " en (x, y) y devuelve el ancho que ocupa con sus dos espacios.</summary>
        public static int MidDot(Graphics g, Font f, Color c, int x, int y, int h)
        {
            int sp = SpaceW(f), dw = W("·", f);
            Left(g, "·", f, c, x + sp, y, dw + 2, h);
            return dw + 2 * sp;
        }

        // ------------------------------------------------------------------ iconos

        private static readonly StringFormat IconFormat = MakeIconFormat();

        private static StringFormat MakeIconFormat()
        {
            StringFormat sf = new StringFormat(StringFormat.GenericTypographic);
            sf.FormatFlags |= StringFormatFlags.NoClip;
            return sf;
        }

        /// <summary>Icono de Segoe MDL2 con su caja (px × px) en la esquina indicada.</summary>
        public static void Icon(Graphics g, char code, int px, Color c, float x, float y)
        {
            using (SolidBrush b = new SolidBrush(c))
                g.DrawString(code.ToString(), Tk.Icon(px), b, x, y, IconFormat);
        }

        /// <summary>Texto grande con GDI+ (la cifra de 24 pt), con su caja arriba a la izquierda en (x, y). Devuelve el ancho.</summary>
        public static int Big(Graphics g, string s, Font f, Color c, float x, float y)
        {
            s = Lang.T(s);
            using (SolidBrush b = new SolidBrush(c)) g.DrawString(s, f, b, x, y, IconFormat);
            return (int)Math.Ceiling(g.MeasureString(s, f, PointF.Empty, IconFormat).Width);
        }

        /// <summary>Distancia de la parte superior de la caja a la línea base, para alinear dos fuentes en un mismo renglón.</summary>
        public static float Ascent(Graphics g, Font f)
        {
            FontFamily ff = f.FontFamily;
            return f.GetHeight(g) * ff.GetCellAscent(f.Style) / ff.GetLineSpacing(f.Style);
        }

        /// <summary>Icono centrado dentro de un rectángulo.</summary>
        public static void IconIn(Graphics g, char code, int px, Color c, Rectangle r)
        {
            int s = Tk.S(px);
            Icon(g, code, px, c, r.X + (r.Width - s) / 2f, r.Y + (r.Height - s) / 2f);
        }

        /// <summary>
        /// Corta un texto monoespaciado por caracteres para que quepa en el ancho dado (rutas y comandos sin espacios). No lo traduce, y
        /// los trozos se dibujan con Raw.
        /// </summary>
        public static List<string> MonoWrap(string s, int width)
        {
            List<string> lines = new List<string>();
            if (string.IsNullOrEmpty(s)) { lines.Add(""); return lines; }
            int cw = Math.Max(1, RawW("0000000000", Tk.FMono) / 10);
            int columns = Math.Max(8, width / cw);
            foreach (string raw in s.Replace("\r", "").Split('\n'))
            {
                string t = raw;
                int per;
                while ((per = Fmt.Fit(t, columns)) < t.Length)
                {
                    int cut = t.LastIndexOfAny(new[] { ' ', '\\', '/' }, per - 1, Math.Min(per - 1, 24));
                    if (cut < per / 2) cut = per - 1;
                    lines.Add(t.Substring(0, cut + 1));
                    t = t.Substring(cut + 1);
                }
                lines.Add(t);
            }
            return lines;
        }

        public static void CheckMark(Graphics g, Color c, float x, float y, float box)
        {
            float k = box / 16f;
            using (Pen pen = new Pen(c, 1.6f * k))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new[]
                {
                    new PointF(x + 4.2f * k, y + 8.4f * k),
                    new PointF(x + 7f * k, y + 11.2f * k),
                    new PointF(x + 12f * k, y + 5.4f * k)
                });
            }
        }
    }

}
