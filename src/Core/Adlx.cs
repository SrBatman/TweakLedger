using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;

namespace TweakLedger.Core
{
    /// <summary>Una función del driver AMD (Anti-Lag, Chill...) tal como la describe el propio driver.</summary>
    public sealed class AmdFeature
    {
        public string Key = "";
        /// <summary>El driver respondió a la pregunta, aunque sea "no la admito".</summary>
        public bool Queried;
        public bool Supported;
        public bool Enabled;
        /// <summary>Código ADLX del paso que falló, o 0.</summary>
        public int Code;
    }

    /// <summary>
    /// Lo que el driver AMD dice de la gráfica con la que se juega. Se pasa como texto entre el proceso auxiliar,
    /// que es el único que carga la librería del driver, y la ventana.
    /// </summary>
    public sealed class AmdState
    {
        /// <summary>null si se pudo leer; si no, el motivo.</summary>
        public string Error;
        public string AdlxVersion = "";
        public string GpuName = "";
        /// <summary>1 integrada, 2 dedicada, 0 desconocido.</summary>
        public int GpuType;
        /// <summary>Esperar sincronización vertical: 0 siempre desactivada, 1 desactivada salvo que la aplicación la pida, 2 activada salvo que la aplicación diga lo contrario, 3 siempre activada; -1 desconocido.</summary>
        public int VsyncMode = -1;
        public List<AmdFeature> Features = new List<AmdFeature>();
        /// <summary>Resultado de cada cambio pedido: "ok", "igual", "no-admitido", "no-permitido", "no-quedo" o "fallo:N".</summary>
        public Dictionary<string, string> Results = new Dictionary<string, string>();

        public AmdFeature Get(string key)
        {
            foreach (AmdFeature f in Features) if (f.Key == key) return f;
            return null;
        }

        private static string OneLine(string s) { return (s ?? "").Replace('\r', ' ').Replace('\n', ' '); }

        /// <summary>Un motivo con su código. La frase va aparte, que es lo que se traduce.</summary>
        public static string Coded(string what, object code)
        {
            return Lang.F("{0} (error {1})", what, Convert.ToString(code, CultureInfo.InvariantCulture));
        }

        /// <summary>El motivo que escribió el proceso auxiliar llega ya compuesto: se vuelve a separar en frase y código.</summary>
        private static string Decoded(string error)
        {
            const string mark = " (error ";
            int p = error.LastIndexOf(mark, StringComparison.Ordinal);
            if (p <= 0 || error[error.Length - 1] != ')') return error;
            return Coded(error.Substring(0, p), error.Substring(p + mark.Length, error.Length - p - mark.Length - 1));
        }

