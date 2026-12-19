using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Management;
using TweakLedger.Core;
using Microsoft.Win32;

namespace TweakLedger.Tweaks
{
    public sealed class StartupItem
    {
        public string Name;
        public string Command;
        public string Source;
        public string ApprovedHive;
        public string ApprovedPath;
        public bool Enabled;
        public bool Locked;
        public string Advice;
    }

    public sealed class ServiceItem
    {
        public string Name;
        public string Display;
        public string Path;
        public int Start;
        public bool Delayed;
        public bool Running;
        public bool Locked;
        public string Advice;
    }

    /// <summary>
    /// Programas de inicio. Usa las mismas claves "StartupApproved" que el Administrador de
    /// tareas, asi que desactivar/activar es 100% reversible y visible en Windows.
    /// </summary>
    public static class StartupManager
    {
        public const string UserServicesTweakId = "user-services";
        private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        private const string Run32Key = @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
        private const string Approved = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

        public static List<StartupItem> List()
        {
            List<StartupItem> l = new List<StartupItem>();
            AddRun(l, "HKCU", RunKey, Approved + "Run", "Registro (usuario)");
            AddRun(l, "HKLM", RunKey, Approved + "Run", "Registro (equipo)");
            AddRun(l, "HKLM", Run32Key, Approved + "Run32", "Registro (equipo, 32 bits)");
            AddFolder(l, Environment.GetFolderPath(Environment.SpecialFolder.Startup), "HKCU", Approved + "StartupFolder", "Carpeta Inicio (usuario)");
            AddFolder(l, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "HKLM", Approved + "StartupFolder", "Carpeta Inicio (todos)");
            return l;
        }

        private static void AddRun(List<StartupItem> l, string hive, string key, string approvedPath, string source)
        {
            foreach (string name in Reg.ValueNames(hive, key))
            {
                if (string.IsNullOrEmpty(name)) continue;
                StartupItem it = new StartupItem();
                it.Name = name;
                it.Command = Reg.GetString(hive, key, name) ?? "";
                it.Source = source;
                it.ApprovedHive = hive;
                it.ApprovedPath = approvedPath;
                it.Enabled = IsEnabledAny(hive, approvedPath, name);
                Advise(it);
                l.Add(it);
            }
        }

        /// <summary>Para elementos de HKLM tambien se respeta una marca por usuario en HKCU.</summary>
        private static bool IsEnabledAny(string hive, string path, string name)
        {
            if (!IsEnabled(hive, path, name)) return false;
            return hive != "HKLM" || IsEnabled("HKCU", path, name);
        }

        private static void AddFolder(List<StartupItem> l, string folder, string hive, string approvedPath, string source)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
                foreach (string f in Directory.GetFiles(folder))
                {
                    string fn = Path.GetFileName(f);
                    if (fn.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    StartupItem it = new StartupItem();
                    it.Name = fn;
                    it.Command = f;
                    it.Source = source;
                    it.ApprovedHive = hive;
                    it.ApprovedPath = approvedPath;
                    it.Enabled = IsEnabledAny(hive, approvedPath, fn);
                    Advise(it);
                    l.Add(it);
                }
            }
            catch (Exception ex) { Logger.Warn("No se pudo leer {0}: {1}", folder, ex.Message); }
        }

        private static bool IsEnabled(string hive, string path, string name)
        {
            byte[] d = Reg.Get(hive, path, name) as byte[];
            if (d == null || d.Length == 0) return true;
            return (d[0] & 1) == 0;
        }

