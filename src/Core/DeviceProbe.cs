using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace TweakLedger.Core
{
    // Lecturas de hardware de SOLO LECTURA para la página Equipo. Ninguna necesita permisos de administrador ni instala
    // nada: son las mismas consultas que hacen el Administrador de dispositivos y el Administrador de tareas.

    /// <summary>Un rango de memoria que Windows asignó a un dispositivo.</summary>
    public struct MemRange
    {
        public ulong Start, End;
        public bool Prefetchable;
        public ulong Size { get { return End >= Start ? End - Start + 1 : 0; } }
    }

    /// <summary>Recursos de memoria de un dispositivo PCI (lo que el Administrador de dispositivos enseña en "Recursos").</summary>
    public static class DeviceMemory
    {
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern int CM_Locate_DevNodeW(out uint devInst, string deviceId, uint flags);
        [DllImport("cfgmgr32.dll")]
        private static extern int CM_Get_First_Log_Conf(out IntPtr logConf, uint devInst, uint flags);
        [DllImport("cfgmgr32.dll")]
        private static extern int CM_Get_Next_Res_Des(out IntPtr resDes, IntPtr from, uint forResource, out uint resourceId, uint flags);
        [DllImport("cfgmgr32.dll")]
        private static extern int CM_Get_Res_Des_Data_Size(out uint size, IntPtr resDes, uint flags);
        [DllImport("cfgmgr32.dll")]
        private static extern int CM_Get_Res_Des_Data(IntPtr resDes, IntPtr buffer, uint bufferLen, uint flags);
        [DllImport("cfgmgr32.dll")]
        private static extern int CM_Free_Res_Des_Handle(IntPtr resDes);
        [DllImport("cfgmgr32.dll")]
        private static extern int CM_Free_Log_Conf_Handle(IntPtr logConf);

        private const uint AllocLogConf = 2, ResTypeMem = 1, ResTypeMemLarge = 7;

        /// <summary>Rangos de memoria que el dispositivo tiene asignados ahora mismo, o null si Windows no los entrega.</summary>
        public static List<MemRange> Ranges(string pnpDeviceId)
        {
            if (string.IsNullOrEmpty(pnpDeviceId) || IntPtr.Size != 8) return null;    // en un proceso de 32 bits estas funciones no responden
            try
            {
                uint dev;
                if (CM_Locate_DevNodeW(out dev, pnpDeviceId, 0) != 0) return null;
                IntPtr conf;
                if (CM_Get_First_Log_Conf(out conf, dev, AllocLogConf) != 0) return null;
                List<MemRange> l = new List<MemRange>();
                try
                {
                    IntPtr cur = conf;
                    bool first = true, ended = false;
                    for (int guard = 0; guard < 128; guard++)
                    {
                        IntPtr next;
                        uint type;
                        int cr = CM_Get_Next_Res_Des(out next, cur, 0, out type, 0);
                        if (!first) CM_Free_Res_Des_Handle(cur);
                        first = false;
                        if (cr != 0) { ended = true; break; }
                        cur = next;
                        if (type != ResTypeMem && type != ResTypeMemLarge) continue;
                        uint size;
                        if (CM_Get_Res_Des_Data_Size(out size, cur, 0) != 0 || size < 32) continue;
                        IntPtr buf = Marshal.AllocHGlobal((int)size);
                        try
                        {
                            if (CM_Get_Res_Des_Data(cur, buf, size, 0) != 0) continue;
                            // MEM_DES y MEM_LARGE_DES: Count, Type, Alloc_Base (8), Alloc_End (16), Flags (24)
                            MemRange r = new MemRange();
                            r.Start = unchecked((ulong)Marshal.ReadInt64(buf, 8));
                            r.End = unchecked((ulong)Marshal.ReadInt64(buf, 16));
                            r.Prefetchable = (Marshal.ReadInt32(buf, 24) & 0x4) != 0;
                            if (r.End > r.Start) l.Add(r);
                        }
                        finally { Marshal.FreeHGlobal(buf); }
                    }
                    if (!ended && !first) CM_Free_Res_Des_Handle(cur);
                }
                finally { CM_Free_Log_Conf_Handle(conf); }
                return l;
            }
            catch (Exception ex)
            {
                Logger.Warn("Recursos de {0}: {1}", pnpDeviceId, ex.Message);
                return null;
            }
        }

        /// <summary>Tamaño en MB del mayor rango de memoria, o 0 si no hay ninguno.</summary>
        public static long LargestMb(List<MemRange> ranges)
        {
            ulong max = 0;
            if (ranges != null) foreach (MemRange r in ranges) if (r.Size > max) max = r.Size;
            return (long)(max / (1024UL * 1024UL));
        }
    }

    /// <summary>Temperatura y ventilador de una tarjeta gráfica, tal como los publica su driver a Windows.</summary>
    public sealed class GpuThermal
    {
        public string Name = "";
        public double Celsius;
        public int FanRpm, MaxFanRpm;
        /// <summary>Temperatura a la que el driver dice que la gráfica empieza a frenarse, y la máxima antes de dañarse (0 = no lo dice).</summary>
        public double WarnC, MaxC;
    }

    /// <summary>
    /// Sensores de la gráfica por la vía de Windows (la del Administrador de tareas): no depende del fabricante ni de
    /// ninguna utilidad. Los drivers antiguos (anteriores a WDDM 2.4) y muchas gráficas integradas no publican temperatura.
    /// </summary>
    public static class GpuSensors
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct EnumAdapters2 { public uint NumAdapters; public IntPtr Adapters; }
        [StructLayout(LayoutKind.Sequential)]
        private struct QueryAdapterInfo { public uint Adapter; public int Type; public IntPtr Data; public uint Size; }
        [StructLayout(LayoutKind.Sequential)]
        private struct CloseAdapter { public uint Adapter; }

        [DllImport("gdi32.dll")]
        private static extern int D3DKMTEnumAdapters2(ref EnumAdapters2 arg);
        [DllImport("gdi32.dll")]
        private static extern int D3DKMTQueryAdapterInfo(ref QueryAdapterInfo arg);
        [DllImport("gdi32.dll")]
        private static extern int D3DKMTCloseAdapter(ref CloseAdapter arg);

        private const int AdapterItem = 20;                 // sizeof(D3DKMT_ADAPTERINFO)
        private const int TypeRegistryInfo = 8, TypeAdapterType = 15, TypePerfData = 62, TypePerfCaps = 63;
        private const int Scratch = 2080;                    // D3DKMT_ADAPTERREGISTRYINFO: cuatro cadenas de 260 caracteres

        private static int Query(uint adapter, int type, IntPtr buf, int size)
        {
            for (int k = 0; k < size; k += 4) Marshal.WriteInt32(buf, k, 0);
            QueryAdapterInfo q = new QueryAdapterInfo();
            q.Adapter = adapter;
            q.Type = type;
            q.Data = buf;
            q.Size = (uint)size;
            return D3DKMTQueryAdapterInfo(ref q);
        }

        /// <summary>Una entrada por cada tarjeta gráfica que publica su temperatura. Lista vacía si ninguna lo hace.</summary>
        public static List<GpuThermal> Read()
        {
            List<GpuThermal> l = new List<GpuThermal>();
            try
            {
                EnumAdapters2 e = new EnumAdapters2();
                if (D3DKMTEnumAdapters2(ref e) != 0 || e.NumAdapters == 0 || e.NumAdapters > 64) return l;
                e.Adapters = Marshal.AllocHGlobal((int)e.NumAdapters * AdapterItem);
                IntPtr buf = Marshal.AllocHGlobal(Scratch);
                try
                {
                    if (D3DKMTEnumAdapters2(ref e) != 0) return l;
                    for (int i = 0; i < e.NumAdapters; i++)
                    {
                        uint h = unchecked((uint)Marshal.ReadInt32(e.Adapters, i * AdapterItem));
                        try
                        {
                            // Tipo: el bit 2 marca un adaptador por software (el "Basic Render Driver" de Windows).
                            if (Query(h, TypeAdapterType, buf, 4) == 0 && (Marshal.ReadInt32(buf, 0) & 0x4) != 0) continue;
                            // D3DKMT_ADAPTER_PERFDATA: FanRPM (48), Power (52), Temperature en décimas de grado (56)
                            if (Query(h, TypePerfData, buf, 64) != 0) continue;
                            int deci = Marshal.ReadInt32(buf, 56), fan = Marshal.ReadInt32(buf, 48);
                            if (deci <= 0 || deci > 1500) continue;
                            GpuThermal t = new GpuThermal();
                            t.Celsius = deci / 10.0;
                            t.FanRpm = fan < 0 || fan > 20000 ? 0 : fan;
                            // D3DKMT_ADAPTER_PERFDATACAPS: MaxFanRPM (24), TemperatureMax (28), TemperatureWarning (32)
                            if (Query(h, TypePerfCaps, buf, 40) == 0)
                            {
                                int maxFan = Marshal.ReadInt32(buf, 24), max = Marshal.ReadInt32(buf, 28), warn = Marshal.ReadInt32(buf, 32);
                                if (maxFan > 0 && maxFan <= 20000) t.MaxFanRpm = maxFan;
                                if (max > 300 && max <= 1500) t.MaxC = max / 10.0;
                                if (warn > 300 && warn <= 1500) t.WarnC = warn / 10.0;
                            }
                            if (Query(h, TypeRegistryInfo, buf, Scratch) == 0) t.Name = (Marshal.PtrToStringUni(buf) ?? "").Trim();
                            l.Add(t);
                        }
                        finally
                        {
                            CloseAdapter c = new CloseAdapter();
                            c.Adapter = h;
                            D3DKMTCloseAdapter(ref c);
                        }
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(buf);
                    Marshal.FreeHGlobal(e.Adapters);
                }
            }
            catch (Exception ex) { Logger.Warn("Sensores de la gráfica: {0}", ex.Message); }
            return l;
        }
    }

    /// <summary>Lo que un disco cuenta de su propia salud (registro de salud NVMe o atributos SMART).</summary>
    public sealed class DiskHealth
    {
        /// <summary>Se leyó el registro de salud NVMe / los atributos SMART.</summary>
        public bool Nvme, Smart;

        // NVMe
        public int CriticalWarning;
        public int SparePct = -1, SpareThresholdPct = -1, UsedPct = -1;
        public long MediaErrors = -1;
        public double WrittenTB = -1;
        /// <summary>Minutos de su vida que ha pasado por encima de su temperatura de aviso.</summary>
        public long OverTempMinutes;

        // SMART (SATA)
        public bool PredictFailure;
        public long Reallocated = -1, Pending = -1, Uncorrectable = -1, CrcErrors = -1;
        /// <summary>Vida restante según el propio SSD (1 a 100), o -1 si no lo indica.</summary>
        public int LifeLeftPct = -1;

        // comunes
        public int TempC = -1;
        public long PowerOnHours = -1;
    }

    public static class DiskProbe
    {
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int returned, IntPtr overlapped);

        private const uint IoctlStorageQueryProperty = 0x002D1400, IoctlStoragePredictFailure = 0x002D1100;

        private static long Low(byte[] b, int at)
        {
            ulong v = BitConverter.ToUInt64(b, at);
            return v > long.MaxValue ? long.MaxValue : (long)v;
        }

        /// <summary>Interpreta el registro de salud de un SSD NVMe (página de registro 02h, 512 bytes).</summary>
        public static DiskHealth ParseNvme(byte[] log, int at)
        {
            DiskHealth h = new DiskHealth();
            if (log == null || log.Length < at + 200) return h;
            h.Nvme = true;
            h.CriticalWarning = log[at];
            int kelvin = log[at + 1] | (log[at + 2] << 8);
            if (kelvin > 200 && kelvin < 500) h.TempC = kelvin - 273;
            h.SparePct = log[at + 3];
            h.SpareThresholdPct = log[at + 4];
            h.UsedPct = log[at + 5];
            h.WrittenTB = Low(log, at + 48) * 512000.0 / 1e12;        // unidades de 1000 bloques de 512 bytes
            h.PowerOnHours = Low(log, at + 128);
            h.MediaErrors = Low(log, at + 160);
            h.OverTempMinutes = BitConverter.ToUInt32(log, at + 192);
            return h;
        }

        /// <summary>Interpreta la tabla de atributos SMART de un disco SATA (sector de 512 bytes: 30 atributos de 12 bytes).</summary>
        public static void ParseSmart(byte[] data, int at, DiskHealth h)
        {
            if (data == null || data.Length < at + 362) return;
            h.Smart = true;
            int life = -1, lifeRank = int.MaxValue;
            int[] lifeIds = { 231, 233, 177, 202, 169 };              // vida restante del SSD: cada fabricante usa uno
            for (int i = 0; i < 30; i++)
            {
                int o = at + 2 + i * 12;
                int id = data[o];
                if (id == 0) continue;
                int value = data[o + 3];
                long raw = 0;
                for (int k = 5; k >= 0; k--) raw = (raw << 8) | data[o + 5 + k];
                long low32 = raw & 0xFFFFFFFFL;
                switch (id)
                {
                    case 5: h.Reallocated = low32; break;
                    case 9: h.PowerOnHours = low32; break;
                    case 197: h.Pending = low32; break;
                    case 198: h.Uncorrectable = low32; break;
                    case 199: h.CrcErrors = low32; break;
                    case 194:
                        if ((raw & 0xFF) > 0 && (raw & 0xFF) < 120) h.TempC = (int)(raw & 0xFF);
                        break;
                    case 190:
                        if (h.TempC < 0 && (raw & 0xFF) > 0 && (raw & 0xFF) < 120) h.TempC = (int)(raw & 0xFF);
                        break;
                }
                int rank = Array.IndexOf(lifeIds, id);
                if (rank >= 0 && rank < lifeRank && value >= 1 && value <= 100)
                {
                    lifeRank = rank;
                    life = value;
                }
            }
            h.LifeLeftPct = life;
        }

        /// <summary>
        /// Pregunta al disco por su salud. Abre el disco sin pedir acceso de lectura ni de escritura (solo para consultarlo),
        /// así que no puede cambiar nada en él. Devuelve null si el disco no responde a ninguna de las dos consultas.
        /// </summary>
        public static DiskHealth Read(int diskNumber)
        {
            try
            {
                string sep = Path.DirectorySeparatorChar.ToString();
                string path = sep + sep + "." + sep + "PhysicalDrive" + diskNumber;
                using (SafeFileHandle h = CreateFileW(path, 0, 3 /* compartir lectura y escritura */, IntPtr.Zero, 3 /* OPEN_EXISTING */, 0, IntPtr.Zero))
                {
                    if (h.IsInvalid) return null;
                    int returned;

                    // NVMe: STORAGE_PROPERTY_QUERY + STORAGE_PROTOCOL_SPECIFIC_DATA pidiendo la página de salud.
                    const int head = 8, spec = 40, logSize = 512;
                    byte[] q = new byte[head + spec + logSize];
                    BitConverter.GetBytes(50).CopyTo(q, 0);           // StorageDeviceProtocolSpecificProperty
                    BitConverter.GetBytes(0).CopyTo(q, 4);            // PropertyStandardQuery
                    BitConverter.GetBytes(3).CopyTo(q, 8);            // ProtocolTypeNvme
                    BitConverter.GetBytes(2).CopyTo(q, 12);           // NVMeDataTypeLogPage
                    BitConverter.GetBytes(2).CopyTo(q, 16);           // página 02h: SMART / Health Information
                    BitConverter.GetBytes(spec).CopyTo(q, 24);        // ProtocolDataOffset
                    BitConverter.GetBytes(logSize).CopyTo(q, 28);     // ProtocolDataLength
                    if (DeviceIoControl(h, IoctlStorageQueryProperty, q, q.Length, q, q.Length, out returned, IntPtr.Zero) && returned >= head + spec + 200)
                    {
                        int offset = head + BitConverter.ToInt32(q, head + 16);
                        if (offset >= head && offset + 200 <= q.Length) return ParseNvme(q, offset);
                    }

                    // SATA: IOCTL_STORAGE_PREDICT_FAILURE devuelve el aviso de fallo y la tabla de atributos SMART.
                    byte[] p = new byte[4 + 512];
                    if (DeviceIoControl(h, IoctlStoragePredictFailure, null, 0, p, p.Length, out returned, IntPtr.Zero) && returned >= 4)
                    {
                        DiskHealth d = new DiskHealth();
                        d.PredictFailure = BitConverter.ToInt32(p, 0) != 0;
                        if (returned >= 4 + 362) ParseSmart(p, 4, d);
                        else d.Smart = true;
                        return d;
                    }
                }
            }
            catch (Exception ex) { Logger.Warn("Salud del disco {0}: {1}", diskNumber, ex.Message); }
            return null;
        }
    }

    public static class Firmware
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetFirmwareType(out uint type);

        /// <summary>true = Windows arrancó en modo UEFI, false = en modo BIOS heredado, null = no se pudo saber.</summary>
        public static bool? IsUefi()
        {
            try
            {
                uint t;
                if (!GetFirmwareType(out t)) return null;
                return t == 2 ? true : (t == 1 ? (bool?)false : null);
            }
            catch { return null; }
        }

        /// <summary>Argumentos de shutdown.exe para reiniciar y abrir la configuración del firmware pasados unos segundos.</summary>
        public static string RestartArgs(int seconds)
        {
            return "/r /fw /t " + Math.Max(0, seconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Pide a Windows que reinicie y abra la configuración de la BIOS (UEFI) en vez de arrancar. No cambia ningún ajuste: es lo
        /// mismo que mantener pulsada la tecla de la BIOS al encender. Solo funciona con arranque UEFI y permisos de administrador.
        /// Devuelve false, con lo que respondió Windows, si no se pudo programar el reinicio.
        /// </summary>
        public static bool RestartToSetup(int seconds, out string error)
        {
            error = null;
            string exe = Shell.Sys("shutdown.exe"), args = RestartArgs(seconds);
            ShellResult r = Shell.Run(exe, args, 20000);
            // Algunos equipos rechazan la primera petición con el error 203 aunque lo admitan: Windows la acepta a la segunda.
            if (!r.Ok && r.Combined.Contains("203")) r = Shell.Run(exe, args, 20000);
            if (r.Ok) return true;
            error = r.Combined.Trim();
            if (error.Length == 0) error = "código " + r.ExitCode.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return false;
        }
    }
}
