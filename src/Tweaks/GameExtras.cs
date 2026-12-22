using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TweakLedger.Core;
using Microsoft.Win32;

namespace TweakLedger.Tweaks
{
    /// <summary>
    /// «Deshabilitar optimizaciones de pantalla completa» para un juego: la casilla de Propiedades > Compatibilidad de su
    /// programa. Windows la guarda como una palabra dentro de un valor de texto que se llama como la ruta completa del
    /// ejecutable ("~ DISABLEDXMAXIMIZEDWINDOWEDMODE"); en el mismo texto van las demás opciones de esa pestaña. Por eso aquí
    /// solo se añade o se quita esa palabra y el resto del texto queda como estaba.
    ///
    /// Qué se sabe (dic 2026): Microsoft afirma que las optimizaciones rinden igual o mejor que la pantalla completa exclusiva,
    /// y no se encontró ninguna medición publicada que demuestre lo contrario. Solo rigen en DirectX 10 y 11: en DirectX 12 no
    /// hay pantalla completa exclusiva a la que volver, así que en un juego que solo usa DirectX 12 la casilla no cambia nada.
    /// </summary>
    public static class FullscreenOpt
    {
        /// <summary>Entrada del diario: la palabra que TweakLedger añadió a un programa. Target = "HKCU\clave", Name = ruta del
        /// ejecutable (el nombre del valor), Existed = el valor ya existía, Data = texto que tenía, Extra = la palabra.</summary>
        public const string Kind = "applayer";
        public const string Hive = "HKCU";
        public const string LayersKey = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
        public const string Flag = "DISABLEDXMAXIMIZEDWINDOWEDMODE";
        /// <summary>Compilación de Windows 10 (versión 1703) que estrenó estas optimizaciones y su casilla.</summary>
        public const int SinceBuild = 15063;

        private static readonly char[] Blank = { ' ', '\t' };

        private static string[] Words(string data)
        {
            return (data ?? "").Split(Blank, StringSplitOptions.RemoveEmptyEntries);
        }

