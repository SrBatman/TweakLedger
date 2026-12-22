using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger
{
    internal static partial class Cli
    {
        private static readonly SecurityIdentifier AllUsers = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);

        private static void Link(string kind, string link, string target)
        {
            ShellResult r = Shell.Run(Shell.Sys("cmd.exe"), "/c mklink " + kind + " \"" + link + "\" \"" + target + "\"", 15000);
            if (!r.Ok) throw new IOException("mklink: " + r.Combined.Trim());
        }

        private static void Junction(string link, string target) { Link("/J", link, target); }

        /// <summary>Borra una carpeta de pruebas. La de .NET se detiene en un enlace o en un archivo de solo lectura, y aquí hay de los dos.</summary>
        private static void Wipe(string dir)
        {
            foreach (string f in Directory.GetFiles(dir))
            {
                File.SetAttributes(f, FileAttributes.Normal);
                File.Delete(f);
            }
            foreach (string d in Directory.GetDirectories(dir))
            {
                if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) Directory.Delete(d);    // el enlace, no aquello a lo que lleva
                else Wipe(d);
            }
            Directory.Delete(dir);
        }

        private static void LetEveryoneWrite(string path)
        {
            if (Directory.Exists(path))
            {
                DirectorySecurity d = Directory.GetAccessControl(path, AccessControlSections.Access);
                d.AddAccessRule(new FileSystemAccessRule(AllUsers, FileSystemRights.Modify, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
                Directory.SetAccessControl(path, d);
                return;
            }
            FileSecurity f = File.GetAccessControl(path, AccessControlSections.Access);
            f.AddAccessRule(new FileSystemAccessRule(AllUsers, FileSystemRights.Modify, AccessControlType.Allow));
            File.SetAccessControl(path, f);
        }

        private static string OldFile(string path)
        {
            WriteText(path, "viejo");
            DateTime long_ago = DateTime.UtcNow.AddDays(-30);
            File.SetCreationTimeUtc(path, long_ago);
            File.SetLastWriteTimeUtc(path, long_ago);
            return path;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateDirectoryW(string path, IntPtr security);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetFileTime(SafeFileHandle file, ref long created, IntPtr accessed, ref long written);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFileAttributesW(string path);

        /// <summary>
        /// Con este prefijo Windows toma la ruta tal cual: sin el límite de 260 caracteres y sin quitarle el punto o el espacio
        /// del final. Así se crean en la prueba los archivos que .NET no sabe crear ni borrar.
        /// </summary>
        private const string Raw = @"\\?\";

        private static void RawFolder(string path)
        {
            if (!CreateDirectoryW(Raw + path, IntPtr.Zero)) throw new IOException("No se pudo crear " + path + " (error " + Marshal.GetLastWin32Error() + ")");
        }

        /// <summary>Un archivo vacío; con old, de hace un mes.</summary>
        private static void RawFile(string path, bool old)
        {
            using (SafeFileHandle h = CreateFileW(Raw + path, 0x40000000 /* escribir */, 0, IntPtr.Zero, 1 /* nuevo */, 0x80, IntPtr.Zero))
            {
                long then = DateTime.UtcNow.AddDays(-30).ToFileTimeUtc();
                if (h.IsInvalid || (old && !SetFileTime(h, ref then, IntPtr.Zero, ref then)))
                    throw new IOException("No se pudo crear " + path + " (error " + Marshal.GetLastWin32Error() + ")");
            }
        }

        private static bool RawExists(string path) { return GetFileAttributesW(Raw + path) != 0xFFFFFFFF; }

        private static bool Fails(Action a, out string why)
        {
            why = null;
            try { a(); return false; }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException)) throw;
                why = ex.Message;
                return true;
            }
        }

        private static UndoEntry Entry(string kind, string target, string name, string data, string valueKind = null, string extra = null, string id = "menu-delay")
        {
            return new UndoEntry { TweakId = id, Kind = kind, Target = target, Name = name, Existed = data != null, Data = data, ValueKind = valueKind, Extra = extra, Timestamp = "2026-01-01 00:00:00" };
        }

        /// <summary>
        /// Lo que impide que otra cuenta, o un programa sin permisos, se sirva de los de TweakLedger. Todo ocurre en carpetas propias
        /// dentro de %TEMP%. Sin permisos de administrador las reglas son las mismas con esta cuenta en el papel de administrador.
        /// </summary>
        private static void TestSecurity(TestLog T)
        {
            string root = NewFolder(Path.GetTempPath(), "tweakledger-selftest-seguridad-" + Guid.NewGuid().ToString("N"));
            SecurityIdentifier me;
            using (WindowsIdentity id = WindowsIdentity.GetCurrent()) me = id.User;
            ProtectedFolder rules = new ProtectedFolder(me);
            try
            {
                TestProtectedFolder(T, root, rules);
                TestSecureAndAdopt(T, root, rules);
                TestJournalGuard(T);
                TestSafeFile(T, root);
                TestCleaner(T, root);
                TestCleanerOddNames(T, root);
                TestUserRights(T, root);
                TestChildTemp(T, root, rules);
                TestInstalledCopy(T, root, rules);
                TestUnelevated(T, root);
            }
            finally
            {
                string why;
                T.Check("La prueba no deja nada en el disco", !Fails(() => Wipe(root), out why) && !Directory.Exists(root), why);
            }

            ShellResult ps = Shell.PowerShell("$env:PSModulePath", 60000);
            string modules = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\Modules");
            T.Check("PowerShell solo busca módulos en la carpeta de Windows", ps.Ok && string.Equals(ps.Output.Trim(), modules, StringComparison.OrdinalIgnoreCase), ps.Combined.Trim());
            const string tricky = "a'b‘c’d‚e‛f; 'g";
            List<string> codes = new List<string>();
            foreach (char c in tricky) codes.Add(((int)c).ToString());
            ps = Shell.PowerShell("([int[]][char[]]" + Shell.PsQuote(tricky) + ") -join ' '", 60000);
            T.Check("Un texto con comillas, también tipográficas, no cuela una orden en PowerShell", ps.Ok && ps.Output.Trim() == string.Join(" ", codes.ToArray()), ps.Combined.Trim());
            DefaultDllImportSearchPathsAttribute dll = (DefaultDllImportSearchPathsAttribute)Attribute.GetCustomAttribute(Assembly.GetExecutingAssembly(), typeof(DefaultDllImportSearchPathsAttribute));
            T.Check("Las librerías se cargan solo de la carpeta de Windows", dll != null && dll.Paths == DllImportSearchPath.System32, dll == null ? "sin declarar" : dll.Paths.ToString());

            ShellResult cd = Shell.Run(Shell.Sys("cmd.exe"), "/c cd", 15000);
            T.Check("Los programas de Windows trabajan en la carpeta de Windows, no en la de TweakLedger",
                string.Equals(cd.Output.Trim(), Environment.SystemDirectory, StringComparison.OrdinalIgnoreCase), cd.Combined.Trim());
            const string mark = "TWEAKLEDGER_AUTOPRUEBA", search = "PATH";
            string path = Environment.GetEnvironmentVariable(search), windows = Path.GetDirectoryName(Environment.SystemDirectory), value;
            Dictionary<string, string> child = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Environment.SetEnvironmentVariable(mark, "1");
                Environment.SetEnvironmentVariable(search, @"C:\tweakledger-autoprueba;" + path);
                foreach (string line in Shell.Run(Shell.Sys("cmd.exe"), "/c set", 15000).Output.Split('\n'))
                {
                    int eq = line.IndexOf('=');
                    if (eq > 0) child[line.Substring(0, eq)] = line.Substring(eq + 1).Trim();
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable(mark, null);
                Environment.SetEnvironmentVariable(search, path);
            }
            T.Check("Los programas que se abren no heredan las variables de la cuenta", child.ContainsKey("SystemRoot") && !child.ContainsKey(mark), child.Count + " variables");
            bool inWindows = child.TryGetValue(search, out value) && value.Length > 0;
            if (inWindows)
                foreach (string dir in value.Split(';'))
                    if (dir.Length > 0 && !string.Equals(dir, windows, StringComparison.OrdinalIgnoreCase) && !dir.StartsWith(windows + "\\", StringComparison.OrdinalIgnoreCase))
                        inWindows = false;
            T.Check("Los programas que se abren solo buscan otros en la carpeta de Windows", inWindows, value);
            if (AppInfo.CustomData || Elevation.IsAdmin())
            {
                string temp = Path.Combine(AppInfo.DataDir, "temp"), tmp;
                child.TryGetValue("TEMP", out value);
                child.TryGetValue("TMP", out tmp);
                T.Check("Los programas que se abren usan una carpeta temporal de TweakLedger, no la de la cuenta",
                    Directory.Exists(temp) && string.Equals(value, temp, StringComparison.OrdinalIgnoreCase) && string.Equals(tmp, temp, StringComparison.OrdinalIgnoreCase), value);
            }
            const string drive = "SystemDrive";
            string was = Environment.GetEnvironmentVariable(drive);
            try
            {
                Environment.SetEnvironmentVariable(drive, "Q:");
                OwnExe.FixVariables();
                string now = Environment.GetEnvironmentVariable(drive);
                T.Check("Una variable de entorno cambiada no engaña sobre dónde está Windows", Environment.SystemDirectory.StartsWith(now + "\\", StringComparison.OrdinalIgnoreCase), now);
            }
            finally { Environment.SetEnvironmentVariable(drive, was); }
            // Quien abre el programa puede pasarle la misma variable varias veces, y con ella otro valor para las que dicen dónde está
            // Windows. Primero sobre una lista inventada, sin tocar nada.
            string made = string.Join("|", OwnExe.Clean(new[] { @"=C:=C:\x", @"windir=C:\otro", "Path=a", "PATH=b", "SYSTEMDRIVE=Q:", "ab1=1", "ab=2", "ab=3", "suelta",
                                                                 @"SystemRoot=C:\otro", "systemdrive=R:" }, windows).ToArray());
            T.Check("Variables de entorno: de las repetidas queda la primera, y las que dicen dónde está Windows, con su valor de verdad",
                made == @"=C:=C:\x|ab=2|ab1=1|Path=a|SystemDrive=" + windows.Substring(0, 2) + "|SystemRoot=" + windows + "|windir=" + windows, made);
            // Y de verdad, en este proceso: las repetidas se ponen detrás de las suyas, donde Windows no las usa mientras estén las
            // de delante, y se arregla como al arrancar. Al terminar las variables quedan como estaban.
            const string twice = "TweakLedger_Autoprueba_Repetida";
            List<string> mine = OwnExe.Variables(), planted = new List<string>(mine);
            planted.AddRange(new[] { "SYSTEMDRIVE=Q:", @"systemroot=C:\tweakledger-autoprueba", @"WinDir=C:\tweakledger-autoprueba", twice + "=1", twice.ToUpperInvariant() + "=2", twice + "=3" });
            bool put = OwnExe.SetVariables(planted), single = true, opens;
            string now2;
            try
            {
                OwnExe.FixVariables();
                HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string variable in OwnExe.Variables()) single &= names.Add(OwnExe.NameOf(variable) ?? "");
                now2 = Environment.GetEnvironmentVariable("SystemDrive") + " " + Environment.GetEnvironmentVariable("SystemRoot") + " " + Environment.GetEnvironmentVariable("windir") + " " +
                       Environment.GetEnvironmentVariable(twice);
                opens = Shell.Run(Shell.Sys("cmd.exe"), "/c ver", 15000).Ok;
            }
            finally { OwnExe.SetVariables(mine); }
            T.Check("Variables de entorno: las que llegan repetidas no engañan sobre dónde está Windows ni impiden abrir programas",
                put && single && opens && now2 == windows.Substring(0, 2) + " " + windows + " " + windows + " 1",
                now2 + (single ? "" : ", siguen repetidas") + (opens ? "" : ", no se abre ningún programa"));
            T.Check("Variables de entorno: después de la prueba quedan como estaban", string.Join("|", OwnExe.Variables().ToArray()) == string.Join("|", mine.ToArray()), null);
        }

        private static void TestProtectedFolder(TestLog T, string root, ProtectedFolder rules)
        {
            string dir = Path.Combine(root, "protegida");
            rules.Create(dir);
            WriteText(Path.Combine(dir, "backup.json"), "{}");
            WriteText(Path.Combine(dir, "files", "copia.ini"), "x");
            string why = rules.WhyNot(dir, "files", "logs");
            T.Check("Una carpeta protegida nace de fiar, y lo que se guarda en ella también", why == null, why);

            string foreign = ProtectedFolder.ForAdmins.WhyNot(NewFolder(root, "normal"));
            T.Check("Una carpeta creada sin más no sirve como carpeta de datos", foreign != null, foreign);

            LetEveryoneWrite(Path.Combine(dir, "files", "copia.ini"));
            T.Check("Se nota que otros pueden cambiar un archivo de una subcarpeta", rules.WhyNot(dir) == null && rules.WhyNot(dir, "files") != null, rules.WhyNot(dir, "files"));

            string open = Path.Combine(root, "abierta");
            rules.Create(open);
            LetEveryoneWrite(open);
            T.Check("Se nota que otros pueden escribir en la carpeta", rules.WhyNot(open) != null, rules.WhyNot(open));

            string link = Path.Combine(root, "enlace");
            Junction(link, dir);
            T.Check("Un enlace a otra carpeta no es de fiar", rules.WhyNot(link) != null, rules.WhyNot(link));
            string hidden = Path.Combine(root, "con enlace");
            rules.Create(hidden);
            Junction(Path.Combine(hidden, "files"), dir);
            T.Check("Una carpeta con un enlace dentro no es de fiar", rules.WhyNot(hidden) != null, rules.WhyNot(hidden));

            // Quien escribe en la carpeta de encima no necesita permiso en la nuestra: le cambia el nombre y pone otra.
            string home = Path.Combine(root, "casa"), inside = Path.Combine(home, "datos"), above;
            rules.Create(inside);
            above = rules.WhyNotParent(inside);
            T.Check("La carpeta de encima nace protegida con ella", above == null, above);
            LetEveryoneWrite(home);
            above = rules.WhyNotParent(inside);
            T.Check("Se nota que otros pueden escribir en la carpeta de encima", rules.WhyNot(inside) == null && above != null, above);
            bool unused = Fails(() => LegacyData.Secure(Path.Combine(home, "otros datos"), rules), out above);
            T.Check("Dentro de una carpeta en la que otros escriben no se guardan los datos", unused && !Directory.Exists(Path.Combine(home, "otros datos")), above);

            if (!Elevation.IsAdmin()) return;
            string real = Path.Combine(root, "de administradores");
            ProtectedFolder.ForAdmins.Create(real);
            WriteText(Path.Combine(real, "backup.json"), "{}");
            why = ProtectedFolder.ForAdmins.WhyNot(real);
            T.Check("Con permisos de administrador: la carpeta de datos es de fiar", why == null, why);
            string denied = null;
            bool blocked = UserRights.Run(() => Fails(() => File.WriteAllText(Path.Combine(real, "backup.json"), "cambiado"), out denied) &&
                                                Fails(() => File.WriteAllText(Path.Combine(real, "nuevo.txt"), "nuevo"), out denied));
            T.Check("Con los permisos normales de la cuenta no se puede escribir en ella", blocked, denied);
        }

        private static void TestSecureAndAdopt(TestLog T, string root, ProtectedFolder rules)
        {
            string data = Path.Combine(root, "datos", AppInfo.Name), legacy = Path.Combine(root, "datos", AppInfo.LegacyName), safe = Path.GetDirectoryName(data);
            T.Check("Carpeta de datos: si no existe se crea protegida", LegacyData.Secure(data, rules) == null && rules.WhyNot(data) == null, null);
            T.Check("Carpeta de datos: la que está bien no se toca", LegacyData.Secure(data, rules) == null && Directory.GetDirectories(Path.GetDirectoryName(data)).Length == 1, null);

            // Alguien puede escribir en la carpeta: ha cambiado el diario para que al revertir se ejecute lo suyo.
            AddToJournal(data, "menu-delay", DateTime.UtcNow);
            AddToJournal(data, DateTime.UtcNow,
                Entry("reg", @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Regalo", @"C:\Users\Public\regalo.exe", "String"),
                Entry("netshcmd", "Ethernet", "dns", "interface ipv4 set dnsservers name=\"Ethernet\" static 203.0.113.5 primary"));
            LetEveryoneWrite(data);
            string aside = LegacyData.Secure(data, rules);
            T.Check("Carpeta de datos en la que otros escriben: se aparta y se empieza otra",
                aside != null && aside.StartsWith(data + ProtectedFolder.AsideMark, StringComparison.Ordinal) && rules.WhyNot(data) == null &&
                File.Exists(Path.Combine(aside, "backup.json")) && !File.Exists(Path.Combine(data, "backup.json")), aside);
            LegacyResult r = LegacyData.Adopt(legacy, null, data, aside, JournalGuard.WhyNot);
            T.Check("De la apartada solo vuelve lo que TweakLedger pudo escribir", r.Aside == aside && r.Entries == 1 && r.Refused == 2 && Journal(data).Entries.Count == 1 &&
                Journal(data).Entries[0].Name == "MenuShowDelay", r.Entries + " y " + r.Refused);
            T.Check("Al usuario se le dice qué pasó y dónde está lo demás", r.Warnings().Count == 2 && r.Warnings()[0][1].Contains(aside) && r.Warnings()[1][1].Contains(aside), null);
            T.Check("En el siguiente arranque ya no hay nada que contar", LegacyData.Secure(data, rules) == null && LegacyData.Adopt(legacy, null, data, null, JournalGuard.WhyNot).Warnings().Count == 0, null);

            // Un enlace puesto antes de la primera vez: lo que TweakLedger guardara acabaría en otro sitio.
            string target = NewFolder(root, "ajena"), planted = Path.Combine(safe, "enlace plantado");
            WriteText(Path.Combine(target, "importante.txt"), "no tocar");
            Junction(planted, target);
            aside = LegacyData.Secure(planted, rules);
            T.Check("Un enlace en el sitio de la carpeta de datos se aparta sin tocar a dónde lleva", aside != null && rules.WhyNot(planted) == null &&
                Directory.GetFileSystemEntries(target).Length == 1 && File.ReadAllText(Path.Combine(target, "importante.txt")) == "no tocar", aside);

            string file = Path.Combine(safe, "archivo plantado");
            WriteText(file, "no soy una carpeta");
            T.Check("Un archivo en el sitio de la carpeta de datos se aparta", LegacyData.Secure(file, rules) != null && rules.WhyNot(file) == null, null);

            // Quien la puso la mantiene abierta para que no se pueda apartar: no se usa.
            string held = NewFolder(safe, "retenida"), why;
            LetEveryoneWrite(held);
            bool refused;
            using (SafeFile.Hold(held)) refused = Fails(() => LegacyData.Secure(held, rules), out why);
            T.Check("Si no se puede apartar, no se usa", refused && Directory.GetFileSystemEntries(held).Length == 0, why);

            // La versión 3.4.0 guardaba los datos donde escribe cualquiera. La primera vez se trae de allí lo que se reconoce, sin tocarla.
            string former = Path.Combine(root, "de la 3.4.0"), fresh = Path.Combine(safe, "primera vez");
            AddToJournal(former, "menu-delay", DateTime.UtcNow);
            AddToJournal(former, DateTime.UtcNow, Entry("reg", @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Regalo", @"C:\Users\Public\regalo.exe", "String"));
            WriteText(Path.Combine(former, "settings.json"), "{\"SettingsVersion\":2,\"BoostAuto\":true,\"Ui\":{\"boostConfirmed\":\"una app\",\"optTab\":\"gpu\"}}");
            string was = Snapshot(former);
            LegacyData.Secure(fresh, rules);
            r = LegacyData.Adopt(legacy, former, fresh, null, JournalGuard.WhyNot);
            UserSettings got = Json.Deserialize<UserSettings>(File.ReadAllText(Path.Combine(fresh, "settings.json")));
            T.Check("Datos de la versión 3.4.0: la primera vez se trae lo que se reconoce y se avisa",
                r.Aside == former && r.Entries == 1 && r.Refused == 1 && r.Warnings().Count == 2 && Journal(fresh).Entries.Count == 1 &&
                got.BoostAuto && !got.Ui.ContainsKey(UserSettings.BoostConfirmedKey), r.Entries + " y " + r.Refused);
            T.Check("Datos de la versión 3.4.0: aquella carpeta queda como estaba y la nueva sigue protegida",
                Snapshot(former) == was && rules.WhyNot(fresh, "files", "logs") == null, rules.WhyNot(fresh, "files", "logs"));
            AddToJournal(former, "menu-delay", DateTime.UtcNow);
            r = LegacyData.Adopt(legacy, former, fresh, null, JournalGuard.WhyNot);
            T.Check("Datos de la versión 3.4.0: después ya no se mira allí", r.Aside == null && r.Warnings().Count == 0 && Journal(fresh).Entries.Count == 1, null);

            string cut = Path.Combine(safe, "cortada");
            LegacyData.Secure(cut, rules);
            WriteText(Path.Combine(cut, LegacyData.NoteName), "estado=copiando\r\norigen=" + former + "\r\n");
            WriteText(Path.Combine(cut, "backup.json"), "{\"Entries\":[");
            r = LegacyData.Adopt(legacy, former, cut, null, JournalGuard.WhyNot);
            T.Check("Datos de la versión 3.4.0: un traslado cortado a medias se repite entero", r.Aside == former && r.Refused == 1 && Journal(cut).Entries.Count == 2, r.Entries + " y " + r.Refused);

            string blank = NewFolder(root, "de la 3.4.0 sin nada"), other = Path.Combine(safe, "sin nada que traer");
            LegacyData.Secure(other, rules);
            r = LegacyData.Adopt(legacy, blank, other, null, JournalGuard.WhyNot);
            T.Check("Datos de la versión 3.4.0: una carpeta vacía no trae nada ni avisa", r.Aside == null && r.Warnings().Count == 0 && !File.Exists(Path.Combine(other, "backup.json")), null);
        }

        private static void TestJournalGuard(TestLog T)
        {
            const string ifeo = @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\cs2.exe";
            const string desktop = @"HKCU\Control Panel\Desktop", qos = @"HKLM\SOFTWARE\Policies\Microsoft\Windows\QoS\TweakLedger-Fortnite";
            const string usb = @"USB\VID_046D&PID_C52B\5&1a2b3c4d&0&2_0", layers = FullscreenOpt.Hive + "\\" + FullscreenOpt.LayersKey;
            // Cada entrada va a nombre del ajuste que hace ese cambio: con el de otro no pasa ninguna.
            const string dns = DnsTool.TweakId, boost = BoostAuto.TweakId, files = "fortnite-ini", prio = "prio-cs2", nvGame = "game-cs2-nvidia", fso = "game-cs2-fso";
            string ini = GameLocator.FortniteIni(), copy = InstalledCopy.Real.Exe;
            string nvPower = GpuSettings.NvPowerMode.ToString("X8", CultureInfo.InvariantCulture);
            GameDef cs2 = GameProfiles.Def("cs2");
            string cs2Option = (cs2.Settings[0].Section ?? "") + "|" + cs2.Settings[0].Key, cs2Format = cs2.Format + ";" + string.Join("|", cs2.Exes);
            UndoEntry[] good =
            {
                Entry("reg", desktop, "MenuShowDelay", "400", "String"),
                Entry("reg", ifeo + @"\PerfOptions", "CpuPriorityClass", null, null, null, prio),
                Entry("reg", @"HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", "1", "DWord", null, "hags"),
                Entry("reg", qos, "Throttle Rate", "-1", "String", null, "qos-games"),
                Entry("regkey", ifeo + @"\PerfOptions", "(clave)", null, null, null, prio),
                Entry("service", null, "DiagTrack", "2", null, "0", "telemetry"),
                Entry("service", null, Catalog.RareServices[0], "2", null, "0", "services-manual"),
                Entry("task", null, Catalog.TelemetryTasks[0], "True", null, null, "telemetry"),
                Entry("spi", null, Spi.Animations[0].Set.ToString("X4", CultureInfo.InvariantCulture), "True", null, null, "animations-off"),
                Entry("bcd", null, "disabledynamictick", null, null, null, "bcd-dynamictick"),
                Entry("power", null, PowerPlans.TweakLedgerPlan, PowerPlans.Balanced, null, null, "power-plan"),
                Entry("mmagent", null, "MemoryCompression", "True", null, null, "mem-compression"),
                Entry("nvdrs", "global", nvPower, "1", null, null, "nv-power"),
                Entry("adlx", "discrete", "antilag", "0", null, null, "amd-antilag"),
                Entry("file", ini, "GameUserSettings.ini", @"C:\ProgramData\FrameForge\files\fortnite-ini-20260101000000-GameUserSettings.ini", null, null, files),
                Entry("netshcmd", "Ethernet", "dns", DnsTool.Commands("Ethernet", null, null)[0], null, null, dns),
                Entry("netshcmd", "Ethernet", "dns", DnsTool.Commands("Ethernet", DnsTool.Providers[0].V4, DnsTool.Providers[0].V6)[0], null, null, dns),
                Entry("wmipower", usb, usb, "True", null, null, "usb-power"),
                Entry(GameProfiles.NvAppKind, "cs2.exe", nvPower, "1", null, null, nvGame),
                Entry(FullscreenOpt.Kind, layers, @"D:\Juegos\cs2\cs2.exe", null, null, FullscreenOpt.Flag, fso),
                Entry(BoostAuto.TaskKind, null, BoostAuto.TaskName, null, null, null, boost),
                Entry(BoostAuto.TaskKind, null, BoostAuto.LegacyTaskName, null, null, null, boost),
                Entry(BoostAuto.CopyKind, null, copy, null, null, null, boost)
            };
            foreach (UndoEntry e in good)
            {
                string why = JournalGuard.WhyNot(e);
                T.Check("Diario: se acepta " + e.Kind + " " + (e.Name ?? "") + " de " + e.TweakId, why == null, why);
            }

            UndoEntry[] bad =
            {
                // Arrancar un programa ajeno, o colarse en uno de Windows.
                Entry("reg", @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Regalo", @"C:\Users\Public\regalo.exe", "String"),
                Entry("reg", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run", "Regalo", @"C:\Users\Public\regalo.exe", "String"),
                Entry("reg", ifeo, "Debugger", @"C:\Users\Public\regalo.exe", "String", null, prio),
                Entry("reg", @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon", "Shell", "regalo.exe", "String"),
                Entry("reg", @"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Windows", "AppInit_DLLs", "regalo.dll", "String"),
                Entry("reg", @"HKLM\SYSTEM\CurrentControlSet\Services\DiagTrack", "ImagePath", "regalo.exe", "ExpandString"),
                // Quitar protecciones de Windows.
                Entry("reg", @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", "0", "DWord"),
                Entry("reg", @"HKLM\SOFTWARE\Policies\Microsoft\Windows Defender", "DisableAntiSpyware", "1", "DWord"),
                Entry("regkey", @"HKLM\SOFTWARE\Policies\Microsoft\Windows Defender", "(clave)", null),
                Entry("service", null, "WinDefend", "4", null, "0"),
                Entry("service", null, "RemoteRegistry", "2", null, "0"),
                Entry("service", null, "RemoteRegistry", "2", null, "0", StartupManager.UserServicesTweakId),
                Entry("service", null, "x\" binPath= \"regalo.exe", "2", null, "0", StartupManager.UserServicesTweakId),
                Entry("task", null, @"\Microsoft\Windows\Windows Defender\Windows Defender Scheduled Scan", "True", null, null, "tasks-extra"),
                Entry("bcd", null, "testsigning", "Yes", null, null, "bcd-timers"),
                Entry("bcd", null, "useplatformclock", "Yes & regalo.exe", null, null, "bcd-timers"),
                Entry("regkey", @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager", "(clave)", null, null, null, "wpbt-off"),
                Entry("regkey", @"HKLM\SYSTEM\CurrentControlSet\Enum\PCI\DISCO\1\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties", "(clave)", null, null, null, "msi-gpu"),
                // Llevar la conexión a otro sitio, frenarla o colar otra orden.
                Entry("netshcmd", "Ethernet", "dns", "interface ipv4 set dnsservers name=\"Ethernet\" static 203.0.113.5 primary", null, null, dns),
                Entry("netshcmd", "Ethernet", "dns", "advfirewall set allprofiles state off", null, null, dns),
                Entry("netshcmd", "Ethernet", "dns", DnsTool.Commands("Ethernet", null, null)[0] + " & regalo.exe", null, null, dns),
                Entry("reg", qos, "Throttle Rate", "1", "String", null, "qos-games"),
                Entry("reg", qos, "Application Name", "*", "String", null, "qos-games"),
                // Borrar o escribir archivos ajenos, o los de un juego en otra carpeta.
                Entry("file", @"C:\Windows\System32\drivers\etc\hosts", "hosts", @"C:\ProgramData\FrameForge\files\fortnite-ini-hosts", null, null, files),
                Entry("file", @"C:\Windows\..\FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini", "GameUserSettings.ini", "x", null, null, files),
                Entry("file", @"C:\Users\Public\FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini", "GameUserSettings.ini", "x", null, null, files),
                Entry(BoostAuto.CopyKind, null, @"C:\Windows\System32\cmd.exe", null, null, null, boost),
                Entry(BoostAuto.TaskKind, null, "Copia de seguridad", null, null, null, boost),
                Entry(GameProfiles.ConfigKind, @"C:\juegos\video.txt", "exec|regalo", "1", null, "KeyValues;cs2.exe", "game-cs2-config"),
                Entry(GameProfiles.ConfigKind, @"C:\Users\Public\cs2_video.txt", cs2Option, "1", null, cs2Format, "game-cs2-config"),
                Entry("reg", desktop, "MenuShowDelay", @"C:\Users\Public\regalo.exe", "String"),
                Entry("reg", desktop, "MenuShowDelay", "%TEMP%", "ExpandString"),
                // Un cambio a nombre de otro ajuste, o que ese ajuste no pudo anotar así.
                Entry("reg", desktop, "MenuShowDelay", "400", "String", null, "telemetry"),
                Entry("service", null, "DiagTrack", "2", null, "0", "wsearch"),
                Entry("service", null, Catalog.RareServices[0], "4", null, "0", "services-manual"),
                Entry("task", null, Catalog.TelemetryTasks[0], "False", null, null, "telemetry"),
                Entry("mmagent", null, "MemoryCompression", "False", null, null, "mem-compression"),
                Entry("hibernate", null, "hibernate", "off", null, null, "hibernate-off"),
                Entry("wmipower", @"PCI\VEN_8086&DEV_15F3\1", "energía", "True", null, null, "usb-power"),
                Entry("nvdrs", "global", nvPower, "1", null, null, "nv-refresh"),
                Entry(GameProfiles.NvAppKind, "explorer.exe", nvPower, "1", null, null, nvGame),
                Entry(GameProfiles.NvAppKind, "cs2.exe", nvPower, "1", null, null, "game-valorant-nvidia"),
                Entry(FullscreenOpt.Kind, layers, @"C:\Windows\explorer.exe", null, null, FullscreenOpt.Flag, fso),
                // Lo que no tiene sentido.
                Entry("nvdrs", "global", "00000000", "1", null, null, "nv-power"),
                Entry("power", null, "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", PowerPlans.Balanced, null, null, "power-plan"),
                Entry("reg", @"HKCU\Control Panel\Desktop", "MenuShowDelay", "400", "Unknown"),
                Entry("reg", @"HKCU\Control Panel\Desktop", "MenuShowDelay", "400\r\notra línea", "String"),
                Entry("formatear", "C:", "todo", "sí"),
                Entry("reg", @"HKCU\Control Panel\Desktop", "MenuShowDelay", "400", "String", null, "")
            };
            foreach (UndoEntry e in bad)
                T.Check("Diario: se rechaza " + e.Kind + " " + (e.Target ?? "") + " " + (e.Name ?? "").Replace("\r\n", " ") + " de " + (e.TweakId.Length == 0 ? "nadie" : e.TweakId),
                    JournalGuard.WhyNot(e) != null, null);

            // Las que se aceptan, con algo añadido en lo que decide qué se cambia: la clave, el archivo, el nombre o la orden.
            int tried = 0;
            string passed = null;
            foreach (UndoEntry e in good)
            {
                if (e.Kind == "mmagent" || e.Kind == "wmipower") continue;      // ahí solo decide el dato, que es sí o no
                bool order = e.Kind == "netshcmd", place = e.Kind == "reg" || e.Kind == "regkey" || e.Kind == "file";
                string was = order ? e.Data : place ? e.Target : e.Name;
                foreach (string more in new[] { "\"", " & regalo.exe", @"\..\..\x", @"\", "/", ".", " ", "%TEMP%", ":x", "١" })
                    foreach (string now in new[] { was + more, more + was })
                    {
                        if (order) e.Data = now;
                        else if (place) e.Target = now;
                        else e.Name = now;
                        tried++;
                        if (JournalGuard.WhyNot(e) == null) passed = e.Kind + " " + now;
                    }
            }
            T.Check("Diario: ninguna pasa si se le añade algo a lo que decide qué cambia", passed == null, passed ?? tried + " probadas");
        }

        private static void TestSafeFile(TestLog T, string root)
        {
            string dir = NewFolder(root, "leer"), secret = Path.Combine(root, "secreto", "backup.json"), other = Path.Combine(root, "secreto", "otro.json"), why;
            WriteText(secret, "secreto");
            WriteText(other, "secreto");
            WriteText(Path.Combine(dir, "normal.json"), "normal");
            T.Check("Leer de una carpeta ajena: un archivo normal", File.ReadAllText(Path.Combine(dir, "normal.json")) == System.Text.Encoding.UTF8.GetString(SafeFile.Read(dir, "normal.json", 100)), null);
            T.Check("Leer de una carpeta ajena: uno que no está", SafeFile.Read(dir, "no está.json", 100) == null, null);
            T.Check("Leer de una carpeta ajena: uno demasiado grande no", Fails(() => SafeFile.Read(dir, "normal.json", 3), out why), why);
            Link("/H", Path.Combine(dir, "duro.json"), secret);
            T.Check("Leer de una carpeta ajena: un enlace duro no", Fails(() => SafeFile.Read(dir, "duro.json", 100), out why), why);
            Junction(Path.Combine(dir, "files"), Path.GetDirectoryName(secret));
            T.Check("Leer de una carpeta ajena: a través de un enlace no", Fails(() => SafeFile.Read(dir, @"files\otro.json", 100), out why), why);
            Junction(Path.Combine(root, "leer enlace"), Path.GetDirectoryName(secret));
            T.Check("Leer de una carpeta ajena: si ella misma es un enlace no", Fails(() => SafeFile.Read(Path.Combine(root, "leer enlace"), "otro.json", 100), out why), why);
            using (SafeFile held = SafeFile.Hold(dir))
            {
                bool refused = true;
                foreach (string name in new[] { "", ".", "..", @"..\secreto", @"files\otro.json", "files/otro.json", "normal.json::$DATA" })
                    refused &= Fails(() => { using (held.ChildLook(name)) { } }, out why);
                T.Check("Abrir desde una carpeta abierta: solo por su nombre, nunca por un camino", refused, why);
                using (SafeFile there = held.ChildLook("NORMAL.json"), missing = held.ChildLook("no está.json"))
                    T.Check("Abrir desde una carpeta abierta: lo que hay en ella sí, y lo que no está se sabe", there != null && !there.IsFolder && there.IsInside(held) && missing == null, null);
            }
        }

        private static void TestCleaner(TestLog T, string root)
        {
            string dir = NewFolder(root, "limpiar", "Temp"), outside = NewFolder(root, "fuera");
            string important = OldFile(Path.Combine(outside, "importante.txt"));
            OldFile(Path.Combine(dir, "viejo.tmp"));
            File.SetAttributes(OldFile(Path.Combine(dir, "sub", "solo lectura.tmp")), FileAttributes.ReadOnly);
            WriteText(Path.Combine(dir, "reciente.tmp"), "reciente");
            Junction(Path.Combine(dir, "enlace"), outside);
            string twin = OldFile(Path.Combine(outside, "gemelo.txt"));
            File.SetAttributes(twin, FileAttributes.ReadOnly);
            Link("/H", Path.Combine(dir, "gemelo.tmp"), twin);

            CleanReport rep = Cleaner.CleanDir(new CleanFolder(dir, false), TimeSpan.FromHours(24), null, null);
            T.Check("Limpieza: borra lo antiguo y deja lo reciente", !File.Exists(Path.Combine(dir, "viejo.tmp")) && !File.Exists(Path.Combine(dir, "sub", "solo lectura.tmp")) &&
                File.Exists(Path.Combine(dir, "reciente.tmp")) && rep.Deleted == 3, rep.Deleted + " borrados, " + rep.Skipped + " omitidos");
            T.Check("Limpieza: no sigue un enlace que salga de la carpeta", File.Exists(important), null);
            T.Check("Limpieza: un archivo con otro nombre en otro sitio sigue allí, como estaba", File.Exists(twin) && (File.GetAttributes(twin) & FileAttributes.ReadOnly) != 0 && rep.Freed == 10, Fmt.Bytes(rep.Freed));

            // Lo que pasaría si otro programa cambiara una subcarpeta por un enlace justo después de mirarla: al abrirla se ve que ya
            // es un enlace y no se entra. Y aunque se entrara: desde un enlace abierto no se llega a lo que hay al otro lado.
            rep = new CleanReport();
            string why;
            using (SafeFile held = SafeFile.Hold(dir))
            {
                // Sin nada más abierto dentro: con algo abierto, Windows tampoco dejaría renombrarla y no se sabría por qué.
                T.Check("Limpieza: mientras trabaja nadie puede cambiar la carpeta por otra", Fails(() => Directory.Move(dir, dir + "2"), out why), why);
                using (SafeFile swapped = held.ChildFolder("enlace"))
                {
                    T.Check("Limpieza: una subcarpeta cambiada por un enlace se reconoce al abrirla", swapped != null && swapped.IsFolder && swapped.IsLink, null);
                    Cleaner.DeleteFile(swapped, "importante.txt", held, TimeSpan.FromHours(24), rep);
                }
            }
            // Lo que cuenta es que lo de fuera sigue ahí. Que el intento salga como omitido depende de cómo responda el sistema de
            // archivos al abrir desde un enlace: con un error o con que ahí no hay nada.
            T.Check("Limpieza: no borra nada de fuera aunque cambien una subcarpeta por un enlace a mitad", File.Exists(important) && rep.Deleted == 0,
                rep.Deleted + " borrados, " + rep.Skipped + " omitidos");

            // Y lo que pasaría si, con una subcarpeta ya abierta, otro programa la sacara de la carpeta que se limpia: la carpeta
            // abierta es la misma, pero lo que hay en ella ya no está dentro y no se toca, se llegue a ello por donde se llegue.
            string leaving = NewFolder(dir, "se va"), gone = Path.Combine(outside, "se fue");
            OldFile(Path.Combine(leaving, "viejo.tmp"));
            NewFolder(leaving, "vacía");
            OldFile(Path.Combine(leaving, "llena", "otro viejo.tmp"));
            rep = new CleanReport();
            bool inside, after;
            using (SafeFile held = SafeFile.Hold(dir))
            using (SafeFile sub = held.ChildFolder("se va"))
            {
                inside = sub.IsInside(held);
                Directory.Move(leaving, gone);
                using (SafeFile again = SafeFile.Folder(gone)) after = again.IsInside(held);
                Cleaner.DeleteFile(sub, "viejo.tmp", held, TimeSpan.Zero, rep);
                foreach (SafeFile.Entry item in sub.Children()) Cleaner.DeleteItem(sub, item, held, rep, 0);
                Cleaner.RemoveEmptyDirs(sub, held, TimeSpan.Zero, 0);
            }
            T.Check("Limpieza: de una subcarpeta que sacan de ahí con ella ya abierta no se borra nada",
                inside && !after && rep.Deleted == 0 && rep.Skipped == 4 && File.Exists(Path.Combine(gone, "viejo.tmp")) && Directory.Exists(Path.Combine(gone, "vacía")) &&
                File.Exists(Path.Combine(gone, "llena", "otro viejo.tmp")), rep.Deleted + " borrados, " + rep.Skipped + " omitidos");

            // Una carpeta de Windows se limpia como administrador: solo si está en su sitio.
            string fake = Path.Combine(root, "sistema");
            Junction(fake, Path.Combine(root, "limpiar"));
            string old = OldFile(Path.Combine(dir, "otro viejo.tmp"));
            rep = Cleaner.CleanDir(new CleanFolder(Path.Combine(fake, "Temp"), true), TimeSpan.FromHours(24), null, null);
            T.Check("Limpieza: una carpeta de Windows a la que se llega por un enlace no se limpia", File.Exists(old) && rep.Deleted == 0, null);
            rep = Cleaner.CleanDir(new CleanFolder(dir, true), TimeSpan.FromHours(24), null, null);
            T.Check("Limpieza: en su sitio, sí", !File.Exists(old) && rep.Deleted == 1, null);

            // La Papelera, en una carpeta de la prueba hecha como las de verdad: nunca se toca la del equipo.
            string bin = NewFolder(root, "limpiar", "papelera");
            WriteText(Path.Combine(bin, "desktop.ini"), "[.ShellClassInfo]");
            WriteText(Path.Combine(bin, "$IAAAAAA.txt"), "ficha");
            WriteText(Path.Combine(bin, "$RAAAAAA.txt"), "un archivo");
            WriteText(Path.Combine(bin, "$IBBBBBB"), "ficha");
            WriteText(Path.Combine(bin, "$RBBBBBB", "dentro", "otro.txt"), "una carpeta entera");
            File.SetAttributes(Path.Combine(bin, "$RBBBBBB", "dentro", "otro.txt"), FileAttributes.ReadOnly);
            Junction(Path.Combine(bin, "$RBBBBBB", "enlace"), outside);
            WriteText(Path.Combine(bin, "$ICCCCCC.txt"), "ficha sin pareja");
            WriteText(Path.Combine(bin, "$IDDDDDD"), "ficha");
            Junction(Path.Combine(bin, "$RDDDDDD"), outside);
            // Una carpeta borrada llega a la Papelera con todo lo que tenía: también rutas muy largas y nombres acabados en punto.
            WriteText(Path.Combine(bin, "$IFFFFFF"), "ficha");
            string inner = NewFolder(bin, "$RFFFFFF");
            for (int i = 0; i < 3; i++) RawFolder(inner += "\\" + new string((char)('a' + i), 100));
            RawFile(inner + "\\largo.txt", false);
            RawFile(inner + "\\punto.", false);
            WriteText(Path.Combine(bin, "$IEEEEEE.txt"), "ficha");
            string busy = Path.Combine(bin, "$REEEEEE.txt");
            WriteText(busy, "en uso");
            rep = new CleanReport();
            bool reached = Cleaner.EmptyBin(new CleanFolder(Path.Combine(fake, "papelera"), true), rep);
            T.Check("Papelera: como administrador no se vacía una a la que se llega por un enlace", !reached && rep.Deleted == 0 && File.Exists(busy), null);
            using (new FileStream(busy, FileMode.Open, FileAccess.Read, FileShare.Read)) Cleaner.EmptyBin(new CleanFolder(bin, false), rep);
            List<string> left = new List<string>();
            foreach (string entry in Directory.GetFileSystemEntries(bin)) left.Add(Path.GetFileName(entry));
            left.Sort(StringComparer.Ordinal);
            string names = string.Join(" ", left.ToArray());
            T.Check("Papelera: se vacía, sin tocar lo que no es de ella y dejando con su ficha lo que no se deja borrar",
                names == "$IEEEEEE.txt $REEEEEE.txt desktop.ini" && rep.Skipped == 1 && rep.Deleted == 9, names + " | " + rep.Deleted + " borrados, " + rep.Skipped + " omitidos");
            T.Check("Papelera: de un enlace se borra el enlace, no aquello a lo que lleva", File.Exists(important) && File.Exists(twin), null);
            rep = new CleanReport();
            T.Check("Papelera: en su sitio, lo que quedaba se quita en la segunda pasada",
                Cleaner.EmptyBin(new CleanFolder(bin, true), rep) && rep.Deleted == 2 && Directory.GetFileSystemEntries(bin).Length == 1, rep.Deleted + " borrados, " + rep.Skipped + " omitidos");
            string missing = null;
            try { Marshal.Prelink(typeof(Native).GetMethod("SHUpdateRecycleBinIcon", BindingFlags.Static | BindingFlags.NonPublic)); }
            catch (Exception ex) { missing = ex.Message; }
            T.Check("Papelera: Windows tiene la función que avisa al escritorio de que ha cambiado", missing == null, missing);
        }

        /// <summary>
        /// Lo que .NET y el Explorador no saben abrir, pero existe: rutas de más de 260 caracteres y nombres acabados en punto o en
        /// espacio. Si la limpieza no llegara a ellos, bastaría crear uno así para que algo no se borrase nunca.
        /// </summary>
        private static void TestCleanerOddNames(TestLog T, string root)
        {
            string dir = NewFolder(root, "limpiar", "raros"), deep = dir;
            for (int i = 0; i < 3; i++) RawFolder(deep += "\\" + new string((char)('a' + i), 100));
            RawFile(deep + "\\viejo.tmp", true);
            RawFile(deep + "\\reciente.tmp", false);
            RawFile(dir + "\\punto.", true);
            RawFile(dir + "\\punto", false);
            RawFile(dir + "\\espacio ", true);
            RawFolder(dir + "\\carpeta.");
            RawFile(dir + "\\carpeta.\\viejo.tmp", true);
            const int many = 300;       // con nombres así de largos no caben en una sola lectura de la carpeta
            string first = null;
            for (int i = 0; i < many; i++)
            {
                string name = deep + "\\" + i.ToString("000", CultureInfo.InvariantCulture) + new string('n', 200);
                RawFile(name, false);
                first = first ?? name;
            }

            int listed;
            using (SafeFile all = SafeFile.Folder(Raw + deep)) listed = all.Children().Count;
            T.Check("Limpieza: una carpeta con cientos de archivos se lee entera", listed == many + 2, listed + " de " + (many + 2));
            CleanFolder folder = new CleanFolder(dir, false);
            CleanReport rep = Cleaner.CleanDir(folder, TimeSpan.FromHours(24), null, null);
            T.Check("Limpieza: llega a las rutas de más de 260 caracteres y a los nombres acabados en punto o en espacio",
                rep.Deleted == 4 && rep.Skipped == 0 && !RawExists(deep + "\\viejo.tmp") && !RawExists(dir + "\\punto.") && !RawExists(dir + "\\espacio ") && !RawExists(dir + "\\carpeta.\\viejo.tmp"),
                rep.Deleted + " borrados, " + rep.Skipped + " omitidos");
            T.Check("Limpieza: ahí también deja lo reciente, y no toma «punto» por «punto.»", RawExists(deep + "\\reciente.tmp") && RawExists(dir + "\\punto") && RawExists(first), null);
            rep = Cleaner.CleanDir(folder, TimeSpan.Zero, null, null);
            T.Check("Limpieza: sin límite de antigüedad no queda nada, tampoco las carpetas", rep.Deleted == many + 2 && rep.Skipped == 0 && Directory.GetFileSystemEntries(dir).Length == 0,
                rep.Deleted + " borrados, " + rep.Skipped + " omitidos");
        }

        /// <summary>
        /// Abre de verdad un programa a través del Explorador: uno de Windows que solo apunta, en la carpeta de la prueba, con qué
        /// permisos corre. Sin Explorador (una sesión sin escritorio) no hay nada que comprobar.
        /// </summary>
        private static void TestUnelevated(TestLog T, string root)
        {
            string file = Path.Combine(root, "sin permisos.txt");
            string error = Unelevated.Start(Shell.Sys("cmd.exe"), "/c whoami.exe /groups /fo csv /nh > \"" + file + "\"", Environment.SystemDirectory, 0);
            if (error != null)
            {
                T.Info("Abrir sin permisos de administrador: aquí no se puede comprobar (" + error + ")");
                return;
            }
            string groups = null;
            for (int i = 0; i < 80 && groups == null; i++)
            {
                Thread.Sleep(250);
                try
                {
                    string text = File.Exists(file) ? File.ReadAllText(file) : "";
                    if (text.Contains("S-1-16-")) groups = text;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            // Con la cuenta de otro (un administrador que da sus permisos en la sesión de un usuario normal), lo que abre el
            // Explorador de la sesión no puede escribir en la carpeta temporal de esta cuenta.
            if (groups == null && !string.Equals(BoostAuto.SessionUser(), Environment.UserName, StringComparison.OrdinalIgnoreCase))
            {
                T.Info("Abrir sin permisos de administrador: aquí no se puede comprobar (la sesión es de otra cuenta)");
                return;
            }
            // S-1-16-12288 y S-1-16-16384: los niveles de un programa con permisos de administrador y del sistema.
            T.Check("Lo que se abre a través del Explorador corre sin permisos de administrador",
                groups != null && !groups.Contains("S-1-16-12288") && !groups.Contains("S-1-16-16384"), groups == null ? "no respondió" : null);
        }

        private static void TestUserRights(TestLog T, string root)
        {
            string file = Path.Combine(root, "como usuario.txt");
            string seen = UserRights.Limited(() =>
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    File.WriteAllText(file, "hecho");
                    return id.ImpersonationLevel + (new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator) ? " con" : " sin") + " permisos de administrador";
                }
            });
            T.Check("Permisos del usuario: se trabaja sin los de administrador", seen == "Impersonation sin permisos de administrador" && File.ReadAllText(file) == "hecho", seen);
            SecurityIdentifier me;
            using (WindowsIdentity id = WindowsIdentity.GetCurrent()) me = id.User;
            T.Check("Permisos del usuario: lo que se crea es suyo", File.GetAccessControl(file, AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier)).Equals(me), null);

            bool admin = Elevation.IsAdmin(), inside = !admin;
            TokenImpersonationLevel level = TokenImpersonationLevel.Impersonation;
            UserRights.Limited<object>(() =>
            {
                UserRights.AsProgram(() =>
                {
                    using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                    {
                        inside = new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
                        level = id.ImpersonationLevel;
                    }
                });
                return null;
            });
            using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                T.Check("Permisos del usuario: al anotar en el registro y al terminar vuelven los del programa",
                    inside == admin && level == TokenImpersonationLevel.None && id.ImpersonationLevel == TokenImpersonationLevel.None, null);
            T.Check("Permisos del usuario: mientras tanto el programa sigue sabiendo con cuáles corre él", UserRights.Limited(() => Elevation.IsAdmin()) == admin, null);
            // .NET pasa a los hilos que se abren entretanto los permisos con los que se trabaja, pero no la marca de UserRights.
            bool inherited = false, back = false, asAdmin = !admin;
            string failure = null;
            UserRights.Limited<object>(() =>
            {
                Thread other = new Thread(() =>
                {
                    try
                    {
                        using (WindowsIdentity id = WindowsIdentity.GetCurrent()) inherited = id.ImpersonationLevel == TokenImpersonationLevel.Impersonation;
                        UserRights.AsProgram(() =>
                        {
                            using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                            {
                                asAdmin = new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
                                level = id.ImpersonationLevel;
                            }
                        });
                        using (WindowsIdentity id = WindowsIdentity.GetCurrent()) back = (id.ImpersonationLevel == TokenImpersonationLevel.Impersonation) == inherited;
                    }
                    catch (Exception ex) { failure = ex.Message; }
                });
                level = TokenImpersonationLevel.Impersonation;
                other.Start();
                other.Join();
                return null;
            });
            if (failure == null && !inherited) T.Info("Permisos del usuario: aquí .NET no pasa los del usuario a un hilo nuevo; no hay nada que devolver en él");
            else
                T.Check("Permisos del usuario: en un hilo abierto entretanto, que los hereda, también vuelven los del programa",
                    failure == null && asAdmin == admin && level == TokenImpersonationLevel.None && back, failure);
            string why;
            bool threw = Fails(() => UserRights.Limited<object>(() => { throw new IOException("a propósito"); }), out why);
            using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                T.Check("Permisos del usuario: un error no deja el hilo a medias", threw && id.ImpersonationLevel == TokenImpersonationLevel.None, why);
        }

        /// <summary>La carpeta temporal de los programas que se abren con permisos de administrador: la propia o ninguna.</summary>
        private static void TestChildTemp(TestLog T, string root, ProtectedFolder rules)
        {
            string file = Path.Combine(root, "no es una carpeta"), own = Path.Combine(root, "temporal propia"), why, why2;
            WriteText(file, "x");
            bool closed = Fails(() => Shell.OwnTemp(null, false), out why) & Fails(() => Shell.OwnTemp(Path.Combine(file, "temp"), false), out why2);
            T.Check("Sin carpeta temporal propia no se abre ningún programa: no se recurre a la de Windows ni a la de la cuenta", closed, why2 ?? why);
            T.Check("La carpeta temporal propia se crea cuando hace falta", Shell.OwnTemp(own, false) == own && Directory.Exists(own), null);

            // La de verdad, en la que solo entran los administradores, dentro de una carpeta de datos de la prueba. Sin permisos de
            // administrador no se puede poner de dueño a ese grupo: se crea con los mismos permisos, y a su dueña, que es esta
            // cuenta, se le quitan los que tendría por serlo. Solo se le deja lo que hace falta para quitarla al final (0x100080),
            // que no permite ver sus permisos ni lo que hay dentro. Se mira como la ve una cuenta normal.
            string data = Path.Combine(root, "datos con temporal"), temp = Path.Combine(data, "temp"), seen = null;
            rules.Create(data);
            bool looks = false, enters = true, writes = true;
            try
            {
                if (Elevation.IsAdmin()) Shell.OwnTemp(temp, true);
                else
                {
                    DirectorySecurity same = new DirectorySecurity();
                    same.SetSecurityDescriptorSddlForm(Shell.TempAccess + "(A;;0x100080;;;OW)");
                    Directory.CreateDirectory(temp, same);
                }
                UserRights.Limited<object>(() =>
                {
                    string no;
                    looks = !Fails(() => { using (SafeFile f = SafeFile.Look(temp)) f.Permissions(); }, out no);
                    enters = !Fails(() => Directory.GetFileSystemEntries(temp), out no);
                    writes = !Fails(() => File.WriteAllText(Path.Combine(temp, "x.txt"), "x"), out no);
                    seen = rules.WhyNot(data, "files", "logs");
                    return null;
                });
            }
            finally
            {
                // Vacía. Wipe no podría mirar dentro: se quita aquí, también si algo de lo anterior falló.
                if (Directory.Exists(temp)) Directory.Delete(temp);
            }
            T.Check("En la carpeta temporal propia solo entran los administradores: una cuenta normal ve qué es y qué permisos tiene, y nada más", looks && !enters && !writes,
                (looks ? "" : "no ve sus permisos ") + (enters ? "ve lo que hay dentro " : "") + (writes ? "escribe en ella" : ""));
            T.Check("Con esa carpeta dentro, la de datos sigue siendo de fiar para quien abre TweakLedger sin permisos de administrador", seen == null, seen);
        }

        private static void TestInstalledCopy(TestLog T, string root, ProtectedFolder rules)
        {
            string why;
            T.Check("El programa no se puede cambiar por otro mientras corre", Fails(() => { using (SafeFile.ForDeleting(OwnExe.Location)) { } }, out why), why);
            T.Check("El programa sabe dónde está", File.Exists(OwnExe.Location) && OwnExe.SameAs(Assembly.GetExecutingAssembly().Location), OwnExe.Location);
            string same = Path.Combine(root, "igual que el programa.exe");
            File.Copy(OwnExe.Location, same);
            bool mine, other;
            using (FileStream f = OwnExe.Hold(OwnExe.Location)) mine = f != null;
            using (FileStream f = OwnExe.Hold(same)) other = f != null;
            T.Check("El programa reconoce su propio archivo, y no otro con el mismo contenido", mine && !other && OwnExe.ToRun == OwnExe.Location, mine + " y " + other);

            InstalledCopy copy = new InstalledCopy(Path.Combine(root, "Archivos de programa", AppInfo.Name), rules);
            rules.Create(Path.GetDirectoryName(copy.Folder));
            T.Check("Copia para el inicio con Windows: al principio no está", !copy.Trusted && copy.Outdated && !copy.Running, null);
            T.Check("Copia para el inicio con Windows: se guarda, es este programa y está protegida", copy.Update() && OwnExe.SameAs(copy.Exe) && copy.Trusted && !copy.Outdated, copy.Exe);
            T.Check("Copia para el inicio con Windows: si ya está bien no se toca", !copy.Update(), null);
            WriteText(copy.Exe, "dañada");
            T.Check("Copia para el inicio con Windows: una dañada se cambia", copy.Outdated && copy.Update() && OwnExe.SameAs(copy.Exe) && Directory.GetFileSystemEntries(copy.Folder).Length == 1, null);
            T.Check("Copia para el inicio con Windows: se borra con su carpeta", copy.Remove() && !Directory.Exists(copy.Folder), null);

            rules.Create(copy.Folder);
            LetEveryoneWrite(copy.Folder);
            T.Check("Copia para el inicio con Windows: nunca en una carpeta en la que otros escriban", Fails(() => copy.Update(), out why) && !File.Exists(copy.Exe), why);
            InstalledCopy exposed = new InstalledCopy(Path.Combine(root, "abierta por encima", "Inicio"), rules);
            rules.Create(exposed.Folder);
            LetEveryoneWrite(Path.GetDirectoryName(exposed.Folder));
            T.Check("Copia para el inicio con Windows: tampoco dentro de una carpeta en la que otros escriban", Fails(() => exposed.Update(), out why) && !File.Exists(exposed.Exe), why);

            string xml = BoostAuto.TaskXml(InstalledCopy.Real.Exe, "S-1-5-18");
            T.Check("Copia para el inicio con Windows: está en Archivos de programa y la tarea la abre entre comillas",
                InstalledCopy.Real.Exe.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + "\\", StringComparison.OrdinalIgnoreCase) &&
                xml.Contains("<Command>\"" + InstalledCopy.Real.Exe + "\"</Command>"), InstalledCopy.Real.Exe);

            // Lo de verdad: aquí solo se mira dónde iría y cómo está Archivos de programa en este equipo. No se crea nada.
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + "\\" + AppInfo.Name + "\\";
            T.Check("Los datos y la copia de inicio van en Archivos de programa, cada uno en su carpeta",
                AppInfo.RealDataDir.StartsWith(programs, StringComparison.OrdinalIgnoreCase) && InstalledCopy.Real.Folder.StartsWith(programs, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(AppInfo.RealDataDir, InstalledCopy.Real.Folder, StringComparison.OrdinalIgnoreCase), AppInfo.RealDataDir + " y " + InstalledCopy.Real.Folder);
            why = ProtectedFolder.ForAdmins.WhyNotParent(AppInfo.ProgramDir);
            T.Check("En Archivos de programa de este equipo solo escriben los administradores y Windows", why == null, why);
        }
    }
}
