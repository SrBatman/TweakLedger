using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Carátulas de las tarjetas de la página Juegos. La imagen de cada juego sale de archivos que ya están en el disco
    /// (ver GameArt): se lee en segundo plano, se guarda reducida y se pinta ya escalada al tamaño de la tarjeta, con las
    /// esquinas redondeadas. Un juego sin carátula enseña su icono sobre un fondo teñido con su color, y uno sin icono,
    /// el símbolo de Juegos. Nada se descarga y nada se escribe.
    /// </summary>
    internal sealed class GameCovers : IDisposable
    {
        private sealed class Source
        {
            public string Stamp;        // instalación de la que salió la imagen: si cambia, se vuelve a leer
            public ArtKind Kind = ArtKind.None;
            public Bitmap Image;        // null si el juego no tiene imagen
            public Color Tint;          // color medio del icono, para su fondo
            public bool Loading, Ready;
            public bool Stale;          // se quedó sin carátula: conviene mirar otra vez si ya la hay (ver Recheck)
        }

        private sealed class Loaded
        {
            public string Key, Stamp;
            public ArtKind Kind = ArtKind.None;
            public Bitmap Image;
            public Color Tint;
            public bool Keep;           // se volvió a mirar y sigue sin carátula: vale la imagen que ya se veía
        }

        /// <summary>Una carátula ya escalada a un tamaño concreto.</summary>
        private sealed class Frame
        {
            public int W, H, Radius;
            public Bitmap Image;
        }

        private const int MaxFileBytes = 48 * 1024 * 1024;
        private const int FramesPerGame = 2;        // la tarjeta de la cuadrícula y la miniatura de la cabecera

        private readonly MainForm app;
        private readonly Action changed;
        private readonly Dictionary<string, Source> sources = new Dictionary<string, Source>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<Frame>> frames = new Dictionary<string, List<Frame>>(StringComparer.OrdinalIgnoreCase);
        private int loading;
        private bool disposed;

        [DllImport("user32.dll", EntryPoint = "PrivateExtractIconsW", CharSet = CharSet.Unicode)]
        private static extern uint PrivateExtractIcons(string file, int index, int cx, int cy, [Out] IntPtr[] icons, [Out] uint[] ids, uint count, uint flags);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);

        /// <param name="changed">Se llama, en el hilo de la interfaz, cada vez que llega una imagen.</param>
        public GameCovers(MainForm app, Action changed)
        {
            this.app = app;
            this.changed = changed;
        }

        /// <summary>No queda ninguna imagen por leer.</summary>
        public bool Idle { get { return loading == 0; } }

        private static string Stamp(GameInfo g)
        {
            return (g.ExePath ?? "") + "|" + (g.RootDir ?? "") + "|" + (g.Installed ? "1" : "0");
        }

        /// <summary>Pide las imágenes de estos juegos. Las que faltan, o las de una instalación que cambió, se leen en segundo plano.</summary>
        public void Request(IEnumerable<GameInfo> games, GameLibrary lib)
        {
            if (disposed || games == null) return;
            List<GameInfo> todo = new List<GameInfo>();
            List<string> stamps = new List<string>();
            List<bool> again = new List<bool>();
            foreach (GameInfo g in games)
            {
                if (g == null || g.Def == null) continue;
                string stamp = Stamp(g);
                Source s;
                if (!sources.TryGetValue(g.Def.Key, out s)) { s = new Source(); sources[g.Def.Key] = s; }
                if (s.Loading || (s.Ready && s.Stamp == stamp && !s.Stale)) continue;
                // De la misma instalación ya hay imagen: solo interesa si ahora existe una carátula.
                again.Add(s.Ready && s.Stamp == stamp);
                s.Stale = false;
                s.Loading = true;
                todo.Add(g);
                stamps.Add(stamp);
            }
            if (todo.Count == 0) return;
            loading++;
            app.RunRead("carátulas", () =>
            {
                for (int i = 0; i < todo.Count; i++)
                {
                    Loaded l = Load(todo[i], lib, stamps[i], again[i]);
                    app.PostUi(() => Store(l));
                }
            }, error =>
            {
                loading--;
                // Si la lectura se cortó a medias, lo que quedó sin leer deja de esperar: se verá sin imagen. Se anota de qué
                // instalación era para no pedirlo otra vez (y otra) mientras nada cambie.
                for (int i = 0; i < todo.Count; i++)
                {
                    Source s;
                    if (!sources.TryGetValue(todo[i].Def.Key, out s) || !s.Loading) continue;
                    s.Loading = false;
                    s.Ready = true;
                    s.Stamp = stamps[i];
                }
                Notify();
            });
        }

        /// <summary>
        /// Al volver a la página: los juegos que se quedaron sin carátula (con su icono o sin imagen) se miran otra vez en la
        /// próxima petición, por si el lanzador la guardó después. Mientras tanto se sigue viendo lo que había.
        /// </summary>
        public void Recheck()
        {
            if (disposed) return;
            foreach (Source s in sources.Values) if (s.Ready && s.Kind != ArtKind.Poster) s.Stale = true;
        }

        private void Notify()
        {
            if (disposed || changed == null) return;
            try { changed(); }
            catch (Exception ex) { Ui.Warn("carátulas", ex); }
        }

        private void Store(Loaded l)
        {
            if (disposed)
            {
                if (l.Image != null) l.Image.Dispose();
                return;
            }
            Source s;
            if (!sources.TryGetValue(l.Key, out s)) { s = new Source(); sources[l.Key] = s; }
            if (l.Keep && s.Ready)
            {
                s.Loading = false;
                return;
            }
            if (s.Image != null) s.Image.Dispose();
            DropFrames(l.Key);
            s.Image = l.Image;
            s.Kind = l.Image != null ? l.Kind : ArtKind.None;
            s.Tint = l.Tint;
            s.Stamp = l.Stamp;
            s.Loading = false;
            s.Ready = true;
            Notify();
        }

        private void DropFrames(string key)
        {
            List<Frame> list;
            if (!frames.TryGetValue(key, out list)) return;
            foreach (Frame f in list) f.Image.Dispose();
            frames.Remove(key);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (Source s in sources.Values) if (s.Image != null) s.Image.Dispose();
            sources.Clear();
            foreach (List<Frame> list in frames.Values) foreach (Frame f in list) f.Image.Dispose();
            frames.Clear();
        }

        // ------------------------------------------------------------------ lectura (hilo de fondo)

        /// <param name="again">Ya se ve una imagen de esta instalación: solo se cambia si ahora hay una carátula.</param>
        private static Loaded Load(GameInfo g, GameLibrary lib, string stamp, bool again)
        {
            Loaded l = new Loaded();
            l.Key = g.Def.Key;
            l.Stamp = stamp;
            try
            {
                GameArtFile art = GameArt.Find(g, lib);
                if (art.Kind == ArtKind.Poster)
                {
                    try { l.Image = LoadPoster(art.Path); }
                    catch (Exception ex) { Logger.Warn("Carátula de {0}: {1}", g.Def.Name, ex.Message); }
                    if (l.Image != null) { l.Kind = ArtKind.Poster; return l; }
                    // Una carátula ilegible no deja al juego sin imagen: se prueba con su icono.
                    art = new GameArtFile();
                    art.Path = GameArt.IconFile(g, lib);
                    art.Kind = art.Path != null ? ArtKind.Icon : ArtKind.None;
                }
                if (again)
                {
                    l.Keep = true;
                    return l;
                }
                if (art.Kind == ArtKind.Icon)
                {
                    l.Image = LoadIcon(art.Path);
                    if (l.Image != null)
                    {
                        l.Kind = ArtKind.Icon;
                        l.Tint = Average(l.Image);
                    }
                }
            }
            catch (Exception ex) { Logger.Warn("Imagen de {0}: {1}", g.Def.Name, ex.Message); }
            return l;
        }

        private static byte[] ReadAll(string path, int max)
        {
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (fs.Length <= 0 || fs.Length > max) return null;
                byte[] bytes = new byte[fs.Length];
                int read = 0;
                while (read < bytes.Length)
                {
                    int n = fs.Read(bytes, read, bytes.Length - read);
                    if (n <= 0) return null;
                    read += n;
                }
                return bytes;
            }
        }

        /// <summary>Lee una carátula y la deja reducida: la tarjeta nunca necesita la imagen entera.</summary>
        private static Bitmap LoadPoster(string path)
        {
            byte[] bytes = ReadAll(path, MaxFileBytes);
            if (bytes == null) return null;
            using (MemoryStream ms = new MemoryStream(bytes))
            using (Image img = Image.FromStream(ms, false, true))
            {
                if (img.Width <= 0 || img.Height <= 0) return null;
                int maxW = Tk.S(Tk.CoverSourceW), maxH = Tk.S(Tk.CoverSourceH);
                double k = Math.Min(1.0, Math.Max(maxW / (double)img.Width, maxH / (double)img.Height));
                int w = Math.Max(1, (int)Math.Round(img.Width * k)), h = Math.Max(1, (int)Math.Round(img.Height * k));
                Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
                try
                {
                    using (Graphics g = Graphics.FromImage(b)) Scale(g, img, new Rectangle(0, 0, w, h), 0, 0, img.Width, img.Height);
                    return b;
                }
                catch
                {
                    b.Dispose();
                    throw;
                }
            }
        }

        /// <summary>Escala con el filtro de mejor calidad, sin el borde oscuro que deja el filtrado en los cantos.</summary>
        private static void Scale(Graphics g, Image img, Rectangle dest, float sx, float sy, float sw, float sh)
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);
                g.DrawImage(img, dest, sx, sy, sw, sh, GraphicsUnit.Pixel, ia);
            }
        }

        /// <summary>Lado, en píxeles, de la imagen más grande de un archivo .ico; 0 si no es un .ico válido.</summary>
        internal static int LargestIcoFrame(string path)
        {
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    byte[] head = new byte[6];
                    if (fs.Read(head, 0, 6) != 6) return 0;
                    if (head[0] != 0 || head[1] != 0 || head[2] != 1 || head[3] != 0) return 0;
                    int count = head[4] | (head[5] << 8);
                    if (count <= 0 || count > 256) return 0;
                    byte[] entries = new byte[count * 16];
                    int read = 0;
                    while (read < entries.Length)
                    {
                        int n = fs.Read(entries, read, entries.Length - read);
                        if (n <= 0) return 0;
                        read += n;
                    }
                    int best = 0;
                    for (int i = 0; i < count; i++)
                    {
                        int w = entries[i * 16];
                        if (w == 0) w = 256;        // un byte no puede guardar 256: se escribe 0
                        if (w > best) best = w;
                    }
                    return best;
                }
            }
            catch { return 0; }
        }

        /// <summary>El icono de un archivo .ico o de un programa, a su mayor tamaño (hasta 256 px), con su transparencia.</summary>
        private static Bitmap LoadIcon(string path)
        {
            int size = 256;
            if (path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
            {
                size = LargestIcoFrame(path);
                if (size <= 0) return null;
            }
            IntPtr[] icons = new IntPtr[1];
            uint[] ids = new uint[1];
            uint n = PrivateExtractIcons(path, 0, size, size, icons, ids, 1, 0);
            if (n == 0 || n == 0xFFFFFFFF || icons[0] == IntPtr.Zero) return null;
            try
            {
                using (Icon ico = Icon.FromHandle(icons[0]))
                using (Bitmap raw = ico.ToBitmap())
                {
                    Bitmap b = new Bitmap(raw.Width, raw.Height, PixelFormat.Format32bppPArgb);
                    try
                    {
                        using (Graphics g = Graphics.FromImage(b)) g.DrawImage(raw, 0, 0, raw.Width, raw.Height);
                        return b;
                    }
                    catch
                    {
                        b.Dispose();
                        throw;
                    }
                }
            }
            finally { DestroyIcon(icons[0]); }
        }

        /// <summary>Color medio de la parte visible de un icono.</summary>
        private static Color Average(Bitmap icon)
        {
            const int n = 16;
            using (Bitmap small = new Bitmap(n, n, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(small)) Scale(g, icon, new Rectangle(0, 0, n, n), 0, 0, icon.Width, icon.Height);
                long r = 0, gr = 0, b = 0, a = 0;
                for (int y = 0; y < n; y++)
                {
                    for (int x = 0; x < n; x++)
                    {
                        Color c = small.GetPixel(x, y);
                        r += c.R * c.A;
                        gr += c.G * c.A;
                        b += c.B * c.A;
                        a += c.A;
                    }
                }
                if (a == 0) return Tk.BorderStrong;
                return Color.FromArgb(255, (int)(r / a), (int)(gr / a), (int)(b / a));
            }
        }

        // ------------------------------------------------------------------ pintado (hilo de la interfaz)

        /// <summary>Pinta la carátula del juego en el rectángulo dado. radius: radio de las esquinas a 96 ppp.</summary>
        public void Draw(Graphics g, string key, Rectangle r, int radius)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            Source s;
            sources.TryGetValue(key, out s);
            if (s == null || !s.Ready)
            {
                // Aún se está leyendo (o nadie la pidió): el hueco de la imagen, como un esqueleto.
                Kit.Bone(g, r.X, r.Y, r.Width, r.Height, radius);
                return;
            }
            if (s.Image == null || disposed)
            {
                Gfx.FillRR(g, Tk.Surface, r, Tk.S(radius));
                int px = Math.Max(Tk.IconM, Math.Min(Tk.CoverGlyph, (int)(r.Width / Tk.Scale / 2.4f)));
                Gfx.IconIn(g, Tk.IcGames, px, Tk.T4, r);
                return;
            }
            Frame f = FrameFor(key, s, r.Width, r.Height, Tk.S(radius));
            if (f == null) return;
            InterpolationMode was = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;    // ya está a su tamaño: se copia píxel a píxel
            g.DrawImage(f.Image, r.X, r.Y, r.Width, r.Height);
            g.InterpolationMode = was;
        }

        private Frame FrameFor(string key, Source s, int w, int h, int radius)
        {
            List<Frame> list;
            if (!frames.TryGetValue(key, out list)) { list = new List<Frame>(); frames[key] = list; }
            foreach (Frame f in list) if (f.W == w && f.H == h && f.Radius == radius) return f;
            Frame made = new Frame();
            made.W = w;
            made.H = h;
            made.Radius = radius;
            try { made.Image = Render(s, w, h, radius); }
            catch (Exception ex)
            {
                Ui.Warn("carátula de " + key, ex);
                return null;
            }
            list.Add(made);
            while (list.Count > FramesPerGame)
            {
                list[0].Image.Dispose();
                list.RemoveAt(0);
            }
            return made;
        }

        /// <summary>La carátula a su tamaño final. Las esquinas quedan transparentes y suavizadas, así sirve sobre cualquier fondo.</summary>
        private static Bitmap Render(Source s, int w, int h, int radius)
        {
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            try
            {
                using (Graphics g = Graphics.FromImage(b))
                using (GraphicsPath shape = Gfx.RR(0, 0, w, h, radius))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    if (s.Kind == ArtKind.Poster)
                    {
                        // La imagen cubre toda la tarjeta: se recorta por igual a los lados (o arriba y abajo) lo que sobra.
                        using (Bitmap flat = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                        {
                            double k = Math.Max(w / (double)s.Image.Width, h / (double)s.Image.Height);
                            double sw = w / k, sh = h / k;
                            using (Graphics fg = Graphics.FromImage(flat))
                                Scale(fg, s.Image, new Rectangle(0, 0, w, h), (float)((s.Image.Width - sw) / 2.0), (float)((s.Image.Height - sh) / 2.0), (float)sw, (float)sh);
                            g.InterpolationMode = InterpolationMode.NearestNeighbor;
                            using (TextureBrush tb = new TextureBrush(flat)) g.FillPath(tb, shape);
                        }
                    }
                    else
                    {
                        Color top = Tk.Mix(Tk.Surface, s.Tint, Tk.CoverTintTop), bottom = Tk.Mix(Tk.Surface, s.Tint, Tk.CoverTintBottom);
                        using (LinearGradientBrush lg = new LinearGradientBrush(new Rectangle(0, -1, w, h + 2), top, bottom, LinearGradientMode.Vertical))
                            g.FillPath(lg, shape);
                        int side = Math.Min(s.Image.Width, (int)Math.Round(Math.Min(w, h) * Tk.CoverIconPart));
                        Scale(g, s.Image, new Rectangle((w - side) / 2, (h - side) / 2, side, side), 0, 0, s.Image.Width, s.Image.Height);
                    }
                }
                return b;
            }
            catch
            {
                b.Dispose();
                throw;
            }
        }
    }
}
