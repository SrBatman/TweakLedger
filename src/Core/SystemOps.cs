using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text.RegularExpressions;

namespace TweakLedger.Core
{
    // =====================================================================
    //  Servicios de Windows
    // =====================================================================
    public static class Services
    {
        public const string BaseKey = @"SYSTEM\CurrentControlSet\Services\";

        public static bool Exists(string name) { return Reg.GetDword("HKLM", BaseKey + name, "Start").HasValue; }

        public static int GetStart(string name)
        {
            uint? v = Reg.GetDword("HKLM", BaseKey + name, "Start");
            return v.HasValue ? (int)v.Value : -1;
        }

        public static bool IsDelayed(string name)
        {
            uint? d = Reg.GetDword("HKLM", BaseKey + name, "DelayedAutostart");
            return d.HasValue && d.Value == 1;
        }

        /// <summary>Nombre del modo para "sc config start=".</summary>
        public static string ModeOf(int start, bool delayed)
        {
            switch (start)
            {
                case 0: return "boot";
                case 1: return "system";
                case 2: return delayed ? "delayed-auto" : "auto";
                case 3: return "demand";
                case 4: return "disabled";
                default: return null;
            }
        }

        public static string Describe(int start, bool delayed)
        {
            switch (start)
            {
                case 0: return "Arranque";
                case 1: return "Sistema";
                case 2: return delayed ? "Automático (retrasado)" : "Automático";
                case 3: return "Manual";
                case 4: return "Deshabilitado";
                default: return "No existe";
            }
        }

        public static bool SetStart(string name, string mode, out string error)
        {
            ShellResult r = Shell.Run(Shell.Sys("sc.exe"), string.Format("config \"{0}\" start= {1}", name, mode), 30000);
            error = r.Ok ? null : r.Combined.Trim();
            return r.Ok;
        }

        public static bool IsRunning(string name)
        {
            try
            {
                using (ServiceController sc = new ServiceController(name))
                {
                    return sc.Status == ServiceControllerStatus.Running || sc.Status == ServiceControllerStatus.StartPending;
                }
            }
            catch { return false; }
        }

        public static void Stop(string name)
        {
            try
            {
                using (ServiceController sc = new ServiceController(name))
                {
                    if (sc.Status != ServiceControllerStatus.Stopped && sc.Status != ServiceControllerStatus.StopPending)
                    {
                        sc.Stop();
                    }
                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                }
            }
            catch (Exception ex) { Logger.Warn("No se pudo detener el servicio {0}: {1}", name, ex.Message); }
        }

        public static void Start(string name)
        {
            try
            {
                using (ServiceController sc = new ServiceController(name))
                {
                    if (sc.Status == ServiceControllerStatus.Stopped) sc.Start();
                }
            }
            catch (Exception ex) { Logger.Warn("No se pudo iniciar el servicio {0}: {1}", name, ex.Message); }
        }

