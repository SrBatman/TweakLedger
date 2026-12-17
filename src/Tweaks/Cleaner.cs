using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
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

    /// <summary>Limpieza de archivos basura. Nunca sigue enlaces/uniones (reparse points).</summary>
    public static class Cleaner
    {
        private static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        private static readonly string Win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        private static readonly string ProgData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

        // ------------------------------------------------------------------ recorrido seguro
        private static void Walk(DirectoryInfo dir, Action<FileInfo> onFile, int depth)
        {
            if (depth > 64) return;
            FileInfo[] files;
            try { files = dir.GetFiles(); } catch { files = new FileInfo[0]; }
            foreach (FileInfo f in files) onFile(f);
            DirectoryInfo[] subs;
            try { subs = dir.GetDirectories(); } catch { subs = new DirectoryInfo[0]; }
            foreach (DirectoryInfo d in subs)
            {
                try
                {
                    if ((d.Attributes & FileAttributes.ReparsePoint) != 0) continue; // no seguir uniones
                }
                catch { continue; }
                Walk(d, onFile, depth + 1);
            }
        }

        private static bool OldEnough(FileInfo f, TimeSpan minAge)
        {
            if (minAge <= TimeSpan.Zero) return true;
            try
            {
                DateTime limit = DateTime.UtcNow - minAge;
                return f.LastWriteTimeUtc < limit && f.CreationTimeUtc < limit;
            }
            catch { return false; }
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

        public static long DirSize(string path, TimeSpan minAge, string pattern)
        {
            long total = 0;
            if (!IsSafeRoot(path)) return 0;
            Walk(new DirectoryInfo(path), f =>
            {
                if (pattern != null && !Matches(f.Name, pattern)) return;
                if (!OldEnough(f, minAge)) return;
                try { total += f.Length; } catch { }
            }, 0);
            return total;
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

        public static CleanReport CleanDir(string path, TimeSpan minAge, string pattern, CleanReport rep)
        {
            if (rep == null) rep = new CleanReport();
            if (!IsSafeRoot(path))
            {
                if (!string.IsNullOrEmpty(path) && Directory.Exists(path)) Logger.Warn("Limpieza: se omite {0} (carpeta protegida o enlace)", path);
                return rep;
            }
            DirectoryInfo root = new DirectoryInfo(path);
            Walk(root, f =>
            {
                if (pattern != null && !Matches(f.Name, pattern)) return;
                if (!OldEnough(f, minAge)) return;
                try
                {
                    long len = f.Length;
                    if ((f.Attributes & FileAttributes.ReadOnly) != 0) f.Attributes = FileAttributes.Normal;
                    f.Delete();
                    rep.Freed += len;
                    rep.Deleted++;
                }
                catch { rep.Skipped++; }
            }, 0);
            if (pattern == null) RemoveEmptyDirs(root, minAge, 0);
            return rep;
        }

        /// <summary>Borra subcarpetas vacias que tambien sean antiguas (no las que una app acaba de crear).</summary>
        private static void RemoveEmptyDirs(DirectoryInfo dir, TimeSpan minAge, int depth)
        {
            if (depth > 64) return;
            DirectoryInfo[] subs;
            try { subs = dir.GetDirectories(); } catch { return; }
            DateTime limit = DateTime.UtcNow - minAge;
            foreach (DirectoryInfo d in subs)
            {
                try
                {
                    if ((d.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    RemoveEmptyDirs(d, minAge, depth + 1);
                    d.Refresh();
                    if (minAge > TimeSpan.Zero && (d.CreationTimeUtc >= limit || d.LastWriteTimeUtc >= limit)) continue;
                    if (d.GetFileSystemInfos().Length == 0) d.Delete(false);
                }
                catch { }
            }
        }

        private static void DeleteFile(string path, CleanReport rep)
        {
            try
            {
                if (!File.Exists(path)) return;
                FileInfo f = new FileInfo(path);
                long len = f.Length;
                f.Attributes = FileAttributes.Normal;
                f.Delete();
                rep.Freed += len;
                rep.Deleted++;
            }
            catch { rep.Skipped++; }
        }

        // ------------------------------------------------------------------ fabricas
        private static CleanTarget Dirs(string id, string name, string desc, bool def, TimeSpan minAge, string pattern, params string[] dirs)
        {
            CleanTarget t = new CleanTarget();
            t.Id = id;
            t.Name = name;
            t.Description = desc;
            t.DefaultChecked = def;
            t.Measure = () =>
            {
                long s = 0;
                foreach (string d in dirs) s += DirSize(d, minAge, pattern);
                return s;
            };
            t.Clean = () =>
            {
                CleanReport rep = new CleanReport();
                foreach (string d in dirs) CleanDir(d, minAge, pattern, rep);
                return rep;
            };
            return t;
        }

        public static List<CleanTarget> Targets()
        {
            List<CleanTarget> L = new List<CleanTarget>();

            L.Add(Dirs("temp-user", "Temporales del usuario (%TEMP%)",
                "Archivos temporales de instaladores, navegadores y apps. Solo se borran los que tienen más de 24 h; los que estan en uso se omiten.",
                true, TimeSpan.FromHours(24), null, SafeUserTemp()));

            L.Add(Dirs("temp-win", "Temporales de Windows",
                "C:\\Windows\\Temp (archivos de más de 24 h).", true, TimeSpan.FromHours(24), null, Path.Combine(Win, "Temp")));

            CleanTarget wu = new CleanTarget();
            wu.Id = "wu-cache";
            wu.Name = "Caché de descargas de Windows Update";
            wu.Description = "Instaladores de actualizaciones ya aplicadas (SoftwareDistribution\\Download). Se detiene y reanuda Windows Update. Se omite si Windows está instalando actualizaciones.";
            wu.DefaultChecked = true;
            wu.Measure = () => DirSize(Path.Combine(Win, @"SoftwareDistribution\Download"), TimeSpan.Zero, null);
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
                try { CleanDir(Path.Combine(Win, @"SoftwareDistribution\Download"), TimeSpan.Zero, null, rep); }
                finally
                {
                    if (bitsRun) Services.Start("BITS");
                    if (wuRun) Services.Start("wuauserv");
                }
                return rep;
            };
            L.Add(wu);

            string doCache = Path.Combine(Win, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache");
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
                Path.Combine(ProgData, @"Microsoft\Windows\WER\ReportArchive"),
                Path.Combine(ProgData, @"Microsoft\Windows\WER\ReportQueue"),
                Path.Combine(ProgData, @"Microsoft\Windows\WER\Temp"),
                Path.Combine(Local, @"Microsoft\Windows\WER")));

            CleanTarget dumps = new CleanTarget();
            dumps.Id = "dumps";
            dumps.Name = "Volcados de memoria (crash dumps)";
            dumps.Description = "Archivos .dmp de programas o del sistema que se cerraron con error. Solo sirven para depurar.";
            dumps.DefaultChecked = true;
            string[] dumpDirs = { Path.Combine(Local, "CrashDumps"), Path.Combine(Win, "Minidump"), Path.Combine(Win, "LiveKernelReports") };
            dumps.Measure = () =>
            {
                long s = DirSize(dumpDirs[0], TimeSpan.Zero, null) + DirSize(dumpDirs[1], TimeSpan.Zero, null) + DirSize(dumpDirs[2], TimeSpan.Zero, "*.dmp");
                try { if (File.Exists(Path.Combine(Win, "MEMORY.DMP"))) s += new FileInfo(Path.Combine(Win, "MEMORY.DMP")).Length; } catch { }
                return s;
            };
            dumps.Clean = () =>
            {
                CleanReport rep = new CleanReport();
                CleanDir(dumpDirs[0], TimeSpan.Zero, null, rep);
                CleanDir(dumpDirs[1], TimeSpan.Zero, null, rep);
                CleanDir(dumpDirs[2], TimeSpan.Zero, "*.dmp", rep);
                DeleteFile(Path.Combine(Win, "MEMORY.DMP"), rep);
                return rep;
            };
            L.Add(dumps);

            L.Add(Dirs("game-logs", "Logs y reportes de crash de Fortnite, Valorant, Epic y Riot",
                "Registros de texto y carpetas de crash de los juegos y launchers (no toca configuraciones ni partidas). Se omiten archivos de la última hora.",
                true, TimeSpan.FromHours(1), null,
                Path.Combine(Local, @"FortniteGame\Saved\Logs"),
                Path.Combine(Local, @"FortniteGame\Saved\Crashes"),
                Path.Combine(Local, @"VALORANT\Saved\Logs"),
                Path.Combine(Local, @"VALORANT\Saved\Crashes"),
                Path.Combine(Local, @"EpicGamesLauncher\Saved\Logs"),
                Path.Combine(Local, @"Riot Games\Riot Client\Logs")));

            L.Add(Dirs("cbs-logs", "Logs antiguos de mantenimiento de Windows",
                "C:\\Windows\\Logs\\CBS y DISM con más de 7 días.", true, TimeSpan.FromDays(7), null,
                Path.Combine(Win, @"Logs\CBS"), Path.Combine(Win, @"Logs\DISM")));

            L.Add(Dirs("thumbs", "Caché de miniaturas e iconos",
                "Windows la regenera sola. Los archivos en uso por el Explorador se omiten.", false, TimeSpan.Zero, "thumbcache_*.db",
                Path.Combine(Local, @"Microsoft\Windows\Explorer")));

            L.Add(Dirs("dx-shaders", "Caché de sombreadores DirectX (D3DSCache)",
                "NO recomendado salvo tras actualizar drivers o si hay tirones raros: los juegos tendran que recompilar sombreadores (tirones las primeras partidas).",
                false, TimeSpan.Zero, null, Path.Combine(Local, "D3DSCache")));

            L.Add(Dirs("nv-shaders", "Caché de sombreadores NVIDIA (DXCache/GLCache)",
                "NO recomendado salvo tras actualizar el driver NVIDIA o si Fortnite tiene tirones persistentes. Se reconstruye jugando (las primeras partidas tendran tirones).",
                false, TimeSpan.Zero, null,
                Path.Combine(Local, @"NVIDIA\DXCache"), Path.Combine(Local, @"NVIDIA\GLCache"), Path.Combine(Local, @"NVIDIA Corporation\NV_Cache")));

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
                long before = bin.Measure();
                int hr = Native.SHEmptyRecycleBin(IntPtr.Zero, null, Native.SHERB_NOCONFIRMATION | Native.SHERB_NOPROGRESSUI | Native.SHERB_NOSOUND);
                if (hr == 0 || before == 0) rep.Freed = before;
                else rep.Note = "SHEmptyRecycleBin devolvio 0x" + hr.ToString("X8");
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
