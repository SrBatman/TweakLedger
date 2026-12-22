using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using TweakLedger.Core;
using TweakLedger.Tweaks;
using Microsoft.Win32;

namespace TweakLedger
{
    /// <summary>
    /// Modos de linea de comandos:
    ///   --analyze  [archivo]  diagnostico + estado de cada optimizacion (solo lectura)
    ///   --selftest [archivo]  pruebas internas: respaldo/restauracion en una clave de prueba de HKCU,
    ///                         edicion de INI en un archivo temporal y lecturas del sistema (no modifica Windows)
    /// Con --datos [carpeta], cualquiera de ellos usa esa carpeta en lugar de la suya de Archivos de programa para el diario, los ajustes y
    /// el registro: así se prueba una compilación sin tocar los datos reales del equipo.
    /// </summary>
    internal static partial class Cli
    {
        private static void Emit(string outFile, string text)
        {
            File.WriteAllText(outFile, text, new UTF8Encoding(true));
            try
            {
                if (Native.AttachConsole(-1)) Console.WriteLine(Environment.NewLine + text);
            }
            catch { }
        }

        public static int Analyze(string outFile)
        {
            StringBuilder sb = new StringBuilder();
            SystemReport r = Analyzer.Run();
            sb.Append(r.ToText());
            sb.AppendLine();
            sb.AppendLine(Lang.Say("==== Estado de las optimizaciones ({0}) ====", Elevation.IsAdmin() ? "admin" : "sin admin: algunas lecturas pueden salir 'Desconocido'"));
            CatalogEnv env = CatalogEnv.Detect();
            foreach (Tweak t in Catalog.Build(env))
            {
                TweakState st = t.SafeCheck();
                sb.AppendLine("[" + Fmt.Fill(Lang.T(Tweak.StateText(st)), 11) + "] [" + Fmt.Fill(Lang.T(t.Risk.ToString()), 8) + "] " + Lang.T(t.Name) +
                    (t.Recommended ? "  " + Lang.T("(recomendada)") : "") + Why(t, st));
            }
            Emit(outFile, sb.ToString());
            return 0;
        }

        /// <summary>Por qué un ajuste no está disponible, para poner detrás de su nombre. Vacío si lo está.</summary>
        private static string Why(Tweak t, TweakState st) { return st == TweakState.NotAvailable ? "  -> " + Lang.T(t.UnavailableReason()) : ""; }

        // ------------------------------------------------------------------ self-test

        /// <summary>Informe de solo lectura de las gráficas, sus drivers y los ajustes que el driver admite.</summary>
        public static int GpuReport(string outFile)
        {
            try
            {
                Emit(outFile, GpuSettings.Report(HardwareInfo.Detect()));
                return 0;
            }
            catch (Exception ex)
            {
                Logger.Error("Informe de gráficos: {0}", ex.ToString());
                return 1;
            }
        }

        private sealed class TestLog
        {
            public readonly StringBuilder Sb = new StringBuilder();
            public int Fails;

            public void Check(string name, bool ok, string detail)
            {
                Sb.AppendLine((ok ? "PASS  " : "FAIL  ") + name + (string.IsNullOrEmpty(detail) ? "" : "  :: " + detail));
                if (!ok) Fails++;
            }

            public void Info(string text) { Sb.AppendLine("INFO  " + text); }
        }

        public static int SelfTest(string outFile)
        {
            TestLog T = new TestLog();
            T.Sb.AppendLine("TweakLedger self-test " + Fmt.Now() + " (admin=" + Elevation.IsAdmin() + ")");
            T.Sb.AppendLine();

            Run(T, "Respaldo y restauracion del registro", () => TestRegistryBackup(T));
            Run(T, "Traslado de los datos de FrameForge (carpetas temporales; nunca las reales)", () => TestLegacyData(T));
            Run(T, "Protección frente a otras cuentas y programas (carpetas propias en %TEMP%)", () => TestSecurity(T));
            Run(T, "Edicion de INI", () => TestIni(T));
            Run(T, "Funciones auxiliares", () => TestHelpers(T));
            Run(T, "Idiomas (composición de los textos y tablas; no cambia el idioma elegido)", () => TestLang(T));
            Run(T, "Driver AMD (cliente real contra un driver simulado)", () => TestAmd(T));
            Run(T, "Driver AMD de punta a punta (ajuste, proceso auxiliar, diario y reversión)", () => TestAmdEndToEnd(T));
            Run(T, "Medición de FPS", () => TestMeter(T));
            Run(T, "Perfiles por juego (archivo temporal y lecturas)", () => TestGames(T));
            Run(T, "Tarjeta de un juego: pantalla completa, imagen y desinstalación (clave y carpeta propias; no abre ni desinstala nada)", () => TestGameExtras(T));
            Run(T, "Game Boost automático (decisiones y lecturas; no activa nada ni crea tareas)", () => TestBoostAuto(T));
            Run(T, "Equipo (reglas con datos inventados y lecturas; no reinicia nada ni avisa)", () => TestEquipment(T));
            Run(T, "Lecturas del sistema (solo lectura)", () => TestProbes(T));

            T.Sb.AppendLine();
            T.Sb.AppendLine(T.Fails == 0 ? "RESULTADO: TODO OK" : "RESULTADO: " + T.Fails + " FALLO(S)");
            Emit(outFile, T.Sb.ToString());
            return T.Fails == 0 ? 0 : 1;
        }

        private static void Run(TestLog T, string section, Action a)
        {
            T.Sb.AppendLine("== " + section + " ==");
            Stopwatch sw = Stopwatch.StartNew();
            try { a(); }
            catch (Exception ex) { T.Check(section + " (excepcion)", false, ex.ToString()); }
            T.Sb.AppendLine("   (" + sw.ElapsedMilliseconds + " ms)");
            T.Sb.AppendLine();
        }

