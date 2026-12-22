using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    // Página Equipo: hardware desaprovechado (memoria mal repartida, perfil de memoria apagado, Resizable BAR apagado),
    // salud de los discos y temperatura de la gráfica. Todo es de SOLO LECTURA: aquí no hay nada que aplicar ni que deshacer.
    // Las reglas son funciones puras (reciben datos y devuelven un veredicto) para poder probarlas sin el hardware delante.

    // =====================================================================
    //  Memoria: reparto por canales
    // =====================================================================
    public sealed class RamModule
    {
        public string Locator = "", Bank = "", Part = "", Maker = "";
        public long Bytes;
        /// <summary>Velocidad a la que funciona ahora y velocidad para la que se vendió (0 = no se sabe).</summary>
        public int Configured, Rated;
        public int MilliVolts, MemType, FormFactor;
        /// <summary>Canal ("A", "B"...) según el nombre de la ranura, o null si la placa no lo indica.</summary>
        public string Channel;
        public int Socket;

        public int Gb { get { return (int)Math.Round(Bytes / (double)(1L << 30)); } }

        /// <summary>Número de la ranura dentro de su canal (el 2 de "DIMM_A2"), o -1.</summary>
        public int Index
        {
            get
            {
                Match m = Regex.Match(Locator ?? "", @"(\d+)\D*$");
                int n;
                return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : -1;
            }
        }
    }

    public enum RamVerdict
    {
        /// <summary>La placa no dice en qué canal está cada ranura (o la memoria va soldada): no se opina.</summary>
        Unknown,
        Balanced,
        /// <summary>Un solo módulo que se puede acompañar de otro.</summary>
        Single,
        /// <summary>Varios módulos, todos en el mismo canal.</summary>
        SameChannel,
        /// <summary>Canales con distinta cantidad, y cambiando un módulo de sitio quedan iguales.</summary>
        UnevenFixable,
        Uneven,
        /// <summary>Más de dos canales (estaciones de trabajo): no se opina.</summary>
        ManyChannels
    }

    public sealed class RamAdvice
    {
        public RamVerdict Verdict = RamVerdict.Unknown;
        /// <summary>Canal -> GB instalados en él.</summary>
        public readonly SortedDictionary<string, int> PerChannel = new SortedDictionary<string, int>(StringComparer.Ordinal);
        /// <summary>Arreglo: intercambiar SwapA con SwapB o, si SwapB es null, pasar SwapA a una ranura libre del canal MoveTo.</summary>
        public RamModule SwapA, SwapB;
        public string MoveTo;
        /// <summary>Los módulos son DIMM o SODIMM: se pueden cambiar de ranura.</summary>
        public bool Removable;
        public bool MixedKits;
        public int Slots, Modules, TotalGb;

        public bool Problem
        {
            get { return Verdict == RamVerdict.SameChannel || Verdict == RamVerdict.UnevenFixable || Verdict == RamVerdict.Uneven; }
        }

        /// <summary>"16 GB en el canal A y 32 GB en el canal B".</summary>
        public string Channels()
        {
            List<string> parts = new List<string>();
            foreach (KeyValuePair<string, int> kv in PerChannel) parts.Add(Lang.F("{0} GB en el canal {1}", kv.Value, kv.Key));
            return Lang.And(parts);
        }

        public string Title()
        {
            switch (Verdict)
            {
                case RamVerdict.Balanced: return Lang.F("Memoria en doble canal: {0} GB en cada canal", TotalGb / 2);
                case RamVerdict.Single: return "Un solo módulo de memoria: trabaja en un canal";
                case RamVerdict.SameChannel: return Lang.F("Los {0} módulos de memoria están en el mismo canal", Modules);
                case RamVerdict.UnevenFixable:
                case RamVerdict.Uneven: return Lang.F("Memoria mal repartida: {0}", Channels());
                case RamVerdict.ManyChannels:
                    // Con varios procesadores las letras de canal se repiten en cada uno: contarlas daría un número falso.
                    return PerChannel.Count > 2 ? Lang.F("Memoria repartida en {0} canales", PerChannel.Count) : "Memoria repartida entre varios procesadores";
                default: return "No se puede saber cómo está repartida la memoria";
            }
        }

        public string Line()
        {
            switch (Verdict)
            {
                case RamVerdict.Balanced: return "Los dos canales tienen la misma cantidad: es el reparto correcto.";
                case RamVerdict.Single: return "Con un segundo módulo igual en el otro canal trabajaría en doble canal.";
                case RamVerdict.SameChannel: return "Así trabajan en un solo canal. Pasa uno de ellos a una ranura del otro canal.";
                case RamVerdict.UnevenFixable: return Fix();
                case RamVerdict.Uneven: return "Solo la parte que coincide en los dos canales trabaja en doble canal.";
                case RamVerdict.ManyChannels: return "Es una plataforma de más de dos canales: TweakLedger no opina sobre su reparto.";
                default:
                    return Modules == 1 ? "La memoria va soldada o es la única ranura del equipo: no hay nada que mover."
                                        : "La placa no indica a qué canal pertenece cada ranura.";
            }
        }

        /// <summary>El cambio de módulos que deja los dos canales iguales, o "" si no hay uno.</summary>
        public string Fix()
        {
            if (SwapA == null) return "";
            if (SwapB != null)
                return Lang.F("Intercambia el módulo de {0} GB de {1} con el de {2} GB de {3}" +
                       ": quedarán {4} GB en cada canal.", SwapA.Gb, SwapA.Locator, SwapB.Gb, SwapB.Locator, TotalGb / 2);
            return Lang.F("Pasa el módulo de {0} GB de {1} a la ranura libre del canal {2}" +
                   ": quedarán {3} GB en cada canal.", SwapA.Gb, SwapA.Locator, MoveTo, TotalGb / 2);
        }
    }

    public static class RamLayout
    {
        public static string TypeName(int smbiosType)
        {
            switch (smbiosType)
            {
                case 20: return "DDR";
                case 21: return "DDR2";
                case 24: return "DDR3";
                case 26: return "DDR4";
                case 27: return "LPDDR";
                case 28: return "LPDDR2";
                case 29: return "LPDDR3";
                case 30: return "LPDDR4";
                case 34: return "DDR5";
                case 35: return "LPDDR5";
                default: return "";
            }
        }

        /// <summary>Memoria de bajo consumo: siempre va soldada a la placa.</summary>
        public static bool LowPower(int smbiosType) { return (smbiosType >= 27 && smbiosType <= 30) || smbiosType == 35; }

        private static string Letter(string digit)
        {
            int n;
            if (!int.TryParse(digit, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 0 || n > 7) return null;
            return ((char)('A' + n)).ToString();
        }

        /// <summary>
        /// Canal de memoria a partir de los nombres que la placa da a la ranura (los mismos que salen en el Administrador de
        /// tareas). Cada fabricante los escribe a su manera; si ninguno de los formatos conocidos encaja devuelve null y
        /// TweakLedger no opina, en vez de adivinar.
        /// </summary>
        public static string ChannelOf(string locator, string bank)
        {
            string loc = (locator ?? "").ToUpperInvariant(), bk = (bank ?? "").ToUpperInvariant();
            string[] both = { loc, bk };
            Match m;
            // Intel desde la 12.ª generación: "Controller0-ChannelA-DIMM0". Cada controlador es un canal; "ChannelA/B" son subcanales.
            foreach (string s in both)
            {
                m = Regex.Match(s, @"CONTROLLER\s*(\d)");
                if (m.Success) return Letter(m.Groups[1].Value);
            }
            // "ChannelA-DIMM0" (Intel), "P0 CHANNEL A" (AMD)
            foreach (string s in both)
            {
                m = Regex.Match(s, @"CHANNEL[\s_\-]*([A-H])(?![A-Z0-9])");
                if (m.Success) return m.Groups[1].Value;
            }
            // "DIMM_A1", "DIMMB2", "DIMM A1"
            m = Regex.Match(loc, @"DIMM[\s_\-]*([A-H])[\s_\-]*\d");
            if (m.Success) return m.Groups[1].Value;
            // "A1", "DDR4_B2", "Slot B2": la ranura termina en letra y número
            m = Regex.Match(loc, @"(?:^|[^A-Z0-9])([A-H])[\s_\-]?\d\s*$");
            if (m.Success) return m.Groups[1].Value;
            // "CHANNEL 0"
            foreach (string s in both)
            {
                m = Regex.Match(s, @"CHANNEL[\s_\-]*(\d)");
                if (m.Success) return Letter(m.Groups[1].Value);
            }
            return null;
        }

        /// <summary>Número de procesador en equipos con más de uno ("P1 CHANNEL A", "CPU2_DIMM_A1"); 0 si no se indica.</summary>
        public static int SocketOf(string locator, string bank)
        {
            foreach (string s in new[] { (locator ?? "").ToUpperInvariant(), (bank ?? "").ToUpperInvariant() })
            {
                Match m = Regex.Match(s, @"(?:^|[^A-Z0-9])(?:CPU|NODE|P)\s*(\d+)(?![A-Z0-9])");
                int n;
                if (m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return n;
            }
            return 0;
        }

        public static RamAdvice Analyze(List<RamModule> modules, int slots)
        {
            RamAdvice a = new RamAdvice();
            a.Slots = slots;
            if (modules == null || modules.Count == 0) return a;
            a.Modules = modules.Count;
            bool removable = true, known = true;
            HashSet<string> kinds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<int> sockets = new HashSet<int>();
            Dictionary<string, List<RamModule>> byChannel = new Dictionary<string, List<RamModule>>(StringComparer.Ordinal);
            foreach (RamModule m in modules)
            {
                a.TotalGb += m.Gb;
                if ((m.FormFactor != 8 && m.FormFactor != 12) || LowPower(m.MemType)) removable = false;     // 8 = DIMM, 12 = SODIMM
                kinds.Add(m.Gb.ToString(CultureInfo.InvariantCulture) + "|" + (m.Part ?? "").Trim());
                sockets.Add(m.Socket);
                if (m.Channel == null) { known = false; continue; }
                List<RamModule> l;
                if (!byChannel.TryGetValue(m.Channel, out l)) byChannel[m.Channel] = l = new List<RamModule>();
                l.Add(m);
            }
            a.Removable = removable;
            a.MixedKits = kinds.Count > 1;
            if (modules.Count == 1)
            {
                // Un módulo soldado puede llevar los dos canales dentro: solo se opina de módulos que se pueden acompañar de otro.
                if (removable && slots != 1) a.Verdict = RamVerdict.Single;
                return a;
            }
            if (!known) return a;
            foreach (KeyValuePair<string, List<RamModule>> kv in byChannel)
            {
                int gb = 0;
                foreach (RamModule m in kv.Value) gb += m.Gb;
                a.PerChannel[kv.Key] = gb;
            }
            if (sockets.Count > 1 || byChannel.Count > 2) { a.Verdict = RamVerdict.ManyChannels; return a; }
            if (byChannel.Count == 1)
            {
                // Si la placa no tiene más ranuras que módulos, "todos en el mismo canal" solo puede ser un dato mal rellenado.
                if (slots > 0 && slots <= modules.Count) { a.PerChannel.Clear(); return a; }
                a.Verdict = RamVerdict.SameChannel;
                return a;
            }
            List<string> keys = new List<string>(a.PerChannel.Keys);
            int s1 = a.PerChannel[keys[0]], s2 = a.PerChannel[keys[1]];
            if (s1 == s2) { a.Verdict = RamVerdict.Balanced; return a; }
            bool fix = removable && FindFix(a, byChannel[keys[0]], byChannel[keys[1]], s1, s2, keys[0], keys[1], slots);
            a.Verdict = fix ? RamVerdict.UnevenFixable : RamVerdict.Uneven;
            return a;
        }

        /// <summary>
        /// Busca el cambio más simple que deja los dos canales iguales. Entre varios intercambios posibles prefiere el que deja
        /// módulos iguales en la misma ranura de cada canal (A1 con B1, A2 con B2) y los más grandes en las ranuras de número alto,
        /// que son las que los manuales mandan llenar primero.
        /// </summary>
        private static bool FindFix(RamAdvice a, List<RamModule> l1, List<RamModule> l2, int s1, int s2, string k1, string k2, int slots)
        {
            int bestMismatch = int.MaxValue;
            long bestTie = long.MinValue;
            foreach (RamModule x in l1)
            {
                foreach (RamModule y in l2)
                {
                    if (s1 - x.Gb + y.Gb != s2 - y.Gb + x.Gb) continue;
                    Dictionary<int, int> c1 = new Dictionary<int, int>(), c2 = new Dictionary<int, int>();
                    foreach (RamModule m in l1) c1[m.Index] = m == x ? y.Gb : m.Gb;     // el módulo y pasa a la ranura de x
                    foreach (RamModule m in l2) c2[m.Index] = m == y ? x.Gb : m.Gb;
                    HashSet<int> idx = new HashSet<int>(c1.Keys);
                    idx.UnionWith(c2.Keys);
                    int mismatch = 0;
                    long tie = 0;
                    foreach (int i in idx)
                    {
                        int g1, g2;
                        c1.TryGetValue(i, out g1);
                        c2.TryGetValue(i, out g2);
                        if (g1 != g2) mismatch++;
                        tie += (long)i * (g1 + g2);
                    }
                    if (mismatch < bestMismatch || (mismatch == bestMismatch && tie > bestTie))
                    {
                        bestMismatch = mismatch;
                        bestTie = tie;
                        a.SwapA = x;
                        a.SwapB = y;
                    }
                }
            }
            if (a.SwapA != null) return true;

            // Sin intercambio posible: pasar un módulo del canal más cargado a una ranura libre del otro.
            int diff = Math.Abs(s1 - s2);
            if (diff % 2 != 0 || slots < 4 || slots % 2 != 0) return false;
            List<RamModule> big = s1 > s2 ? l1 : l2, small = s1 > s2 ? l2 : l1;
            if (small.Count >= slots / 2) return false;
            foreach (RamModule x in big)
            {
                if (x.Gb != diff / 2) continue;
                a.SwapA = x;
                a.MoveTo = s1 > s2 ? k2 : k1;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ perfil de velocidad

        public static RamProfile Profile(List<RamModule> modules)
        {
            RamProfile p = new RamProfile();
            if (modules == null) return p;
            int type = 0;
            foreach (RamModule m in modules)
            {
                if (m.Configured > 0 && (p.Configured == 0 || m.Configured < p.Configured)) p.Configured = m.Configured;
                if (m.Rated > 0 && (p.Rated == 0 || m.Rated < p.Rated)) p.Rated = m.Rated;
                if (m.MilliVolts > 0) p.MilliVolts = m.MilliVolts;
                if (m.MemType > 0) type = m.MemType;
            }
            p.TypeName = TypeName(type);
            p.Ddr5 = type == 34 || type == 35;
            if (p.Configured <= 0) return p;
            if (p.Rated > 0) p.State = p.Rated - p.Configured >= 200 ? ProfileState.Off : ProfileState.On;
            else if ((type == 26 && p.Configured <= 2666) || (type == 34 && p.Configured <= 4800)) p.State = ProfileState.Base;
            return p;
        }
    }

    public enum ProfileState
    {
        Unknown,
        /// <summary>Los módulos admiten más velocidad de la que usan: el perfil de memoria está apagado.</summary>
        Off,
        On,
        /// <summary>Funciona a la velocidad base del estándar y no se reconoce el modelo: puede que admita más.</summary>
        Base
    }

    public sealed class RamProfile
    {
        public ProfileState State = ProfileState.Unknown;
        public int Configured, Rated, MilliVolts;
        public string TypeName = "";
        public bool Ddr5;

        public string Title()
        {
            switch (State)
            {
                case ProfileState.Off: return Lang.F("La memoria funciona a {0} MHz y admite {1} MHz", Configured, Rated);
                case ProfileState.On: return Lang.F("Perfil de memoria activado: {0} MHz", Configured);
                case ProfileState.Base: return Lang.F("La memoria funciona a su velocidad base: {0} MHz", Configured);
                default: return Configured > 0 ? Lang.F("Memoria a {0} MHz", Configured) : "No se pudo leer la velocidad de la memoria";
            }
        }

        public string Line(bool laptop)
        {
            switch (State)
            {
                case ProfileState.Off:
                    return laptop ? "En un portátil la velocidad la fija el fabricante: casi nunca se puede cambiar."
                                  : "El perfil de memoria (XMP, EXPO o DOCP) está apagado. Se activa en la BIOS y es gratis.";
                case ProfileState.On: return "Ya funciona a la velocidad para la que se vendió.";
                case ProfileState.Base:
                    return "Si la etiqueta de tus módulos indica una velocidad mayor, activa el perfil de memoria en la BIOS.";
                default:
                    return Configured > 0 ? "TweakLedger no reconoce el modelo de los módulos, así que no sabe si admiten más velocidad." : "";
            }
        }
    }

    // =====================================================================
    //  Resizable BAR
    // =====================================================================
    public enum RebarState { Unknown, On, Off, NotSupported }

    public sealed class RebarInfo
    {
        public RebarState State = RebarState.Unknown;
        public string GpuName = "", Vendor = "";
        /// <summary>Mayor rango de memoria que Windows asignó a la tarjeta, en MB (0 = no se pudo leer).</summary>
        public long LargestMb;
        /// <summary>Intel Arc: sin Resizable BAR pierde mucho rendimiento.</summary>
        public bool Required;
        /// <summary>Primeras RTX 30: puede hacer falta actualizar antes el firmware de la tarjeta.</summary>
        public bool EarlyRtx30;

        public string Title()
        {
            switch (State)
            {
                case RebarState.On: return "Resizable BAR activado";
                case RebarState.Off: return "Resizable BAR está apagado";
                case RebarState.NotSupported: return "Resizable BAR no está disponible con tu tarjeta gráfica";
                default: return "No se pudo comprobar Resizable BAR";
            }
        }

        public string Line(bool laptop)
        {
            switch (State)
            {
                case RebarState.On:
                    return Lang.F("El procesador ve de una vez toda la memoria de la tarjeta ({0}).", EquipText.Mb(LargestMb));
                case RebarState.Off:
                    if (laptop) return Lang.F("Tu {0} lo admite, pero en un portátil lo decide el fabricante.", GpuName);
                    return Required ? Lang.F("Tu {0} lo necesita: sin él pierde mucho rendimiento. Se activa en la BIOS.", GpuName)
                                    : Lang.F("Tu {0} lo admite. Se activa en la BIOS y es gratis.", GpuName);
                case RebarState.NotSupported:
                    return GpuName.Length > 0 ? Lang.F("{0} no lo admite: no te pierdes nada.", GpuName) : "No hay una tarjeta gráfica dedicada que lo admita.";
                default:
                    return "Windows no entregó los rangos de memoria de la tarjeta gráfica.";
            }
        }
    }

    public static class RebarRules
    {
        /// <summary>Con Resizable BAR apagado, el mayor rango de una tarjeta gráfica es de 256 MB.</summary>
        public const long ClassicMb = 256;

        /// <summary>true = la tarjeta lo admite, false = no lo admite, null = TweakLedger no lo sabe (modelos profesionales, marcas raras).</summary>
        public static bool? Supports(string vendor, string name, bool integrated)
        {
            if (integrated) return false;
            string n = (name ?? "").ToUpperInvariant();
            Match m;
            if (vendor == GpuInfo.Nvidia)
            {
                if (n.Contains("QUADRO") || n.Contains("TITAN")) return null;
                m = Regex.Match(n, @"RTX\s*(\d{2})\d{2}(?!\d)");
                if (m.Success) return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) >= 30;
                if (Regex.IsMatch(n, @"\b(GTX|GT|GTS)\b")) return false;
                return null;
            }
            if (vendor == GpuInfo.Amd)
            {
                m = Regex.Match(n, @"\bRX\s*(\d{4})(?!\d)");
                if (m.Success) return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) >= 5000;
                if (Regex.IsMatch(n, @"\bRX\s*\d{3}(?!\d)") || Regex.IsMatch(n, @"\b(R5|R7|R9|HD)\b")) return false;
                return null;
            }
            if (vendor == GpuInfo.Intel) return n.Contains("ARC") ? (bool?)true : null;
            return null;
        }

        /// <summary>Estado a partir de lo que admite la tarjeta y del mayor rango de memoria que tiene asignado (0 = sin dato).</summary>
        public static RebarState StateOf(bool? supported, long largestMb)
        {
            if (largestMb > ClassicMb) return RebarState.On;         // lo que cuenta es lo que Windows asignó de verdad
            if (supported == false) return RebarState.NotSupported;
            if (supported == true && largestMb > 0) return RebarState.Off;
            return RebarState.Unknown;
        }

        /// <summary>Primeras RTX 30 de sobremesa: se vendieron antes de que existiera el soporte y necesitan un firmware nuevo.</summary>
        public static bool IsEarlyRtx30(string name)
        {
            string n = (name ?? "").ToUpperInvariant();
            if (n.Contains("LAPTOP") || n.Contains("MOBILE") || n.Contains("MAX-Q")) return false;
            return Regex.IsMatch(n, @"RTX\s*30(?:60\s*TI|70(?!\s*TI)|80(?!\s*TI)|90(?!\s*TI))");
        }

        public static RebarInfo Detect(GpuInfo gpu)
        {
            RebarInfo r = new RebarInfo();
            if (gpu == null) { r.State = RebarState.NotSupported; return r; }
            r.GpuName = gpu.Name;
            r.Vendor = gpu.Vendor;
            bool? supported = Supports(gpu.Vendor, gpu.Name, gpu.Integrated);
            r.Required = gpu.Vendor == GpuInfo.Intel && supported == true;
            r.EarlyRtx30 = gpu.Vendor == GpuInfo.Nvidia && IsEarlyRtx30(gpu.Name);
            r.LargestMb = DeviceMemory.LargestMb(DeviceMemory.Ranges(gpu.PnpId));
            r.State = StateOf(supported, r.LargestMb);
            return r;
        }
    }

    // =====================================================================
    //  Salud de los discos
    // =====================================================================
    public enum DiskLevel { NoData, Ok, Warn, Bad }

    public sealed class DiskVerdict
    {
        public DiskLevel Level = DiskLevel.NoData;
        /// <summary>Lo que está mal, en frases completas.</summary>
        public readonly List<string> Problems = new List<string>();
        /// <summary>Datos que conviene conocer pero no cambian el veredicto.</summary>
        public readonly List<string> Notes = new List<string>();

        public string Word
        {
            get
            {
                switch (Level)
                {
                    case DiskLevel.Ok: return "Sano";
                    case DiskLevel.Warn: return "Atención";
                    case DiskLevel.Bad: return "En riesgo";
                    default: return "Sin datos";
                }
            }
        }
    }

    public static class DiskRules
    {
        /// <summary>Temperatura a partir de la cual un disco está demasiado caliente (los discos duros aguantan menos que los SSD).</summary>
        public const int HotHdd = 55, HotSsd = 70;

        private static string Count(long n, string one, string many)
        {
            return Lang.N(n, one, many, n.ToString("N0", CultureInfo.CurrentCulture));
        }

        /// <summary>
        /// Veredicto de un disco. "En riesgo" queda para lo que el propio disco (o Windows) declara como fallo; los contadores
        /// de desgaste y de sectores dañados son "Atención": un disco puede vivir años con ellos, pero hay que tener copia.
        /// </summary>
        public static DiskVerdict Evaluate(bool hdd, int windowsHealth, DiskHealth h)
        {
            DiskVerdict v = new DiskVerdict();
            List<string> bad = new List<string>(), warn = new List<string>();
            if (windowsHealth == 2) bad.Add("Windows lo marca como «En mal estado».");
            else if (windowsHealth == 1) warn.Add("Windows lo marca con una advertencia.");

            if (h != null && h.Nvme)
            {
                bool lowSpare = h.SparePct >= 0 && h.SpareThresholdPct > 0 && h.SparePct < h.SpareThresholdPct;
                if (lowSpare)
                    bad.Add(Lang.F("Le queda un {0} % de bloques de reserva, por debajo del mínimo de su fabricante ({1} %).", h.SparePct, h.SpareThresholdPct));
                else if ((h.CriticalWarning & 0x1) != 0) bad.Add("Avisa de que se está quedando sin bloques de reserva.");
                if ((h.CriticalWarning & 0x4) != 0) bad.Add("Avisa de que su fiabilidad está degradada.");
                if ((h.CriticalWarning & 0x8) != 0) bad.Add("Se puso en modo de solo lectura para proteger los datos.");
                if ((h.CriticalWarning & 0x10) != 0) warn.Add("Avisa de un fallo en su protección contra cortes de corriente.");
                if (h.MediaErrors > 0)
                    warn.Add(Count(h.MediaErrors, "Registró {0} error de datos que no pudo corregir.", "Registró {0} errores de datos que no pudo corregir."));
                if (h.UsedPct >= 100)
                    warn.Add(Lang.F("Superó la vida útil que estima su fabricante ({0} % gastado). Puede seguir funcionando, pero ya no hay margen.", h.UsedPct));
                else if (h.UsedPct >= 90) warn.Add(Lang.F("Ha gastado el {0} % de su vida útil estimada.", h.UsedPct));
                if ((h.CriticalWarning & 0x2) != 0 || h.TempC >= HotSsd)
                    warn.Add(h.TempC > 0 ? Lang.F("Está a {0} °C: demasiado caliente.", h.TempC) : "Avisa de que su temperatura está fuera de su margen de trabajo.");
                if (h.OverTempMinutes > 0)
                    v.Notes.Add(Count(h.OverTempMinutes, "Ha pasado {0} minuto de su vida por encima de su temperatura de aviso.",
                                                         "Ha pasado {0} minutos de su vida por encima de su temperatura de aviso."));
            }
            else if (h != null)
            {
                if (h.PredictFailure) bad.Add("El propio disco avisa de que puede fallar pronto (aviso SMART).");
                if (h.Pending > 0) warn.Add(Count(h.Pending, "Tiene {0} sector que no consigue leer.", "Tiene {0} sectores que no consigue leer."));
                if (h.Reallocated > 0)
                    warn.Add(Count(h.Reallocated, "Tiene {0} sector dañado que ya sustituyó por uno de reserva.", "Tiene {0} sectores dañados que ya sustituyó por otros de reserva."));
                if (h.Uncorrectable > 0)
                    warn.Add(Count(h.Uncorrectable, "Registró {0} sector con errores que no pudo corregir.", "Registró {0} sectores con errores que no pudo corregir."));
                if (!hdd && h.LifeLeftPct >= 1 && h.LifeLeftPct <= 10) warn.Add(Lang.F("Le queda un {0} % de vida útil según sus propios datos.", h.LifeLeftPct));
                if (h.TempC >= (hdd ? HotHdd : HotSsd)) warn.Add(Lang.F("Está a {0} °C: demasiado caliente.", h.TempC));
                if (h.CrcErrors > 0)
                    v.Notes.Add(Count(h.CrcErrors, "Registró {0} error de comunicación: casi siempre es del cable SATA o de su conector, no del disco.",
                                                   "Registró {0} errores de comunicación: casi siempre son del cable SATA o de su conector, no del disco."));
            }

            bool read = h != null && (h.Nvme || h.Smart);
            if (bad.Count > 0) v.Level = DiskLevel.Bad;
            else if (warn.Count > 0) v.Level = DiskLevel.Warn;
            else if (read || windowsHealth == 0) v.Level = DiskLevel.Ok;
            v.Problems.AddRange(bad);
            v.Problems.AddRange(warn);
            if (!read)
                v.Notes.Add(windowsHealth >= 0 ? "Este disco no entrega sus datos de salud: solo se conoce el estado general que da Windows."
                                               : "Este disco no entrega sus datos de salud. Pasa con discos externos USB y con algunos controladores RAID.");
            return v;
        }

        /// <summary>El disco que más urge mirar ("En riesgo" antes que "Atención"), o null si ninguno avisa.</summary>
        public static DiskInfo Worst(List<DiskInfo> disks)
        {
            DiskInfo worst = null;
            if (disks != null)
                foreach (DiskInfo d in disks)
                    if (d.Verdict.Level >= DiskLevel.Warn && (worst == null || d.Verdict.Level > worst.Verdict.Level)) worst = d;
            return worst;
        }

        /// <summary>
        /// Huella de lo que avisan los discos ahora ("0:3:1,2:2:2" = disco:nivel:número de problemas), para no repetir un aviso
        /// que el usuario ya vio; "" si ningún disco avisa.
        /// </summary>
        public static string Signature(List<DiskInfo> disks)
        {
            List<string> parts = new List<string>();
            if (disks != null)
                foreach (DiskInfo d in disks)
                    if (d.Verdict.Level >= DiskLevel.Warn)
                        parts.Add(d.Number.ToString(CultureInfo.InvariantCulture) + ":" + ((int)d.Verdict.Level).ToString(CultureInfo.InvariantCulture) + ":" +
                                  d.Verdict.Problems.Count.ToString(CultureInfo.InvariantCulture));
            return string.Join(",", parts.ToArray());
        }

        /// <summary>Título y texto del aviso de un disco que necesita atención, para una notificación de Windows.</summary>
        public static string[] Alert(DiskInfo d)
        {
            if (d == null || d.Verdict.Level < DiskLevel.Warn) return null;
            if (d.Verdict.Level == DiskLevel.Bad)
                return new[] { "Un disco puede fallar pronto", Lang.F("{0} avisa de un fallo. Copia ya lo que no quieras perder y abre TweakLedger para ver los detalles.", d.Label) };
            return new[] { "Un disco necesita atención", Lang.F("{0} tiene señales de desgaste. Abre TweakLedger para ver los detalles.", d.Label) };
        }
    }

    public sealed class DiskInfo
    {
        public int Number = -1;
        public string Name = "", Kind = "Disco", Letters = "";
        public bool Hdd, Usb;
        public long Bytes;
        /// <summary>Estado general según Windows: 0 correcto, 1 advertencia, 2 en mal estado, -1 sin dato.</summary>
        public int WindowsHealth = -1;
        public DiskHealth Health;
        public DiskVerdict Verdict = new DiskVerdict();

        public string Label { get { return Letters.Length > 0 ? Lang.F("{0} ({1})", Name, Letters) : Name; } }

        /// <summary>Lo que se pudo leer del disco, como pares "dato, valor" para mostrar.</summary>
        public List<string[]> Facts()
        {
            CultureInfo c = CultureInfo.CurrentCulture;
            List<string[]> l = new List<string[]>();
            DiskHealth h = Health;
            if (h != null)
            {
                if (h.TempC > 0) l.Add(new[] { "Temperatura", h.TempC + " °C" });
                if (h.PowerOnHours >= 0)
                {
                    double years = h.PowerOnHours / 8760.0;
                    l.Add(new[] { "Tiempo encendido", years >= 1 ? Lang.F("{0} horas ({1} años)", h.PowerOnHours.ToString("N0", c), years.ToString("0.#", c))
                                                                 : Lang.F("{0} horas", h.PowerOnHours.ToString("N0", c)) });
                }
                if (h.Nvme)
                {
                    if (h.UsedPct >= 0) l.Add(new[] { "Desgaste", Lang.F("{0} % de su vida útil estimada", h.UsedPct) });
                    if (h.SparePct >= 0)
                        l.Add(new[] { "Bloques de reserva", h.SpareThresholdPct > 0 ? Lang.F("{0} % (mínimo {1} %)", h.SparePct, h.SpareThresholdPct) : Lang.F("{0} %", h.SparePct) });
                    if (h.WrittenTB >= 0) l.Add(new[] { "Datos escritos", Lang.F("{0} TB", h.WrittenTB.ToString(h.WrittenTB >= 10 ? "0" : "0.0", c)) });
                    if (h.MediaErrors >= 0) l.Add(new[] { "Errores de datos", h.MediaErrors.ToString("N0", c) });
                }
                else if (h.Smart)
                {
                    if (!Hdd && h.LifeLeftPct >= 1) l.Add(new[] { "Vida útil restante", Lang.F("{0} % según el disco", h.LifeLeftPct) });
                    if (h.Reallocated >= 0) l.Add(new[] { "Sectores sustituidos", h.Reallocated.ToString("N0", c) });
                    if (h.Pending >= 0) l.Add(new[] { "Sectores ilegibles", h.Pending.ToString("N0", c) });
                    if (h.Uncorrectable >= 0) l.Add(new[] { "Sectores sin corregir", h.Uncorrectable.ToString("N0", c) });
                    if (h.CrcErrors >= 0) l.Add(new[] { "Errores de cable", h.CrcErrors.ToString("N0", c) });
                }
            }
            if (WindowsHealth >= 0)
                l.Add(new[] { "Según Windows", WindowsHealth == 0 ? "Correcto" : (WindowsHealth == 1 ? "Advertencia" : "En mal estado") });
            return l;
        }

        /// <summary>Qué hacer con este disco, según su veredicto.</summary>
        public string Advice()
        {
            switch (Verdict.Level)
            {
                case DiskLevel.Bad:
                    return "Copia ya a otro disco, o a la nube, todo lo que no quieras perder. Después cámbialo: un disco que avisa puede dejar de funcionar de un día para otro.";
                case DiskLevel.Warn:
                    return "Ten una copia de seguridad al día y vuelve a mirar esta página de vez en cuando: si los números suben, cambia el disco.";
                default: return "";
            }
        }
    }

    // =====================================================================
    //  Temperatura de la gráfica
    // =====================================================================
    public static class ThermalRules
    {
        /// <summary>Límite que se usa cuando el driver no dice a qué temperatura empieza a frenarse la tarjeta.</summary>
        public const double FallbackLimitC = 85;
        /// <summary>A esta distancia del límite ya se avisa: la tarjeta está a punto de bajar su rendimiento.</summary>
        public const double MarginC = 3;

        public static double Limit(double warnC) { return warnC > 0 ? warnC : FallbackLimitC; }

        /// <summary>0 = normal, 1 = cerca de su límite, 2 = en su límite (la tarjeta baja su rendimiento para protegerse).</summary>
        public static int Level(double celsius, double warnC)
        {
            double limit = Limit(warnC);
            return celsius >= limit ? 2 : (celsius >= limit - MarginC ? 1 : 0);
        }

        /// <summary>La lectura más caliente de la lista, o null.</summary>
        public static GpuThermal Hottest(List<GpuThermal> list)
        {
            GpuThermal best = null;
            if (list != null)
                foreach (GpuThermal t in list)
                    if (best == null || t.Celsius > best.Celsius) best = t;
            return best;
        }
    }

    /// <summary>La temperatura más alta de la gráfica durante una sesión de juego.</summary>
    public sealed class ThermalSession
    {
        public string Game = "", Gpu = "";
        public DateTime When;
        public double PeakC, WarnC;
        public int Minutes;

        public int Level { get { return ThermalRules.Level(PeakC, WarnC); } }

        public string Format()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            return string.Join("|", new[]
            {
                (Game ?? "").Replace('|', ' '), When.ToString("yyyy-MM-dd HH:mm:ss", c), PeakC.ToString("0.0", c), WarnC.ToString("0.0", c),
                Minutes.ToString(c), (Gpu ?? "").Replace('|', ' ')
            });
        }

        public static ThermalSession Parse(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            string[] p = s.Split('|');
            if (p.Length < 5) return null;
            CultureInfo c = CultureInfo.InvariantCulture;
            ThermalSession t = new ThermalSession();
            t.Game = p[0];
            if (!DateTime.TryParseExact(p[1], "yyyy-MM-dd HH:mm:ss", c, DateTimeStyles.None, out t.When)) return null;
            if (!double.TryParse(p[2], NumberStyles.Float, c, out t.PeakC) || t.PeakC <= 0) return null;
            double.TryParse(p[3], NumberStyles.Float, c, out t.WarnC);
            int.TryParse(p[4], NumberStyles.Integer, c, out t.Minutes);
            if (p.Length > 5) t.Gpu = p[5];
            return t;
        }
    }

    /// <summary>
    /// Sigue la temperatura de la gráfica mientras hay un juego abierto. No lee nada por su cuenta: recibe el juego y la
    /// lectura de cada momento y decide cuándo avisar (una vez por sesión, y solo si el calor se mantiene) y cuándo la sesión terminó.
    /// </summary>
    public sealed class ThermalWatch
    {
        public sealed class Result
        {
            /// <summary>La gráfica acaba de llegar a su límite (o a un paso de él): hay que avisar.</summary>
            public GpuThermal Hot;
            /// <summary>Sesión que acaba de terminar, o null.</summary>
            public ThermalSession Ended;
        }

        /// <summary>Segundos sin el juego para dar la sesión por terminada, y duración mínima para guardarla.</summary>
        public const int EndAfterSeconds = 12, MinSeconds = 60;

        private string game, gpu = "";
        private DateTime start, lastSeen;
        private double peak, warn;
        private int hotStreak;
        private bool notified;

        public bool Active { get { return game != null; } }
        public string Game { get { return game; } }
        public double PeakC { get { return peak; } }

        public Result Tick(string runningGame, GpuThermal reading, DateTime now)
        {
            Result r = new Result();
            if (runningGame != null)
            {
                if (game == null)
                {
                    game = runningGame;
                    start = now;
                    peak = 0;
                    warn = 0;
                    gpu = "";
                    hotStreak = 0;
                    notified = false;
                }
                lastSeen = now;
                if (reading != null)
                {
                    if (reading.Celsius > peak) { peak = reading.Celsius; gpu = reading.Name ?? ""; }
                    if (reading.WarnC > 0) warn = reading.WarnC;
                    // Dos lecturas seguidas: un pico suelto de un segundo no es un problema de refrigeración.
                    hotStreak = ThermalRules.Level(reading.Celsius, reading.WarnC) >= 1 ? hotStreak + 1 : 0;
                    if (hotStreak >= 2 && !notified)
                    {
                        notified = true;
                        r.Hot = reading;
                    }
                }
            }
            else if (game != null && (now - lastSeen).TotalSeconds >= EndAfterSeconds)
            {
                if (peak > 0 && (lastSeen - start).TotalSeconds >= MinSeconds)
                {
                    ThermalSession s = new ThermalSession();
                    s.Game = game;
                    s.Gpu = gpu;
                    s.When = lastSeen;
                    s.PeakC = peak;
                    s.WarnC = warn;
                    s.Minutes = (int)Math.Round((lastSeen - start).TotalMinutes);
                    r.Ended = s;
                }
                game = null;
            }
            return r;
        }
    }

    // =====================================================================
    //  Textos compartidos
    // =====================================================================
    public static class EquipText
    {
        public static string Mb(long mb)
        {
            if (mb >= 1024) return Lang.F("{0} GB", (mb / 1024.0).ToString("0.#", CultureInfo.CurrentCulture));
            return Lang.F("{0} MB", mb);
        }

        /// <summary>Grados enteros, sin redondear hacia arriba: una lectura de 82,9 °C no se muestra como si ya hubiera llegado a 83.</summary>
        public static string Degrees(double c) { return Math.Floor(c + 0.0001).ToString("0", CultureInfo.CurrentCulture) + " °C"; }

        /// <summary>Aviso mientras se juega: la tarjeta acaba de llegar a su límite o está a un paso de él.</summary>
        public static string HotNow(GpuThermal t)
        {
            return ThermalRules.Level(t.Celsius, t.WarnC) >= 2
                ? Lang.F("La gráfica está a {0}: llegó a su límite y baja su rendimiento para protegerse.", Degrees(t.Celsius))
                : Lang.F("La gráfica está a {0}, a un paso de su límite ({1}).", Degrees(t.Celsius), Degrees(ThermalRules.Limit(t.WarnC)));
        }

        /// <summary>Resumen de una sesión de juego en la que la tarjeta llegó a su límite o se quedó cerca.</summary>
        public static string HotSession(ThermalSession s)
        {
            return s.Level >= 2
                ? Lang.F("La gráfica llegó a {0} jugando a {1}: alcanzó su límite y bajó su rendimiento.", Degrees(s.PeakC), s.Game)
                : Lang.F("La gráfica llegó a {0} jugando a {1}: se quedó a un paso de su límite ({2}).", Degrees(s.PeakC), s.Game, Degrees(ThermalRules.Limit(s.WarnC)));
        }

        /// <summary>"parado" o "1.450 rpm".</summary>
        public static string Fan(int rpm) { return rpm > 0 ? Lang.F("{0} rpm", rpm.ToString("N0", CultureInfo.CurrentCulture)) : "parado"; }

        public const string WhyChannels =
            "En doble canal el procesador lee de dos módulos a la vez y la memoria mueve el doble de datos por segundo. " +
            "Se nota sobre todo en los FPS mínimos y en los juegos que dependen del procesador; las gráficas integradas dependen aún más, porque usan esa misma memoria.";

        public const string WhyUneven =
            "Cuando un canal tiene más memoria que el otro, solo la parte que coincide trabaja en doble canal y el resto va en un solo canal. " +
            "En equipos Intel esto se llama modo Flex; AMD no documenta cómo lo resuelven sus procesadores.";

        public const string GainChannels =
            "No hay una cifra fija: depende del juego. Con todo en un solo canal la pérdida es grande; con un reparto desigual es menor. " +
            "Para saber cuánto ganas tú, mide antes y después en la página Medir.";

        public const string SwapCare =
            "Apaga el PC y desenchúfalo antes de tocar los módulos. Si al encender no reconoce toda la memoria o aparecen errores, vuelve a dejarlos como estaban.";

        public const string WhyProfile =
            "Los módulos se venden con un perfil (XMP en Intel; EXPO, DOCP o A-XMP en AMD) que la placa no activa sola: sin él funcionan a la velocidad base del estándar. " +
            "Más velocidad de memoria mejora sobre todo los FPS mínimos.";

        public const string ProfileCare =
            "El perfil cuenta como overclock de la memoria. Si el PC no arranca o da errores, la BIOS vuelve sola a la velocidad base (o puedes restablecerla) y no se pierde nada.";

        public const string WhyRebar =
            "Sin Resizable BAR el procesador solo puede enviar datos a la tarjeta gráfica en trozos de 256 MB; con él accede a toda su memoria de una vez. " +
            "La mejora media es de pocos puntos y depende del juego: algunos ganan bastante más y otros nada.";

        public const string RebarNvidia = "NVIDIA solo lo usa en los juegos de su lista: en el resto, activarlo no cambia nada.";

        public const string RebarEarly =
            "Si después de activarlo sigue apagado, puede que tu tarjeta necesite antes una actualización de firmware: las primeras RTX 3060 Ti, 3070, 3080 y 3090 se vendieron sin él. " +
            "La publica el fabricante de la tarjeta.";

        public const string LegacyBoot =
            "Tu Windows arrancó en modo heredado (BIOS/CSM) y Resizable BAR necesita arranque UEFI. No desactives CSM sin convertir antes el disco de Windows a GPT: dejaría de arrancar.";

        public const string CpuTemp =
            "Windows no entrega la temperatura del procesador sin instalar un driver aparte, y TweakLedger no instala ninguno. Para verla, usa la utilidad del fabricante de tu placa o de tu portátil.";

        public const string HotGpu =
            "Limpia el polvo de la tarjeta y de las rejillas, comprueba que sus ventiladores giran y que la caja saca el aire caliente. " +
            "Si la tarjeta tiene años, cambiar la pasta térmica suele devolverle su temperatura normal.";
    }

    // =====================================================================
    //  Informe
    // =====================================================================
    public sealed class EquipmentReport
    {
        public const string PageKey = "equipo";
        /// <summary>Clave de la preferencia donde se guarda la última sesión de juego con su temperatura máxima.</summary>
        public const string ThermalKey = "thermalLast";
        /// <summary>Clave de la preferencia con la marca de BIOS que eligió el usuario (un id de BiosGuide).</summary>
        public const string BrandKey = "biosBrand";

        /// <summary>Marca cuya guía de BIOS se muestra: la que eligió el usuario; si no eligió, la detectada; si no hay ninguna, la general.</summary>
        public string GuideBrand()
        {
            string chosen = null;
            try { chosen = UserSettings.Current.GetUi(BrandKey, null); }
            catch { }
            if (BiosGuide.Known(chosen)) return chosen;
            return Brand ?? BiosGuide.Other;
        }

        /// <summary>Guía de BIOS de una marca con los nombres que corresponden a este procesador y a esta memoria.</summary>
        public BiosGuide GuideFor(string brand) { return BiosGuide.For(brand, AmdCpu, Profile != null && Profile.Ddr5); }

        public BiosGuide Guide() { return GuideFor(GuideBrand()); }

        public bool Laptop, AmdCpu;
        /// <summary>Windows arrancó en modo UEFI, y el disco de Windows usa particiones GPT (null = no se pudo saber).</summary>
        public bool? Uefi, SystemGpt;
        public string BoardMaker = "", BoardModel = "", SystemMaker = "", SystemModel = "";
        /// <summary>Marca reconocida para las guías de BIOS (un id de BiosGuide) o null.</summary>
        public string Brand;
        public List<RamModule> Modules = new List<RamModule>();
        public int Slots;
        public RamAdvice Ram = new RamAdvice();
        public RamProfile Profile = new RamProfile();
        /// <summary>null = no hay tarjeta gráfica.</summary>
        public RebarInfo Rebar;
        public List<DiskInfo> Disks = new List<DiskInfo>();
        public List<GpuThermal> Thermals = new List<GpuThermal>();
        public ThermalSession LastSession;

        public static EquipmentReport Detect(HardwareInfo hw)
        {
            EquipmentReport r = new EquipmentReport();
            r.Laptop = hw != null && hw.IsLaptop;
            r.AmdCpu = hw != null && hw.CpuVendor == HardwareInfo.CpuAmd;
            r.Uefi = Firmware.IsUefi();

            foreach (ManagementObject mo in Analyzer.Wmi("SELECT Manufacturer, Product FROM Win32_BaseBoard", null))
            {
                r.BoardMaker = Analyzer.Str(mo, "Manufacturer");
                r.BoardModel = Analyzer.Str(mo, "Product");
            }
            foreach (ManagementObject mo in Analyzer.Wmi("SELECT Manufacturer, Model FROM Win32_ComputerSystem", null))
            {
                r.SystemMaker = Analyzer.Str(mo, "Manufacturer");
                r.SystemModel = Analyzer.Str(mo, "Model");
            }
            r.Brand = BiosGuide.DetectBrand(r.BoardMaker, r.SystemMaker);

            foreach (ManagementObject mo in Analyzer.Wmi("SELECT MemoryDevices FROM Win32_PhysicalMemoryArray", null))
                r.Slots += (int)Analyzer.Num(mo, "MemoryDevices");
            foreach (ManagementObject mo in Analyzer.Wmi("SELECT * FROM Win32_PhysicalMemory", null))
            {
                RamModule m = new RamModule();
                m.Locator = Analyzer.Str(mo, "DeviceLocator");
                m.Bank = Analyzer.Str(mo, "BankLabel");
                m.Part = Analyzer.Str(mo, "PartNumber");
                m.Maker = Analyzer.Str(mo, "Manufacturer");
                m.Bytes = Analyzer.Num(mo, "Capacity");
                m.Configured = (int)Analyzer.Num(mo, "ConfiguredClockSpeed");
                if (m.Configured == 0) m.Configured = (int)Analyzer.Num(mo, "Speed");
                m.Rated = Analyzer.RatedSpeedFromPart(m.Part);
                m.MilliVolts = (int)Analyzer.Num(mo, "ConfiguredVoltage");
                m.MemType = (int)Analyzer.Num(mo, "SMBIOSMemoryType");
                m.FormFactor = (int)Analyzer.Num(mo, "FormFactor");
                m.Channel = RamLayout.ChannelOf(m.Locator, m.Bank);
                m.Socket = RamLayout.SocketOf(m.Locator, m.Bank);
                if (m.Bytes > 0) r.Modules.Add(m);
            }
            r.Modules.Sort((a, b) => string.Compare(a.Locator, b.Locator, StringComparison.OrdinalIgnoreCase));
            r.Ram = RamLayout.Analyze(r.Modules, r.Slots);
            r.Profile = RamLayout.Profile(r.Modules);

            if (hw != null && hw.MainGpu != null) r.Rebar = RebarRules.Detect(hw.MainGpu);

            r.Disks = ReadDisks(out r.SystemGpt);
            r.Thermals = GpuSensors.Read();
            try { r.LastSession = ThermalSession.Parse(UserSettings.Current.GetUi(ThermalKey, null)); }
            catch { }
            return r;
        }

        /// <summary>Solo los discos y su salud: lo que se mira al arrancar oculto, sin esperar al análisis completo.</summary>
        public static List<DiskInfo> ReadDisks()
        {
            bool? gpt;
            return ReadDisks(out gpt);
        }

        private static List<DiskInfo> ReadDisks(out bool? systemGpt)
        {
            systemGpt = null;
            List<DiskInfo> l = new List<DiskInfo>();
            string sep = Path.DirectorySeparatorChar.ToString();
            string scope = "root" + sep + "Microsoft" + sep + "Windows" + sep + "Storage";
            CultureInfo c = CultureInfo.InvariantCulture;
            foreach (ManagementObject mo in Analyzer.Wmi("SELECT DeviceId, FriendlyName, MediaType, BusType, Size, HealthStatus FROM MSFT_PhysicalDisk", scope))
            {
                DiskInfo d = new DiskInfo();
                if (!int.TryParse(Analyzer.Str(mo, "DeviceId"), NumberStyles.Integer, c, out d.Number)) continue;
                d.Name = Analyzer.Str(mo, "FriendlyName");
                if (d.Name.Length == 0) d.Name = Lang.F("Disco {0}", d.Number);
                long media = Analyzer.Num(mo, "MediaType"), bus = Analyzer.Num(mo, "BusType");
                d.Hdd = media == 3;
                d.Usb = bus == 7;
                d.Kind = d.Usb ? "Disco externo USB" : (d.Hdd ? "Disco duro (HDD)" : (bus == 17 ? "SSD NVMe" : (media == 4 ? "SSD" : "Disco")));
                d.Bytes = Analyzer.Num(mo, "Size");
                string hs = Analyzer.Str(mo, "HealthStatus");
                int health;
                if (hs.Length > 0 && int.TryParse(hs, NumberStyles.Integer, c, out health) && health >= 0 && health <= 2) d.WindowsHealth = health;
                // Solo se pregunta su salud a los discos internos: uno externo USB dormido tardaría varios segundos en despertar para responder.
                if (bus == 3 || bus == 8 || bus == 10 || bus == 11 || bus == 17) d.Health = DiskProbe.Read(d.Number);
                d.Verdict = DiskRules.Evaluate(d.Hdd, d.WindowsHealth, d.Health);
                l.Add(d);
            }
            foreach (ManagementObject mo in Analyzer.Wmi("SELECT DiskNumber, DriveLetter FROM MSFT_Partition", scope))
            {
                try
                {
                    object dl = mo["DriveLetter"];
                    if (dl == null) continue;
                    int code = Convert.ToInt32(dl, c);
                    if (code == 0) continue;
                    long number = Analyzer.Num(mo, "DiskNumber");
                    foreach (DiskInfo d in l)
                        if (d.Number == number) d.Letters += (d.Letters.Length > 0 ? " " : "") + char.ToUpperInvariant((char)code) + ":";
                }
                catch { }
            }
            foreach (ManagementObject mo in Analyzer.Wmi("SELECT PartitionStyle, IsBoot, IsSystem FROM MSFT_Disk", scope))
            {
                try
                {
                    if (!Convert.ToBoolean(mo["IsBoot"], c) && !Convert.ToBoolean(mo["IsSystem"], c)) continue;
                    long style = Analyzer.Num(mo, "PartitionStyle");
                    if (style == 2) systemGpt = true;
                    else if (style == 1 && systemGpt == null) systemGpt = false;
                }
                catch { }
            }
            l.Sort((a, b) => a.Number.CompareTo(b.Number));
            return l;
        }

        // ------------------------------------------------------------------ avisos para Inicio

        private static Finding Link(Finding f, string anchor, string place)
        {
            f.Page = PageKey;
            f.Anchor = anchor;
            f.Place = place;
            return f;
        }

        /// <summary>Lo que el análisis de Inicio debe contar de esta página. El perfil de memoria ya lo cuenta el analizador.</summary>
        public List<Finding> Findings()
        {
            List<Finding> F = new List<Finding>();

            int healthy = 0;
            foreach (DiskInfo d in Disks)
            {
                string detail = Lang.Lines(Lang.Join(" ", d.Verdict.Problems), d.Advice());
                if (d.Verdict.Level == DiskLevel.Bad)
                    F.Add(Link(new Finding(Severity.Critico, Lang.F("El disco {0} puede fallar pronto", d.Label), detail), "disk-" + d.Number, "Hardware"));
                else if (d.Verdict.Level == DiskLevel.Warn)
                    F.Add(Link(new Finding(Severity.Importante, Lang.F("El disco {0} necesita atención", d.Label), detail), "disk-" + d.Number, "Hardware"));
                else if (d.Verdict.Level == DiskLevel.Ok) healthy++;
            }
            if (healthy > 0 && healthy == Disks.Count)
                F.Add(Link(new Finding(Severity.Correcto, healthy == 1 ? "El disco no avisa de fallos" : Lang.F("Los {0} discos no avisan de fallos", healthy), ""), "disks", null));

            switch (Ram.Verdict)
            {
                case RamVerdict.SameChannel:
                    F.Add(Link(new Finding(Severity.Importante, "La memoria trabaja en un solo canal",
                        Lang.Lines(Lang.F("Los {0} módulos están en el mismo canal. Pasa uno de ellos a una ranura del otro canal (el manual de la placa indica cuáles; suelen ser A2 y B2).", Ram.Modules),
                            EquipText.WhyChannels, EquipText.SwapCare)), "ram-channels", "Hardware"));
                    break;
                case RamVerdict.UnevenFixable:
                    F.Add(Link(new Finding(Severity.Importante, Lang.F("Memoria mal repartida: {0}", Ram.Channels()),
                        Lang.Lines(Ram.Fix(), EquipText.WhyUneven, EquipText.GainChannels, EquipText.SwapCare)), "ram-channels", "Hardware"));
                    break;
                case RamVerdict.Uneven:
                    F.Add(Link(new Finding(Severity.Sugerencia, Lang.F("Memoria repartida de forma desigual: {0}", Ram.Channels()),
                        Lang.Lines("Con estos módulos no hay un reparto igual: solo la parte que coincide trabaja en doble canal.", EquipText.WhyUneven)), "ram-channels", "Hardware"));
                    break;
                case RamVerdict.Single:
                    F.Add(Link(new Finding(Severity.Sugerencia, "Un solo módulo de memoria",
                        Lang.Lines("Con un segundo módulo igual en el otro canal la memoria trabajaría en doble canal.", EquipText.WhyChannels)), "ram-channels", "Hardware"));
                    break;
                case RamVerdict.Balanced:
                    F.Add(Link(new Finding(Severity.Correcto, "Memoria en doble canal", ""), "ram-channels", null));
                    break;
            }

            if (Rebar != null && Rebar.State == RebarState.Off && !Laptop)
            {
                F.Add(Link(new Finding(Rebar.Required ? Severity.Importante : Severity.Sugerencia, "Resizable BAR está apagado",
                    Lang.Lines(Rebar.Line(false), EquipText.WhyRebar, Rebar.Vendor == GpuInfo.Nvidia ? EquipText.RebarNvidia : null,
                        Uefi == false ? EquipText.LegacyBoot : null)), "rebar", "BIOS"));
            }
            else if (Rebar != null && Rebar.State == RebarState.On)
                F.Add(Link(new Finding(Severity.Correcto, "Resizable BAR activado", ""), "rebar", null));

            ThermalSession s = LastSession;
            if (s != null && s.Level >= 1 && (DateTime.Now - s.When).TotalDays <= 30)
            {
                F.Add(Link(new Finding(Severity.Importante, Lang.F("La gráfica llegó a {0} jugando a {1}", EquipText.Degrees(s.PeakC), s.Game),
                    Lang.Lines(Lang.F(s.Level >= 2 ? "Alcanzó su límite ({0}): a esa temperatura baja su rendimiento para protegerse y aparecen tirones."
                                                   : "Se quedó a un paso de su límite ({0}): a esa temperatura baja su rendimiento para protegerse y aparecen tirones.",
                                      EquipText.Degrees(ThermalRules.Limit(s.WarnC))), EquipText.HotGpu)), "temps", "Hardware"));
            }
            return F;
        }

        // ------------------------------------------------------------------ texto para --analyze

        public string ToText()
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Lang.T("==== Equipo (solo lectura) ===="));
            sb.AppendLine(Fmt.Row("Arranque:", Uefi == true ? "UEFI" : (Uefi == false ? "heredado (BIOS/CSM)" : "desconocido")) +
                          Lang.T(SystemGpt == true ? ", disco de Windows GPT" : (SystemGpt == false ? ", disco de Windows MBR" : "")));
            sb.AppendLine(Fmt.Row("Guía BIOS:", Brand != null ? BiosGuide.NameOf(Brand) : "marca no reconocida (se usa la guía general)"));
            sb.AppendLine(Fmt.Row("Memoria:", Ram.Title()));
            if (Ram.Line().Length > 0) sb.AppendLine(Fmt.Row("", Ram.Line()));
            foreach (RamModule m in Modules)
            {
                sb.AppendLine(Fmt.Row("", m.Locator.PadRight(12)) + Fmt.Pad(Lang.Say("{0} GB", m.Gb), 7) + Fmt.Pad(Lang.Say("canal {0}", m.Channel ?? "?"), 10) +
                              RamLayout.TypeName(m.MemType) + " " + m.Configured + " MHz" + (m.Rated > 0 ? Lang.Say(" (módulo de {0})", m.Rated) : "") +
                              (m.MilliVolts > 0 ? "  " + (m.MilliVolts / 1000.0).ToString("0.00", inv) + " V" : ""));
            }
            string modules = Lang.N(Modules.Count, "{0} módulo", "{0} módulos");
            sb.AppendLine(Fmt.Row("", Slots > 0 ? Lang.F("{0}{1}", modules, Lang.N(Slots, " en {0} ranura", " en {0} ranuras")) : modules));
            sb.AppendLine(Fmt.Row("Perfil:", Profile.Title()));
            if (Rebar != null)
                sb.AppendLine(Fmt.Row("ReBAR:", Rebar.Title()) + (Rebar.LargestMb > 0 ? Lang.Say(" (mayor rango: {0} MB)", Rebar.LargestMb) : "") +
                              (Rebar.GpuName.Length > 0 ? " - " + Rebar.GpuName : ""));
            foreach (DiskInfo d in Disks)
            {
                sb.AppendLine(Fmt.Row(Lang.F("Disco {0}:", d.Number), Lang.F("{0} - {1} {2} - {3}", d.Label, d.Kind, Fmt.Bytes(d.Bytes), d.Verdict.Word)));
                foreach (string[] f in d.Facts()) sb.AppendLine(Fmt.Row("", Lang.F("{0}: {1}", f[0], f[1])));
                foreach (string p in d.Verdict.Problems) sb.AppendLine(Fmt.Row("", "! " + Lang.T(p)));
                foreach (string n in d.Verdict.Notes) sb.AppendLine(Fmt.Row("", "- " + Lang.T(n)));
            }
            if (Disks.Count == 0) sb.AppendLine(Fmt.Row("Discos:", "Windows no entregó la lista de discos"));
            foreach (GpuThermal t in Thermals)
            {
                string limits = t.WarnC <= 0 ? "" : t.MaxC <= 0 ? Lang.F(" (se frena a {0} °C)", t.WarnC.ToString("0", inv))
                              : Lang.F(" (se frena a {0} °C, máximo {1} °C)", t.WarnC.ToString("0", inv), t.MaxC.ToString("0", inv));
                // Igual que en la página Equipo: sin dato de ventilador no se inventa un "0 rpm".
                string fan = t.FanRpm > 0 ? Lang.F(", ventilador a {0}", EquipText.Fan(t.FanRpm)) : t.MaxFanRpm > 0 ? ", ventilador parado" : "";
                sb.AppendLine(Fmt.Row("Gráfica:", Lang.F("{0} a {1} °C{2}{3}", t.Name, t.Celsius.ToString("0.0", inv), limits, fan)));
            }
            if (Thermals.Count == 0) sb.AppendLine(Fmt.Row("Gráfica:", "el driver no publica su temperatura"));
            if (LastSession != null)
                sb.AppendLine(Fmt.Row("Sesión:", Lang.F("{0}, {1} min, máximo {2} °C", LastSession.Game, LastSession.Minutes, LastSession.PeakC.ToString("0.0", inv))));
            return sb.ToString();
        }
    }
}