        public string Serialize()
        {
            StringBuilder sb = new StringBuilder();
            if (Error != null) sb.AppendLine("error=" + OneLine(Error));
            sb.AppendLine("adlx=" + OneLine(AdlxVersion));
            sb.AppendLine("gpu=" + OneLine(GpuName));
            sb.AppendLine("gputype=" + GpuType.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine("vsync=" + VsyncMode.ToString(CultureInfo.InvariantCulture));
            foreach (AmdFeature f in Features)
                sb.AppendLine("f." + f.Key + "=" + (f.Queried ? "1" : "0") + "," + (f.Supported ? "1" : "0") + "," + (f.Enabled ? "1" : "0") + "," + f.Code.ToString(CultureInfo.InvariantCulture));
            foreach (KeyValuePair<string, string> r in Results) sb.AppendLine("r." + r.Key + "=" + OneLine(r.Value));
            return sb.ToString();
        }

        public static AmdState Parse(string text)
        {
            AmdState s = new AmdState();
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                if (k == "error") s.Error = Decoded(v);
                else if (k == "adlx") s.AdlxVersion = v;
                else if (k == "gpu") s.GpuName = v;
                else if (k == "gputype") int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out s.GpuType);
                else if (k == "vsync") { if (!int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out s.VsyncMode)) s.VsyncMode = -1; }
                else if (k.StartsWith("f.", StringComparison.Ordinal))
                {
                    string[] p = v.Split(',');
                    if (p.Length != 4) continue;
                    AmdFeature f = new AmdFeature();
                    f.Key = k.Substring(2);
                    f.Queried = p[0] == "1"; f.Supported = p[1] == "1"; f.Enabled = p[2] == "1";
                    int.TryParse(p[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out f.Code);
                    s.Features.Add(f);
                }
                else if (k.StartsWith("r.", StringComparison.Ordinal)) s.Results[k.Substring(2)] = v;
            }
            return s;
        }
    }

    /// <summary>Cómo se llega a una función en ADLX y dónde está su interruptor.</summary>
    public sealed class AdlxFeatureDef
    {
        public readonly string Key, Label;
        /// <summary>Ranura del método Get... en IADLX3DSettingsServices (o en IADLX3DSettingsServices1).</summary>
        public readonly int Getter;
        /// <summary>El método Get... recibe la gráfica como primer argumento.</summary>
        public readonly bool PerGpu;
        /// <summary>El método Get... solo existe en IADLX3DSettingsServices1 (ADLX 1.3 o posterior).</summary>
        public readonly bool Services1;
        /// <summary>Ranura de SetEnabled en la interfaz de la función: no es la misma en todas.</summary>
        public readonly int SetEnabled;
        /// <summary>TweakLedger puede cambiarla. Las demás solo se leen para el informe.</summary>
        public readonly bool Writable;

        public AdlxFeatureDef(string key, string label, int getter, bool perGpu, bool services1, int setEnabled, bool writable)
        {
            Key = key; Label = label; Getter = getter; PerGpu = perGpu; Services1 = services1; SetEnabled = setEnabled; Writable = writable;
        }
    }

    /// <summary>
    /// ADLX (AMD Device Library eXtra) es la librería oficial con la que AMD Software lee y cambia los ajustes del driver.
    /// AMD la instala con el driver (amdadlx64.dll) y la publica como interfaces C++; aquí se usa su forma en C: cada objeto
    /// es un puntero a una tabla de funciones. Las posiciones de esta clase salen de las estructuras ...Vtbl de las cabeceras
    /// del SDK (github.com/GPUOpen-LibrariesAndSDKs/ADLX, SDK/Include) y AMD garantiza que no cambian: las funciones nuevas
    /// llegan como interfaces nuevas. No se ha podido probar contra un driver real.
    /// </summary>
    public static class Adlx
    {
        // ---- IADLXInterface (ADLXDefines.h): base de todo menos de IADLXSystem ----
        public const int Release = 1;
        public const int QueryInterface = 2;

        // ---- IADLXSystem (ISystem.h): único, sin Acquire ni Release ----
        public const int SystemGetGpus = 1;
        public const int SystemGet3DSettings = 7;

        // ---- IADLXGPUList (ISystem.h) ----
        public const int ListSize = 3;
        public const int ListAtGpu = 11;

        // ---- IADLXGPU (ISystem.h) ----
        public const int GpuVendorId = 3;
        public const int GpuType = 5;
        public const int GpuName = 7;

        // ---- IADLX3DSettingsServices (I3DSettings.h) ----
        public const int GetAntiLag = 3;
        public const int GetChill = 4;
        public const int GetBoost = 5;
        public const int GetEnhancedSync = 7;
        public const int GetWaitForVerticalRefresh = 8;
        public const int GetFrameRateTargetControl = 9;
        public const int GetRadeonSuperResolution = 14;
        // ---- IADLX3DSettingsServices1 (I3DSettings1.h, ADLX 1.3) ----
        public const int GetFluidMotionFrames = 17;
        public const string Services1Id = "IADLX3DSettingsServices1";

        // ---- comunes a todas las funciones ----
        public const int IsSupported = 3;
        public const int IsEnabled = 4;
        // ---- IADLX3DWaitForVerticalRefresh ----
        public const int VsyncGetMode = 5;

        // ---- ADLX_RESULT (ADLXDefines.h) ----
        public const int Ok = 0;
        public const int AlreadyEnabled = 1;
        public const int AlreadyInitialized = 2;
        public const int BadVersion = 5;
        public const int UnknownInterface = 6;

        /// <summary>Versión del SDK que se pide al iniciar: (mayor &lt;&lt; 48) | (menor &lt;&lt; 32) | (revisión &lt;&lt; 16) | compilación.</summary>
        public const ulong Version13 = (1UL << 48) | (3UL << 32) | 85UL;            // 1.3.0.85: la primera con Fluid Motion Frames
        public const ulong Version10 = (1UL << 48) | (5UL << 16) | 30UL;            // 1.0.5.30: la primera publicada

        /// <summary>Funciones que TweakLedger conoce. SetEnabled está en la ranura 5 en las sencillas, 7 en Boost y FRTC y 8 en Chill.</summary>
        public static readonly AdlxFeatureDef[] Features =
        {
            new AdlxFeatureDef("antilag", "Radeon Anti-Lag", GetAntiLag, true, false, 5, true),
            new AdlxFeatureDef("chill", "Radeon Chill", GetChill, true, false, 8, true),
            new AdlxFeatureDef("esync", "Radeon Enhanced Sync", GetEnhancedSync, true, false, 5, true),
            new AdlxFeatureDef("frtc", "Límite de FPS del driver (FRTC)", GetFrameRateTargetControl, true, false, 7, true),
            new AdlxFeatureDef("afmf", "AMD Fluid Motion Frames", GetFluidMotionFrames, false, true, 5, true),
            new AdlxFeatureDef("boost", "Radeon Boost", GetBoost, true, false, 7, false),
            new AdlxFeatureDef("rsr", "Radeon Super Resolution", GetRadeonSuperResolution, false, false, 5, false)
        };

        public static AdlxFeatureDef Find(string key)
        {
            foreach (AdlxFeatureDef d in Features) if (d.Key == key) return d;
            return null;
        }

        public static bool Succeeded(int rc) { return rc == Ok || rc == AlreadyEnabled || rc == AlreadyInitialized; }

        // Todos los métodos reciben el objeto como primer argumento. adlx_bool ocupa un byte.
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int DRelease(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int DQueryInterface(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string interfaceId, out IntPtr obj);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int DGetObj(IntPtr self, out IntPtr obj);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int DGetObjForGpu(IntPtr self, IntPtr gpu, out IntPtr obj);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate uint DListSize(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int DListAt(IntPtr self, uint index, out IntPtr item);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int DGetBool(IntPtr self, out byte value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int DSetBool(IntPtr self, byte value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int DGetInt(IntPtr self, out int value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int DGetText(IntPtr self, out IntPtr text);
    }

    /// <summary>
    /// Cliente de ADLX sobre el puntero IADLXSystem. Solo se ejecuta en el proceso auxiliar o contra el doble de pruebas:
    /// llamar a una ranura equivocada es una infracción de acceso que .NET no puede atrapar en la ventana principal.
    /// </summary>
    public sealed class AdlxClient
    {
        private readonly IntPtr system;

        public AdlxClient(IntPtr system) { this.system = system; }

        private static T Slot<T>(IntPtr obj, int slot) where T : class
        {
            IntPtr table = Marshal.ReadIntPtr(obj);
            IntPtr fn = Marshal.ReadIntPtr(table, slot * IntPtr.Size);
            if (fn == IntPtr.Zero) throw new InvalidOperationException("la tabla del driver no tiene la función " + slot.ToString(CultureInfo.InvariantCulture));
            return (T)(object)Marshal.GetDelegateForFunctionPointer(fn, typeof(T));
        }

        private static void Release(IntPtr obj)
        {
            if (obj != IntPtr.Zero) Slot<Adlx.DRelease>(obj, Adlx.Release)(obj);
        }

        private static string Text(IntPtr obj, int slot)
        {
            IntPtr p;
            int rc = Slot<Adlx.DGetText>(obj, slot)(obj, out p);
            if (rc != Adlx.Ok || p == IntPtr.Zero) return "";
            return Marshal.PtrToStringAnsi(p) ?? "";     // la cadena es del driver: se copia antes de liberar el objeto
        }

        /// <summary>
        /// Elige la gráfica AMD con la que se juega: la dedicada; la integrada solo si se permite (equipos sin otra gráfica).
        /// Devuelve su puntero, que hay que liberar, o Zero con el motivo en st.Error.
        /// </summary>
        private IntPtr FindGpu(bool allowIntegrated, AmdState st)
        {
            IntPtr list = IntPtr.Zero, chosen = IntPtr.Zero;
            try
            {
                int rc = Slot<Adlx.DGetObj>(system, Adlx.SystemGetGpus)(system, out list);
                if (rc != Adlx.Ok || list == IntPtr.Zero) { st.Error = AmdState.Coded("el driver no devolvió la lista de gráficas", rc); return IntPtr.Zero; }
                uint n = Slot<Adlx.DListSize>(list, Adlx.ListSize)(list);
                if (n > 16) { st.Error = "el driver devolvió una lista de gráficas imposible"; return IntPtr.Zero; }
                int chosenType = 0;
                for (uint i = 0; i < n; i++)
                {
                    IntPtr gpu;
                    rc = Slot<Adlx.DListAt>(list, Adlx.ListAtGpu)(list, i, out gpu);
                    if (rc != Adlx.Ok || gpu == IntPtr.Zero) continue;
                    bool keep = false;
                    try
                    {
                        string vendor = Text(gpu, Adlx.GpuVendorId);
                        if (vendor.IndexOf("1002", StringComparison.OrdinalIgnoreCase) < 0) continue;
                        int type;
                        if (Slot<Adlx.DGetInt>(gpu, Adlx.GpuType)(gpu, out type) != Adlx.Ok) type = 0;
                        bool dedicated = type == 2;
                        if (!dedicated && !allowIntegrated) continue;
                        // la dedicada gana a la integrada; entre iguales, la primera
                        if (chosen != IntPtr.Zero && !(dedicated && chosenType != 2)) continue;
                        Release(chosen);
                        chosen = gpu;
                        chosenType = type;
                        keep = true;
                        st.GpuName = Text(gpu, Adlx.GpuName);
                        st.GpuType = type;
                    }
                    finally { if (!keep) Release(gpu); }
                }
                if (chosen == IntPtr.Zero)
                    st.Error = allowIntegrated ? "el driver no encontró ninguna gráfica AMD" : "el driver no encontró una gráfica AMD dedicada";
                return chosen;
            }
            finally { Release(list); }
        }

        /// <summary>Objeto de una función (hay que liberarlo) o Zero si este driver no la tiene; rc recibe el código del driver.</summary>
        private static IntPtr FeatureObject(IntPtr services, IntPtr gpu, AdlxFeatureDef def, out int rc)
        {
            IntPtr owner = services, extended = IntPtr.Zero, obj = IntPtr.Zero;
            try
            {
                if (def.Services1)
                {
                    rc = Slot<Adlx.DQueryInterface>(services, Adlx.QueryInterface)(services, Adlx.Services1Id, out extended);
                    if (rc != Adlx.Ok || extended == IntPtr.Zero) return IntPtr.Zero;
                    owner = extended;
                }
                rc = def.PerGpu ? Slot<Adlx.DGetObjForGpu>(owner, def.Getter)(owner, gpu, out obj)
                                : Slot<Adlx.DGetObj>(owner, def.Getter)(owner, out obj);
                if (rc == Adlx.Ok) return obj;
                Release(obj);
                return IntPtr.Zero;
            }
            finally { Release(extended); }
        }

        private static AmdFeature ReadFeature(IntPtr services, IntPtr gpu, AdlxFeatureDef def)
        {
            AmdFeature f = new AmdFeature();
            f.Key = def.Key;
            int rc;
            IntPtr obj = FeatureObject(services, gpu, def, out rc);
            if (obj == IntPtr.Zero) { f.Code = rc; return f; }
            try
            {
                byte b;
                rc = Slot<Adlx.DGetBool>(obj, Adlx.IsSupported)(obj, out b);
                if (rc != Adlx.Ok) { f.Code = rc; return f; }
                f.Queried = true;
                f.Supported = b != 0;
                if (!f.Supported) return f;
                rc = Slot<Adlx.DGetBool>(obj, Adlx.IsEnabled)(obj, out b);
                if (rc != Adlx.Ok) { f.Code = rc; f.Queried = false; f.Supported = false; return f; }
                f.Enabled = b != 0;
                return f;
            }
            finally { Release(obj); }
        }

        /// <summary>Cambia una función y comprueba, leyéndola de vuelta, que quedó como se pidió.</summary>
        private static string Change(IntPtr services, IntPtr gpu, AdlxFeatureDef def, bool desired)
        {
            if (def == null || !def.Writable) return "no-permitido";
            int rc;
            IntPtr obj = FeatureObject(services, gpu, def, out rc);
            if (obj == IntPtr.Zero) return "no-admitido";
            try
            {
                byte b;
                rc = Slot<Adlx.DGetBool>(obj, Adlx.IsSupported)(obj, out b);
                if (rc != Adlx.Ok) return "fallo:" + rc.ToString(CultureInfo.InvariantCulture);
                if (b == 0) return "no-admitido";
                rc = Slot<Adlx.DGetBool>(obj, Adlx.IsEnabled)(obj, out b);
                if (rc != Adlx.Ok) return "fallo:" + rc.ToString(CultureInfo.InvariantCulture);
                if ((b != 0) == desired) return "igual";
                rc = Slot<Adlx.DSetBool>(obj, def.SetEnabled)(obj, desired ? (byte)1 : (byte)0);
                if (!Adlx.Succeeded(rc)) return "fallo:" + rc.ToString(CultureInfo.InvariantCulture);
                rc = Slot<Adlx.DGetBool>(obj, Adlx.IsEnabled)(obj, out b);
                if (rc != Adlx.Ok) return "fallo:" + rc.ToString(CultureInfo.InvariantCulture);
                return (b != 0) == desired ? "ok" : "no-quedo";
            }
            finally { Release(obj); }
        }

        private static int ReadVsync(IntPtr services, IntPtr gpu)
        {
            IntPtr obj;
            if (Slot<Adlx.DGetObjForGpu>(services, Adlx.GetWaitForVerticalRefresh)(services, gpu, out obj) != Adlx.Ok || obj == IntPtr.Zero) return -1;
            try
            {
                byte b;
                if (Slot<Adlx.DGetBool>(obj, Adlx.IsSupported)(obj, out b) != Adlx.Ok || b == 0) return -1;
                int mode;
                if (Slot<Adlx.DGetInt>(obj, Adlx.VsyncGetMode)(obj, out mode) != Adlx.Ok) return -1;
                return (mode >= 0 && mode <= 3) ? mode : -1;
            }
            finally { Release(obj); }
        }

        /// <summary>Aplica los cambios pedidos (puede ser null) y devuelve el estado de todas las funciones después de aplicarlos.</summary>
        public AmdState Run(bool allowIntegrated, List<KeyValuePair<string, bool>> changes)
        {
            AmdState st = new AmdState();
            IntPtr gpu = IntPtr.Zero, services = IntPtr.Zero;
            try
            {
                gpu = FindGpu(allowIntegrated, st);
                if (gpu == IntPtr.Zero) return st;
                int rc = Slot<Adlx.DGetObj>(system, Adlx.SystemGet3DSettings)(system, out services);
                if (rc != Adlx.Ok || services == IntPtr.Zero)
                {
                    st.Error = AmdState.Coded("el driver no ofrece los ajustes 3D", rc);
                    return st;
                }
                if (changes != null)
                    foreach (KeyValuePair<string, bool> c in changes) st.Results[c.Key] = Change(services, gpu, Adlx.Find(c.Key), c.Value);
                foreach (AdlxFeatureDef def in Adlx.Features) st.Features.Add(ReadFeature(services, gpu, def));
                st.VsyncMode = ReadVsync(services, gpu);
                return st;
            }
            finally
            {
                Release(services);
                Release(gpu);
            }
        }
    }

    /// <summary>Carga amdadlx64.dll, inicia ADLX y ejecuta el cliente. Solo se llama desde el proceso auxiliar.</summary>
    public static class AdlxLoader
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryEx(string fileName, IntPtr file, uint flags);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true, SetLastError = true, BestFitMapping = false)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);

        [DllImport("kernel32.dll")]
        private static extern uint SetErrorMode(uint mode);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DInitialize(ulong version, out IntPtr system);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DQueryFullVersion(out ulong version);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DTerminate();

        /// <summary>
        /// Solo para pruebas: con este archivo, el proceso auxiliar no toca ningún driver. Usa el driver simulado y guarda su estado en
        /// él, para que la autoprueba recorra el camino completo (ajuste, proceso auxiliar, diario y reversión) en un equipo sin gráfica
        /// AMD. El proceso auxiliar lo recibe en su orden, y no en una variable de entorno, que podría poner cualquier programa.
        /// </summary>
        internal static string Simulation;

        private static AmdState RunSimulated(string file, bool allowIntegrated, List<KeyValuePair<string, bool>> changes)
        {
            using (AdlxFake fake = new AdlxFake("1002|2|Radeon simulada"))
            {
                if (File.Exists(file))
                {
                    foreach (string raw in File.ReadAllLines(file))
                    {
                        int eq = raw.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = raw.Substring(0, eq).Trim();
                        if (fake.Enabled.ContainsKey(k)) fake.Enabled[k] = raw.Substring(eq + 1).Trim() == "1";
                    }
                }
                AmdState st = new AdlxClient(fake.SystemPtr).Run(allowIntegrated, changes);
                st.AdlxVersion = "simulado";
                StringBuilder sb = new StringBuilder();
                foreach (KeyValuePair<string, bool> kv in fake.Enabled) sb.AppendLine(kv.Key + "=" + (kv.Value ? "1" : "0"));
                File.WriteAllText(file, sb.ToString());
                return st;
            }
        }

        /// <summary>AMD instala la librería con el driver, en System32. Se carga por su ruta completa, nunca por nombre.</summary>
        public static string DllPath { get { return Path.Combine(Environment.SystemDirectory, "amdadlx64.dll"); } }

        public static bool Present
        {
            get
            {
                if (Simulation != null) return true;
                try { return File.Exists(DllPath); } catch { return false; }
            }
        }

        public static string VersionText(ulong v)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}.{3}", v >> 48, (v >> 32) & 0xFFFF, (v >> 16) & 0xFFFF, v & 0xFFFF);
        }

        public static AmdState Run(bool allowIntegrated, List<KeyValuePair<string, bool>> changes)
        {
            if (Simulation != null) return RunSimulated(Simulation, allowIntegrated, changes);

            AmdState st = new AmdState();
            if (!Present) { st.Error = "el driver no incluye la librería ADLX"; return st; }
            SetErrorMode(0x0001 | 0x0002);      // sin cuadros de error del sistema si la librería falla
            IntPtr lib = LoadLibraryEx(DllPath, IntPtr.Zero, 0);
            if (lib == IntPtr.Zero) { st.Error = AmdState.Coded("no se pudo cargar la librería ADLX", Marshal.GetLastWin32Error()); return st; }
            IntPtr pInit = GetProcAddress(lib, "ADLXInitialize");
            IntPtr pTerminate = GetProcAddress(lib, "ADLXTerminate");
            IntPtr pVersion = GetProcAddress(lib, "ADLXQueryFullVersion");
            if (pInit == IntPtr.Zero || pTerminate == IntPtr.Zero) { st.Error = "la librería ADLX no tiene las funciones esperadas"; return st; }

            string version = "";
            if (pVersion != IntPtr.Zero)
            {
                ulong v;
                DQueryFullVersion query = (DQueryFullVersion)Marshal.GetDelegateForFunctionPointer(pVersion, typeof(DQueryFullVersion));
                if (query(out v) == Adlx.Ok) version = VersionText(v);
            }
            DInitialize initialize = (DInitialize)Marshal.GetDelegateForFunctionPointer(pInit, typeof(DInitialize));
            DTerminate terminate = (DTerminate)Marshal.GetDelegateForFunctionPointer(pTerminate, typeof(DTerminate));

            IntPtr system;
            int rc = initialize(Adlx.Version13, out system);
            if (rc == Adlx.BadVersion) rc = initialize(Adlx.Version10, out system);
            if (!Adlx.Succeeded(rc) || system == IntPtr.Zero)
            {
                st.Error = AmdState.Coded("ADLX no se pudo iniciar", rc);
                st.AdlxVersion = version;
                return st;
            }
            try { st = new AdlxClient(system).Run(allowIntegrated, changes); }
            finally { terminate(); }    // todos los objetos ya están liberados: liberar uno después de esto sería un fallo
            st.AdlxVersion = version;
            return st;
        }
    }

    /// <summary>
    /// Proceso auxiliar: TweakLedger.exe --amd-helper archivo read|set discrete|any [clave=0|1 ...] [--simulado archivo].
    /// Hace una sola cosa con el driver AMD, escribe el resultado en el archivo y termina. Si la librería del driver
    /// fallara, se cae este proceso y no la ventana.
    /// </summary>
    public static class AmdHelper
    {
        /// <summary>Lo que precede al archivo del driver simulado (ver AdlxLoader.Simulation). Va al final.</summary>
        internal const string SimulationArg = "--simulado";

        [HandleProcessCorruptedStateExceptions, SecurityCritical]
        public static int Execute(string[] args)
        {
            string outFile = args.Length > 1 ? args[1] : null;
            AmdState st;
            try
            {
                bool set = args.Length > 2 && args[2] == "set";
                bool any = args.Length > 3 && args[3] == "any";
                int end = Array.IndexOf(args, SimulationArg);
                if (end < 0) end = args.Length;
                else if (end + 1 < args.Length) AdlxLoader.Simulation = args[end + 1];
                List<KeyValuePair<string, bool>> changes = null;
                if (set)
                {
                    changes = new List<KeyValuePair<string, bool>>();
                    for (int i = 4; i < end; i++)
                    {
                        int eq = args[i].IndexOf('=');
                        if (eq <= 0) continue;
                        changes.Add(new KeyValuePair<string, bool>(args[i].Substring(0, eq), args[i].Substring(eq + 1) == "1"));
                    }
                }
                st = AdlxLoader.Run(any, changes);
            }
            catch (Exception ex)
            {
                st = new AmdState();
                st.Error = AmdState.Coded("la librería del driver AMD falló", ex.GetType().Name);
            }
            try
            {
                if (outFile != null) File.WriteAllText(outFile, st.Serialize(), new UTF8Encoding(false));
                return 0;
            }
            catch { return 4; }
        }
    }
}
