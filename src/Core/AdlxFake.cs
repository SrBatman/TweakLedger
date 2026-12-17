using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace TweakLedger.Core
{
    /// <summary>
    /// Doble de pruebas de ADLX para la autoprueba. Construye en memoria nativa objetos con las mismas tablas de funciones
    /// que describen las cabeceras de AMD, implementadas con delegados, para ejecutar contra ellos el cliente real en un
    /// equipo sin gráfica AMD. El orden de cada tabla está escrito aquí por nombre, tal como aparece en la cabecera, de
    /// forma independiente de los números de ranura que usa el cliente: si un número estuviera mal, el cliente leería otra
    /// función y la prueba fallaría. No sustituye a probar con un driver real.
    /// </summary>
    public sealed class AdlxFake : IDisposable
    {
        // ---- Orden literal de las estructuras ...Vtbl del SDK de ADLX ----
        private static readonly string[] SystemOrder =          // ISystem.h, IADLXSystemVtbl
        {
            "GetHybridGraphicsType", "GetGPUs", "QueryInterface", "GetDisplaysServices", "GetDesktopsServices", "GetGPUsChangedHandling",
            "EnableLog", "Get3DSettingsServices", "GetGPUTuningServices", "GetPerformanceMonitoringServices", "TotalSystemRAM", "GetI2C"
        };
        private static readonly string[] GpuListOrder =         // ISystem.h, IADLXGPUListVtbl
        {
            "Acquire", "Release", "QueryInterface", "Size", "Empty", "Begin", "End", "At", "Clear", "Remove_Back", "Add_Back", "At_GPUList", "Add_Back_GPUList"
        };
        private static readonly string[] GpuOrder =             // ISystem.h, IADLXGPUVtbl
        {
            "Acquire", "Release", "QueryInterface", "VendorId", "ASICFamilyType", "Type", "IsExternal", "Name", "DriverPath", "PNPString", "HasDesktops",
            "TotalVRAM", "VRAMType", "BIOSInfo", "DeviceId", "RevisionId", "SubSystemId", "SubSystemVendorId", "UniqueId"
        };
        private static readonly string[] ServicesOrder =        // I3DSettings.h, IADLX3DSettingsServicesVtbl
        {
            "Acquire", "Release", "QueryInterface", "GetAntiLag", "GetChill", "GetBoost", "GetImageSharpening", "GetEnhancedSync", "GetWaitForVerticalRefresh",
            "GetFrameRateTargetControl", "GetAntiAliasing", "GetMorphologicalAntiAliasing", "GetAnisotropicFiltering", "GetTessellation",
            "GetRadeonSuperResolution", "GetResetShaderCache", "Get3DSettingsChangedHandling"
        };
        private static readonly string[] Services1Extra = { "GetAMDFluidMotionFrames" };   // I3DSettings1.h, IADLX3DSettingsServices1Vtbl
        private static readonly string[] SimpleOrder = { "Acquire", "Release", "QueryInterface", "IsSupported", "IsEnabled", "SetEnabled" };   // AntiLag, EnhancedSync, AMDFluidMotionFrames
        private static readonly string[] ChillOrder = { "Acquire", "Release", "QueryInterface", "IsSupported", "IsEnabled", "GetFPSRange", "GetMinFPS", "GetMaxFPS", "SetEnabled", "SetMinFPS", "SetMaxFPS" };
        private static readonly string[] BoostOrder = { "Acquire", "Release", "QueryInterface", "IsSupported", "IsEnabled", "GetResolutionRange", "GetResolution", "SetEnabled", "SetResolution" };
        private static readonly string[] FrtcOrder = { "Acquire", "Release", "QueryInterface", "IsSupported", "IsEnabled", "GetFPSRange", "GetFPS", "SetEnabled", "SetFPS" };
        private static readonly string[] RsrOrder = { "Acquire", "Release", "QueryInterface", "IsSupported", "IsEnabled", "SetEnabled", "GetSharpnessRange", "GetSharpness", "SetSharpness" };
        private static readonly string[] VsyncOrder = { "Acquire", "Release", "QueryInterface", "IsSupported", "IsEnabled", "GetMode", "SetMode" };

        private readonly List<Delegate> keep = new List<Delegate>();     // el recolector no debe llevarse los delegados en uso
        private readonly List<IntPtr> blocks = new List<IntPtr>();

        /// <summary>Puntero IADLXSystem que se le pasa al cliente.</summary>
        public IntPtr SystemPtr;
        public readonly Dictionary<string, bool> Supported = new Dictionary<string, bool>();
        public readonly Dictionary<string, bool> Enabled = new Dictionary<string, bool>();
        /// <summary>Funciones cuyo SetEnabled responde "correcto" pero no cambia nada.</summary>
        public readonly HashSet<string> Stuck = new HashSet<string>();
        /// <summary>Código que devuelve SetEnabled para una función (por defecto 0).</summary>
        public readonly Dictionary<string, int> SetCode = new Dictionary<string, int>();
        public int VsyncMode = 1;
        public bool HasServices1 = true;
        /// <summary>Objetos entregados y todavía sin liberar. Debe terminar en 0.</summary>
        public int Live;
        /// <summary>Llamadas a una ranura que el doble no implementa. Debe quedar en 0.</summary>
        public int Misses;
        /// <summary>Llamadas a SetEnabled recibidas, en orden ("chill=0").</summary>
        public readonly List<string> Writes = new List<string>();
        /// <summary>Gráfica que recibió el último método Get... por gráfica.</summary>
        public IntPtr LastGpu;
        public readonly List<IntPtr> Gpus = new List<IntPtr>();

        private IntPtr services, services1, gpuList;
        private readonly Dictionary<string, IntPtr> features = new Dictionary<string, IntPtr>();
        private IntPtr vsync;

        public AdlxFake(params string[] gpus)
        {
            foreach (string k in new[] { "antilag", "chill", "boost", "esync", "frtc", "rsr", "afmf" }) { Supported[k] = true; Enabled[k] = false; }

            // gráficas: "vendedor|tipo|nombre"
            foreach (string spec in gpus)
            {
                string[] p = spec.Split('|');
                IntPtr vendor = Ansi(p[0]), name = Ansi(p[2]);
                int type = int.Parse(p[1]);
                Dictionary<string, Delegate> m = new Dictionary<string, Delegate>();
                m["Release"] = new Adlx.DRelease(self => { Live--; return 0; });
                m["VendorId"] = new Adlx.DGetText((IntPtr self, out IntPtr text) => { text = vendor; return 0; });
                m["Name"] = new Adlx.DGetText((IntPtr self, out IntPtr text) => { text = name; return 0; });
                m["Type"] = new Adlx.DGetInt((IntPtr self, out int value) => { value = type; return 0; });
                Gpus.Add(Build(GpuOrder, m));
            }

            {
                Dictionary<string, Delegate> m = new Dictionary<string, Delegate>();
                m["Release"] = new Adlx.DRelease(self => { Live--; return 0; });
                m["Size"] = new Adlx.DListSize(self => (uint)Gpus.Count);
                m["At_GPUList"] = new Adlx.DListAt((IntPtr self, uint index, out IntPtr item) =>
                {
                    if (index >= Gpus.Count) { item = IntPtr.Zero; return 4; }
                    item = Gpus[(int)index]; Live++; return 0;
                });
                gpuList = Build(GpuListOrder, m);
            }

            features["antilag"] = Feature("antilag", SimpleOrder);
            features["esync"] = Feature("esync", SimpleOrder);
            features["afmf"] = Feature("afmf", SimpleOrder);
            features["chill"] = Feature("chill", ChillOrder);
            features["boost"] = Feature("boost", BoostOrder);
            features["frtc"] = Feature("frtc", FrtcOrder);
            features["rsr"] = Feature("rsr", RsrOrder);
            {
                Dictionary<string, Delegate> m = new Dictionary<string, Delegate>();
                m["Release"] = new Adlx.DRelease(self => { Live--; return 0; });
                m["IsSupported"] = new Adlx.DGetBool((IntPtr self, out byte value) => { value = 1; return 0; });
                m["GetMode"] = new Adlx.DGetInt((IntPtr self, out int value) => { value = VsyncMode; return 0; });
                vsync = Build(VsyncOrder, m);
            }

            services = Build(ServicesOrder, ServiceMethods(false));
            string[] order1 = new string[ServicesOrder.Length + Services1Extra.Length];
            ServicesOrder.CopyTo(order1, 0);
            Services1Extra.CopyTo(order1, ServicesOrder.Length);
            services1 = Build(order1, ServiceMethods(true));

            {
                Dictionary<string, Delegate> m = new Dictionary<string, Delegate>();
                m["GetGPUs"] = new Adlx.DGetObj((IntPtr self, out IntPtr obj) => { obj = gpuList; Live++; return 0; });
                m["Get3DSettingsServices"] = new Adlx.DGetObj((IntPtr self, out IntPtr obj) => { obj = services; Live++; return 0; });
                SystemPtr = Build(SystemOrder, m);
            }
        }

        private Dictionary<string, Delegate> ServiceMethods(bool extended)
        {
            Dictionary<string, Delegate> m = new Dictionary<string, Delegate>();
            m["Release"] = new Adlx.DRelease(self => { Live--; return 0; });
            m["QueryInterface"] = new Adlx.DQueryInterface((IntPtr self, string id, out IntPtr obj) =>
            {
                if (id == "IADLX3DSettingsServices1" && HasServices1) { obj = services1; Live++; return 0; }
                obj = IntPtr.Zero;
                return 6;   // ADLX_UNKNOWN_INTERFACE
            });
            m["GetAntiLag"] = ForGpu("antilag");
            m["GetChill"] = ForGpu("chill");
            m["GetBoost"] = ForGpu("boost");
            m["GetEnhancedSync"] = ForGpu("esync");
            m["GetFrameRateTargetControl"] = ForGpu("frtc");
            m["GetWaitForVerticalRefresh"] = new Adlx.DGetObjForGpu((IntPtr self, IntPtr gpu, out IntPtr obj) => { LastGpu = gpu; obj = vsync; Live++; return 0; });
            m["GetRadeonSuperResolution"] = new Adlx.DGetObj((IntPtr self, out IntPtr obj) => { obj = features["rsr"]; Live++; return 0; });
            if (extended) m["GetAMDFluidMotionFrames"] = new Adlx.DGetObj((IntPtr self, out IntPtr obj) => { obj = features["afmf"]; Live++; return 0; });
            return m;
        }

        private Delegate ForGpu(string key)
        {
            return new Adlx.DGetObjForGpu((IntPtr self, IntPtr gpu, out IntPtr obj) => { LastGpu = gpu; obj = features[key]; Live++; return 0; });
        }

        private IntPtr Feature(string key, string[] order)
        {
            Dictionary<string, Delegate> m = new Dictionary<string, Delegate>();
            m["Release"] = new Adlx.DRelease(self => { Live--; return 0; });
            m["IsSupported"] = new Adlx.DGetBool((IntPtr self, out byte value) => { value = Supported[key] ? (byte)1 : (byte)0; return 0; });
            m["IsEnabled"] = new Adlx.DGetBool((IntPtr self, out byte value) => { value = Enabled[key] ? (byte)1 : (byte)0; return 0; });
            m["SetEnabled"] = new Adlx.DSetBool((self, value) =>
            {
                Writes.Add(key + "=" + value);
                int code;
                if (SetCode.TryGetValue(key, out code) && code != 0) return code;
                if (Stuck.Contains(key)) return 0;
                Enabled[key] = value != 0;
                // exclusiones que documenta AMD: Anti-Lag apaga Chill; Chill apaga Anti-Lag y Boost
                if (value != 0 && key == "antilag") Enabled["chill"] = false;
                if (value != 0 && key == "chill") { Enabled["antilag"] = false; Enabled["boost"] = false; }
                return 0;
            });
            return Build(order, m);
        }

        private IntPtr Ansi(string s)
        {
            IntPtr p = Marshal.StringToHGlobalAnsi(s);
            blocks.Add(p);
            return p;
        }

        /// <summary>Crea un objeto: un puntero a una tabla con una función por nombre de la lista; las no implementadas cuentan como fallo.</summary>
        private IntPtr Build(string[] order, Dictionary<string, Delegate> methods)
        {
            foreach (string name in methods.Keys)
                if (Array.IndexOf(order, name) < 0) throw new InvalidOperationException("el método " + name + " no está en la tabla");
            IntPtr table = Marshal.AllocHGlobal(order.Length * IntPtr.Size);
            blocks.Add(table);
            Adlx.DRelease missing = self => { Misses++; return 3; };    // ADLX_FAIL
            keep.Add(missing);
            for (int i = 0; i < order.Length; i++)
            {
                Delegate d;
                if (!methods.TryGetValue(order[i], out d)) d = missing;
                keep.Add(d);
                Marshal.WriteIntPtr(table, i * IntPtr.Size, Marshal.GetFunctionPointerForDelegate(d));
            }
            IntPtr obj = Marshal.AllocHGlobal(IntPtr.Size);
            blocks.Add(obj);
            Marshal.WriteIntPtr(obj, table);
            return obj;
        }

        public void Dispose()
        {
            foreach (IntPtr p in blocks) Marshal.FreeHGlobal(p);
            blocks.Clear();
            keep.Clear();
        }
    }
}
