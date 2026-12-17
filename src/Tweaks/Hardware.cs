using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;
using System.Text.RegularExpressions;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    /// <summary>Una tarjeta gráfica del equipo y su driver.</summary>
    public sealed class GpuInfo
    {
        public const string Nvidia = "NVIDIA";
        public const string Amd = "AMD";
        public const string Intel = "Intel";
        public const string Other = "Otro";

        public string Name = "", Vendor = Other, PnpId = "";
        /// <summary>Versión del driver tal como la da Windows (por ejemplo 32.0.15.6094).</summary>
        public string DriverRaw = "";
        /// <summary>Versión como la nombra el fabricante (560.94 en NVIDIA, 24.12.1 en AMD) o la de Windows si no se conoce.</summary>
        public string DriverVersion = "";
        /// <summary>Versión de NVIDIA como número (560.94) o 0.</summary>
        public double NvVersion;
        public DateTime? DriverDate;
        /// <summary>Gráfica integrada en el procesador.</summary>
        public bool Integrated;
        /// <summary>Clave de clase del adaptador (SYSTEM\CurrentControlSet\Control\Class\{4d36e968...}\000N) o null.</summary>
        public string ClassKey;
    }

    /// <summary>
    /// Lo que TweakLedger necesita saber del equipo para decidir qué ajustes ofrecer: versión de Windows, tipo de equipo,
    /// procesador, tarjetas gráficas y discos. Todo es de solo lectura y cada dato tiene un valor neutro si no se puede leer.
    /// </summary>
    public sealed class HardwareInfo
    {
        public const string CpuAmd = "AMD";
        public const string CpuIntel = "Intel";

        public int OsBuild;
        public bool Windows11;
        public string OsCaption = "Windows", DisplayVersion = "", Edition = "";

        public string CpuName = "", CpuVendor = "";
        public int Cores, Threads;
        public bool IsX3D;
        /// <summary>Serie de un Ryzen (5000, 7000...) o 0.</summary>
        public int RyzenSeries;

        public bool IsLaptop;
        public bool HasHdd;
        public long RamBytes;

        public List<GpuInfo> Gpus = new List<GpuInfo>();
        /// <summary>La gráfica con la que se juega: la dedicada si hay una, si no la integrada.</summary>
        public GpuInfo MainGpu;

        public bool HasNvidia { get { return Find(GpuInfo.Nvidia) != null; } }
        public bool HasAmdGpu { get { return Find(GpuInfo.Amd) != null; } }
        public bool HasIntegratedAndDedicated
        {
            get
            {
                bool i = false, d = false;
                foreach (GpuInfo g in Gpus) { if (g.Integrated) i = true; else d = true; }
                return i && d;
            }
        }

        /// <summary>Primera tarjeta de ese fabricante; se prefiere la dedicada.</summary>
        public GpuInfo Find(string vendor)
        {
            GpuInfo any = null;
            foreach (GpuInfo g in Gpus)
            {
                if (g.Vendor != vendor) continue;
                if (!g.Integrated) return g;
                if (any == null) any = g;
            }
            return any;
        }

        private static List<ManagementObject> Wmi(string query)
        {
            List<ManagementObject> l = new List<ManagementObject>();
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(query))
                    foreach (ManagementObject mo in s.Get()) l.Add(mo);
            }
            catch (Exception ex) { Logger.Warn("WMI '{0}': {1}", query, ex.Message); }
            return l;
        }

        private static string Str(ManagementObject mo, string prop)
        {
            try { object v = mo[prop]; return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture).Trim(); }
            catch { return ""; }
        }

        private static long Num(ManagementObject mo, string prop)
        {
            try { object v = mo[prop]; return v == null ? 0 : Convert.ToInt64(v, CultureInfo.InvariantCulture); }
            catch { return 0; }
        }

        /// <summary>Fabricante a partir del identificador PCI del dispositivo (VEN_10DE, VEN_1002, VEN_8086).</summary>
        public static string VendorOf(string pnpId, string name)
        {
            string p = (pnpId ?? "").ToUpperInvariant(), n = (name ?? "").ToUpperInvariant();
            if (p.Contains("VEN_10DE") || n.Contains("NVIDIA")) return GpuInfo.Nvidia;
            if (p.Contains("VEN_1002") || p.Contains("VEN_1022") || n.Contains("RADEON") || n.Contains("AMD ")) return GpuInfo.Amd;
            if (p.Contains("VEN_8086") || n.Contains("INTEL")) return GpuInfo.Intel;
            return GpuInfo.Other;
        }

        /// <summary>True si el nombre corresponde a una gráfica integrada en el procesador.</summary>
        public static bool LooksIntegrated(string vendor, string name)
        {
            string n = (name ?? "").ToUpperInvariant();
            if (vendor == GpuInfo.Nvidia) return false;
            if (vendor == GpuInfo.Intel) return !n.Contains("ARC") || n.Contains("ARC(TM) GRAPHICS") || n.Contains("ARC GRAPHICS");
            if (vendor == GpuInfo.Amd)
            {
                // Las integradas se llaman "AMD Radeon(TM) Graphics", "Radeon Vega 8 Graphics", "Radeon 780M Graphics"...; las dedicadas, "Radeon RX ...".
                if (n.Contains(" RX ") || n.Contains("RX ") || n.Contains(" PRO W") || n.Contains("FIREPRO")) return false;
                return n.Contains("GRAPHICS") || n.Contains("VEGA") || Regex.IsMatch(n, @"\b\d{3}M\b");
            }
            return false;
        }

        /// <summary>"32.0.15.6094" -> 560.94 (los cinco últimos dígitos de la versión de Windows). 0 si no tiene ese formato.</summary>
        public static double NvidiaNumber(string winVer)
        {
            try
            {
                string[] p = (winVer ?? "").Split('.');
                if (p.Length != 4) return 0;
                string digits = (int.Parse(p[2], CultureInfo.InvariantCulture) % 10).ToString(CultureInfo.InvariantCulture) + p[3].PadLeft(4, '0');
                return double.Parse(digits.Substring(0, digits.Length - 2) + "." + digits.Substring(digits.Length - 2), CultureInfo.InvariantCulture);
            }
            catch { return 0; }
        }

        /// <summary>Fecha de un valor CIM_DATETIME ("20240813000000.000000-000").</summary>
        public static DateTime? CimDate(string s)
        {
            if (s == null || s.Length < 8) return null;
            DateTime d;
            if (DateTime.TryParseExact(s.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d;
            return null;
        }

        /// <summary>Nombre corto del procesador: "Ryzen 7 5800X3D", "Core i5-12400F".</summary>
        public static string ShortCpu(string name)
        {
            string s = (name ?? "").Replace("(R)", "").Replace("(TM)", "").Replace("AMD ", "").Replace("Intel ", "").Replace("CPU ", "");
            s = Regex.Replace(s, @"\s+\d+-Core Processor.*$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s+@.*$", "");
            s = Regex.Replace(s, @"\s+with Radeon.*$", "", RegexOptions.IgnoreCase);
            s = Regex.Replace(s, @"\s{2,}", " ").Trim();
            return s.Length > 0 ? s : (name ?? "");
        }

        /// <summary>Clave de clase del adaptador de pantalla que corresponde a ese dispositivo, o null.</summary>
        private static string DisplayClassKey(string pnpId)
        {
            try
            {
                if (string.IsNullOrEmpty(pnpId)) return null;
                string driver = Reg.GetString("HKLM", @"SYSTEM\CurrentControlSet\Enum\" + pnpId, "Driver");   // "{4d36e968-...}\0001"
                if (string.IsNullOrEmpty(driver)) return null;
                return @"SYSTEM\CurrentControlSet\Control\Class\" + driver;
            }
            catch { return null; }
        }

        public static HardwareInfo Detect()
        {
            HardwareInfo h = new HardwareInfo();
            try
            {
                h.OsBuild = Environment.OSVersion.Version.Build;
                h.Windows11 = h.OsBuild >= 22000;
                const string cv = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
                h.DisplayVersion = Reg.GetString("HKLM", cv, "DisplayVersion") ?? "";
                h.Edition = Reg.GetString("HKLM", cv, "EditionID") ?? "";
            }
            catch (Exception ex) { Logger.Warn("Versión de Windows: {0}", ex.Message); }

            foreach (ManagementObject mo in Wmi("SELECT Caption FROM Win32_OperatingSystem"))
            {
                string c = Str(mo, "Caption");
                if (c.Length > 0) h.OsCaption = c;
            }

            foreach (ManagementObject mo in Wmi("SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
            {
                h.CpuName = Str(mo, "Name");
                string man = Str(mo, "Manufacturer").ToUpperInvariant();
                h.CpuVendor = (man.Contains("AMD") || h.CpuName.ToUpperInvariant().Contains("AMD")) ? CpuAmd
                            : ((man.Contains("INTEL") || h.CpuName.ToUpperInvariant().Contains("INTEL")) ? CpuIntel : "");
                h.Cores += (int)Num(mo, "NumberOfCores");
                h.Threads += (int)Num(mo, "NumberOfLogicalProcessors");
            }
            h.IsX3D = h.CpuName.IndexOf("X3D", StringComparison.OrdinalIgnoreCase) >= 0;
            Match rz = Regex.Match(h.CpuName, @"Ryzen\s+(?:Threadripper\s+)?\d\s+(?:PRO\s+)?(\d{4})", RegexOptions.IgnoreCase);
            if (rz.Success) int.TryParse(rz.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out h.RyzenSeries);

            foreach (ManagementObject mo in Wmi("SELECT PCSystemType, TotalPhysicalMemory FROM Win32_ComputerSystem"))
            {
                h.IsLaptop = Num(mo, "PCSystemType") == 2;
                h.RamBytes = Num(mo, "TotalPhysicalMemory");
            }

            foreach (ManagementObject mo in Wmi("SELECT Name, DriverVersion, DriverDate, PNPDeviceID FROM Win32_VideoController"))
            {
                GpuInfo g = new GpuInfo();
                g.Name = Str(mo, "Name");
                g.PnpId = Str(mo, "PNPDeviceID");
                if (!g.PnpId.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase)) continue;      // pantallas virtuales, escritorio remoto...
                g.Vendor = VendorOf(g.PnpId, g.Name);
                g.DriverRaw = Str(mo, "DriverVersion");
                g.DriverDate = CimDate(Str(mo, "DriverDate"));
                g.Integrated = LooksIntegrated(g.Vendor, g.Name);
                g.ClassKey = DisplayClassKey(g.PnpId);
                g.DriverVersion = g.DriverRaw;
                if (g.Vendor == GpuInfo.Nvidia)
                {
                    g.NvVersion = NvidiaNumber(g.DriverRaw);
                    if (g.NvVersion > 0) g.DriverVersion = g.NvVersion.ToString("0.00", CultureInfo.InvariantCulture);
                }
                else if (g.Vendor == GpuInfo.Amd && g.ClassKey != null)
                {
                    // AMD usa tres numeraciones para un mismo driver; la que ve el usuario (24.12.1) está en la clave del adaptador.
                    string adrenalin = Reg.GetString("HKLM", g.ClassKey, "RadeonSoftwareVersion");
                    if (!string.IsNullOrEmpty(adrenalin)) g.DriverVersion = adrenalin.Trim();
                }
                h.Gpus.Add(g);
            }
            foreach (string v in new[] { GpuInfo.Nvidia, GpuInfo.Amd, GpuInfo.Intel, GpuInfo.Other })
            {
                if (h.MainGpu != null) break;
                foreach (GpuInfo g in h.Gpus) if (g.Vendor == v && !g.Integrated) { h.MainGpu = g; break; }
            }
            if (h.MainGpu == null && h.Gpus.Count > 0) h.MainGpu = h.Gpus[0];

            try
            {
                foreach (KeyValuePair<char, string> kv in Storage.DriveMediaTypes())
                    if (kv.Value == "HDD") h.HasHdd = true;
            }
            catch (Exception ex) { Logger.Warn("Tipos de disco: {0}", ex.Message); }
            return h;
        }
    }
}
