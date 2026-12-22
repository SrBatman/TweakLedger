using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>Un hallazgo del análisis ya clasificado y redactado según ux-spec 3.5.</summary>
    internal sealed class Advice
    {
        public int Section;         // 0 por hacer a mano, 1 consejos, 2 comprobaciones correctas, -1 no se muestra
        public string Severity;     // "Crítico", "Importante" o null
        public string Title, Line, Place, Full;
        public List<string> Steps = new List<string>();
        public string Note, Caveat, Verify;
        public string Go, GoAnchor;  // página que lo explica con detalle (su clave) y fila de esa página; null si no hay
    }

    /// <summary>Formatos y textos compartidos (ux-spec 9).</summary>
    internal static class Copy
    {
        public const string BusyTip = "Espera a que termine la tarea en curso.";
        public const string NativeTip = "Ya estaba así en tu Windows";
        public const string LockTip = "Protegido";

        /// <summary>Singular o plural, nunca "(s)".</summary>
        public static string N(int n, string one, string many) { return Lang.N(n, one, many); }

        /// <summary>Tamaño con el separador decimal de Windows: "21,4 GB", "362 MB".</summary>
        public static string Size(long bytes)
        {
            if (bytes < 0) bytes = 0;
            CultureInfo c = CultureInfo.CurrentCulture;
            if (bytes >= 1L << 30) return Lang.F("{0} GB", (bytes / (double)(1L << 30)).ToString("0.0", c));
            if (bytes >= 1L << 20) return Lang.F("{0} MB", (bytes / (double)(1L << 20)).ToString("0", c));
            if (bytes >= 1L << 10) return Lang.F("{0} KB", (bytes / 1024.0).ToString("0", c));
            return Lang.F("{0} B", bytes);
        }

        public static string Clock(DateTime t) { return t.ToString("HH:mm", CultureInfo.CurrentCulture); }

        public static string Day(DateTime t)
        {
            DateTime today = DateTime.Today;
            if (t.Date == today) return "Hoy";
            if (t.Date == today.AddDays(-1)) return "Ayer";
            return Lang.Date(t, "d MMM yyyy");
        }

        /// <summary>"Hoy, 21:04", "Ayer, 21:04" o "18 nov 2026".</summary>
        public static string When(DateTime t)
        {
            string d = Day(t);
            return (d == "Hoy" || d == "Ayer") ? Lang.F("{0}, {1}", d, Clock(t)) : d;
        }

        /// <summary>Para dentro de una frase: "hoy a las 21:04", "ayer a las 21:04" o "el 18 nov 2026".</summary>
        public static string WhenPhrase(DateTime t)
        {
            string d = Day(t);
            if (d == "Hoy") return Lang.F("hoy a las {0}", Clock(t));
            if (d == "Ayer") return Lang.F("ayer a las {0}", Clock(t));
            return Lang.F("el {0}", d);
        }

        public static string Since(DateTime t)
        {
            if (t.Date == DateTime.Today) return Lang.F("Desde las {0}", Clock(t));
            if (t.Date == DateTime.Today.AddDays(-1)) return Lang.F("Desde ayer a las {0}", Clock(t));
            return Lang.F("Desde el {0}", Day(t));
        }

        public static bool TryParseStamp(string s, out DateTime t)
        {
            return DateTime.TryParseExact(s, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t);
        }

        public static string Stamp(DateTime t) { return t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture); }

        public static string Risk(Risk r)
        {
            return r == Tweaks.Risk.Avanzado ? "Riesgo alto" : (r == Tweaks.Risk.Moderado ? "Riesgo medio" : "Riesgo bajo");
        }

        public static Tone RiskTone(Risk r)
        {
            return r == Tweaks.Risk.Avanzado ? Tone.Danger : (r == Tweaks.Risk.Moderado ? Tone.Warning : Tone.Neutral);
        }

        public static string Impact(string impact)
        {
            string i = (impact ?? "").ToLowerInvariant();
            return i == "alto" ? "Impacto alto" : (i == "medio" ? "Impacto medio" : "Impacto bajo");
        }

        public static int ImpactRank(string impact)
        {
            string i = (impact ?? "").ToLowerInvariant();
            return i == "alto" ? 0 : (i == "medio" ? 1 : 2);
        }

        /// <summary>Motivo de un fallo en lenguaje claro (ux-spec 8.5). El texto original queda en el registro.</summary>
        public static string Reason(string raw)
        {
            string s = (raw ?? "").ToLowerInvariant();
            // Lo que TweakLedger se niega a tocar va primero. Son motivos concretos, y el texto trae además el nombre del ajuste,
            // que no es el motivo: un fallo cualquiera de un ajuste de Fortnite no significa que Fortnite estuviera abierto.
            if (s.Contains("está abierto: ciérralo") || s.Contains("y vuelve a revertir")) return "El juego estaba abierto. Ciérralo y vuelve a intentarlo.";
            if (s.Contains("solo lectura")) return "El archivo de ajustes es de solo lectura. Quita esa marca en sus propiedades.";
            if (s.Contains("no se encontró el archivo de ajustes")) return "No se encontró el archivo de ajustes del juego. Ábrelo una vez y ciérralo.";
            if (s.Contains("no se pudo guardar la copia de seguridad")) return "No se pudo guardar la copia de seguridad, así que no se cambió nada.";
            if (s.Contains("no tiene un perfil para")) return "El driver de NVIDIA no trae un perfil para este juego. Actualiza el driver.";
            if (Any(s, "acceso denegado", "access is denied", "access denied", "privileg", "administrador", "accès refusé", "zugriff verweigert", "拒绝访问", "アクセスが拒否"))
                return "Hacen falta permisos de administrador.";
            if (Any(s, "no expone", "no ofrece", "not supported", "no admite")) return "El driver de la tarjeta no ofrece esta opción.";
            if (Any(s, "windows update", "instalando actualiz")) return "Windows Update está instalando algo. Inténtalo más tarde.";
            if (Any(s, "en uso", "siendo utilizado", "being used", "sharing violation", "par un autre processus", "von einem anderen prozess", "另一个程序", "另一进程", "別のプロセス"))
                return "El archivo está en uso. Cierra el programa y vuelve a intentarlo.";
            return "Windows rechazó el cambio. Revisa los detalles en el registro.";
        }

        /// <summary>Lo que dice Windows viene en el idioma de Windows, que no tiene por qué ser el de TweakLedger.</summary>
        private static bool Any(string s, params string[] words) { return Array.Exists(words, w => s.Contains(w)); }

        // ------------------------------------------------------------------ Arranque (ux-spec 9.11)

        /// <summary>Grupo (0 conviene desactivar, 1 activos, 2 desactivados, 3 protegidos) y segunda línea de un programa de arranque.</summary>
        public static int StartupGroup(StartupItem it, out string line)
        {
            string s = ((it.Name ?? "") + " " + (it.Command ?? "")).ToLowerInvariant();
            bool suggest = (it.Advice ?? "").StartsWith("Desactivar", StringComparison.OrdinalIgnoreCase);
            if (s.Contains("securityhealth")) line = "Seguridad de Windows. No se puede desactivar desde aquí.";
            else if (s.Contains("vgtray") || s.Contains("vanguard")) line = "Riot Vanguard. Valorant lo necesita desde el arranque.";
            else if (s.Contains("roblox")) line = "Queda en segundo plano y consume CPU y memoria.";
            else if (s.Contains("steam")) line = "Ábrelo cuando vayas a jugar en Steam.";
            else if (s.Contains("epicgameslauncher")) line = "Ábrelo solo cuando vayas a jugar.";
            else if (s.Contains("riotclient")) line = "Se abre solo al iniciar Valorant. Vanguard sigue activo.";
            else if (s.Contains("onedrive")) line = "Solo hace falta si sincronizas archivos con OneDrive.";
            else if (s.Contains("msedge") || s.Contains("edgeautolaunch")) line = "Edge se precarga en segundo plano aunque no lo abras.";
            else if (s.Contains("nordvpn") || s.Contains("vpn")) line = "Ábrela cuando la necesites. Mientras está conectada, sube el ping.";
            else if (s.Contains("nvidia broadcast")) line = "Usa la GPU aunque no estés transmitiendo.";
            else if (s.Contains("discord")) line = "Opcional: desactívalo si no lo usas cada vez que enciendes el PC.";
            else if (s.Contains("lghub")) line = "Conviene mantenerlo: lo usan los perfiles, el DPI y las macros de Logitech.";
            else if (s.Contains("spotify")) line = "Ábrelo cuando quieras escuchar música.";
            else if (s.Contains("teams") || s.Contains("skype")) line = "Ábrelo solo cuando lo necesites.";
            else line = it.Locked ? "Protegido. No se puede desactivar desde aquí." : "Sin recomendación.";
            if (it.Locked) return 3;
            if (!it.Enabled) return 2;
            return suggest ? 0 : 1;
        }

        /// <summary>Nombre legible de un programa de arranque (sin extensión de acceso directo).</summary>
        public static string StartupName(StartupItem it)
        {
            string n = it.Name ?? "";
            if (n.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
            return n;
        }

        public static bool IsOfficeService(ServiceItem it)
        {
            return string.Equals(it.Name, Office.ServiceName, StringComparison.OrdinalIgnoreCase);
        }

        public static string ServiceLine(ServiceItem it)
        {
            if (IsOfficeService(it)) return "Se gestiona en Apps › Office.";
            if (it.Locked) return "Protegido: driver, audio, seguridad o anti-cheat.";
            string low = ((it.Name ?? "") + " " + (it.Display ?? "")).ToLowerInvariant();
            if (low.Contains("redis") || low.Contains("mysql") || low.Contains("postgres") || low.Contains("mongo") || low.Contains("docker"))
                return "Servidor de desarrollo. Pásalo a manual si no programas a diario.";
            if (low.Contains("update")) return "Actualizador. En manual, la app se actualiza al abrirla.";
            if (low.Contains("vpn")) return "En manual, la app de VPN lo inicia cuando la abres.";
            if (low.Contains("steam")) return "En manual funciona igual: Steam lo inicia cuando lo necesita.";
            return "Revisa si lo necesitas siempre activo.";
        }

        // ------------------------------------------------------------------ hallazgos (ux-spec 3.5)

        /// <summary>La primera frase de un texto, si no es más corta de lo que se pide: podría ser una abreviatura.</summary>
        public static string FirstSentence(string s, int atLeast)
        {
            string first = Cut(s, atLeast);
            return first == s ? s : Lang.Made(first, () => Cut(Lang.T(s), atLeast));
        }

        private static string Cut(string s, int atLeast)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string t = s.Replace("\r", "").Split('\n')[0];
            int dot = t.IndexOf('。');
            if (dot < 0) dot = t.IndexOf(". ", StringComparison.Ordinal);
            return dot > atLeast || (dot > 0 && t[dot] == '。') ? t.Substring(0, dot + 1) : t;
        }

        private static string Num(string s, int index)
        {
            MatchCollection m = Regex.Matches(s ?? "", @"\d{2,5}");
            return index < m.Count ? m[index].Value : "";
        }

        /// <summary>Advertencia del perfil de memoria cuando hay cuatro módulos (la velocidad del perfil no está garantizada), o null.</summary>
        public static string MemoryCaveat(int modules, string nominal)
        {
            int nom;
            if (modules < 4 || !int.TryParse(nominal, out nom) || nom <= 400) return null;
            return Lang.F("Con 4 módulos, {0} MHz no está garantizado. Si el PC no arranca o da errores, prueba {1}" +
                   " MHz o sube un poco el voltaje de la memoria, hasta el que indica el kit.", nominal, nom - 200);
        }

        /// <summary>Cómo comprobar, ya en Windows, que el perfil de memoria quedó activado.</summary>
        public static string MemoryVerify(string nominal)
        {
            return Lang.Text(string.IsNullOrEmpty(nominal)
                    ? "Al volver a Windows, comprueba la velocidad de la memoria en el Administrador de tareas (Rendimiento > Memoria) o analizando de nuevo."
                    : Lang.F("Al volver a Windows, la memoria debe funcionar a {0} MHz: se ve en el Administrador de tareas (Rendimiento > Memoria) o analizando de nuevo.", nominal),
                "Después, comprueba la estabilidad con TestMem5 u OCCT durante 30 a 60 minutos.");
        }

        /// <summary>Clasifica y redacta un hallazgo del analizador. Los que se resuelven con un ajuste o en otra página no se muestran.</summary>
        public static Advice Classify(Finding f, SystemReport rep)
        {
            Advice a = new Advice();
            string t = f.Title ?? "";
            string low = t.ToLowerInvariant();
            a.Full = (f.Detail ?? "").Trim();
            a.Title = t;
            a.Line = FirstSentence(f.Detail, 12);
            a.Section = f.Severity == Severity.Correcto ? 2 : (f.Severity == Severity.Sugerencia ? 1 : 0);
            a.Severity = f.Severity == Severity.Critico ? "Crítico" : (f.Severity == Severity.Importante ? "Importante" : null);
            a.Go = f.Page;
            a.GoAnchor = f.Anchor;
            if (f.Place != null) a.Place = f.Place;

            if (low.StartsWith("la ram funciona"))
            {
                string actual = Num(t, 0), nominal = Num(t, 1);
                a.Section = 0;
                a.Place = "BIOS";
                a.Title = Lang.F("La RAM funciona a {0} MHz y admite {1} MHz", actual, nominal);
                a.Line = "Activa el perfil de la memoria (XMP, DOCP o EXPO) en la BIOS. Mejora los FPS mínimos.";
                // Los pasos son los de la marca de la placa: la detectada o la que el usuario eligió en la página Equipo.
                BiosGuide guide = rep.Equip != null ? rep.Equip.Guide() : BiosGuide.For(BiosGuide.DetectBrand(rep.Board, null), false, false);
                a.Steps.AddRange(guide.MemorySteps());
                a.Note = guide.MemoryNote;
                a.Caveat = MemoryCaveat(rep.Equip != null ? rep.Equip.Modules.Count : ((rep.Ram ?? "").Contains("4 módulos") ? 4 : 0), nominal);
                a.Verify = MemoryVerify(nominal);
            }
            else if (low.StartsWith("driver de red gen"))
            {
                a.Section = 0;
                a.Place = "Driver";
                a.Title = Lang.F("La tarjeta de red usa un driver genérico de {0}", Num(t, 0));
                a.Line = "Instala el driver oficial del fabricante y vuelve a aplicar los ajustes de Red.";
                bool realtek = (rep.Network ?? "").IndexOf("Realtek", StringComparison.OrdinalIgnoreCase) >= 0;
                a.Steps.Add(realtek ? Lang.F("Descarga el driver de “{0}” desde realtek.com o desde la web de tu placa.", rep.Nic != null ? rep.Nic.Description : "tu tarjeta Realtek")
                                    : "Descarga el driver oficial desde la web del fabricante de tu tarjeta de red o de tu placa.");
                a.Steps.Add("Instálalo y reinicia el PC.");
                a.Steps.Add("Abre TweakLedger y aplica de nuevo los ajustes de Red.");
            }
            else if (low.Contains("wi-fi"))
            {
                a.Section = 0;
                a.Place = "Hardware";
                a.Title = "El PC está conectado por Wi-Fi";
                a.Line = "Un cable Ethernet reduce el ping y, sobre todo, sus picos.";
                a.Full = "";
            }
            else if (low.Contains("instalado en un disco duro"))
            {
                a.Section = 0;
                a.Place = "Hardware";
                a.Title = Lang.F("{0} está instalado en un disco duro", t.Substring(0, t.IndexOf(" está instalado", StringComparison.Ordinal)));
                a.Line = "Muévelo al SSD: carga más rápido y con menos tirones.";
                a.Full = "";
            }
            else if (low.StartsWith("monitor") && low.Contains("soporta")) a.Section = -1;      // lo corrige el ajuste refresh-max
            else if (low.StartsWith("fortnite está en modo")) a.Section = -1;                     // lo corrige el ajuste fortnite-ini
            else if (low.StartsWith("poco espacio libre")) a.Section = -1;                        // Siguientes pasos > Limpieza
            else if (low.Contains("programas arrancan con windows")) a.Section = -1;              // Siguientes pasos > Arranque
            else if (low.StartsWith("apps pesadas")) a.Section = -1;                              // Game Boost ya es la acción
            else if (low.StartsWith("bios de"))
            {
                a.Section = 1;
                a.Title = Lang.F("La BIOS es de {0}", Num(t, 0));
                a.Line = "Una versión más nueva puede mejorar la estabilidad de la RAM. Búscala en la web del fabricante.";
            }
            else if (low.Contains("integridad de memoria activa"))
            {
                a.Section = 1;
                a.Title = "La integridad de memoria está activa";
                a.Line = "Cuesta algo de rendimiento. TweakLedger no la desactiva porque Valorant puede exigirla.";
            }
            else if (low.StartsWith("windows 10"))
            {
                a.Section = 1;
                a.Title = "Windows 10 ya no recibe soporte general";
                a.Line = "Si tu PC es compatible con Windows 11 (TPM 2.0 y Arranque seguro), tenlo en cuenta. No es urgente.";
            }
            else if (low.Contains("curve optimizer"))
            {
                int colon = t.IndexOf(':');
                a.Section = 1;
                a.Title = Lang.F("Curve Optimizer para el {0}", colon > 0 ? t.Substring(0, colon) : "procesador");
                a.Line = "Un undervolt desde la BIOS baja la temperatura y sostiene la frecuencia. Opcional y avanzado.";
            }
            else if (low.StartsWith("periféricos"))
            {
                a.Section = 1;
                a.Title = "Mouse a 1000 Hz y router con SQM";
                a.Line = "Conecta el mouse a un USB trasero y activa SQM o QoS en el router.";
            }
            else if (low.StartsWith("ajustes recomendados dentro"))
            {
                a.Section = 1;
                a.Title = "Ajustes dentro de los juegos";
                a.Line = "Baja latencia activada, VSync apagado y pantalla completa.";
            }
            else if (low.StartsWith("ram a ")) { a.Section = 2; a.Title = Lang.F("RAM a {0} MHz, su velocidad nominal", Num(t, 0)); }
            else if (low.StartsWith("monitor principal a")) { a.Section = 2; a.Title = Lang.F("Monitor principal a {0} Hz, su máximo", Num(t, 0)); }
            else if (low.Contains("integridad de memoria desactivada")) { a.Section = 2; a.Title = "Integridad de memoria desactivada"; }
            else if (f.Severity == Severity.Correcto && low.Contains(" está en un "))
                a.Title = Lang.F("{0} está en un SSD", t.Substring(0, t.IndexOf(" está en un ", StringComparison.Ordinal)));
            return a;
        }
    }
}
