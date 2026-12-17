using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Principal;
using System.Text;
using System.Web.Script.Serialization;

namespace TweakLedger.Core
{
    /// <summary>Rutas y constantes de la aplicacion.</summary>
    public static class AppInfo
    {
        public const string Name = "TweakLedger";
        public const string Version = "3.4.0";
        /// <summary>Nombre del programa hasta la versión 3.3.1. Solo sirve para reconocer lo que dejaron aquellas versiones.</summary>
        public const string LegacyName = "FrameForge";

        private static string customRoot;

        /// <summary>Carpeta que contiene la de datos: %ProgramData%, o la que se indique con --datos en los informes y las pruebas.</summary>
        public static string DataRoot
        {
            get { return customRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData); }
        }

        /// <summary>Los datos no son los reales del equipo, sino los de la carpeta indicada con --datos.</summary>
        public static bool CustomData { get { return customRoot != null; } }

        public static void UseDataRoot(string dir) { customRoot = Path.GetFullPath(dir); }

        public static string DataDir
        {
            get
            {
                string dir = Path.Combine(DataRoot, Name);
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        /// <summary>Carpeta de datos de las versiones que se llamaban FrameForge. Solo se lee (ver LegacyData).</summary>
        public static string LegacyDataDir { get { return Path.Combine(DataRoot, LegacyName); } }

        public static string BackupFile { get { return Path.Combine(DataDir, "backup.json"); } }
        public static string SettingsFile { get { return Path.Combine(DataDir, "settings.json"); } }

        public static string FilesBackupDir
        {
            get
            {
                string dir = Path.Combine(DataDir, "files");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string LogDir
        {
            get
            {
                string dir = Path.Combine(DataDir, "logs");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }
    }

    /// <summary>Registro a archivo + evento para la interfaz.</summary>
    public static class Logger
    {
        private static readonly object Sync = new object();
        public static event Action<string> LineWritten;

        public static string LogFile
        {
            get { return Path.Combine(AppInfo.LogDir, "tweakledger-" + DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".log"); }
        }

        public static void Info(string fmt, params object[] args) { Write("INFO", fmt, args); }
        public static void Warn(string fmt, params object[] args) { Write("AVISO", fmt, args); }
        public static void Error(string fmt, params object[] args) { Write("ERROR", fmt, args); }

        private static void Write(string level, string fmt, object[] args)
        {
            string msg;
            try { msg = (args == null || args.Length == 0) ? fmt : string.Format(CultureInfo.InvariantCulture, fmt, args); }
            catch (FormatException) { msg = fmt; }
            string line = string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss} [{1}] {2}", DateTime.Now, level, msg);
            lock (Sync)
            {
                try { File.AppendAllText(LogFile, line + Environment.NewLine, Encoding.UTF8); }
                catch { /* el log nunca debe romper la app */ }
            }
            Action<string> h = LineWritten;
            if (h != null)
            {
                try { h(line); } catch { }
            }
        }
    }

    public sealed class ShellResult
    {
        public int ExitCode;
        public string Output = "";
        public string Error = "";
        public bool Ok { get { return ExitCode == 0; } }
        public string Combined { get { return (Output ?? "") + (Error ?? ""); } }
    }

    /// <summary>Ejecucion de procesos de consola (powercfg, sc, bcdedit, netsh, powershell...).</summary>
    public static class Shell
    {
        public static string Sys(string exe) { return Path.Combine(Environment.SystemDirectory, exe); }

        /// <summary>Código de salida cuando el llamador canceló el proceso.</summary>
        public const int Cancelled = -3;

        public static ShellResult Run(string exe, string args, int timeoutMs) { return Run(exe, args, timeoutMs, null); }

        /// <summary>Como Run, pero cancelable: si cancel() devuelve true se termina el proceso y ExitCode queda en Cancelled.</summary>
        public static ShellResult Run(string exe, string args, int timeoutMs, Func<bool> cancel)
        {
            ShellResult r = new ShellResult();
            ProcessStartInfo psi = new ProcessStartInfo(exe, args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            Encoding enc;
            try { enc = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); }
            catch { enc = Encoding.Default; }
            psi.StandardOutputEncoding = enc;
            psi.StandardErrorEncoding = enc;
            StringBuilder so = new StringBuilder();
            StringBuilder se = new StringBuilder();
            try
            {
                using (Process p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += (s, e) => { if (e.Data != null) { lock (so) so.AppendLine(e.Data); } };
                    p.ErrorDataReceived += (s, e) => { if (e.Data != null) { lock (se) se.AppendLine(e.Data); } };
                    p.Start();
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    int waited = 0;
                    while (!p.WaitForExit(cancel == null ? timeoutMs : Math.Min(500, Math.Max(1, timeoutMs - waited))))
                    {
                        waited += 500;
                        bool stop = cancel != null && cancel();
                        if (!stop && cancel != null && waited < timeoutMs) continue;
                        try { p.Kill(); } catch { }
                        r.ExitCode = stop ? Cancelled : -1;
                        r.Error = stop ? "Cancelado" : "Tiempo de espera agotado";
                        return r;
                    }
                    p.WaitForExit();
                    r.ExitCode = p.ExitCode;
                }
            }
            catch (Exception ex)
            {
                r.ExitCode = -2;
                r.Error = ex.Message;
                return r;
            }
            lock (so) r.Output = so.ToString();
            lock (se) r.Error = se.ToString();
            return r;
        }

        public static ShellResult Run(string exe, string args) { return Run(exe, args, 120000); }

        public static ShellResult PowerShell(string script, int timeoutMs)
        {
            string full = "$ProgressPreference='SilentlyContinue';$ErrorActionPreference='Stop';" + script;
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(full));
            string ps = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            ShellResult r = Run(ps, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encoded, timeoutMs);
            r.Error = CleanPsError(r.Error);
            return r;
        }

        /// <summary>PowerShell con la salida redirigida devuelve sus errores como CLIXML: se deja solo el texto.</summary>
        public static string CleanPsError(string err)
        {
            if (string.IsNullOrEmpty(err)) return "";
            if (err.IndexOf("CLIXML", StringComparison.OrdinalIgnoreCase) < 0) return err;
            StringBuilder sb = new StringBuilder();
            const string open = "<S S=\"Error\">";
            int pos = 0;
            while (true)
            {
                int a = err.IndexOf(open, pos, StringComparison.Ordinal);
                if (a < 0) break;
                a += open.Length;
                int b = err.IndexOf("</S>", a, StringComparison.Ordinal);
                if (b < 0) break;
                sb.Append(err.Substring(a, b - a));
                pos = b + 4;
            }
            string text = sb.Length > 0 ? sb.ToString() : err;
            text = text.Replace("_x000D__x000A_", "\n").Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&amp;", "&");
            return text.Trim();
        }

        public static ShellResult PowerShell(string script) { return PowerShell(script, 180000); }

        /// <summary>Escapa un texto para usarlo dentro de comillas simples en PowerShell.</summary>
        public static string PsQuote(string s) { return "'" + (s ?? "").Replace("'", "''") + "'"; }
    }

    public static class Elevation
    {
        public static bool IsAdmin()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }
    }

    /// <summary>Datos de la sesión de Windows que necesita la interfaz.</summary>
    public static class SystemState
    {
        /// <summary>
        /// Momento del último arranque completo de Windows. Con Inicio rápido, "Apagar" no lo cambia:
        /// solo un reinicio real, que es justo lo que piden las optimizaciones marcadas "requiere reiniciar".
        /// </summary>
        public static DateTime LastBootTime()
        {
            try { return DateTime.Now - TimeSpan.FromMilliseconds(Native.GetTickCount64()); }
            catch { return DateTime.MinValue; }
        }

        /// <summary>Abre otra instancia de TweakLedger pidiendo permisos de administrador. false si se canceló o falló.</summary>
        public static bool RelaunchElevated()
        {
            try
            {
                // --wait: la instancia nueva espera a que esta termine de cerrarse en vez de pedirle que se muestre.
                ProcessStartInfo psi = new ProcessStartInfo(System.Reflection.Assembly.GetEntryAssembly().Location, "--wait");
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process.Start(psi);
                return true;
            }
            catch { return false; }
        }
    }

    public static class Json
    {
        private static JavaScriptSerializer Make()
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            return js;
        }

        public static string Serialize(object o) { return Make().Serialize(o); }
        public static T Deserialize<T>(string s) { return Make().Deserialize<T>(s); }

        /// <summary>Escritura atomica: escribe a .tmp y lo intercambia (File.Replace), dejando la version anterior en .bak.</summary>
        public static void WriteFile(string path, object o)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, Serialize(o), new UTF8Encoding(false));
            if (File.Exists(path))
            {
                File.Replace(tmp, path, path + ".bak", true);
            }
            else
            {
                File.Move(tmp, path);
            }
        }
    }

    public static class Fmt
    {
        public static string Bytes(long b)
        {
            if (b < 0) b = 0;
            if (b >= 1L << 30) return (b / (double)(1L << 30)).ToString("0.00", CultureInfo.InvariantCulture) + " GB";
            if (b >= 1L << 20) return (b / (double)(1L << 20)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
            if (b >= 1L << 10) return (b / 1024.0).ToString("0", CultureInfo.InvariantCulture) + " KB";
            return b.ToString(CultureInfo.InvariantCulture) + " B";
        }

        public static string Now() { return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }
    }

    /// <summary>Estado original de un proceso que Game Boost limitó (para devolverlo a como estaba).</summary>
    public sealed class BoostProcState
    {
        public int Pid { get; set; }
        public string Name { get; set; }
        public long StartTicks { get; set; }
        public int Priority { get; set; }
        public long Affinity { get; set; }
        public bool PrioChanged { get; set; }   // Game Boost bajó su prioridad (Normal -> por debajo de lo normal)
        public bool AffChanged { get; set; }    // Game Boost cambió su afinidad
        public long SetAffinity { get; set; }   // la máscara que le puso
    }

    /// <summary>Preferencias persistentes del usuario (Game Boost, punto de restauración, etc.).</summary>
    /// <summary>Una medición de FPS guardada (página Medir).</summary>
    public sealed class FrameRun
    {
        public string When { get; set; }
        public string Process { get; set; }
        public int Seconds { get; set; }
        public int Frames { get; set; }
        /// <summary>Huecos de más de dos segundos (pantallas de carga, Alt+Tab) que se dejaron fuera del cálculo.</summary>
        public int Pauses { get; set; }
        public double Avg { get; set; }
        public double Low1 { get; set; }
        public double Low01 { get; set; }
        public double MaxMs { get; set; }
        /// <summary>Ajustes de TweakLedger activos en el momento de medir.</summary>
        public int ActiveTweaks { get; set; }
        public bool Reference { get; set; }
        /// <summary>El proceso medido era el que estaba en primer plano.</summary>
        public bool Foreground { get; set; }
    }

    public sealed class UserSettings
    {
        public const int CurrentVersion = 2;

        /// <summary>Cerrojo único para leer, cambiar y guardar los ajustes desde cualquier hilo.</summary>
        public static readonly object Gate = new object();

        public int SettingsVersion { get; set; }
        public List<string> BoostKillList { get; set; }            // v1: se migra a BoostActions
        public Dictionary<string, int> BoostActions { get; set; }  // app -> 0 ignorar, 1 limitar, 2 cerrar
        public bool BoostPurgeStandby { get; set; }
        public bool BoostFlushDns { get; set; }
        public bool BoostPowerPlan { get; set; }
        public bool BoostGamePriority { get; set; }                 // sin uso desde la v2 (compatibilidad del archivo)
        public bool BoostLowPriority { get; set; }                  // apps limitadas: prioridad por debajo de lo normal
        public bool BoostAffinity { get; set; }                     // apps limitadas: solo los últimos núcleos
        public bool BoostTrimMemory { get; set; }                   // apps limitadas: recortar su RAM en uso
        public bool CreateRestorePoint { get; set; }
        public bool BoostActive { get; set; }
        public string BoostPreviousPlan { get; set; }
        public long BoostMask { get; set; }
        public List<BoostProcState> BoostTouched { get; set; }
        public List<string> BoostLimitedNames { get; set; }

        /// <summary>Game Boost automático: se activa al abrir un juego y se desactiva al cerrarlo.</summary>
        public bool BoostAuto { get; set; }
        /// <summary>Game Boost está activo por el modo automático (y no porque el usuario lo dejara encendido).</summary>
        public bool BoostAutoOwned { get; set; }
        /// <summary>Juego por el que el modo automático lo activó (nombre visible).</summary>
        public string BoostAutoGame { get; set; }
        /// <summary>Juegos que el usuario añadió al modo automático (nombre del .exe).</summary>
        public List<string> BoostAutoGames { get; set; }

        /// <summary>Mediciones de FPS guardadas, de la más reciente a la más antigua.</summary>
        public List<FrameRun> Measurements { get; set; }

        /// <summary>Estado propio de la interfaz (última pestaña, reinicio pendiente, etc.): clave -> texto.</summary>
        public Dictionary<string, string> Ui { get; set; }

        public string GetUi(string key, string fallback)
        {
            string v;
            lock (Gate) { return (Ui != null && Ui.TryGetValue(key, out v) && v != null) ? v : fallback; }
        }

        /// <summary>Guarda (o borra, con null) un valor de la interfaz y persiste los ajustes.</summary>
        public void SetUi(string key, string value)
        {
            lock (Gate)
            {
            if (Ui == null) Ui = new Dictionary<string, string>();
            if (value == null) Ui.Remove(key); else Ui[key] = value;
            }
            Save();
        }

        public UserSettings()
        {
            Ui = new Dictionary<string, string>();
            SettingsVersion = 0;   // un archivo sin esta clave es de la v1; Load fija la versión en ajustes nuevos
            BoostKillList = new List<string>();
            BoostActions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            BoostTouched = new List<BoostProcState>();
            BoostLimitedNames = new List<string>();
            BoostAutoGames = new List<string>();
            BoostPurgeStandby = false; // con mucha RAM aporta poco; opcional
            BoostFlushDns = true;
            BoostPowerPlan = true;
            BoostLowPriority = true;
            BoostAffinity = false;     // opcional: sin pruebas sólidas de beneficio, que el usuario lo compare
            BoostTrimMemory = false;   // solo útil con poca RAM libre
            CreateRestorePoint = true;
        }

        /// <summary>Lista de cierre que traía la v1 por defecto: no era una elección del usuario, no se migra.</summary>
        private static readonly string[] V1DefaultKill = { "RobloxPlayerBeta", "OneDrive", "PhoneExperienceHost", "YourPhone", "Skype", "Teams", "ms-teams" };

        /// <summary>Deja las colecciones utilizables y migra un settings.json de la v1.</summary>
        private void Normalize()
        {
            if (BoostKillList == null) BoostKillList = new List<string>();
            if (BoostTouched == null) BoostTouched = new List<BoostProcState>();
            if (BoostLimitedNames == null) BoostLimitedNames = new List<string>();
            if (BoostAutoGames == null) BoostAutoGames = new List<string>();
            Dictionary<string, int> actions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (BoostActions != null)
            {
                foreach (KeyValuePair<string, int> kv in BoostActions) actions[kv.Key] = kv.Value;
            }
            BoostActions = actions;
            if (SettingsVersion < CurrentVersion)
            {
                foreach (string name in BoostKillList)
                {
                    if (!string.IsNullOrEmpty(name) && Array.IndexOf(V1DefaultKill, name) < 0) BoostActions[name] = 2;
                }
                BoostKillList.Clear();
                BoostLowPriority = true;
                BoostAffinity = false;
                SettingsVersion = CurrentVersion;
            }
        }

        private static UserSettings current;

        public static UserSettings Current
        {
            get
            {
                lock (Gate) { if (current == null) current = Load(); }
                return current;
            }
        }

        private static UserSettings Load()
        {
            try
            {
                if (File.Exists(AppInfo.SettingsFile))
                {
                    UserSettings s = Json.Deserialize<UserSettings>(File.ReadAllText(AppInfo.SettingsFile, Encoding.UTF8));
                    if (s != null)
                    {
                        s.Normalize();
                        return s;
                    }
                }
            }
            catch (Exception ex) { Logger.Warn("No se pudo leer settings.json: {0}", ex.Message); }
            UserSettings fresh = new UserSettings();
            fresh.SettingsVersion = CurrentVersion;
            return fresh;
        }

        public void Save()
        {
            try { lock (Gate) { Json.WriteFile(AppInfo.SettingsFile, this); } }
            catch (Exception ex) { Logger.Warn("No se pudo guardar settings.json: {0}", ex.Message); }
        }
    }
}