        private static void TestRegistryBackup(TestLog T)
        {
            const string box = @"Software\TweakLedger-SelfTest";
            const string id = "selftest";
            try
            {
                Backup.Forget(id);
                Reg.Set("HKCU", box, "Existing", "orig", RegistryValueKind.String);
                Reg.SetDword("HKCU", box, "ExistingDword", 0xFFFFFFFF);

                Tweak t = new Tweak();
                t.Id = id;
                t.Name = "SelfTest";
                t.Apply = ctx =>
                {
                    ctx.SetString("HKCU", box, "Existing", "changed");
                    ctx.SetDword("HKCU", box, "ExistingDword", 5);
                    ctx.SetDword("HKCU", box, "NewValue", 1);
                    ctx.SetValue("HKCU", box, "Bin", new byte[] { 1, 2, 3 }, RegistryValueKind.Binary);
                    ctx.TrackNewKey("HKCU", box + @"\NewKey");
                    ctx.SetString("HKCU", box + @"\NewKey", "x", "y");
                    // re-aplicar el mismo valor no debe pisar el original respaldado
                    ctx.SetString("HKCU", box, "Existing", "changed-again");
                };
                RunResult ar = TweakRunner.Apply(t);
                T.Check("Aplicar sin errores", ar.Ok, string.Join("; ", ar.Messages.ToArray()));
                T.Check("Valores cambiados", Reg.GetString("HKCU", box, "Existing") == "changed-again" && Reg.GetDword("HKCU", box, "NewValue") == 1, null);
                T.Check("6 valores respaldados", Backup.EntriesFor(id).Count == 6, "entradas=" + Backup.EntriesFor(id).Count);
                T.Check("Marcado como aplicado", Backup.WasApplied(id), null);

                RunResult rr = Restorer.Revert(id, null);
                T.Check("Revertir sin errores", rr.Ok, string.Join("; ", rr.Messages.ToArray()));
                T.Check("Texto original restaurado", Reg.GetString("HKCU", box, "Existing") == "orig", Reg.GetString("HKCU", box, "Existing"));
                T.Check("DWORD 0xFFFFFFFF restaurado", Reg.GetDword("HKCU", box, "ExistingDword") == 0xFFFFFFFF, Convert.ToString(Reg.GetDword("HKCU", box, "ExistingDword")));
                T.Check("Valores nuevos eliminados", Reg.Get("HKCU", box, "NewValue") == null && Reg.Get("HKCU", box, "Bin") == null, null);
                T.Check("Clave nueva eliminada", !Reg.KeyExists("HKCU", box + @"\NewKey"), null);
                T.Check("Diario limpio", !Backup.HasEntries(id) && !Backup.WasApplied(id), null);
            }
            finally
            {
                Backup.Forget(id);
                using (RegistryKey root = Reg.OpenRoot("HKCU")) root.DeleteSubKeyTree(box, false);
            }
            T.Check("Clave de prueba borrada", !Reg.KeyExists("HKCU", box), null);
        }

        private static void TestIni(TestLog T)
        {
            string path = Path.Combine(Path.GetTempPath(), "tweakledger-selftest-" + Guid.NewGuid().ToString("N") + ".ini");
            try
            {
                string sec = "/Script/FortniteGame.FortGameUserSettings";
                string text = "[" + sec + "]\r\nbUseVSync=True\r\nFullscreenMode=2\r\nsg.ShadowQuality=0\r\n\r\n[D3DRHIPreference]\r\nPreferredFeatureLevel=es31\r\n";
                File.WriteAllText(path, text, Encoding.Unicode); // UTF-16 LE con BOM
                Dictionary<string, string> v = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                v["bUseVSync"] = "False";
                v["FullscreenMode"] = "0";
                v["bMotionBlur"] = "False";
                IniFile.Set(path, sec, v);
                T.Check("Clave existente cambiada", IniFile.Get(path, sec, "bUseVSync") == "False" && IniFile.Get(path, sec, "FullscreenMode") == "0", null);
                T.Check("Clave nueva anadida en su seccion", IniFile.Get(path, sec, "bMotionBlur") == "False", null);
                T.Check("Otra clave intacta", IniFile.Get(path, sec, "sg.ShadowQuality") == "0", null);
                T.Check("Otra seccion intacta", IniFile.Get(path, "D3DRHIPreference", "PreferredFeatureLevel") == "es31", null);
                T.Check("La clave nueva no cae en otra seccion", IniFile.Get(path, "D3DRHIPreference", "bMotionBlur") == null, null);
                byte[] b = File.ReadAllBytes(path);
                T.Check("Codificacion UTF-16 conservada", b.Length > 2 && b[0] == 0xFF && b[1] == 0xFE, null);
                int boms = 0;
                for (int i = 0; i + 1 < b.Length; i += 2) if (b[i] == 0xFF && b[i + 1] == 0xFE) boms++;
                T.Check("Un solo BOM", boms == 1, "boms=" + boms);
            }
            finally
            {
                try { File.Delete(path); } catch { }
            }
        }

