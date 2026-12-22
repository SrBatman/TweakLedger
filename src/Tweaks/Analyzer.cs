using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    public enum Severity { Critico, Importante, Sugerencia, Correcto }

    public sealed class Finding
    {
        public Severity Severity;
        public string Title;
        public string Detail;
        /// <summary>Página de TweakLedger que lo explica con detalle (su clave, por ejemplo "equipo") y fila a la que lleva; null si no hay.</summary>
        public string Page, Anchor;
        /// <summary>Dónde se resuelve: "BIOS", "Hardware"... (null si no aplica).</summary>
        public string Place;

        public Finding(Severity s, string title, string detail)
        {
            Severity = s; Title = title; Detail = detail;
        }

        public static string SeverityText(Severity s)
        {
            switch (s)
            {
                case Severity.Critico: return "CRÍTICO";
                case Severity.Importante: return "IMPORTANTE";
                case Severity.Sugerencia: return "SUGERENCIA";
                default: return "OK";
            }
        }
    }

    public sealed class SystemReport
    {
        public string Os = "", Cpu = "", Gpu = "", GpuDriver = "", Ram = "", RamDetail = "", Board = "", Bios = "";
        public string Network = "", Disks = "", Monitors = "", PowerPlan = "";
        /// <summary>Cada letra de unidad con el tipo de su disco: "C: SSD NVMe".</summary>
        public List<string> Drives = new List<string>();
        public string FortniteDir, ValorantDir;
        public bool IsNvidia, IsX3D;
        /// <summary>Datos del equipo con los que se hizo el análisis.</summary>
        public HardwareInfo Hw;
        public List<DisplayInfo> DisplayList = new List<DisplayInfo>();
        public NicInfo Nic;
        /// <summary>Página Equipo: reparto de la memoria, Resizable BAR, salud de los discos y temperatura (null si no se pudo leer).</summary>
        public EquipmentReport Equip;
        public List<Finding> Findings = new List<Finding>();

        public string ToText()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Lang.Say("==== TweakLedger - Análisis del sistema ({0}) ====", Fmt.Now()));
            sb.AppendLine(Fmt.Row("Sistema:", Os));
            sb.AppendLine(Fmt.Row("CPU:", Cpu));
            sb.AppendLine(Fmt.Row("GPU:", Lang.F("{0}  (driver {1})", Gpu, GpuDriver)));
            sb.AppendLine(Fmt.Row("RAM:", Ram));
            sb.AppendLine(Fmt.Row("", RamDetail));
            sb.AppendLine(Fmt.Row("Placa:", Board + "  BIOS " + Bios));
            sb.AppendLine(Fmt.Row("Red:", Network));
            sb.AppendLine(Fmt.Row("Discos:", Disks));
            sb.AppendLine(Fmt.Row("Monitores:", Monitors));
            sb.AppendLine(Fmt.Row("Energía:", PowerPlan));
            sb.AppendLine(Fmt.Row("Fortnite:", FortniteDir ?? "no encontrado"));
            sb.AppendLine(Fmt.Row("Valorant:", ValorantDir ?? "no encontrado"));
            sb.AppendLine();
            foreach (Finding f in Findings)
            {
                sb.AppendLine("[" + Lang.T(Finding.SeverityText(f.Severity)) + "] " + Lang.T(f.Title));
                if (!string.IsNullOrEmpty(f.Detail)) sb.AppendLine("    " + Lang.T(f.Detail).Replace("\n", "\n    "));
            }
            if (Equip != null)
            {
                sb.AppendLine();
                sb.Append(Equip.ToText());
            }
            return sb.ToString();
        }
    }

    // ---------------------------------------------------------------------- deteccion de juegos
    public sealed class EpicInstalled
    {
        public List<EpicItem> InstallationList { get; set; }
    }

    public sealed class EpicItem
    {
        public string InstallLocation { get; set; }
        public string AppName { get; set; }
        public string NamespaceId { get; set; }
    }

    public static class GameLocator
    {
        private static readonly string ProgData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

        public static string FortniteDir()
        {
            try
            {
                string f = Path.Combine(ProgData, @"Epic\UnrealEngineLauncher\LauncherInstalled.dat");
                if (File.Exists(f))
                {
                    EpicInstalled ei = Json.Deserialize<EpicInstalled>(File.ReadAllText(f, Encoding.UTF8));
                    if (ei != null && ei.InstallationList != null)
                    {
                        foreach (EpicItem it in ei.InstallationList)
                        {
                            if (it != null && string.Equals(it.AppName, "Fortnite", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(it.InstallLocation))
                                return it.InstallLocation;
                        }
                    }
                }
            }
            catch (Exception ex) { Logger.Warn("No se pudo leer LauncherInstalled.dat: {0}", ex.Message); }
            string def = @"C:\Program Files\Epic Games\Fortnite";
            return Directory.Exists(def) ? def : null;
        }

        public static string FortniteExe()
        {
            string d = FortniteDir();
            return d == null ? null : Path.Combine(d, @"FortniteGame\Binaries\Win64\" + Games.FortniteExe);
        }

        public static string ValorantDir()
        {
            try
            {
                string y = Path.Combine(ProgData, @"Riot Games\Metadata\valorant.live\valorant.live.product_settings.yaml");
                if (File.Exists(y))
                {
                    foreach (string line in File.ReadAllLines(y))
                    {
                        string t = line.Trim();
                        if (t.StartsWith("product_install_full_path:", StringComparison.OrdinalIgnoreCase))
                        {
                            string v = t.Substring(t.IndexOf(':') + 1).Trim().Trim('"').Replace('/', '\\');
                            if (v.Length > 0) return v;
                        }
                    }
                }
                string j = Path.Combine(ProgData, @"Riot Games\RiotClientInstalls.json");
                if (File.Exists(j))
                {
                    Dictionary<string, object> root = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(j, Encoding.UTF8));
                    object ac;
                    if (root != null && root.TryGetValue("associated_client", out ac))
                    {
                        Dictionary<string, object> map = ac as Dictionary<string, object>;
                        if (map != null)
                        {
                            foreach (string k in map.Keys)
                            {
                                if (k.IndexOf("VALORANT", StringComparison.OrdinalIgnoreCase) >= 0)
                                    return k.Replace('/', '\\').TrimEnd('\\');
                            }
                        }
                    }
                }
            }
            catch (Exception ex) { Logger.Warn("No se pudo localizar Valorant: {0}", ex.Message); }
            string def = @"C:\Riot Games\VALORANT\live";
            return Directory.Exists(def) ? def : null;
        }

        public static string ValorantExe()
        {
            string d = ValorantDir();
            return d == null ? null : Path.Combine(d, @"ShooterGame\Binaries\Win64\" + Games.ValorantExe);
        }

        public static string FortniteIni()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini");
        }

        /// <summary>El programa de Riot Client con el que se abre Valorant (lo dice RiotClientInstalls.json), o null.</summary>
        public static string RiotClientExe()
        {
            try
            {
                string j = Path.Combine(ProgData, @"Riot Games\RiotClientInstalls.json");
                if (!File.Exists(j)) return null;
                Dictionary<string, object> root = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(j, Encoding.UTF8));
                if (root == null) return null;
                foreach (string k in new[] { "rc_live", "rc_default" })
                {
                    object v;
                    string p = root.TryGetValue(k, out v) ? v as string : null;
                    if (string.IsNullOrEmpty(p)) continue;
                    p = p.Replace('/', '\\');
                    if (File.Exists(p)) return p;
                }
            }
            catch (Exception ex) { Logger.Warn("No se pudo localizar Riot Client: {0}", ex.Message); }
            return null;
        }

        /// <summary>El icono de Valorant que guarda Riot Client o, si falta, el programa que arranca el juego; null si no hay ninguno.</summary>
        public static string ValorantIcon()
        {
            try
            {
                string ico = Path.Combine(ProgData, @"Riot Games\Metadata\valorant.live\valorant.live.ico");
                if (File.Exists(ico)) return ico;
                string d = ValorantDir();
                string stub = d == null ? null : Path.Combine(d, "VALORANT.exe");
                return (stub != null && File.Exists(stub)) ? stub : null;
            }
            catch { return null; }
        }
    }

    // ---------------------------------------------------------------------- analizador
    public static class Analyzer
    {
        internal static List<ManagementObject> Wmi(string query, string scope)
        {
            List<ManagementObject> l = new List<ManagementObject>();
            try
            {
                ManagementObjectSearcher s = scope == null
                    ? new ManagementObjectSearcher(query)
                    : new ManagementObjectSearcher(new ManagementScope(scope), new ObjectQuery(query));
                using (s)
                {
                    foreach (ManagementObject mo in s.Get()) l.Add(mo);
                }
            }
            catch (Exception ex) { Logger.Warn("WMI '{0}': {1}", query, ex.Message); }
            return l;
        }

        internal static string Str(ManagementObject mo, string prop)
        {
            try
            {
                object v = mo[prop];
                return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture).Trim();
            }
            catch { return ""; }
        }

        internal static long Num(ManagementObject mo, string prop)
        {
            try
            {
                object v = mo[prop];
                return v == null ? 0 : Convert.ToInt64(v, CultureInfo.InvariantCulture);
            }
            catch { return 0; }
        }

        /// <summary>Velocidad nominal (XMP/DOCP) a partir del numero de parte del modulo.</summary>
        public static int RatedSpeedFromPart(string part)
        {
            if (string.IsNullOrEmpty(part)) return 0;
            Match m = Regex.Match(part, @"AX4U(\d{4})", RegexOptions.IgnoreCase);          // ADATA / XPG
            if (m.Success) return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            m = Regex.Match(part, @"KF4(\d{2})C", RegexOptions.IgnoreCase);                // Kingston FURY
            if (m.Success) return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 100;
            m = Regex.Match(part, @"BL\d+G(\d{2})C", RegexOptions.IgnoreCase);             // Crucial Ballistix
            if (m.Success) return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 100;
            m = Regex.Match(part, @"(?<!\d)(2133|2400|2666|2800|2933|3000|3200|3333|3466|3600|3733|3800|4000|4133|4266|4400|4600|4800|5200|5600|6000|6400|6800|7200)(?!\d)");
            if (m.Success) return int.Parse(m.Value, CultureInfo.InvariantCulture);
            return 0;
        }

        /// <summary>"32.0.16.1742" -> "617.42"</summary>
        public static string NvidiaVersion(string winVer)
        {
            try
            {
                string[] p = winVer.Split('.');
                if (p.Length != 4) return winVer;
                string digits = (int.Parse(p[2], CultureInfo.InvariantCulture) % 10).ToString(CultureInfo.InvariantCulture) + p[3].PadLeft(4, '0');
                return digits.Substring(0, digits.Length - 2) + "." + digits.Substring(digits.Length - 2);
            }
            catch { return winVer; }
        }

        /// <summary>True si la placa no informa de su modelo (equipos de marca que dejan los campos sin rellenar).</summary>
        private static bool GenericBoardName(string board)
        {
            string b = (board ?? "").Trim().ToLowerInvariant();
            if (b.Length < 3) return true;
            foreach (string k in new[] { "to be filled", "default string", "system product name", "system manufacturer", "not applicable", "o.e.m." })
                if (b.Contains(k)) return true;
            return false;
        }

        private static string VendorSite(string vendor)
        {
            if (vendor == GpuInfo.Nvidia) return "nvidia.com";
            if (vendor == GpuInfo.Amd) return "amd.com";
            if (vendor == GpuInfo.Intel) return "intel.com";
            return "la web del fabricante";
        }

        public static SystemReport Run()
        {
            SystemReport r = new SystemReport();
            List<Finding> F = r.Findings;
            HardwareInfo hw = HardwareInfo.Detect();
            r.Hw = hw;

            // ---- SO
            r.Os = hw.OsCaption + (hw.DisplayVersion.Length > 0 ? " " + hw.DisplayVersion : "") + " (build " + hw.OsBuild.ToString(CultureInfo.InvariantCulture) + ")";

            // ---- CPU
            r.Cpu = Lang.F("{0}  ({1} núcleos / {2} hilos)", hw.CpuName, hw.Cores, hw.Threads);
            r.IsX3D = hw.IsX3D;

            // ---- GPU
            if (hw.MainGpu != null)
            {
                r.Gpu = hw.MainGpu.Name;
                r.GpuDriver = hw.MainGpu.DriverVersion;
                r.IsNvidia = hw.MainGpu.Vendor == GpuInfo.Nvidia;
            }

            // ---- RAM
            long totalRam = 0;
            int configured = 0, rated = 0, modules = 0;
            HashSet<string> parts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<long> sizes = new HashSet<long>();
            StringBuilder ramDet = new StringBuilder();
            foreach (ManagementObject mo in Wmi("SELECT Capacity, Speed, ConfiguredClockSpeed, PartNumber, DeviceLocator FROM Win32_PhysicalMemory", null))
            {
                modules++;
                long cap = Num(mo, "Capacity");
                totalRam += cap;
                sizes.Add(cap);
                int cfg = (int)Num(mo, "ConfiguredClockSpeed");
                if (cfg == 0) cfg = (int)Num(mo, "Speed");
                if (configured == 0 || cfg < configured) configured = cfg;
                string part = Str(mo, "PartNumber");
                parts.Add(part);
                int rs = RatedSpeedFromPart(part);
                if (rs > 0 && (rated == 0 || rs < rated)) rated = rs;
                if (ramDet.Length > 0) ramDet.Append(" | ");
                ramDet.Append(Str(mo, "DeviceLocator") + ": " + (cap / (1L << 30)) + " GB " + part);
            }
            r.Ram = Lang.N(modules, "{0} GB en {1} módulo a {2} MHz{3}", "{0} GB en {1} módulos a {2} MHz{3}", totalRam / (1L << 30), modules, configured,
                rated > 0 ? Lang.F(" (módulos de {0} MHz)", rated) : "");
            r.RamDetail = ramDet.ToString();
            bool slowRam = rated > 0 && configured > 0 && rated - configured >= 200;
            if (slowRam && !hw.IsLaptop)
            {
                // En un portátil la velocidad la fija el fabricante y casi nunca se puede cambiar: no se aconseja nada.
                bool mixedKits = parts.Count > 1 || sizes.Count > 1;
                bool amd = hw.CpuVendor == HardwareInfo.CpuAmd;
                bool ddr4 = rated <= 4400;
                string four = null;
                if (modules >= 4)
                    four = Lang.Text(
                        Lang.F("Con 4 módulos el perfil de {0} MHz no siempre es estable: si el PC no arranca o da errores, prueba {1} MHz o sube un poco el voltaje de " +
                               "la memoria hasta el que indica el kit{2}.", rated, rated - 200, ddr4 ? " (normalmente 1.35 V en DDR4)" : ""),
                        mixedKits ? Lang.F("Tienes kits mezclados ({0} módulos de distinta capacidad o modelo). Alternativa: deja solo los 2 módulos más grandes en las " +
                                           "ranuras que recomienda el manual de la placa (normalmente A2 y B2); con 2 módulos el perfil suele ser estable.", modules) : null);
                Finding slow = new Finding(Severity.Importante,
                    Lang.F("La RAM funciona a {0} MHz pero tus módulos son de {1} MHz", configured, rated),
                    Lang.Lines(
                        Lang.Text(amd ? "Mejora gratuita desde la BIOS (Supr o F2 al encender): activa el perfil de memoria (según la placa se llama DOCP, EXPO, A-XMP o XMP)."
                                      : "Mejora gratuita desde la BIOS (Supr o F2 al encender): activa el perfil XMP de la memoria.",
                            "Más ancho de banda y menos latencia de memoria mejoran sobre todo los FPS mínimos.",
                            hw.IsX3D ? "Los Ryzen X3D dependen menos de la RAM por su caché grande: espera una mejora moderada." : null),
                        amd && ddr4 ? "En placas AM4 deja FCLK en 1:1 con la memoria (FCLK = MHz/2, por ejemplo 1600 MHz para 3200)." : null,
                        four,
                        "Comprueba la estabilidad con TestMem5 u OCCT (30-60 min) y revisa que no aparezcan errores WHEA (Visor de eventos, ID 19)."));
                slow.Page = EquipmentReport.PageKey;      // la página Equipo trae los pasos de la BIOS de cada marca
                slow.Anchor = "ram-profile";
                F.Add(slow);
            }
            else if (configured > 0 && !slowRam)
            {
                F.Add(new Finding(Severity.Correcto, Lang.F("RAM a {0} MHz", configured), "La memoria ya funciona a su velocidad nominal."));
            }

            // ---- Placa / BIOS
            foreach (ManagementObject mo in Wmi("SELECT Manufacturer, Product FROM Win32_BaseBoard", null))
                r.Board = Str(mo, "Manufacturer") + " " + Str(mo, "Product");
            foreach (ManagementObject mo in Wmi("SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS", null))
            {
                string rd = Str(mo, "ReleaseDate");
                r.Bios = Str(mo, "SMBIOSBIOSVersion") + (rd.Length >= 8 ? " (" + rd.Substring(0, 4) + "-" + rd.Substring(4, 2) + "-" + rd.Substring(6, 2) + ")" : "");
                int year;
                if (rd.Length >= 4 && int.TryParse(rd.Substring(0, 4), NumberStyles.Integer, CultureInfo.InvariantCulture, out year) && DateTime.Now.Year - year >= 2)
                {
                    F.Add(new Finding(Severity.Sugerencia, Lang.F("BIOS de {0}", year),
                        Lang.Text(hw.IsLaptop ? "Busca una versión más reciente en la web del fabricante de tu portátil." : "Busca una versión más reciente en la web del fabricante de tu placa base.",
                            "Las más recientes suelen mejorar la estabilidad de la memoria y la compatibilidad con procesadores nuevos. Actualízala siguiendo las instrucciones del fabricante.",
                            GenericBoardName(r.Board) ? "Tu placa no informa de su modelo (equipo de marca): busca por el modelo del PC." : null)));
                }
            }

            // ---- Equipo: reparto de la memoria, Resizable BAR, salud de los discos y temperatura de la gráfica (solo lectura)
            try
            {
                r.Equip = EquipmentReport.Detect(hw);
                F.AddRange(r.Equip.Findings());
            }
            catch (Exception ex) { Logger.Warn("Lectura del equipo: {0}", ex.Message); }

            // ---- Pantallas
            r.DisplayList = Displays.List();
            List<string> monitors = new List<string>();
            foreach (DisplayInfo d in r.DisplayList)
            {
                monitors.Add(Lang.F(d.Primary ? "[Principal] {0}x{1} @ {2} Hz (max {3})" : "{0}x{1} @ {2} Hz (max {3})", d.Width, d.Height, d.Hz, d.MaxHz));
                if (d.MaxHz > d.Hz)
                {
                    F.Add(new Finding(d.Primary ? Severity.Critico : Severity.Importante,
                        Lang.F(d.Primary ? "Monitor principal a {0} Hz, soporta {1} Hz" : "Monitor secundario a {0} Hz, soporta {1} Hz", d.Hz, d.MaxHz),
                        Lang.Text("Activa el ajuste 'Monitores a su frecuencia máxima' en Optimizar (o Configuración > Pantalla > Pantalla avanzada).",
                            d.Primary ? "Jugar a menos Hz de los que da tu monitor desperdicia FPS y aumenta la latencia visual."
                                      : "Monitores con Hz distintos pueden provocar microtirones en ventana sin bordes.")));
                }
                else if (d.Primary)
                {
                    F.Add(new Finding(Severity.Correcto, Lang.F("Monitor principal a {0} Hz (máximo)", d.Hz), ""));
                }
            }
            r.Monitors = Lang.Join(" | ", monitors);

            // ---- Discos y ubicacion de juegos
            char systemDrive = 'C';
            try { systemDrive = char.ToUpperInvariant(Environment.SystemDirectory[0]); } catch { }
            Dictionary<char, string> media = Storage.DriveMediaTypes();
            List<string> disks = new List<string>();
            foreach (KeyValuePair<char, string> kv in media)
            {
                string disk = Lang.F("{0}: {1}", kv.Key, kv.Value);
                r.Drives.Add(disk);
                try
                {
                    DriveInfo di = new DriveInfo(kv.Key.ToString());
                    if (di.IsReady)
                    {
                        disk = Lang.F("{0}: {1} ({2} libres)", kv.Key, kv.Value, Fmt.Bytes(di.AvailableFreeSpace));
                        double pct = di.AvailableFreeSpace * 100.0 / Math.Max(1, di.TotalSize);
                        if (kv.Key == systemDrive && pct < 12)
                            F.Add(new Finding(Severity.Importante, Lang.F("Poco espacio libre en {0}: ({1}%)", systemDrive, pct.ToString("0", CultureInfo.InvariantCulture)),
                                "Deja al menos un 15% libre en el disco de Windows para que mantenga su velocidad. Usa la página Limpieza."));
                    }
                }
                catch { }
                disks.Add(disk);
            }
            r.Disks = Lang.Join(" | ", disks);
            r.FortniteDir = GameLocator.FortniteDir();
            r.ValorantDir = GameLocator.ValorantDir();
            CheckGameDrive(F, "Fortnite", r.FortniteDir, media);
            CheckGameDrive(F, "Valorant", r.ValorantDir, media);

            // ---- Red
            r.Nic = Nic.FindActive();
            if (r.Nic != null)
            {
                r.Network = Lang.F("{0} ({1} Mbps) driver {2} {3} [{4}]", r.Nic.Description, r.Nic.SpeedBps / 1000000, r.Nic.DriverVersion, r.Nic.DriverDate, r.Nic.Provider);
                int year = 0;
                if (!string.IsNullOrEmpty(r.Nic.DriverDate) && r.Nic.DriverDate.Length >= 4)
                    int.TryParse(r.Nic.DriverDate.Substring(r.Nic.DriverDate.Length - 4), NumberStyles.Integer, CultureInfo.InvariantCulture, out year);
                bool generic = string.Equals(r.Nic.Provider, "Microsoft", StringComparison.OrdinalIgnoreCase);
                if (generic && year > 0 && year < 2021)
                {
                    string d = r.Nic.Description ?? "";
                    string site = d.IndexOf("Realtek", StringComparison.OrdinalIgnoreCase) >= 0 ? " (realtek.com)"
                                : ((d.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0 || d.IndexOf("Killer", StringComparison.OrdinalIgnoreCase) >= 0) ? " (intel.com)" : "");
                    F.Add(new Finding(Severity.Importante, Lang.F("Driver de red genérico de Microsoft del {0}", year),
                        Lang.F("Tu tarjeta usa el driver básico que trae Windows ({0}). Descarga el driver oficial de '{1}' desde la web de su fabricante{2}" +
                        " o desde la de tu placa o portátil. El driver oficial permite desactivar el ahorro de energía (EEE/Green Ethernet) y suele tener menos latencia y menos picos. " +
                        "Después vuelve a aplicar los ajustes de Red.", r.Nic.DriverVersion, d, site)));
                }
                if (r.Nic.Wireless)
                    F.Add(new Finding(Severity.Importante, "Estás jugando por Wi-Fi", "Un cable Ethernet reduce el ping y, sobre todo, los picos (jitter y pérdida de paquetes)."));
            }
            else r.Network = "No se detectó un adaptador físico activo";

            // ---- VBS / HVCI
            foreach (ManagementObject mo in Wmi("SELECT VirtualizationBasedSecurityStatus FROM Win32_DeviceGuard", @"\\.\root\Microsoft\Windows\DeviceGuard"))
            {
                long vbs = Num(mo, "VirtualizationBasedSecurityStatus");
                if (vbs == 2)
                    F.Add(new Finding(Severity.Sugerencia, "VBS / Integridad de memoria activa",
                        "Cuesta algo de rendimiento, pero TweakLedger NO la desactiva: es una protección de Windows y algunos anti-cheats, como Vanguard de Valorant, pueden exigirla (VAN:RESTRICTION 5)."));
                else
                    F.Add(new Finding(Severity.Correcto, "VBS / Integridad de memoria desactivada", "Sin sobrecarga de virtualización."));
            }

            // ---- Plan de energia
            r.PowerPlan = PowerPlans.ActiveName();

            // ---- Procesos pesados en segundo plano
            List<string> heavy = new List<string>();
            foreach (ProcInfo p in GameBoost.RunningApps())
                if (!p.Protected && p.WorkingSet >= 400L * 1024 * 1024) heavy.Add(Lang.F("{0} ({1})", p.Name, Fmt.Bytes(p.WorkingSet)));
            if (heavy.Count > 0)
                F.Add(new Finding(Severity.Sugerencia, "Apps pesadas abiertas en segundo plano",
                    Lang.Lines(Lang.Join(", ", heavy),
                        "Ciérralas antes de jugar o usa Game Boost. Otro juego abierto o un navegador con muchas pestañas reparten CPU, memoria y GPU con el juego.")));

            // ---- Inicio
            int enabledStartup = 0;
            foreach (StartupItem it in StartupManager.List())
                if (it.Enabled) enabledStartup++;
            if (enabledStartup > 6)
                F.Add(new Finding(Severity.Sugerencia, Lang.F("{0} programas arrancan con Windows", enabledStartup),
                    "Revisa la página Arranque y desactiva lo que no uses a diario."));

            // ---- Fortnite: modo de ventana
            try
            {
                string ini = GameLocator.FortniteIni();
                if (File.Exists(ini))
                {
                    string fm = IniFile.Get(ini, "/Script/FortniteGame.FortGameUserSettings", "FullscreenMode");
                    if (fm == "2")
                        F.Add(new Finding(Severity.Importante, "Fortnite está en modo 'Ventana'",
                            "En modo ventana el compositor de Windows puede añadir latencia. Usa 'Pantalla completa' (o el ajuste de Fortnite de TweakLedger)."));
                }
            }
            catch { }

            // ---- Windows 10
            if (!hw.Windows11 && hw.OsBuild > 0)
            {
                F.Add(new Finding(Severity.Sugerencia, "Windows 10 ya no tiene soporte general (desde octubre de 2025)",
                    "Las mejoras nuevas de drivers y juegos se centran en Windows 11. Si tu PC es compatible (TPM 2.0 y Arranque seguro activos en la BIOS), " +
                    "tenlo en cuenta a medio plazo. No es obligatorio."));
            }

            // ---- Tarjetas gráficas
            GpuInfo main = hw.MainGpu;
            if (main != null && main.DriverDate.HasValue && (DateTime.Now - main.DriverDate.Value).TotalDays > 365)
            {
                F.Add(new Finding(Severity.Sugerencia, Lang.F("El driver de la tarjeta gráfica es de {0}", main.DriverDate.Value.Year),
                    Lang.F("Descarga uno reciente desde {0}. Los drivers nuevos traen mejoras para los juegos recientes; si el actual te funciona bien, no es urgente.", VendorSite(main.Vendor))));
            }
            if (hw.HasIntegratedAndDedicated && main != null)
            {
                F.Add(new Finding(Severity.Sugerencia, "El equipo tiene gráfica integrada y gráfica dedicada",
                    Lang.Text(Lang.F("Comprueba que cada juego usa la dedicada ({0}): Configuración > Sistema > Pantalla > Gráficos, elige el juego y marca 'Alto rendimiento'.", main.Name),
                        hw.IsLaptop ? null : "En un sobremesa, conecta el monitor a la tarjeta gráfica y no a la placa base.")));
            }
            if (hw.IsLaptop)
            {
                F.Add(new Finding(Severity.Sugerencia, "Portátil: juega enchufado y en modo rendimiento",
                    "Con batería, el procesador y la gráfica limitan su potencia. Conecta el cargador, elige el modo de rendimiento en la app del fabricante " +
                    "(Armoury Crate, Lenovo Vantage, OMEN Gaming Hub, Alienware Command Center...) y deja libres las rejillas de ventilación."));
            }

            // ---- Consejos de hardware que solo se hacen a mano
            if (hw.CpuVendor == HardwareInfo.CpuAmd && hw.RyzenSeries >= 5000 && !hw.IsLaptop)
            {
                F.Add(new Finding(Severity.Sugerencia, Lang.F("{0}: Curve Optimizer (opcional, avanzado)", HardwareInfo.ShortCpu(hw.CpuName)),
                    "Un undervolt con Curve Optimizer negativo baja las temperaturas y mantiene el boost más tiempo (más estabilidad de FPS que FPS extra). " +
                    "Hazlo desde la BIOS si tu placa lo ofrece; las herramientas que lo aplican desde Windows usan un driver que algunos anti-cheats pueden bloquear. " +
                    "Empieza en -10 o -15 y valida con CoreCycler. TweakLedger no lo cambia automáticamente."));
            }
            F.Add(new Finding(Severity.Sugerencia, "Periféricos y router",
                "Mouse a 1000 Hz de polling o más (125 Hz añade unos 3 ms de media) y conectado a un USB trasero de la placa, sin hubs. " +
                "Para la red, lo que más baja el ping cuando alguien más usa Internet es activar SQM / QoS anti-bufferbloat en el router (prueba en waveform.com/tools/bufferbloat)."));
            // Lo que TweakLedger deja a propósito en manos del usuario en el panel de cada fabricante.
            if (main != null && main.Vendor == GpuInfo.Nvidia)
            {
                F.Add(new Finding(Severity.Sugerencia, "Panel de NVIDIA: lo que conviene dejar como está",
                    "Deja la sincronización vertical en 'Usar la configuración de la aplicación 3D' y la velocidad máxima de fotogramas sin límite global: forzarlas " +
                    "afecta a todos los programas y choca con G-SYNC y con la generación de fotogramas. Con G-SYNC, la receta de NVIDIA es sincronización vertical " +
                    "activada en el panel más Reflex dentro del juego (o el modo de latencia baja en Ultra): el límite de FPS se pone solo. " +
                    "No cambies la optimización de subprocesos ni el método de presentación de Vulkan/OpenGL: no hay mediciones que lo respalden. " +
                    "En la NVIDIA app, deja desactivados los filtros de juego y el modo foto si no los usas: en 2024 llegaron a costar FPS aun sin usarlos."));
            }
            else if (main != null && main.Vendor == GpuInfo.Amd)
            {
                F.Add(new Finding(Severity.Sugerencia, "AMD Software: lo que conviene revisar a mano",
                    "En AMD Software > Juegos > Gráficos: no uses el perfil HYPR-RX para competitivo (activa el escalado y la generación de fotogramas, que añaden retraso). " +
                    "Deja Radeon Chill, Enhanced Sync, el límite de FPS y Fluid Motion Frames desactivados, y 'Esperar la sincronización vertical' en " +
                    "'Desactivado, a menos que la aplicación lo especifique'. La calidad del filtrado de texturas, la teselación y la caché de sombreadores están bien como vienen. " +
                    "Activa Radeon Anti-Lag, o Anti-Lag 2 dentro del juego si lo ofrece, y FreeSync en Pantalla si tu monitor lo admite. " +
                    "No desactives el servicio 'AMD External Events Utility': FreeSync y los atajos dependen de él."));
            }
            {
                string vendor = main != null ? main.Vendor : GpuInfo.Other;
                string lowLag = vendor == GpuInfo.Nvidia ? "NVIDIA Reflex"
                              : (vendor == GpuInfo.Amd ? "AMD Anti-Lag 2 (o Anti-Lag en el driver si el juego no lo trae)" : "el modo de baja latencia del juego, si lo tiene");
                string fortnite = r.FortniteDir == null ? null
                    : Lang.F("Fortnite: {0}malla y efectos bajos, hierba y desenfoque desactivados. Compara el modo Rendimiento con DirectX 12 en una repetición " +
                             "(Rendimiento da más FPS; DirectX 12 puede dar mejores FPS mínimos cuando ya compiló los sombreadores).",
                             vendor == GpuInfo.Nvidia ? "NVIDIA Reflex = Activado + Impulso, " : "");
                string valorant = r.ValorantDir == null ? null
                    : Lang.F("Valorant: calidades en Bajo, MSAA 2x o ninguno, Viñeta, Bloom, Distorsión y Sombras desactivados{0}. " +
                             "Renderizado multihilo activado si tu procesador tiene 8 hilos o más.",
                             vendor == GpuInfo.Nvidia ? "; prueba Reflex 'Activado' frente a 'Activado + Impulso'" : "");
                F.Add(new Finding(Severity.Sugerencia, "Ajustes recomendados dentro de los juegos", Lang.Lines(
                    Lang.F("En cualquier juego competitivo: activa {0}, desactiva VSync dentro del juego y usa pantalla completa. " +
                           "Baja sombras, efectos y posprocesado antes que la resolución.", lowLag),
                    fortnite, valorant,
                    "Si tu monitor tiene G-SYNC o FreeSync: déjalo activado, con VSync activado en el panel del driver y los FPS limitados unos pocos por debajo de los Hz " +
                    "(Reflex lo hace solo). Sin sincronía adaptativa: VSync desactivado en todos lados.")));
            }

            F.Sort((a, b) => a.Severity.CompareTo(b.Severity));
            return r;
        }

        private static void CheckGameDrive(List<Finding> F, string game, string dir, Dictionary<char, string> media)
        {
            if (string.IsNullOrEmpty(dir) || dir.Length < 2 || dir[1] != ':') return;
            char letter = char.ToUpperInvariant(dir[0]);
            string type;
            if (!media.TryGetValue(letter, out type)) return;
            if (type == "HDD")
                F.Add(new Finding(Severity.Critico, Lang.F("{0} está instalado en un disco duro (HDD)", game),
                    "Muévelo a un SSD: carga mucho más rápido y da menos tirones al cargar texturas y sombreadores."));
            else
                F.Add(new Finding(Severity.Correcto, type == "Desconocido" ? Lang.F("{0} está en la unidad {1}:", game, letter) : Lang.F("{0} está en un {1} ({2}:)", game, type, letter), ""));
        }
    }

    // ---------------------------------------------------------------------- INI simple (Unreal)
    public static class IniFile
    {
        public static Encoding DetectEncoding(byte[] bytes)
        {
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) return Encoding.Unicode;
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF) return Encoding.BigEndianUnicode;
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) return new UTF8Encoding(true);
            return new UTF8Encoding(false);
        }

        public static string Get(string path, string section, string key)
        {
            string current = null;
            foreach (string raw in UserRights.Run(() => File.ReadAllLines(path)))
            {
                string line = raw.Trim();
                if (line.StartsWith("[") && line.EndsWith("]")) { current = line.Substring(1, line.Length - 2); continue; }
                if (!string.Equals(current, section, StringComparison.OrdinalIgnoreCase)) continue;
                int eq = line.IndexOf('=');
                if (eq > 0 && string.Equals(line.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase))
                    return line.Substring(eq + 1).Trim();
            }
            return null;
        }

        /// <summary>Fija clave=valor dentro de la seccion (la crea si no existe). Conserva la codificacion original.</summary>
        public static void Set(string path, string section, IDictionary<string, string> values)
        {
            byte[] bytes = UserRights.Read(path);
            Encoding enc = DetectEncoding(bytes);
            string text = enc.GetString(bytes);
            if (text.Length > 0 && text[0] == '\uFEFF') text = text.Substring(1);
            string nl = text.Contains("\r\n") ? "\r\n" : "\n";
            List<string> lines = new List<string>(text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None));
            HashSet<string> done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int sectionStart = -1, sectionEnd = lines.Count;
            string current = null;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    if (sectionStart >= 0 && sectionEnd == lines.Count) sectionEnd = i;
                    current = line.Substring(1, line.Length - 2);
                    if (string.Equals(current, section, StringComparison.OrdinalIgnoreCase) && sectionStart < 0) sectionStart = i;
                    continue;
                }
                if (!string.Equals(current, section, StringComparison.OrdinalIgnoreCase)) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim();
                string v;
                if (values.TryGetValue(k, out v))
                {
                    lines[i] = k + "=" + v;
                    done.Add(k);
                }
            }
            List<string> missing = new List<string>();
            foreach (KeyValuePair<string, string> kv in values) if (!done.Contains(kv.Key)) missing.Add(kv.Key + "=" + kv.Value);
            if (missing.Count > 0)
            {
                if (sectionStart < 0)
                {
                    if (lines.Count > 0 && lines[lines.Count - 1].Trim().Length != 0) lines.Add("");
                    lines.Add("[" + section + "]");
                    lines.AddRange(missing);
                }
                else
                {
                    int insertAt = sectionEnd;
                    while (insertAt - 1 > sectionStart && lines[insertAt - 1].Trim().Length == 0) insertAt--;
                    lines.InsertRange(insertAt, missing);
                }
            }
            string output = string.Join(nl, lines.ToArray());
            byte[] pre = enc.GetPreamble();
            byte[] body = enc.GetBytes(output);
            byte[] all = new byte[pre.Length + body.Length];
            Buffer.BlockCopy(pre, 0, all, 0, pre.Length);
            Buffer.BlockCopy(body, 0, all, pre.Length, body.Length);
            UserRights.Write(path, all);
        }
    }
}
