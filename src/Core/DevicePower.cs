using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;

namespace TweakLedger.Core
{
    /// <summary>
    /// Casilla "Permitir que el equipo apague este dispositivo para ahorrar energia"
    /// del Administrador de dispositivos (clase WMI MSPower_DeviceEnable).
    /// </summary>
    public static class DevicePower
    {
        public sealed class Entry
        {
            public string Instance;
            public bool AllowTurnOff;
        }

        public const string NotFound = "dispositivo no encontrado";

        private static ManagementScope Scope() { return new ManagementScope(@"\\.\root\wmi"); }

        public static List<Entry> List(Func<string, bool> filter)
        {
            List<Entry> l = new List<Entry>();
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(Scope(), new ObjectQuery("SELECT InstanceName, Enable FROM MSPower_DeviceEnable")))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        string inst = Convert.ToString(mo["InstanceName"], CultureInfo.InvariantCulture);
                        if (inst == null || !filter(inst)) continue;
                        Entry e = new Entry();
                        e.Instance = inst;
                        e.AllowTurnOff = mo["Enable"] != null && (bool)mo["Enable"];
                        l.Add(e);
                    }
                }
            }
            catch (Exception ex) { Logger.Warn("No se pudo leer MSPower_DeviceEnable: {0}", ex.Message); }
            return l;
        }

        /// <summary>Devuelve null si se aplico, o el error.</summary>
        public static string SetAllowTurnOff(string instance, bool allow)
        {
            try
            {
                using (ManagementObjectSearcher s = new ManagementObjectSearcher(Scope(), new ObjectQuery("SELECT * FROM MSPower_DeviceEnable")))
                {
                    foreach (ManagementObject mo in s.Get())
                    {
                        if (string.Equals(Convert.ToString(mo["InstanceName"], CultureInfo.InvariantCulture), instance, StringComparison.OrdinalIgnoreCase))
                        {
                            mo["Enable"] = allow;
                            mo.Put();
                            return null;
                        }
                    }
                }
                return NotFound;
            }
            catch (Exception ex) { return ex.Message; }
        }

        /// <summary>Concentradores USB y dispositivos HID (mouse, teclado, headset).</summary>
        public static bool IsInputPath(string instance)
        {
            return instance.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) ||
                   instance.StartsWith("HID\\", StringComparison.OrdinalIgnoreCase);
        }
    }
}