        private static void TestHelpers(TestLog T)
        {
            T.Check("RAM: AX4U320016G16A-BBKD3 = 3200", Analyzer.RatedSpeedFromPart("AX4U320016G16A-BBKD3") == 3200, null);
            T.Check("RAM: 'DDR4 3200' = 3200", Analyzer.RatedSpeedFromPart("DDR4 3200") == 3200, null);
            T.Check("RAM: F4-3600C16D-32GTZN = 3600", Analyzer.RatedSpeedFromPart("F4-3600C16D-32GTZN") == 3600, null);
            T.Check("RAM: CMK16GX4M2B3200C16 = 3200", Analyzer.RatedSpeedFromPart("CMK16GX4M2B3200C16") == 3200, null);
            T.Check("RAM: KF432C16BB/8 = 3200", Analyzer.RatedSpeedFromPart("KF432C16BB/8") == 3200, null);
            T.Check("RAM: parte JEDEC sin velocidad = 0", Analyzer.RatedSpeedFromPart("HMA82GU6CJR8N-VK") == 0, null);
            T.Check("NVIDIA 32.0.16.1742 = 617.42", Analyzer.NvidiaVersion("32.0.16.1742") == "617.42", Analyzer.NvidiaVersion("32.0.16.1742"));
            T.Check("NVIDIA 31.0.15.5222 = 552.22", Analyzer.NvidiaVersion("31.0.15.5222") == "552.22", Analyzer.NvidiaVersion("31.0.15.5222"));
            T.Check("Driver NVIDIA como número: 32.0.15.6094 = 560.94", Math.Abs(HardwareInfo.NvidiaNumber("32.0.15.6094") - 560.94) < 0.001, null);
            T.Check("Driver con formato desconocido = 0", HardwareInfo.NvidiaNumber("no es una versión") == 0, null);
            T.Check("Fabricante de la gráfica por su identificador PCI",
                HardwareInfo.VendorOf(@"PCI\VEN_10DE&DEV_2489", "") == GpuInfo.Nvidia && HardwareInfo.VendorOf(@"PCI\VEN_1002&DEV_73DF", "") == GpuInfo.Amd &&
                HardwareInfo.VendorOf(@"PCI\VEN_8086&DEV_4680", "") == GpuInfo.Intel && HardwareInfo.VendorOf(@"ROOT\DISPLAY\0000", "Virtual") == GpuInfo.Other, null);
            T.Check("Gráficas integradas y dedicadas",
                HardwareInfo.LooksIntegrated(GpuInfo.Intel, "Intel(R) UHD Graphics 770") && !HardwareInfo.LooksIntegrated(GpuInfo.Intel, "Intel(R) Arc(TM) A750 Graphics") &&
                HardwareInfo.LooksIntegrated(GpuInfo.Amd, "AMD Radeon(TM) Graphics") && !HardwareInfo.LooksIntegrated(GpuInfo.Amd, "AMD Radeon RX 7800 XT") &&
                !HardwareInfo.LooksIntegrated(GpuInfo.Nvidia, "NVIDIA GeForce RTX 4060"), null);
            T.Check("Nombre corto del procesador",
                HardwareInfo.ShortCpu("AMD Ryzen 7 5800X3D 8-Core Processor") == "Ryzen 7 5800X3D" && HardwareInfo.ShortCpu("Intel(R) Core(TM) i5-12400F") == "Core i5-12400F",
                HardwareInfo.ShortCpu("AMD Ryzen 7 5800X3D 8-Core Processor") + " | " + HardwareInfo.ShortCpu("Intel(R) Core(TM) i5-12400F"));
            T.Check("Preferencias gráficas de Windows: añadir y conservar",
                Catalog.DxMerge(null, "SwapEffectUpgradeEnable", "1") == "SwapEffectUpgradeEnable=1;" &&
                Catalog.DxMerge("VRROptimizeEnable=0;SwapEffectUpgradeEnable=0;", "SwapEffectUpgradeEnable", "1") == "VRROptimizeEnable=0;SwapEffectUpgradeEnable=1;" &&
                Catalog.DxMerge("AutoHDREnable=1", "SwapEffectUpgradeEnable", "1") == "AutoHDREnable=1;SwapEffectUpgradeEnable=1;" &&
                Catalog.DxMerge("GpuPreference=1;", "GpuPreference", "2") == "GpuPreference=2;",
                Catalog.DxMerge("VRROptimizeEnable=0;SwapEffectUpgradeEnable=0;", "SwapEffectUpgradeEnable", "1"));
            T.Check("Preferencias gráficas de Windows: leer",
                Catalog.DxGet("AutoHDREnable=1;SwapEffectUpgradeEnable=1;", "swapeffectupgradeenable") == "1" && Catalog.DxGet("GpuPreference=2;", "GpuPreference") == "2" &&
                Catalog.DxGet(null, "GpuPreference") == null && Catalog.DxGet("", "GpuPreference") == null, null);
            string ghost = "TweakLedger-NoExiste-" + Guid.NewGuid().ToString("N");
            T.Check("Detener o iniciar un servicio que no existe da un motivo, no una excepción",
                Services.TryStop(ghost) != null && Services.TryStart(ghost) != null && !Services.IsRunning(ghost), Services.TryStop(ghost));
            // Solo lectura: pedir que se inicie un servicio que ya está en marcha no debe hacer nada.
            T.Check("Iniciar un servicio que ya está en ejecución no hace nada", !Services.IsRunning("EventLog") || Services.TryStart("EventLog") == null, null);
            T.Check("BCD 'Yes' / 'Sí' / 'No'", Bcd.IsYes("Yes") && Bcd.IsYes("Sí") && !Bcd.IsYes("No"), null);
            T.Check("Reg.Serialize DWORD alto", Reg.Serialize(unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord) == "4294967295", null);
            T.Check("Reg.KeyState: clave inexistente = false", Reg.KeyState("HKCU", @"Software\TweakLedger-NoExiste-" + Guid.NewGuid().ToString("N")) == false, null);
            T.Check("Reg.KeyState: clave existente = true", Reg.KeyState("HKCU", @"Software\Microsoft") == true, null);
            string sysRoot = Path.GetPathRoot(Environment.SystemDirectory);
            T.Check("Limpieza: nunca la raíz del disco", !Cleaner.IsSafeRoot(sysRoot), sysRoot);
            T.Check("Limpieza: nunca el perfil de usuario", !Cleaner.IsSafeRoot(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)), null);
            T.Check("Limpieza: nunca C:\\Windows", !Cleaner.IsSafeRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)), null);
            T.Check("Limpieza: nunca AppData\\Local", !Cleaner.IsSafeRoot(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)), null);
            T.Check("Limpieza: %TEMP% sí es válido", Cleaner.IsSafeRoot(Path.GetTempPath()), Path.GetTempPath());
            string junction = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Application Data");
            if (Directory.Exists(junction)) T.Check("Limpieza: nunca sigue una unión (" + junction + ")", !Cleaner.IsSafeRoot(junction), null);
            BackupStore bs = new BackupStore();
            UndoEntry ue = new UndoEntry();
            ue.TweakId = "x"; ue.Kind = "reg"; ue.Target = "HKLM\\A\\B"; ue.Name = "N"; ue.Existed = true; ue.ValueKind = "DWord"; ue.Data = "4294967295";
            bs.Entries.Add(ue);
            bs.Applied["x"] = Fmt.Now();
            BackupStore back = Json.Deserialize<BackupStore>(Json.Serialize(bs));
            T.Check("JSON del respaldo ida y vuelta", back.Entries.Count == 1 && back.Entries[0].Data == "4294967295" && back.Entries[0].Existed && back.Applied.ContainsKey("x"), null);

            // El ejecutable lleva su nombre y su versión en sus propiedades, y son los de AppInfo: Windows los enseña, y
            // sin ellos no se puede firmar una versión para publicarla.
            FileVersionInfo own = FileVersionInfo.GetVersionInfo(System.Reflection.Assembly.GetExecutingAssembly().Location);
            T.Check("El ejecutable declara su nombre y su versión",
                own.ProductName == AppInfo.Name && own.FileDescription == AppInfo.Name && own.ProductVersion == AppInfo.Version && own.FileVersion == AppInfo.Version + ".0",
                own.ProductName + " | " + own.FileDescription + " | " + own.ProductVersion + " | " + own.FileVersion);

            // --- v2: efectos visuales, Game Boost y procesos protegidos
            bool allReadable = Spi.GetMinAnimate().HasValue;
            foreach (SpiEffect fx in Spi.Animations) if (!Spi.Get(fx).HasValue) allReadable = false;
            foreach (SpiEffect fx in Spi.Shadows) if (!Spi.Get(fx).HasValue) allReadable = false;
            T.Check("Efectos visuales legibles (SystemParametersInfo)", allReadable, "minimizar/maximizar animado = " + Spi.GetMinAnimate());
            string bgThreads;
            long mask = GameBoost.BackgroundMask(out bgThreads);
            int n = Environment.ProcessorCount;
            int bits = 0;
            for (int b = 0; b < 63; b++) if ((mask & (1L << b)) != 0) bits++;
            T.Check("Máscara de núcleos para apps de fondo", n < 6 ? mask == 0 : (bits >= 1 && bits <= n / 2 && mask < (1L << n)),
                    string.Format("{0} hilos -> máscara 0x{1:X} (hilos {2}); ranking leído de {3} hilos", n, mask, bgThreads, GameBoost.CorePerformance().Count));
            T.Check("Protegidos: juegos y anti-cheat",
                    Games.Protected.Contains("VALORANT-Win64-Shipping") && Games.Protected.Contains("FortniteClient-Win64-Shipping") &&
                    Games.Protected.Contains("vgc") && Games.Protected.Contains("EasyAntiCheat_EOS") && Games.Protected.Contains("Riot Client"), null);
            T.Check("Protegidos: sistema, audio y GPU",
                    Games.Protected.Contains("explorer") && Games.Protected.Contains("audiodg") && Games.Protected.Contains("RtkAudUService64") &&
                    Games.Protected.Contains("NVIDIA Broadcast") && Games.Protected.Contains("nvcontainer"), null);
            T.Check("No protegidos: apps normales", !Games.Protected.Contains("chrome") && !Games.Protected.Contains("Discord") && !Games.Protected.Contains("Code"), null);
            T.Check("Game Boost: acción por defecto", GameBoost.DefaultActionFor("chrome") == BoostAction.Limit && GameBoost.DefaultActionFor("Discord") == BoostAction.Ignore &&
                    GameBoost.DefaultActionFor("RobloxPlayerBeta") == BoostAction.Ignore && GameBoost.DefaultActionFor("GTA5") == BoostAction.Ignore && GameBoost.DefaultActionFor("Teams") == BoostAction.Ignore && GameBoost.DefaultActionFor("msedgewebview2") == BoostAction.Ignore && GameBoost.DefaultActionFor("vgc") == BoostAction.Ignore, null);
            UserSettings us = new UserSettings();
            us.SettingsVersion = UserSettings.CurrentVersion;
            us.BoostActions["chrome"] = 2;
            BoostProcState ps = new BoostProcState();
            ps.Pid = 42; ps.Name = "chrome"; ps.Priority = 32; ps.Affinity = 0xFFFF;
            us.BoostTouched.Add(ps);
            UserSettings us2 = Json.Deserialize<UserSettings>(Json.Serialize(us));
            T.Check("JSON de ajustes ida y vuelta", us2.BoostActions.ContainsKey("chrome") && us2.BoostActions["chrome"] == 2 &&
                    us2.BoostTouched.Count == 1 && us2.BoostTouched[0].Affinity == 0xFFFF && us2.SettingsVersion == UserSettings.CurrentVersion, null);
        }

        /// <summary>
        /// Driver AMD: no hay una Radeon en el equipo de pruebas, así que el cliente real de ADLX se ejecuta contra un doble que
        /// reproduce las tablas de funciones de las cabeceras de AMD. Comprueba ranuras, tipos, liberación de objetos, la
        /// elección de la gráfica, la verificación de cada cambio y los efectos secundarios que documenta AMD.
        /// </summary>
        private static void TestAmd(TestLog T)
        {
            using (AdlxFake fake = new AdlxFake("10DE|2|NVIDIA GeForce RTX 4060", "1002|1|AMD Radeon(TM) Graphics", "1002|2|AMD Radeon RX 7800 XT"))
            {
                fake.Enabled["chill"] = true;
                fake.Enabled["afmf"] = true;
                fake.Enabled["boost"] = true;
                fake.Supported["esync"] = false;
                fake.VsyncMode = 1;
                AdlxClient client = new AdlxClient(fake.SystemPtr);

                AmdState s = client.Run(false, null);
                T.Check("AMD: elige la Radeon dedicada", s.Error == null && s.GpuName == "AMD Radeon RX 7800 XT" && s.GpuType == 2 && fake.LastGpu == fake.Gpus[2], s.Error ?? s.GpuName);
                T.Check("AMD: cada función se lee de su ranura",
                    s.Features.Count == Adlx.Features.Length && s.Get("chill").Enabled && s.Get("afmf").Enabled && s.Get("boost").Enabled &&
                    !s.Get("antilag").Enabled && !s.Get("frtc").Enabled && !s.Get("rsr").Enabled && s.Get("antilag").Supported &&
                    s.Get("esync").Queried && !s.Get("esync").Supported && s.VsyncMode == 1, s.Serialize().Replace("\r\n", " "));
                T.Check("AMD: leer no cambia nada y libera todos los objetos", fake.Writes.Count == 0 && fake.Live == 0 && fake.Misses == 0,
                    "escrituras " + fake.Writes.Count + ", objetos vivos " + fake.Live + ", ranuras no previstas " + fake.Misses);

                List<KeyValuePair<string, bool>> on = new List<KeyValuePair<string, bool>>();
                on.Add(new KeyValuePair<string, bool>("antilag", true));
                s = client.Run(false, on);
                T.Check("AMD: activar Anti-Lag queda verificado y el driver apaga Chill",
                    s.Results["antilag"] == "ok" && s.Get("antilag").Enabled && !s.Get("chill").Enabled && fake.Writes.Count == 1 && fake.Writes[0] == "antilag=1" && fake.Live == 0,
                    s.Results["antilag"] + " | " + string.Join(",", fake.Writes.ToArray()));

                fake.Writes.Clear();
                fake.Enabled["antilag"] = false;    // el usuario lo apagó: pedir "apagado" otra vez no debe escribir nada
                fake.Enabled["chill"] = true;
                fake.Enabled["frtc"] = true;
                fake.Stuck.Add("frtc");
                List<KeyValuePair<string, bool>> off = new List<KeyValuePair<string, bool>>();
                foreach (string k in new[] { "chill", "esync", "frtc", "afmf", "antilag" }) off.Add(new KeyValuePair<string, bool>(k, false));
                off.Add(new KeyValuePair<string, bool>("boost", false));
                s = client.Run(false, off);
                T.Check("AMD: apagar las funciones que añaden retraso",
                    s.Results["chill"] == "ok" && s.Results["afmf"] == "ok" && s.Results["esync"] == "no-admitido" && !s.Get("chill").Enabled && !s.Get("afmf").Enabled,
                    "chill " + s.Results["chill"] + ", afmf " + s.Results["afmf"] + ", esync " + s.Results["esync"]);
                T.Check("AMD: detecta un cambio que el driver no aplicó", s.Results["frtc"] == "no-quedo" && s.Get("frtc").Enabled, s.Results["frtc"]);
                T.Check("AMD: no escribe lo que ya está igual ni lo que no debe tocar",
                    s.Results["antilag"] == "igual" && s.Results["boost"] == "no-permitido" && s.Get("boost").Enabled &&
                    !fake.Writes.Contains("antilag=0") && !fake.Writes.Contains("boost=0") && fake.Writes.Count == 3 && fake.Live == 0 && fake.Misses == 0,
                    string.Join(",", fake.Writes.ToArray()));

                fake.Writes.Clear();
                fake.SetCode["chill"] = 3;
                fake.Enabled["chill"] = true;
                List<KeyValuePair<string, bool>> one = new List<KeyValuePair<string, bool>>();
                one.Add(new KeyValuePair<string, bool>("chill", false));
                s = client.Run(false, one);
                T.Check("AMD: un fallo del driver se informa y no se da por bueno", s.Results["chill"] == "fallo:3" && s.Get("chill").Enabled && fake.Live == 0, s.Results["chill"]);

                fake.HasServices1 = false;
                s = client.Run(false, null);
                T.Check("AMD: un driver antiguo sin Fluid Motion Frames no rompe la lectura",
                    s.Error == null && !s.Get("afmf").Queried && s.Get("afmf").Code == Adlx.UnknownInterface && s.Get("antilag").Queried && fake.Live == 0 && fake.Misses == 0,
                    "afmf código " + s.Get("afmf").Code);

                AmdState back = AmdState.Parse(s.Serialize());
                T.Check("AMD: el estado viaja entero entre procesos",
                    back.GpuName == s.GpuName && back.GpuType == 2 && back.VsyncMode == s.VsyncMode && back.Features.Count == s.Features.Count &&
                    back.Get("chill").Enabled == s.Get("chill").Enabled && back.Get("afmf").Code == s.Get("afmf").Code && back.Error == null, null);
            }

            using (AdlxFake laptop = new AdlxFake("10DE|2|NVIDIA GeForce RTX 4060", "1002|1|AMD Radeon(TM) Graphics"))
            {
                AdlxClient client = new AdlxClient(laptop.SystemPtr);
                AmdState s = client.Run(false, null);
                T.Check("AMD: una Radeon integrada junto a otra gráfica dedicada no se toca", s.Error != null && laptop.Live == 0 && laptop.Writes.Count == 0, s.Error);
                s = client.Run(true, null);
                T.Check("AMD: una Radeon integrada se acepta cuando es la única para jugar", s.Error == null && s.GpuType == 1 && s.GpuName == "AMD Radeon(TM) Graphics" && laptop.Live == 0, s.Error ?? s.GpuName);
            }

            HardwareInfo none = new HardwareInfo();
            T.Check("AMD: sin gráfica AMD no se consulta nada", Amd.Scope(none) == null && Amd.WhyNot(none, "antilag") != null && Amd.Read(none).Error != null, Amd.WhyNot(none, "antilag"));
            T.Check("AMD: versión de ADLX legible", AdlxLoader.VersionText(Adlx.Version13) == "1.3.0.85" && AdlxLoader.VersionText(Adlx.Version10) == "1.0.5.30", AdlxLoader.VersionText(Adlx.Version13));
        }

        /// <summary>
        /// Driver AMD de punta a punta: los dos ajustes de AMD, con identificadores de prueba, contra el driver simulado. Recorre lo
        /// mismo que en un equipo real (disponibilidad, proceso auxiliar, diario, comprobación y reversión) sin tocar ningún driver.
        /// </summary>
        private static void TestAmdEndToEnd(TestLog T)
        {
            const string prefix = "selftest-";
            string idAnti = prefix + "amd-antilag", idLat = prefix + "amd-latency";
            string sim = Path.Combine(Path.GetTempPath(), "tweakledger-adlx-sim-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                AdlxLoader.Simulation = sim;
                Backup.Forget(idAnti);
                Backup.Forget(idLat);
                File.WriteAllText(sim, "chill=1\r\nafmf=1\r\n");    // Chill y Boost se excluyen en el driver real: nunca los dos
                Amd.Invalidate();

                HardwareInfo hw = new HardwareInfo();
                GpuInfo g = new GpuInfo();
                g.Name = "Radeon simulada";
                g.Vendor = GpuInfo.Amd;
                hw.Gpus.Add(g);
                hw.MainGpu = g;
                CatalogEnv env = new CatalogEnv();
                env.Hw = hw;
                List<Tweak> tw = Catalog.AmdTweaks(env, prefix);
                Tweak anti = tw[0], lat = tw[1];

                T.Check("AMD de punta a punta: el proceso auxiliar responde", anti.UnavailableReason() == null && lat.UnavailableReason() == null,
                    anti.UnavailableReason() ?? lat.UnavailableReason());
                T.Check("AMD de punta a punta: estado inicial", anti.SafeCheck() == TweakState.NotApplied && lat.SafeCheck() == TweakState.NotApplied,
                    anti.SafeCheck() + " / " + lat.SafeCheck());

                RunResult r = TweakRunner.Apply(anti);
                Amd.Invalidate();
                AmdState s = Amd.Read(hw);
                T.Check("AMD de punta a punta: Anti-Lag aplicado; se anota también Chill, que el driver apaga",
                    r.Ok && s.Error == null && s.Get("antilag").Enabled && !s.Get("chill").Enabled && anti.SafeCheck() == TweakState.Applied && Backup.EntriesFor(idAnti).Count == 2,
                    string.Join("; ", r.Messages.ToArray()) + " entradas=" + Backup.EntriesFor(idAnti).Count);
                r = Restorer.Revert(idAnti, null);
                Amd.Invalidate();
                s = Amd.Read(hw);
                T.Check("AMD de punta a punta: revertir devuelve Anti-Lag y Chill a como estaban",
                    r.Ok && s.Error == null && !s.Get("antilag").Enabled && s.Get("chill").Enabled && !Backup.HasEntries(idAnti),
                    string.Join("; ", r.Messages.ToArray()));

                r = TweakRunner.Apply(lat);
                Amd.Invalidate();
                s = Amd.Read(hw);
                T.Check("AMD de punta a punta: apaga Chill y Fluid Motion Frames",
                    r.Ok && s.Error == null && !s.Get("chill").Enabled && !s.Get("afmf").Enabled && lat.SafeCheck() == TweakState.Applied &&
                    Backup.EntriesFor(idLat).Count == 2,
                    string.Join("; ", r.Messages.ToArray()) + " entradas=" + Backup.EntriesFor(idLat).Count);
                r = Restorer.Revert(idLat, null);
                Amd.Invalidate();
                s = Amd.Read(hw);
                T.Check("AMD de punta a punta: revertir vuelve a encender lo que estaba encendido",
                    r.Ok && s.Error == null && s.Get("chill").Enabled && s.Get("afmf").Enabled && !Backup.HasEntries(idLat),
                    string.Join("; ", r.Messages.ToArray()));

                File.WriteAllText(sim, "boost=1\r\nfrtc=1\r\n");
                Amd.Invalidate();
                r = TweakRunner.Apply(lat);
                Amd.Invalidate();
                s = Amd.Read(hw);
                T.Check("AMD de punta a punta: apaga el límite de FPS del driver sin tocar Radeon Boost",
                    r.Ok && s.Error == null && !s.Get("frtc").Enabled && s.Get("boost").Enabled && Backup.EntriesFor(idLat).Count == 1,
                    string.Join("; ", r.Messages.ToArray()) + " entradas=" + Backup.EntriesFor(idLat).Count);
                r = Restorer.Revert(idLat, null);
                Amd.Invalidate();
                s = Amd.Read(hw);
                T.Check("AMD de punta a punta: revertir vuelve a poner el límite de FPS", r.Ok && s.Error == null && s.Get("frtc").Enabled && s.Get("boost").Enabled && !Backup.HasEntries(idLat),
                    string.Join("; ", r.Messages.ToArray()));

                File.WriteAllText(sim, "boost=1\r\n");
                Amd.Invalidate();
                r = TweakRunner.Apply(lat);
                T.Check("AMD de punta a punta: con todo ya apagado no se escribe ni se anota nada",
                    r.Ok && Backup.EntriesFor(idLat).Count == 0 && lat.SafeCheck() == TweakState.Applied, string.Join("; ", r.Messages.ToArray()));
            }
            finally
            {
                AdlxLoader.Simulation = null;
                Backup.Forget(idAnti);
                Backup.Forget(idLat);
                Amd.Invalidate();
                try { File.Delete(sim); } catch { }
            }
        }

        /// <summary>
        /// Medición de FPS: el cálculo, la elección del juego y la comparación se prueban con datos fabricados; el lector de
        /// trazas, con un archivo de traza de Windows si hay alguno legible. La captura en vivo necesita administrador.
        /// </summary>
        private static void TestMeter(TestLog T)
        {
            // 990 fotogramas de 10 ms y 10 de 50 ms: 1000 fotogramas en 10,4 s
            List<long> times = new List<long>();
            long now = 1000000;
            times.Add(now);
            for (int i = 0; i < 1000; i++) { now += (i % 100 == 99 ? 50 : 10) * 10000L; times.Add(now); }
            FrameStats s = FrameMeter.Compute(times);
            T.Check("Medir: media y mínimos de una serie conocida",
                s != null && s.Frames == 1000 && Math.Abs(s.Avg - 96.154) < 0.01 && Math.Abs(s.Low1 - 20) < 0.001 && Math.Abs(s.Low01 - 20) < 0.001 && Math.Abs(s.MaxMs - 50) < 0.001 && s.Pauses == 0,
                s == null ? "sin datos" : s.Avg.ToString("0.000", CultureInfo.InvariantCulture) + " / " + s.Low1.ToString("0.00", CultureInfo.InvariantCulture));

            List<long> shuffled = new List<long>(times);
            shuffled.Reverse();
            shuffled.Add(now + 5000 * 10000L);      // una pausa de 5 s al final
            FrameStats p = FrameMeter.Compute(shuffled);
            T.Check("Medir: el orden no importa y una pausa larga no cuenta como tirón",
                p != null && s != null && p.Frames == 1000 && p.Pauses == 1 && Math.Abs(p.Avg - s.Avg) < 0.001 && Math.Abs(p.MaxMs - 50) < 0.001, p == null ? "sin datos" : p.Pauses + " pausa(s)");
            T.Check("Medir: sin datos no hay resultado", FrameMeter.Compute(null) == null && FrameMeter.Compute(new List<long>(new long[] { 5 })) == null, null);

            Dictionary<Tuple<int, ulong>, List<long>> groups = new Dictionary<Tuple<int, ulong>, List<long>>();
            groups[Tuple.Create(10, 1UL)] = new List<long>(new long[500]);
            groups[Tuple.Create(20, 1UL)] = new List<long>(new long[200]);
            groups[Tuple.Create(20, 2UL)] = new List<long>(new long[60]);
            groups[Tuple.Create(30, 1UL)] = new List<long>(new long[2000]);
            groups[Tuple.Create(40, 1UL)] = new List<long>(new long[10]);
            Dictionary<int, int> fg = new Dictionary<int, int>();
            fg[20] = 40; fg[40] = 100;
            Func<int, string> names = pid => pid == 30 ? "dwm" : "juego" + pid;
            bool wasFg;
            Tuple<int, ulong> pick = FrameMeter.Pick(groups, fg, names, out wasFg);
            T.Check("Medir: elige el juego en primer plano y su ventana principal", pick != null && pick.Item1 == 20 && pick.Item2 == 1UL && wasFg, pick == null ? "nada" : pick.Item1 + "/" + pick.Item2);
            pick = FrameMeter.Pick(groups, new Dictionary<int, int>(), names, out wasFg);
            T.Check("Medir: sin nada en primer plano elige el que más presenta, nunca el escritorio", pick != null && pick.Item1 == 10 && !wasFg, pick == null ? "nada" : pick.Item1.ToString());

            FrameRun r1 = new FrameRun(), r2 = new FrameRun(), r3 = new FrameRun(), other = new FrameRun();
            r1.Process = r2.Process = r3.Process = "juego"; other.Process = "otro";
            List<FrameRun> all = new List<FrameRun>(new[] { r3, other, r2, r1 });     // de reciente a antigua
            bool oldest = FrameMeter.ReferenceFor(r3, all) == r1 && FrameMeter.ReferenceFor(r1, all) == null && FrameMeter.ReferenceFor(other, all) == null;
            r2.Reference = true;
            bool marked = FrameMeter.ReferenceFor(r3, all) == r2 && FrameMeter.ReferenceFor(r1, all) == r2 && FrameMeter.ReferenceFor(r2, all) == null;
            T.Check("Medir: se compara con la referencia del mismo juego", oldest && marked && Math.Abs(FrameMeter.Percent(110, 100) - 10) < 1e-9 && FrameMeter.Percent(5, 0) == 0, null);

            UserSettings us = new UserSettings();
            us.Measurements = new List<FrameRun>();
            FrameRun saved = new FrameRun();
            saved.When = "2026-11-20 21:40"; saved.Process = "juego"; saved.Frames = 11238; saved.Avg = 187.3; saved.Low01 = 84.2; saved.Reference = true;
            us.Measurements.Add(saved);
            UserSettings back = Json.Deserialize<UserSettings>(Json.Serialize(us));
            T.Check("Medir: las mediciones se guardan y se leen iguales",
                back.Measurements != null && back.Measurements.Count == 1 && back.Measurements[0].Process == "juego" && back.Measurements[0].Avg == 187.3 &&
                back.Measurements[0].Low01 == 84.2 && back.Measurements[0].Frames == 11238 && back.Measurements[0].Reference, null);

            // Lector de trazas: un archivo .etl de Windows, si hay alguno que se pueda leer sin permisos
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] candidates =
            {
                Path.Combine(local, @"Microsoft\Windows\Explorer\ExplorerStartupLog.etl"),
                Path.Combine(local, @"Microsoft\Windows\Explorer\ExplorerStartupLog_RunOnce.etl"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Panther\setup.etl")
            };
            bool read = false;
            foreach (string file in candidates)
            {
                if (!File.Exists(file)) continue;
                int count = 0, withPid = 0, sane = 0;
                string err = Etw.ReadFile(file, e =>
                {
                    count++;
                    if (e.ProcessId > 0 && e.ProcessId < 10000000) withPid++;
                    if (e.Time > 119600064000000000L && e.Time < 157766400000000000L) sane++;       // entre los años 1980 y 2100
                });
                if (err != null) { T.Info("Medir: " + Path.GetFileName(file) + " no se pudo leer (" + err + ")"); continue; }
                T.Check("Medir: el lector entiende una traza real de Windows (" + Path.GetFileName(file) + ")", count > 0 && withPid > count / 2 && sane > count / 2,
                    count + " eventos, " + withPid + " con proceso, " + sane + " con fecha válida");
                read = true;
                break;
            }
            if (!read) T.Info("Medir: no hay ningún archivo de traza legible en este equipo; el lector no se pudo probar aquí");

            if (!Elevation.IsAdmin())
            {
                CaptureResult c = FrameMeter.Capture(1, null, null);
                T.Check("Medir: sin administrador lo dice en vez de fallar", c != null && c.Run == null && c.Error != null, c == null ? null : c.Error);
            }
            else
            {
                CaptureResult c = FrameMeter.Capture(3, null, null);
                bool started = c != null && (c.Error == null || c.Error.StartsWith("No se detectó", StringComparison.Ordinal));
                T.Check("Medir: captura real de 3 segundos", started, c == null ? null : (c.Error ?? (c.Run.Process + ": " + c.Run.Avg.ToString("0.0", CultureInfo.InvariantCulture) + " FPS")));
                if (c != null) foreach (string line in c.Seen) T.Info("  visto: " + line);
            }
        }

        /// <summary>Medición desde la línea de comandos, sin cuenta atrás. Necesita permisos de administrador.</summary>
        public static int Measure(int seconds, string outFile)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Lang.Say("TweakLedger {0} - medición de {1} s", AppInfo.Version, seconds));
            CaptureResult r = null;
            try { r = FrameMeter.Capture(seconds, null, null); }
            catch (Exception ex) { sb.AppendLine("ERROR: " + Lang.T(ex.Message)); }
            if (r != null)
            {
                if (r.Error != null) sb.AppendLine("ERROR: " + Lang.T(r.Error));
                if (r.Run != null)
                {
                    Func<double, string> one = v => v.ToString("0.0", CultureInfo.InvariantCulture);
                    sb.AppendLine(Lang.Say("{0}: {1} FPS de media, mínimos del 1% {2}, del 0,1% {3}, fotograma más lento {4} ms, {5} fotogramas",
                        r.Run.Process, one(r.Run.Avg), one(r.Run.Low1), one(r.Run.Low01), one(r.Run.MaxMs), r.Run.Frames) +
                        (r.Run.Foreground ? "" : " " + Lang.T("(no estaba en primer plano)")));
                }
                if (r.Seen.Count > 0) sb.AppendLine(Lang.T("Procesos que presentaron fotogramas:"));
                foreach (string line in r.Seen) sb.AppendLine("  " + Lang.T(line));
            }
            Emit(outFile, sb.ToString());
            return (r != null && r.Error == null) ? 0 : 1;
        }

        private static void TestProbes(TestLog T)
        {
            Stopwatch sw = Stopwatch.StartNew();
            SystemReport r = Analyzer.Run();
            T.Check("Analizador", r.Cpu.Length > 0 && r.Gpu.Length > 0 && r.Ram.Length > 0, sw.ElapsedMilliseconds + " ms");
            T.Info("CPU: " + r.Cpu);
            T.Info("GPU: " + r.Gpu + " driver " + r.GpuDriver);
            {
                HardwareInfo hw = r.Hw ?? new HardwareInfo();
                T.Info("Equipo: " + (hw.IsLaptop ? "portátil" : "sobremesa") + ", Windows " + (hw.Windows11 ? "11" : "10") + " " + hw.DisplayVersion + " (" + hw.Edition + "), " +
                       "CPU " + hw.CpuVendor + (hw.RyzenSeries > 0 ? " Ryzen serie " + hw.RyzenSeries : "") + ", disco duro: " + (hw.HasHdd ? "sí" : "no"));
                foreach (GpuInfo g in hw.Gpus)
                    T.Info("Gráfica: " + g.Name + " [" + g.Vendor + (g.Integrated ? ", integrada" : ", dedicada") + "] driver " + g.DriverVersion + " (" + g.DriverRaw + ")" +
                           (g.DriverDate.HasValue ? " del " + g.DriverDate.Value.ToString("yyyy-MM-dd") : "") + (g.ClassKey != null ? " clave de clase encontrada" : " sin clave de clase"));
                T.Check("Hardware detectado", hw.OsBuild > 0 && hw.CpuName.Length > 0 && hw.Gpus.Count > 0 && hw.MainGpu != null, hw.Gpus.Count + " gráfica(s)");
            }
            T.Info("RAM: " + r.Ram);
            T.Info("Monitores: " + r.Monitors);
            T.Info("Red: " + r.Network);
            T.Info("Discos: " + r.Disks);
            T.Info("Fortnite: " + r.FortniteDir + " | Valorant: " + r.ValorantDir);
            T.Info("Hallazgos: " + r.Findings.Count);
            foreach (Finding f in r.Findings) T.Info("  [" + Finding.SeverityText(f.Severity) + "] " + f.Title);

            CatalogEnv env = CatalogEnv.Detect();
            T.Check("Juegos localizados", env.FortniteExe != null && env.ValorantExe != null, "Fortnite=" + env.FortniteExe + " Valorant=" + env.ValorantExe);
            T.Check("Adaptador de red detectado", env.Nic != null, env.Nic == null ? null : env.Nic.Description + " " + env.Nic.ClassKey);
            List<Tweak> list = Catalog.Build(env);
            HashSet<string> ids = new HashSet<string>();
            bool dup = false;
            foreach (Tweak t in list) if (!ids.Add(t.Id)) dup = true;
            T.Check("Catalogo sin IDs repetidos (" + list.Count + " optimizaciones)", !dup, null);
            bool cats = true;
            foreach (Tweak t in list) if (Array.IndexOf(Catalog.AllCategories, t.Category) < 0) cats = false;
            T.Check("Todas las categorias son validas", cats, null);
            {
                // Preferencias de Windows: identificadores únicos y lectura sin errores (solo lectura).
                HashSet<string> prefIds = new HashSet<string>();
                bool prefDup = false, prefRead = true;
                int prefOn = 0;
                foreach (Preference p in Preferences.All)
                {
                    if (!prefIds.Add(p.Id)) prefDup = true;
                    try { if (Preferences.Get(p)) prefOn++; }
                    catch { prefRead = false; }
                }
                T.Check("Preferencias sin IDs repetidos (" + Preferences.All.Length + ")", !prefDup, null);
                T.Check("Preferencias legibles", prefRead, prefOn + " activas ahora; " + Preferences.Available().Count + " disponibles en este Windows");
                T.Check("Preferencias: se encuentran por su id del diario", Preferences.Find(Preferences.Prefix + "dark-theme") != null && Preferences.Find("dark-theme") == null, null);
            }
            foreach (Tweak t in list)
            {
                sw.Restart();
                TweakState st = t.SafeCheck();
                T.Info(string.Format("{0,-18} {1,-11} {2,5} ms  {3}", t.Id, Tweak.StateText(st), sw.ElapsedMilliseconds,
                    st == TweakState.NotAvailable ? "(" + t.UnavailableReason() + ")" : ""));
            }

            uint? v; bool user;
            string err = NvApi.GetGlobalDword(NvApi.PREFERRED_PSTATE_ID, out v, out user);
            T.Check("NVAPI: lectura del perfil global", err == null, err);
            T.Info("NVIDIA modo de energia = " + (v.HasValue ? v.Value.ToString() : "(por defecto)") + " usuario=" + user);
            err = NvApi.GetGlobalDword(NvApi.PS_SHADERDISKCACHE_MAX_SIZE_ID, out v, out user);
            T.Info("NVIDIA cache de sombreadores = " + (v.HasValue ? "0x" + v.Value.ToString("X") : "(por defecto)") + (err != null ? " error " + err : ""));
            err = NvApi.GetGlobalDword(NvApi.QUALITY_ENHANCEMENTS_ID, out v, out user);
            T.Info("NVIDIA filtrado de texturas = " + (v.HasValue ? "0x" + v.Value.ToString("X") : "(por defecto)") + (err != null ? " error " + err : ""));

            T.Check("Plan de energia activo legible", PowerPlans.Active() != null, PowerPlans.ActiveName());
            bool? appraiser = Tasks.IsEnabled(@"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser");
            T.Check("Tareas programadas legibles (COM)", appraiser.HasValue, appraiser.HasValue ? (appraiser.Value ? "habilitada" : "deshabilitada") : "no se pudo leer");
            T.Info("Dispositivos USB/HID con ahorro de energia: " + DevicePower.List(DevicePower.IsInputPath).Count);

            List<StartupItem> su = StartupManager.List();
            T.Check("Programas de inicio", su.Count > 0, su.Count + " elementos");
            foreach (StartupItem s in su) T.Info("  inicio: " + s.Name + (s.Enabled ? "" : " (desactivado)") + " -> " + s.Advice);
            List<ServiceItem> sv = StartupManager.ThirdPartyServices();
            T.Info("Servicios de terceros automaticos: " + sv.Count);
            foreach (ServiceItem s in sv) T.Info("  servicio: " + s.Name + (s.Locked ? " [protegido]" : ""));
            List<ProcInfo> procs = GameBoost.RunningApps();
            T.Check("Procesos listados", procs.Count > 0, procs.Count + " aplicaciones");

            string appErr;
            List<AppxInfo> apps = Debloat.ListInstalled(out appErr);
            T.Check("Apps de la Tienda listadas", appErr == null && apps.Count > 0, appErr ?? (apps.Count + " apps"));
            foreach (AppxInfo a in apps)
                T.Info(string.Format("  app [{0}] {1} ({2}){3}{4}", a.Group, a.Title, a.Name, a.Recommended ? " *quitar" : "", a.Locked ? " [protegida]" : ""));
            OfficeInfo of = Office.Detect();
            T.Info("Office: " + (of.Installed
                ? of.Product + " " + of.Version + " | servicio inicio=" + of.ServiceStart + " | desinstalador encontrado=" + (of.UninstallCommand != null)
                : "no instalado"));
            T.Info("Game Boost: " + GameBoost.DescribeCores());

            foreach (CleanTarget c in Cleaner.Targets())
            {
                sw.Restart();
                long size = c.Measure();
                T.Info(string.Format("limpieza {0,-12} {1,12}  ({2} ms)", c.Id, size < 0 ? "-" : Fmt.Bytes(size), sw.ElapsedMilliseconds));
            }
        }
    }
}
