using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

namespace TweakLedger.Core
{
    /// <summary>Rutas y constantes de la aplicacion.</summary>
    public static class AppInfo
    {
        public const string Name = "TweakLedger";
        public const string Version = "3.5.0";
        /// <summary>Nombre del programa hasta la versión 3.3.1. Solo sirve para reconocer lo que dejaron aquellas versiones.</summary>
        public const string LegacyName = "FrameForge";

        private static string customRoot;

        /// <summary>Los datos no son los reales del equipo, sino los de la carpeta indicada con --datos en los informes y las pruebas.</summary>
        public static bool CustomData { get { return customRoot != null; } }

        /// <summary>
        /// La carpeta de datos es la nuestra y se puede escribir en ella. Hasta que LegacyData.AtStartup lo comprueba no se escribe
        /// nada, tampoco el registro: si la hubiera puesto otro programa, llevaría esas escrituras a donde quisiera.
        /// </summary>
        public static bool DataReady { get; internal set; }

        public static void UseDataRoot(string dir)
        {
            customRoot = Path.GetFullPath(dir);
            Directory.CreateDirectory(DataDir);
            DataReady = true;
        }

        /// <summary>
        /// Carpeta de TweakLedger en Archivos de programa. Ahí una cuenta normal no puede crear, cambiar ni mover nada, y de lo que
        /// hay dentro depende lo que el programa hace después con permisos de administrador. Vacía si Windows no dice dónde está.
        /// </summary>
        public static string ProgramDir
        {
            get
            {
                string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                return programs.Length == 0 ? "" : Path.Combine(programs, Name);
            }
        }

        /// <summary>La carpeta de datos del equipo, se use o no en este arranque.</summary>
        internal static string RealDataDir { get { return Path.Combine(ProgramDir, "Datos"); } }

        /// <summary>Carpeta de datos. No se crea aquí: la crea LegacyData.AtStartup, con sus permisos puestos desde el primer momento.</summary>
        public static string DataDir { get { return customRoot != null ? Path.Combine(customRoot, Name) : RealDataDir; } }

        /// <summary>Carpeta de datos de las versiones que se llamaban FrameForge. Solo se lee (ver LegacyData). null si no hay dónde buscarla.</summary>
        public static string LegacyDataDir { get { return Shared(LegacyName); } }

        /// <summary>
        /// Donde guardaba sus datos la versión 3.4.0: en ProgramData, donde cualquier cuenta puede poner una carpeta. Solo se lee (ver
        /// LegacyData). null con --datos, o si no hay dónde buscarla.
        /// </summary>
        public static string FormerDataDir { get { return customRoot != null ? null : Shared(Name); } }

        private static string Shared(string name)
        {
            string root = customRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            return root.Length == 0 ? null : Path.Combine(root, name);
        }

        public static string BackupFile { get { return Path.Combine(DataDir, "backup.json"); } }
        public static string SettingsFile { get { return Path.Combine(DataDir, "settings.json"); } }

        public static string FilesBackupDir { get { return Inside("files"); } }
        public static string LogDir { get { return Inside("logs"); } }

