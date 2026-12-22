using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    /// <summary>Un ajuste del perfil global del driver NVIDIA (los mismos del Panel de control de NVIDIA) que TweakLedger sabe leer.</summary>
    public sealed class NvSetting
    {
        public uint Id;
        /// <summary>Nombre del ajuste en el Panel de control de NVIDIA (en inglés, como lo llama el driver).</summary>
        public string Name;
        /// <summary>true si NVIDIA lo publica en NvApiDriverSettings.h; false si solo se conoce por herramientas de la comunidad.</summary>
        public bool Documented;
        /// <summary>true si el valor es un número dentro de un rango (el driver solo enumera los extremos); false si es una lista cerrada.</summary>
        public bool Range;

        public NvSetting(uint id, string name, bool documented, bool range) { Id = id; Name = name; Documented = documented; Range = range; }
    }

    /// <summary>Ajustes gráficos que dependen del fabricante de la tarjeta y de la versión de su driver.</summary>
    public static class GpuSettings
    {
        // ---- NVIDIA: identificadores y valores de NvApiDriverSettings.h (github.com/NVIDIA/nvapi) ----
        public const uint NvPowerMode = 0x1057EB71;            // Power management mode
        public const uint NvPowerPreferMax = 1;
        public const uint NvTextureQuality = 0x00CE2691;       // Texture filtering - Quality
        public const uint NvTextureHighPerformance = 0x14;
        public const uint NvShaderCacheSize = 0x00AC8497;      // Shader disk cache maximum size (MB)
        public const uint NvShaderCacheUnlimited = 0xFFFFFFFF;
        public const uint NvShaderCache = 0x00198FFF;          // Shader Cache
        public const uint NvPrerenderLimit = 0x007BA09E;       // Maximum pre-rendered frames (0 = lo decide el juego)
        public const uint NvPreferredRefresh = 0x0064B541;     // Preferred refresh rate
        public const uint NvRefreshHighest = 1;
        public const uint NvVsync = 0x00A879CF;                // Vertical Sync
        public const uint NvFrameLimiter = 0x10835002;         // Frame Rate Limiter
        public const uint NvGsyncMode = 0x1194F158;            // Enable G-SYNC globally
        public const uint NvThreadedOptimization = 0x20C1221E; // Threaded optimization
        public const uint NvAnisoSampleOpt = 0x00E73211;       // Texture filtering - Anisotropic sample optimization
        public const uint NvTrilinearOpt = 0x002ECAF2;         // Texture filtering - Trilinear optimization
        public const uint NvNegativeLodBias = 0x0019BB68;      // Texture filtering - Negative LOD bias
        public const uint NvPresentMethod = 0x20D690F8;        // Vulkan/OpenGL present method

        // ---- NVIDIA: sin documentar (nombres y valores de NVIDIA Profile Inspector) ----
        public const uint NvLowLatencyCpl = 0x0005F543;        // Low Latency Mode que muestra el panel: 0 = Off, 1 = On, 2 = Ultra
        public const uint NvUltraLowLatency = 0x10835000;      // Ruta "Ultra" del driver: 0 = no, 1 = sí

        /// <summary>Driver que estrenó el Modo de latencia baja (Game Ready 436.02, agosto de 2019), solo en DirectX 9 y 11.</summary>
        public const double NvLowLatencySince = 436.02;
        /// <summary>Desde este driver el Modo de latencia baja también actúa en DirectX 12 (notas de la versión 551.23, enero de 2024).</summary>
        public const double NvLowLatencyDx12Since = 551.23;
        /// <summary>Driver que añadió el tamaño de la caché de sombreadores (496.13, octubre de 2021).</summary>
        public const double NvShaderCacheSizeSince = 496.13;
        /// <summary>16 GB en MB: el tope por defecto de NVIDIA desde la serie 590 (antes 4, 8 y 12 GB).</summary>
        public const uint NvShaderCache16Gb = 0x4000;

        /// <summary>Ajustes de NVIDIA que TweakLedger lee. El informe de gráficos los lista todos.</summary>
        public static readonly NvSetting[] NvSettings =
        {
            new NvSetting(NvPowerMode, "Power management mode", true, false),
            new NvSetting(NvTextureQuality, "Texture filtering - Quality", true, false),
            new NvSetting(NvAnisoSampleOpt, "Texture filtering - Anisotropic sample optimization", true, false),
            new NvSetting(NvTrilinearOpt, "Texture filtering - Trilinear optimization", true, false),
            new NvSetting(NvNegativeLodBias, "Texture filtering - Negative LOD bias", true, false),
            new NvSetting(NvShaderCache, "Shader Cache", true, false),
            new NvSetting(NvShaderCacheSize, "Shader disk cache maximum size", true, true),
            new NvSetting(NvPrerenderLimit, "Maximum pre-rendered frames", true, true),
            new NvSetting(NvLowLatencyCpl, "Low Latency Mode", false, false),
            new NvSetting(NvUltraLowLatency, "Ultra Low Latency", false, false),
            new NvSetting(NvPreferredRefresh, "Preferred refresh rate", true, false),
            new NvSetting(NvVsync, "Vertical Sync", true, false),
            new NvSetting(NvFrameLimiter, "Frame Rate Limiter", true, true),
            new NvSetting(NvGsyncMode, "Enable G-SYNC globally", true, false),
            new NvSetting(NvThreadedOptimization, "Threaded optimization", true, false),
            new NvSetting(NvPresentMethod, "Vulkan/OpenGL present method", true, false)
        };

        public static NvSetting NvFind(uint id)
        {
            foreach (NvSetting s in NvSettings) if (s.Id == id) return s;
            return null;
        }

        private static string Ver(double v) { return v.ToString("0.00", CultureInfo.InvariantCulture); }

        /// <summary>
        /// Decide si un valor se puede escribir en el driver NVIDIA instalado. Usa dos fuentes: la versión del driver frente a la
        /// versión que estrenó el ajuste, y lo que el propio driver responde (si tiene el ajuste en su tabla y qué valores admite).
        /// </summary>
        /// <returns>null si se puede; si no, el motivo en una frase.</returns>
        public static string NvWhyNot(HardwareInfo hw, double minDriver, params uint[] idValue)
        {
            GpuInfo g = hw != null ? hw.Find(GpuInfo.Nvidia) : null;
            if (g == null) return "el equipo no tiene una gráfica NVIDIA";
            if (!NvApi.DriverPresent) return "el driver de NVIDIA no está instalado";
            double v = g.NvVersion;
            if (minDriver > 0 && v > 0 && v < minDriver)
                return Lang.F("tu driver NVIDIA es el {0} y este ajuste existe desde el {1}: actualiza el driver", Ver(v), Ver(minDriver));
            for (int i = 0; i + 1 < idValue.Length; i += 2)
            {
                NvSetting s = NvFind(idValue[i]);
                if (s == null || !s.Documented) continue;   // un ajuste sin documentar no aparece en la tabla del driver: manda la versión
                NvApi.SettingInfo info = NvApi.Describe(s.Id);
                if (!info.Queried) continue;                // el driver no permite preguntar: no se puede saber más
                string drv = v > 0 ? Lang.F("tu driver NVIDIA ({0})", Ver(v)) : "tu driver NVIDIA";
                if (!info.Known) return Lang.F("{0} no tiene el ajuste '{1}': actualiza el driver", drv, s.Name);
                if (info.Values.Count == 0) continue;
                uint want = idValue[i + 1];
                bool ok;
                if (s.Range)
                {
                    uint lo = uint.MaxValue, hi = 0;
                    foreach (uint x in info.Values) { if (x < lo) lo = x; if (x > hi) hi = x; }
                    ok = want >= lo && want <= hi;
                }
                else ok = info.Values.Contains(want);
                if (!ok) return Lang.F("{0} no admite ese valor en '{1}'", drv, s.Name);
            }
            return null;
        }

        private static string Hex(uint v) { return "0x" + v.ToString("X", CultureInfo.InvariantCulture); }

        /// <summary>
        /// Informe de solo lectura: las gráficas del equipo, sus drivers y lo que cada driver dice de los ajustes que TweakLedger
        /// maneja. Es lo que se pide adjuntar en un informe de compatibilidad.
        /// </summary>
        public static string Report(HardwareInfo hw)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Lang.Say("TweakLedger {0} - informe de gráficos (solo lectura)", AppInfo.Version));
            sb.AppendLine(Lang.Say(hw.IsLaptop ? "Windows {0} {1} (build {2}), portátil" : "Windows {0} {1} (build {2}), sobremesa",
                hw.Windows11 ? "11" : "10", hw.DisplayVersion, hw.OsBuild.ToString(CultureInfo.InvariantCulture)));
            sb.AppendLine();
            foreach (GpuInfo g in hw.Gpus)
            {
                sb.AppendLine(Lang.Say("Gráfica: {0}", g.Name));
                sb.AppendLine("  " + Lang.Say(g.Integrated ? "Fabricante: {0} (integrada)" : "Fabricante: {0} (dedicada)", g.Vendor));
                sb.AppendLine("  " + (g.DriverDate.HasValue ? Lang.Say("Driver: {0} ({1}) del {2}", g.DriverVersion, g.DriverRaw, g.DriverDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                                                            : Lang.Say("Driver: {0} ({1})", g.DriverVersion, g.DriverRaw)));
                sb.AppendLine("  " + Lang.Say("Clave del adaptador: {0}", g.ClassKey ?? "no encontrada"));
            }
            if (hw.Gpus.Count == 0) sb.AppendLine(Lang.T("No se detectó ninguna tarjeta gráfica."));
            sb.AppendLine();
            ReportNvidia(sb, hw);
            ReportAmd(sb, hw);
            return sb.ToString();
        }

        private static void ReportAmd(StringBuilder sb, HardwareInfo hw)
        {
            GpuInfo g = hw.Find(GpuInfo.Amd);
            if (g == null) return;
            sb.AppendLine(Lang.T("AMD: identificación del driver (registro, solo lectura)"));
            if (g.ClassKey == null) sb.AppendLine("  " + Lang.T("No se encontró la clave del adaptador."));
            else
            {
                foreach (string name in new[] { "RadeonSoftwareVersion", "RadeonSoftwareEdition", "ReleaseVersion", "DriverVersion", "DriverDate", "ProviderName" })
                    sb.AppendLine("  " + name.PadRight(22) + "= " + (Reg.GetString("HKLM", g.ClassKey, name) ?? Lang.T("(no existe)")));
            }
            sb.AppendLine();
            sb.AppendLine(Lang.T("AMD: funciones del driver (ADLX)"));
            sb.AppendLine("  " + Lang.Say("Librería: {0}", AdlxLoader.Present ? AdlxLoader.DllPath : "no instalada (llega con Adrenalin 23.2.1 o posterior)"));
            if (!AdlxLoader.Present) { sb.AppendLine(); return; }
            Amd.Invalidate();
            AmdState s = Amd.ReadScope("any");
            sb.AppendLine("  " + Lang.Say("Versión de ADLX: {0}", s.AdlxVersion.Length > 0 ? s.AdlxVersion : "desconocida"));
            if (s.Error != null) { sb.AppendLine("  " + Lang.Say("No se pudo consultar: {0}", s.Error)); sb.AppendLine(); return; }
            sb.AppendLine("  " + Lang.Say(s.GpuType == 2 ? "Gráfica: {0} (dedicada)" : (s.GpuType == 1 ? "Gráfica: {0} (integrada)" : "Gráfica: {0}"), s.GpuName));
            foreach (AmdFeature f in s.Features)
            {
                string state = !f.Queried ? Lang.F("no se pudo consultar (código {0})", f.Code.ToString(CultureInfo.InvariantCulture))
                             : (!f.Supported ? "no admitida" : (f.Enabled ? "activada" : "desactivada"));
                sb.AppendLine("  " + Fmt.Pad(Lang.T(Amd.Label(f.Key)), 35) + Lang.T(state));
            }
            string[] vsync = { "siempre desactivada", "desactivada, a menos que la aplicación lo especifique", "activada, a menos que la aplicación lo especifique", "siempre activada" };
            sb.AppendLine("  " + Fmt.Pad(Lang.T("Esperar la sincronización vertical"), 35) + Lang.T(s.VsyncMode >= 0 && s.VsyncMode < vsync.Length ? vsync[s.VsyncMode] : "desconocido"));
            sb.AppendLine();
        }

        private static void ReportNvidia(StringBuilder sb, HardwareInfo hw)
        {
            if (!hw.HasNvidia) return;
            sb.AppendLine(Lang.T("NVIDIA: perfil global del driver"));
            if (!NvApi.DriverPresent) { sb.AppendLine("  " + Lang.T("No se encontró nvapi64.dll: el driver no está instalado del todo.")); sb.AppendLine(); return; }
            foreach (NvSetting s in NvSettings)
            {
                uint? v; bool user;
                string err = NvApi.GetGlobalDword(s.Id, out v, out user);
                NvApi.SettingInfo info = NvApi.Describe(s.Id);
                sb.AppendLine("  " + Hex(s.Id).PadRight(11) + s.Name + (s.Documented ? "" : Lang.T(" [sin documentar]")));
                sb.AppendLine("      " + Lang.Say("valor: {0}", err != null ? Lang.F("error ({0})", err) : !v.HasValue ? "sin valor en el perfil"
                    : Lang.F(user ? "{0} (puesto por el usuario)" : "{0} (predefinido)", Hex(v.Value))));
                string known = !info.Queried ? "no se pudo consultar" : !info.Known ? "no lo tiene en su tabla"
                    : info.Default.HasValue ? Lang.F("lo conoce como \"{0}\", por defecto {1}", info.Name, Hex(info.Default.Value)) : Lang.F("lo conoce como \"{0}\"", info.Name);
                List<string> vals = new List<string>();
                if (info.Queried && info.Known) foreach (uint x in info.Values) vals.Add(Hex(x));
                sb.AppendLine("      " + Lang.Say("driver: {0}", known) + (vals.Count > 0 ? Lang.Say(s.Range ? ", rango: {0}" : ", valores: {0}", string.Join(" ", vals.ToArray())) : ""));
            }
            sb.AppendLine();
        }
    }
}
