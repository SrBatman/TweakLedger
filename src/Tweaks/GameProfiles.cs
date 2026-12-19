using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using TweakLedger.Core;
using Microsoft.Win32;

namespace TweakLedger.Tweaks
{
    /// <summary>Un ajuste del perfil competitivo de un juego: una clave de su archivo de ajustes y el valor que conviene.</summary>
    public sealed class GameSetting
    {
        /// <summary>Nombre de la opción en el menú del juego.</summary>
        public string Label;
        /// <summary>Sección del archivo (solo INI; admite un patrón terminado en *). null en los demás formatos.</summary>
        public string Section;
        public string Key;
        /// <summary>Valor que se escribe.</summary>
        public string Want;
        /// <summary>Otros valores que ya se dan por buenos y no se tocan.</summary>
        public string[] Accept = new string[0];
        /// <summary>Cómo llama el menú del juego a cada valor: "0=Baja;1=Media;2=Alta".</summary>
        public string Names = "";
        /// <summary>El menú del juego solo ofrece esta opción con una gráfica NVIDIA (Reflex): con otra marca no se toca.</summary>
        public bool NvidiaOnly;
        /// <summary>Condición: la opción solo rige si esta otra clave del archivo tiene este valor (la calidad "personalizada",
        /// por ejemplo). Si no se cumple, el juego ignora la opción y TweakLedger no la toca.</summary>
        public string IfSection, IfKey, IfValue;

        public GameSetting(string label, string section, string key, string want, string names, params string[] accept)
        {
            Label = label;
            Section = section;
            Key = key;
            Want = want;
            Names = names ?? "";
            Accept = accept ?? new string[0];
        }

        public GameSetting Nvidia() { NvidiaOnly = true; return this; }

        public GameSetting OnlyIf(string section, string key, string value)
        {
            IfSection = section;
            IfKey = key;
            IfValue = value;
            return this;
        }

        /// <summary>¿Rige esta opción con este archivo y esta gráfica? La clave tiene que estar ya en el archivo.</summary>
        public bool Applies(ConfigDoc doc, bool nvidia)
        {
            if (NvidiaOnly && !nvidia) return false;
            if (IfKey != null && !ConfigDoc.Same(doc.Get(IfSection, IfKey), IfValue)) return false;
            return doc.Get(Section, Key) != null;
        }

        public bool Ok(string current)
        {
            if (ConfigDoc.Same(current, Want)) return true;
            foreach (string a in Accept) if (ConfigDoc.Same(current, a)) return true;
            return false;
        }

        /// <summary>El valor con el nombre que le da el menú del juego, si se conoce.</summary>
        public string NameOf(string value)
        {
            if (value == null) return "";
            foreach (string pair in Names.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = pair.IndexOf('=');
                if (eq > 0 && ConfigDoc.Same(pair.Substring(0, eq), value)) return pair.Substring(eq + 1);
            }
            return value;
        }
    }

    /// <summary>Un juego que TweakLedger conoce: sus procesos, dónde guarda sus ajustes y qué conviene poner para competir.</summary>
    public sealed class GameDef
    {
        public string Key, Name;
        /// <summary>Procesos del juego; el primero es el principal. Sirven para el perfil de NVIDIA, la prioridad y Game Boost.</summary>
        public string[] Exes = new string[0];
        public int SteamApp;
        /// <summary>Rutas posibles del ejecutable dentro de la carpeta de instalación (se usa la primera que exista).</summary>
        public string[] ExeInInstall = new string[0];
        /// <summary>FindExe devuelve la ruta completa del ejecutable; FindInstall, la carpeta del juego; FindConfig, su archivo de ajustes.</summary>
        public Func<GameLibrary, string> FindExe, FindInstall, FindConfig;
        public ConfigFormat Format;
        /// <summary>Perfil competitivo. Vacío si TweakLedger no edita el archivo de este juego.</summary>
        public GameSetting[] Settings = new GameSetting[0];
        /// <summary>Si no se edita el archivo: el motivo, en una frase.</summary>
        public string ConfigWhyNot;
        /// <summary>Particularidad del archivo de este juego que conviene saber antes de aplicar (una o dos frases).</summary>
        public string ConfigNote = "";
        /// <summary>Lo que conviene poner a mano en el menú del juego (se muestra siempre).</summary>
        public string[] MenuGuide = new string[0];
        /// <summary>Aviso propio del juego al cambiar su prioridad (anti-cheat).</summary>
        public string PriorityNote = "";
        public Risk PriorityRisk = Risk.Moderado;
        /// <summary>El perfil de ajustes no se ha probado en una instalación real del juego.</summary>
        public bool Untested = true;

