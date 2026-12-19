using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using TweakLedger.Core;
using Microsoft.Win32;

namespace TweakLedger.Tweaks
{
    /// <summary>Datos del equipo que necesitan las optimizaciones.</summary>
    public sealed class CatalogEnv
    {
        public NicInfo Nic;
        public List<string> GpuPnpIds = new List<string>();
        public bool Nvidia;
        public long RamBytes;
        public string FortniteExe, ValorantExe;
        public int PrimaryW, PrimaryH;

        /// <summary>Carpetas y bibliotecas donde se buscan los juegos, y los juegos conocidos tal como están en este equipo.</summary>
        public GameLibrary Library = new GameLibrary();
        public List<GameInfo> Games = new List<GameInfo>();

        /// <summary>Datos generales del equipo: versión de Windows, portátil o sobremesa, procesador, gráficas y discos.</summary>
        public HardwareInfo Hw = new HardwareInfo();

        public static CatalogEnv Detect() { return Detect(null); }

        /// <summary>Detecta el entorno. Si ya se leyó el hardware (en el análisis) se reutiliza para no consultarlo dos veces.</summary>
        public static CatalogEnv Detect(HardwareInfo hw)
        {
            CatalogEnv e = new CatalogEnv();
            e.Hw = hw ?? HardwareInfo.Detect();
            e.Nic = TweakLedger.Core.Nic.FindActive();
            foreach (GpuInfo g in e.Hw.Gpus)
            {
                e.GpuPnpIds.Add(g.PnpId);
                if (g.Vendor == GpuInfo.Nvidia) e.Nvidia = true;
            }
            e.RamBytes = e.Hw.RamBytes;
            string fe = GameLocator.FortniteExe();
            e.FortniteExe = (fe != null && File.Exists(fe)) ? fe : null;
            string ve = GameLocator.ValorantExe();
            e.ValorantExe = (ve != null && File.Exists(ve)) ? ve : null;
            e.Library = GameLibrary.Detect();
            e.Games = GameProfiles.Detect(e.Library);
            foreach (DisplayInfo d in Displays.List())
            {
                if (d.Primary) { e.PrimaryW = d.Width; e.PrimaryH = d.Height; }
            }
            return e;
        }
    }

    /// <summary>
    /// Catalogo de optimizaciones. Solo incluye ajustes con respaldo tecnico o de bajo riesgo;
    /// los mitos y los ajustes peligrosos (desactivar VBS/HVCI, Defender, mitigaciones de CPU,
    /// useplatformclock, NetworkThrottlingIndex, colas de mouse, etc.) se excluyen a proposito.
    /// </summary>
    public static class Catalog
    {
        public const string CatEnergia = "Energía y CPU";
        public const string CatGpu = "GPU y pantalla";
        public const string CatInput = "Mouse y teclado";
        public const string CatRed = "Red";
        public const string CatServ = "Servicios y segundo plano";
        public const string CatJuegos = "Juegos";
        public const string CatWin = "Windows";
        public const string CatAvz = "Avanzado (pruébalo A/B)";

        /// <summary>Categoría interna: sus optimizaciones se manejan desde la página Apps, no desde Optimizar.</summary>
        public const string CatOffice = "Office";

        /// <summary>Categorías que se muestran en la página Optimizar, en orden.</summary>
        public static readonly string[] Categories = { CatEnergia, CatGpu, CatInput, CatRed, CatWin, CatServ, CatJuegos, CatAvz };

        public static readonly string[] AllCategories = { CatEnergia, CatGpu, CatInput, CatRed, CatWin, CatServ, CatJuegos, CatAvz, CatOffice };

        private const string HKLM = "HKLM";
        private const string HKCU = "HKCU";
        internal const string IFEO = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options";
        private const string FortniteSection = "/Script/FortniteGame.FortGameUserSettings";

        // powercfg
        private const string SUB_PROCESSOR = "54533251-82be-4824-96c1-47b60b740d00";
        private const string PROCTHROTTLEMIN = "893dee8e-2bef-41e0-89c6-b55d0929964c";
        private const string CPMINCORES = "0cc5b647-c1df-4637-891a-dec35c318583";
        private const string SUB_USB = "2a737441-1930-4402-8d77-b2bebba308a3";
        private const string USB_SELECTIVE_SUSPEND = "48e6b7a6-50f5-4782-a5d4-53bb8f07e226";
        private const string SUB_PCIEXPRESS = "501a4d13-42af-4429-9fd1-a8218c268e20";
        private const string ASPM = "ee12f906-d277-404b-b6da-e5fa1a576df5";
        private const string SUB_DISK = "0012ee47-9041-4b5d-9b77-535fba8b1442";
        private const string DISKIDLE = "6738e2c4-e8a5-4a42-b16a-e040e769756e";

        /// <summary>Propiedades de ahorro de energia de la tarjeta de red (se ponen a "0" si el driver las expone).</summary>
        internal static readonly string[] NicPowerKeywords =
        {
            "*EEE", "EEE", "AdvancedEEE", "EnableGreenEthernet", "GigaLite", "PowerSavingMode", "AutoDisableGigabit", "ULPMode", "*SelectiveSuspend"
        };

        internal static readonly string[] TelemetryTasks =
        {
            @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser",
            @"\Microsoft\Windows\Application Experience\ProgramDataUpdater",
            @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator",
            @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip",
            @"\Microsoft\Windows\Autochk\Proxy",
            @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector",
            @"\Microsoft\Windows\Feedback\Siuf\DmClient",
            @"\Microsoft\Windows\Feedback\Siuf\DmClientOnScenarioDownload"
        };

        /// <summary>Tareas de mantenimiento que no aportan en un PC para jugar (ajuste "tasks-extra").</summary>
        internal static readonly string[] JunkTasks =
        {
            @"\Microsoft\Windows\Maps\MapsUpdateTask",
            @"\Microsoft\Windows\Maps\MapsToastTask",
            @"\Microsoft\Windows\Maintenance\WinSAT",
            @"\Microsoft\Windows\Power Efficiency Diagnostics\AnalyzeSystem",
            @"\Microsoft\Windows\Windows Media Sharing\UpdateLibrary",
            @"\Microsoft\Windows\Mobile Broadband Accounts\MNO Metadata Parser",
            @"\Microsoft\Windows\Diagnosis\Scheduled",
            @"\Microsoft\Windows\Diagnosis\RecommendedTroubleshootingScanner"
        };

        /// <summary>Servicio que la BIOS de algunas placas ASUS instala en cada arranque (ajuste "wpbt-off").</summary>
        internal const string AsusStub = "AsusUpdateCheck";

        /// <summary>
        /// Lo que lleva la directiva QoS de un juego, por pares (valor, texto). El nombre del programa es el de cada juego. El filtro
        /// de los diarios anteriores (JournalGuard) usa esta misma lista.
        /// </summary>
        internal static readonly string[] QosPolicy =
        {
            "Version", "1.0", "Application Name", null, "Protocol", "*", "Local Port", "*", "Local IP", "*", "Local IP Prefix Length", "*",
            "Remote Port", "*", "Remote IP", "*", "Remote IP Prefix Length", "*", "DSCP Value", "46", "Throttle Rate", "-1"
        };

        /// <summary>
        /// Servicios de Windows que casi nadie usa en un PC de juegos. Solo se pasan a inicio manual (nunca se deshabilitan):
        /// Windows los sigue iniciando si un programa o un dispositivo los pide. Quedan fuera Xbox, Store, audio, red, Bluetooth,
        /// impresión, biometría y cualquier cosa de la que dependa un anti-cheat.
        /// </summary>
        internal static readonly string[] RareServices =
        {
            "Fax",                                           // fax
            "stisvc",                                        // adquisición de imágenes (escáneres y cámaras)
            "WMPNetworkSvc",                                 // uso compartido de red del Reproductor de Windows Media
            "PhoneSvc", "TapiSrv",                           // telefonía
            "WalletService", "SEMgrSvc",                     // cartera y pagos NFC
            "AJRouter",                                      // AllJoyn (dispositivos IoT)
            "SCardSvr", "ScDeviceEnum", "SCPolicySvc",       // tarjetas inteligentes
            "SensorService", "SensrSvc", "SensorDataService",// sensores (giro, luz ambiente)
            "icssvc", "SharedAccess",                        // zona wifi y conexión compartida
            "WpcMonSvc",                                     // control parental
            "wisvc"                                          // programa Windows Insider
        };

        private static bool EdgeInstalled()
        {
            foreach (Environment.SpecialFolder f in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles })
            {
                try { if (File.Exists(Path.Combine(Environment.GetFolderPath(f), @"Microsoft\Edge\Application\msedge.exe"))) return true; }
                catch { }
            }
            return false;
        }

