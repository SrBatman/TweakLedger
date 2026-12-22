using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace TweakLedger.Core
{
    /// <summary>
    /// Acceso minimo a NVIDIA DRS (los mismos ajustes del Panel de control de NVIDIA).
    /// IDs y estructura verificados contra github.com/NVIDIA/nvapi (nvapi_interface.h,
    /// nvapi.h, NvApiDriverSettings.h). Se escribe en el perfil global actual.
    /// </summary>
    public static class NvApi
    {
        // ---- Ajustes (NvApiDriverSettings.h) ----
        public const uint PREFERRED_PSTATE_ID = 0x1057EB71;          // Modo de control de energia
        public const uint PREFERRED_PSTATE_PREFER_MAX = 1;            // Maximo rendimiento
        public const uint QUALITY_ENHANCEMENTS_ID = 0x00CE2691;       // Filtrado de texturas - calidad
        public const uint QUALITY_ENHANCEMENTS_HIGHPERFORMANCE = 0x14;
        public const uint PS_SHADERDISKCACHE_MAX_SIZE_ID = 0x00AC8497; // Tamano de cache de sombreadores (MB)
        public const uint SHADERCACHE_UNLIMITED = 0xFFFFFFFF;
        public const uint PS_SHADERDISKCACHE_ID = 0x00198FFF;         // Cache de sombreadores on/off
        public const uint VSYNCMODE_ID = 0x00A879CF;

        // ---- Funciones (nvapi_interface.h) ----
        private const uint ID_Initialize = 0x0150E828;
        private const uint ID_CreateSession = 0x0694D52E;
        private const uint ID_DestroySession = 0xDAD9CFF8;
        private const uint ID_LoadSettings = 0x375DBD6B;
        private const uint ID_SaveSettings = 0xFCBC7E14;
        private const uint ID_GetCurrentGlobalProfile = 0x617BFF9F;
        private const uint ID_GetSetting = 0x73BF8338;
        private const uint ID_SetSetting = 0x577DD202;
        private const uint ID_RestoreProfileDefaultSetting = 0x53F0381E;
        private const uint ID_GetSettingNameFromId = 0xD61CBE6E;
        private const uint ID_EnumAvailableSettingValues = 0x2EC39F90;

        // ---- NvAPI_UnicodeString: 2048 caracteres de 16 bits ----
        private const int UnicodeStringBytes = 4096;

        // ---- NVDRS_SETTING_VALUES (pack 4): version, numSettingValues, settingType, valor por defecto (4100 bytes)
        //      y 100 valores posibles de 4100 bytes cada uno. Total 414112 bytes. ----
        private const int ValuesSize = 12 + 4100 + 100 * 4100;
        private const int ValuesVer1 = ValuesSize | 0x10000;
        private const int OffValuesCount = 4;
        private const int OffValuesType = 8;
        private const int OffValuesDefault = 12;
        private const int OffValuesFirst = 4112;
        private const int ValueStride = 4100;

        // ---- NVDRS_SETTING_V1 (pack 4, 12320 bytes) ----
        private const int SettingSize = 12320;
        private const int SettingVer1 = 0x00013020;
        private const int OffSettingId = 4100;
        private const int OffSettingType = 4104;
        private const int OffLocation = 4108;
        private const int OffIsCurrentPredefined = 4112;
        private const int OffCurrentValue = 8220;
        private const int NVAPI_OK = 0;
        private const int NVAPI_SETTING_NOT_FOUND = -160;

        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr QueryInterface(uint id);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DInitialize();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DCreateSession(out IntPtr session);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DSession(IntPtr session);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DGetProfile(IntPtr session, out IntPtr profile);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DGetSetting(IntPtr session, IntPtr profile, uint settingId, IntPtr setting);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DSetSetting(IntPtr session, IntPtr profile, IntPtr setting);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DRestoreDefault(IntPtr session, IntPtr profile, uint settingId);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DGetSettingName(uint settingId, IntPtr name);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DEnumValues(uint settingId, ref uint maxNumValues, IntPtr values);

        private static readonly object Sync = new object();
        private static bool initDone;
        private static string initError;
        private static DCreateSession createSession;
        private static DSession destroySession, loadSettings, saveSettings;
        private static DGetProfile getGlobalProfile;
        private static DGetSetting getSetting;
        private static DSetSetting setSetting;
        private static DRestoreDefault restoreDefault;

        public static bool DriverPresent
        {
            get { return File.Exists(Path.Combine(Environment.SystemDirectory, "nvapi64.dll")); }
        }

        /// <summary>Lo que contestó una función del driver, para el registro y para la página del juego.</summary>
        private static string Returned(string function, int status) { return Lang.F("{0} devolvió {1}", function, status); }

        private static T Fn<T>(uint id) where T : class
        {
            IntPtr p = QueryInterface(id);
            if (p == IntPtr.Zero) throw new InvalidOperationException(Lang.F("Función NVAPI 0x{0} no disponible en este driver", id.ToString("X8")));
            return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T));
        }

        private static string Init()
        {
            lock (Sync)
            {
                if (initDone) return initError;
                initDone = true;
                try
                {
                    if (!DriverPresent) { initError = "No se encontró el driver NVIDIA (nvapi64.dll)"; return initError; }
                    DInitialize initialize = Fn<DInitialize>(ID_Initialize);
                    createSession = Fn<DCreateSession>(ID_CreateSession);
                    destroySession = Fn<DSession>(ID_DestroySession);
                    loadSettings = Fn<DSession>(ID_LoadSettings);
                    saveSettings = Fn<DSession>(ID_SaveSettings);
                    getGlobalProfile = Fn<DGetProfile>(ID_GetCurrentGlobalProfile);
                    getSetting = Fn<DGetSetting>(ID_GetSetting);
                    setSetting = Fn<DSetSetting>(ID_SetSetting);
                    restoreDefault = Fn<DRestoreDefault>(ID_RestoreProfileDefaultSetting);
                    int st = initialize();
                    if (st != NVAPI_OK) initError = Returned("NvAPI_Initialize", st);
                }
                catch (Exception ex) { initError = ex.Message; }
                return initError;
            }
        }

        private delegate string SessionAction(IntPtr session, IntPtr profile);

        private static string WithSession(bool save, SessionAction action)
        {
            string err = Init();
            if (err != null) return err;
            lock (Sync)
            {
                IntPtr s;
                int st = createSession(out s);
                if (st != NVAPI_OK) return Returned("CreateSession", st);
                try
                {
                    st = loadSettings(s);
                    if (st != NVAPI_OK) return Returned("LoadSettings", st);
                    IntPtr p;
                    st = getGlobalProfile(s, out p);
                    if (st != NVAPI_OK) return Returned("GetCurrentGlobalProfile", st);
                    string r = action(s, p);
                    if (r != null) return r;
                    if (save)
                    {
                        st = saveSettings(s);
                        if (st != NVAPI_OK) return Returned("SaveSettings", st);
                    }
                    return null;
                }
                finally { destroySession(s); }
            }
        }

        private static IntPtr NewSetting(uint id)
        {
            IntPtr buf = Marshal.AllocHGlobal(SettingSize);
            Marshal.Copy(new byte[SettingSize], 0, buf, SettingSize);
            Marshal.WriteInt32(buf, 0, SettingVer1);
            Marshal.WriteInt32(buf, OffSettingId, unchecked((int)id));
            return buf;
        }

        /// <summary>
        /// Lee un ajuste DWORD del perfil global. userValue = true si el valor fue fijado por el usuario
        /// (no predefinido). Devuelve null en value si no hay valor.
        /// </summary>
        public static string GetGlobalDword(uint id, out uint? value, out bool userValue)
        {
            uint? v = null;
            bool user = false;
            string err = WithSession(false, delegate(IntPtr s, IntPtr p)
            {
                IntPtr buf = NewSetting(id);
                try
                {
                    int st = getSetting(s, p, id, buf);
                    if (st == NVAPI_SETTING_NOT_FOUND) return null;
                    if (st != NVAPI_OK) return Returned("GetSetting", st);
                    v = unchecked((uint)Marshal.ReadInt32(buf, OffCurrentValue));
                    int location = Marshal.ReadInt32(buf, OffLocation);
                    int predefined = Marshal.ReadInt32(buf, OffIsCurrentPredefined);
                    user = location == 0 && predefined == 0;
                    return null;
                }
                finally { Marshal.FreeHGlobal(buf); }
            });
            value = v;
            userValue = user;
            return err;
        }

        public static string SetGlobalDword(uint id, uint value)
        {
            return WithSession(true, delegate(IntPtr s, IntPtr p)
            {
                IntPtr buf = NewSetting(id);
                try
                {
                    Marshal.WriteInt32(buf, OffSettingType, 0); // NVDRS_DWORD_TYPE
                    Marshal.WriteInt32(buf, OffCurrentValue, unchecked((int)value));
                    int st = setSetting(s, p, buf);
                    return st == NVAPI_OK ? null : Returned("SetSetting", st);
                }
                finally { Marshal.FreeHGlobal(buf); }
            });
        }

        public static string RestoreGlobalDefault(uint id)
        {
            return WithSession(true, delegate(IntPtr s, IntPtr p)
            {
                int st = restoreDefault(s, p, id);
                return (st == NVAPI_OK || st == NVAPI_SETTING_NOT_FOUND) ? null : Returned("RestoreProfileDefaultSetting", st);
            });
        }

        // ------------------------------------------------------------------ perfil de un programa (un juego)
        // El driver trae un perfil para cada juego conocido (lo que el Panel de NVIDIA muestra en "Configuración de programa").
        // Aquí solo se lee y se escribe en un perfil que YA existe: nunca se crean ni se borran perfiles ni programas.

        private const uint ID_FindApplicationByName = 0xEEE566B2;
        private const uint ID_GetProfileInfo = 0x61CD6FD6;
        private const int NVAPI_INCOMPATIBLE_STRUCT_VERSION = -9;
        private const int NVAPI_PROFILE_NOT_FOUND = -163;
        private const int NVAPI_EXECUTABLE_NOT_FOUND = -166;

        // NVDRS_APPLICATION: version, isPredefined y cadenas de 4096 bytes; cada versión de la estructura añade campos al final.
        private const int AppSizeV4 = 8 + 4 * UnicodeStringBytes + 4 + UnicodeStringBytes;   // 20492
        private const int AppSizeV3 = 8 + 4 * UnicodeStringBytes + 4;                        // 16396
        private const int AppSizeV2 = 8 + 4 * UnicodeStringBytes;                            // 16392
        private const int AppSizeV1 = 8 + 3 * UnicodeStringBytes;                            // 12296
        private static readonly int[] AppVersions = { AppSizeV4 | (4 << 16), AppSizeV3 | (3 << 16), AppSizeV2 | (2 << 16), AppSizeV1 | (1 << 16) };

        // NVDRS_PROFILE_V1: version, profileName (4096 bytes), gpuSupport, isPredefined, numOfApps, numOfSettings.
        private const int ProfileSize = 4 + UnicodeStringBytes + 16;                         // 4116
        private const int ProfileVer1 = ProfileSize | 0x10000;
        private const int OffProfileName = 4;
        private const int OffProfilePredefined = 4 + UnicodeStringBytes + 4;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DFindApp(IntPtr session, IntPtr appName, out IntPtr profile, IntPtr application);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int DGetProfileInfo(IntPtr session, IntPtr profile, IntPtr info);

        private static DFindApp findApp;
        private static DGetProfileInfo getProfileInfo;
        private static bool appInit;
        private static string appInitError;

        /// <summary>Lo que el driver tiene guardado para un programa.</summary>
        public sealed class AppProfile
        {
            /// <summary>No se pudo consultar (driver ausente o función no disponible).</summary>
            public string Error;
            /// <summary>El driver tiene un perfil que incluye ese ejecutable.</summary>
            public bool Found;
            public string Name = "";
            /// <summary>El perfil viene con el driver (no lo creó el usuario).</summary>
            public bool Predefined;
            /// <summary>Ajustes pedidos que el perfil tiene definidos, con su valor vigente.</summary>
            public Dictionary<uint, uint> Values = new Dictionary<uint, uint>();
            /// <summary>De esos, los que fijó el usuario (o un programa) y no NVIDIA.</summary>
            public HashSet<uint> UserSet = new HashSet<uint>();
            /// <summary>De esos, los que no están en el perfil del programa: le llegan de la configuración global del driver.</summary>
            public HashSet<uint> Inherited = new HashSet<uint>();
        }

        private delegate string AppAction(IntPtr session, IntPtr profile, AppProfile info);

        private static string InitApp()
        {
            lock (Sync)
            {
                if (appInit) return appInitError;
                appInit = true;
                try
                {
                    findApp = Fn<DFindApp>(ID_FindApplicationByName);
                    getProfileInfo = Fn<DGetProfileInfo>(ID_GetProfileInfo);
                }
                catch (Exception ex) { appInitError = ex.Message; }
                return appInitError;
            }
        }

        private static string ReadUnicode(IntPtr buffer, int offset)
        {
            string s = Marshal.PtrToStringUni(IntPtr.Add(buffer, offset), UnicodeStringBytes / 2 - 1);
            int z = s.IndexOf('\0');
            return z >= 0 ? s.Substring(0, z) : s;
        }

        /// <summary>Abre una sesión, busca el perfil del programa y, si existe, ejecuta la acción sobre él.</summary>
        private static AppProfile WithApp(bool save, string exe, AppAction action)
        {
            AppProfile info = new AppProfile();
            string err = Init();
            if (err == null) err = InitApp();
            if (err != null) { info.Error = err; return info; }
            lock (Sync)
            {
                IntPtr s;
                int st = createSession(out s);
                if (st != NVAPI_OK) { info.Error = Returned("CreateSession", st); return info; }
                IntPtr name = IntPtr.Zero, app = IntPtr.Zero, prof = IntPtr.Zero;
                try
                {
                    st = loadSettings(s);
                    if (st != NVAPI_OK) { info.Error = Returned("LoadSettings", st); return info; }

                    name = Marshal.AllocHGlobal(UnicodeStringBytes);
                    Marshal.Copy(new byte[UnicodeStringBytes], 0, name, UnicodeStringBytes);
                    char[] chars = (exe ?? "").ToCharArray();
                    Marshal.Copy(chars, 0, name, Math.Min(chars.Length, UnicodeStringBytes / 2 - 1));

                    // La versión de la estructura depende del driver: se prueba de la más nueva a la más antigua.
                    app = Marshal.AllocHGlobal(AppSizeV4);
                    IntPtr profile = IntPtr.Zero;
                    st = NVAPI_INCOMPATIBLE_STRUCT_VERSION;
                    foreach (int version in AppVersions)
                    {
                        Marshal.Copy(new byte[AppSizeV4], 0, app, AppSizeV4);
                        Marshal.WriteInt32(app, 0, version);
                        st = findApp(s, name, out profile, app);
                        if (st != NVAPI_INCOMPATIBLE_STRUCT_VERSION) break;
                    }
                    if (st == NVAPI_EXECUTABLE_NOT_FOUND || st == NVAPI_PROFILE_NOT_FOUND) return info;   // el driver no conoce ese programa
                    if (st != NVAPI_OK) { info.Error = Returned("FindApplicationByName", st); return info; }
                    info.Found = true;

                    prof = Marshal.AllocHGlobal(ProfileSize);
                    Marshal.Copy(new byte[ProfileSize], 0, prof, ProfileSize);
                    Marshal.WriteInt32(prof, 0, ProfileVer1);
                    if (getProfileInfo(s, profile, prof) == NVAPI_OK)
                    {
                        info.Name = ReadUnicode(prof, OffProfileName);
                        info.Predefined = Marshal.ReadInt32(prof, OffProfilePredefined) != 0;
                    }

                    string r = action(s, profile, info);
                    if (r != null) { info.Error = r; return info; }
                    if (save)
                    {
                        st = saveSettings(s);
                        if (st != NVAPI_OK) info.Error = Returned("SaveSettings", st);
                    }
                    return info;
                }
                finally
                {
                    if (name != IntPtr.Zero) Marshal.FreeHGlobal(name);
                    if (app != IntPtr.Zero) Marshal.FreeHGlobal(app);
                    if (prof != IntPtr.Zero) Marshal.FreeHGlobal(prof);
                    destroySession(s);
                }
            }
        }

        /// <summary>Lee, en una sola sesión, el perfil de un programa y los ajustes pedidos que ese perfil tiene definidos. Solo lectura.</summary>
        public static AppProfile ReadApp(string exe, params uint[] ids)
        {
            return WithApp(false, exe, delegate(IntPtr s, IntPtr p, AppProfile info)
            {
                foreach (uint id in ids)
                {
                    IntPtr buf = NewSetting(id);
                    try
                    {
                        int st = getSetting(s, p, id, buf);
                        if (st == NVAPI_SETTING_NOT_FOUND) continue;       // el perfil no define ese ajuste: manda el perfil global
                        if (st != NVAPI_OK) return Returned("GetSetting", st);
                        info.Values[id] = unchecked((uint)Marshal.ReadInt32(buf, OffCurrentValue));
                        // settingLocation: 0 = este perfil; 1, 2 y 3 = perfil global, base o valores por defecto.
                        int location = Marshal.ReadInt32(buf, OffLocation);
                        if (location == 0 && Marshal.ReadInt32(buf, OffIsCurrentPredefined) == 0) info.UserSet.Add(id);
                        if (location != 0) info.Inherited.Add(id);
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
                return null;
            });
        }

        /// <summary>Escribe un ajuste en el perfil que el driver ya tiene para ese programa. Devuelve null si se guardó.</summary>
        public static string SetAppDword(string exe, uint id, uint value)
        {
            AppProfile info = WithApp(true, exe, delegate(IntPtr s, IntPtr p, AppProfile i)
            {
                IntPtr buf = NewSetting(id);
                try
                {
                    Marshal.WriteInt32(buf, OffSettingType, 0); // NVDRS_DWORD_TYPE
                    Marshal.WriteInt32(buf, OffCurrentValue, unchecked((int)value));
                    int st = setSetting(s, p, buf);
                    return st == NVAPI_OK ? null : Returned("SetSetting", st);
                }
                finally { Marshal.FreeHGlobal(buf); }
            });
            if (info.Error != null) return info.Error;
            return info.Found ? null : "el driver no tiene un perfil para " + exe;
        }

        /// <summary>Quita el valor del usuario de un ajuste del perfil de un programa: vuelve el que trae el driver (o el global).</summary>
        public static string RestoreAppDefault(string exe, uint id)
        {
            AppProfile info = WithApp(true, exe, delegate(IntPtr s, IntPtr p, AppProfile i)
            {
                int st = restoreDefault(s, p, id);
                return (st == NVAPI_OK || st == NVAPI_SETTING_NOT_FOUND) ? null : Returned("RestoreProfileDefaultSetting", st);
            });
            return info.Error;   // sin perfil no hay nada que devolver
        }

        // ------------------------------------------------------------------ lo que sabe el driver instalado

        /// <summary>Lo que el driver instalado dice de un ajuste: si lo tiene, cómo lo llama y qué valores admite.</summary>
        public sealed class SettingInfo
        {
            /// <summary>false si este driver no ofrece las funciones de consulta: entonces no se sabe nada del ajuste.</summary>
            public bool Queried;
            /// <summary>El ajuste está en la tabla del driver. Los ajustes que NVIDIA no documenta no aparecen aunque funcionen.</summary>
            public bool Known;
            public string Name = "";
            public uint? Default;
            /// <summary>Valores que el driver enumera para el ajuste. En los ajustes de rango son solo los extremos.</summary>
            public List<uint> Values = new List<uint>();
        }

        private static DGetSettingName getSettingName;
        private static DEnumValues enumValues;
        private static bool describeInit;
        private static readonly Dictionary<uint, SettingInfo> describeCache = new Dictionary<uint, SettingInfo>();

        /// <summary>
        /// Pregunta al driver por un ajuste. Es de solo lectura y no necesita sesión. Sirve para no escribir en un driver
        /// un ajuste que todavía no tiene (o que ya retiró), sin depender solo de una tabla de versiones.
        /// </summary>
        public static SettingInfo Describe(uint id)
        {
            SettingInfo info;
            lock (Sync) { if (describeCache.TryGetValue(id, out info)) return info; }
            info = DescribeNow(id);
            // Lo que sabe el driver no cambia mientras el programa está abierto: se pregunta una sola vez por ajuste.
            if (info.Queried) lock (Sync) { describeCache[id] = info; }
            return info;
        }

        private static SettingInfo DescribeNow(uint id)
        {
            SettingInfo info = new SettingInfo();
            if (Init() != null) return info;
            lock (Sync)
            {
                if (!describeInit)
                {
                    describeInit = true;
                    try
                    {
                        getSettingName = Fn<DGetSettingName>(ID_GetSettingNameFromId);
                        enumValues = Fn<DEnumValues>(ID_EnumAvailableSettingValues);
                    }
                    catch (Exception) { getSettingName = null; enumValues = null; }
                }
                if (getSettingName == null) return info;

                IntPtr name = Marshal.AllocHGlobal(UnicodeStringBytes);
                try
                {
                    Marshal.Copy(new byte[UnicodeStringBytes], 0, name, UnicodeStringBytes);
                    int st = getSettingName(id, name);
                    info.Queried = st == NVAPI_OK || st == NVAPI_SETTING_NOT_FOUND;
                    if (st != NVAPI_OK) return info;
                    info.Known = true;
                    string s = Marshal.PtrToStringUni(name, UnicodeStringBytes / 2 - 1);
                    int z = s.IndexOf('\0');
                    info.Name = z >= 0 ? s.Substring(0, z) : s;
                }
                finally { Marshal.FreeHGlobal(name); }

                if (enumValues == null) return info;
                IntPtr buf = Marshal.AllocHGlobal(ValuesSize);
                try
                {
                    Marshal.Copy(new byte[ValuesSize], 0, buf, ValuesSize);
                    Marshal.WriteInt32(buf, 0, ValuesVer1);
                    uint max = 100;
                    if (enumValues(id, ref max, buf) != NVAPI_OK) return info;
                    if (Marshal.ReadInt32(buf, OffValuesType) != 0) return info;   // solo interesan los ajustes DWORD
                    info.Default = unchecked((uint)Marshal.ReadInt32(buf, OffValuesDefault));
                    long count = Math.Min(Math.Min((long)max, 100L), unchecked((uint)Marshal.ReadInt32(buf, OffValuesCount)));
                    for (int i = 0; i < count; i++)
                        info.Values.Add(unchecked((uint)Marshal.ReadInt32(buf, OffValuesFirst + i * ValueStride)));
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            return info;
        }
    }
}