        public static string SetEnabled(StartupItem it, bool enabled)
        {
            if (it.Locked) return "Elemento protegido";
            try
            {
                byte[] data = new byte[12];
                if (enabled)
                {
                    data[0] = 2;
                }
                else
                {
                    data[0] = 3;
                    Array.Copy(BitConverter.GetBytes(DateTime.Now.ToFileTimeUtc()), 0, data, 4, 8);
                }
                Reg.Set(it.ApprovedHive, it.ApprovedPath, it.Name, data, RegistryValueKind.Binary);
                // Si existe una marca por usuario (HKCU) para un elemento de equipo, se iguala tambien.
                if (it.ApprovedHive == "HKLM" && Reg.Get("HKCU", it.ApprovedPath, it.Name) != null)
                    Reg.Set("HKCU", it.ApprovedPath, it.Name, data, RegistryValueKind.Binary);
                it.Enabled = enabled;
                Logger.Info("Inicio: {0} -> {1}", it.Name, enabled ? "habilitado" : "deshabilitado");
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        private static void Advise(StartupItem it)
        {
            string s = (it.Name + " " + it.Command).ToLowerInvariant();
            if (s.Contains("securityhealth")) { it.Locked = true; it.Advice = "Mantener (Seguridad de Windows)"; }
            else if (s.Contains("vgtray") || s.Contains("vanguard")) { it.Locked = true; it.Advice = "Mantener (Riot Vanguard, requerido por Valorant)"; }
            else if (s.Contains("roblox")) it.Advice = "Desactivar: corre en segundo plano y consume CPU/RAM";
            else if (s.Contains("steam")) it.Advice = "Desactivar si no juegas en Steam a diario";
            else if (s.Contains("epicgameslauncher")) it.Advice = "Desactivar: ábrelo solo cuando vayas a jugar";
            else if (s.Contains("riotclient")) it.Advice = "Desactivar: el cliente se abre al lanzar Valorant (Vanguard sigue activo)";
            else if (s.Contains("onedrive")) it.Advice = "Desactivar si no sincronizas archivos en OneDrive";
            else if (s.Contains("msedge") || s.Contains("edgeautolaunch")) it.Advice = "Desactivar: Edge precargado en segundo plano";
            else if (s.Contains("nordvpn") || s.Contains("vpn")) it.Advice = "Desactivar: usa la VPN solo cuando la necesites (añade ping)";
            else if (s.Contains("nvidia broadcast")) it.Advice = "Desactivar si no usas Broadcast (usa la GPU/Tensor cores)";
            else if (s.Contains("discord")) it.Advice = "Opcional: desactívalo si no lo usas siempre";
            else if (s.Contains("lghub")) it.Advice = "Mantener si usas perfiles/DPI/macros de Logitech";
            else if (s.Contains("spotify")) it.Advice = "Desactivar: ábrelo cuando lo uses";
            else if (s.Contains("teams") || s.Contains("skype")) it.Advice = "Desactivar si no lo usas a diario";
            else it.Advice = "";
        }

        // ------------------------------------------------------------------ servicios de terceros

        private static readonly string[] LockedServiceHints =
        {
            "easyanticheat", "beservice", "battleye", "vgc", "vgk", "faceit", "windefend", "mdcoresvc", "wdnissvc", "securityhealth",
            "nvdisplay", "audio", "rtkaudio", "realtek", "amd", "intel", "igfx", "killer", "gamingservices", "gameinput",
            "wlan", "bluetooth", "logi", "lghub_agent", "nordsec-threatprotection", "nvcontainer", "nvidia", "claude", "cowork", "epic", "riot"
        };

        /// <summary>Servicios que NO son de Windows y arrancan automaticamente (o que TweakLedger paso a Manual).</summary>
        public static List<ServiceItem> ThirdPartyServices() { return ThirdPartyServices(false); }

        /// <param name="all">También los que no arrancan solos.</param>
        internal static List<ServiceItem> ThirdPartyServices(bool all)
        {
            List<ServiceItem> l = new List<ServiceItem>();
            HashSet<string> touched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // Con todos no hace falta el diario, y puede que aún no haya: JournalGuard pregunta mientras lo está trayendo.
            if (!all) foreach (UndoEntry e in Backup.EntriesFor(UserServicesTweakId)) touched.Add(e.Name);
            string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLowerInvariant();
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher("SELECT Name, DisplayName, PathName, State FROM Win32_Service"))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        string name = Convert.ToString(mo["Name"], CultureInfo.InvariantCulture);
                        string path = (Convert.ToString(mo["PathName"], CultureInfo.InvariantCulture) ?? "");
                        string pl = path.ToLowerInvariant().Trim('"');
                        if (pl.Length == 0 || pl.StartsWith(win) || pl.Contains("\\windows\\system32") || pl.Contains("\\windows\\syswow64")) continue;
                        if (pl.Contains("\\windows defender") || pl.Contains("\\microsoft\\windows defender")) continue;
                        int start = Services.GetStart(name);
                        if (!all && start != 2 && !touched.Contains(name)) continue;
                        ServiceItem it = new ServiceItem();
                        it.Name = name;
                        it.Display = Convert.ToString(mo["DisplayName"], CultureInfo.InvariantCulture);
                        it.Path = path;
                        it.Start = start;
                        it.Delayed = Services.IsDelayed(name);
                        it.Running = string.Equals(Convert.ToString(mo["State"], CultureInfo.InvariantCulture), "Running", StringComparison.OrdinalIgnoreCase);
                        string low = (name + " " + it.Display).ToLowerInvariant();
                        foreach (string h in LockedServiceHints)
                        {
                            if (low.Contains(h)) { it.Locked = true; break; }
                        }
                        it.Advice = it.Locked ? "Protegido (driver, audio, seguridad o anti-cheat)" : AdviseService(low);
                        l.Add(it);
                    }
                }
            }
            catch (Exception ex) { Logger.Warn("No se pudieron listar servicios: {0}", ex.Message); }
            l.Sort((a, b) => string.Compare(a.Display, b.Display, StringComparison.OrdinalIgnoreCase));
            return l;
        }

        private static string AdviseService(string low)
        {
            if (low.Contains("redis") || low.Contains("mysql") || low.Contains("postgres") || low.Contains("mongo") || low.Contains("docker"))
                return "Servidor de desarrollo: pásalo a Manual si no programas a diario";
            if (low.Contains("update") || low.Contains("updater")) return "Actualizador: Manual es seguro (se actualizara al abrir la app)";
            if (low.Contains("nordvpn") || low.Contains("vpn")) return "Manual si solo usas la VPN a veces (la app lo iniciara)";
            if (low.Contains("clicktorun")) return "Office: Manual puede retrasar la apertura de Office";
            if (low.Contains("steam")) return "Manual es seguro";
            return "Revisa si lo necesitas siempre activo";
        }

        public static string SetServiceManual(ServiceItem it, bool manual)
        {
            if (it.Locked) return "Servicio protegido";
            Ctx ctx = new Ctx(UserServicesTweakId);
            string mode;
            if (manual) mode = "demand";
            else
            {
                mode = "auto";
                foreach (UndoEntry e in Backup.EntriesFor(UserServicesTweakId))
                {
                    if (string.Equals(e.Name, it.Name, StringComparison.OrdinalIgnoreCase) && e.Extra == "1") mode = "delayed-auto";
                }
            }
            bool ok = ctx.SetService(it.Name, mode, false);
            if (Backup.HasEntries(UserServicesTweakId)) Backup.MarkApplied(UserServicesTweakId);
            it.Start = Services.GetStart(it.Name);
            it.Delayed = Services.IsDelayed(it.Name);
            return ok ? null : string.Join("; ", ctx.Warnings.ToArray());
        }

        /// <summary>
        /// Detiene ahora un servicio de terceros. No cambia cómo arranca: si está en automático, volverá con el próximo arranque.
        /// Devuelve null si quedó detenido; si no, el motivo en una frase.
        /// </summary>
        public static string StopService(ServiceItem it)
        {
            if (it.Locked) return "Es un servicio protegido.";
            string err = Services.TryStop(it.Name);
            if (err == null)
            {
                // Algunos programas (su ventana o su icono de la bandeja) vuelven a iniciar su servicio en cuanto ven que paró.
                System.Threading.Thread.Sleep(1500);
                if (Services.IsRunning(it.Name)) err = "Se detuvo, pero su programa lo volvió a iniciar. Cierra el programa (también en la bandeja) y prueba otra vez.";
            }
            it.Running = Services.IsRunning(it.Name);
            Logger.Info("Servicio {0}: detener ahora -> {1}", it.Name, err ?? "detenido");
            return err;
        }

        /// <summary>Inicia ahora un servicio de terceros. Devuelve null si quedó en ejecución; si no, el motivo en una frase.</summary>
        public static string StartService(ServiceItem it)
        {
            if (it.Locked) return "Es un servicio protegido.";
            string err = Services.TryStart(it.Name);
            it.Running = Services.IsRunning(it.Name);
            Logger.Info("Servicio {0}: iniciar ahora -> {1}", it.Name, err ?? "en ejecución");
            return err;
        }
    }
}