        private static bool BraveInstalled()
        {
            foreach (Environment.SpecialFolder f in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData })
            {
                try { if (File.Exists(Path.Combine(Environment.GetFolderPath(f), @"BraveSoftware\Brave-Browser\Application\brave.exe"))) return true; }
                catch { }
            }
            return false;
        }

        // ------------------------------------------------------------------ preferencias gráficas de Windows

        /// <summary>Clave donde Windows guarda las preferencias gráficas del usuario (Configuración > Sistema > Pantalla > Gráficos).</summary>
        public const string DxPrefsKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

        /// <summary>
        /// Windows guarda esas preferencias como una cadena "Clave=Valor;Clave=Valor;". Devuelve la cadena con una clave puesta
        /// al valor indicado y todas las demás intactas (por ejemplo Auto HDR o la frecuencia variable).
        /// </summary>
        public static string DxMerge(string current, string key, string value)
        {
            List<string> parts = new List<string>();
            bool done = false;
            foreach (string raw in (current ?? "").Split(';'))
            {
                string p = raw.Trim();
                if (p.Length == 0) continue;
                int eq = p.IndexOf('=');
                string k = eq > 0 ? p.Substring(0, eq).Trim() : p;
                if (string.Equals(k, key, StringComparison.OrdinalIgnoreCase))
                {
                    if (!done) parts.Add(key + "=" + value);
                    done = true;
                }
                else parts.Add(p);
            }
            if (!done) parts.Add(key + "=" + value);
            return string.Join(";", parts.ToArray()) + ";";
        }

        /// <summary>Valor de una clave dentro de esa cadena, o null si no está.</summary>
        public static string DxGet(string current, string key)
        {
            foreach (string raw in (current ?? "").Split(';'))
            {
                string p = raw.Trim();
                int eq = p.IndexOf('=');
                if (eq <= 0) continue;
                if (string.Equals(p.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase)) return p.Substring(eq + 1).Trim();
            }
            return null;
        }

        // ------------------------------------------------------------------ helpers

        private static Tweak RegTweak(string id, string cat, string name, string desc, Risk risk, string impact, bool rec, bool reboot, params RegSet[] sets)
        {
            Tweak t = new Tweak();
            t.Id = id; t.Category = cat; t.Name = name; t.Description = desc; t.Risk = risk; t.Impact = impact;
            t.Recommended = rec; t.NeedsReboot = reboot;
            t.Sets = sets;
            t.Check = () => RegSet.StateOf(sets);
            t.Apply = ctx =>
            {
                foreach (RegSet s in sets)
                {
                    if (s.Path.IndexOf(@"\Policies\", StringComparison.OrdinalIgnoreCase) >= 0) ctx.TrackNewKey(s.Hive, s.Path);
                    s.ApplyTo(ctx);
                }
            };
            return t;
        }

        private static Tweak Make(string id, string cat, string name, string desc, Risk risk, string impact, bool rec, bool reboot)
        {
            Tweak t = new Tweak();
            t.Id = id; t.Category = cat; t.Name = name; t.Description = desc; t.Risk = risk; t.Impact = impact;
            t.Recommended = rec; t.NeedsReboot = reboot;
            return t;
        }

        private static void PowerIdx(Ctx ctx, string scheme, string sub, string setting, int value)
        {
            ShellResult a = PowerPlans.Cfg("/setacvalueindex " + scheme + " " + sub + " " + setting + " " + value.ToString(CultureInfo.InvariantCulture));
            PowerPlans.Cfg("/setdcvalueindex " + scheme + " " + sub + " " + setting + " " + value.ToString(CultureInfo.InvariantCulture));
            if (!a.Ok) ctx.Log("Ajuste {0} no disponible en este equipo ({1})", setting, a.Combined.Trim());
            else ctx.Log("Plan: {0} = {1}", setting, value);
        }

        internal static bool IsRunning(string exeName)
        {
            Process[] ps = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exeName));
            bool r = ps.Length > 0;
            foreach (Process p in ps) p.Dispose();
            return r;
        }

        /// <summary>Nombre, como en el menú del juego, del modo de pantalla que Fortnite guarda en su archivo (FullscreenMode).</summary>
        internal static string FortniteMode(string value)
        {
            string v = (value ?? "").Trim();
            if (v.Length == 0) return "Sin definir";
            if (v == "0") return "Pantalla completa";
            if (v == "1") return "Pantalla completa en ventana";
            if (v == "2") return "Ventana";
            return "valor " + v;
        }

        internal static bool IniIsOff(string value)
        {
            return string.Equals((value ?? "").Trim(), "False", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Un interruptor de un archivo .ini (True/False) con palabras.</summary>
        internal static string IniSwitch(string value)
        {
            string v = (value ?? "").Trim();
            if (v.Length == 0) return "Sin definir";
            if (IniIsOff(v)) return "Desactivado";
            return string.Equals(v, "True", StringComparison.OrdinalIgnoreCase) ? "Activado" : "valor " + v;
        }

        private static string MsiKey(string pnp)
        {
            return @"SYSTEM\CurrentControlSet\Enum\" + pnp + @"\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties";
        }

        /// <summary>Ajuste de NVIDIA de un solo valor, disponible con cualquier driver.</summary>
        private static Tweak NvTweak(CatalogEnv env, string id, string cat, string name, string desc, Risk risk, string impact, bool rec, uint settingId, uint value)
        {
            return NvTweak(env, id, cat, name, desc, risk, impact, rec, 0.0, settingId, value);
        }

        /// <summary>
        /// Ajuste del perfil global de NVIDIA formado por uno o varios valores del driver (pares id, valor). minDriver es la
        /// versión del driver que añadió el ajuste (0 = cualquiera): con un driver anterior aparece como no disponible, con el motivo.
        /// </summary>
        private static Tweak NvTweak(CatalogEnv env, string id, string cat, string name, string desc, Risk risk, string impact, bool rec, double minDriver, params uint[] idValue)
        {
            Tweak t = Make(id, cat, name, desc, risk, impact, rec, false);
            int n = idValue.Length / 2;
            t.Unavailable = () => GpuSettings.NvWhyNot(env.Hw, minDriver, idValue);
            t.Check = () =>
            {
                int ok = 0;
                for (int i = 0; i < n; i++)
                {
                    uint? v; bool user;
                    string err = NvApi.GetGlobalDword(idValue[2 * i], out v, out user);
                    if (err != null) return TweakState.Unknown;
                    if (v.HasValue && v.Value == idValue[2 * i + 1]) ok++;
                }
                if (ok == n) return TweakState.Applied;
                return ok > 0 ? TweakState.Partial : TweakState.NotApplied;
            };
            t.Apply = ctx =>
            {
                for (int i = 0; i < n; i++)
                {
                    NvWrite(ctx, idValue[2 * i], idValue[2 * i + 1]);
                }
            };
            return t;
        }

        /// <summary>Escribe un valor en el perfil global de NVIDIA guardando antes el original en el diario.</summary>
        private static void NvWrite(Ctx ctx, uint settingId, uint value)
        {
            uint? v; bool user;
            string err = NvApi.GetGlobalDword(settingId, out v, out user);
            if (err != null) throw new InvalidOperationException("NVAPI: " + err);
            if (v.HasValue && v.Value == value && user) return;   // ya está puesto por el usuario: nada que cambiar ni que anotar
            ctx.Record("nvdrs", "global", settingId.ToString("X8", CultureInfo.InvariantCulture), user && v.HasValue,
                       v.HasValue ? v.Value.ToString(CultureInfo.InvariantCulture) : null, null);
            err = NvApi.SetGlobalDword(settingId, value);
            if (err != null) ctx.Warn("NVAPI: {0}", err);
            else ctx.Log("NVIDIA 0x{0:X8} = 0x{1:X}", settingId, value);
        }

        /// <summary>
        /// Ajustes del driver AMD. Todo pasa por un proceso auxiliar (Amd.Read / Amd.Set): la ventana nunca carga la librería del
        /// driver. Solo se cambia lo que el driver declara admitir, cada cambio se lee de vuelta y el estado anterior queda en el
        /// diario. idPrefix existe para que la autoprueba use identificadores propios y no toque el historial real del usuario.
        /// </summary>
        public static List<Tweak> AmdTweaks(CatalogEnv env, string idPrefix)
        {
            List<Tweak> L = new List<Tweak>();
            {
                Tweak t = Make(idPrefix + "amd-antilag", CatGpu, "AMD: Radeon Anti-Lag activado",
                    "AMD Software > Juegos > Gráficos > Radeon Anti-Lag. El procesador deja de adelantarse a la gráfica, así que lo que haces llega antes a la pantalla. " +
                    "Las mediciones publicadas dan de 2 a 4 ms menos por encima de 150 FPS y hasta 10 ms cerca de 75 FPS, con un pequeño coste de FPS en algunos juegos. " +
                    "Si el juego tiene Anti-Lag 2, actívalo dentro del juego: es mejor y hace innecesario este. Al activarlo, el driver apaga Radeon Chill. " + Amd.Untested,
                    Risk.Moderado, "Bajo", false, false);
                t.Unavailable = () => Amd.WhyNot(env.Hw, "antilag");
                t.Check = () =>
                {
                    AmdState s = Amd.Read(env.Hw);
                    if (s.Error != null) return TweakState.Unknown;
                    AmdFeature f = s.Get("antilag");
                    return (f != null && f.Enabled) ? TweakState.Applied : TweakState.NotApplied;
                };
                t.Apply = ctx => AmdApply(ctx, env, new[] { "antilag" }, true, new[] { "chill" });
                L.Add(t);
            }

            {
                string[] laggy = { "chill", "esync", "frtc", "afmf" };
                Tweak t = Make(idPrefix + "amd-latency", CatGpu, "AMD: sin funciones del driver que añaden retraso",
                    "Apaga, solo si están encendidas, las funciones de AMD Software que limitan los FPS o añaden retraso: Radeon Chill (baja los FPS cuando no te mueves), " +
                    "Enhanced Sync (con fallos conocidos de pantalla negra y caídas de rendimiento), el límite de FPS del driver (el limitador del propio juego tiene " +
                    "menos retraso) y AMD Fluid Motion Frames (los fotogramas generados añaden latencia). Es la configuración de fábrica: si no las activaste, no cambia " +
                    "nada. No toca Radeon Boost, la nitidez, el escalado ni la sincronización vertical. " + Amd.Untested,
                    Risk.Moderado, "Bajo", false, false);
                t.Unavailable = () => Amd.WhyNot(env.Hw, laggy);
                t.Check = () =>
                {
                    AmdState s = Amd.Read(env.Hw);
                    if (s.Error != null) return TweakState.Unknown;
                    foreach (string k in laggy)
                    {
                        AmdFeature f = s.Get(k);
                        if (f != null && f.Supported && f.Enabled) return TweakState.NotApplied;
                    }
                    return TweakState.Applied;
                };
                t.Apply = ctx => AmdApply(ctx, env, laggy, false, null);
                L.Add(t);
            }
            return L;
        }

        /// <summary>
        /// Pone varias funciones del driver AMD en el estado pedido. Anota antes el estado de cada una que vaya a cambiar y el de
        /// las que el propio driver apaga como efecto secundario (sideEffects), para que Historial pueda devolverlo todo.
        /// </summary>
        private static void AmdApply(Ctx ctx, CatalogEnv env, string[] keys, bool desired, string[] sideEffects)
        {
            string scope = Amd.Scope(env.Hw);
            if (scope == null) throw new InvalidOperationException("No hay una gráfica AMD con la que se juegue en este equipo.");
            Amd.Invalidate();
            AmdState before = Amd.ReadScope(scope);
            if (before.Error != null) throw new InvalidOperationException("No se pudo consultar el driver AMD: " + before.Error);

            List<KeyValuePair<string, bool>> changes = new List<KeyValuePair<string, bool>>();
            foreach (string k in keys)
            {
                AmdFeature f = before.Get(k);
                if (f == null || !f.Supported) { ctx.Log("{0}: este driver o esta gráfica no lo admiten", Amd.Label(k)); continue; }
                if (f.Enabled == desired) continue;
                ctx.Record("adlx", scope, k, true, f.Enabled ? "1" : "0", null);
                changes.Add(new KeyValuePair<string, bool>(k, desired));
            }
            if (changes.Count == 0) { ctx.Log("El driver AMD ya estaba así: no se cambia nada"); return; }
            if (sideEffects != null)
            {
                foreach (string k in sideEffects)
                {
                    AmdFeature f = before.Get(k);
                    if (f != null && f.Supported && f.Enabled) ctx.Record("adlx", scope, k, true, "1", null);
                }
            }

            AmdState after = Amd.Set(scope, changes);
            if (after.Error != null) throw new InvalidOperationException("El driver AMD no aceptó el cambio: " + after.Error);
            foreach (KeyValuePair<string, bool> c in changes)
            {
                string r;
                after.Results.TryGetValue(c.Key, out r);
                if (r == "ok" || r == "igual") ctx.Log("{0}: {1}", Amd.Label(c.Key), c.Value ? "activado" : "desactivado");
                else ctx.Warn("{0}: el driver no aplicó el cambio ({1})", Amd.Label(c.Key), r ?? "sin respuesta");
            }
            if (after.VsyncMode >= 2 && before.VsyncMode >= 0 && before.VsyncMode < 2)
                ctx.Warn("Tras el cambio, la sincronización vertical del driver quedó activada. En AMD Software, pon 'Esperar la sincronización vertical' en 'Desactivado, a menos que la aplicación lo especifique'.");
        }

        private static void ApplyMouseLive()
        {
            int t1 = (int)(Reg.GetDword(HKCU, @"Control Panel\Mouse", "MouseThreshold1") ?? 6);
            int t2 = (int)(Reg.GetDword(HKCU, @"Control Panel\Mouse", "MouseThreshold2") ?? 10);
            int sp = (int)(Reg.GetDword(HKCU, @"Control Panel\Mouse", "MouseSpeed") ?? 1);
            Native.SystemParametersInfo(Native.SPI_SETMOUSE, 0, new int[] { t1, t2, sp }, Native.SPIF_SENDCHANGE);
        }

        private static void ApplyKeyboardLive()
        {
            uint delay = Reg.GetDword(HKCU, @"Control Panel\Keyboard", "KeyboardDelay") ?? 1;
            uint speed = Reg.GetDword(HKCU, @"Control Panel\Keyboard", "KeyboardSpeed") ?? 31;
            Native.SystemParametersInfo(Native.SPI_SETKEYBOARDDELAY, delay, IntPtr.Zero, Native.SPIF_SENDCHANGE);
            Native.SystemParametersInfo(Native.SPI_SETKEYBOARDSPEED, speed, IntPtr.Zero, Native.SPIF_SENDCHANGE);
        }

        private static void ApplyMenuDelayLive()
        {
            uint ms = Reg.GetDword(HKCU, @"Control Panel\Desktop", "MenuShowDelay") ?? 400;
            Native.SystemParametersInfo(0x006B /* SPI_SETMENUSHOWDELAY */, ms, IntPtr.Zero, Native.SPIF_SENDCHANGE);
        }

        // ------------------------------------------------------------------ Microsoft Office (3 niveles)

        public const string OfficeIdleId = "office-idle";
        public const string OfficeOffId = "office-off";

        /// <summary>Tareas que mantienen Office activo en segundo plano: vigilancia del servicio y funciones conectadas (cada ~4 h).</summary>
        internal static readonly string[] OfficeIdleTasks =
        {
            @"\Microsoft\Office\Office ClickToRun Service Monitor",
            @"\Microsoft\Office\Office Feature Updates",
            @"\Microsoft\Office\Office Feature Updates Logon"
        };

        /// <summary>El resto (incluidas las actualizaciones de seguridad): solo se desactivan al desactivar Office por completo.</summary>
        internal static readonly string[] OfficeOtherTasks =
        {
            @"\Microsoft\Office\Office Automatic Updates 2.0",
            @"\Microsoft\Office\Office Performance Monitor",
            @"\Microsoft\Office\Office Serviceability Manager",
            @"\Microsoft\Office\Office Actions Server",
            @"\Microsoft\Office\Office Startup Maintenance",
            @"\Microsoft\Office\Office Background Push Maintenance"
        };

        /// <summary>0 = normal, 1 = en reposo (servicio en Manual), 2 = desactivado (servicio deshabilitado).</summary>
        public static int OfficeLevel()
        {
            int st = Services.GetStart(Office.ServiceName);
            if (st == 4) return 2;
            return st == 3 ? 1 : 0;
        }

        /// <summary>
        /// Cambia el nivel de Office aplicando o revirtiendo las dos optimizaciones en el orden correcto,
        /// de modo que "Normal" siempre devuelve el estado original respaldado.
        /// </summary>
        public static RunResult SetOfficeLevel(List<Tweak> all, int level)
        {
            Tweak idle = null, off = null;
            foreach (Tweak t in all)
            {
                if (t.Id == OfficeIdleId) idle = t;
                if (t.Id == OfficeOffId) off = t;
            }
            RunResult total = new RunResult();
            total.Ok = true;
            if (idle == null || off == null)
            {
                total.Ok = false;
                total.Messages.Add("Office no está disponible en este equipo.");
                return total;
            }
            // Cada paso solo se ejecuta si el anterior salió bien: si una reversión falla, aplicar el otro
            // nivel encima dejaría anotado como "original" un estado que no lo es.
            if (level != 2 && Backup.HasEntries(OfficeOffId) && !OfficeStep(total, Restorer.Revert(OfficeOffId, null))) return total;
            if (level != 1 && Backup.HasEntries(OfficeIdleId) && !OfficeStep(total, Restorer.Revert(OfficeIdleId, null))) return total;
            if (level == 1 && OfficeLevel() != 1) OfficeStep(total, TweakRunner.Apply(idle));
            if (level == 2 && OfficeLevel() != 2) OfficeStep(total, TweakRunner.Apply(off));
            return total;
        }

        private static bool OfficeStep(RunResult total, RunResult step)
        {
            total.Messages.AddRange(step.Messages);
            if (!step.Ok) total.Ok = false;
            return step.Ok;
        }

        /// <summary>"A", "A y B" o "A, B y C".</summary>
        internal static string JoinNames(IList<string> names)
        {
            if (names.Count == 0) return "";
            if (names.Count == 1) return names[0];
            List<string> head = new List<string>(names);
            head.RemoveAt(head.Count - 1);
            return string.Join(", ", head.ToArray()) + " y " + names[names.Count - 1];
        }

        /// <summary>Prioridad Alta de CPU para los procesos de un juego (uno o varios ejecutables, según su versión de DirectX o Vulkan).</summary>
        internal static Tweak GamePriority(string id, string game, string[] exes, bool installed, Risk risk, string extra)
        {
            Tweak t = Make(id, CatAvz, "Prioridad Alta de CPU para " + game + " (IFEO)",
                "Windows arranca " + JoinNames(exes) + " con prioridad Alta (Image File Execution Options\\PerfOptions\\CpuPriorityClass = 3). " +
                "Beneficio NO demostrado en un procesador moderno sin carga de fondo, y la prioridad alta puede quitar tiempo a hilos de audio y entrada. " +
                extra + " Solo escribe PerfOptions; nunca toca MitigationOptions ni Debugger.",
                risk, "Bajo", false, false);
            t.Unavailable = () => installed ? null : game + " no está instalado";
            t.Check = () =>
            {
                int ok = 0;
                foreach (string exe in exes)
                    if (Reg.Matches(HKLM, IFEO + "\\" + exe + "\\PerfOptions", "CpuPriorityClass", 3, RegistryValueKind.DWord)) ok++;
                if (ok == exes.Length) return TweakState.Applied;
                return ok > 0 ? TweakState.Partial : TweakState.NotApplied;
            };
            t.Apply = ctx =>
            {
                foreach (string exe in exes)
                {
                    string key = IFEO + "\\" + exe + "\\PerfOptions";
                    ctx.TrackNewKey(HKLM, IFEO + "\\" + exe);
                    ctx.TrackNewKey(HKLM, key);
                    ctx.SetDword(HKLM, key, "CpuPriorityClass", 3);
                }
            };
            return t;
        }

        // ------------------------------------------------------------------ catalogo

        public static List<Tweak> Build(CatalogEnv env)
        {
            List<Tweak> L = new List<Tweak>();

            // ================================================================ ENERGIA Y CPU
            {
                // En un portátil el plan gasta batería y calienta más: deja de ser recomendado y lo dice.
                bool laptop = env.Hw.IsLaptop;
                Tweak t = Make("power-plan", CatEnergia, "Plan de energía TweakLedger Gaming",
                    "Crea un plan basado en 'Alto rendimiento' y lo activa: estado mínimo del procesador al 100%, sin aparcamiento de núcleos, " +
                    "suspensión selectiva de USB desactivada (evita que el mouse o el teclado entren en ahorro), PCI Express sin ASPM y discos sin apagado. " +
                    "No desactiva los estados de reposo de la CPU, porque eso reduce el turbo de los procesadores modernos. " +
                    "Al revertir vuelve tu plan anterior y se borra este." +
                    (laptop ? " En un portátil consume más batería y calienta más: úsalo solo enchufado." : ""),
                    laptop ? Risk.Moderado : Risk.Seguro, "Medio", !laptop, false);
                t.Check = () =>
                {
                    string a = PowerPlans.Active();
                    if (a == null) return TweakState.Unknown;
                    return string.Equals(a, PowerPlans.TweakLedgerPlan, StringComparison.OrdinalIgnoreCase) ? TweakState.Applied : TweakState.NotApplied;
                };
                t.Apply = ctx =>
                {
                    string ours = PowerPlans.TweakLedgerPlan;
                    // Si Game Boost esta activo, el plan "real" del usuario es el que Boost guardo.
                    string orig = GameBoost.PreviousPlan ?? PowerPlans.Active() ?? PowerPlans.HighPerformance;
                    if (string.Equals(orig, ours, StringComparison.OrdinalIgnoreCase)) orig = PowerPlans.HighPerformance;
                    if (!PowerPlans.Exists(ours))
                    {
                        ShellResult r = null;
                        foreach (string src in new[] { PowerPlans.HighPerformance, PowerPlans.UltimateTemplate, PowerPlans.Balanced })
                        {
                            r = PowerPlans.Cfg("/duplicatescheme " + src + " " + ours);
                            if (r.Ok) { ctx.Log("Plan creado a partir de {0}", src); break; }
                        }
                        if (r == null || !r.Ok) throw new InvalidOperationException("No se pudo crear el plan de energía: " + (r == null ? "" : r.Combined.Trim()));
                    }
                    ctx.Record("power", null, ours, true, orig, null);
                    PowerPlans.Cfg("/changename " + ours + " \"TweakLedger Gaming\" \"Alto rendimiento sin aparcamiento de nucleos ni suspension USB (TweakLedger)\"");
                    PowerIdx(ctx, ours, SUB_PROCESSOR, PROCTHROTTLEMIN, 100);
                    PowerIdx(ctx, ours, SUB_PROCESSOR, CPMINCORES, 100);
                    PowerIdx(ctx, ours, SUB_USB, USB_SELECTIVE_SUSPEND, 0);
                    PowerIdx(ctx, ours, SUB_PCIEXPRESS, ASPM, 0);
                    PowerIdx(ctx, ours, SUB_DISK, DISKIDLE, 0);
                    ShellResult act = PowerPlans.Cfg("/setactive " + ours);
                    if (!act.Ok) ctx.Warn("No se pudo activar el plan: {0}", act.Combined.Trim());
                };
                L.Add(t);
            }

            L.Add(RegTweak("mmcss", CatEnergia, "MMCSS: SystemResponsiveness = 10",
                "Reserva el mínimo permitido de CPU para tareas de fondo del programador multimedia (por defecto 20%). Afecta sobre todo a hilos de audio. " +
                "Valores menores a 10 Windows los ignora; 100 desactiva MMCSS (no se usa).",
                Risk.Seguro, "Bajo", true, false,
                RegSet.D(HKLM, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "SystemResponsiveness", 10)));

            // ================================================================ GPU Y PANTALLA
            {
                Tweak t = Make("refresh-max", CatGpu, "Frecuencia máxima en todos los monitores",
                    "Pone cada monitor en su tasa de refresco más alta disponible a la resolución actual (p. ej. 120 Hz -> 180 Hz). " +
                    "Es de lo que más se nota en fluidez y latencia visual. La pantalla parpadea un segundo al cambiar.",
                    Risk.Seguro, "Alto", true, false);
                t.Check = () =>
                {
                    List<DisplayInfo> ds = Displays.List();
                    if (ds.Count == 0) return TweakState.Unknown;
                    foreach (DisplayInfo d in ds) if (d.MaxHz > d.Hz) return TweakState.NotApplied;
                    return TweakState.Applied;
                };
                t.Apply = ctx =>
                {
                    foreach (DisplayInfo d in Displays.List())
                    {
                        if (d.MaxHz <= d.Hz) continue;
                        ctx.Record("display", d.Device, d.Device, true, d.Hz.ToString(CultureInfo.InvariantCulture), null);
                        string err;
                        if (Displays.SetFrequency(d.Device, d.MaxHz, out err)) ctx.Log("{0}: {1} Hz -> {2} Hz", d.Device, d.Hz, d.MaxHz);
                        else ctx.Warn("{0}: {1}", d.Device, err);
                    }
                };
                L.Add(t);
            }

            {
                Tweak t = Make("game-mode", CatGpu, "Modo de juego de Windows activado",
                    "Windows da prioridad al juego en primer plano y pausa Windows Update durante la partida. NVIDIA lo recomienda activado.",
                    Risk.Seguro, "Bajo", true, false);
                t.Check = () =>
                {
                    uint? a = Reg.GetDword(HKCU, @"Software\Microsoft\GameBar", "AutoGameModeEnabled");
                    uint? b = Reg.GetDword(HKCU, @"Software\Microsoft\GameBar", "AllowAutoGameMode");
                    bool on = (!a.HasValue || a.Value == 1) && (!b.HasValue || b.Value == 1);
                    return on ? TweakState.Applied : TweakState.NotApplied;
                };
                t.Apply = ctx =>
                {
                    ctx.SetDword(HKCU, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1);
                    ctx.SetDword(HKCU, @"Software\Microsoft\GameBar", "AllowAutoGameMode", 1);
                };
                L.Add(t);
            }

            L.Add(RegTweak("game-dvr", CatGpu, "Desactivar grabación de Xbox Game Bar",
                "Apaga la captura de clips y la grabación en segundo plano (consume GPU/codificador y disco). La superposición de Game Bar (Win+G) sigue funcionando.",
                Risk.Seguro, "Medio", true, false,
                RegSet.D(HKCU, @"System\GameConfigStore", "GameDVR_Enabled", 0),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled", 0)));

            {
                Tweak t = Make("win-flip", CatGpu, "Optimizaciones para juegos en ventana (Windows 11)",
                    "Activa el ajuste de Windows 11 'Optimizaciones para juegos en ventana' (Configuración > Sistema > Pantalla > Gráficos). Los juegos DirectX 10 y 11 " +
                    "en ventana o en ventana sin bordes pasan al modelo de presentación moderno (flip): menos latencia y compatibilidad con la frecuencia variable. " +
                    "No cambia nada en pantalla completa exclusiva ni en DirectX 12, que ya lo usan. Conserva tus otras preferencias gráficas (Auto HDR, etc.). " +
                    "Reinicia el juego para que se note.",
                    Risk.Seguro, "Medio", true, false);
                t.Unavailable = () => env.Hw.OsBuild < 22621 ? "solo existe en Windows 11 versión 22H2 o posterior" : null;
                t.Check = () => DxGet(Reg.GetString(HKCU, DxPrefsKey, "DirectXUserGlobalSettings"), "SwapEffectUpgradeEnable") == "1"
                    ? TweakState.Applied : TweakState.NotApplied;
                t.Apply = ctx =>
                {
                    ctx.TrackNewKey(HKCU, DxPrefsKey);
                    ctx.SetString(HKCU, DxPrefsKey, "DirectXUserGlobalSettings",
                        DxMerge(Reg.GetString(HKCU, DxPrefsKey, "DirectXUserGlobalSettings"), "SwapEffectUpgradeEnable", "1"));
                };
                L.Add(t);
            }

            {
                // Equipos con gráfica integrada y dedicada (casi todos los portátiles para juegos): Windows elige con cuál arranca cada programa.
                List<string> gameExes = new List<string>();
                List<string> gameNames = new List<string>();
                foreach (GameInfo g in env.Games)
                {
                    if (g.ExePaths.Count == 0) continue;
                    gameExes.AddRange(g.ExePaths);
                    gameNames.Add(g.Def.Name);
                }
                Tweak t = Make("gpu-pref-games", CatGpu, "Juegos en la gráfica dedicada",
                    "En un equipo con gráfica integrada y dedicada, Windows decide con cuál arranca cada programa, y a veces elige la integrada. Este ajuste marca " +
                    (gameNames.Count > 0 ? JoinNames(gameNames) : "tus juegos") + " como 'Alto rendimiento' (Configuración > Sistema > Pantalla > Gráficos) " +
                    "para que usen siempre la dedicada. Solo cambia la preferencia de esos juegos.",
                    Risk.Seguro, "Medio", true, false);
                t.Unavailable = () =>
                {
                    if (!env.Hw.HasIntegratedAndDedicated) return "el equipo no combina gráfica integrada y dedicada";
                    if (env.Hw.OsBuild > 0 && env.Hw.OsBuild < 17134) return "necesita Windows 10 versión 1803 o posterior";
                    return gameExes.Count == 0 ? "no se encontró instalado ninguno de los juegos que TweakLedger conoce" : null;
                };
                t.Check = () =>
                {
                    int ok = 0;
                    foreach (string exe in gameExes) if (DxGet(Reg.GetString(HKCU, DxPrefsKey, exe), "GpuPreference") == "2") ok++;
                    if (gameExes.Count > 0 && ok == gameExes.Count) return TweakState.Applied;
                    return ok > 0 ? TweakState.Partial : TweakState.NotApplied;
                };
                t.Apply = ctx =>
                {
                    ctx.TrackNewKey(HKCU, DxPrefsKey);
                    foreach (string exe in gameExes)
                    {
                        ctx.SetString(HKCU, DxPrefsKey, exe, DxMerge(Reg.GetString(HKCU, DxPrefsKey, exe), "GpuPreference", "2"));
                        ctx.Log("Alto rendimiento: {0}", exe);
                    }
                };
                L.Add(t);
            }

            // ---------------------------------------------------------------- driver NVIDIA (perfil global)
            // Cada ajuste se ofrece solo si el driver instalado lo tiene: se compara la versión con la que lo estrenó y se
            // pregunta al propio driver (GpuSettings.NvWhyNot). Los textos cambian con la versión cuando el efecto depende de ella.
            double nvVer = env.Hw.Find(GpuInfo.Nvidia) != null ? env.Hw.Find(GpuInfo.Nvidia).NvVersion : 0;
            string nvVerText = nvVer > 0 ? nvVer.ToString("0.00", CultureInfo.InvariantCulture) : "";

            {
                // El tope por defecto creció con los drivers: 4 GB hasta la serie 565, 8 GB en la 570, 12 GB en la 580 y 16 GB desde la 590.
                Tweak t = Make("nv-shadercache", CatGpu, "NVIDIA: caché de sombreadores de 16 GB",
                    "Sube el tope de la caché de sombreadores a 16 GB, el valor que NVIDIA usa por defecto desde el driver 590 (antes eran 4 GB, luego 8 y 12). " +
                    "Con un tope pequeño el driver borra sombreadores que tus juegos ya compilaron, y vuelven los tirones al recompilarlos. Es un tope, no espacio " +
                    "reservado. Si ya tienes 16 GB o más, o 'Ilimitado', no se cambia nada. Equivale a Panel de control de NVIDIA > Tamaño de caché del sombreador.",
                    Risk.Seguro, "Medio", true, false);
                t.Unavailable = () => GpuSettings.NvWhyNot(env.Hw, GpuSettings.NvShaderCacheSizeSince, GpuSettings.NvShaderCacheSize, GpuSettings.NvShaderCache16Gb);
                Func<uint?> cacheSize = () =>
                {
                    uint? v; bool user;
                    if (NvApi.GetGlobalDword(GpuSettings.NvShaderCacheSize, out v, out user) != null) return null;
                    if (v.HasValue) return v;
                    // Sin valor en el perfil manda el valor por defecto del driver, que depende de su versión.
                    NvApi.SettingInfo info = NvApi.Describe(GpuSettings.NvShaderCacheSize);
                    return info.Default ?? 0;
                };
                Func<bool?> cacheOn = () =>
                {
                    uint? v; bool user;
                    if (NvApi.GetGlobalDword(GpuSettings.NvShaderCache, out v, out user) != null) return null;
                    return !v.HasValue || v.Value != 0;
                };
                t.Check = () =>
                {
                    uint? size = cacheSize();
                    bool? on = cacheOn();
                    if (!size.HasValue || !on.HasValue) return TweakState.Unknown;
                    bool big = size.Value >= GpuSettings.NvShaderCache16Gb;
                    if (big && on.Value) return TweakState.Applied;
                    return (big || on.Value) ? TweakState.Partial : TweakState.NotApplied;
                };
                t.Apply = ctx =>
                {
                    uint? size = cacheSize();
                    bool? on = cacheOn();
                    if (!size.HasValue || !on.HasValue) throw new InvalidOperationException("No se pudo leer la caché de sombreadores del driver NVIDIA.");
                    if (!on.Value) NvWrite(ctx, GpuSettings.NvShaderCache, 1);
                    if (size.Value < GpuSettings.NvShaderCache16Gb) NvWrite(ctx, GpuSettings.NvShaderCacheSize, GpuSettings.NvShaderCache16Gb);
                    else ctx.Log("La caché de sombreadores ya admite {0} MB o más: no se cambia", GpuSettings.NvShaderCache16Gb);
                };
                L.Add(t);
            }

            {
                // Modo de latencia baja = Activado. El panel de NVIDIA guarda el modo en un valor propio (sin documentar) y limita la
                // cola a un fotograma con "Maximum pre-rendered frames", que sí está documentado. Si el usuario ya eligió "Ultra", se respeta.
                bool dx12 = nvVer == 0 || nvVer >= GpuSettings.NvLowLatencyDx12Since;
                Tweak t = Make("nv-lowlatency", CatGpu, "NVIDIA: modo de latencia baja activado",
                    "Panel de control de NVIDIA > Modo de latencia baja = Activado. El procesador prepara como máximo un fotograma por adelantado en vez de varios, " +
                    "así que lo que haces llega antes a la pantalla. Se nota sobre todo cuando la gráfica trabaja al límite, entre 60 y 100 FPS; con un procesador " +
                    "justo puede costar algún FPS. En los juegos con NVIDIA Reflex manda Reflex, que es mejor: actívalo dentro del juego. " +
                    (dx12 ? "Actúa en DirectX 9, 11 y 12; no en Vulkan ni OpenGL. "
                          : "Con tu driver (" + nvVerText + ") solo actúa en DirectX 9 y 11: desde el 551.23 también lo hace en DirectX 12. No actúa en Vulkan ni OpenGL. ") +
                    "El modo 'Ultra' se deja para elegirlo a mano: recorta más cuando la gráfica va al 99%, pero puede dar tirones si el límite es el procesador. " +
                    "Si ya lo tienes en 'Ultra', no se cambia.",
                    Risk.Seguro, "Bajo", true, false);
                t.Unavailable = () => GpuSettings.NvWhyNot(env.Hw, GpuSettings.NvLowLatencySince, GpuSettings.NvPrerenderLimit, 1);
                t.Check = () =>
                {
                    uint? cpl, ull, pre; bool user;
                    if (NvApi.GetGlobalDword(GpuSettings.NvLowLatencyCpl, out cpl, out user) != null) return TweakState.Unknown;
                    if (NvApi.GetGlobalDword(GpuSettings.NvUltraLowLatency, out ull, out user) != null) return TweakState.Unknown;
                    if (NvApi.GetGlobalDword(GpuSettings.NvPrerenderLimit, out pre, out user) != null) return TweakState.Unknown;
                    bool mode = (cpl.HasValue && (cpl.Value == 1 || cpl.Value == 2)) || (ull.HasValue && ull.Value == 1);
                    bool queue = pre.HasValue && pre.Value == 1;
                    if (mode && queue) return TweakState.Applied;
                    return (mode || queue) ? TweakState.Partial : TweakState.NotApplied;
                };
                t.Apply = ctx =>
                {
                    uint? cpl, ull; bool user;
                    string err = NvApi.GetGlobalDword(GpuSettings.NvLowLatencyCpl, out cpl, out user);
                    if (err == null) err = NvApi.GetGlobalDword(GpuSettings.NvUltraLowLatency, out ull, out user);
                    else ull = null;
                    if (err != null) throw new InvalidOperationException("NVAPI: " + err);
                    NvWrite(ctx, GpuSettings.NvPrerenderLimit, 1);
                    bool ultra = (cpl.HasValue && cpl.Value == 2) || (ull.HasValue && ull.Value == 1);
                    if (ultra) ctx.Log("El modo de latencia baja ya estaba en Ultra: se conserva");
                    else NvWrite(ctx, GpuSettings.NvLowLatencyCpl, 1);
                };
                L.Add(t);
            }

            L.Add(NvTweak(env, "nv-refresh", CatGpu, "NVIDIA: frecuencia de actualización preferida = La más alta",
                "Panel de control de NVIDIA > Frecuencia de actualización preferida = La más alta disponible. Los juegos antiguos en pantalla completa exclusiva " +
                "que piden 60 Hz pasan a usar el máximo de tu monitor. No cambia nada con G-SYNC o FreeSync activos ni en los juegos que ya eligen bien. " +
                "Algún juego antiguo que ata su velocidad a los Hz que pide puede comportarse raro: si te pasa, revierte.",
                Risk.Seguro, "Bajo", false, 0.0, GpuSettings.NvPreferredRefresh, GpuSettings.NvRefreshHighest));

            L.Add(NvTweak(env, "nv-texfilter", CatGpu, "NVIDIA: filtrado de texturas = Alto rendimiento",
                "Panel de control de NVIDIA > Filtrado de texturas - Calidad = Alto rendimiento. No reduce la latencia; da alrededor de un 1% de FPS en gráficas " +
                "modestas a cambio de un ligero brillo en texturas lejanas. NVIDIA no lo recomienda ni lo desaconseja: es cuestión de gusto.",
                Risk.Seguro, "Bajo", false, 0.0, GpuSettings.NvTextureQuality, GpuSettings.NvTextureHighPerformance));

            // driver AMD (ADLX): los ajustes se construyen aparte para que la autoprueba pueda usarlos con identificadores propios
            L.AddRange(AmdTweaks(env, ""));

            // ================================================================ WINDOWS
            {
                Tweak t = Make("animations-off", CatWin, "Animaciones de Windows desactivadas",
                    "Quita las animaciones de ventanas (minimizar y maximizar), menús, listas, información emergente, controles y barra de tareas. " +
                    "El escritorio responde al instante: Alt+Tab, menús y ventanas dejan de esperar a la animación. No cambia los FPS dentro del juego. " +
                    "Se aplica en el momento y conserva el suavizado de fuentes y las miniaturas.",
                    Risk.Seguro, "Medio", true, false);
                RegSet taskbar = RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", 0);
                t.Sets = new[] { taskbar };
                t.Check = () =>
                {
                    int off = 0, total = 1;
                    if (taskbar.IsSet()) off++;
                    foreach (SpiEffect e in Spi.Animations)
                    {
                        bool? v = Spi.Get(e);
                        if (!v.HasValue) continue;
                        total++;
                        if (!v.Value) off++;
                    }
                    bool? min = Spi.GetMinAnimate();
                    if (min.HasValue)
                    {
                        total++;
                        if (!min.Value) off++;
                    }
                    if (off == total) return TweakState.Applied;
                    return off == 0 ? TweakState.NotApplied : TweakState.Partial;
                };
                t.Apply = ctx =>
                {
                    foreach (SpiEffect e in Spi.Animations) ctx.SetSpi(e, false);
                    ctx.SetMinAnimate(false);
                    taskbar.ApplyTo(ctx);
                    // "Personalizado" en Opciones de rendimiento, para que el diálogo refleje el estado real
                    ctx.SetDword(HKCU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 3);
                };
                L.Add(t);
            }

            {
                Tweak t = Make("effects-off", CatWin, "Sin transparencias, sombras ni Aero Peek",
                    "Desactiva la transparencia de la barra de tareas e Inicio, las sombras bajo ventanas y puntero, y la vista previa Aero Peek. " +
                    "Le quita un poco de trabajo al compositor de Windows; el escritorio se ve más plano. Es cuestión de gusto. " +
                    "La transparencia termina de aplicarse al cerrar sesión.",
                    Risk.Seguro, "Bajo", false, false);
                RegSet[] regs =
                {
                    RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0),
                    RegSet.D(HKCU, @"Software\Microsoft\Windows\DWM", "EnableAeroPeek", 0)
                };
                t.Sets = regs;
                t.Check = () =>
                {
                    int off = 0, total = regs.Length;
                    foreach (RegSet r in regs) if (r.IsSet()) off++;
                    foreach (SpiEffect e in Spi.Shadows)
                    {
                        bool? v = Spi.Get(e);
                        if (!v.HasValue) continue;
                        total++;
                        if (!v.Value) off++;
                    }
                    if (off == total) return TweakState.Applied;
                    return off == 0 ? TweakState.NotApplied : TweakState.Partial;
                };
                t.Apply = ctx =>
                {
                    foreach (SpiEffect e in Spi.Shadows) ctx.SetSpi(e, false);
                    foreach (RegSet r in regs) r.ApplyTo(ctx);
                };
                L.Add(t);
            }

            {
                Tweak t = RegTweak("menu-delay", CatWin, "Menús sin retardo",
                    "Los menús y submenús se abren al instante (Windows espera 400 ms por defecto). Solo cambia la sensación del escritorio. Se aplica en el momento.",
                    Risk.Seguro, "Bajo", true, false,
                    RegSet.S(HKCU, @"Control Panel\Desktop", "MenuShowDelay", "0"));
                Action<Ctx> baseApply = t.Apply;
                t.Apply = ctx => { baseApply(ctx); ApplyMenuDelayLive(); };
                t.AfterRevert = ApplyMenuDelayLive;
                L.Add(t);
            }

            L.Add(RegTweak("feeds-off", CatWin, "Barra de tareas sin noticias ni extras",
                "Oculta 'Noticias e intereses' (el tiempo y los titulares de la barra de tareas, que mantienen procesos de Edge en segundo plano), " +
                "el icono 'Reunirse ahora', los destacados de la búsqueda y, en Windows 11, el panel de Widgets. Se ve al cerrar sesión o reiniciar.",
                Risk.Seguro, "Bajo", true, true,
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds", "EnableFeeds", 0),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer", "HideSCAMeetNow", 1),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled", 0),
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0)));

            {
                Tweak t = Make("tasks-extra", CatWin, "Tareas programadas innecesarias fuera",
                    "Desactiva tareas de mantenimiento que no aportan en un PC para jugar (todas figuran en la guía de optimización de Microsoft): avisos y " +
                    "actualización de mapas, la prueba de rendimiento WinSAT, el diagnóstico de eficiencia energética, la biblioteca de Windows Media, los " +
                    "metadatos de banda ancha móvil y el solucionador automático de problemas. Ganancia pequeña: menos trabajo durante el mantenimiento. " +
                    "No toca Windows Update, Defender, la desfragmentación ni las partidas guardadas de Xbox.",
                    Risk.Seguro, "Bajo", true, false);
                t.Check = () =>
                {
                    int found = 0, off = 0;
                    foreach (string task in JunkTasks)
                    {
                        bool? en = Tasks.IsEnabled(task);
                        if (!en.HasValue) continue;
                        found++;
                        if (!en.Value) off++;
                    }
                    if (found == 0 || off == found) return TweakState.Applied;
                    return off == 0 ? TweakState.NotApplied : TweakState.Partial;
                };
                t.Apply = ctx => { foreach (string task in JunkTasks) ctx.SetTask(task, false); };
                L.Add(t);
            }

            L.Add(RegTweak("onedrive-off", CatWin, "Desactivar OneDrive",
                "OneDrive deja de iniciarse y de sincronizar (directiva DisableFileSyncNGSC). Los archivos que tengas en el disco no se borran; " +
                "los que solo estén en la nube dejan de verse en el Explorador hasta que lo reactives. Úsalo solo si no guardas nada en OneDrive.",
                Risk.Moderado, "Bajo", false, true,
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\OneDrive", "DisableFileSyncNGSC", 1)));

            {
                Tweak t = Make("hibernate-off", CatWin, "Desactivar la hibernación",
                    "Elimina el archivo hiberfil.sys, que reserva en el disco de Windows alrededor del 40% de tu RAM (unos " + (env.RamBytes * 4 / 10 / (1L << 30)) +
                    " GB en este equipo), y con él la hibernación, la suspensión híbrida y el Inicio rápido. Solo libera espacio en disco: no cambia los FPS. " +
                    (env.Hw.IsLaptop
                        ? "En un portátil NO conviene: la hibernación es lo que guarda tu trabajo cuando la batería se agota con el equipo suspendido. "
                        : "Un PC de escritorio que se apaga o se suspende no lo necesita. ") + "Se puede reactivar.",
                    env.Hw.IsLaptop ? Risk.Moderado : Risk.Seguro, "Bajo", false, false);
                string hiberfil = Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), "hiberfil.sys");
                t.Check = () => File.Exists(hiberfil) ? TweakState.NotApplied : TweakState.Applied;
                t.Apply = ctx =>
                {
                    if (!File.Exists(hiberfil)) return;
                    ctx.Record("hibernate", null, "hibernate", true, "on", null);
                    ShellResult r = PowerPlans.Cfg("/hibernate off");
                    if (!r.Ok) ctx.Warn("powercfg /hibernate off: {0}", r.Combined.Trim());
                    else ctx.Log("Hibernación desactivada (hiberfil.sys eliminado)");
                };
                L.Add(t);
            }

            // ================================================================ MOUSE Y TECLADO
            {
                Tweak t = RegTweak("mouse-accel", CatInput, "Desactivar aceleración del mouse",
                    "Quita 'Mejorar la precisión del puntero': el movimiento del cursor es 1:1 en escritorio y menús. Fortnite y Valorant ya usan entrada Raw, " +
                    "así que la puntería dentro del juego no cambia, pero tu memoria muscular queda consistente. Se aplica al instante.",
                    Risk.Seguro, "Medio", true, false,
                    RegSet.S(HKCU, @"Control Panel\Mouse", "MouseSpeed", "0"),
                    RegSet.S(HKCU, @"Control Panel\Mouse", "MouseThreshold1", "0"),
                    RegSet.S(HKCU, @"Control Panel\Mouse", "MouseThreshold2", "0"));
                Action<Ctx> baseApply = t.Apply;
                t.Apply = ctx => { baseApply(ctx); ApplyMouseLive(); };
                t.AfterRevert = ApplyMouseLive;
                L.Add(t);
            }

            L.Add(RegTweak("accessibility-keys", CatInput, "Desactivar atajos de Teclas especiales / filtro",
                "Evita que pulsar Shift 5 veces (o mantenerlo) abra la ventana de Teclas especiales o Teclas de filtro en mitad de una partida.",
                Risk.Seguro, "Bajo", true, false,
                RegSet.S(HKCU, @"Control Panel\Accessibility\StickyKeys", "Flags", "506"),
                RegSet.S(HKCU, @"Control Panel\Accessibility\Keyboard Response", "Flags", "122"),
                RegSet.S(HKCU, @"Control Panel\Accessibility\ToggleKeys", "Flags", "58")));

            {
                Tweak t = Make("usb-power", CatInput, "USB/HID: no permitir apagar dispositivos para ahorrar energía",
                    "Desmarca 'Permitir que el equipo apague este dispositivo' en concentradores USB, mouse, teclado y headset (Administrador de dispositivos). " +
                    "Evita micro-cortes o despertares lentos de periféricos. Si desconectas y reconectas un dispositivo, Windows puede reactivarlo: vuelve a aplicar." +
                    (env.Hw.IsLaptop ? " En un portátil gasta algo más de batería." : ""),
                    Risk.Seguro, "Bajo", true, false);
                t.Check = () =>
                {
                    List<DevicePower.Entry> l = DevicePower.List(DevicePower.IsInputPath);
                    if (l.Count == 0) return TweakState.Unknown;
                    int on = 0;
                    foreach (DevicePower.Entry e in l) if (e.AllowTurnOff) on++;
                    return on == 0 ? TweakState.Applied : (on == l.Count ? TweakState.NotApplied : TweakState.Partial);
                };
                t.Apply = ctx =>
                {
                    List<DevicePower.Entry> l = DevicePower.List(DevicePower.IsInputPath);
                    if (l.Count == 0) { ctx.Warn("No se pudo leer la energía de los dispositivos (se requiere administrador)"); return; }
                    foreach (DevicePower.Entry e in l)
                    {
                        if (!e.AllowTurnOff) continue;
                        ctx.Record("wmipower", e.Instance, e.Instance, true, "True", null);
                        string err = DevicePower.SetAllowTurnOff(e.Instance, false);
                        if (err != null) ctx.Warn("No se pudo cambiar {0}: {1}", e.Instance, err);
                    }
                };
                L.Add(t);
            }

            {
                Tweak t = RegTweak("keyboard-repeat", CatInput, "Repetición de teclado más rápida",
                    "Retraso de repetición mínimo y velocidad máxima. OJO: no reduce la latencia de la primera pulsación (eso es un mito); " +
                    "solo hace que una tecla mantenida se repita antes. Cuestión de gusto.",
                    Risk.Seguro, "Bajo", false, false,
                    RegSet.S(HKCU, @"Control Panel\Keyboard", "KeyboardDelay", "0"),
                    RegSet.S(HKCU, @"Control Panel\Keyboard", "KeyboardSpeed", "31"));
                Action<Ctx> baseApply = t.Apply;
                t.Apply = ctx => { baseApply(ctx); ApplyKeyboardLive(); };
                t.AfterRevert = ApplyKeyboardLive;
                L.Add(t);
            }

            // ================================================================ RED
            {
                Tweak t = Make("nic-power", CatRed, "Tarjeta de red sin ahorro de energía",
                    "Desmarca 'Permitir que el equipo apague este dispositivo' (PnPCapabilities = 24) y desactiva Energy Efficient Ethernet / Green Ethernet / " +
                    "Gigabit Lite / Power Saving si tu driver los expone. Evita que el enlace entre en reposo entre paquetes. " +
                    "La red se reinicia unos segundos al aplicar." + (env.Hw.IsLaptop ? " En un portátil gasta algo más de batería." : ""),
                    Risk.Seguro, "Bajo", true, false);
                t.Unavailable = () => env.Nic == null ? "no se detectó un adaptador de red físico activo" : null;
                t.Check = () =>
                {
                    NicInfo n = env.Nic;
                    uint? pnp = Reg.GetDword(HKLM, n.ClassKey, "PnPCapabilities");
                    if (!pnp.HasValue || pnp.Value != 24) return TweakState.NotApplied;
                    foreach (string kw in NicPowerKeywords)
                    {
                        if (Nic.Supports(n, kw) && Reg.GetString(HKLM, n.ClassKey, kw) != "0") return TweakState.Partial;
                    }
                    return TweakState.Applied;
                };
                t.Apply = ctx =>
                {
                    NicInfo n = env.Nic;
                    ctx.Record("nicrestart", n.Guid, "reinicio", true, null, null);
                    ctx.SetDword(HKLM, n.ClassKey, "PnPCapabilities", 24);
                    foreach (string kw in NicPowerKeywords)
                    {
                        if (Nic.Supports(n, kw)) { ctx.SetString(HKLM, n.ClassKey, kw, "0"); ctx.Log("{0} = 0", kw); }
                    }
                    Nic.Restart(n);
                };
                L.Add(t);
            }

            {
                Tweak t = Make("nic-intmod", CatRed, "Tarjeta de red: Interrupt Moderation desactivado",
                    "La tarjeta avisa a la CPU de cada paquete en vez de agruparlos: latencia de red mínima a cambio de algunas interrupciones más " +
                    "(irrelevante en un procesador moderno con el tráfico de un juego). Mejora de microsegundos, no milisegundos. La red se reinicia unos segundos.",
                    Risk.Moderado, "Bajo", true, false);
                t.Unavailable = () =>
                {
                    if (env.Nic == null) return "no se detectó un adaptador de red físico activo";
                    return Nic.Supports(env.Nic, "*InterruptModeration") ? null : "el driver no expone Interrupt Moderation";
                };
                t.Check = () => Reg.GetString(HKLM, env.Nic.ClassKey, "*InterruptModeration") == "0" ? TweakState.Applied : TweakState.NotApplied;
                t.Apply = ctx =>
                {
                    ctx.Record("nicrestart", env.Nic.Guid, "reinicio", true, null, null);
                    ctx.SetString(HKLM, env.Nic.ClassKey, "*InterruptModeration", "0");
                    Nic.Restart(env.Nic);
                };
                L.Add(t);
            }

            L.Add(RegTweak("delivery-opt", CatRed, "Windows Update sin P2P (no subir actualizaciones a otros PCs)",
                "Optimización de distribución solo descarga de Microsoft (DODownloadMode = 0): Windows deja de usar tu subida para compartir " +
                "actualizaciones con otros equipos de Internet o tu red. Windows Update sigue funcionando normal.",
                Risk.Seguro, "Bajo", true, false,
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0)));

            {
                Tweak t = Make("qos-games", CatRed, "QoS: marcar tráfico de Fortnite y Valorant (DSCP 46)",
                    "Crea políticas QoS que marcan los paquetes de los juegos como prioritarios. SOLO sirve si tu router respeta DSCP (muchos routers " +
                    "domésticos y los ISP lo ignoran). No hace daño. Requiere reiniciar. Para bajar el ping bajo carga, lo más efectivo es activar SQM/QoS en el router.",
                    Risk.Seguro, "Bajo", false, true);
                string qroot = @"SOFTWARE\Policies\Microsoft\Windows\QoS";
                string[] names = { AppInfo.Name + "-Fortnite", AppInfo.Name + "-Valorant" };
                // Hasta la versión 3.3.1 estas directivas llevaban el nombre anterior del programa: marcan lo mismo y siguen valiendo.
                string[] oldNames = { AppInfo.LegacyName + "-Fortnite", AppInfo.LegacyName + "-Valorant" };
                string[] exes = { Games.FortniteExe, Games.ValorantExe };
                Func<string, bool> marks = name => Reg.Matches(HKLM, qroot + "\\" + name, "DSCP Value", "46", RegistryValueKind.String);
                t.Unavailable = () => (env.FortniteExe == null && env.ValorantExe == null) ? "ni Fortnite ni Valorant están instalados" : null;
                t.Check = () =>
                {
                    for (int i = 0; i < names.Length; i++)
                        if (!marks(names[i]) && !marks(oldNames[i])) return TweakState.NotApplied;
                    return TweakState.Applied;
                };
                t.Apply = ctx =>
                {
                    ctx.TrackNewKey(HKLM, qroot);
                    for (int i = 0; i < names.Length; i++)
                    {
                        string k = qroot + "\\" + names[i];
                        ctx.TrackNewKey(HKLM, k);
                        for (int v = 0; v < QosPolicy.Length; v += 2) ctx.SetString(HKLM, k, QosPolicy[v], QosPolicy[v + 1] ?? exes[i]);
                    }
                    ctx.TrackNewKey(HKLM, @"SYSTEM\CurrentControlSet\Services\Tcpip\QoS");
                    ctx.SetString(HKLM, @"SYSTEM\CurrentControlSet\Services\Tcpip\QoS", "Do not use NLA", "1");
                };
                L.Add(t);
            }

            // ================================================================ SERVICIOS Y SEGUNDO PLANO
            {
                Tweak t = Make("telemetry", CatServ, "Telemetría de Windows al mínimo",
                    "Desactiva los servicios DiagTrack y dmwappushservice, fija la telemetría en 'Requerida' (en Windows Home 0 equivale a 1) y " +
                    "deshabilita las tareas programadas de recopilación (Compatibility Appraiser, CEIP, DiskDiagnostic, Feedback). Estas tareas " +
                    "provocan picos de CPU y disco en momentos aleatorios. No afecta a Windows Update ni a la Store.",
                    Risk.Seguro, "Medio", true, false);
                t.Check = () =>
                {
                    bool svc = !Services.Exists("DiagTrack") || Services.GetStart("DiagTrack") == 4;
                    bool pol = Reg.Matches(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 1, RegistryValueKind.DWord);
                    bool? appraiser = Tasks.IsEnabled(TelemetryTasks[0]);
                    bool tasks = !appraiser.HasValue || !appraiser.Value;
                    if (svc && pol && tasks) return TweakState.Applied;
                    return (svc || pol || tasks) ? TweakState.Partial : TweakState.NotApplied;
                };
                t.Apply = ctx =>
                {
                    ctx.SetService("DiagTrack", "disabled", true);
                    ctx.SetService("dmwappushservice", "disabled", true);
                    ctx.TrackNewKey(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection");
                    ctx.SetDword(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 1);
                    foreach (string task in TelemetryTasks) ctx.SetTask(task, false);
                };
                L.Add(t);
            }

            {
                Tweak t = Make("services-extra", CatServ, "Servicios innecesarios fuera",
                    "Mapas sin conexión (MapsBroker) y Modo demo de tienda (RetailDemo) se deshabilitan; Seguimiento de vínculos distribuidos (TrkWks) pasa a Manual. " +
                    "No toca Xbox, Store, Windows Update, audio, red, SysMain" + (env.Hw.HasHdd ? " (tienes un disco duro y lo aprovecha)" : "") + " ni anti-cheats.",
                    Risk.Seguro, "Bajo", true, false);
                t.Check = () =>
                {
                    bool a = !Services.Exists("MapsBroker") || Services.GetStart("MapsBroker") == 4;
                    bool b = !Services.Exists("RetailDemo") || Services.GetStart("RetailDemo") == 4;
                    bool c = !Services.Exists("TrkWks") || Services.GetStart("TrkWks") >= 3;
                    if (a && b && c) return TweakState.Applied;
                    return (a || b || c) ? TweakState.Partial : TweakState.NotApplied;
                };
                t.Apply = ctx =>
                {
                    ctx.SetService("MapsBroker", "disabled", true);
                    ctx.SetService("RetailDemo", "disabled", true);
                    ctx.SetService("TrkWks", "demand", false);
                };
                L.Add(t);
            }

            L.Add(RegTweak("suggestions", CatServ, "Sin anuncios, sugerencias ni apps instaladas solas",
                "Desactiva las sugerencias del menú Inicio, la instalación silenciosa de apps promocionadas (Candy Crush, etc.), consejos, el ID de publicidad, " +
                "la búsqueda web de Bing en Inicio y el historial de actividad. Menos procesos y descargas en segundo plano.",
                Risk.Seguro, "Bajo", true, false,
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SilentInstalledAppsEnabled", 0),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SystemPaneSuggestionsEnabled", 0),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SoftLandingEnabled", 0),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "PreInstalledAppsEnabled", 0),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "OemPreInstalledAppsEnabled", 0),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338388Enabled", 0),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338389Enabled", 0),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-353694Enabled", 0),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-353696Enabled", 0),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 0),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\Search", "CortanaConsent", 0),
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", 0),
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0),
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities", 0)));

            L.Add(RegTweak("bg-apps", CatServ, "Bloquear apps de la Store en segundo plano",
                "Impide que las apps de la Microsoft Store (Mail, Tiempo, Xbox, etc.) se ejecuten en segundo plano. Algunas dejarán de enviar notificaciones " +
                "hasta que las abras. No afecta a Fortnite/Valorant ni a programas clásicos.",
                Risk.Moderado, "Bajo", false, false,
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle", 0),
                // Windows 11 ya no tiene el interruptor general: la directiva es lo único que lo aplica a todas las apps.
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 2)));

            L.Add(RegTweak("edge-bg", CatServ, "Edge y Chrome sin ejecutarse en segundo plano",
                "Desactiva el 'Aumento de inicio' de Edge y el modo en segundo plano de Edge y Chrome (siguen abiertos tras cerrar la ventana). " +
                "Efecto secundario: los navegadores mostrarán 'Administrado por tu organización' porque se usa una política. Al revertir desaparece.",
                Risk.Seguro, "Bajo", false, false,
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0),
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0),
                RegSet.D(HKLM, @"SOFTWARE\Policies\Google\Chrome", "BackgroundModeEnabled", 0)));

            {
                Tweak t = Make("wsearch", CatServ, "Desactivar la indexación de Windows Search",
                    "Detiene el indexador de archivos (picos de disco y CPU, sobre todo con discos duros). Desventaja: la búsqueda de contenido dentro de archivos " +
                    "y en Outlook será más lenta. La búsqueda de apps en Inicio sigue funcionando.",
                    Risk.Moderado, "Bajo", false, false);
                t.Check = () => (!Services.Exists("WSearch") || Services.GetStart("WSearch") == 4) ? TweakState.Applied : TweakState.NotApplied;
                t.Apply = ctx => ctx.SetService("WSearch", "disabled", true);
                L.Add(t);
            }

            {
                Tweak t = Make("spooler", CatServ, "Desactivar la cola de impresión (solo sin impresora)",
                    "Deshabilita el servicio Spooler. Úsalo SOLO si no imprimes ni usas 'Imprimir a PDF'.",
                    Risk.Moderado, "Bajo", false, false);
                t.Check = () => (!Services.Exists("Spooler") || Services.GetStart("Spooler") == 4) ? TweakState.Applied : TweakState.NotApplied;
                t.Apply = ctx => ctx.SetService("Spooler", "disabled", true);
                L.Add(t);
            }

            {
                Tweak t = Make("mem-compression", CatServ, "Desactivar la compresión de memoria",
                    "Con " + (env.RamBytes / (1L << 30)) + " GB de RAM rara vez hace falta comprimir memoria; al desactivarla la CPU no gasta ciclos comprimiendo/descomprimiendo " +
                    "cuando tienes muchos programas abiertos. Mejora pequeña. Requiere reiniciar.",
                    Risk.Moderado, "Bajo", false, true);
                t.Unavailable = () => (env.RamBytes > 0 && env.RamBytes < 24L * (1L << 30)) ? "recomendado solo con 24 GB de RAM o más" : null;
                t.Check = () =>
                {
                    bool? on = MemoryOps.MemoryCompressionEnabled();
                    if (!on.HasValue) return TweakState.Unknown;
                    return on.Value ? TweakState.NotApplied : TweakState.Applied;
                };
                t.Apply = ctx =>
                {
                    bool? on = MemoryOps.MemoryCompressionEnabled();
                    if (on.HasValue && !on.Value) return;
                    ctx.Record("mmagent", null, "MemoryCompression", true, "True", null);
                    ShellResult r = Shell.PowerShell("Disable-MMAgent -MemoryCompression", 120000);
                    if (!r.Ok) ctx.Warn("Disable-MMAgent: {0}", r.Error.Trim());
                };
                L.Add(t);
            }

            L.Add(RegTweak("fast-startup", CatServ, "Desactivar el Inicio rápido",
                "Con Inicio rápido, 'Apagar' en realidad hiberna el kernel y los drivers arrastran su estado de un día a otro. Desactivarlo hace que cada " +
                "encendido sea limpio (útil si notas que el PC rinde peor tras días sin reiniciar). El arranque tarda unos segundos más en un NVMe.",
                Risk.Seguro, "Bajo", false, false,
                RegSet.D(HKLM, @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled", 0)));

            // ================================================================ JUEGOS
            {
                Tweak t = Make("fortnite-ini", CatJuegos, "Fortnite: pantalla completa, sin VSync ni desenfoque",
                    "Edita GameUserSettings.ini (con copia de seguridad): modo Pantalla completa, VSync desactivado y desenfoque de movimiento desactivado. " +
                    "Si estabas en modo ventana, la resolución pasa a la nativa del monitor principal. No toca calidad gráfica, Reflex, límite de FPS ni " +
                    "resolución 3D. Cierra Fortnite antes de aplicar. No marca el archivo como solo lectura (Epic indica que eso impide guardar ajustes).",
                    Risk.Seguro, "Medio", true, false);
                string ini = GameLocator.FortniteIni();
                t.Game = "fortnite";
                t.Short = "Pantalla completa, sin VSync ni desenfoque";
                t.NeedsClosed = new[] { Games.FortniteExe };
                GameInfo fortnite = null;
                if (env.Games != null) foreach (GameInfo gi in env.Games) if (gi.Def.Key == "fortnite") fortnite = gi;
                t.Unavailable = () =>
                {
                    // Tras desinstalar el juego desde TweakLedger, su archivo de ajustes sigue en el disco: ya no se ofrece.
                    if (fortnite != null && !fortnite.Installed) return "Fortnite no está instalado";
                    return File.Exists(ini) ? null : "no se encontró la configuración de Fortnite (abre el juego una vez)";
                };
                t.Check = () =>
                {
                    bool fs = IniFile.Get(ini, FortniteSection, "FullscreenMode") == "0";
                    bool vs = string.Equals(IniFile.Get(ini, FortniteSection, "bUseVSync"), "False", StringComparison.OrdinalIgnoreCase);
                    bool mb = string.Equals(IniFile.Get(ini, FortniteSection, "bMotionBlur"), "False", StringComparison.OrdinalIgnoreCase);
                    if (fs && vs && mb) return TweakState.Applied;
                    return (fs || vs || mb) ? TweakState.Partial : TweakState.NotApplied;
                };
                t.Preview = () =>
                {
                    // Lo que hay ahora en el archivo y lo que quedaría (la página del juego lo enseña como tabla).
                    List<string[]> rows = new List<string[]>();
                    if (!File.Exists(ini)) return rows;
                    string mode = IniFile.Get(ini, FortniteSection, "FullscreenMode");
                    string vsync = IniFile.Get(ini, FortniteSection, "bUseVSync");
                    string blur = IniFile.Get(ini, FortniteSection, "bMotionBlur");
                    rows.Add(new[] { "Modo de pantalla", FortniteMode(mode), mode == "0" ? null : "Pantalla completa" });
                    rows.Add(new[] { "VSync", IniSwitch(vsync), IniIsOff(vsync) ? null : "Desactivado" });
                    rows.Add(new[] { "Desenfoque de movimiento", IniSwitch(blur), IniIsOff(blur) ? null : "Desactivado" });
                    return rows;
                };
                t.Apply = ctx =>
                {
                    if (IsRunning(Games.FortniteExe)) throw new InvalidOperationException("Fortnite está abierto: ciérralo y vuelve a aplicar.");
                    // Hay quien marca este archivo como solo lectura: se dice antes de anotar nada en el diario, que si no
                    // quedaría con una copia que tampoco se podría devolver.
                    string whyLocked = ConfigDoc.WhyNotWritable(ini);
                    if (whyLocked != null) { ctx.Warn("{0}", whyLocked); return; }
                    ctx.BackupFile(ini);
                    Dictionary<string, string> v = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    v["bUseVSync"] = "False";
                    v["bMotionBlur"] = "False";
                    string cur = IniFile.Get(ini, FortniteSection, "FullscreenMode");
                    if (cur != "0" && env.PrimaryW > 0 && env.PrimaryH > 0)
                    {
                        string w = env.PrimaryW.ToString(CultureInfo.InvariantCulture), h = env.PrimaryH.ToString(CultureInfo.InvariantCulture);
                        v["ResolutionSizeX"] = w; v["ResolutionSizeY"] = h;
                        v["LastUserConfirmedResolutionSizeX"] = w; v["LastUserConfirmedResolutionSizeY"] = h;
                    }
                    v["FullscreenMode"] = "0";
                    v["LastConfirmedFullscreenMode"] = "0";
                    v["PreferredFullscreenMode"] = "0";
                    IniFile.Set(ini, FortniteSection, v);
                    ctx.Log("GameUserSettings.ini actualizado");
                };
                L.Add(t);
            }

            // Perfiles por juego: archivo de ajustes, perfil de NVIDIA y prioridad de CPU de cada juego conocido (página Juegos).
            L.AddRange(GameProfiles.Tweaks(env));

            // Abrir TweakLedger con Windows (Game Boost automático): no se lista en Optimizar, lo maneja la casilla de la página Game Boost.
            L.Add(BoostAuto.AutostartTweak());

            // ================================================================ AVANZADO (A/B)
            {
                Tweak t = Make("bcd-timers", CatAvz, "Relojes del sistema por defecto (quitar useplatformclock/useplatformtick)",
                    "Si alguna guía antigua forzó el HPET (useplatformclock) o el tick de plataforma (useplatformtick), se eliminan: forzar HPET hace cada " +
                    "lectura de tiempo ~30 veces más lenta y useplatformtick se asocia a más input lag. Si no están puestos, no se cambia nada. Requiere reiniciar.",
                    Risk.Seguro, "Medio", true, true);
                t.Check = () =>
                {
                    bool ok;
                    Dictionary<string, string> b = Bcd.Current(out ok);
                    if (!ok) return TweakState.Unknown;
                    string v1, v2;
                    bool bad1 = b.TryGetValue("useplatformclock", out v1) && Bcd.IsYes(v1);
                    bool bad2 = b.TryGetValue("useplatformtick", out v2) && Bcd.IsYes(v2);
                    return (bad1 || bad2) ? TweakState.NotApplied : TweakState.Applied;
                };
                t.Apply = ctx =>
                {
                    ctx.BcdDelete("useplatformclock");
                    ctx.BcdDelete("useplatformtick");
                };
                L.Add(t);
            }

            {
                Tweak t = Make("bcd-dynamictick", CatAvz, "Desactivar el tick dinámico (disabledynamictick)",
                    "El temporizador del kernel deja de 'dormir' entre ticks. Algunos usuarios reportan frametimes más estables; no hay pruebas controladas " +
                    "y sube el consumo en reposo. Pruébalo y compara con PresentMon/CapFrameX. Requiere reiniciar.",
                    Risk.Avanzado, "Bajo", false, true);
                t.Check = () =>
                {
                    bool ok;
                    Dictionary<string, string> b = Bcd.Current(out ok);
                    if (!ok) return TweakState.Unknown;
                    string v;
                    return (b.TryGetValue("disabledynamictick", out v) && Bcd.IsYes(v)) ? TweakState.Applied : TweakState.NotApplied;
                };
                t.Apply = ctx => ctx.BcdSet("disabledynamictick", "yes");
                L.Add(t);
            }

            L.Add(RegTweak("prio-sep", CatAvz, "Cuántos de CPU fijos (Win32PrioritySeparation = 0x2A)",
                "Por defecto Windows usa 0x2 (equivale a 0x26: cuántos cortos y variables, 3:1 para el primer plano). 0x2A usa cuántos cortos FIJOS " +
                "con impulso de prioridad al primer plano. Algunos jugadores notan frametimes más parejos; no hay mediciones serias. Se aplica al instante.",
                Risk.Moderado, "Bajo", false, false,
                RegSet.D(HKLM, @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 0x2A)));

            {
                Tweak t = RegTweak("hags", CatAvz, "Programación de GPU acelerada por hardware (HAGS)",
                    "Activa HAGS. El efecto medido es de ±1-3% según el juego y la gráfica: compáralo activado y desactivado. " +
                    "La generación de fotogramas de DLSS 3 lo necesita activado. Requiere reiniciar.",
                    Risk.Moderado, "Bajo", false, true,
                    RegSet.D(HKLM, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2));
                t.Unavailable = () => (env.Hw.OsBuild > 0 && env.Hw.OsBuild < 19041) ? "necesita Windows 10 versión 2004 o posterior" : null;
                L.Add(t);
            }

            {
                Tweak t = NvTweak(env, "nv-power", CatAvz, "NVIDIA: modo de energía 'Máximo rendimiento' (global)",
                    "La GPU no baja frecuencias mientras haya cualquier app 3D abierta: más consumo, calor y ruido también en el escritorio. Las pruebas publicadas " +
                    "no muestran diferencia de FPS; NVIDIA lo describe como una opción para quien quiere recortar hasta el último milisegundo. En los juegos con " +
                    "NVIDIA Reflex, 'Activado + Impulso' ya hace lo mismo solo mientras juegas. Solo para sobremesa.",
                    Risk.Moderado, "Bajo", false, 0.0, GpuSettings.NvPowerMode, GpuSettings.NvPowerPreferMax);
                Func<string> baseWhy = t.Unavailable;
                t.Unavailable = () => env.Hw.IsLaptop ? "en un portátil dispara el consumo y la temperatura" : baseWhy();
                L.Add(t);
            }

            {
                Tweak t = Make("msi-gpu", CatAvz, "Modo MSI para la tarjeta gráfica",
                    "Interrupciones por mensaje (MSI) en vez de por línea para la GPU. Los drivers de NVIDIA y AMD suelen activarlo solos; si ya está activo no se cambia. " +
                    "Una reinstalación del driver puede revertirlo. Requiere reiniciar.",
                    Risk.Moderado, "Bajo", false, true);
                t.Unavailable = () => env.GpuPnpIds.Count == 0 ? "no se detectó GPU PCI" : null;
                t.Check = () =>
                {
                    foreach (string pnp in env.GpuPnpIds)
                        if (Reg.GetDword(HKLM, MsiKey(pnp), "MSISupported") != 1) return TweakState.NotApplied;
                    return TweakState.Applied;
                };
                t.Apply = ctx =>
                {
                    foreach (string pnp in env.GpuPnpIds)
                    {
                        if (Reg.GetDword(HKLM, MsiKey(pnp), "MSISupported") == 1) continue;
                        ctx.TrackNewKey(HKLM, MsiKey(pnp));
                        ctx.SetDword(HKLM, MsiKey(pnp), "MSISupported", 1);
                    }
                };
                L.Add(t);
            }

            {
                Tweak t = Make("msi-nic", CatAvz, "Modo MSI para la tarjeta de red",
                    "Interrupciones por mensaje para el adaptador de red. Los drivers oficiales de Realtek/Intel ya lo activan; con el driver genérico puede " +
                    "estar apagado. Si tras reiniciar no tienes red, revierte esta optimización desde TweakLedger (no necesita Internet). Requiere reiniciar.",
                    Risk.Avanzado, "Bajo", false, true);
                t.Unavailable = () => (env.Nic == null || string.IsNullOrEmpty(env.Nic.PnpId) || !env.Nic.PnpId.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase))
                    ? "no se detectó una tarjeta de red PCI" : null;
                t.Check = () => Reg.GetDword(HKLM, MsiKey(env.Nic.PnpId), "MSISupported") == 1 ? TweakState.Applied : TweakState.NotApplied;
                t.Apply = ctx =>
                {
                    ctx.TrackNewKey(HKLM, MsiKey(env.Nic.PnpId));
                    ctx.SetDword(HKLM, MsiKey(env.Nic.PnpId), "MSISupported", 1);
                };
                L.Add(t);
            }

            // "Deshabilitar optimizaciones de pantalla completa" no es un ajuste general: va por juego (página Juegos) y lo crea
            // GameProfiles.Tweaks con FullscreenOpt. Solo se ofrece en los juegos que usan DirectX 10 u 11; en los que solo usan
            // DirectX 12 no tiene efecto. Lo que Riot no admite es el modo de compatibilidad con otra versión de Windows, no esta casilla.

            // La prioridad de CPU de cada juego (prio-fortnite, prio-valorant y las de los demás juegos) la crea GameProfiles.Tweaks.

            // ================================================================ AÑADIDOS EN LA 2.1
            // Lo que tiene respaldo de las funciones de WinUtil y de otros optimizadores, adaptado a este catálogo.
            {
                Tweak t = Make("services-manual", CatServ, "Servicios poco usados en manual",
                    "Pone en inicio manual " + RareServices.Length + " servicios que casi nadie usa en un PC de juegos: fax, escáneres y cámaras (WIA), tarjetas inteligentes, " +
                    "sensores, pagos NFC, zona wifi, control parental, telefonía y uso compartido multimedia. En manual no se pierden: Windows los inicia si un programa " +
                    "o un dispositivo los pide. En un Windows actual casi todos ya están en manual y parados, así que el efecto es pequeño; sirve sobre todo para " +
                    "devolverlos a manual cuando una actualización o un programa los deja en automático. No toca Xbox, Store, audio, red, Bluetooth, impresión ni anti-cheats.",
                    Risk.Seguro, "Bajo", false, false);
                t.Check = () =>
                {
                    int exist = 0, ok = 0;
                    foreach (string s in RareServices)
                    {
                        if (!Services.Exists(s)) continue;
                        exist++;
                        if (Services.GetStart(s) >= 3) ok++;
                    }
                    if (exist == 0 || ok == exist) return TweakState.Applied;
                    return ok > 0 ? TweakState.Partial : TweakState.NotApplied;
                };
                t.Apply = ctx =>
                {
                    foreach (string s in RareServices)
                    {
                        if (!Services.Exists(s) || Services.GetStart(s) >= 3) continue;      // ya está en manual o deshabilitado: no se toca
                        ctx.SetService(s, "demand", false);
                    }
                };
                L.Add(t);
            }

            {
                Tweak t = Make("wpbt-off", CatServ, "Bloquear programas que instala la BIOS (WPBT)",
                    "Algunas placas y portátiles guardan un programa en la BIOS y Windows lo ejecuta en cada arranque (tabla WPBT): así reaparecen instaladores como " +
                    "Armoury Crate de ASUS aunque los desinstales. Este ajuste hace que Windows ignore esa tabla." +
                    (Services.Exists(AsusStub) ? " En tu PC la BIOS instala así el servicio AsusUpdateCheck, que arranca con Windows; también se deshabilita." : "") +
                    " No afecta a los drivers ni a las actualizaciones de la BIOS.",
                    Risk.Seguro, "Bajo", false, true);
                t.Check = () =>
                {
                    bool reg = Reg.Matches(HKLM, @"SYSTEM\CurrentControlSet\Control\Session Manager", "DisableWpbtExecution", 1, RegistryValueKind.DWord);
                    if (!Services.Exists(AsusStub)) return reg ? TweakState.Applied : TweakState.NotApplied;
                    bool svc = Services.GetStart(AsusStub) == 4;
                    if (reg && svc) return TweakState.Applied;
                    return (reg || svc) ? TweakState.Partial : TweakState.NotApplied;
                };
                t.Apply = ctx =>
                {
                    ctx.SetDword(HKLM, @"SYSTEM\CurrentControlSet\Control\Session Manager", "DisableWpbtExecution", 1);
                    if (Services.Exists(AsusStub)) ctx.SetService(AsusStub, "disabled", true);
                };
                L.Add(t);
            }

            L.Add(RegTweak("device-apps-off", CatServ, "Sin apps instaladas solas al conectar dispositivos",
                "Al enchufar un mouse, un teclado, un monitor o una impresora, Windows puede descargar e instalar por su cuenta el programa del fabricante " +
                "(Razer Synapse, Armoury Crate, utilidades de impresora). Este ajuste lo impide: el dispositivo funciona con su driver y tú decides qué programa instalar. " +
                "Efecto secundario: 'Dispositivos e impresoras' muestra iconos genéricos.",
                Risk.Seguro, "Bajo", false, false,
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\Device Metadata", "PreventDeviceMetadataFromNetwork", 1),
                RegSet.D(HKLM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Device Installer", "DisableCoInstallers", 1)));

            L.Add(RegTweak("location-off", CatServ, "Desactivar la ubicación",
                "Apaga la ubicación de Windows para todas las apps y la actualización automática de mapas. Desventajas: El Tiempo y Mapas no sabrán dónde estás, " +
                "'Encontrar mi dispositivo' deja de funcionar y la Luz nocturna no puede seguir el horario del atardecer.",
                Risk.Moderado, "Bajo", false, false,
                RegSet.S(HKLM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value", "Deny"),
                RegSet.D(HKLM, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Sensor\Overrides\{BFA794E4-F964-4FDB-90F6-51056BFE4B44}", "SensorPermissionState", 0),
                RegSet.D(HKLM, @"SYSTEM\Maps", "AutoUpdateEnabled", 0)));

            L.Add(RegTweak("copilot-off", CatWin, "Desactivar Copilot y la IA de Windows",
                "Aplica las políticas de Microsoft que apagan Copilot, Recall (las capturas periódicas de pantalla de Windows 11), 'Click to Do' y las funciones de IA " +
                "de Paint y del Bloc de notas. En Windows 10 solo afecta al botón de Copilot; sirve sobre todo si actualizas a Windows 11. " +
                "Para quitar la app Copilot usa la página Apps.",
                Risk.Seguro, "Bajo", false, false,
                RegSet.D(HKCU, @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1),
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1),
                RegSet.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowCopilotButton", 0),
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1),
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "AllowRecallEnablement", 0),
                RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableClickToDo", 1),
                RegSet.D(HKLM, @"SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures", 1),
                RegSet.D(HKLM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableCocreator", 1),
                RegSet.D(HKLM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableGenerativeFill", 1),
                RegSet.D(HKLM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Paint", "DisableImageCreator", 1)));

            {
                const string EdgeKey = @"SOFTWARE\Policies\Microsoft\Edge";
                Tweak t = RegTweak("edge-extras-off", CatServ, "Edge sin funciones extra",
                    "Apaga en Edge el asistente de compras, Colecciones, la barra lateral con Copilot, Recompensas, las recomendaciones, los avisos para hacerlo el navegador " +
                    "predeterminado y el envío de datos de diagnóstico. Para navegar funciona igual. Como usa políticas, Edge mostrará 'Administrado por tu organización'; " +
                    "al revertir desaparece.",
                    Risk.Seguro, "Bajo", false, false,
                    RegSet.D(HKLM, EdgeKey, "EdgeShoppingAssistantEnabled", 0),
                    RegSet.D(HKLM, EdgeKey, "EdgeCollectionsEnabled", 0),
                    RegSet.D(HKLM, EdgeKey, "HubsSidebarEnabled", 0),
                    RegSet.D(HKLM, EdgeKey, "ShowMicrosoftRewards", 0),
                    RegSet.D(HKLM, EdgeKey, "ShowRecommendationsEnabled", 0),
                    RegSet.D(HKLM, EdgeKey, "DefaultBrowserSettingsCampaignEnabled", 0),
                    RegSet.D(HKLM, EdgeKey, "MicrosoftEdgeInsiderPromotionEnabled", 0),
                    RegSet.D(HKLM, EdgeKey, "WebWidgetAllowed", 0),
                    RegSet.D(HKLM, EdgeKey, "EdgeAssetDeliveryServiceEnabled", 0),
                    RegSet.D(HKLM, EdgeKey, "WalletDonationEnabled", 0),
                    RegSet.D(HKLM, EdgeKey, "AlternateErrorPagesEnabled", 0),
                    RegSet.D(HKLM, EdgeKey, "PersonalizationReportingEnabled", 0),
                    RegSet.D(HKLM, EdgeKey, "UserFeedbackAllowed", 0),
                    RegSet.D(HKLM, EdgeKey, "DiagnosticData", 0),
                    RegSet.D(HKLM, EdgeKey, "HideFirstRunExperience", 1),
                    RegSet.D(HKLM, @"SOFTWARE\Policies\Microsoft\EdgeUpdate", "CreateDesktopShortcutDefault", 0));
                t.Unavailable = () => EdgeInstalled() ? null : "Microsoft Edge no está instalado";
                L.Add(t);
            }

            {
                const string BraveKey = @"SOFTWARE\Policies\BraveSoftware\Brave";
                RegSet[] sets =
                {
                    RegSet.D(HKLM, BraveKey, "BraveRewardsDisabled", 1),
                    RegSet.D(HKLM, BraveKey, "BraveWalletDisabled", 1),
                    RegSet.D(HKLM, BraveKey, "BraveVPNDisabled", 1),
                    RegSet.D(HKLM, BraveKey, "BraveAIChatEnabled", 0),
                    RegSet.D(HKLM, BraveKey, "BraveNewsDisabled", 1),
                    RegSet.D(HKLM, BraveKey, "BraveTalkDisabled", 1),
                    RegSet.D(HKLM, BraveKey, "BraveStatsPingEnabled", 0),
                    RegSet.D(HKLM, BraveKey, "BraveP3AEnabled", 0),
                    RegSet.D(HKLM, BraveKey, "MetricsReportingEnabled", 0)
                };
                Tweak t = Make("brave-extras-off", CatServ, "Brave sin funciones extra",
                    "Apaga en Brave las Recompensas, la cartera de criptomonedas, la VPN de pago, el asistente Leo, Noticias, Talk y el envío de estadísticas. " +
                    "El bloqueo de anuncios y la navegación no cambian. Como usa políticas, Brave mostrará 'Administrado por tu organización'; al revertir desaparece.",
                    Risk.Seguro, "Bajo", false, false);
                t.Unavailable = () => BraveInstalled() ? null : "Brave no está instalado";
                t.Sets = sets;
                t.Check = () => RegSet.StateOf(sets);
                t.Apply = ctx =>
                {
                    ctx.TrackNewKey(HKLM, @"SOFTWARE\Policies\BraveSoftware");
                    ctx.TrackNewKey(HKLM, BraveKey);
                    foreach (RegSet s in sets) s.ApplyTo(ctx);
                };
                L.Add(t);
            }

            {
                // En Windows 11 24H2 hay equipos donde OverlayTestMode por sí solo ya no basta; ahí se añade DisableOverlays
                // (el modo "Fully Disabled" de WinUtil). En versiones anteriores se usa solo el valor que publica NVIDIA.
                bool win24h2 = env.Hw.OsBuild >= 26100;
                List<RegSet> mpo = new List<RegSet>();
                mpo.Add(RegSet.D(HKLM, @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", 5));
                if (win24h2) mpo.Add(RegSet.D(HKLM, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "DisableOverlays", 1));
                L.Add(RegTweak("mpo-off", CatAvz, "Desactivar superposiciones multiplano (MPO)",
                    "MPO deja que la GPU componga varias capas de imagen sin pasar por el escritorio. Con algunos drivers, y sobre todo con dos monitores de distinta " +
                    "frecuencia, puede causar parpadeos, pantallazos negros breves o tirones en ventanas y vídeos. Desactivarlo es el arreglo conocido para esos síntomas, " +
                    "pero quita una vía de baja latencia a los juegos en ventana sin bordes. Actívalo solo si tienes esos síntomas." +
                    (win24h2 ? " En Windows 11 24H2 se añade el valor DisableOverlays, porque OverlayTestMode por sí solo no siempre basta." : ""),
                    Risk.Moderado, "Bajo", false, true, mpo.ToArray()));
            }

            // ================================================================ OFFICE (se gestiona desde la página Apps)
            {
                Func<string> noOffice = () => Office.Detect().Installed ? null : "Office (Hacer clic y ejecutar) no está instalado";

                Tweak idle = Make(OfficeIdleId, CatOffice, "Office en reposo",
                    "Office sigue funcionando, pero deja de estar siempre en segundo plano: su servicio pasa a iniciarse solo cuando abres Word, Excel o " +
                    "PowerPoint, y se desactivan la tarea que lo vigila, las de funciones conectadas (se ejecutan cada 4 horas) y la telemetría opcional. " +
                    "Las actualizaciones de seguridad se mantienen. Copilot y otras funciones en línea pueden tardar más en actualizarse.",
                    Risk.Seguro, "Bajo", false, false);
                idle.Unavailable = noOffice;
                idle.Check = () => OfficeLevel() == 1 ? TweakState.Applied : TweakState.NotApplied;
                idle.Apply = ctx =>
                {
                    ctx.SetService(Office.ServiceName, "demand", false);
                    foreach (string task in OfficeIdleTasks) ctx.SetTask(task, false);
                    ctx.TrackNewKey(HKCU, @"Software\Policies\Microsoft\office");
                    ctx.TrackNewKey(HKCU, @"Software\Policies\Microsoft\office\common");
                    ctx.TrackNewKey(HKCU, @"Software\Policies\Microsoft\office\common\clienttelemetry");
                    ctx.SetDword(HKCU, @"Software\Policies\Microsoft\office\common\clienttelemetry", "SendTelemetry", 3);
                };
                L.Add(idle);

                Tweak off = Make(OfficeOffId, CatOffice, "Office desactivado",
                    "Detiene y deshabilita el servicio de Office y todas sus tareas programadas: nada de Office se ejecuta. Word, Excel, PowerPoint y el " +
                    "Outlook clásico NO abrirán (error 0x426-0x0) ni se actualizarán hasta que vuelvas a 'Normal' o 'En reposo'. No borra nada: es reversible.",
                    Risk.Moderado, "Bajo", false, false);
                off.Unavailable = noOffice;
                off.Check = () => OfficeLevel() == 2 ? TweakState.Applied : TweakState.NotApplied;
                off.Apply = ctx =>
                {
                    ctx.SetService(Office.ServiceName, "disabled", true);
                    foreach (string task in OfficeIdleTasks) ctx.SetTask(task, false);
                    foreach (string task in OfficeOtherTasks) ctx.SetTask(task, false);
                };
                L.Add(off);
            }

            return L;
        }
    }
}
