using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    /// <summary>Una app de la Tienda (AppX) instalada para el usuario actual.</summary>
    public sealed class AppxInfo
    {
        public string Name;        // nombre del paquete, p. ej. Microsoft.BingNews
        public string Title;       // nombre legible
        public string Note;        // qué es o qué se pierde al quitarla
        public string Group;
        public bool Recommended;   // sugerida para quitar
        public bool Locked;        // protegida: TweakLedger no la quita
    }

    /// <summary>
    /// Apps preinstaladas de Windows. Quitar una app NO se puede deshacer desde TweakLedger
    /// (se reinstala desde Microsoft Store), por eso la interfaz siempre pide confirmación.
    /// </summary>
    public static class Debloat
    {
        public const string GroupPromo = "Promociones y juegos preinstalados";
        public const string GroupMicrosoft = "Apps de Microsoft poco usadas";
        public const string GroupOptional = "Útiles para algunas personas";
        public const string GroupXbox = "Xbox";
        public const string GroupOther = "Otras apps de la Tienda";
        public const string GroupLocked = "Protegidas";

        public static readonly string[] Groups = { GroupPromo, GroupMicrosoft, GroupXbox, GroupOptional, GroupOther, GroupLocked };

        private sealed class Known
        {
            public readonly string Pattern, Title, Note, Group;
            public readonly bool Rec;

            public Known(string pattern, string title, string note, string group, bool rec)
            {
                Pattern = pattern; Title = title; Note = note; Group = group; Rec = rec;
            }
        }

        private const string PromoNote = "App promocionada que Windows instala sola. Se puede reinstalar desde la Tienda.";

        private static readonly Known[] Catalog =
        {
            // ---- promociones
            new Known("king.com.*", "Candy Crush y juegos de King", PromoNote, GroupPromo, true),
            new Known("Microsoft.MicrosoftSolitaireCollection", "Solitaire Collection", "Juego con anuncios.", GroupPromo, true),
            new Known("*Disney*", "Disney+", PromoNote, GroupPromo, true),
            new Known("*Netflix*", "Netflix", PromoNote, GroupPromo, true),
            new Known("*TikTok*", "TikTok", PromoNote, GroupPromo, true),
            new Known("*Facebook*", "Facebook", PromoNote, GroupPromo, true),
            new Known("*Instagram*", "Instagram", PromoNote, GroupPromo, true),
            new Known("*Twitter*", "Twitter / X", PromoNote, GroupPromo, true),
            new Known("*LinkedIn*", "LinkedIn", PromoNote, GroupPromo, true),
            new Known("*PrimeVideo*", "Prime Video", PromoNote, GroupPromo, true),
            new Known("*Clipchamp*", "Clipchamp (editor de vídeo)", PromoNote, GroupPromo, true),
            new Known("*Duolingo*", "Duolingo", PromoNote, GroupPromo, true),
            new Known("*PicsArt*", "PicsArt", PromoNote, GroupPromo, true),
            new Known("*AdobePhotoshopExpress*", "Photoshop Express", PromoNote, GroupPromo, true),
            new Known("*HiddenCity*", "Hidden City", PromoNote, GroupPromo, true),
            new Known("*FarmVille*", "FarmVille", PromoNote, GroupPromo, true),
            new Known("*RoyalRevolt*", "Royal Revolt", PromoNote, GroupPromo, true),
            new Known("*BubbleWitch*", "Bubble Witch", PromoNote, GroupPromo, true),
            new Known("*MarchofEmpires*", "March of Empires", PromoNote, GroupPromo, true),
            new Known("*CookingFever*", "Cooking Fever", PromoNote, GroupPromo, true),
            // ---- Microsoft
            new Known("Microsoft.BingNews", "Noticias (MSN)", "Lector de noticias de MSN.", GroupMicrosoft, true),
            new Known("Microsoft.BingWeather", "El Tiempo (MSN)", "Pronóstico del tiempo de MSN.", GroupMicrosoft, true),
            new Known("Microsoft.BingFinance", "Dinero (MSN)", "Cotizaciones de MSN.", GroupMicrosoft, true),
            new Known("Microsoft.BingSports", "Deportes (MSN)", "Resultados deportivos de MSN.", GroupMicrosoft, true),
            new Known("Microsoft.Copilot", "Copilot", "Asistente de IA de Microsoft. Se reinstala desde Microsoft Store.", GroupMicrosoft, true),
            new Known("Microsoft.Windows.Ai.Copilot.Provider", "Copilot (componente de Windows)", "Parte de Copilot integrada en Windows 11.", GroupMicrosoft, true),
            new Known("MicrosoftWindows.Client.WebExperience", "Widgets de Windows 11", "El panel de noticias y el tiempo de la barra de tareas (Windows Web Experience Pack).", GroupMicrosoft, true),
            new Known("Microsoft.WidgetsPlatformRuntime", "Widgets (componente)", "Motor del panel de Widgets de Windows 11.", GroupMicrosoft, true),
            new Known("Microsoft.GetHelp", "Obtener ayuda", "Chat de soporte de Microsoft.", GroupMicrosoft, false),
            new Known("Microsoft.Getstarted", "Sugerencias", "Consejos de uso de Windows.", GroupMicrosoft, true),
            new Known("Microsoft.WindowsFeedbackHub", "Centro de opiniones", "Para enviar comentarios a Microsoft.", GroupMicrosoft, true),
            new Known("Microsoft.MicrosoftOfficeHub", "Office (acceso a la web)", "No es Office: solo un lanzador hacia office.com. Tu Office instalado no se toca.", GroupMicrosoft, true),
            new Known("Microsoft.Office.OneNote", "OneNote para Windows 10", "Versión antigua de OneNote de la Tienda.", GroupMicrosoft, true),
            new Known("Microsoft.SkypeApp", "Skype", "Cliente de Skype de la Tienda.", GroupMicrosoft, true),
            new Known("Microsoft.People", "Contactos", "Libreta de contactos (la usa Correo).", GroupMicrosoft, false),
            new Known("Microsoft.Messaging", "Mensajes", "App de SMS para equipos con SIM.", GroupMicrosoft, true),
            new Known("Microsoft.OneConnect", "Planes móviles", "Contratación de datos móviles.", GroupMicrosoft, true),
            new Known("Microsoft.Wallet", "Wallet", "Monedero de Microsoft (sin uso en PC).", GroupMicrosoft, true),
            new Known("Microsoft.MixedReality.Portal", "Portal de realidad mixta", "Solo sirve con cascos Windows Mixed Reality.", GroupMicrosoft, true),
            new Known("Microsoft.Microsoft3DViewer", "Visor 3D", "Visor de modelos 3D.", GroupMicrosoft, true),
            new Known("Microsoft.3DBuilder", "3D Builder", "Editor de modelos 3D.", GroupMicrosoft, true),
            new Known("Microsoft.Print3D", "Print 3D", "Impresión 3D.", GroupMicrosoft, true),
            new Known("Microsoft.MSPaint", "Paint 3D", "El Paint clásico no se toca.", GroupMicrosoft, false),
            new Known("Microsoft.ZuneMusic", "Groove Música / Reproductor multimedia", "Reproductor de música.", GroupMicrosoft, false),
            new Known("Microsoft.ZuneVideo", "Películas y TV", "Reproductor de vídeo de la Tienda.", GroupMicrosoft, true),
            new Known("Microsoft.WindowsMaps", "Mapas", "Mapas sin conexión.", GroupMicrosoft, true),
            new Known("Microsoft.WindowsSoundRecorder", "Grabadora de voz", "Grabadora de audio sencilla.", GroupMicrosoft, true),
            new Known("Microsoft.WindowsAlarms", "Alarmas y reloj", "Alarmas, temporizador y cronómetro.", GroupMicrosoft, true),
            new Known("microsoft.windowscommunicationsapps", "Correo y Calendario", "Si usas otra app de correo, sobra.", GroupMicrosoft, false),
            new Known("Microsoft.YourPhone", "Enlace Móvil (Tu Teléfono)", "Se queda en segundo plano aunque no lo uses.", GroupMicrosoft, false),
            new Known("Microsoft.549981C3F5F10", "Cortana", "Asistente de voz, ya retirado por Microsoft.", GroupMicrosoft, true),
            new Known("Microsoft.Todos", "Microsoft To Do", "Lista de tareas.", GroupMicrosoft, true),
            new Known("Microsoft.PowerAutomateDesktop", "Power Automate", "Automatización de tareas de oficina.", GroupMicrosoft, true),
            new Known("MicrosoftTeams", "Teams (personal)", "Chat de Teams para uso personal.", GroupMicrosoft, true),
            new Known("Microsoft.Office.Sway", "Sway", "Presentaciones web.", GroupMicrosoft, true),
            new Known("Microsoft.NetworkSpeedTest", "Network Speed Test", "Prueba de velocidad de Microsoft.", GroupMicrosoft, true),
            new Known("MSTeams", "Microsoft Teams", "Se inicia con Windows aunque no lo uses.", GroupMicrosoft, true),
            new Known("Microsoft.Windows.DevHome", "Dev Home", "Panel para desarrolladores.", GroupMicrosoft, true),
            new Known("MicrosoftCorporationII.MicrosoftFamily", "Microsoft Family", "Control parental de Microsoft.", GroupMicrosoft, true),
            new Known("Microsoft.BingSearch", "Búsqueda web en Inicio (Bing)", "Resultados web dentro del buscador de Windows.", GroupOptional, false),
            new Known("Microsoft.Bing*", "App de MSN", "App de contenido de MSN.", GroupMicrosoft, true),
            new Known("Microsoft.OutlookForWindows", "Outlook (nuevo)", "El cliente de correo nuevo de Microsoft.", GroupOptional, false),
            // ---- Xbox
            new Known("Microsoft.XboxApp", "Xbox Console Companion (antigua)", "App antigua de Xbox, ya sin servicio.", GroupXbox, true),
            new Known("Microsoft.GamingApp", "App de Xbox", "Necesaria para Game Pass. Quítala solo si no lo usas.", GroupXbox, false),
            new Known("Microsoft.XboxSpeechToTextOverlay", "Xbox: voz a texto", "Accesibilidad para chats de juego.", GroupXbox, false),
            // ---- útiles para algunos
            new Known("Microsoft.MicrosoftStickyNotes", "Notas rápidas", "Notas adhesivas del escritorio.", GroupOptional, false),
            new Known("Microsoft.WindowsCamera", "Cámara", "App de la webcam.", GroupOptional, false),
            new Known("Microsoft.ScreenSketch", "Recorte y anotación", "Capturas de pantalla con Win+Mayús+S.", GroupOptional, false),
            new Known("Microsoft.Windows.Photos", "Fotos", "Es el visor de imágenes predeterminado.", GroupOptional, false),
            new Known("Microsoft.WindowsCalculator", "Calculadora", "La calculadora de Windows.", GroupOptional, false),
            // ---- apps que trae Windows 11 de serie (útiles para mucha gente: nunca se sugieren)
            new Known("Microsoft.Paint", "Paint", "Editor de imágenes de Windows 11.", GroupOptional, false),
            new Known("Microsoft.WindowsNotepad", "Bloc de notas", "Editor de texto de Windows 11.", GroupOptional, false),
            new Known("MicrosoftCorporationII.QuickAssist", "Asistencia rápida", "Para dar o recibir ayuda remota.", GroupOptional, false),
            new Known("Microsoft.Whiteboard", "Whiteboard", "Pizarra de Microsoft.", GroupMicrosoft, true),
            new Known("Microsoft.MicrosoftJournal", "Journal", "Cuaderno para lápiz digital.", GroupMicrosoft, true),
            new Known("SpotifyAB.SpotifyMusic", "Spotify", "Si lo usas, déjalo.", GroupOptional, false)
        };

        /// <summary>Paquetes que TweakLedger nunca quita: fragmento del nombre y motivo.</summary>
        private static readonly string[][] LockedHints =
        {
            // fragmento del nombre, título legible, motivo
            new[] { "Microsoft.WindowsStore", "Microsoft Store", "Sin ella no se instalan ni actualizan apps." },
            new[] { "Microsoft.StorePurchaseApp", "Compras de Microsoft Store", "Componente de Microsoft Store." },
            new[] { "Microsoft.DesktopAppInstaller", "Instalador de apps (winget)", "Instala y actualiza apps." },
            new[] { "Microsoft.Services.Store", "Servicios de Microsoft Store", "Componente de Microsoft Store." },
            new[] { "Microsoft.GamingServices", "Gaming Services", "Los juegos de la Tienda (como Roblox) lo necesitan." },
            new[] { "Microsoft.XboxIdentityProvider", "Identidad de Xbox", "Inicio de sesión que usan los juegos de la Tienda." },
            new[] { "Microsoft.Xbox.TCUI", "Interfaz de Xbox", "La usan los juegos de la Tienda." },
            new[] { "Microsoft.XboxGameCallableUI", "Interfaz de juegos de Xbox", "La usan los juegos de la Tienda." },
            new[] { "Microsoft.XboxGamingOverlay", "Xbox Game Bar", "Sin ella Windows muestra avisos al abrir juegos." },
            new[] { "Microsoft.XboxGameOverlay", "Complemento de Xbox Game Bar", "Componente de Xbox Game Bar." },
            new[] { "Microsoft.SecHealthUI", "Seguridad de Windows", "Panel del antivirus de Windows." },
            new[] { "NVIDIACorp", "Panel de control de NVIDIA", "Ajustes de tu tarjeta gráfica." },
            new[] { "RealtekSemiconductorCorp", "Consola de audio Realtek", "Ajustes de tu tarjeta de sonido." },
            new[] { "AppUp.Intel", "Panel de Intel", "Ajustes de un driver de Intel." },
            new[] { "AdvancedMicroDevicesInc", "Software de AMD", "Ajustes de un driver de AMD." },
            new[] { "DolbyLaboratories", "Dolby", "Audio Dolby." },
            new[] { "DTSInc", "DTS", "Audio DTS." },
            new[] { "A-Volute", "Nahimic", "Audio Nahimic." },
            new[] { "Microsoft.XboxSpeechToTextOverlay", "Xbox: voz a texto", "Componente de Xbox que usan los juegos de la Tienda." },
            new[] { "Microsoft.WindowsTerminal", "Terminal de Windows", "Consola del sistema." },
            new[] { "ROBLOX", "Roblox", "Juego instalado por ti. Si quieres quitarlo, hazlo desde Configuración de Windows." },
            new[] { "Minecraft", "Minecraft", "Juego instalado por ti." },
            new[] { "Microsoft.4297127D64EC6", "Minecraft Launcher", "Juego instalado por ti." },
            new[] { "Claude", "Claude", "Es la app con la que se creó TweakLedger." }
        };

        /// <summary>Componentes del sistema, códecs y bibliotecas: no se muestran.</summary>
        private static readonly string[] HiddenPrefixes =
        {
            "Microsoft.VCLibs", "Microsoft.NET.", "Microsoft.UI.Xaml", "Microsoft.WindowsAppRuntime", "Microsoft.WinAppRuntime",
            "Microsoft.LanguageExperiencePack", "Microsoft.HEIF", "Microsoft.HEVC", "Microsoft.VP9", "Microsoft.AV1", "Microsoft.MPEG2",
            "Microsoft.WebMedia", "Microsoft.WebpImage", "Microsoft.RawImage", "Microsoft.Winget", "MicrosoftWindows.", "Microsoft.Windows.",
            "Microsoft.MicrosoftEdge", "Microsoft.Edge", "Microsoft.Win32WebViewHost", "Microsoft.AAD", "Microsoft.AccountsControl",
            "Microsoft.Advertising", "Microsoft.LockApp", "Microsoft.BioEnrollment", "Microsoft.CredDialogHost", "Microsoft.ECApp",
            "Microsoft.AsyncTextService", "Microsoft.DirectX", "Microsoft.Direct3D", "windows.", "InputApp", "NcsiUwpApp",
            "Microsoft.Office.ActionsServer", "Microsoft.OfficePushNotification", "aimgr",
            "Microsoft.ApplicationCompatibilityEnhancements", "Microsoft.StartExperiencesApp", "Microsoft.WindowsAppSDK", "Microsoft.Services.Store"
        };

        private static bool Wild(string name, string pattern)
        {
            if (pattern.IndexOf('*') < 0) return string.Equals(name, pattern, StringComparison.OrdinalIgnoreCase);
            string[] parts = pattern.Split('*');
            int pos = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (part.Length == 0) continue;
                int at = name.IndexOf(part, pos, StringComparison.OrdinalIgnoreCase);
                if (at < 0) return false;
                if (i == 0 && at != 0) return false;                       // sin * inicial: debe empezar así
                pos = at + part.Length;
            }
            string last = parts[parts.Length - 1];
            return last.Length == 0 || name.EndsWith(last, StringComparison.OrdinalIgnoreCase);
        }

        private static string[] LockEntry(string name)
        {
            foreach (string[] h in LockedHints)
                if (name.IndexOf(h[0], StringComparison.OrdinalIgnoreCase) >= 0) return h;
            return null;
        }

        private static string LockReason(string name)
        {
            string[] h = LockEntry(name);
            return h == null ? null : h[2];
        }

        private static bool Hidden(string name)
        {
            foreach (string p in HiddenPrefixes)
                if (name.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Clasifica un paquete. Devuelve null si no debe mostrarse.</summary>
        public static AppxInfo Classify(string name, string startName, bool framework, bool nonRemovable, string signature)
        {
            if (string.IsNullOrEmpty(name) || framework || nonRemovable) return null;
            if (string.Equals(signature, "System", StringComparison.OrdinalIgnoreCase)) return null;
            AppxInfo a = new AppxInfo();
            a.Name = name;
            string[] locked = LockEntry(name);
            if (locked != null)
            {
                a.Title = locked[1];
                a.Note = locked[2];
                a.Group = GroupLocked;
                a.Locked = true;
                return a;
            }
            foreach (Known k in Catalog)
            {
                if (!Wild(name, k.Pattern)) continue;
                a.Title = k.Title;
                a.Note = k.Note;
                a.Group = k.Group;
                a.Recommended = k.Rec;
                return a;
            }
            if (Hidden(name)) return null;
            a.Title = string.IsNullOrEmpty(startName) ? name : startName;
            a.Note = "Instalada por ti o por el fabricante del equipo. Quítala solo si sabes que no la usas.";
            a.Group = GroupOther;
            return a;
        }

        /// <summary>Apps instaladas para el usuario actual (solo lectura). error != null si PowerShell falló.</summary>
        public static List<AppxInfo> ListInstalled(out string error)
        {
            error = null;
            List<AppxInfo> list = new List<AppxInfo>();
            ShellResult r = Shell.PowerShell(
                "$start = @{}; try { Get-StartApps | ForEach-Object { $f = ($_.AppID -split '!')[0]; if (-not $start.ContainsKey($f)) { $start[$f] = $_.Name } } } catch { } ; " +
                "$out = Get-AppxPackage | ForEach-Object { [pscustomobject]@{ n = $_.Name; r = [bool]$_.NonRemovable; w = [bool]$_.IsFramework; " +
                "s = [string]$_.SignatureKind; d = [string]$start[$_.PackageFamilyName] } } ; " +
                "$json = ConvertTo-Json -Compress -InputObject @($out) ; " +
                "[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($json))", 120000);
            if (!r.Ok)
            {
                error = r.Error.Trim();
                return list;
            }
            try
            {
                string json = Encoding.UTF8.GetString(Convert.FromBase64String(r.Output.Trim()));
                List<Dictionary<string, object>> rows = Json.Deserialize<List<Dictionary<string, object>>>(json);
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (Dictionary<string, object> row in rows)
                {
                    string name = Convert.ToString(row["n"]);
                    if (!seen.Add(name)) continue;
                    AppxInfo a = Classify(name, Convert.ToString(row["d"]), Convert.ToBoolean(row["w"]), Convert.ToBoolean(row["r"]), Convert.ToString(row["s"]));
                    if (a != null) list.Add(a);
                }
            }
            catch (Exception ex) { error = ex.Message; }
            list.Sort((x, y) =>
            {
                int gx = Array.IndexOf(Groups, x.Group), gy = Array.IndexOf(Groups, y.Group);
                if (gx != gy) return gx.CompareTo(gy);
                return string.Compare(x.Title, y.Title, StringComparison.CurrentCultureIgnoreCase);
            });
            return list;
        }

        /// <summary>
        /// Quita la app para el usuario actual y su copia "aprovisionada" (para que Windows no la reinstale).
        /// Devuelve null si salió bien, o el error. No se puede deshacer desde TweakLedger.
        /// </summary>
        public static string Remove(AppxInfo app)
        {
            if (app == null || string.IsNullOrEmpty(app.Name)) return "app no válida";
            if (app.Locked || LockReason(app.Name) != null) return "app protegida";
            string n = Shell.PsQuote(app.Name);
            ShellResult r = Shell.PowerShell(
                "Get-AppxPackage -Name " + n + " | Remove-AppxPackage ; " +
                "try { Get-AppxProvisionedPackage -Online | Where-Object { $_.DisplayName -eq " + n + " } | Remove-AppxProvisionedPackage -Online | Out-Null } catch { }",
                300000);
            if (r.Ok) Logger.Info("App quitada: {0} ({1})", app.Title, app.Name);
            else Logger.Warn("No se pudo quitar {0}: {1}", app.Name, r.Error.Trim());
            return r.Ok ? null : r.Error.Trim();
        }
    }

    // ====================================================================== Microsoft Office

    public sealed class OfficeInfo
    {
        public bool Installed;
        public string Product = "";
        public string Version = "";
        public string UninstallCommand;
        public int ServiceStart = -1;
    }

    /// <summary>Microsoft Office instalado con Hacer clic y ejecutar (Click-to-Run).</summary>
    public static class Office
    {
        public const string ServiceName = "ClickToRunSvc";
        private const string Config = @"SOFTWARE\Microsoft\Office\ClickToRun\Configuration";

        public static OfficeInfo Detect()
        {
            OfficeInfo o = new OfficeInfo();
            string ids = Reg.GetString("HKLM", Config, "ProductReleaseIds");
            o.ServiceStart = Services.GetStart(ServiceName);
            o.Installed = !string.IsNullOrEmpty(ids) && o.ServiceStart >= 0;
            if (!o.Installed) return o;
            o.Version = Reg.GetString("HKLM", Config, "VersionToReport") ?? "";
            o.Product = ids;
            // Con varios idiomas instalados hay una entrada por idioma: se prefiere la del idioma principal
            // (quitar un idioma secundario no desinstala Office).
            string culture = Reg.GetString("HKLM", Config, "ClientCulture") ?? "";
            string fallback = null, fallbackName = null;
            foreach (string root in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
            {
                foreach (string sub in Reg.SubKeys("HKLM", root))
                {
                    string un = Reg.GetString("HKLM", root + "\\" + sub, "UninstallString");
                    if (un == null || un.IndexOf("OfficeClickToRun.exe", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    string dn = Reg.GetString("HKLM", root + "\\" + sub, "DisplayName");
                    if (culture.Length > 0 && un.IndexOf("culture=" + culture, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        if (fallback == null) { fallback = un; fallbackName = dn; }
                        continue;
                    }
                    if (!string.IsNullOrEmpty(dn)) o.Product = dn;
                    o.UninstallCommand = un;
                    return o;
                }
            }
            if (fallback != null)
            {
                o.UninstallCommand = fallback;
                if (!string.IsNullOrEmpty(fallbackName)) o.Product = fallbackName;
            }
            return o;
        }

        /// <summary>Abre el desinstalador oficial de Microsoft (con su propia confirmación). null = iniciado.</summary>
        public static string LaunchUninstaller(OfficeInfo o)
        {
            if (o == null || string.IsNullOrEmpty(o.UninstallCommand)) return "No se encontró el desinstalador de Office.";
            if (Services.GetStart(ServiceName) == 4) return "Office está desactivado: vuelve a 'Normal' antes de desinstalarlo (el desinstalador necesita su servicio).";
            try
            {
                string cmd = o.UninstallCommand.Trim();
                string exe, args;
                if (cmd.StartsWith("\""))
                {
                    int end = cmd.IndexOf('"', 1);
                    if (end < 0) return "Comando de desinstalación no reconocido.";
                    exe = cmd.Substring(1, end - 1);
                    args = cmd.Substring(end + 1).Trim();
                }
                else
                {
                    int sp = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                    if (sp < 0) return "Comando de desinstalación no reconocido.";
                    exe = cmd.Substring(0, sp + 4);
                    args = cmd.Substring(sp + 4).Trim();
                }
                // Por su ruta completa: con solo el nombre, Windows lo buscaría antes en la carpeta de TweakLedger que en la de Office.
                if (!Path.IsPathRooted(exe) || !string.Equals(Path.GetFileName(exe), "OfficeClickToRun.exe", StringComparison.OrdinalIgnoreCase))
                    return "El desinstalador no es el oficial de Office.";
                Shell.Start(exe, args);
                Logger.Info("Desinstalador oficial de Office iniciado: {0}", o.Product);
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }
    }
}
