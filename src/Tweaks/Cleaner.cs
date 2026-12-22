using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    public sealed class CleanReport
    {
        public long Freed;
        public int Deleted;
        public int Skipped;
        public string Note;
    }

    public sealed class CleanTarget
    {
        public string Id;
        public string Name;
        public string Description;
        public bool DefaultChecked;
        /// <summary>Bytes recuperables estimados; -1 = no medible.</summary>
        public Func<long> Measure;
        public Func<CleanReport> Clean;
    }

    /// <summary>Una carpeta que se limpia, y con qué permisos.</summary>
    internal sealed class CleanFolder
    {
        public readonly string Path;
        /// <summary>
        /// Es de Windows: se limpia como administrador, y solo si está en su sitio de verdad. Las demás son del usuario y se limpian
        /// con los permisos normales de su cuenta (ver UserRights).
        /// </summary>
        public readonly bool OfWindows;

        public CleanFolder(string path, bool ofWindows)
        {
            Path = path;
            OfWindows = ofWindows;
        }

        public T Do<T>(Func<T> work) { return OfWindows ? work() : UserRights.Run(work); }
    }

    /// <summary>
    /// Limpieza de archivos basura. En varias de estas carpetas puede escribir cualquiera, y mientras se limpian otro programa podría
    /// cambiar una subcarpeta por un enlace a otro sitio. Por eso la carpeta se abre una vez y todo lo demás sale de ella: lo que
    /// hay dentro se lee de la carpeta abierta, y cada archivo se abre por su nombre desde la que lo contiene, se comprueba dónde
    /// está de verdad y se borra ese mismo (ver SafeFile). No se sigue ningún enlace ni se borra nada que esté fuera.
    /// </summary>
    public static class Cleaner
    {
        private static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        private static readonly string Win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        private static readonly string ProgData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

        // ------------------------------------------------------------------ recorrido seguro
        /// <summary>
        /// Recorre una carpeta ya abierta y sus subcarpetas, y avisa de cada archivo con la carpeta abierta en la que está. Cada
        /// subcarpeta se abre a partir de la que la contiene, no de su ruta: da igual que otro programa la cambie por un enlace a
        /// mitad del recorrido. En los enlaces no se entra.
        /// </summary>
        private static void Walk(SafeFile dir, SafeFile root, Action<SafeFile, SafeFile.Entry> onFile, int depth)
        {
            if (depth > 64) return;
            List<SafeFile.Entry> entries;
            try { entries = dir.Children(); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            foreach (SafeFile.Entry e in entries)
                if (!e.IsFolder) onFile(dir, e);
            foreach (SafeFile.Entry e in entries)
            {
                if (!e.IsFolder || e.IsLink) continue; // no seguir uniones
                try
                {
                    using (SafeFile sub = dir.ChildFolder(e.Name))
                        if (IsPlainFolder(sub, root)) Walk(sub, root, onFile, depth + 1);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>Lo abierto es una carpeta de verdad (no un enlace puesto después de mirarla) y está dentro de la que se limpia.</summary>
        private static bool IsPlainFolder(SafeFile f, SafeFile root)
        {
            return f != null && f.IsFolder && !f.IsLink && f.IsInside(root);
        }

        private static bool OldEnough(DateTime createdUtc, DateTime writtenUtc, TimeSpan minAge)
        {
            DateTime limit = DateTime.UtcNow - minAge;
            return minAge <= TimeSpan.Zero || (writtenUtc < limit && createdUtc < limit);
        }

        private static string Norm(string p)
        {
            try { return Path.GetFullPath(p).TrimEnd('\\').ToLowerInvariant(); }
            catch { return null; }
        }

        /// <summary>
        /// Barrera de seguridad: la carpeta debe existir, NO ser un enlace/union y NO ser una carpeta
        /// critica (raiz de disco, perfil, Windows, Program Files, AppData, ProgramData...).
        /// </summary>
        public static bool IsSafeRoot(string path)
        {
            if (string.IsNullOrEmpty(path) || !Directory.Exists(path)) return false;
            string n = Norm(path);
            if (n == null) return false;
            try
            {
                if ((new DirectoryInfo(path).Attributes & FileAttributes.ReparsePoint) != 0) return false;
                string root = Path.GetPathRoot(Path.GetFullPath(path));
                if (root == null || n == root.TrimEnd('\\').ToLowerInvariant()) return false;
            }
            catch { return false; }
            Environment.SpecialFolder[] forbidden =
            {
                Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.Windows, Environment.SpecialFolder.System,
                Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ApplicationData,
                Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.CommonApplicationData,
                Environment.SpecialFolder.Desktop, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.Personal
            };
            foreach (Environment.SpecialFolder sf in forbidden)
            {
                string f = Environment.GetFolderPath(sf);
                if (!string.IsNullOrEmpty(f) && Norm(f) == n) return false;
            }
            return true;
        }

        /// <summary>%TEMP% solo se limpia si es una carpeta "Temp" de verdad (no D:\ ni el perfil por un TEMP mal configurado).</summary>
        private static string SafeUserTemp()
        {
            string t = Path.GetTempPath();
            string n = Norm(t);
            if (n == null || !n.EndsWith("\\temp") && !n.Contains("\\temp\\")) return null;
            return IsSafeRoot(t) ? t : null;
        }

        internal static long DirSize(CleanFolder folder, TimeSpan minAge, string pattern)
        {
            return folder.Do(() =>
            {
                long total = 0;
                try
                {
                    // Solo se mide: se abre sin impedir que su dueño la borre o la renombre mientras tanto.
                    using (SafeFile root = OpenRoot(folder, false))
                    {
                        if (root == null) return total;
                        Walk(root, root, (dir, f) =>
                        {
                            if (pattern != null && !Matches(f.Name, pattern)) return;
                            if (OldEnough(f.CreatedUtc, f.WrittenUtc, minAge)) total += f.Length;
                        }, 0);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                return total;
            });
        }

        private static bool Matches(string name, string pattern)
        {
            // patrones simples: "*.log", "thumbcache_*.db"
            int star = pattern.IndexOf('*');
            if (star < 0) return string.Equals(name, pattern, StringComparison.OrdinalIgnoreCase);
            string pre = pattern.Substring(0, star);
            string post = pattern.Substring(star + 1);
            return name.Length >= pre.Length + post.Length &&
                   name.StartsWith(pre, StringComparison.OrdinalIgnoreCase) &&
                   name.EndsWith(post, StringComparison.OrdinalIgnoreCase);
        }

        internal static CleanReport CleanDir(CleanFolder folder, TimeSpan minAge, string pattern, CleanReport rep)
        {
            if (rep == null) rep = new CleanReport();
            if (string.IsNullOrEmpty(folder.Path)) return rep;
            return folder.Do(() =>
            {
                if (!Directory.Exists(folder.Path)) return rep;
                try
                {
                    using (SafeFile root = OpenRoot(folder, true))
                    {
                        if (root == null)
                        {
                            Logger.Warn("Limpieza: se omite {0} (carpeta protegida o enlace)", folder.Path);
                            return rep;
                        }
                        Walk(root, root, (dir, f) =>
                        {
                            if (pattern != null && !Matches(f.Name, pattern)) return;
                            if (OldEnough(f.CreatedUtc, f.WrittenUtc, minAge)) DeleteFile(dir, f.Name, root, minAge, rep);
                        }, 0);
                        if (pattern == null) RemoveEmptyDirs(root, root, minAge, 0);
                    }
                }
                catch (IOException ex) { NotOpened(folder.Path, ex, rep); }
                catch (UnauthorizedAccessException ex) { NotOpened(folder.Path, ex, rep); }
                return rep;
            });
        }

        /// <summary>Una carpeta que no se deja abrir no impide limpiar las demás, y cuenta como algo que se quedó sin borrar.</summary>
        private static void NotOpened(string path, Exception why, CleanReport rep)
        {
            Logger.Warn("Limpieza: no se pudo abrir {0}: {1}", path, why.Message);
            rep.Skipped++;
        }

        /// <summary>
        /// La carpeta abierta: es la única vez que se llega a ella por su ruta. Con keep, además, nadie puede cambiarla por otra
        /// mientras se limpia. null si no es una que se deba limpiar.
        /// </summary>
        private static SafeFile OpenRoot(CleanFolder folder, bool keep)
        {
            if (!IsSafeRoot(folder.Path)) return null;
            SafeFile root = keep ? SafeFile.Hold(folder.Path) : SafeFile.Folder(folder.Path);
            if (root == null) return null;
            bool inPlace = !folder.OfWindows || string.Equals(root.RealPath, Path.GetFullPath(folder.Path).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
            if (root.IsFolder && !root.IsLink && inPlace) return root;
            root.Dispose();
            return null;
        }

        /// <summary>
        /// Borra un archivo de una carpeta ya abierta, solo si está de verdad dentro de la que se limpia. Si es un enlace, borra el
        /// enlace y no aquello a lo que apunta.
        /// </summary>
        internal static void DeleteFile(SafeFile dir, string name, SafeFile root, TimeSpan minAge, CleanReport rep)
        {
            try
            {
                using (SafeFile f = dir.ChildForDeleting(name))
                {
                    if (f == null) return;                      // ya no está
                    if (f.IsFolder || !f.IsInside(root) || !OldEnough(f.CreatedUtc, f.WrittenUtc, minAge) || !f.Delete())
                    {
                        rep.Skipped++;
                        return;
                    }
                    if (f.Links == 1) rep.Freed += f.Length;    // con otro nombre en otra carpeta, su contenido sigue en el disco
                    rep.Deleted++;
                }
            }
            catch { rep.Skipped++; }
        }

        /// <summary>Borra subcarpetas vacias que tambien sean antiguas (no las que una app acaba de crear).</summary>
        internal static void RemoveEmptyDirs(SafeFile dir, SafeFile root, TimeSpan minAge, int depth)
        {
            if (depth > 64) return;
            List<SafeFile.Entry> entries;
            try { entries = dir.Children(); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            foreach (SafeFile.Entry e in entries)
            {
                if (!e.IsFolder || e.IsLink) continue;
                try
                {
                    using (SafeFile sub = dir.ChildFolder(e.Name))
                        if (IsPlainFolder(sub, root)) RemoveEmptyDirs(sub, root, minAge, depth + 1);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                try
                {
                    using (SafeFile f = dir.ChildForDeleting(e.Name))
                    {
                        // Windows no borra una carpeta que no esté vacía.
                        if (f != null && f.IsFolder && !f.IsLink && f.IsInside(root) && OldEnough(f.CreatedUtc, f.WrittenUtc, minAge)) f.Delete();
                    }
                }
                catch { }
            }
        }

        // ------------------------------------------------------------------ papelera
        /// <summary>
        /// Las carpetas de la Papelera de esta cuenta, una por disco. En un disco sin permisos por archivo (FAT, exFAT) hay una
        /// sola para todas las cuentas.
        /// </summary>
        private static List<string> Bins()
        {
            List<string> all = new List<string>();
            string account;
            using (WindowsIdentity me = WindowsIdentity.GetCurrent()) account = me.User.Value;
            foreach (DriveInfo d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                    string bin = Path.Combine(d.RootDirectory.FullName, "$Recycle.Bin");
                    bool shared = d.DriveFormat.IndexOf("FAT", StringComparison.OrdinalIgnoreCase) >= 0;
                    all.Add(shared ? bin : Path.Combine(bin, account));
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return all;
        }

        /// <summary>
        /// Vacía la Papelera de esta cuenta en un disco. Se hace aquí, archivo por archivo (ver DeleteFile), y no con la función
        /// de Windows que vacía la Papelera: esa trabajaría con los permisos de administrador de TweakLedger en una carpeta donde
        /// escribe cualquier programa del usuario.
        ///
        /// Primero con los permisos normales de la cuenta, que es de quien es la carpeta. Lo que así no se deja (lo que se borró
        /// de una carpeta de programas llega a la Papelera con los permisos de allí, y la cuenta sola no puede quitarlo) se quita
        /// después como administrador, y eso solo si la carpeta está en su sitio de verdad, igual que con las de Windows.
        /// </summary>
        private static void EmptyAccountBin(string path, CleanReport rep)
        {
            CleanReport own = new CleanReport();
            if (!EmptyBin(new CleanFolder(path, false), own)) return;
            rep.Freed += own.Freed;
            rep.Deleted += own.Deleted;
            if (own.Skipped > 0 && !(Elevation.IsAdmin() && EmptyBin(new CleanFolder(path, true), rep))) rep.Skipped += own.Skipped;
        }

        /// <summary>
        /// Vacía una carpeta de la Papelera. Dentro, cada cosa borrada es una pareja: $R… con lo que se borró (un archivo o una
        /// carpeta entera) y $I… con su ficha (de dónde venía y cuándo). Se quita primero lo borrado y la ficha solo si eso ya no
        /// está: lo que no se deja borrar sigue en la Papelera, a la vista. Lo demás (desktop.ini, que hace de esa carpeta la
        /// Papelera) no se toca. Devuelve false si esa carpeta no es una que se deba vaciar.
        /// </summary>
        internal static bool EmptyBin(CleanFolder bin, CleanReport rep)
        {
            if (string.IsNullOrEmpty(bin.Path)) return false;
            return bin.Do(() =>
            {
                using (SafeFile root = OpenRoot(bin, true))
                {
                    if (root == null) return false;
                    try
                    {
                        List<SafeFile.Entry> all = root.Children();
                        foreach (SafeFile.Entry item in all)
                            if (item.Name.StartsWith("$R", StringComparison.OrdinalIgnoreCase)) DeleteItem(root, item, root, rep, 0);
                        foreach (SafeFile.Entry card in all)
                        {
                            if (card.IsFolder || !card.Name.StartsWith("$I", StringComparison.OrdinalIgnoreCase)) continue;
                            if (!Exists(root, "$R" + card.Name.Substring(2))) DeleteFile(root, card.Name, root, TimeSpan.Zero, rep);
                        }
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    return true;
                }
            });
        }

        /// <summary>¿Sigue habiendo algo con ese nombre en la carpeta? Si no se puede saber, se da por hecho que sí.</summary>
        private static bool Exists(SafeFile dir, string name)
        {
            try
            {
                using (SafeFile f = dir.ChildLook(name)) return f != null;
            }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
        }

        /// <summary>
        /// Borra un archivo, o una carpeta con todo lo que tiene. En un enlace no se entra: se borra el enlace y no aquello a lo
        /// que lleva. Como en DeleteFile, solo se borra lo que está de verdad dentro de esa carpeta.
        /// </summary>
        internal static void DeleteItem(SafeFile parent, SafeFile.Entry item, SafeFile root, CleanReport rep, int depth)
        {
            if (!item.IsFolder)
            {
                DeleteFile(parent, item.Name, root, TimeSpan.Zero, rep);
                return;
            }
            try
            {
                if (!item.IsLink && depth < 64)
                    using (SafeFile dir = parent.ChildFolder(item.Name))
                        if (IsPlainFolder(dir, root))
                            foreach (SafeFile.Entry inner in dir.Children()) DeleteItem(dir, inner, root, rep, depth + 1);
                using (SafeFile f = parent.ChildForDeleting(item.Name))
                {
                    // Windows no borra una carpeta que no esté vacía: si algo de dentro no se dejó borrar, se queda.
                    if (f != null && (!f.IsFolder || !f.IsInside(root) || !f.Delete())) rep.Skipped++;
                }
            }
            catch { rep.Skipped++; }
        }

        // ------------------------------------------------------------------ fabricas
        private static CleanFolder InLocal(string path) { return new CleanFolder(Path.Combine(Local, path), false); }

        private static CleanFolder InWindows(string path) { return new CleanFolder(Path.Combine(Win, path), true); }

        private static CleanFolder InProgramData(string path) { return new CleanFolder(Path.Combine(ProgData, path), true); }

        private static CleanTarget Dirs(string id, string name, string desc, bool def, TimeSpan minAge, string pattern, params CleanFolder[] dirs)
        {
            CleanTarget t = new CleanTarget();
            t.Id = id;
            t.Name = name;
            t.Description = desc;
            t.DefaultChecked = def;
            t.Measure = () =>
            {
                long s = 0;
                foreach (CleanFolder d in dirs) s += DirSize(d, minAge, pattern);
                return s;
            };
            t.Clean = () =>
            {
                CleanReport rep = new CleanReport();
                foreach (CleanFolder d in dirs) CleanDir(d, minAge, pattern, rep);
                return rep;
            };
            return t;
        }

        public static List<CleanTarget> Targets()
        {
            List<CleanTarget> L = new List<CleanTarget>();

            L.Add(Dirs("temp-user", "Temporales del usuario (%TEMP%)",
                "Archivos temporales de instaladores, navegadores y apps. Solo se borran los que tienen más de 24 h; los que estan en uso se omiten.",
                true, TimeSpan.FromHours(24), null, new CleanFolder(SafeUserTemp(), false)));

            L.Add(Dirs("temp-win", "Temporales de Windows",
                "C:\\Windows\\Temp (archivos de más de 24 h).", true, TimeSpan.FromHours(24), null, InWindows("Temp")));

            CleanTarget wu = new CleanTarget();
            wu.Id = "wu-cache";
            wu.Name = "Caché de descargas de Windows Update";
            wu.Description = "Instaladores de actualizaciones ya aplicadas (SoftwareDistribution\\Download). Se detiene y reanuda Windows Update. Se omite si Windows está instalando actualizaciones.";
            wu.DefaultChecked = true;
            CleanFolder wuCache = InWindows(@"SoftwareDistribution\Download");
            wu.Measure = () => DirSize(wuCache, TimeSpan.Zero, null);
            wu.Clean = () =>
            {
                CleanReport rep = new CleanReport();
                if (Services.IsRunning("TrustedInstaller"))
                {
                    rep.Note = "Windows Update está instalando algo ahora; se omitió para no interrumpirlo.";
                    return rep;
                }
                bool wuRun = Services.IsRunning("wuauserv");
                bool bitsRun = Services.IsRunning("BITS");
                Services.Stop("wuauserv");
                Services.Stop("BITS");
                try { CleanDir(wuCache, TimeSpan.Zero, null, rep); }
                finally
                {
                    if (bitsRun) Services.Start("BITS");
                    if (wuRun) Services.Start("wuauserv");
                }
                return rep;
            };
            L.Add(wu);

            CleanFolder doCache = InWindows(@"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache");
            CleanTarget dop = new CleanTarget();
            dop.Id = "do-cache";
            dop.Name = "Caché de Optimización de distribución";
            dop.Description = "Archivos que Windows comparte con otros PCs (P2P de actualizaciones). Se borran con el comando oficial Delete-DeliveryOptimizationCache.";
            dop.DefaultChecked = true;
            dop.Measure = () => DirSize(doCache, TimeSpan.Zero, null);
            dop.Clean = () =>
            {
                CleanReport rep = new CleanReport();
                long before = DirSize(doCache, TimeSpan.Zero, null);
                ShellResult r = Shell.PowerShell("Delete-DeliveryOptimizationCache -Force", 300000);
                long after = DirSize(doCache, TimeSpan.Zero, null);
                rep.Freed = Math.Max(0, before - after);
                if (!r.Ok) rep.Note = r.Error.Trim();
                return rep;
            };
            L.Add(dop);

            L.Add(Dirs("wer", "Informes de errores de Windows",
                "Reportes de fallos ya enviados o en cola (WER).", true, TimeSpan.Zero, null,
                InProgramData(@"Microsoft\Windows\WER\ReportArchive"),
                InProgramData(@"Microsoft\Windows\WER\ReportQueue"),
                InProgramData(@"Microsoft\Windows\WER\Temp"),
                InLocal(@"Microsoft\Windows\WER")));

            CleanTarget dumps = new CleanTarget();
            dumps.Id = "dumps";
            dumps.Name = "Volcados de memoria (crash dumps)";
            dumps.Description = "Archivos .dmp de programas o del sistema que se cerraron con error. Solo sirven para depurar.";
            dumps.DefaultChecked = true;
            CleanFolder[] dumpDirs = { InLocal("CrashDumps"), InWindows("Minidump"), InWindows("LiveKernelReports") };
            string fullDump = Path.Combine(Win, "MEMORY.DMP");
            dumps.Measure = () =>
            {
                long s = DirSize(dumpDirs[0], TimeSpan.Zero, null) + DirSize(dumpDirs[1], TimeSpan.Zero, null) + DirSize(dumpDirs[2], TimeSpan.Zero, "*.dmp");
                try { if (File.Exists(fullDump)) s += new FileInfo(fullDump).Length; } catch { }
                return s;
            };
            dumps.Clean = () =>
            {
                CleanReport rep = new CleanReport();
                CleanDir(dumpDirs[0], TimeSpan.Zero, null, rep);
                CleanDir(dumpDirs[1], TimeSpan.Zero, null, rep);
                CleanDir(dumpDirs[2], TimeSpan.Zero, "*.dmp", rep);
                using (SafeFile windows = SafeFile.Look(Win)) if (windows != null) DeleteFile(windows, Path.GetFileName(fullDump), windows, TimeSpan.Zero, rep);
                return rep;
            };
            L.Add(dumps);

            L.Add(Dirs("game-logs", "Logs y reportes de crash de Fortnite, Valorant, Epic y Riot",
                "Registros de texto y carpetas de crash de los juegos y launchers (no toca configuraciones ni partidas). Se omiten archivos de la última hora.",
                true, TimeSpan.FromHours(1), null,
                InLocal(@"FortniteGame\Saved\Logs"),
                InLocal(@"FortniteGame\Saved\Crashes"),
                InLocal(@"VALORANT\Saved\Logs"),
                InLocal(@"VALORANT\Saved\Crashes"),
                InLocal(@"EpicGamesLauncher\Saved\Logs"),
                InLocal(@"Riot Games\Riot Client\Logs")));

            L.Add(Dirs("cbs-logs", "Logs antiguos de mantenimiento de Windows",
                "C:\\Windows\\Logs\\CBS y DISM con más de 7 días.", true, TimeSpan.FromDays(7), null,
                InWindows(@"Logs\CBS"), InWindows(@"Logs\DISM")));

            L.Add(Dirs("thumbs", "Caché de miniaturas e iconos",
                "Windows la regenera sola. Los archivos en uso por el Explorador se omiten.", false, TimeSpan.Zero, "thumbcache_*.db",
                InLocal(@"Microsoft\Windows\Explorer")));

            L.Add(Dirs("dx-shaders", "Caché de sombreadores DirectX (D3DSCache)",
                "NO recomendado salvo tras actualizar drivers o si hay tirones raros: los juegos tendran que recompilar sombreadores (tirones las primeras partidas).",
                false, TimeSpan.Zero, null, InLocal("D3DSCache")));

            L.Add(Dirs("nv-shaders", "Caché de sombreadores NVIDIA (DXCache/GLCache)",
                "NO recomendado salvo tras actualizar el driver NVIDIA o si Fortnite tiene tirones persistentes. Se reconstruye jugando (las primeras partidas tendran tirones).",
                false, TimeSpan.Zero, null,
                InLocal(@"NVIDIA\DXCache"), InLocal(@"NVIDIA\GLCache"), InLocal(@"NVIDIA Corporation\NV_Cache")));

            CleanTarget bin = new CleanTarget();
            bin.Id = "recycle";
            bin.Name = "Papelera de reciclaje";
            bin.Description = "Vacia la papelera de TODAS las unidades. Es permanente: revisa antes que no haya nada que quieras recuperar.";
            bin.DefaultChecked = false;
            bin.Measure = () =>
            {
                Native.SHQUERYRBINFO info = new Native.SHQUERYRBINFO();
                info.cbSize = Marshal.SizeOf(typeof(Native.SHQUERYRBINFO));
                return Native.SHQueryRecycleBin(null, ref info) == 0 ? info.i64Size : 0;
            };
            bin.Clean = () =>
            {
                CleanReport rep = new CleanReport();
                foreach (string path in Bins())
                {
                    try { EmptyAccountBin(path, rep); }
                    catch (IOException ex) { NotOpened(path, ex, rep); }
                    catch (UnauthorizedAccessException ex) { NotOpened(path, ex, rep); }
                }
                Native.SHUpdateRecycleBinIcon();
                return rep;
            };
            L.Add(bin);

            CleanTarget trim = new CleanTarget();
            trim.Id = "trim";
            trim.Name = "Ejecutar TRIM en las unidades SSD";
            trim.Description = "Optimize-Volume -ReTrim en cada SSD (no toca discos duros). Mantiene la velocidad de escritura del NVMe.";
            trim.DefaultChecked = true;
            trim.Measure = () => -1;
            trim.Clean = () =>
            {
                CleanReport rep = new CleanReport();
                ShellResult r = Shell.PowerShell(
                    "Get-Volume | Where-Object { $_.DriveLetter -and $_.DriveType -eq 'Fixed' } | ForEach-Object { " +
                    "try { $dl = $_.DriveLetter; $pd = Get-Partition -DriveLetter $dl | Get-Disk | Get-PhysicalDisk; " +
                    "if ($pd.MediaType -eq 'SSD') { Optimize-Volume -DriveLetter $dl -ReTrim; Write-Output ('TRIM ' + $dl + ':') } } " +
                    "catch { Write-Output ('Omitido ' + $dl + ': ' + $_.Exception.Message) } }", 900000);
                rep.Note = r.Ok ? r.Output.Trim().Replace(Environment.NewLine, ", ") : ("TRIM fallo: " + r.Error.Trim());
                return rep;
            };
            L.Add(trim);

            CleanTarget dism = new CleanTarget();
            dism.Id = "dism";
            dism.Name = "Limpieza del almacen de componentes (DISM)";
            dism.Description = "Elimina versiones antiguas de componentes de Windows Update. Puede tardar 5-15 minutos. Seguro, pero ya no podras desinstalar actualizaciones antiguas.";
            dism.DefaultChecked = false;
            dism.Measure = () => -1;
            dism.Clean = () =>
            {
                CleanReport rep = new CleanReport();
                ShellResult r = Shell.Run(Shell.Sys("dism.exe"), "/Online /Cleanup-Image /StartComponentCleanup /NoRestart", 3600000);
                rep.Note = r.Ok ? "DISM completado." : ("DISM devolvio " + r.ExitCode + ": " + r.Combined.Trim());
                return rep;
            };
            L.Add(dism);

            return L;
        }
    }
}