        private static string Inside(string name)
        {
            string dir = Path.Combine(DataDir, name);
            if (DataReady && Directory.Exists(DataDir))
            {
                try { Directory.CreateDirectory(dir); }
                catch (UnauthorizedAccessException) { }     // sin permisos de administrador solo se puede leer
            }
            return dir;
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
                try { if (AppInfo.DataReady) UserRights.AsProgram(() => File.AppendAllText(LogFile, line + Environment.NewLine, Encoding.UTF8)); }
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

        private const string TempName = "temp", CompatLayer = "__COMPAT_LAYER";

        /// <summary>
        /// Permisos de la carpeta temporal propia: en ella y en lo que contenga solo entran los administradores y Windows. Las
        /// demás cuentas pueden ver qué es y qué permisos tiene, sin entrar ni ver qué hay dentro: es lo que mira ProtectedFolder
        /// para dar por buena la carpeta de datos, y sin ello TweakLedger abierto sin permisos de administrador la rechazaría.
        /// </summary>
        internal const string TempAccess = "D:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)(A;;0x120080;;;BU)";
        private static readonly object TempSync = new object();
        private static bool swept;

        /// <summary>Lo común a todo programa que se abre: por su ruta, sin pasar por el shell, en la carpeta de Windows y con un entorno propio.</summary>
        private static ProcessStartInfo Prepare(string exe, string args)
        {
            ProcessStartInfo psi = new ProcessStartInfo(exe, args);
            psi.UseShellExecute = false;                            // directo, sin las asociaciones de archivos de la cuenta
            psi.WorkingDirectory = Environment.SystemDirectory;     // si no, heredaría la de TweakLedger, que puede ser Descargas
            psi.CreateNoWindow = true;
            SetEnvironment(psi);
            return psi;
        }

        /// <summary>
        /// Entorno de un programa abierto por TweakLedger. No hereda el suyo: las variables de una cuenta las cambia cualquier programa
        /// de esa cuenta sin pedir permiso, y de ellas depende lo que un programa busca y ejecuta (PATH, TEMP, los módulos de
        /// PowerShell, las de .NET, las capas de compatibilidad...). Aquí están solo las que un programa de Windows necesita, y cada
        /// valor sale de lo que dice Windows, ninguno de una variable. Las carpetas del perfil siguen siendo las de la cuenta, porque
        /// no hay otras: lo que un programa guarde en ellas queda donde escriben los demás programas de esa cuenta.
        /// </summary>
        internal static void SetEnvironment(ProcessStartInfo psi)
        {
            string system = Environment.SystemDirectory, windows = Path.GetDirectoryName(system), ps = Path.Combine(system, @"WindowsPowerShell\v1.0");
            bool admin = Elevation.IsAdmin();
            // Quien abre TweakLedger sin permisos de administrador lo hace con esta variable (RunAsInvoker), y el proceso auxiliar, que
            // es este mismo programa, no arrancaría sin ella. Con permisos no se pasa nunca: es una de las que cambian lo que se ejecuta.
            string layer = admin ? null : Environment.GetEnvironmentVariable(CompatLayer);
            StringDictionary e = psi.EnvironmentVariables;
            e.Clear();
            if (layer != null) e[CompatLayer] = layer;
            e["SystemDrive"] = windows.Substring(0, 2);
            e["SystemRoot"] = windows;
            e["windir"] = windows;
            e["ComSpec"] = Path.Combine(system, "cmd.exe");
            e["Path"] = system + ";" + windows + ";" + Path.Combine(system, "Wbem") + ";" + ps + "\\";
            e["PATHEXT"] = ".COM;.EXE;.BAT;.CMD;.VBS;.VBE;.JS;.JSE;.WSF;.WSH;.MSC";
            e["PSModulePath"] = Path.Combine(ps, "Modules");
            e["OS"] = "Windows_NT";
            e["PROCESSOR_ARCHITECTURE"] = "AMD64";                  // TweakLedger solo existe en 64 bits
            e["NUMBER_OF_PROCESSORS"] = Environment.ProcessorCount.ToString(CultureInfo.InvariantCulture);
            e["COMPUTERNAME"] = Environment.MachineName;
            e["USERNAME"] = Environment.UserName;
            try { e["USERDOMAIN"] = Environment.UserDomainName; }
            catch (InvalidOperationException) { }
            e["TEMP"] = e["TMP"] = ChildTemp(admin);
            Folder(e, Environment.SpecialFolder.ProgramFiles, "ProgramFiles", "ProgramW6432");
            Folder(e, Environment.SpecialFolder.ProgramFilesX86, "ProgramFiles(x86)");
            Folder(e, Environment.SpecialFolder.CommonProgramFiles, "CommonProgramFiles", "CommonProgramW6432");
            Folder(e, Environment.SpecialFolder.CommonProgramFilesX86, "CommonProgramFiles(x86)");
            Folder(e, Environment.SpecialFolder.CommonApplicationData, "ProgramData", "ALLUSERSPROFILE");
            Folder(e, Environment.SpecialFolder.ApplicationData, "APPDATA");
            Folder(e, Environment.SpecialFolder.LocalApplicationData, "LOCALAPPDATA");
            string profile = Folder(e, Environment.SpecialFolder.UserProfile, "USERPROFILE");
            if (profile.Length > 2 && profile[1] == ':')
            {
                e["HOMEDRIVE"] = profile.Substring(0, 2);
                e["HOMEPATH"] = profile.Substring(2);
            }
        }

        private static string Folder(StringDictionary e, Environment.SpecialFolder which, params string[] names)
        {
            string path = Environment.GetFolderPath(which);
            if (path.Length > 0) foreach (string name in names) e[name] = path;
            return path;
        }

        /// <summary>
        /// La carpeta temporal de esos programas. Con permisos de administrador no puede ser la de la cuenta: DISM, por ejemplo, copia
        /// en ella el programa que ejecuta a continuación, y ahí se lo cambiaría cualquier programa del usuario. Tampoco la de
        /// Windows, donde crea archivos cualquier cuenta. Es una de la carpeta de datos, en la que solo entran los administradores.
        /// </summary>
        private static string ChildTemp(bool admin)
        {
            bool own = AppInfo.DataReady && (admin || AppInfo.CustomData);
            // Sin permisos de administrador, el programa que se abre tampoco los tiene: usa la temporal de la cuenta, como cualquier otro.
            if (!own && !admin) return Path.GetTempPath();
            return OwnTemp(own ? Path.Combine(AppInfo.DataDir, TempName) : null, admin && !AppInfo.CustomData);
        }

        /// <summary>
        /// Prepara esa carpeta temporal. Si no se puede (o no hay todavía carpeta de datos: dir es null) lanza la excepción y el
        /// programa no se abre: no hay otra carpeta que sirva.
        /// </summary>
        /// <param name="adminsOnly">
        /// Lo que esos programas dejan mientras trabajan tampoco es para que lo lean las demás cuentas. Con --datos la carpeta es de
        /// quien hace la prueba y se queda como las demás.
        /// </param>
        internal static string OwnTemp(string dir, bool adminsOnly)
        {
            string why = "la carpeta de datos no está lista";
            if (dir != null)
                try
                {
                    // Con los permisos del programa, se llame desde donde se llame: el usuario no puede escribir en la carpeta de datos.
                    UserRights.AsProgram(() =>
                    {
                        if (!Directory.Exists(dir))
                        {
                            DirectorySecurity only = new DirectorySecurity();
                            only.SetSecurityDescriptorSddlForm("O:BAG:BA" + TempAccess);
                            if (adminsOnly) Directory.CreateDirectory(dir, only);
                            else Directory.CreateDirectory(dir);
                        }
                        lock (TempSync)
                        {
                            if (!swept) Sweep(dir);
                            swept = true;
                        }
                    });
                    return dir;
                }
                catch (IOException ex) { why = ex.Message; }
                catch (UnauthorizedAccessException ex) { why = ex.Message; }
            throw new IOException(Lang.F("No se pudo preparar la carpeta temporal de los programas que abre TweakLedger ({0}). No se abren con la de " +
                                         "Windows ni con la de la cuenta: ahí otros podrían cambiarles los archivos.", why));
        }

        /// <summary>
        /// Quita lo que dejó en la carpeta temporal un programa que hubo que cortar. Solo lo que lleva más de un día: lo demás puede
        /// ser de otro TweakLedger abierto a la vez. Si no se puede, se queda: no es motivo para no abrir un programa.
        /// </summary>
        private static void Sweep(string dir)
        {
            DateTime old = DateTime.UtcNow.AddDays(-1);
            string[] entries;
            try { entries = Directory.GetFileSystemEntries(dir); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            foreach (string entry in entries)
            {
                try
                {
                    if (Directory.GetLastWriteTimeUtc(entry) > old) continue;
                    if ((File.GetAttributes(entry) & FileAttributes.Directory) != 0) Directory.Delete(entry, true);
                    else File.Delete(entry);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>Abre un programa sin esperar a que termine, con las mismas precauciones que Run. Lanza una excepción si no arranca.</summary>
        public static void Start(string exe, string args)
        {
            using (Process.Start(Prepare(exe, args))) { }
        }

        public static ShellResult Run(string exe, string args, int timeoutMs) { return Run(exe, args, timeoutMs, null); }

        /// <summary>Como Run, pero cancelable: si cancel() devuelve true se termina el proceso y ExitCode queda en Cancelled.</summary>
        public static ShellResult Run(string exe, string args, int timeoutMs, Func<bool> cancel)
        {
            ShellResult r = new ShellResult();
            Encoding enc;
            try { enc = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); }
            catch { enc = Encoding.Default; }
            StringBuilder so = new StringBuilder();
            StringBuilder se = new StringBuilder();
            try
            {
                ProcessStartInfo psi = Prepare(exe, args);
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = enc;
                psi.StandardErrorEncoding = enc;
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
            // Solo los módulos de Windows: PowerShell también los busca en los documentos del usuario, y lo que encontrara allí
            // correría con permisos de administrador.
            string full = "$env:PSModulePath=$PSHOME+'\\Modules';$ProgressPreference='SilentlyContinue';$ErrorActionPreference='Stop';" + script;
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

        /// <summary>Escapa un texto para usarlo dentro de comillas simples en PowerShell, que también da por buenas las tipográficas.</summary>
        public static string PsQuote(string s) { return "'" + System.Text.RegularExpressions.Regex.Replace(s ?? "", "['‘-‛]", "$0$0") + "'"; }
    }

    public static class Elevation
    {
        private static int state;       // 0 = sin mirar, 1 = no, 2 = sí

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int NetLocalGroupGetMembers(string server, string group, int level, out IntPtr buffer, int preferredLength, out int read,
                                                          out int total, IntPtr resume);

        [DllImport("netapi32.dll")]
        private static extern int NetApiBufferFree(IntPtr buffer);

        /// <summary>
        /// ¿Es de administrador esa cuenta (su identificador de seguridad)? Lo es la del propio programa cuando corre con esos
        /// permisos, y cualquiera que esté en el grupo de administradores de este equipo. No se miran los grupos de un dominio que
        /// haya dentro de ese grupo: ante la duda, no lo es.
        /// </summary>
        public static bool IsAdministrator(string accountSid)
        {
            if (string.IsNullOrEmpty(accountSid)) return false;
            SecurityIdentifier account;
            try { account = new SecurityIdentifier(accountSid); }
            catch (ArgumentException) { return false; }         // no es un identificador
            if (IsAdmin())
                using (WindowsIdentity me = WindowsIdentity.GetCurrent())
                    if (account.Equals(me.User)) return true;
            return LocalAdministrators().Contains(account);
        }

        /// <summary>Quienes están en el grupo de administradores de este equipo. Vacío si Windows no lo dice.</summary>
        internal static List<SecurityIdentifier> LocalAdministrators()
        {
            List<SecurityIdentifier> all = new List<SecurityIdentifier>();
            // El grupo se llama distinto en cada idioma: su nombre sale de su identificador, que es el mismo en todos.
            string group;
            try { group = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null).Translate(typeof(NTAccount)).Value; }
            catch (SystemException) { return all; }             // Windows no sabe decir cómo se llama
            IntPtr buffer = IntPtr.Zero;
            try
            {
                int read, total;
                if (NetLocalGroupGetMembers(null, group.Substring(group.LastIndexOf('\\') + 1), 0, out buffer, -1, out read, out total, IntPtr.Zero) != 0) return all;
                for (int i = 0; i < read; i++) all.Add(new SecurityIdentifier(Marshal.ReadIntPtr(buffer, i * IntPtr.Size)));
            }
            finally
            {
                if (buffer != IntPtr.Zero) NetApiBufferFree(buffer);
            }
            return all;
        }

        /// <summary>
        /// ¿Corre TweakLedger con permisos de administrador? Es cosa del programa entero y no cambia: se mira una vez, y no cuenta lo
        /// que esté haciendo en ese momento el hilo que pregunta (ver UserRights). Si Windows no lo dice se lanza la excepción: de
        /// esto depende con qué permisos se hace cada cosa, y dar por hecho que no los hay sería hacerlo todo con ellos.
        /// </summary>
        public static bool IsAdmin()
        {
            if (state == 0)
                state = WindowsIdentity.RunImpersonated(SafeAccessTokenHandle.InvalidHandle, () =>
                {
                    using (WindowsIdentity id = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
                }) ? 2 : 1;
            return state == 2;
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
                ProcessStartInfo psi = new ProcessStartInfo(OwnExe.ToRun, "--wait");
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
            if (b >= 1L << 30) return Lang.F("{0} GB", (b / (double)(1L << 30)).ToString("0.00", CultureInfo.InvariantCulture));
            if (b >= 1L << 20) return Lang.F("{0} MB", (b / (double)(1L << 20)).ToString("0.0", CultureInfo.InvariantCulture));
            if (b >= 1L << 10) return Lang.F("{0} KB", (b / 1024.0).ToString("0", CultureInfo.InvariantCulture));
            return Lang.F("{0} B", b.ToString(CultureInfo.InvariantCulture));
        }

        public static string Now() { return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ informes en letra de ancho fijo

        /// <summary>Una línea de un informe, "Etiqueta:   valor", en el idioma puesto y con los valores en columna.</summary>
        public static string Row(string label, string value, int columns = 11) { return Pad(Lang.T(label), columns) + Lang.T(value); }

        /// <summary>Un texto hasta la columna que se pide. Si no cabe, con un espacio detrás.</summary>
        public static string Pad(string text, int columns) { return Fill(text + " ", columns); }

        /// <summary>Un texto completado con espacios hasta ese número de columnas.</summary>
        public static string Fill(string text, int columns) { return text + new string(' ', Math.Max(0, columns - Cells(text))); }

        /// <summary>Cuántas letras de ancho fijo ocupa un texto: las chinas, las japonesas y sus signos ocupan dos.</summary>
        public static int Cells(string text)
        {
            int n = 0;
            foreach (char c in text) n += Wide(c) ? 2 : 1;
            return n;
        }

        /// <summary>Cuántas letras del principio de un texto caben en esas columnas.</summary>
        public static int Fit(string text, int columns)
        {
            int i = 0, used = 0;
            while (i < text.Length && (used += Wide(text[i]) ? 2 : 1) <= columns) i++;
            return i;
        }

        private static bool Wide(char c) { return (c >= '\u2E80' && c <= '\u9FFF') || (c >= '\uAC00' && c <= '\uD7A3') || (c >= '\uF900' && c <= '\uFAFF') || (c >= '\uFF00' && c <= '\uFF60'); }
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

        /// <summary>Clave de Ui con las apps que el usuario ya aceptó que Game Boost cierre sin volver a preguntar.</summary>
        public const string BoostConfirmedKey = "boostConfirmed";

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