        /// <summary>
        /// Detiene un servicio ahora y espera a que pare (Windows detiene antes los servicios que dependen de él).
        /// Devuelve null si quedó detenido; si no, el motivo en una frase para el usuario.
        /// </summary>
        public static string TryStop(string name)
        {
            try
            {
                using (ServiceController sc = new ServiceController(name))
                {
                    if (sc.Status == ServiceControllerStatus.Stopped) return null;
                    if (sc.Status != ServiceControllerStatus.StopPending)
                    {
                        if (!sc.CanStop) return "Windows no permite detener este servicio.";
                        sc.Stop();
                    }
                    sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20));
                    return null;
                }
            }
            catch (System.ServiceProcess.TimeoutException) { return "El servicio no terminó de detenerse en 20 segundos."; }
            catch (Exception ex) { return ControlError(ex); }
        }

        /// <summary>Inicia un servicio ahora y espera a que arranque. Devuelve null si quedó en ejecución; si no, el motivo.</summary>
        public static string TryStart(string name)
        {
            try
            {
                using (ServiceController sc = new ServiceController(name))
                {
                    if (sc.Status == ServiceControllerStatus.Running) return null;
                    if (sc.Status != ServiceControllerStatus.StartPending) sc.Start();
                    sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
                    return null;
                }
            }
            catch (System.ServiceProcess.TimeoutException) { return "El servicio no terminó de iniciarse en 20 segundos."; }
            catch (Exception ex) { return ControlError(ex); }
        }

        /// <summary>Motivo legible de un fallo al controlar un servicio (el detalle útil suele venir en la excepción interna).</summary>
        private static string ControlError(Exception ex)
        {
            Exception inner = ex.InnerException ?? ex;
            System.ComponentModel.Win32Exception w = inner as System.ComponentModel.Win32Exception;
            if (w != null)
            {
                if (w.NativeErrorCode == 5) return "Hacen falta permisos de administrador.";
                if (w.NativeErrorCode == 1060) return "El servicio ya no existe.";
                if (w.NativeErrorCode == 1058) return "El servicio está deshabilitado.";
                if (w.NativeErrorCode == 1051) return "Otros servicios en ejecución dependen de él.";
                if (w.NativeErrorCode == 1052 || w.NativeErrorCode == 1061) return "El servicio no acepta órdenes en este momento.";
            }
            return Lang.F("Windows rechazó la orden: {0}", inner.Message.Trim());
        }
    }

    // =====================================================================
    //  Tareas programadas (COM Schedule.Service, independiente del idioma)
    // =====================================================================
    public static class Tasks
    {
        private static object Call(object target, string method, params object[] args)
        {
            return target.GetType().InvokeMember(method, BindingFlags.InvokeMethod, null, target, args);
        }

        private static object GetProp(object target, string prop)
        {
            return target.GetType().InvokeMember(prop, BindingFlags.GetProperty, null, target, null);
        }

        private static void SetProp(object target, string prop, object value)
        {
            target.GetType().InvokeMember(prop, BindingFlags.SetProperty, null, target, new object[] { value });
        }

        private static object Connect()
        {
            Type t = Type.GetTypeFromProgID("Schedule.Service");
            object svc = Activator.CreateInstance(t);
            Call(svc, "Connect");
            return svc;
        }

        private static object GetTask(object svc, string fullPath)
        {
            int idx = fullPath.LastIndexOf('\\');
            string folder = idx <= 0 ? "\\" : fullPath.Substring(0, idx);
            string name = fullPath.Substring(idx + 1);
            object f = Call(svc, "GetFolder", folder);
            return Call(f, "GetTask", name);
        }

        /// <summary>null = la tarea no existe o no se pudo leer.</summary>
        public static bool? IsEnabled(string fullPath)
        {
            try
            {
                object svc = Connect();
                object t = GetTask(svc, fullPath);
                return (bool)GetProp(t, "Enabled");
            }
            catch { return null; }
        }

        public static bool SetEnabled(string fullPath, bool enabled, out string error)
        {
            error = null;
            try
            {
                object svc = Connect();
                object t = GetTask(svc, fullPath);
                SetProp(t, "Enabled", enabled);
                return true;
            }
            catch (Exception ex)
            {
                Exception inner = ex.InnerException ?? ex;
                error = inner.Message;
                return false;
            }
        }

        /// <summary>
        /// ¿Pide esa tarea el nivel más alto de permisos de su cuenta? Lo dice el Programador de tareas, no el texto de la
        /// definición. Que eso sean permisos de administrador depende de la cuenta: en una normal, el nivel más alto son los suyos
        /// de siempre. null = la tarea no existe o no se pudo leer.
        /// </summary>
        public static bool? AsksHighest(string fullPath)
        {
            try
            {
                object svc = Connect();
                object principal = GetProp(GetProp(GetTask(svc, fullPath), "Definition"), "Principal");
                return Convert.ToInt32(GetProp(principal, "RunLevel")) == 1;      // TASK_RUNLEVEL_HIGHEST
            }
            catch { return null; }
        }

        /// <summary>Definición (XML) de una tarea registrada, o null si no existe o no se pudo leer.</summary>
        public static string Xml(string fullPath)
        {
            try
            {
                object svc = Connect();
                object t = GetTask(svc, fullPath);
                return Convert.ToString(GetProp(t, "Xml"));
            }
            catch { return null; }
        }

        /// <summary>Comprueba una definición de tarea contra el esquema del Programador de tareas. No registra ni cambia nada.</summary>
        public static bool ValidateXml(string xml, out string error)
        {
            error = null;
            try
            {
                object svc = Connect();
                object def = Call(svc, "NewTask", 0);
                SetProp(def, "XmlText", xml);
                return true;
            }
            catch (Exception ex)
            {
                error = (ex.InnerException ?? ex).Message;
                return false;
            }
        }

        /// <summary>
        /// Crea una tarea en la carpeta raíz a partir de su XML. Se ejecuta en la sesión del usuario que indica la propia
        /// definición, sin guardar ninguna contraseña. Si ya hay una con ese nombre falla y no la toca: una tarea actualizada
        /// seguiría siendo de quien la creó, con los permisos que tuviera sobre ella.
        /// </summary>
        public static bool Create(string name, string xml, out string error)
        {
            bool denied;
            return RegisterCore(name, xml, 2 /* solo crear */, out error, out denied);
        }

        /// <summary>
        /// Pasa la definición por el mismo camino que Create, pero pidiendo al Programador de tareas que solo la compruebe
        /// (TASK_VALIDATE_ONLY): no se registra ni cambia nada. true = aceptada, false = rechazada, null = no se pudo
        /// comprobar porque Windows lo niega sin permisos de administrador.
        /// </summary>
        public static bool? CheckRegistration(string name, string xml, out string error)
        {
            bool denied;
            if (RegisterCore(name, xml, 1 /* solo comprobar */, out error, out denied)) return true;
            return denied ? (bool?)null : false;
        }

        private static bool RegisterCore(string name, string xml, int flags, out string error, out bool denied)
        {
            error = null;
            denied = false;
            try
            {
                object svc = Connect();
                object folder = Call(svc, "GetFolder", "\\");
                Call(folder, "RegisterTask", name, xml, flags, null, null, 3 /* sesión interactiva del usuario */);
                return true;
            }
            catch (Exception ex)
            {
                Exception inner = ex.InnerException ?? ex;
                error = inner.Message;
                denied = inner is UnauthorizedAccessException;
                return false;
            }
        }

        /// <summary>
        /// Borra una tarea de la carpeta raíz. Que ya no exista no es un error; que no se pueda saber si existe (sin permiso sobre
        /// ella, el servicio parado...) sí lo es: quien llama cuenta con que, si esto devuelve true, la tarea no está.
        /// </summary>
        public static bool Delete(string name, out string error)
        {
            error = null;
            try
            {
                object svc = Connect();
                object folder = Call(svc, "GetFolder", "\\");
                Call(folder, "GetTask", name);
                Call(folder, "DeleteTask", name, 0);
                return true;
            }
            catch (Exception ex)
            {
                if (IsMissing(ex)) return true;
                error = (ex.InnerException ?? ex).Message;
                return false;
            }
        }

        /// <summary>
        /// ¿Dice este error que no hay ninguna tarea con ese nombre? Así lo dice el Programador de tareas: «no se encuentra el
        /// archivo» o «la ruta». Cualquier otro (sin permiso sobre ella, el servicio parado...) no dice si la hay.
        /// </summary>
        internal static bool IsMissing(Exception ex)
        {
            int code = (ex is TargetInvocationException && ex.InnerException != null ? ex.InnerException : ex).HResult;
            return code == unchecked((int)0x80070002) || code == unchecked((int)0x80070003);
        }
    }

    // =====================================================================
    //  BCD (bcdedit)
    // =====================================================================
    public static class Bcd
    {
        public static Dictionary<string, string> Current(out bool ok)
        {
            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            ShellResult r = Shell.Run(Shell.Sys("bcdedit.exe"), "/enum {current}", 30000);
            ok = r.Ok;
            if (!r.Ok) return d;
            foreach (string raw in r.Output.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("-")) continue;
                int sp = line.IndexOf(' ');
                if (sp <= 0) continue;
                string k = line.Substring(0, sp).Trim();
                string v = line.Substring(sp).Trim();
                if (!d.ContainsKey(k)) d[k] = v;
            }
            return d;
        }

        public static bool IsYes(string v)
        {
            if (v == null) return false;
            v = v.Trim().ToLowerInvariant();
            return v == "yes" || v == "s\u00ed" || v == "si" || v == "true" || v == "1" || v == "on";
        }

        public static ShellResult Set(string name, string value)
        {
            return Shell.Run(Shell.Sys("bcdedit.exe"), "/set {current} " + name + " " + value, 30000);
        }

        public static ShellResult Delete(string name)
        {
            return Shell.Run(Shell.Sys("bcdedit.exe"), "/deletevalue {current} " + name, 30000);
        }
    }

    // =====================================================================
    //  Planes de energia
    // =====================================================================
    public static class PowerPlans
    {
        public const string UltimateTemplate = "e9a42b02-d5df-448d-aa00-03f14749eb61";
        public const string HighPerformance = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
        public const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
        public const string TweakLedgerPlan = "3ff9831b-6f80-4830-8178-736cd4229e7b";

        private static readonly Regex GuidRx = new Regex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");

        public static ShellResult Cfg(string args) { return Shell.Run(Shell.Sys("powercfg.exe"), args, 60000); }

        public static string Active()
        {
            ShellResult r = Cfg("/getactivescheme");
            Match m = GuidRx.Match(r.Output ?? "");
            return m.Success ? m.Value.ToLowerInvariant() : null;
        }

        public static string ActiveName()
        {
            ShellResult r = Cfg("/getactivescheme");
            string o = (r.Output ?? "").Trim();
            int a = o.IndexOf('('), b = o.LastIndexOf(')');
            return (a >= 0 && b > a) ? o.Substring(a + 1, b - a - 1) : o;
        }

        public static bool Exists(string guid)
        {
            ShellResult r = Cfg("/list");
            return (r.Output ?? "").IndexOf(guid, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Lee el indice AC actual de un ajuste del plan (null si no existe).</summary>
        public static int? GetAcValue(string scheme, string sub, string setting)
        {
            ShellResult r = Cfg("/query " + scheme + " " + sub + " " + setting);
            if (!r.Ok) return null;
            // La linea de valor AC es la penultima con 0x........; la de CA (AC) aparece antes que la de CC (DC).
            MatchCollection mc = Regex.Matches(r.Output, @":\s*0x([0-9a-fA-F]{8})\s*$", RegexOptions.Multiline);
            if (mc.Count < 2) return null;
            string ac = mc[mc.Count - 2].Groups[1].Value;
            return int.Parse(ac, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }
    }

    // =====================================================================
    //  Monitores
    // =====================================================================
    public sealed class DisplayInfo
    {
        public string Device;
        public string Monitor;
        public bool Primary;
        public int Width, Height, Bpp, Hz, MaxHz;
    }

    public static class Displays
    {
        private static Native.DEVMODE NewMode()
        {
            Native.DEVMODE dm = new Native.DEVMODE();
            dm.dmSize = (short)Marshal.SizeOf(typeof(Native.DEVMODE));
            return dm;
        }

        public static List<DisplayInfo> List()
        {
            List<DisplayInfo> list = new List<DisplayInfo>();
            try
            {
                for (uint i = 0; i < 32; i++)
                {
                    Native.DISPLAY_DEVICE dd = new Native.DISPLAY_DEVICE();
                    dd.cb = Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
                    if (!Native.EnumDisplayDevices(null, i, ref dd, 0)) break;
                    if ((dd.StateFlags & Native.DISPLAY_DEVICE_ATTACHED_TO_DESKTOP) == 0) continue;
                    Native.DEVMODE cur = NewMode();
                    if (!Native.EnumDisplaySettings(dd.DeviceName, Native.ENUM_CURRENT_SETTINGS, ref cur)) continue;
                    int max = cur.dmDisplayFrequency;
                    for (int m = 0; m < 10000; m++)
                    {
                        Native.DEVMODE dm = NewMode();
                        if (!Native.EnumDisplaySettings(dd.DeviceName, m, ref dm)) break;
                        if (dm.dmPelsWidth == cur.dmPelsWidth && dm.dmPelsHeight == cur.dmPelsHeight &&
                            dm.dmBitsPerPel == cur.dmBitsPerPel && dm.dmDisplayFrequency > max)
                        {
                            max = dm.dmDisplayFrequency;
                        }
                    }
                    Native.DISPLAY_DEVICE mon = new Native.DISPLAY_DEVICE();
                    mon.cb = Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
                    string monName = Native.EnumDisplayDevices(dd.DeviceName, 0, ref mon, 0) ? mon.DeviceString : "";
                    DisplayInfo di = new DisplayInfo();
                    di.Device = dd.DeviceName;
                    di.Monitor = monName;
                    di.Primary = (dd.StateFlags & Native.DISPLAY_DEVICE_PRIMARY_DEVICE) != 0;
                    di.Width = cur.dmPelsWidth;
                    di.Height = cur.dmPelsHeight;
                    di.Bpp = cur.dmBitsPerPel;
                    di.Hz = cur.dmDisplayFrequency;
                    di.MaxHz = max;
                    list.Add(di);
                }
            }
            catch (Exception ex) { Logger.Warn("No se pudieron enumerar los monitores: {0}", ex.Message); }
            return list;
        }

        public static bool SetFrequency(string device, int hz, out string error)
        {
            error = null;
            Native.DEVMODE dm = NewMode();
            if (!Native.EnumDisplaySettings(device, Native.ENUM_CURRENT_SETTINGS, ref dm))
            {
                error = "No se pudo leer el modo actual de " + device;
                return false;
            }
            dm.dmDisplayFrequency = hz;
            dm.dmFields = 0x80000 | 0x100000 | 0x40000 | Native.DM_DISPLAYFREQUENCY; // ancho, alto, bpp, frecuencia
            int t = Native.ChangeDisplaySettingsEx(device, ref dm, IntPtr.Zero, Native.CDS_TEST, IntPtr.Zero);
            if (t != Native.DISP_CHANGE_SUCCESSFUL)
            {
                error = "El modo " + hz + " Hz no es válido (código " + t + ")";
                return false;
            }
            int r = Native.ChangeDisplaySettingsEx(device, ref dm, IntPtr.Zero, Native.CDS_UPDATEREGISTRY, IntPtr.Zero);
            if (r != Native.DISP_CHANGE_SUCCESSFUL)
            {
                error = "Windows rechazó el cambio (código " + r + ")";
                return false;
            }
            return true;
        }
    }

    // =====================================================================
    //  Memoria
    // =====================================================================
    public static class MemoryOps
    {
        /// <summary>Vacia la lista standby (memoria en cache), como ISLC / RAMMap.</summary>
        public static bool PurgeStandby(out string error)
        {
            error = null;
            if (!Native.EnablePrivilege("SeProfileSingleProcessPrivilege"))
            {
                error = "No se pudo habilitar SeProfileSingleProcessPrivilege (requiere administrador)";
                return false;
            }
            int cmd = Native.MemoryPurgeStandbyList;
            int st = Native.NtSetSystemInformation(Native.SystemMemoryListInformation, ref cmd, sizeof(int));
            if (st != 0)
            {
                error = "NTSTATUS 0x" + st.ToString("X8", CultureInfo.InvariantCulture);
                return false;
            }
            return true;
        }

        public static bool? MemoryCompressionEnabled()
        {
            ShellResult r = Shell.PowerShell("(Get-MMAgent).MemoryCompression", 60000);
            if (!r.Ok) return null;
            string o = r.Output.Trim();
            if (o.Equals("True", StringComparison.OrdinalIgnoreCase)) return true;
            if (o.Equals("False", StringComparison.OrdinalIgnoreCase)) return false;
            return null;
        }
    }

    // =====================================================================
    //  Adaptador de red
    // =====================================================================
    public sealed class NicInfo
    {
        public string Name;
        public string Description;
        public string Guid;          // {XXXXXXXX-...}
        public string ClassKey;      // SYSTEM\CurrentControlSet\Control\Class\{4d36e972...}\00NN
        public string PnpId;         // PCI\VEN_...
        public string DriverVersion;
        public string DriverDate;
        public string Provider;
        public bool Wireless;
        public long SpeedBps;
    }

    public static class Nic
    {
        public const string NetClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";

        private static readonly string[] VirtualHints =
        {
            "virtual", "vpn", "tap-", "tap ", "tunnel", "hyper-v", "loopback", "wireguard", "nordlynx", "openvpn",
            "vmware", "virtualbox", "zerotier", "hamachi", "tailscale", "bluetooth", "wintun", "npcap", "teredo"
        };

        public static bool LooksVirtual(string description)
        {
            string d = (description ?? "").ToLowerInvariant();
            foreach (string h in VirtualHints) if (d.Contains(h)) return true;
            return false;
        }

        public static string FindClassKey(string netCfgInstanceId)
        {
            foreach (string sub in Reg.SubKeys("HKLM", NetClass))
            {
                if (sub.Length != 4) continue;
                string id = Reg.GetString("HKLM", NetClass + "\\" + sub, "NetCfgInstanceId");
                if (id != null && string.Equals(id, netCfgInstanceId, StringComparison.OrdinalIgnoreCase))
                {
                    return NetClass + "\\" + sub;
                }
            }
            return null;
        }

        /// <summary>Adaptador fisico activo con puerta de enlace (prefiere cable sobre Wi-Fi).</summary>
        public static NicInfo FindActive()
        {
            NicInfo best = null;
            NetworkInterface[] all;
            try { all = NetworkInterface.GetAllNetworkInterfaces(); }
            catch { return null; }
            foreach (NetworkInterface ni in all)
            {
                try
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType != NetworkInterfaceType.Ethernet &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.GigabitEthernet &&
                        ni.NetworkInterfaceType != NetworkInterfaceType.Wireless80211) continue;
                    if (LooksVirtual(ni.Description) || LooksVirtual(ni.Name)) continue;
                    if (ni.GetIPProperties().GatewayAddresses.Count == 0) continue;
                    string ck = FindClassKey(ni.Id);
                    if (ck == null) continue;
                    NicInfo n = new NicInfo();
                    n.Name = ni.Name;
                    n.Description = ni.Description;
                    n.Guid = ni.Id;
                    n.ClassKey = ck;
                    n.PnpId = Reg.GetString("HKLM", ck, "DeviceInstanceID");
                    n.DriverVersion = Reg.GetString("HKLM", ck, "DriverVersion");
                    n.DriverDate = Reg.GetString("HKLM", ck, "DriverDate");
                    n.Provider = Reg.GetString("HKLM", ck, "ProviderName");
                    n.Wireless = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
                    n.SpeedBps = ni.Speed;
                    if (best == null || (best.Wireless && !n.Wireless)) best = n;
                }
                catch { }
            }
            return best;
        }

        /// <summary>True si el driver expone esa propiedad avanzada (Ndi\Params\keyword).</summary>
        public static bool Supports(NicInfo n, string keyword)
        {
            return n != null && Reg.KeyExists("HKLM", n.ClassKey + "\\Ndi\\Params\\" + keyword);
        }

        public static bool Restart(NicInfo n)
        {
            if (n == null) return false;
            ShellResult r = Shell.PowerShell("Get-NetAdapter | Where-Object { $_.InterfaceGuid -eq " + Shell.PsQuote(n.Guid) + " } | Restart-NetAdapter -Confirm:$false", 120000);
            if (!r.Ok) Logger.Warn("No se pudo reiniciar el adaptador {0}: {1}", n.Name, r.Error.Trim());
            return r.Ok;
        }
    }

    // =====================================================================
    //  Discos
    // =====================================================================
    public static class Storage
    {
        /// <summary>Letra de unidad -> "HDD" / "SSD" / "SSD NVMe" / "Desconocido".</summary>
        public static Dictionary<char, string> DriveMediaTypes()
        {
            Dictionary<char, string> result = new Dictionary<char, string>();
            try
            {
                ManagementScope scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
                Dictionary<string, string> disks = new Dictionary<string, string>();
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DeviceId, MediaType, BusType FROM MSFT_PhysicalDisk")))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        string id = Convert.ToString(mo["DeviceId"], CultureInfo.InvariantCulture);
                        int mt = mo["MediaType"] == null ? 0 : Convert.ToInt32(mo["MediaType"], CultureInfo.InvariantCulture);
                        int bus = mo["BusType"] == null ? 0 : Convert.ToInt32(mo["BusType"], CultureInfo.InvariantCulture);
                        string t = mt == 3 ? "HDD" : (mt == 4 ? (bus == 17 ? "SSD NVMe" : "SSD") : "Desconocido");
                        disks[id] = t;
                    }
                }
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DiskNumber, DriveLetter FROM MSFT_Partition")))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        object dl = mo["DriveLetter"];
                        if (dl == null) continue;
                        int c = Convert.ToInt32(dl, CultureInfo.InvariantCulture);
                        if (c == 0) continue;
                        string disk = Convert.ToString(mo["DiskNumber"], CultureInfo.InvariantCulture);
                        string t;
                        if (disks.TryGetValue(disk, out t)) result[char.ToUpperInvariant((char)c)] = t;
                    }
                }
            }
            catch (Exception ex) { Logger.Warn("No se pudo leer el tipo de disco: {0}", ex.Message); }
            return result;
        }
    }

    // =====================================================================
    //  Punto de restauracion
    // =====================================================================
    public static class RestorePoint
    {
        public static bool Create(string description, out string message)
        {
            const string key = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
            uint? prev = Reg.GetDword("HKLM", key, "SystemRestorePointCreationFrequency");
            try { Reg.SetDword("HKLM", key, "SystemRestorePointCreationFrequency", 0); } catch { }
            ShellResult r = Shell.PowerShell(
                "try { Enable-ComputerRestore -Drive ($env:SystemDrive + '\\') } catch { } ; " +
                "Checkpoint-Computer -Description " + Shell.PsQuote(description) + " -RestorePointType 'MODIFY_SETTINGS'", 900000);
            try
            {
                if (prev.HasValue) Reg.SetDword("HKLM", key, "SystemRestorePointCreationFrequency", prev.Value);
                else Reg.DeleteValue("HKLM", key, "SystemRestorePointCreationFrequency");
            }
            catch { }
            message = r.Ok ? "Punto de restauración creado." : ("No se pudo crear el punto de restauración: " + r.Error.Trim());
            return r.Ok;
        }
    }

    // =====================================================================
    //  Juegos conocidos y procesos protegidos
    // =====================================================================
    public static class Games
    {
        public const string FortniteExe = "FortniteClient-Win64-Shipping.exe";
        public const string ValorantExe = "VALORANT-Win64-Shipping.exe";

        public static readonly string[] GameExes = { FortniteExe, ValorantExe };

        /// <summary>Procesos que nunca se deben cerrar ni limitar (sistema, anti-cheat, juegos, drivers, audio, GPU).</summary>
        public static readonly ProtectedSet Protected = new ProtectedSet(
            new[]
            {
                "system", "idle", "registry", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "lsaiso", "svchost",
                "fontdrvhost", "dwm", "explorer", "sihost", "taskhostw", "ctfmon", "runtimebroker", "searchapp", "searchui",
                "startmenuexperiencehost", "shellexperiencehost", "textinputhost", "audiodg", "spoolsv", "memory compression",
                "securityhealthservice", "securityhealthsystray", "msmpeng", "nissrv", "mpdefendercoreservice", "smartscreen",
                "conhost", "dllhost", "wudfhost", "lsm", "wlanext", "dashost", "applicationframehost", "systemsettings",
                "systemsettingsbroker", "lockapp", "backgroundtaskhost", "taskmgr", "wmiprvse", "searchhost", "shellhost",
                "vgc", "vgtray", "vgk", "vgm", "beservice", "eac_launcher", "nvsphelper64",
                "lghub", "lghub_agent", "lghub_system_tray", "lghub_updater",
                // lanzadores: cerrarlos o limitarlos puede cerrar o frenar el juego que abrieron
                "steam", "steamwebhelper", "steamservice", "gameoverlayui", "gameoverlayui64",
                "battle.net", "upc", "ubisoftconnect", "uplaywebcore", "ubisoftgamelauncher",
                "eadesktop", "eabackgroundservice", "ealauncher", "origin", "originwebhelperservice",
                "galaxyclient", "epicwebhelper"
            },
            new[]
            {
                // por patrón: anti-cheat y juegos, GPU, audio, seguridad, y esta misma app
                "anticheat", "easyanti", "battleye", "faceit", "vanguard", "riot", "valorant", "fortnite", "epicgames",
                "nvidia", "nvcontainer", "nvdisplay", "radeon", "amdrs", "igfx",
                "audio", "rtk", "realtek", "nahimic", "dolby",
                "defender", "securityhealth", "tweakledger", "claude"
            });
    }

    /// <summary>Conjunto de nombres protegidos: coincidencia exacta o por fragmento del nombre.</summary>
    public sealed class ProtectedSet
    {
        private readonly HashSet<string> exact;
        private readonly string[] hints;

        public ProtectedSet(string[] exactNames, string[] nameHints)
        {
            exact = new HashSet<string>(exactNames, StringComparer.OrdinalIgnoreCase);
            hints = nameHints;
        }

        public bool Contains(string processName)
        {
            if (string.IsNullOrEmpty(processName)) return true;
            if (exact.Contains(processName)) return true;
            string low = processName.ToLowerInvariant();
            foreach (string h in hints) if (low.Contains(h)) return true;
            return false;
        }
    }
}