        // ---- Optimizaciones de pantalla completa (la casilla de Compatibilidad de Windows; ver FullscreenOpt) ----
        /// <summary>Procesos que dibujan el juego; null = todos los de Exes. Sirve para dejar fuera el arranque del anti-cheat.</summary>
        public string[] RenderExes;
        /// <summary>Otros programas del juego donde su estudio indica marcar la casilla (rutas dentro de la carpeta raíz).</summary>
        public string[] FsoAlso = new string[0];
        /// <summary>Motivo por el que la casilla no sirve en este juego (solo usa DirectX 12, por ejemplo); null si sirve.</summary>
        public string FsoWhyNot;
        /// <summary>Particularidad de este juego con la casilla (una o dos frases).</summary>
        public string FsoNote = "";
        /// <summary>Programa del lanzador que abre el juego: si ya tiene la casilla marcada, el detalle lo enseña.</summary>
        public Func<GameLibrary, string> FsoLauncher;

        // ---- Tarjeta del juego y desinstalación (ver GameArt y GameUninstall) ----
        /// <summary>Carpeta raíz del juego cuando no es la del ejecutable; sirve para abrirla y para reconocer su desinstalador.</summary>
        public Func<GameLibrary, string> FindRoot;
        /// <summary>Archivo (.ico o .exe) con el icono del juego, si el de su ejecutable principal no sirve.</summary>
        public Func<GameLibrary, string> FindIcon;
        /// <summary>Otros nombres con los que el juego figura en "Aplicaciones instaladas" de Windows.</summary>
        public string[] UninstallNames = new string[0];
        /// <summary>Lo que conviene saber antes de desinstalarlo (una o dos frases).</summary>
        public string UninstallNote = "";
    }

    /// <summary>Un juego conocido tal como está en este equipo.</summary>
    public sealed class GameInfo
    {
        public GameDef Def;
        public bool Installed;
        public string InstallDir, ExePath, ConfigFile;
        /// <summary>Carpeta raíz del juego: la que se abre desde su tarjeta y la que reconoce a su desinstalador. Si el juego
        /// no indica otra, es InstallDir.</summary>
        public string RootDir;
        /// <summary>Todos los ejecutables del juego que existen en su carpeta (algunos juegos traen uno por API gráfica).</summary>
        public List<string> ExePaths = new List<string>();
    }

    /// <summary>
    /// Dónde buscan los juegos sus archivos en este equipo: carpetas del usuario y bibliotecas de Steam y Epic. Todo es de solo
    /// lectura. La autoprueba crea una biblioteca falsa en una carpeta temporal para probar la detección sin juegos instalados.
    /// </summary>
    public sealed class GameLibrary
    {
        public string Documents = "", LocalAppData = "", SavedGames = "", UserProfile = "";
        /// <summary>Carpetas raíz de Steam (donde está steam.exe).</summary>
        public List<string> SteamRoots = new List<string>();
        /// <summary>Instalaciones de Epic Games: carpeta de cada juego.</summary>
        public List<string> EpicDirs = new List<string>();
        /// <summary>
        /// Juegos (clave de GameDef) que el usuario desinstaló desde TweakLedger. Casi todos dejan su archivo de ajustes en el
        /// disco, y sin esta lista ese archivo bastaría para seguir dándolos por instalados. Un juego de la lista vuelve a
        /// contar en cuanto se encuentra otra vez su carpeta.
        /// </summary>
        public HashSet<string> Gone = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Dónde se guarda esa lista en los ajustes de la interfaz: claves separadas por "|".</summary>
        public const string GoneSetting = "games.uninstalled";
        private List<string> steamLibraries;

        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);

