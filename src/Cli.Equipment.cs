using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger
{
    /// <summary>
    /// Parte de la autoprueba dedicada a la página Equipo. Las reglas (reparto de la memoria, perfil de memoria, Resizable BAR,
    /// guías de BIOS, salud de los discos y temperatura de la gráfica) se prueban con datos inventados, porque el equipo donde
    /// corre la autoprueba solo puede ser de una manera. Al final se hacen las lecturas reales, que son de solo lectura.
    /// No reinicia el equipo, no guarda preferencias y no muestra ninguna notificación.
    /// </summary>
    internal static partial class Cli
    {
        private static void TestEquipment(TestLog T)
        {
            TestEquipRam(T);
            TestEquipRebar(T);
            TestEquipBios(T);
            TestEquipDisks(T);
            TestEquipThermal(T);
            TestEquipFindings(T);
            TestEquipLive(T);
        }

        // ------------------------------------------------------------------ datos inventados

        private static RamModule EqModule(string locator, string bank, int gb, string part)
        {
            RamModule m = new RamModule();
            m.Locator = locator;
            m.Bank = bank ?? "";
            m.Bytes = (long)gb << 30;
            m.Part = part ?? "";
            m.MemType = 26;         // DDR4
            m.FormFactor = 8;       // DIMM
            m.Channel = RamLayout.ChannelOf(m.Locator, m.Bank);
            m.Socket = RamLayout.SocketOf(m.Locator, m.Bank);
            return m;
        }

        /// <summary>"DIMM_A1:8,DIMM_B1:16" = un módulo de 8 GB en DIMM_A1 y uno de 16 GB en DIMM_B1. Los del mismo tamaño son del mismo kit.</summary>
        private static List<RamModule> EqKit(string spec)
        {
            List<RamModule> l = new List<RamModule>();
            foreach (string item in spec.Split(','))
            {
                string[] p = item.Split(':');
                l.Add(EqModule(p[0], "", int.Parse(p[1], CultureInfo.InvariantCulture), "KIT-" + p[1]));
            }
            return l;
        }

        private static RamProfile EqProfile(int memType, int configured, int rated)
        {
            List<RamModule> l = EqKit("DIMM_A2:16,DIMM_B2:16");
            foreach (RamModule m in l)
            {
                m.MemType = memType;
                m.Configured = configured;
                m.Rated = rated;
            }
            return RamLayout.Profile(l);
        }

        /// <summary>Lo mismo que RebarRules.Detect, pero con el mayor rango de memoria dado en vez de leído de la tarjeta.</summary>
        private static RebarInfo EqRebar(string vendor, string name, long largestMb)
        {
            RebarInfo r = new RebarInfo();
            r.GpuName = name;
            r.Vendor = vendor;
            bool? supported = RebarRules.Supports(vendor, name, false);
            r.Required = vendor == GpuInfo.Intel && supported == true;
            r.EarlyRtx30 = vendor == GpuInfo.Nvidia && RebarRules.IsEarlyRtx30(name);
            r.LargestMb = largestMb;
            r.State = RebarRules.StateOf(supported, largestMb);
            return r;
        }

        private static DiskHealth EqNvme()
        {
            DiskHealth h = new DiskHealth();
            h.Nvme = true;
            h.SparePct = 100;
            h.SpareThresholdPct = 10;
            h.UsedPct = 5;
            h.MediaErrors = 0;
            h.WrittenTB = 12;
            h.TempC = 45;
            h.PowerOnHours = 1000;
            return h;
        }

        private static DiskHealth EqSata()
        {
            DiskHealth h = new DiskHealth();
            h.Smart = true;
            h.Reallocated = 0;
            h.Pending = 0;
            h.Uncorrectable = 0;
            h.CrcErrors = 0;
            h.TempC = 35;
            h.PowerOnHours = 5000;
            return h;
        }

        private static DiskInfo EqDisk(int number, string name, string letters, bool hdd, int windowsHealth, DiskHealth h)
        {
            DiskInfo d = new DiskInfo();
            d.Number = number;
            d.Name = name;
            d.Letters = letters;
            d.Hdd = hdd;
            d.WindowsHealth = windowsHealth;
            d.Health = h;
            d.Verdict = DiskRules.Evaluate(hdd, windowsHealth, h);
            return d;
        }

        /// <summary>Registro de salud NVMe (página 02h) colocado en la posición «at» de un búfer más grande, como lo devuelve Windows.</summary>
        private static byte[] EqNvmeLog(int at, int warning, int kelvin, int spare, int threshold, int used, ulong dataUnits, ulong hours, ulong mediaErrors, uint overTemp)
        {
            byte[] b = new byte[at + 512];
            b[at] = (byte)warning;
            b[at + 1] = (byte)(kelvin & 0xFF);
            b[at + 2] = (byte)(kelvin >> 8);
            b[at + 3] = (byte)spare;
            b[at + 4] = (byte)threshold;
            b[at + 5] = (byte)used;
            BitConverter.GetBytes(dataUnits).CopyTo(b, at + 48);
            BitConverter.GetBytes(hours).CopyTo(b, at + 128);
            BitConverter.GetBytes(mediaErrors).CopyTo(b, at + 160);
            BitConverter.GetBytes(overTemp).CopyTo(b, at + 192);
            return b;
        }

        /// <summary>Escribe un atributo SMART en una ranura (0 a 29) de la tabla que empieza en «at».</summary>
        private static void EqAttr(byte[] data, int at, int slot, int id, int value, long raw)
        {
            int o = at + 2 + slot * 12;
            data[o] = (byte)id;
            data[o + 3] = (byte)value;
            for (int k = 0; k < 6; k++) data[o + 5 + k] = (byte)((raw >> (8 * k)) & 0xFF);
        }

        private static GpuThermal EqReading(double celsius, double warnC)
        {
            GpuThermal t = new GpuThermal();
            t.Name = "Gráfica de prueba";
            t.Celsius = celsius;
            t.WarnC = warnC;
            return t;
        }

        private static Finding EqFind(List<Finding> list, string anchor)
        {
            foreach (Finding f in list) if (f.Anchor == anchor) return f;
            return null;
        }

        private static string EqFact(List<string[]> facts, string key)
        {
            foreach (string[] f in facts) if (f[0] == key) return f[1];
            return null;
        }

        /// <summary>"1 disco" / "2 discos".</summary>
        private static string EqCount(int n, string one, string many)
        {
            return n.ToString(CultureInfo.InvariantCulture) + " " + (n == 1 ? one : many);
        }

        // ------------------------------------------------------------------ memoria

        private static void TestEquipRam(TestLog T)
        {
            // 1. Canal y procesador a partir del nombre que la placa da a la ranura.
            T.Check("Canal: «DIMM_A1» y «DIMM_B2» (la letra va en el nombre de la ranura)",
                RamLayout.ChannelOf("DIMM_A1", "BANK 0") == "A" && RamLayout.ChannelOf("DIMM_B2", "BANK 3") == "B" && RamLayout.ChannelOf("DIMM A1", "") == "A", null);
            T.Check("Canal: «P0 CHANNEL A» (equipos AMD: el canal va en el banco)",
                RamLayout.ChannelOf("DIMM 0", "P0 CHANNEL A") == "A" && RamLayout.ChannelOf("DIMM 1", "P0 CHANNEL B") == "B", null);
            T.Check("Canal: «ChannelB-DIMM0» (equipos Intel)",
                RamLayout.ChannelOf("ChannelB-DIMM0", "BANK 2") == "B" && RamLayout.ChannelOf("ChannelA-DIMM1", "BANK 1") == "A", null);
            T.Check("Canal: «Controller1-ChannelA-DIMM0» (Intel desde la 12.ª generación: el controlador es el canal)",
                RamLayout.ChannelOf("Controller1-ChannelA-DIMM0", "BANK 0") == "B" && RamLayout.ChannelOf("Controller0-ChannelB-DIMM1", "BANK 0") == "A", null);
            T.Check("Canal: «A1», «DDR4_B2» y «CHANNEL 1»",
                RamLayout.ChannelOf("A1", "") == "A" && RamLayout.ChannelOf("DDR4_B2", "") == "B" && RamLayout.ChannelOf("DIMM 0", "CHANNEL 1") == "B", null);
            T.Check("Canal: si el nombre no lo dice, no se adivina",
                RamLayout.ChannelOf("DIMM1", "BANK 1") == null && RamLayout.ChannelOf("DIMM 2", "") == null && RamLayout.ChannelOf(null, null) == null &&
                RamLayout.ChannelOf("Motherboard", "BANK 0") == null, null);
            T.Check("Procesador: «P1 CHANNEL A» y «CPU2_DIMM_A1» indican otro procesador; lo normal es 0",
                RamLayout.SocketOf("DIMM 0", "P1 CHANNEL A") == 1 && RamLayout.SocketOf("CPU2_DIMM_A1", "") == 2 &&
                RamLayout.SocketOf("DIMM_A1", "BANK 0") == 0 && RamLayout.SocketOf("DIMM 0", "P0 CHANNEL A") == 0, null);
            RamModule mod = EqModule("DIMM_A2", "", 16, "KIT");
            T.Check("Módulo: tamaño en GB y número de ranura",
                mod.Gb == 16 && mod.Index == 2 && EqModule("DIMM", "", 8, "KIT").Index == -1 && EqModule("ChannelA-DIMM0", "", 8, "KIT").Index == 0,
                mod.Gb + " GB, ranura " + mod.Index);

            // 2. Reparto entre canales.
            RamAdvice a = RamLayout.Analyze(EqKit("DIMM_A1:8,DIMM_A2:8,DIMM_B1:16,DIMM_B2:16"), 4);
            T.Check("Reparto: 8+8 en un canal y 16+16 en el otro se arregla con un intercambio",
                a.Verdict == RamVerdict.UnevenFixable && a.Problem && a.TotalGb == 48 && a.PerChannel["A"] == 16 && a.PerChannel["B"] == 32 &&
                a.SwapA != null && a.SwapA.Locator == "DIMM_A2" && a.SwapB != null && a.SwapB.Locator == "DIMM_B1" && a.MixedKits && a.Removable,
                a.Verdict + " | " + a.Fix());
            T.Check("Reparto: el arreglo se explica con las ranuras exactas",
                a.Fix() == "Intercambia el módulo de 8 GB de DIMM_A2 con el de 16 GB de DIMM_B1: quedarán 24 GB en cada canal." &&
                a.Title() == "Memoria mal repartida: 16 GB en el canal A y 32 GB en el canal B" && a.Line() == a.Fix(), a.Title());
            RamAdvice rev = RamLayout.Analyze(EqKit("DIMM_B2:16,DIMM_B1:16,DIMM_A2:8,DIMM_A1:8"), 4);
            T.Check("Reparto: el orden en que Windows entrega los módulos no cambia el consejo", rev.Fix() == a.Fix(), rev.Fix());

            a = RamLayout.Analyze(EqKit("DIMM_A2:16,DIMM_B2:16"), 4);
            T.Check("Reparto: un módulo igual en cada canal es doble canal",
                a.Verdict == RamVerdict.Balanced && !a.Problem && !a.MixedKits && a.Title() == "Memoria en doble canal: 16 GB en cada canal", a.Verdict.ToString());
            a = RamLayout.Analyze(EqKit("DIMM_A1:8,DIMM_A2:16,DIMM_B1:8,DIMM_B2:16"), 4);
            T.Check("Reparto: dos kits distintos bien repartidos también son doble canal",
                a.Verdict == RamVerdict.Balanced && a.MixedKits && a.PerChannel["A"] == 24 && a.PerChannel["B"] == 24, a.Verdict.ToString());

            a = RamLayout.Analyze(EqKit("DIMM_A1:16,DIMM_A2:16"), 4);
            T.Check("Reparto: dos módulos en el mismo canal trabajan en un solo canal",
                a.Verdict == RamVerdict.SameChannel && a.Problem && a.PerChannel.Count == 1 && a.Title() == "Los 2 módulos de memoria están en el mismo canal",
                a.Verdict.ToString());
            a = RamLayout.Analyze(EqKit("DIMM_A1:16,DIMM_A2:16"), 2);
            T.Check("Reparto: «mismo canal» en una placa sin más ranuras es un dato mal rellenado: no se opina",
                a.Verdict == RamVerdict.Unknown && !a.Problem && a.PerChannel.Count == 0, a.Verdict.ToString());

            a = RamLayout.Analyze(EqKit("DIMM_A2:16"), 2);
            RamAdvice only = RamLayout.Analyze(EqKit("DIMM_A2:16"), 1);
            List<RamModule> soldered = EqKit("DIMM_A2:16");
            soldered[0].FormFactor = 0;
            List<RamModule> lowPower = EqKit("DIMM_A2:16");
            lowPower[0].MemType = 30;       // LPDDR4
            T.Check("Reparto: un solo módulo que se puede acompañar de otro", a.Verdict == RamVerdict.Single && !a.Problem && a.Removable, a.Verdict.ToString());
            T.Check("Reparto: un solo módulo soldado, o en la única ranura, no se critica",
                only.Verdict == RamVerdict.Unknown && RamLayout.Analyze(soldered, 2).Verdict == RamVerdict.Unknown && RamLayout.Analyze(lowPower, 2).Verdict == RamVerdict.Unknown &&
                only.Line().StartsWith("La memoria va soldada", StringComparison.Ordinal), only.Verdict.ToString());

            a = RamLayout.Analyze(EqKit("DIMM1:8,DIMM2:8"), 2);
            T.Check("Reparto: sin canal en el nombre de las ranuras no se opina",
                a.Verdict == RamVerdict.Unknown && a.PerChannel.Count == 0 && a.TotalGb == 16 && a.Line() == "La placa no indica a qué canal pertenece cada ranura.",
                a.Verdict.ToString());

            a = RamLayout.Analyze(EqKit("DIMM_A1:8,DIMM_B1:16"), 2);
            T.Check("Reparto: desigual y sin arreglo posible con esos módulos",
                a.Verdict == RamVerdict.Uneven && a.Problem && a.SwapA == null && a.Fix() == "", a.Verdict.ToString());
            a = RamLayout.Analyze(EqKit("DIMM_A1:8,DIMM_A2:16,DIMM_B1:16,DIMM_B2:16"), 4);
            T.Check("Reparto: desigual con las cuatro ranuras llenas y sin intercambio que lo iguale",
                a.Verdict == RamVerdict.Uneven && a.Title() == "Memoria mal repartida: 24 GB en el canal A y 32 GB en el canal B", a.Verdict.ToString());
            a = RamLayout.Analyze(EqKit("DIMM_A1:8,DIMM_A2:8,DIMM_A3:16,DIMM_B1:16"), 8);
            T.Check("Reparto: si no hay intercambio, propone pasar un módulo a una ranura libre del otro canal",
                a.Verdict == RamVerdict.UnevenFixable && a.SwapB == null && a.MoveTo == "B" &&
                a.Fix() == "Pasa el módulo de 8 GB de DIMM_A1 a la ranura libre del canal B: quedarán 24 GB en cada canal.", a.Fix());

            a = RamLayout.Analyze(EqKit("DIMM_A1:16,DIMM_B1:16,DIMM_C1:16,DIMM_D1:16"), 8);
            RamAdvice dual = RamLayout.Analyze(EqKit("CPU1_DIMM_A1:16,CPU2_DIMM_A1:16"), 16);
            T.Check("Reparto: con más de dos canales o más de un procesador no se opina",
                a.Verdict == RamVerdict.ManyChannels && !a.Problem && a.Title() == "Memoria repartida en 4 canales" &&
                dual.Verdict == RamVerdict.ManyChannels && dual.Title() == "Memoria repartida entre varios procesadores", a.Title() + " / " + dual.Title());

            List<RamModule> amd = new List<RamModule>();
            amd.Add(EqModule("DIMM 1", "P0 CHANNEL A", 16, "KIT"));
            amd.Add(EqModule("DIMM 1", "P0 CHANNEL B", 16, "KIT"));
            List<RamModule> amdSame = new List<RamModule>();
            amdSame.Add(EqModule("DIMM 0", "P0 CHANNEL A", 16, "KIT"));
            amdSame.Add(EqModule("DIMM 1", "P0 CHANNEL A", 16, "KIT"));
            List<RamModule> intel = new List<RamModule>();
            intel.Add(EqModule("Controller0-ChannelA-DIMM1", "BANK 0", 16, "KIT"));
            intel.Add(EqModule("Controller1-ChannelA-DIMM1", "BANK 0", 16, "KIT"));
            T.Check("Reparto: se entiende con los nombres de ranura de AMD y de Intel",
                RamLayout.Analyze(amd, 4).Verdict == RamVerdict.Balanced && RamLayout.Analyze(amdSame, 4).Verdict == RamVerdict.SameChannel &&
                RamLayout.Analyze(intel, 4).Verdict == RamVerdict.Balanced, null);
            T.Check("Reparto: sin módulos no hay veredicto",
                RamLayout.Analyze(null, 4).Verdict == RamVerdict.Unknown && RamLayout.Analyze(new List<RamModule>(), 4).Modules == 0, null);

            // 3. Perfil de memoria (XMP, EXPO, DOCP).
            RamProfile off = EqProfile(26, 2666, 3200);
            T.Check("Perfil: 2666 MHz con módulos de 3200 = apagado",
                off.State == ProfileState.Off && off.Title() == "La memoria funciona a 2666 MHz y admite 3200 MHz", off.Title());
            T.Check("Perfil: a la velocidad del módulo, o a menos de 200 MHz de ella, = activado",
                EqProfile(26, 3200, 3200).State == ProfileState.On && EqProfile(26, 3100, 3200).State == ProfileState.On && EqProfile(26, 3000, 3200).State == ProfileState.Off, null);
            T.Check("Perfil: a la velocidad base y sin reconocer el modelo = puede admitir más",
                EqProfile(26, 2133, 0).State == ProfileState.Base && EqProfile(26, 2666, 0).State == ProfileState.Base && EqProfile(34, 4800, 0).State == ProfileState.Base, null);
            T.Check("Perfil: por encima de la base y sin reconocer el modelo = no se opina",
                EqProfile(26, 3200, 0).State == ProfileState.Unknown && EqProfile(34, 6000, 0).State == ProfileState.Unknown &&
                EqProfile(26, 0, 3200).State == ProfileState.Unknown && RamLayout.Profile(null).State == ProfileState.Unknown, null);
            T.Check("Perfil: tipo de memoria",
                EqProfile(34, 6000, 6000).Ddr5 && EqProfile(34, 6000, 6000).TypeName == "DDR5" && !EqProfile(26, 3200, 3200).Ddr5 && EqProfile(26, 3200, 3200).TypeName == "DDR4" &&
                RamLayout.LowPower(30) && RamLayout.LowPower(35) && !RamLayout.LowPower(26) && !RamLayout.LowPower(34), null);
            List<RamModule> mixed = EqKit("DIMM_A2:16,DIMM_B2:16");
            mixed[0].Configured = 2666;
            mixed[0].Rated = 3600;
            mixed[1].Configured = 2666;
            mixed[1].Rated = 3200;
            RamProfile mp = RamLayout.Profile(mixed);
            T.Check("Perfil: con módulos distintos manda el más lento", mp.Rated == 3200 && mp.Configured == 2666 && mp.State == ProfileState.Off, mp.Title());
            T.Check("Perfil: en un portátil no se manda a la BIOS", off.Line(true).Contains("portátil") && off.Line(false).Contains("BIOS"), off.Line(true));
        }

        // ------------------------------------------------------------------ Resizable BAR

        private static void TestEquipRebar(TestLog T)
        {
            string nv = GpuInfo.Nvidia, amd = GpuInfo.Amd, intel = GpuInfo.Intel;
            T.Check("Resizable BAR: NVIDIA lo admite desde la serie RTX 30",
                RebarRules.Supports(nv, "NVIDIA GeForce RTX 3060 Ti", false) == true && RebarRules.Supports(nv, "NVIDIA GeForce RTX 4090", false) == true &&
                RebarRules.Supports(nv, "NVIDIA GeForce RTX 2080 SUPER", false) == false && RebarRules.Supports(nv, "NVIDIA GeForce GTX 1660", false) == false &&
                RebarRules.Supports(nv, "NVIDIA GeForce GT 1030", false) == false, null);
            T.Check("Resizable BAR: AMD lo admite desde la serie RX 5000",
                RebarRules.Supports(amd, "AMD Radeon RX 6700 XT", false) == true && RebarRules.Supports(amd, "AMD Radeon RX 5700 XT", false) == true &&
                RebarRules.Supports(amd, "Radeon RX 580 Series", false) == false && RebarRules.Supports(amd, "AMD Radeon R9 390", false) == false, null);
            T.Check("Resizable BAR: Intel Arc lo admite; una gráfica integrada, nunca",
                RebarRules.Supports(intel, "Intel(R) Arc(TM) A750 Graphics", false) == true && RebarRules.Supports(intel, "Intel(R) UHD Graphics 770", true) == false &&
                RebarRules.Supports(amd, "AMD Radeon(TM) Graphics", true) == false && RebarRules.Supports(nv, "NVIDIA GeForce RTX 4060", true) == false, null);
            T.Check("Resizable BAR: de los modelos que TweakLedger no conoce no se opina",
                RebarRules.Supports(nv, "Quadro RTX 4000", false) == null && RebarRules.Supports(nv, "NVIDIA RTX A2000", false) == null &&
                RebarRules.Supports(amd, "AMD Radeon Pro W6600", false) == null && RebarRules.Supports(intel, "Intel(R) Iris(R) Xe MAX Graphics", false) == null &&
                RebarRules.Supports(GpuInfo.Other, "Adaptador desconocido", false) == null && RebarRules.Supports(nv, null, false) == null, null);
            T.Check("Resizable BAR: el estado sale del mayor rango de memoria que Windows asignó a la tarjeta",
                RebarRules.StateOf(true, 256) == RebarState.Off && RebarRules.StateOf(true, 8192) == RebarState.On && RebarRules.StateOf(false, 256) == RebarState.NotSupported &&
                RebarRules.StateOf(false, 16384) == RebarState.On && RebarRules.StateOf(null, 256) == RebarState.Unknown && RebarRules.StateOf(null, 8192) == RebarState.On &&
                RebarRules.StateOf(true, 0) == RebarState.Unknown, null);
            T.Check("Resizable BAR: las primeras RTX 30 de sobremesa pueden necesitar antes un firmware",
                RebarRules.IsEarlyRtx30("NVIDIA GeForce RTX 3060 Ti") && RebarRules.IsEarlyRtx30("NVIDIA GeForce RTX 3070") && RebarRules.IsEarlyRtx30("NVIDIA GeForce RTX 3080") &&
                RebarRules.IsEarlyRtx30("NVIDIA GeForce RTX 3090") && !RebarRules.IsEarlyRtx30("NVIDIA GeForce RTX 3070 Ti") && !RebarRules.IsEarlyRtx30("NVIDIA GeForce RTX 3080 Ti") &&
                !RebarRules.IsEarlyRtx30("NVIDIA GeForce RTX 3060") && !RebarRules.IsEarlyRtx30("NVIDIA GeForce RTX 3050") &&
                !RebarRules.IsEarlyRtx30("NVIDIA GeForce RTX 3070 Laptop GPU") && !RebarRules.IsEarlyRtx30("NVIDIA GeForce RTX 4070") && !RebarRules.IsEarlyRtx30(null), null);

            GpuInfo arc = new GpuInfo();
            arc.Name = "Intel(R) Arc(TM) A750 Graphics";
            arc.Vendor = intel;
            RebarInfo ri = RebarRules.Detect(arc);      // sin identificador de dispositivo: no hay rangos de memoria que leer
            T.Check("Resizable BAR: sin tarjeta no está disponible, y sin rangos de memoria no se afirma nada",
                RebarRules.Detect(null).State == RebarState.NotSupported && ri.State == RebarState.Unknown && ri.Required && !ri.EarlyRtx30 && ri.LargestMb == 0, ri.State.ToString());

            RebarInfo off = EqRebar(nv, "NVIDIA GeForce RTX 3060 Ti", 256), need = EqRebar(intel, "Intel(R) Arc(TM) A750 Graphics", 256);
            RebarInfo on = EqRebar(amd, "AMD Radeon RX 6700 XT", 16384), old = EqRebar(nv, "NVIDIA GeForce GTX 1660", 256);
            T.Check("Resizable BAR: el texto cambia según el caso",
                off.State == RebarState.Off && off.EarlyRtx30 && !off.Required && off.Line(false).Contains("lo admite") && off.Line(true).Contains("portátil") &&
                need.State == RebarState.Off && need.Required && need.Line(false).Contains("lo necesita") &&
                on.State == RebarState.On && on.Line(false).Contains("16 GB") && old.State == RebarState.NotSupported && old.Line(false).Contains("no lo admite"),
                off.Line(false));
        }

        // ------------------------------------------------------------------ guías de BIOS

        private static void TestEquipBios(TestLog T)
        {
            T.Check("BIOS: marca por el fabricante de la placa",
                BiosGuide.DetectBrand("ASUSTeK COMPUTER INC.", null) == "asus" && BiosGuide.DetectBrand("Micro-Star International Co., Ltd.", null) == "msi" &&
                BiosGuide.DetectBrand("MSI", null) == "msi" && BiosGuide.DetectBrand("Gigabyte Technology Co., Ltd.", null) == "gigabyte" &&
                BiosGuide.DetectBrand("ASRock", null) == "asrock" && BiosGuide.DetectBrand("BIOSTAR Group", null) == "biostar", null);
            T.Check("BIOS: marca por el fabricante del equipo",
                BiosGuide.DetectBrand(null, "HP") == "hp" && BiosGuide.DetectBrand("", "Hewlett-Packard") == "hp" && BiosGuide.DetectBrand(null, "Dell Inc.") == "dell" &&
                BiosGuide.DetectBrand(null, "Alienware") == "dell" && BiosGuide.DetectBrand(null, "LENOVO") == "lenovo" && BiosGuide.DetectBrand(null, "Acer") == "acer", null);
            T.Check("BIOS: si la placa no dice su marca decide el fabricante del equipo; si ninguno la dice, no se adivina",
                BiosGuide.DetectBrand("Default string", "Dell Inc.") == "dell" && BiosGuide.DetectBrand("ASUSTeK COMPUTER INC.", "Dell Inc.") == "asus" &&
                BiosGuide.DetectBrand("Default string", "To Be Filled By O.E.M.") == null && BiosGuide.DetectBrand(null, null) == null && BiosGuide.DetectBrand("", "") == null, null);

            T.Check("BIOS: en ASUS el perfil de memoria se llama distinto según el procesador y la memoria",
                string.Join(" ", BiosGuide.For("asus", false, false).Memory.ToArray()).Contains("«XMP I»") &&
                string.Join(" ", BiosGuide.For("asus", true, false).Memory.ToArray()).Contains("«D.O.C.P.»") &&
                string.Join(" ", BiosGuide.For("asus", true, true).Memory.ToArray()).Contains("«EXPO I»"), null);
            T.Check("BIOS: en MSI, A-XMP con AMD y EXPO con AMD y DDR5",
                BiosGuide.For("msi", true, false).Memory[0].Contains("«A-XMP»") && BiosGuide.For("msi", true, false).Memory[0].Contains("«XMP1»") &&
                BiosGuide.For("msi", true, true).Memory[0].Contains("«EXPO1»") && BiosGuide.For("msi", false, false).Memory[0].Contains("«XMP»"), null);
            BiosGuide other = BiosGuide.For("marca-que-no-existe", false, false);
            T.Check("BIOS: una marca sin guía propia recibe los pasos generales",
                other.Id == BiosGuide.Other && other.GenericMemory && other.GenericRebar && BiosGuide.For(null, true, true).Id == BiosGuide.Other &&
                BiosGuide.For("lenovo", false, false).GenericMemory && !BiosGuide.For("asus", false, false).GenericMemory, null);

            List<string> broken = new List<string>();
            foreach (string id in BiosGuide.Ids)
            {
                foreach (bool amdCpu in new[] { false, true })
                {
                    foreach (bool ddr5 in new[] { false, true })
                    {
                        BiosGuide g = BiosGuide.For(id, amdCpu, ddr5);
                        List<string> mem = g.MemorySteps(), bar = g.RebarSteps();
                        bool ok = g.Id == id && g.Key.Length > 0 && g.Name.Length > 0 && BiosGuide.ShortName(id).Length > 0 && BiosGuide.Known(id) &&
                                  mem.Count >= 3 && bar.Count >= 3 && mem[0] == g.EnterStep && bar[0] == g.EnterStep &&
                                  mem[mem.Count - 1] == BiosGuide.SaveStep && bar[bar.Count - 1] == BiosGuide.SaveStep &&
                                  g.EnterStep.StartsWith("Reinicia el PC y pulsa ", StringComparison.Ordinal);
                        foreach (string step in mem) if (string.IsNullOrEmpty(step)) ok = false;
                        foreach (string step in bar) if (string.IsNullOrEmpty(step)) ok = false;
                        if (!ok && !broken.Contains(id)) broken.Add(id);
                    }
                }
            }
            T.Check("BIOS: las " + BiosGuide.Ids.Length + " guías tienen tecla y pasos de memoria y de Resizable BAR, y todas empiezan y terminan igual",
                broken.Count == 0, string.Join(", ", broken.ToArray()));
            T.Check("BIOS: nombres de las marcas",
                BiosGuide.NameOf("gigabyte") == "Gigabyte / AORUS" && BiosGuide.ShortName("gigabyte") == "Gigabyte" && BiosGuide.NameOf(BiosGuide.Other) == "Otra marca" &&
                BiosGuide.ShortName(BiosGuide.Other) == "Otra" && !BiosGuide.Known(null) && !BiosGuide.Known("ASUS") && BiosGuide.Known("asus"), null);
            T.Check("BIOS: la nota de las placas AMD antiguas de Gigabyte solo sale con AMD y DDR4",
                BiosGuide.For("gigabyte", true, false).RebarNote != null && BiosGuide.For("gigabyte", false, false).RebarNote == null &&
                BiosGuide.For("gigabyte", true, true).RebarNote == null, null);

            // La guía del equipo: usa su procesador y su memoria. La marca que se muestra puede ser una que el usuario eligió,
            // así que de ella solo se comprueba que sea una de las conocidas.
            EquipmentReport e = new EquipmentReport();
            e.AmdCpu = true;
            e.Profile = EqProfile(34, 4800, 6000);
            e.Brand = "asus";
            e.Modules = EqKit("DIMM_A1:8,DIMM_A2:8,DIMM_B1:16,DIMM_B2:16");
            T.Check("BIOS: la guía del equipo usa su procesador y su tipo de memoria",
                string.Join(" ", e.GuideFor("asus").Memory.ToArray()).Contains("«EXPO I»") && BiosGuide.Known(e.GuideBrand()) && e.Guide().MemorySteps().Count >= 3,
                e.GuideBrand());

            // El aviso de Inicio sobre la velocidad de la memoria.
            T.Check("Perfil de memoria: con cuatro módulos se avisa de que la velocidad no está garantizada",
                UI.Copy.MemoryCaveat(4, "3200") != null && UI.Copy.MemoryCaveat(4, "3200").Contains("3200 MHz") && UI.Copy.MemoryCaveat(4, "3200").Contains("3000 MHz") &&
                UI.Copy.MemoryCaveat(2, "3200") == null && UI.Copy.MemoryCaveat(4, "") == null && UI.Copy.MemoryCaveat(4, "sin dato") == null,
                UI.Copy.MemoryCaveat(4, "3200"));
            T.Check("Perfil de memoria: cómo comprobarlo después",
                UI.Copy.MemoryVerify("3200").Contains("3200 MHz") && UI.Copy.MemoryVerify("").StartsWith("Al volver a Windows, comprueba la velocidad", StringComparison.Ordinal) &&
                UI.Copy.MemoryVerify(null).Contains("Administrador de tareas"), null);

            Finding ramSpeed = new Finding(Severity.Importante, "La RAM funciona a 2666 MHz pero tus módulos son de 3200 MHz", "Detalle de prueba.");
            ramSpeed.Page = EquipmentReport.PageKey;
            ramSpeed.Anchor = "ram-profile";
            SystemReport rep = new SystemReport();
            rep.Board = "ASUSTeK COMPUTER INC. PLACA DE PRUEBA";
            rep.Ram = "48 GB, 4 módulos";
            UI.Advice adv = UI.Copy.Classify(ramSpeed, rep);
            T.Check("Inicio: el aviso de la velocidad de la memoria lleva los pasos de la marca de la placa",
                adv.Section == 0 && adv.Place == "BIOS" && adv.Title == "La RAM funciona a 2666 MHz y admite 3200 MHz" && adv.Steps.Count == 5 &&
                adv.Steps[0].StartsWith("Reinicia el PC y pulsa Supr o F2", StringComparison.Ordinal) && adv.Steps[3].Contains("«XMP I»") &&
                adv.Steps[4] == BiosGuide.SaveStep && adv.Caveat != null && adv.Verify.Contains("3200 MHz"), string.Join(" | ", adv.Steps.ToArray()));
            rep.Equip = e;
            adv = UI.Copy.Classify(ramSpeed, rep);
            T.Check("Inicio: con la lectura del equipo, ese aviso usa su guía y enlaza con la página Equipo",
                adv.Go == EquipmentReport.PageKey && adv.GoAnchor == "ram-profile" && adv.Place == "BIOS" && adv.Steps.Count >= 3 &&
                adv.Steps[0].StartsWith("Reinicia el PC y pulsa ", StringComparison.Ordinal) && adv.Steps[adv.Steps.Count - 1] == BiosGuide.SaveStep && adv.Caveat != null,
                adv.Steps.Count + " pasos");
        }

        // ------------------------------------------------------------------ salud de los discos

        private static void TestEquipDisks(TestLog T)
        {
            // 1. Lo que el disco responde, byte a byte.
            DiskHealth h = DiskProbe.ParseNvme(EqNvmeLog(48, 0, 328, 100, 25, 7, 132812500UL, 10814UL, 0UL, 12), 48);
            T.Check("NVMe: el registro de salud se lee de sus posiciones",
                h.Nvme && !h.Smart && h.CriticalWarning == 0 && h.TempC == 55 && h.SparePct == 100 && h.SpareThresholdPct == 25 && h.UsedPct == 7 &&
                Math.Abs(h.WrittenTB - 68.0) < 0.0001 && h.PowerOnHours == 10814 && h.MediaErrors == 0 && h.OverTempMinutes == 12,
                h.TempC + " °C, " + h.WrittenTB.ToString("0.000", CultureInfo.InvariantCulture) + " TB, " + h.PowerOnHours + " h");
            DiskHealth cold = DiskProbe.ParseNvme(EqNvmeLog(0, 4, 0, 3, 10, 101, 0UL, 0UL, ulong.MaxValue, 0), 0);
            T.Check("NVMe: una temperatura imposible se descarta y un contador desbordado no rompe la lectura",
                cold.Nvme && cold.TempC == -1 && cold.CriticalWarning == 4 && cold.UsedPct == 101 && cold.MediaErrors == long.MaxValue, cold.TempC + " / " + cold.MediaErrors);
            T.Check("NVMe: una respuesta demasiado corta no se interpreta",
                !DiskProbe.ParseNvme(null, 0).Nvme && !DiskProbe.ParseNvme(new byte[199], 0).Nvme && !DiskProbe.ParseNvme(new byte[300], 101).Nvme &&
                DiskProbe.ParseNvme(new byte[300], 100).Nvme, null);

            byte[] smart = new byte[4 + 512];
            EqAttr(smart, 4, 0, 5, 100, 8);
            EqAttr(smart, 4, 1, 9, 95, 20000 + (5L << 32));
            EqAttr(smart, 4, 2, 190, 60, 40);
            EqAttr(smart, 4, 3, 194, 66, 34 + (22L << 16) + (45L << 32));
            EqAttr(smart, 4, 4, 197, 100, 2);
            EqAttr(smart, 4, 5, 198, 100, 1);
            EqAttr(smart, 4, 6, 199, 200, 14);
            EqAttr(smart, 4, 7, 177, 80, 0);
            EqAttr(smart, 4, 8, 231, 93, 0);
            EqAttr(smart, 4, 29, 190, 70, 30);      // la última ranura de la tabla
            DiskHealth s = new DiskHealth();
            DiskProbe.ParseSmart(smart, 4, s);
            T.Check("SMART: los atributos se leen de la tabla",
                s.Smart && !s.Nvme && s.Reallocated == 8 && s.PowerOnHours == 20000 && s.Pending == 2 && s.Uncorrectable == 1 && s.CrcErrors == 14,
                s.Reallocated + " / " + s.PowerOnHours + " / " + s.Pending + " / " + s.Uncorrectable + " / " + s.CrcErrors);
            T.Check("SMART: la temperatura es la del atributo 194 aunque el 190 venga antes o después", s.TempC == 34, s.TempC + " °C");
            T.Check("SMART: de los atributos de vida útil manda el de más prioridad (231 sobre 177)", s.LifeLeftPct == 93, s.LifeLeftPct + " %");

            byte[] smart2 = new byte[4 + 512];
            EqAttr(smart2, 4, 0, 233, 200, 0);      // 200 no es un porcentaje
            EqAttr(smart2, 4, 1, 202, 77, 0);
            EqAttr(smart2, 4, 2, 190, 0, 45);
            DiskHealth s2 = new DiskHealth();
            DiskProbe.ParseSmart(smart2, 4, s2);
            T.Check("SMART: un valor de vida útil que no es un porcentaje se descarta; sin el 194 vale el 190; lo que no viene queda sin dato",
                s2.LifeLeftPct == 77 && s2.TempC == 45 && s2.Reallocated == -1 && s2.Pending == -1 && s2.PowerOnHours == -1, s2.LifeLeftPct + " % / " + s2.TempC + " °C");
            DiskHealth s3 = new DiskHealth(), s4 = new DiskHealth();
            DiskProbe.ParseSmart(new byte[365], 4, s3);
            DiskProbe.ParseSmart(null, 0, s3);
            DiskProbe.ParseSmart(new byte[366], 4, s4);
            T.Check("SMART: una tabla incompleta no se interpreta; una vacía se lee sin datos",
                !s3.Smart && s4.Smart && s4.LifeLeftPct == -1 && s4.TempC == -1 && s4.Reallocated == -1, null);

            // 2. Veredicto de un SSD NVMe.
            DiskVerdict v = DiskRules.Evaluate(false, 0, EqNvme());
            T.Check("NVMe sano", v.Level == DiskLevel.Ok && v.Problems.Count == 0 && v.Notes.Count == 0 && v.Word == "Sano", v.Word);
            DiskHealth n = EqNvme();
            n.SparePct = 5;
            v = DiskRules.Evaluate(false, 0, n);
            T.Check("NVMe: bloques de reserva por debajo del mínimo = en riesgo",
                v.Level == DiskLevel.Bad && v.Problems.Count == 1 && v.Problems[0].Contains("5 %") && v.Word == "En riesgo", string.Join(" ", v.Problems.ToArray()));
            n = EqNvme(); n.SparePct = -1; n.CriticalWarning = 0x1;
            bool spareFlag = DiskRules.Evaluate(false, 0, n).Level == DiskLevel.Bad;
            n = EqNvme(); n.CriticalWarning = 0x4;
            bool degraded = DiskRules.Evaluate(false, 0, n).Level == DiskLevel.Bad;
            n = EqNvme(); n.CriticalWarning = 0x8;
            bool readOnly = DiskRules.Evaluate(false, 0, n).Level == DiskLevel.Bad;
            n = EqNvme(); n.CriticalWarning = 0x10;
            bool backupCell = DiskRules.Evaluate(false, 0, n).Level == DiskLevel.Warn;
            T.Check("NVMe: los avisos críticos del propio disco (reserva, fiabilidad, solo lectura = en riesgo; protección contra cortes = atención)",
                spareFlag && degraded && readOnly && backupCell, spareFlag + " " + degraded + " " + readOnly + " " + backupCell);
            n = EqNvme(); n.UsedPct = 89;
            bool wear89 = DiskRules.Evaluate(false, 0, n).Level == DiskLevel.Ok;
            n = EqNvme(); n.UsedPct = 90;
            bool wear90 = DiskRules.Evaluate(false, 0, n).Level == DiskLevel.Warn;
            n = EqNvme(); n.UsedPct = 104;
            v = DiskRules.Evaluate(false, 0, n);
            T.Check("NVMe: el desgaste avisa desde el 90 % y por sí solo nunca pasa de «Atención»",
                wear89 && wear90 && v.Level == DiskLevel.Warn && v.Problems[0].Contains("104 %") && v.Word == "Atención", v.Problems[0]);
            n = EqNvme(); n.MediaErrors = 1;
            string oneError = DiskRules.Evaluate(false, 0, n).Problems[0];
            n = EqNvme(); n.MediaErrors = 3;
            v = DiskRules.Evaluate(false, 0, n);
            T.Check("NVMe: errores de datos, en singular y en plural",
                v.Level == DiskLevel.Warn && v.Problems[0] == "Registró 3 errores de datos que no pudo corregir." &&
                oneError == "Registró 1 error de datos que no pudo corregir.", v.Problems[0]);
            n = EqNvme(); n.TempC = 69;
            bool t69 = DiskRules.Evaluate(false, 0, n).Level == DiskLevel.Ok;
            n = EqNvme(); n.TempC = 70;
            bool t70 = DiskRules.Evaluate(false, 0, n).Level == DiskLevel.Warn;
            n = EqNvme(); n.TempC = -1; n.CriticalWarning = 0x2;
            v = DiskRules.Evaluate(false, 0, n);
            T.Check("NVMe: demasiado caliente desde 70 °C, o cuando lo dice el propio disco",
                t69 && t70 && v.Level == DiskLevel.Warn && v.Problems[0].StartsWith("Avisa de que su temperatura", StringComparison.Ordinal), v.Problems[0]);
            n = EqNvme(); n.OverTempMinutes = 12;
            v = DiskRules.Evaluate(false, 0, n);
            T.Check("NVMe: el tiempo que pasó caliente es un dato, no un problema",
                v.Level == DiskLevel.Ok && v.Problems.Count == 0 && v.Notes.Count == 1 && v.Notes[0].Contains("12 minutos"), v.Notes.Count > 0 ? v.Notes[0] : null);
            n = EqNvme(); n.CriticalWarning = 0x4; n.MediaErrors = 3;
            v = DiskRules.Evaluate(false, 0, n);
            T.Check("Disco: lo grave va delante de lo leve",
                v.Level == DiskLevel.Bad && v.Problems.Count == 2 && v.Problems[0].Contains("fiabilidad"), string.Join(" ", v.Problems.ToArray()));

            // 3. Veredicto de un disco SATA.
            T.Check("SATA sano, disco duro o SSD", DiskRules.Evaluate(true, 0, EqSata()).Level == DiskLevel.Ok && DiskRules.Evaluate(false, 0, EqSata()).Level == DiskLevel.Ok, null);
            DiskHealth q = EqSata();
            q.PredictFailure = true;
            v = DiskRules.Evaluate(true, 0, q);
            T.Check("SATA: el aviso de fallo del propio disco = en riesgo", v.Level == DiskLevel.Bad && v.Problems[0].Contains("SMART"), v.Problems[0]);
            q = EqSata(); q.Pending = 2;
            bool pending = DiskRules.Evaluate(true, 0, q).Level == DiskLevel.Warn;
            q = EqSata(); q.Reallocated = 8;
            bool reallocated = DiskRules.Evaluate(true, 0, q).Level == DiskLevel.Warn;
            q = EqSata(); q.Uncorrectable = 1;
            bool uncorrectable = DiskRules.Evaluate(true, 0, q).Level == DiskLevel.Warn;
            T.Check("SATA: sectores ilegibles, sustituidos o sin corregir = atención", pending && reallocated && uncorrectable, pending + " " + reallocated + " " + uncorrectable);
            q = EqSata(); q.CrcErrors = 14;
            v = DiskRules.Evaluate(true, 0, q);
            T.Check("SATA: los errores de cable no cuentan contra el disco",
                v.Level == DiskLevel.Ok && v.Problems.Count == 0 && v.Notes.Count == 1 && v.Notes[0].Contains("cable SATA"), v.Notes.Count > 0 ? v.Notes[0] : null);
            q = EqSata(); q.TempC = 56;
            bool hddHot = DiskRules.Evaluate(true, 0, q).Level == DiskLevel.Warn, ssdFine = DiskRules.Evaluate(false, 0, q).Level == DiskLevel.Ok;
            q = EqSata(); q.TempC = 54;
            bool hddFine = DiskRules.Evaluate(true, 0, q).Level == DiskLevel.Ok;
            q = EqSata(); q.TempC = 70;
            bool ssdHot = DiskRules.Evaluate(false, 0, q).Level == DiskLevel.Warn;
            T.Check("SATA: un disco duro está demasiado caliente desde 55 °C; un SSD, desde 70 °C", hddHot && ssdFine && hddFine && ssdHot,
                hddHot + " " + ssdFine + " " + hddFine + " " + ssdHot);
            q = EqSata(); q.LifeLeftPct = 8;
            bool ssdWorn = DiskRules.Evaluate(false, 0, q).Level == DiskLevel.Warn, hddIgnores = DiskRules.Evaluate(true, 0, q).Level == DiskLevel.Ok;
            q = EqSata(); q.LifeLeftPct = 11;
            bool ssdNotYet = DiskRules.Evaluate(false, 0, q).Level == DiskLevel.Ok;
            T.Check("SATA: a un SSD le queda poca vida desde el 10 %; en un disco duro ese dato no aplica", ssdWorn && hddIgnores && ssdNotYet,
                ssdWorn + " " + hddIgnores + " " + ssdNotYet);

            // 4. Discos que no cuentan nada, y lo que dice Windows.
            v = DiskRules.Evaluate(false, -1, null);
            DiskVerdict win0 = DiskRules.Evaluate(false, 0, null), win1 = DiskRules.Evaluate(false, 1, null), win2 = DiskRules.Evaluate(false, 2, null);
            T.Check("Disco que no entrega sus datos: «Sin datos», o lo que diga Windows",
                v.Level == DiskLevel.NoData && v.Word == "Sin datos" && v.Notes.Count == 1 && win0.Level == DiskLevel.Ok && win0.Notes.Count == 1 &&
                win1.Level == DiskLevel.Warn && win2.Level == DiskLevel.Bad, v.Notes.Count > 0 ? v.Notes[0] : null);
            T.Check("Disco: si Windows lo marca mal, manda aunque sus datos parezcan sanos",
                DiskRules.Evaluate(false, 2, EqNvme()).Level == DiskLevel.Bad && DiskRules.Evaluate(false, 1, EqNvme()).Level == DiskLevel.Warn, null);
            T.Check("Disco: una respuesta vacía no se da por sana", DiskRules.Evaluate(false, -1, new DiskHealth()).Level == DiskLevel.NoData, null);

            // 5. Varios discos: cuál urge, la huella para no repetir avisos y el texto de la notificación.
            DiskInfo d0 = EqDisk(0, "SSD de prueba", "C:", false, 0, EqNvme());
            DiskHealth worn = EqSata();
            worn.Reallocated = 8;
            worn.Pending = 2;
            DiskInfo d1 = EqDisk(1, "SSD SATA de prueba", "D: E:", false, 0, worn);
            DiskHealth dying = EqSata();
            dying.PredictFailure = true;
            DiskInfo d2 = EqDisk(2, "Disco duro de prueba", "", true, 0, dying);
            List<DiskInfo> all = new List<DiskInfo>(new[] { d0, d1, d2 });
            List<DiskInfo> fine = new List<DiskInfo>(new[] { d0 });
            T.Check("Discos: el que más urge es el que está en riesgo",
                DiskRules.Worst(all) == d2 && DiskRules.Worst(new List<DiskInfo>(new[] { d0, d1 })) == d1 && DiskRules.Worst(fine) == null && DiskRules.Worst(null) == null, null);
            T.Check("Discos: la huella de los avisos (disco, nivel y número de problemas)",
                DiskRules.Signature(all) == "1:2:2,2:3:1" && DiskRules.Signature(fine) == "" && DiskRules.Signature(null) == "", DiskRules.Signature(all));
            string[] alertBad = DiskRules.Alert(d2), alertWarn = DiskRules.Alert(d1);
            T.Check("Discos: texto de la notificación",
                alertBad != null && alertBad[0] == "Un disco puede fallar pronto" && alertBad[1].StartsWith("Disco duro de prueba avisa", StringComparison.Ordinal) &&
                alertWarn != null && alertWarn[0] == "Un disco necesita atención" && alertWarn[1].StartsWith("SSD SATA de prueba (D: E:) tiene", StringComparison.Ordinal) &&
                DiskRules.Alert(d0) == null && DiskRules.Alert(null) == null, alertBad == null ? null : alertBad[1]);
            T.Check("Disco: consejo según el veredicto",
                d0.Advice() == "" && d1.Advice().Contains("copia de seguridad") && d2.Advice().StartsWith("Copia ya", StringComparison.Ordinal), null);

            // 6. Lo que se enseña de cada disco.
            DiskInfo shown = EqDisk(0, "SSD de prueba", "C:", false, 0, h);       // el registro NVMe interpretado arriba
            List<string[]> facts = shown.Facts(), sataFacts = d1.Facts();
            T.Check("Disco: los datos que se muestran salen de lo que se leyó",
                shown.Verdict.Level == DiskLevel.Ok && shown.Label == "SSD de prueba (C:)" && EqFact(facts, "Temperatura") == "55 °C" &&
                EqFact(facts, "Desgaste") == "7 % de su vida útil estimada" && EqFact(facts, "Bloques de reserva") == "100 % (mínimo 25 %)" &&
                EqFact(facts, "Datos escritos") == "68 TB" && EqFact(facts, "Errores de datos") == "0" && EqFact(facts, "Según Windows") == "Correcto" &&
                EqFact(facts, "Tiempo encendido") != null && EqFact(sataFacts, "Sectores sustituidos") == "8" && EqFact(sataFacts, "Sectores ilegibles") == "2" &&
                EqFact(sataFacts, "Errores de cable") == "0" && EqFact(sataFacts, "Desgaste") == null, EqFact(facts, "Datos escritos") + " | " + EqFact(facts, "Tiempo encendido"));
        }

        // ------------------------------------------------------------------ temperatura de la gráfica

        private static void TestEquipThermal(TestLog T)
        {
            T.Check("Temperatura: normal, cerca del límite y en el límite",
                ThermalRules.Level(50, 83) == 0 && ThermalRules.Level(79.9, 83) == 0 && ThermalRules.Level(80, 83) == 1 && ThermalRules.Level(82.9, 83) == 1 &&
                ThermalRules.Level(83, 83) == 2 && ThermalRules.Level(95, 83) == 2, null);
            T.Check("Temperatura: si el driver no dice su límite se usa 85 °C",
                ThermalRules.Limit(0) == 85 && ThermalRules.Limit(87) == 87 && ThermalRules.Level(81.9, 0) == 0 && ThermalRules.Level(82, 0) == 1 && ThermalRules.Level(85, 0) == 2, null);
            GpuThermal coolCard = EqReading(48, 83), warmCard = EqReading(71.5, 90);
            T.Check("Temperatura: de varias tarjetas cuenta la más caliente",
                ThermalRules.Hottest(new List<GpuThermal>(new[] { coolCard, warmCard })) == warmCard && ThermalRules.Hottest(new List<GpuThermal>()) == null &&
                ThermalRules.Hottest(null) == null, null);

            // Sesión guardada.
            ThermalSession ses = new ThermalSession();
            ses.Game = "Apex Legends";
            ses.Gpu = "Gráfica de prueba";
            ses.When = new DateTime(2026, 11, 30, 21, 15, 42);
            ses.PeakC = 88.2;
            ses.WarnC = 87;
            ses.Minutes = 52;
            string stored = ses.Format();
            ThermalSession back = ThermalSession.Parse(stored);
            T.Check("Sesión de juego: se guarda y se lee igual",
                stored == "Apex Legends|2026-11-30 21:15:42|88.2|87.0|52|Gráfica de prueba" && back != null && back.Game == ses.Game && back.Gpu == ses.Gpu &&
                back.When == ses.When && back.PeakC == 88.2 && back.WarnC == 87 && back.Minutes == 52 && back.Level == 2, stored);
            ThermalSession odd = new ThermalSession();
            odd.Game = "Juego|con barra";
            odd.When = ses.When;
            odd.PeakC = 70;
            ThermalSession oddBack = ThermalSession.Parse(odd.Format());
            T.Check("Sesión de juego: una barra en el nombre del juego no rompe el formato",
                oddBack != null && oddBack.Game == "Juego con barra" && oddBack.PeakC == 70 && oddBack.Gpu == "" && oddBack.Level == 0, odd.Format());
            T.Check("Sesión de juego: un dato guardado que no se entiende se ignora",
                ThermalSession.Parse(null) == null && ThermalSession.Parse("") == null && ThermalSession.Parse("basura") == null &&
                ThermalSession.Parse("Juego|no es una fecha|80|83|10") == null && ThermalSession.Parse("Juego|2026-11-30 21:15:42|cero|83|10") == null &&
                ThermalSession.Parse("Juego|2026-11-30 21:15:42|0|83|10") == null && ThermalSession.Parse("Juego|2026-11-30 21:15:42|80|83|10") != null, null);

            // Vigilancia mientras se juega, con un reloj inventado.
            DateTime t0 = new DateTime(2026, 1, 1, 20, 0, 0);
            const string game = "Juego de prueba";
            GpuThermal cool = EqReading(60, 83), near = EqReading(81, 83), hot = EqReading(84, 83);
            ThermalWatch w = new ThermalWatch();
            ThermalWatch.Result r = w.Tick(null, null, t0.AddSeconds(-5));
            T.Check("Vigilancia: sin juego abierto no hay sesión", !w.Active && r.Hot == null && r.Ended == null, null);
            r = w.Tick(game, cool, t0);
            T.Check("Vigilancia: al abrir un juego empieza la sesión", w.Active && w.Game == game && r.Hot == null && w.PeakC == 60, null);
            r = w.Tick(game, hot, t0.AddSeconds(5));
            bool spike = r.Hot == null;
            r = w.Tick(game, cool, t0.AddSeconds(10));
            T.Check("Vigilancia: un pico suelto de calor no avisa", spike && r.Hot == null && w.PeakC == 84, null);
            w.Tick(game, near, t0.AddSeconds(15));
            r = w.Tick(game, hot, t0.AddSeconds(20));
            T.Check("Vigilancia: dos lecturas calientes seguidas avisan", r.Hot == hot, null);
            r = w.Tick(game, hot, t0.AddSeconds(25));
            T.Check("Vigilancia: solo avisa una vez por sesión", r.Hot == null, null);
            w.Tick(game, cool, t0.AddSeconds(90));
            r = w.Tick(null, null, t0.AddSeconds(95));
            bool stillOpen = w.Active && r.Ended == null;
            w.Tick(game, cool, t0.AddSeconds(100));
            w.Tick(game, hot, t0.AddSeconds(105));
            r = w.Tick(game, hot, t0.AddSeconds(110));
            T.Check("Vigilancia: reabrir el juego antes de 12 s sigue siendo la misma sesión", stillOpen && w.Active && r.Hot == null, null);
            r = w.Tick(null, null, t0.AddSeconds(121));
            bool waits = w.Active && r.Ended == null;
            r = w.Tick(null, null, t0.AddSeconds(122));
            T.Check("Vigilancia: 12 s después de cerrar el juego la sesión termina y se entrega con su máxima",
                waits && !w.Active && r.Ended != null && r.Ended.Game == game && r.Ended.PeakC == 84 && r.Ended.WarnC == 83 && r.Ended.Minutes == 2 &&
                r.Ended.When == t0.AddSeconds(110) && r.Ended.Gpu == "Gráfica de prueba" && r.Ended.Level == 2, r.Ended == null ? "sin sesión" : r.Ended.Format());
            r = w.Tick(null, null, t0.AddSeconds(130));
            T.Check("Vigilancia: la sesión se entrega una sola vez", r.Ended == null && !w.Active, null);
            w.Tick("Otro juego", hot, t0.AddSeconds(200));
            r = w.Tick("Otro juego", hot, t0.AddSeconds(205));
            T.Check("Vigilancia: una sesión nueva vuelve a avisar", r.Hot == hot && w.Game == "Otro juego", null);
            r = w.Tick(null, null, t0.AddSeconds(220));
            T.Check("Vigilancia: una sesión de menos de un minuto no se guarda", r.Ended == null && !w.Active, null);

            ThermalWatch blind = new ThermalWatch();
            blind.Tick(game, null, t0);
            blind.Tick(game, null, t0.AddSeconds(300));
            r = blind.Tick(null, null, t0.AddSeconds(320));
            T.Check("Vigilancia: si el driver no publica la temperatura no hay sesión que guardar", r.Ended == null && r.Hot == null && !blind.Active, null);

            ThermalWatch noLimit = new ThermalWatch();
            GpuThermal warm = EqReading(83, 0);
            noLimit.Tick(game, warm, t0);
            r = noLimit.Tick(game, warm, t0.AddSeconds(5));
            noLimit.Tick(game, warm, t0.AddSeconds(120));
            ThermalWatch.Result end = noLimit.Tick(null, null, t0.AddSeconds(140));
            T.Check("Vigilancia: sin límite del driver se usa el de 85 °C, también en la sesión guardada",
                r.Hot == warm && end.Ended != null && end.Ended.WarnC == 0 && end.Ended.Level == 1 && end.Ended.Minutes == 2,
                end.Ended == null ? "sin sesión" : end.Ended.Format());

            // Textos.
            T.Check("Textos: los grados no se redondean hacia arriba",
                EquipText.Degrees(82.9) == "82 °C" && EquipText.Degrees(83.0) == "83 °C" && EquipText.Degrees(49.96) == "49 °C" && EquipText.Degrees(84) == "84 °C",
                EquipText.Degrees(82.9));
            T.Check("Textos: aviso mientras se juega",
                EquipText.HotNow(hot) == "La gráfica está a 84 °C: llegó a su límite y baja su rendimiento para protegerse." &&
                EquipText.HotNow(near) == "La gráfica está a 81 °C, a un paso de su límite (83 °C).", EquipText.HotNow(near));
            ThermalSession nearSes = new ThermalSession();
            nearSes.Game = game;
            nearSes.When = ses.When;
            nearSes.PeakC = 85.5;
            nearSes.WarnC = 87;
            T.Check("Textos: resumen de la sesión",
                EquipText.HotSession(ses) == "La gráfica llegó a 88 °C jugando a Apex Legends: alcanzó su límite y bajó su rendimiento." &&
                EquipText.HotSession(nearSes) == "La gráfica llegó a 85 °C jugando a Juego de prueba: se quedó a un paso de su límite (87 °C).", EquipText.HotSession(nearSes));
            List<string> three = new List<string>(new[] { "a", "b", "c" });
            T.Check("Textos: listas, tamaños y ventilador",
                EquipText.Join(three) == "a, b y c" && EquipText.Join(three.GetRange(0, 2)) == "a y b" && EquipText.Join(three.GetRange(0, 1)) == "a" &&
                EquipText.Join(null) == "" && EquipText.Mb(256) == "256 MB" && EquipText.Mb(8192) == "8 GB" && EquipText.Fan(0) == "parado" &&
                EquipText.Fan(1450) == (1450).ToString("N0", CultureInfo.CurrentCulture) + " rpm", EquipText.Fan(1450));

            // Atajo «Reiniciar y entrar en la BIOS»: solo se comprueba el comando que se prepararía. Aquí no se ejecuta nunca.
            T.Check("Reinicio a la BIOS: el comando que se prepara (la autoprueba no lo ejecuta)",
                Firmware.RestartArgs(5) == "/r /fw /t 5" && Firmware.RestartArgs(-3) == "/r /fw /t 0", Firmware.RestartArgs(5));
        }

        // ------------------------------------------------------------------ avisos para Inicio

        private static void TestEquipFindings(TestLog T)
        {
            EquipmentReport e = new EquipmentReport();
            T.Check("Avisos: de un equipo del que no se sabe nada no sale ninguno", e.Findings().Count == 0, e.Findings().Count.ToString(CultureInfo.InvariantCulture));

            e.Uefi = true;
            e.Modules = EqKit("DIMM_A1:8,DIMM_A2:8,DIMM_B1:16,DIMM_B2:16");
            e.Slots = 4;
            e.Ram = RamLayout.Analyze(e.Modules, e.Slots);
            e.Rebar = EqRebar(GpuInfo.Nvidia, "NVIDIA GeForce RTX 3060 Ti", 256);
            DiskHealth dying = EqSata();
            dying.PredictFailure = true;
            e.Disks.Add(EqDisk(0, "SSD de prueba", "C:", false, 0, EqNvme()));
            e.Disks.Add(EqDisk(1, "Disco de prueba", "D:", true, 0, dying));
            ThermalSession hotSes = new ThermalSession();
            hotSes.Game = "Apex Legends";
            hotSes.When = DateTime.Now.AddDays(-2);
            hotSes.PeakC = 88.2;
            hotSes.WarnC = 87;
            hotSes.Minutes = 52;
            e.LastSession = hotSes;

            List<Finding> F = e.Findings();
            Finding disk = EqFind(F, "disk-1"), ram = EqFind(F, "ram-channels"), rebar = EqFind(F, "rebar"), temps = EqFind(F, "temps");
            T.Check("Avisos: un disco en riesgo es crítico",
                disk != null && disk.Severity == Severity.Critico && disk.Title == "El disco Disco de prueba (D:) puede fallar pronto" && disk.Place == "Hardware" &&
                disk.Detail.Contains("SMART") && disk.Detail.Contains("Copia ya") && EqFind(F, "disks") == null, disk == null ? null : disk.Title);
            T.Check("Avisos: memoria mal repartida con arreglo, importante y con el intercambio exacto",
                ram != null && ram.Severity == Severity.Importante && ram.Title == "Memoria mal repartida: 16 GB en el canal A y 32 GB en el canal B" &&
                ram.Detail.StartsWith(e.Ram.Fix(), StringComparison.Ordinal) && ram.Place == "Hardware", ram == null ? null : ram.Title);
            T.Check("Avisos: Resizable BAR apagado con NVIDIA es una sugerencia, con su matiz",
                rebar != null && rebar.Severity == Severity.Sugerencia && rebar.Title == "Resizable BAR está apagado" && rebar.Place == "BIOS" &&
                rebar.Detail.Contains(EquipText.RebarNvidia) && !rebar.Detail.Contains(EquipText.LegacyBoot), rebar == null ? null : rebar.Title);
            T.Check("Avisos: la gráfica llegó a su límite en la última sesión de juego",
                temps != null && temps.Severity == Severity.Importante && temps.Title == "La gráfica llegó a 88 °C jugando a Apex Legends" &&
                temps.Detail.StartsWith("Alcanzó su límite (87 °C)", StringComparison.Ordinal), temps == null ? null : temps.Title);
            bool linked = F.Count == 4;
            foreach (Finding f in F) if (f.Page != EquipmentReport.PageKey || string.IsNullOrEmpty(f.Anchor)) linked = false;
            T.Check("Avisos: todos llevan la página Equipo y la fila que los explica", linked, EqCount(F.Count, "aviso", "avisos"));

            SystemReport rep = new SystemReport();
            rep.Equip = e;
            bool classified = true;
            foreach (Finding f in F)
            {
                UI.Advice adv = UI.Copy.Classify(f, rep);
                if (adv.Go != EquipmentReport.PageKey || adv.GoAnchor != f.Anchor || adv.Section < 0 || adv.Place != f.Place || adv.Title != f.Title) classified = false;
            }
            UI.Advice crit = disk != null ? UI.Copy.Classify(disk, rep) : null;
            T.Check("Inicio: los avisos del equipo se muestran tal cual y con su enlace a la página Equipo",
                classified && crit != null && crit.Section == 0 && crit.Severity == "Crítico", null);

            // Resizable BAR según el caso.
            e.Uefi = false;
            Finding legacy = EqFind(e.Findings(), "rebar");
            e.Uefi = true;
            e.Rebar = EqRebar(GpuInfo.Intel, "Intel(R) Arc(TM) A750 Graphics", 256);
            Finding arcOff = EqFind(e.Findings(), "rebar");
            e.Laptop = true;
            bool laptopSilent = EqFind(e.Findings(), "rebar") == null;
            e.Laptop = false;
            e.Rebar = EqRebar(GpuInfo.Amd, "AMD Radeon RX 6700 XT", 16384);
            Finding rebarOn = EqFind(e.Findings(), "rebar");
            e.Rebar = EqRebar(GpuInfo.Nvidia, "NVIDIA GeForce GTX 1660", 256);
            bool unsupportedSilent = EqFind(e.Findings(), "rebar") == null;
            e.Rebar = null;
            bool noCardSilent = EqFind(e.Findings(), "rebar") == null;
            T.Check("Avisos: Resizable BAR según el caso (arranque heredado, Intel Arc, portátil, activado, no admitido, sin tarjeta)",
                legacy != null && legacy.Detail.Contains(EquipText.LegacyBoot) && arcOff != null && arcOff.Severity == Severity.Importante &&
                !arcOff.Detail.Contains(EquipText.RebarNvidia) && laptopSilent && rebarOn != null && rebarOn.Severity == Severity.Correcto && rebarOn.Place == null &&
                unsupportedSilent && noCardSilent, null);

            // Memoria según el reparto.
            e.Ram = RamLayout.Analyze(EqKit("DIMM_A1:16,DIMM_A2:16"), 4);
            Finding same = EqFind(e.Findings(), "ram-channels");
            e.Ram = RamLayout.Analyze(EqKit("DIMM_A1:8,DIMM_B1:16"), 2);
            Finding uneven = EqFind(e.Findings(), "ram-channels");
            e.Ram = RamLayout.Analyze(EqKit("DIMM_A2:16"), 2);
            Finding single = EqFind(e.Findings(), "ram-channels");
            e.Ram = RamLayout.Analyze(EqKit("DIMM_A2:16,DIMM_B2:16"), 4);
            Finding balanced = EqFind(e.Findings(), "ram-channels");
            e.Ram = RamLayout.Analyze(EqKit("DIMM1:8,DIMM2:8"), 2);
            bool unknownSilent = EqFind(e.Findings(), "ram-channels") == null;
            T.Check("Avisos: memoria según el reparto (mismo canal, desigual, un módulo, doble canal, desconocido)",
                same != null && same.Severity == Severity.Importante && same.Title == "La memoria trabaja en un solo canal" &&
                uneven != null && uneven.Severity == Severity.Sugerencia && single != null && single.Severity == Severity.Sugerencia &&
                balanced != null && balanced.Severity == Severity.Correcto && balanced.Place == null && unknownSilent, null);

            // Discos según su veredicto.
            e.Disks.Clear();
            DiskHealth worn = EqSata();
            worn.Reallocated = 8;
            e.Disks.Add(EqDisk(0, "SSD de prueba", "C:", false, 0, EqNvme()));
            e.Disks.Add(EqDisk(3, "SSD SATA de prueba", "", false, 0, worn));
            Finding warnDisk = EqFind(e.Findings(), "disk-3");
            e.Disks.RemoveAt(1);
            Finding oneOk = EqFind(e.Findings(), "disks");
            e.Disks.Add(EqDisk(1, "Disco duro de prueba", "D:", true, 0, EqSata()));
            Finding twoOk = EqFind(e.Findings(), "disks");
            e.Disks.Add(EqDisk(2, "Disco externo de prueba", "", false, -1, null));
            bool noDataSilent = EqFind(e.Findings(), "disks") == null;
            T.Check("Avisos: discos según su veredicto (atención, todos sanos, alguno sin datos)",
                warnDisk != null && warnDisk.Severity == Severity.Importante && warnDisk.Title == "El disco SSD SATA de prueba necesita atención" &&
                oneOk != null && oneOk.Severity == Severity.Correcto && oneOk.Title == "El disco no avisa de fallos" &&
                twoOk != null && twoOk.Title == "Los 2 discos no avisan de fallos" && noDataSilent, null);

            // Temperatura de la última sesión.
            hotSes.When = DateTime.Now.AddDays(-45);
            bool oldSilent = EqFind(e.Findings(), "temps") == null;
            hotSes.When = DateTime.Now.AddDays(-2);
            hotSes.PeakC = 85.5;
            Finding nearLimit = EqFind(e.Findings(), "temps");
            hotSes.PeakC = 70;
            bool coolSilent = EqFind(e.Findings(), "temps") == null;
            T.Check("Avisos: la temperatura solo cuenta si la sesión fue reciente y la gráfica llegó cerca de su límite",
                oldSilent && nearLimit != null && nearLimit.Detail.StartsWith("Se quedó a un paso de su límite (87 °C)", StringComparison.Ordinal) && coolSilent, null);

            string text = e.ToText();
            T.Check("Informe de texto de un equipo inventado",
                text.StartsWith("==== Equipo (solo lectura) ====", StringComparison.Ordinal) && text.Contains("Memoria:") && text.Contains("Disco 0:"), null);

            // El ventilador de la gráfica en el informe: en marcha, parado o sin dato (nunca un "0 rpm" inventado).
            GpuThermal fanCard = EqReading(61, 87);
            e.Thermals.Clear();
            e.Thermals.Add(fanCard);
            fanCard.FanRpm = 1450;
            fanCard.MaxFanRpm = 3400;
            bool spinning = e.ToText().Contains("Gráfica de prueba a 61.0 °C (se frena a 87 °C), ventilador a " + EquipText.Fan(1450));
            fanCard.FanRpm = 0;
            bool stopped = e.ToText().Contains(", ventilador parado");
            fanCard.MaxFanRpm = 0;
            bool noFan = !e.ToText().Contains("ventilador");
            T.Check("Informe de texto: ventilador de la gráfica en marcha, parado o sin dato", spinning && stopped && noFan, null);
        }

        // ------------------------------------------------------------------ lecturas reales (solo lectura)

        private static void TestEquipLive(TestLog T)
        {
            Stopwatch sw = Stopwatch.StartNew();
            EquipmentReport e = EquipmentReport.Detect(HardwareInfo.Detect());
            long ms = sw.ElapsedMilliseconds;
            T.Check("Lectura real del equipo, sin errores",
                e != null && e.Ram != null && e.Profile != null && e.Disks != null && e.Thermals != null && e.Ram.Modules == e.Modules.Count && e.Ram.Slots == e.Slots, ms + " ms");
            T.Info("Arranque: " + (e.Uefi == true ? "UEFI" : (e.Uefi == false ? "heredado (BIOS/CSM)" : "desconocido")) +
                   "; guía de BIOS: " + BiosGuide.NameOf(e.GuideBrand()) + (e.Brand == null ? " (la placa no dice su marca)" : ""));
            T.Info("Memoria: " + e.Ram.Title() + " (" + EqCount(e.Modules.Count, "módulo", "módulos") + ", " + EqCount(e.Slots, "ranura", "ranuras") + ")");
            T.Info("Perfil de memoria: " + e.Profile.Title());
            T.Info("Resizable BAR: " + (e.Rebar != null ? e.Rebar.Title() + (e.Rebar.LargestMb > 0 ? " (mayor rango: " + e.Rebar.LargestMb + " MB)" : "") : "sin tarjeta gráfica"));

            bool disksOk = true;
            foreach (DiskInfo d in e.Disks)
            {
                if (d.Number < 0 || d.Name.Length == 0 || d.Verdict == null || d.Verdict.Level != DiskRules.Evaluate(d.Hdd, d.WindowsHealth, d.Health).Level) disksOk = false;
                T.Info("Disco " + d.Number + ": " + d.Kind + ", " + (d.Verdict != null ? d.Verdict.Word : "sin veredicto") +
                       (d.Health != null && d.Health.TempC > 0 ? ", " + d.Health.TempC + " °C" : "") + (d.Health == null ? ", no entrega sus datos de salud" : ""));
            }
            T.Check("Lectura real: cada disco tiene un veredicto coherente con las reglas", disksOk, EqCount(e.Disks.Count, "disco", "discos"));

            bool temps = true;
            foreach (GpuThermal t in e.Thermals)
            {
                if (t.Celsius <= 0 || t.Celsius > 150 || (t.WarnC != 0 && t.WarnC <= 30)) temps = false;
                T.Info("Gráfica: " + t.Celsius.ToString("0.0", CultureInfo.InvariantCulture) + " °C" +
                       (t.WarnC > 0 ? ", empieza a frenarse a " + t.WarnC.ToString("0", CultureInfo.InvariantCulture) + " °C" : ", el driver no dice su límite") +
                       ", ventilador " + EquipText.Fan(t.FanRpm));
            }
            if (e.Thermals.Count == 0) T.Info("Gráfica: el driver no publica su temperatura en este equipo");
            T.Check("Lectura real: las temperaturas leídas son plausibles", temps, EqCount(e.Thermals.Count, "sensor", "sensores"));

            List<Finding> F = e.Findings();
            bool linked = true;
            foreach (Finding f in F) if (f.Page != EquipmentReport.PageKey || string.IsNullOrEmpty(f.Anchor) || string.IsNullOrEmpty(f.Title)) linked = false;
            T.Check("Lectura real: los avisos llevan página y fila", linked, EqCount(F.Count, "aviso", "avisos"));
            foreach (Finding f in F) T.Info("  [" + Finding.SeverityText(f.Severity) + "] " + f.Title);

            BiosGuide guide = e.Guide();
            T.Check("Lectura real: hay guía de BIOS para este equipo",
                guide != null && BiosGuide.Known(guide.Id) && guide.MemorySteps().Count >= 3 && guide.RebarSteps().Count >= 3, guide == null ? null : guide.Name);
            string text = e.ToText();
            T.Check("Lectura real: el informe de texto se genera", text.Contains("==== Equipo (solo lectura) ====") && text.Contains("Memoria:") && text.Contains("Perfil:"), null);

            List<DiskInfo> quick = EquipmentReport.ReadDisks();
            bool quickOk = quick != null;
            if (quick != null) foreach (DiskInfo d in quick) if (d.Number < 0 || d.Verdict == null) quickOk = false;
            T.Check("Lectura real: la revisión rápida de discos (la del arranque oculto) responde", quickOk,
                quick == null ? null : EqCount(quick.Count, "disco", "discos") + ", huella de avisos «" + DiskRules.Signature(quick) + "»");
            T.Check("Lectura real: los sensores de la gráfica se pueden leer otra vez", GpuSensors.Read() != null, null);
        }
    }
}