        public static bool HasFlag(string data, string flag)
        {
            foreach (string w in Words(data)) if (string.Equals(w, flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>El texto con la palabra añadida al final. Lo demás (el "~" inicial y las otras opciones) se conserva.</summary>
        public static string AddFlag(string data, string flag)
        {
            if (HasFlag(data, flag)) return data;
            string[] w = Words(data);
            return w.Length == 0 ? "~ " + flag : string.Join(" ", w) + " " + flag;
        }

        /// <summary>El texto sin la palabra, o null si ya no queda ninguna opción (entonces el valor sobra y se borra).</summary>
        public static string RemoveFlag(string data, string flag)
        {
            List<string> keep = new List<string>();
            bool real = false;
            foreach (string w in Words(data))
            {
                if (string.Equals(w, flag, StringComparison.OrdinalIgnoreCase)) continue;
                keep.Add(w);
                foreach (char c in w) if (char.IsLetterOrDigit(c)) { real = true; break; }
            }
            return real ? string.Join(" ", keep.ToArray()) : null;
        }

        private static string Norm(string path)
        {
            try { return Path.GetFullPath(path); } catch { return path; }
        }

        /// <summary>¿Tiene ese programa la casilla marcada, para este usuario o para todos?</summary>
        public static bool Flagged(string key, string exe)
        {
            return HasFlag(Reg.GetString("HKCU", key, exe), Flag) || HasFlag(Reg.GetString("HKLM", key, exe), Flag);
        }

        /// <summary>
        /// Programas del juego en los que va la casilla: los que dibujan el juego (no los arranques del anti-cheat) y, si el
        /// estudio indica otro, también ese. Solo los que existen en este equipo.
        /// </summary>
        public static List<string> Targets(GameInfo g)
        {
            List<string> l = new List<string>();
            GameDef d = g.Def;
            string[] names = d.RenderExes ?? d.Exes;
            foreach (string path in g.ExePaths)
            {
                foreach (string n in names)
                {
                    if (!string.Equals(Path.GetFileName(path), n, StringComparison.OrdinalIgnoreCase)) continue;
                    Add(l, Norm(path));
                    break;
                }
            }
            string root = g.RootDir ?? g.InstallDir;
            if (root != null && g.ExePaths.Count > 0)
            {
                foreach (string rel in d.FsoAlso)
                {
                    string f = GameLibrary.IfFile(Path.Combine(root, rel));
                    if (f != null) Add(l, Norm(f));
                }
            }
            return l;
        }

        private static void Add(List<string> l, string path)
        {
            foreach (string s in l) if (string.Equals(s, path, StringComparison.OrdinalIgnoreCase)) return;
            l.Add(path);
        }

        /// <summary>
        /// ¿Corre TweakLedger con una cuenta distinta de la que inició sesión? Pasa cuando, al pedir permisos, se escribe la
        /// contraseña de otro administrador: "este usuario" es entonces ese administrador, no quien juega.
        /// </summary>
        public static bool OtherAccount()
        {
            string su = BoostAuto.SessionUser();
            return !string.IsNullOrEmpty(su) && !string.Equals(su, Environment.UserName, StringComparison.OrdinalIgnoreCase);
        }

        public static Tweak Tweak(GameInfo g, GameLibrary lib, string id, int osBuild)
        {
            return Tweak(g, lib, id, osBuild, LayersKey, OtherAccount());
        }

        public static Tweak Tweak(GameInfo g, GameLibrary lib, string id, int osBuild, string key)
        {
            return Tweak(g, lib, id, osBuild, key, false);
        }

        /// <param name="osBuild">Compilación de Windows (0 = desconocida).</param>
        /// <param name="key">Clave donde Windows guarda las casillas. La autoprueba pasa una clave propia para no tocar la real.</param>
        /// <param name="otherAccount">TweakLedger corre con una cuenta distinta de la que inició sesión (ver OtherAccount).</param>
        public static Tweak Tweak(GameInfo g, GameLibrary lib, string id, int osBuild, string key, bool otherAccount)
        {
            GameDef d = g.Def;
            Tweak t = new Tweak();
            t.Id = id;
            t.Category = Catalog.CatAvz;
            t.Game = d.Key;
            t.Name = Lang.F("{0}: optimizaciones de pantalla completa", d.Name);
            t.Short = "Deshabilitar optimizaciones de pantalla completa";
            t.Summary = "La casilla de Compatibilidad de Windows para este juego. Beneficio no demostrado: pruébalo y compara.";
            t.Description = Lang.Text(
                Lang.F("Cuando un juego pide «pantalla completa», Windows 10 y 11 lo muestran en realidad como una ventana sin bordes que ellos optimizan, " +
                "para que Alt+Tab, el volumen y las notificaciones salgan al instante. Microsoft afirma que rinde igual o mejor que la pantalla completa exclusiva de antes, " +
                "y no hay mediciones publicadas que digan lo contrario; aun así, hay jugadores que notan tirones o más retraso y la quitan. " +
                "Este ajuste marca en el programa de {0} la casilla «Deshabilitar optimizaciones de pantalla completa» (Propiedades > Compatibilidad): " +
                "el juego vuelve a la pantalla completa exclusiva y, a cambio, Alt+Tab tarda más y la pantalla parpadea al salir. " +
                "Solo cambia algo si en el juego eliges «Pantalla completa» y el juego usa DirectX 10 u 11.", d.Name),
                d.FsoNote,
                "Rige desde la próxima vez que abras el juego y, al revertir, la casilla se desmarca. Pruébalo y quédate con lo que mejor te vaya.");
            t.Risk = Risk.Seguro;
            t.Impact = "Bajo";
            t.Unavailable = () =>
            {
                if (!g.Installed) return Lang.F("{0} no está instalado", d.Name);
                if (d.FsoWhyNot != null) return d.FsoWhyNot;
                if (osBuild > 0 && osBuild < SinceBuild) return "Windows añadió estas optimizaciones en la versión 1703 de Windows 10 y este equipo tiene una anterior";
                // Windows guarda la casilla por usuario: marcada desde otra cuenta, no llegaría a quien juega.
                if (otherAccount) return "TweakLedger se abrió con una cuenta de Windows distinta de la que inició sesión, y Windows guarda esta casilla por usuario: quedaría marcada en la otra cuenta";
                if (Targets(g).Count == 0) return Lang.F("no se encontró el programa de {0} en este equipo", d.Name);
                return null;
            };
            t.Check = () =>
            {
                List<string> list = Targets(g);
                if (list.Count == 0) return TweakState.Unknown;
                int ok = 0;
                foreach (string exe in list) if (Flagged(key, exe)) ok++;
                if (ok == list.Count) return TweakState.Applied;
                return ok > 0 ? TweakState.Partial : TweakState.NotApplied;
            };
            t.Preview = () =>
            {
                List<string[]> rows = new List<string[]>();
                foreach (string exe in Targets(g))
                {
                    bool on = Flagged(key, exe);
                    rows.Add(new[] { Path.GetFileName(exe), on ? "Deshabilitadas" : "Habilitadas", on ? null : "Deshabilitadas" });
                }
                // El lanzador no se toca: se enseña porque Windows pasa las opciones de compatibilidad de un programa a los que este abre.
                string launcher = Launcher(d, lib);
                if (launcher != null && rows.Count > 0 && Flagged(key, launcher))
                    rows.Add(new[] { Lang.F("{0} (lanzador)", Path.GetFileName(launcher)), "Deshabilitadas", null });
                return rows;
            };
            t.Apply = ctx =>
            {
                List<string> list = Targets(g);
                if (list.Count == 0) { ctx.Warn("no se encontró el programa de {0}.", d.Name); return; }
                foreach (string exe in list)
                {
                    if (Flagged(key, exe)) { ctx.Log("{0}: la casilla ya estaba marcada", Path.GetFileName(exe)); continue; }
                    string cur = Reg.GetString(Hive, key, exe);
                    // Lo que había queda en el diario antes de escribir.
                    ctx.Record(Kind, Hive + "\\" + key, exe, cur != null, cur, Flag);
                    Reg.Set(Hive, key, exe, AddFlag(cur, Flag), RegistryValueKind.String);
                    ctx.Log("{0}: optimizaciones de pantalla completa deshabilitadas", Path.GetFileName(exe));
                }
            };
            return t;
        }

        /// <summary>El lanzador del juego, si su estudio lo indica y existe en este equipo.</summary>
        public static string Launcher(GameDef d, GameLibrary lib)
        {
            try { return d.FsoLauncher != null ? GameLibrary.IfFile(d.FsoLauncher(lib)) : null; }
            catch { return null; }
        }

        /// <summary>
        /// Quita de un programa la palabra que TweakLedger añadió. Las opciones de compatibilidad que el usuario haya marcado
        /// después en ese mismo programa se conservan. null si quedó bien; si no, el motivo.
        /// </summary>
        public static string Revert(UndoEntry e)
        {
            int s = (e.Target ?? "").IndexOf('\\');
            if (s <= 0 || string.IsNullOrEmpty(e.Name)) return "entrada del diario incompleta para las opciones de compatibilidad";
            string hive = e.Target.Substring(0, s), key = e.Target.Substring(s + 1);
            string flag = string.IsNullOrEmpty(e.Extra) ? Flag : e.Extra;
            string cur = Reg.GetString(hive, key, e.Name);
            if (cur == null || !HasFlag(cur, flag)) return null;   // alguien ya desmarcó la casilla: no hay nada que quitar
            // Si nadie tocó el texto desde entonces, vuelve exactamente el que había (también un "~" suelto o uno vacío).
            if (e.Existed && e.Data != null && string.Equals(cur, AddFlag(e.Data, flag), StringComparison.Ordinal))
            {
                Reg.Set(hive, key, e.Name, e.Data, RegistryValueKind.String);
                return null;
            }
            string rest = RemoveFlag(cur, flag);
            if (rest == null) Reg.DeleteValue(hive, key, e.Name);
            else Reg.Set(hive, key, e.Name, rest, RegistryValueKind.String);
            return null;
        }
    }

    /// <summary>De dónde sale la imagen de un juego.</summary>
    public enum ArtKind { None, Poster, Icon }

    public sealed class GameArtFile
    {
        public ArtKind Kind = ArtKind.None;
        public string Path;
    }

    /// <summary>
    /// Imagen de un juego para su tarjeta. Solo se usan archivos que ya están en el disco: la carátula que Steam guarda en su
    /// caché, la ilustración de arranque del juego o el icono de su programa. TweakLedger no descarga ni trae imágenes de juegos.
    /// </summary>
    public static class GameArt
    {
        public static GameArtFile Find(GameInfo g, GameLibrary lib)
        {
            GameArtFile a = new GameArtFile();
            try
            {
                string p = SteamPoster(g.Def.SteamApp, lib) ?? UnrealSplash(g.ExePath);
                if (p != null) { a.Path = p; a.Kind = ArtKind.Poster; return a; }
                p = IconFile(g, lib);
                if (p != null) { a.Path = p; a.Kind = ArtKind.Icon; }
            }
            catch (Exception ex) { Logger.Warn("Imagen de {0}: {1}", g.Def.Name, ex.Message); }
            return a;
        }

        /// <summary>El archivo (.ico o .exe) del que sale el icono del juego, o null.</summary>
        public static string IconFile(GameInfo g, GameLibrary lib)
        {
            try
            {
                GameDef d = g.Def;
                string p = d.FindIcon != null ? GameLibrary.IfFile(d.FindIcon(lib)) : null;
                return p ?? GameLibrary.IfFile(g.ExePath);
            }
            catch { return null; }
        }

        /// <summary>
        /// La carátula vertical que Steam guarda de un juego (appcache\librarycache), o null. Steam ha usado tres formas de
        /// guardarla: "730_library_600x900.jpg" suelta, "730\library_600x900.jpg" y "730\(código)\library_capsule.jpg".
        /// </summary>
        public static string SteamPoster(int appId, GameLibrary lib)
        {
            if (appId <= 0 || lib == null) return null;
            string id = appId.ToString(CultureInfo.InvariantCulture);
            string best = null;
            int bestRank = int.MaxValue;
            DateTime bestTime = DateTime.MinValue;
            foreach (string root in lib.SteamRoots)
            {
                try
                {
                    string cache = Path.Combine(root, @"appcache\librarycache");
                    if (!Directory.Exists(cache)) continue;
                    List<string> files = new List<string>();
                    string flat = Path.Combine(cache, id + "_library_600x900.jpg");
                    if (File.Exists(flat)) files.Add(flat);
                    string dir = Path.Combine(cache, id);
                    if (Directory.Exists(dir)) files.AddRange(Directory.GetFiles(dir, "library_*", SearchOption.AllDirectories));
                    foreach (string f in files)
                    {
                        int rank = PosterRank(Path.GetFileName(f), id);
                        if (rank < 0) continue;
                        DateTime time = File.GetLastWriteTimeUtc(f);
                        if (rank < bestRank || (rank == bestRank && time > bestTime)) { best = f; bestRank = rank; bestTime = time; }
                    }
                }
                catch (Exception ex) { Logger.Warn("Carátula de Steam {0}: {1}", id, ex.Message); }
            }
            return best;
        }

        /// <summary>Preferencia de un archivo de la caché de Steam (menor es mejor); -1 si no es una carátula vertical.</summary>
        public static int PosterRank(string fileName, string appId)
        {
            string n = (fileName ?? "").ToLowerInvariant();
            string ext = Path.GetExtension(n);
            if (ext != ".jpg" && ext != ".jpeg" && ext != ".png") return -1;
            string stem = Path.GetFileNameWithoutExtension(n);
            if (stem.StartsWith(appId + "_", StringComparison.Ordinal)) stem = stem.Substring(appId.Length + 1);
            bool big = stem.EndsWith("_2x", StringComparison.Ordinal);
            if (big) stem = stem.Substring(0, stem.Length - 3);
            int rank;
            if (stem == "library_600x900") rank = 0;
            else if (stem == "library_capsule") rank = 1;
            else if (stem.StartsWith("library_600x900_", StringComparison.Ordinal)) rank = 2;   // variante traducida
            else if (stem.StartsWith("library_capsule_", StringComparison.Ordinal)) rank = 3;
            else return -1;
            return big ? rank + 4 : rank;   // la de doble tamaño no hace falta para una tarjeta
        }

        /// <summary>
        /// La ilustración de arranque de un juego hecho con Unreal Engine (Content\Splash\Splash.bmp), o null. Solo sirve como
        /// carátula si es vertical o cuadrada: lo habitual es un rótulo apaisado con el logotipo, que no se usa.
        /// </summary>
        public static string UnrealSplash(string exePath)
        {
            try
            {
                if (string.IsNullOrEmpty(exePath)) return null;
                DirectoryInfo bin = Directory.GetParent(exePath);                       // ...\Binaries\Win64
                if (bin == null || bin.Parent == null || bin.Parent.Parent == null) return null;
                if (!string.Equals(bin.Parent.Name, "Binaries", StringComparison.OrdinalIgnoreCase)) return null;
                string f = Path.Combine(bin.Parent.Parent.FullName, @"Content\Splash\Splash.bmp");
                int w, h;
                if (!File.Exists(f) || !BmpSize(f, out w, out h)) return null;
                return (w >= 300 && h >= w) ? f : null;
            }
            catch { return null; }
        }

        /// <summary>Ancho y alto de un archivo BMP, leídos de su cabecera.</summary>
        public static bool BmpSize(string file, out int width, out int height)
        {
            width = 0;
            height = 0;
            try
            {
                byte[] head = new byte[26];
                using (FileStream fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    if (fs.Read(head, 0, head.Length) != head.Length) return false;
                }
                if (head[0] != (byte)'B' || head[1] != (byte)'M') return false;
                width = BitConverter.ToInt32(head, 18);
                height = Math.Abs(BitConverter.ToInt32(head, 22));
                return width > 0 && height > 0;
            }
            catch { return false; }
        }
    }

    /// <summary>Un programa de la lista "Aplicaciones instaladas" de Windows.</summary>
    public sealed class UninstallEntry
    {
        /// <summary>"HKLM" o "HKCU": de dónde salió la entrada.</summary>
        public string Hive = "";
        public string DisplayName = "", InstallLocation = "", UninstallString = "";
    }

    /// <summary>Cómo se desinstala un juego en este equipo.</summary>
    public sealed class UninstallPlan
    {
        /// <summary>true: hay un desinstalador que abrir (File y Args). false: no lo hay, y Steps dice cómo hacerlo a mano.</summary>
        public bool Direct;
        /// <summary>Programa o dirección (steam://...) que abre la desinstalación, y sus argumentos.</summary>
        public string File = "", Args = "";
        /// <summary>Quién hace la desinstalación: "Steam", "el desinstalador de Valorant", "Epic Games Launcher".</summary>
        public string Via = "";
        /// <summary>Sin desinstalador directo: el motivo, en una frase.</summary>
        public string Why = "";
        public string[] Steps = new string[0];
        /// <summary>Sin desinstalador directo: botón que lleva al sitio donde se hace (texto y dirección), si lo hay.</summary>
        public string OpenText, OpenTarget;
    }

    /// <summary>
    /// Desinstalar un juego. TweakLedger no borra archivos de ningún juego: abre el desinstalador que el propio juego o su
    /// lanzador registraron en Windows (el mismo que abre "Aplicaciones instaladas"), y es ese programa el que desinstala.
    /// No todos piden confirmación (Windows pregunta antes de abrirlos), así que la interfaz pregunta primero.
    /// Si no hay ninguno, explica los pasos. Aquí solo se decide qué abrir; abrirlo es cosa de la interfaz.
    /// </summary>
    public static class GameUninstall
    {
        private const string UninstallKey = @"Microsoft\Windows\CurrentVersion\Uninstall";

        /// <summary>Los programas que Windows lista como instalados (para todos los usuarios y para este), con su desinstalador.</summary>
        public static List<UninstallEntry> ReadEntries()
        {
            List<UninstallEntry> l = new List<UninstallEntry>();
            foreach (string[] k in new[]
            {
                new[] { "HKLM", @"SOFTWARE\" + UninstallKey },
                new[] { "HKLM", @"SOFTWARE\WOW6432Node\" + UninstallKey },
                new[] { "HKCU", @"Software\" + UninstallKey }
            })
            {
                try
                {
                    using (RegistryKey root = Reg.OpenRoot(k[0]))
                    using (RegistryKey key = root.OpenSubKey(k[1], false))
                    {
                        if (key == null) continue;
                        foreach (string name in key.GetSubKeyNames())
                        {
                            try
                            {
                                using (RegistryKey sub = key.OpenSubKey(name, false))
                                {
                                    if (sub == null) continue;
                                    string display = sub.GetValue("DisplayName") as string, cmd = sub.GetValue("UninstallString") as string;
                                    if (string.IsNullOrEmpty(display) || string.IsNullOrEmpty(cmd)) continue;
                                    UninstallEntry e = new UninstallEntry();
                                    e.Hive = k[0];
                                    e.DisplayName = display;
                                    e.UninstallString = cmd;
                                    e.InstallLocation = sub.GetValue("InstallLocation") as string ?? "";
                                    l.Add(e);
                                }
                            }
                            catch { }   // una entrada ilegible no impide leer las demás
                        }
                    }
                }
                catch (Exception ex) { Logger.Warn("Programas instalados ({0}): {1}", k[0], ex.Message); }
            }
            return l;
        }

        /// <summary>Una carpeta en forma comparable: barras de Windows, sin comillas ni barra final. null si está vacía.</summary>
        public static string NormDir(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string p = path.Trim().Trim('"').Replace('/', '\\').TrimEnd('\\');
            return p.Length == 0 ? null : p;
        }

        /// <summary>¿Es path esa carpeta o está dentro de ella?</summary>
        public static bool Inside(string path, string dir)
        {
            string p = NormDir(path), d = NormDir(dir);
            if (p == null || d == null) return false;
            if (p.Length == d.Length) return string.Equals(p, d, StringComparison.OrdinalIgnoreCase);
            return p.Length > d.Length && p.StartsWith(d, StringComparison.OrdinalIgnoreCase) && p[d.Length] == '\\';
        }

        /// <summary>Niveles de una carpeta por debajo de la unidad: C:\Juegos\X tiene 2.</summary>
        private static int Depth(string dir)
        {
            int n = 0;
            foreach (char c in dir) if (c == '\\') n++;
            return n;
        }

        /// <summary>Un nombre sin mayúsculas, signos ni marcas (®, ™), para compararlo.</summary>
        public static string Plain(string s)
        {
            StringBuilder sb = new StringBuilder();
            bool gap = false;
            foreach (char c in (s ?? "").ToLowerInvariant())
            {
                if (c == '\u00AE' || c == '\u2122' || c == '\u00A9') continue;
                if (char.IsLetterOrDigit(c))
                {
                    if (gap && sb.Length > 0) sb.Append(' ');
                    gap = false;
                    sb.Append(c);
                }
                else gap = true;
            }
            return sb.ToString();
        }

        private static bool NameMatches(GameDef d, string display)
        {
            string n = Plain(display);
            if (n.Length == 0) return false;
            if (n == Plain(d.Name)) return true;
            foreach (string alias in d.UninstallNames) if (n == Plain(alias)) return true;
            return false;
        }

        private static string Resolve(string exe)
        {
            // Un nombre suelto (MsiExec.exe) es un programa de Windows.
            if (exe.IndexOf('\\') < 0 && exe.IndexOf('/') < 0)
            {
                try { return Path.Combine(Environment.SystemDirectory, exe); }
                catch (ArgumentException) { return exe; }   // caracteres que una ruta no admite: no es un programa
            }
            return exe.Replace('/', '\\');
        }

        /// <summary>
        /// ¿Es una ruta completa, con su unidad (C:\...) o su servidor (\\servidor\...)? Una ruta relativa se buscaría desde
        /// la carpeta de TweakLedger y el Explorador la abriría desde la suya: no se sabría qué programa se abre.
        /// </summary>
        private static bool Rooted(string path)
        {
            if (path.Length >= 3 && char.IsLetter(path[0]) && path[1] == ':' && path[2] == '\\') return true;
            return path.Length > 2 && path[0] == '\\' && path[1] == '\\';
        }

        /// <summary>
        /// Separa la orden de desinstalación en programa y argumentos. La orden puede venir entre comillas o sin ellas (y
        /// entonces la ruta puede llevar espacios: el programa llega hasta el primer ".exe" que exista de verdad).
        /// Devuelve false si no es un programa .exe que exista y cuya ruta sea completa.
        /// </summary>
        public static bool SplitCommand(string command, Func<string, bool> exists, out string exe, out string args)
        {
            exe = null;
            args = "";
            string c = Environment.ExpandEnvironmentVariables((command ?? "").Trim());
            if (c.Length == 0) return false;
            string found = null, rest = "";
            if (c[0] == '"')
            {
                int q = c.IndexOf('"', 1);
                if (q < 0) return false;
                found = Resolve(c.Substring(1, q - 1).Trim());
                rest = c.Substring(q + 1).Trim();
            }
            else
            {
                int from = 0;
                while (found == null)
                {
                    int i = c.IndexOf(".exe", from, StringComparison.OrdinalIgnoreCase);
                    if (i < 0) break;
                    int end = i + 4;
                    if (end == c.Length || c[end] == ' ')
                    {
                        string candidate = Resolve(c.Substring(0, end).Trim());
                        if (Rooted(candidate) && exists(candidate)) { found = candidate; rest = c.Substring(end).Trim(); }
                    }
                    from = end;
                }
            }
            if (found == null || !Rooted(found) || !found.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !exists(found)) return false;
            // Windows desinstala los paquetes MSI con /X aunque la entrada diga /I (que abriría la reparación).
            if (string.Equals(Path.GetFileName(found), "msiexec.exe", StringComparison.OrdinalIgnoreCase) && rest.StartsWith("/I", StringComparison.OrdinalIgnoreCase))
                rest = "/X" + rest.Substring(2);
            exe = found;
            args = rest;
            return true;
        }

        public static UninstallPlan Plan(GameInfo g, GameLibrary lib)
        {
            return Plan(g, lib, ReadEntries(), File.Exists);
        }

        /// <summary>
        /// Decide cómo se desinstala el juego. Recibe la lista de programas instalados y la comprobación de archivos para que
        /// la autoprueba lo ejercite con datos inventados.
        /// </summary>
        public static UninstallPlan Plan(GameInfo g, GameLibrary lib, IList<UninstallEntry> entries, Func<string, bool> exists)
        {
            GameDef d = g.Def;
            UninstallPlan p = new UninstallPlan();
            string root = NormDir(g.RootDir ?? g.InstallDir);

            // 1) Un juego de Steam: su dirección abre la ventana "Desinstalar" de Steam.
            string steamDir = (d.SteamApp > 0 && lib != null) ? NormDir(lib.SteamAppDir(d.SteamApp)) : null;
            if (root != null && steamDir != null && (Inside(root, steamDir) || Inside(steamDir, root)))
            {
                p.Direct = true;
                p.File = "steam://uninstall/" + d.SteamApp.ToString(CultureInfo.InvariantCulture);
                p.Via = "Steam";
                return p;
            }

            // 2) El desinstalador que el juego registró en Windows. Tienen que coincidir el nombre Y la carpeta: una entrada
            //    cuya carpeta contiene la del juego puede ser la del lanzador entero (Epic Games Launcher), no la del juego.
            if (root != null && entries != null)
            {
                foreach (UninstallEntry e in entries)
                {
                    if (!NameMatches(d, e.DisplayName)) continue;
                    string exe, args;
                    if (!SplitCommand(e.UninstallString, exists, out exe, out args)) continue;
                    string loc = NormDir(e.InstallLocation);
                    bool related = (loc != null && Depth(loc) >= 2 && (Inside(root, loc) || Inside(loc, root))) || Inside(exe, root);
                    if (!related) continue;
                    p.Direct = true;
                    p.File = exe;
                    p.Args = args;
                    p.Via = Lang.F("el desinstalador de {0}", d.Name);
                    return p;
                }
            }

            // 3) Epic Games Launcher no registra un desinstalador por juego ni tiene una dirección para desinstalar.
            bool epic = false;
            if (root != null && lib != null)
                foreach (string dir in lib.EpicDirs)
                    if (Inside(root, dir) || Inside(dir, root)) { epic = true; break; }
            if (epic)
            {
                p.Via = "Epic Games Launcher";
                p.Why = Lang.F("{0} se instaló con Epic Games Launcher, que no ofrece un desinstalador aparte: se quita desde su biblioteca.", d.Name);
                p.Steps = new[]
                {
                    "Abre Epic Games Launcher y entra en Biblioteca.",
                    Lang.F("Pulsa los tres puntos (···) de {0} y elige Desinstalar.", d.Name),
                    "Confirma en la ventana que aparece."
                };
                p.OpenText = "Abrir Epic Games Launcher";
                p.OpenTarget = "com.epicgames.launcher://store/library";
                return p;
            }

            // 4) Nada de lo anterior: los pasos generales de Windows.
            p.Via = "Windows";
            p.Why = root == null
                ? Lang.F("TweakLedger reconoce {0} por su archivo de ajustes, pero no encontró su carpeta de instalación, así que no sabe con qué se instaló.", d.Name)
                : Lang.F("TweakLedger no encontró un desinstalador de {0} registrado en Windows.", d.Name);
            p.Steps = new[]
            {
                "Abre Configuración de Windows y entra en Aplicaciones.",
                Lang.F("Busca {0}, pulsa Desinstalar y confirma.", d.Name),
                "Si no aparece ahí, desinstálalo desde el lanzador con el que lo instalaste."
            };
            p.OpenText = "Abrir Aplicaciones de Windows";
            p.OpenTarget = "ms-settings:appsfeatures";
            return p;
        }
    }
}
