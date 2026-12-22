using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    /// <summary>
    /// Cómo entrar en la BIOS y dónde están el perfil de memoria y Resizable BAR, según la marca de la placa o del equipo.
    /// Los nombres de menú salen de la documentación de cada fabricante; cuando una marca no documenta la ruta se usan los pasos
    /// generales en vez de inventar un menú. TweakLedger nunca cambia nada de la BIOS: solo explica dónde está cada opción.
    /// </summary>
    public sealed class BiosGuide
    {
        public const string Other = "otra";

        /// <summary>Marcas con guía propia, en el orden en que se ofrecen.</summary>
        public static readonly string[] Ids = { "asus", "msi", "gigabyte", "asrock", "biostar", "hp", "dell", "lenovo", "acer", Other };

        public const string SaveStep = "Guarda los cambios y sal (casi siempre con F10). El PC se reinicia solo.";

        public string Id = Other;
        /// <summary>Tecla para entrar, tal como se le dice al usuario: "Supr o F2".</summary>
        public string Key = "";
        /// <summary>Pasos dentro de la BIOS, sin contar el de entrar ni el de guardar.</summary>
        public readonly List<string> Memory = new List<string>(), Rebar = new List<string>();
        /// <summary>Lo que conviene saber de esta marca, o null.</summary>
        public string MemoryNote, RebarNote;
        /// <summary>Los pasos son los generales y no los de un menú concreto de la marca.</summary>
        public bool GenericMemory, GenericRebar;

        public string Name { get { return NameOf(Id); } }

        public string EnterStep { get { return Lang.F("Reinicia el PC y pulsa {0} varias veces nada más encender.", Key); } }

        public List<string> MemorySteps() { return Wrap(Memory); }

        public List<string> RebarSteps() { return Wrap(Rebar); }

        private List<string> Wrap(List<string> inner)
        {
            List<string> l = new List<string>();
            l.Add(EnterStep);
            l.AddRange(inner);
            l.Add(SaveStep);
            return l;
        }

        public static bool Known(string id) { return id != null && Array.IndexOf(Ids, id) >= 0; }

        /// <summary>Nombre completo de la marca.</summary>
        public static string NameOf(string id)
        {
            switch (id)
            {
                case "asus": return "ASUS";
                case "msi": return "MSI";
                case "gigabyte": return "Gigabyte / AORUS";
                case "asrock": return "ASRock";
                case "biostar": return "Biostar";
                case "hp": return "HP / OMEN";
                case "dell": return "Dell / Alienware";
                case "lenovo": return "Lenovo";
                case "acer": return "Acer";
                default: return "Otra marca";
            }
        }

        /// <summary>Nombre corto, para un botón.</summary>
        public static string ShortName(string id)
        {
            switch (id)
            {
                case "gigabyte": return "Gigabyte";
                case "hp": return "HP";
                case "dell": return "Dell";
                case Other: return "Otra";
                default: return NameOf(id);
            }
        }

        /// <summary>
        /// Marca a partir del fabricante de la placa y, si esa no dice nada, del fabricante del equipo. Devuelve null cuando ninguno
        /// es una marca conocida (hay placas que dejan esos campos sin rellenar): entonces el usuario elige la suya.
        /// </summary>
        public static string DetectBrand(string boardMaker, string systemMaker)
        {
            foreach (string raw in new[] { boardMaker, systemMaker })
            {
                string s = (raw ?? "").ToUpperInvariant();
                if (s.Length == 0) continue;
                if (s.Contains("ASUS")) return "asus";
                if (s.Contains("MICRO-STAR") || Regex.IsMatch(s, @"\bMSI\b")) return "msi";
                if (s.Contains("GIGABYTE") || s.Contains("GIGA-BYTE") || s.Contains("AORUS")) return "gigabyte";
                if (s.Contains("ASROCK")) return "asrock";
                if (s.Contains("BIOSTAR")) return "biostar";
                if (s.Contains("HEWLETT") || Regex.IsMatch(s, @"\bHP\b")) return "hp";
                if (s.Contains("DELL") || s.Contains("ALIENWARE")) return "dell";
                if (s.Contains("LENOVO")) return "lenovo";
                if (s.Contains("ACER") || s.Contains("PREDATOR")) return "acer";
            }
            return null;
        }

        private static void GenericMemorySteps(BiosGuide g)
        {
            g.GenericMemory = true;
            g.Memory.Add("Busca una opción llamada «XMP», «EXPO», «DOCP», «A-XMP» o «Memory Profile». Suele estar en la pestaña de overclocking o en la de memoria.");
            g.Memory.Add("Elige el perfil 1.");
        }

        private static void GenericRebarSteps(BiosGuide g)
        {
            g.GenericRebar = true;
            g.Rebar.Add("En la pestaña «Boot», desactiva «CSM» (el arranque heredado).");
            g.Rebar.Add("Activa «Above 4G Decoding».");
            g.Rebar.Add("Activa «Resizable BAR» (también se llama «Re-Size BAR Support»). A veces solo aparece después de guardar el paso anterior y volver a entrar.");
        }

        /// <summary>Guía de una marca para este equipo: el nombre del perfil de memoria cambia con el procesador (Intel o AMD) y con el tipo de memoria.</summary>
        public static BiosGuide For(string id, bool amdCpu, bool ddr5)
        {
            BiosGuide g = new BiosGuide();
            g.Id = Known(id) ? id : Other;
            switch (g.Id)
            {
                case "asus":
                    g.Key = "Supr o F2";
                    g.Memory.Add("Pulsa F7 para pasar al modo avanzado (Advanced Mode).");
                    g.Memory.Add("Abre «Ai Tweaker» (en las placas ROG se llama «Extreme Tweaker»).");
                    g.Memory.Add(Lang.F("En «Ai Overclock Tuner» elige «{0}».", !amdCpu ? "XMP I" : (ddr5 ? "EXPO I" : "D.O.C.P.")));
                    g.Rebar.Add("En la primera pantalla (EZ Mode) pulsa el botón «Resize BAR» de la parte superior y déjalo en «On».");
                    g.Rebar.Add("Si no ves ese botón: modo avanzado (F7), «Advanced» > «PCI Subsystem Settings», y deja «Above 4G Decoding» en «Enabled» y «Re-Size BAR Support» en «Auto».");
                    g.Rebar.Add("En «Boot» > «CSM (Compatibility Support Module)», deja «Launch CSM» en «Disabled».");
                    break;

                case "msi":
                    g.Key = "Supr";
                    g.Memory.Add(Lang.F("En la primera pantalla (EZ Mode), arriba a la izquierda, activa el perfil de memoria: en las BIOS nuevas (Click BIOS X) es un desplegable que pasa de «Standard» a " +
                                 "«{0}»; en las anteriores, un botón «{1}».", amdCpu && ddr5 ? "EXPO1" : "XMP1", amdCpu ? "A-XMP" : "XMP"));
                    g.Memory.Add("Si no lo encuentras: modo avanzado (F7), menú «OC», y busca «A-XMP» o «Extreme Memory Profile (XMP)».");
                    g.Rebar.Add("Pulsa F7 para el modo avanzado y abre «Settings» > «Advanced» > «PCI Subsystem Settings».");
                    g.Rebar.Add("Deja «Above 4G memory/Crypto Currency mining» en «Enabled».");
                    g.Rebar.Add("Deja «Re-Size BAR Support» en «Enabled».");
                    g.RebarNote = "Si «Re-Size BAR Support» no aparece, desactiva antes CSM (el arranque heredado) para que la BIOS arranque en modo UEFI.";
                    break;

                case "gigabyte":
                    g.Key = "Supr";
                    g.Memory.Add("Abre la pestaña «Tweaker» (en las BIOS antiguas, «M.I.T.»).");
                    g.Memory.Add(amdCpu && ddr5 ? "En «XMP/EXPO Profile» (o «Extreme Memory Profile (X.M.P.)») elige el perfil 1."
                                                : "En «Extreme Memory Profile (X.M.P.)» elige «Profile1».");
                    g.Rebar.Add("Abre «Settings» (en muchas placas, dentro de «IO Ports»).");
                    g.Rebar.Add("Deja «Above 4G Decoding» en «Enabled» y «Re-Size BAR Support» en «Auto».");
                    g.Rebar.Add("En «Boot», deja «CSM Support» en «Disabled».");
                    if (amdCpu && !ddr5)
                        g.RebarNote = "En las placas AMD de las series 400 y 500 hace falta una BIOS que lo incluya: F32 o posterior en X570, F12 en B550 y A520, F60 en X470 y B450.";
                    break;

                case "asrock":
                    g.Key = "Supr o F2";
                    g.Memory.Add("Abre «OC Tweaker» > «DRAM Configuration».");
                    g.Memory.Add(amdCpu && ddr5 ? "En «Load XMP Setting» (en placas AM5 el nombre puede incluir EXPO) elige el perfil 1."
                                                : "En «Load XMP Setting» elige el perfil 1.");
                    g.Rebar.Add("En «Boot», deja «CSM» en «Disabled». Si no aparece, desactiva antes «Fast Boot».");
                    g.Rebar.Add("Abre «Advanced» > «Chipset Configuration» (en algunas placas, «PCI Configuration») y deja «Above 4G Decoding» en «Enabled».");
                    g.Rebar.Add("En ese mismo menú, deja «C.A.M. (Clever Access Memory)» o «Re-Size BAR Support» en «Enabled».");
                    break;

                case "biostar":
                    g.Key = "Supr";
                    g.Memory.Add("Busca la opción «Memory Clock Mode» y cámbiala a «XMP».");
                    g.MemoryNote = "Biostar no documenta en qué menú está en cada placa: suele estar en la pestaña de overclocking.";
                    GenericRebarSteps(g);
                    break;

                case "hp":
                    g.Key = "F10 (o Esc y después F10)";
                    g.Memory.Add("Abre «Advanced» > «Memory Overclocking».");
                    g.Memory.Add("En «Memory Profile» elige el perfil XMP.");
                    g.MemoryNote = "Esta opción la traen los OMEN de sobremesa. La mayoría de los demás equipos HP no dejan cambiar la velocidad de la memoria.";
                    GenericRebarSteps(g);
                    g.RebarNote = "Muchos equipos HP no ofrecen la opción: depende del modelo y de la versión de BIOS.";
                    break;

                case "dell":
                    g.Key = "F2";
                    g.Memory.Add("Abre «Advanced» > «Performance Options».");
                    g.Memory.Add("Deja «Overclocking Feature» en «Enabled».");
                    g.Memory.Add("En «XMP memory» elige «XMP1».");
                    g.MemoryNote = "Esta opción la traen los Alienware y los XPS de sobremesa. El resto de equipos Dell no dejan cambiar la velocidad de la memoria.";
                    GenericRebarSteps(g);
                    g.RebarNote = "Dell lo añadió con las BIOS de 2022 a los Alienware Aurora (R10 con AMD y R11 a R16) y a los XPS 8940, 8950 y 8960. El nombre de la opción cambia según el modelo.";
                    break;

                case "lenovo":
                    g.Key = "F2 (Fn+F2 en portátiles) o F1 en los IdeaCentre y ThinkCentre";
                    GenericMemorySteps(g);
                    GenericRebarSteps(g);
                    break;

                case "acer":
                    g.Key = "F2 en portátiles o Supr en sobremesas";
                    GenericMemorySteps(g);
                    GenericRebarSteps(g);
                    break;

                default:
                    g.Key = "Supr, F2, F10 o F1 (depende del fabricante: aparece escrito un instante al encender)";
                    GenericMemorySteps(g);
                    GenericRebarSteps(g);
                    break;
            }
            return g;
        }
    }
}