        private static string KnownFolder(string guid)
        {
            IntPtr p = IntPtr.Zero;
            try
            {
                Guid g = new Guid(guid);
                if (SHGetKnownFolderPath(ref g, 0, IntPtr.Zero, out p) != 0 || p == IntPtr.Zero) return "";
                return Marshal.PtrToStringUni(p) ?? "";
            }
            catch { return ""; }
            finally { if (p != IntPtr.Zero) Marshal.FreeCoTaskMem(p); }
        }

        private static string Slashes(string path)
        {
            return (path ?? "").Replace('/', Path.DirectorySeparatorChar).TrimEnd(Path.DirectorySeparatorChar);
        }

        /// <summary>La biblioteca real de este equipo.</summary>
        public static GameLibrary Detect()
        {
            GameLibrary l = Places();
            try
            {
                foreach (string key in UserSettings.Current.GetUi(GoneSetting, "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)) l.Gone.Add(key);
            }
            catch (Exception ex) { Logger.Warn("Juegos desinstalados: {0}", ex.Message); }
            return l;
        }

        /// <summary>
        /// Las carpetas del usuario y de los lanzadores de este equipo, sin lo que TweakLedger tiene anotado en sus ajustes. Es lo
        /// que se usa mientras esos ajustes todavía no se pueden leer: al traer los datos de una versión anterior.
        /// </summary>
        public static GameLibrary Places()
        {
            GameLibrary l = new GameLibrary();
            try
            {
                l.Documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                l.LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                l.UserProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                l.SavedGames = KnownFolder("4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4");
                if (l.SavedGames.Length == 0 && l.UserProfile.Length > 0) l.SavedGames = Path.Combine(l.UserProfile, "Saved Games");
            }
            catch (Exception ex) { Logger.Warn("Carpetas del usuario: {0}", ex.Message); }
            try
            {
                foreach (string[] k in new[]
                {
                    new[] { "HKCU", @"Software\Valve\Steam", "SteamPath" },
                    new[] { "HKLM", @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath" },
                    new[] { "HKLM", @"SOFTWARE\Valve\Steam", "InstallPath" }
                })
                {
                    string p = Slashes(Reg.GetString(k[0], k[1], k[2]));
                    if (p.Length > 0 && Directory.Exists(p) && !Has(l.SteamRoots, p)) l.SteamRoots.Add(p);
                }
            }
            catch (Exception ex) { Logger.Warn("Steam: {0}", ex.Message); }
            try
            {
                string dat = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\UnrealEngineLauncher\LauncherInstalled.dat");
                if (File.Exists(dat))
                {
                    EpicInstalled ei = Json.Deserialize<EpicInstalled>(File.ReadAllText(dat, Encoding.UTF8));
                    if (ei != null && ei.InstallationList != null)
                        foreach (EpicItem it in ei.InstallationList)
                        {
                            // Un mismo juego puede figurar varias veces (el juego y sus complementos comparten carpeta).
                            if (it == null || string.IsNullOrEmpty(it.InstallLocation)) continue;
                            string dir = Slashes(it.InstallLocation);
                            if (dir.Length > 0 && !Has(l.EpicDirs, dir)) l.EpicDirs.Add(dir);
                        }
                }
            }
            catch (Exception ex) { Logger.Warn("Epic: {0}", ex.Message); }
            return l;
        }

        /// <summary>Anota (o deja de anotar) que el usuario desinstaló un juego desde TweakLedger.</summary>
        public static void RememberGone(string gameKey, bool gone)
        {
            try
            {
                List<string> keys = new List<string>();
                foreach (string k in UserSettings.Current.GetUi(GoneSetting, "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
                    if (!string.Equals(k, gameKey, StringComparison.OrdinalIgnoreCase)) keys.Add(k);
                if (gone) keys.Add(gameKey);
                UserSettings.Current.SetUi(GoneSetting, keys.Count == 0 ? null : string.Join("|", keys.ToArray()));
            }
            catch (Exception ex) { Logger.Warn("Juegos desinstalados: {0}", ex.Message); }
        }

        private static bool Has(List<string> list, string path)
        {
            foreach (string s in list) if (string.Equals(s, path, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Bibliotecas de Steam: la carpeta de Steam y las que el usuario añadió en otros discos (libraryfolders.vdf).</summary>
        public List<string> SteamLibraries()
        {
            if (steamLibraries != null) return steamLibraries;
            List<string> libs = new List<string>();
            string twoSlashes = new string(Path.DirectorySeparatorChar, 2), oneSlash = new string(Path.DirectorySeparatorChar, 1);
            foreach (string root in SteamRoots)
            {
                if (!Has(libs, root)) libs.Add(root);
                try
                {
                    string vdf = Path.Combine(root, @"steamapps\libraryfolders.vdf");
                    if (!File.Exists(vdf)) continue;
                    foreach (string raw in File.ReadAllLines(vdf))
                    {
                        string line = raw.Trim();
                        if (!line.StartsWith("\"path\"", StringComparison.OrdinalIgnoreCase)) continue;
                        int a = line.IndexOf('"', 6), b = line.LastIndexOf('"');
                        if (a < 0 || b <= a) continue;
                        string p = Slashes(line.Substring(a + 1, b - a - 1).Replace(twoSlashes, oneSlash));
                        if (p.Length > 0 && Directory.Exists(p) && !Has(libs, p)) libs.Add(p);
                    }
                }
                catch (Exception ex) { Logger.Warn("Bibliotecas de Steam: {0}", ex.Message); }
            }
            steamLibraries = libs;
            return libs;
        }

        /// <summary>Carpeta de instalación de un juego de Steam (por su número de aplicación), o null si no está instalado.</summary>
        public string SteamAppDir(int appId)
        {
            if (appId <= 0) return null;
            foreach (string lib in SteamLibraries())
            {
                try
                {
                    string acf = Path.Combine(lib, "steamapps", "appmanifest_" + appId.ToString(CultureInfo.InvariantCulture) + ".acf");
                    if (!File.Exists(acf)) continue;
                    string dir = ConfigDoc.Load(acf, ConfigFormat.KeyValues).Get(null, "installdir");
                    if (string.IsNullOrEmpty(dir)) continue;
                    string full = Path.Combine(lib, "steamapps", "common", dir);
                    if (Directory.Exists(full)) return full;
                }
                catch (Exception ex) { Logger.Warn("Steam {0}: {1}", appId, ex.Message); }
            }
            return null;
        }

        /// <summary>El archivo más reciente con esa ruta dentro de las cuentas de Steam del equipo (userdata\cuenta\juego\...), o null.</summary>
        public string SteamUserFile(int appId, string relative)
        {
            string best = null;
            DateTime bestTime = DateTime.MinValue;
            foreach (string root in SteamRoots)
            {
                try
                {
                    string users = Path.Combine(root, "userdata");
                    if (!Directory.Exists(users)) continue;
                    foreach (string user in Directory.GetDirectories(users))
                    {
                        string f = Path.Combine(user, appId.ToString(CultureInfo.InvariantCulture), relative);
                        if (!File.Exists(f)) continue;
                        DateTime t = File.GetLastWriteTimeUtc(f);
                        if (best == null || t > bestTime) { best = f; bestTime = t; }
                    }
                }
                catch (Exception ex) { Logger.Warn("Cuentas de Steam: {0}", ex.Message); }
            }
            return best;
        }

        /// <summary>Carpeta de un juego de Epic cuya ruta termina con ese nombre, o null.</summary>
        public string EpicDir(string folderName)
        {
            foreach (string d in EpicDirs)
                if (string.Equals(Path.GetFileName(d), folderName, StringComparison.OrdinalIgnoreCase) && Directory.Exists(d)) return d;
            return null;
        }

        /// <summary>El archivo si existe; si no, null.</summary>
        public static string IfFile(string path)
        {
            try { return (!string.IsNullOrEmpty(path) && File.Exists(path)) ? path : null; } catch { return null; }
        }

        /// <summary>
        /// El archivo más reciente con ese nombre dentro de las subcarpetas directas de una carpeta (juegos que guardan los
        /// ajustes en una carpeta por cuenta), o null.
        /// </summary>
        public static string NewestInSubfolders(string folder, string fileName)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return null;
                string best = null;
                DateTime bestTime = DateTime.MinValue;
                foreach (string sub in Directory.GetDirectories(folder))
                {
                    string f = Path.Combine(sub, fileName);
                    if (!File.Exists(f)) continue;
                    DateTime t = File.GetLastWriteTimeUtc(f);
                    if (best == null || t > bestTime) { best = f; bestTime = t; }
                }
                return best;
            }
            catch { return null; }
        }
    }
}
