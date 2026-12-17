using System;
using System.Collections.Generic;
using Microsoft.Win32;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    /// <summary>Un valor del registro con sus dos posiciones. Off == null significa "sin el valor" (se borra).</summary>
    public sealed class PrefValue
    {
        public string Hive, Path, Name;
        public RegistryValueKind Kind;
        public object On, Off;
        /// <summary>Cómo se lee la preferencia cuando el valor no existe en el registro.</summary>
        public bool MissingIsOn;

        public static PrefValue D(string hive, string path, string name, uint on, uint off, bool missingIsOn)
        {
            PrefValue v = new PrefValue();
            v.Hive = hive; v.Path = path; v.Name = name; v.Kind = RegistryValueKind.DWord;
            v.On = on; v.Off = off; v.MissingIsOn = missingIsOn;
            return v;
        }

        /// <summary>Activada = el valor existe con ese número; desactivada = el valor no existe.</summary>
        public static PrefValue DOrAbsent(string hive, string path, string name, uint on)
        {
            PrefValue v = new PrefValue();
            v.Hive = hive; v.Path = path; v.Name = name; v.Kind = RegistryValueKind.DWord;
            v.On = on; v.Off = null; v.MissingIsOn = false;
            return v;
        }

        public static PrefValue S(string hive, string path, string name, string on, string off, bool missingIsOn)
        {
            PrefValue v = new PrefValue();
            v.Hive = hive; v.Path = path; v.Name = name; v.Kind = RegistryValueKind.String;
            v.On = on; v.Off = off; v.MissingIsOn = missingIsOn;
            return v;
        }
    }

    /// <summary>Una preferencia de comodidad de Windows: no cambia el rendimiento, solo cómo se ve o se comporta.</summary>
    public sealed class Preference
    {
        public string Id, Group, Title, Note;
        /// <summary>Cuándo se nota el cambio; null = al instante.</summary>
        public string Effect;
        /// <summary>Compilación mínima de Windows (22000 = Windows 11); 0 = cualquiera.</summary>
        public int MinBuild;
        public PrefValue[] Values;
        /// <summary>Qué hay que avisar a Windows para que lo aplique sin reiniciar: "explorer", "theme", "taskbar" o null.</summary>
        public string Refresh;

        public string JournalId { get { return Preferences.Prefix + Id; } }
    }

    /// <summary>
    /// Preferencias de Windows con interruptor. Cada cambio pasa por el diario con el identificador "pref-...",
    /// así que Historial puede devolver el valor que tenía el equipo, igual que con los ajustes.
    /// </summary>
    public static class Preferences
    {
        public const string Prefix = "pref-";
        public const string GroupExplorer = "Explorador de archivos";
        public const string GroupLook = "Apariencia";
        public const string GroupTaskbar = "Barra de tareas y ventanas";
        public const string GroupBoot = "Arranque y errores";
        public static readonly string[] Groups = { GroupExplorer, GroupLook, GroupTaskbar, GroupBoot };

        private const string HKLM = "HKLM";
        private const string HKCU = "HKCU";
        private const string Advanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        private const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        private static readonly Preference[] Catalog = Build();

        private static Preference Make(string id, string group, string title, string note, string effect, string refresh, int minBuild, params PrefValue[] values)
        {
            Preference p = new Preference();
            p.Id = id; p.Group = group; p.Title = title; p.Note = note; p.Effect = effect; p.Refresh = refresh; p.MinBuild = minBuild; p.Values = values;
            return p;
        }

        private static Preference[] Build()
        {
            return new[]
            {
                // ---- Explorador de archivos
                Make("show-ext", GroupExplorer, "Mostrar las extensiones de archivo",
                    "Verás .exe, .zip o .mp4 al final de cada nombre. Ayuda a no abrir por error un programa disfrazado de documento.",
                    null, "explorer", 0,
                    PrefValue.D(HKCU, Advanced, "HideFileExt", 0, 1, false)),
                Make("show-hidden", GroupExplorer, "Mostrar archivos y carpetas ocultos",
                    "Deja ver carpetas como AppData. Los archivos protegidos del sistema siguen ocultos.",
                    null, "explorer", 0,
                    PrefValue.D(HKCU, Advanced, "Hidden", 1, 2, false)),
                Make("long-paths", GroupExplorer, "Permitir rutas de más de 260 caracteres",
                    "Para programas que lo admiten, como herramientas de desarrollo o de copias de seguridad.",
                    "Al reiniciar", null, 0,
                    PrefValue.D(HKLM, @"SYSTEM\CurrentControlSet\Control\FileSystem", "LongPathsEnabled", 1, 0, false)),

                // ---- Apariencia
                Make("dark-theme", GroupLook, "Tema oscuro en Windows y en las apps",
                    "Cambia a oscuro la barra de tareas, el menú Inicio, Configuración y las apps que siguen el tema de Windows.",
                    null, "theme", 0,
                    PrefValue.D(HKCU, Personalize, "AppsUseLightTheme", 0, 1, false),
                    PrefValue.D(HKCU, Personalize, "SystemUsesLightTheme", 0, 1, false)),
                Make("scrollbars", GroupLook, "Barras de desplazamiento siempre visibles",
                    "En Configuración y en las apps de la Store dejan de esconderse cuando no mueves el mouse.",
                    "Al reabrir las apps", null, 0,
                    PrefValue.D(HKCU, @"Control Panel\Accessibility", "DynamicScrollbars", 0, 1, false)),
                Make("login-sharp", GroupLook, "Fondo nítido al iniciar sesión",
                    "Quita el desenfoque de la imagen de fondo en la pantalla donde escribes la contraseña.",
                    "En el próximo inicio de sesión", null, 0,
                    PrefValue.DOrAbsent(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\System", "DisableAcrylicBackgroundOnLogon", 1)),

                // ---- Barra de tareas y ventanas
                Make("hide-search", GroupTaskbar, "Ocultar la búsqueda de la barra de tareas",
                    "Quita el cuadro o el icono de búsqueda. Puedes seguir buscando al abrir Inicio y escribir.",
                    null, "taskbar", 0,
                    PrefValue.D(HKCU, @"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", 0, 1, false)),
                Make("hide-taskview", GroupTaskbar, "Ocultar el botón Vista de tareas",
                    "El atajo Win + Tab sigue funcionando.",
                    null, "taskbar", 0,
                    PrefValue.D(HKCU, Advanced, "ShowTaskViewButton", 0, 1, false)),
                Make("no-snap", GroupTaskbar, "No acoplar ventanas al arrastrarlas",
                    "Las ventanas dejan de ajustarse solas a media pantalla al llevarlas a un borde. Evita acoples por accidente.",
                    "Al cerrar sesión", null, 0,
                    PrefValue.S(HKCU, @"Control Panel\Desktop", "WindowArrangementActive", "0", "1", false)),
                Make("taskbar-left", GroupTaskbar, "Barra de tareas alineada a la izquierda",
                    "Inicio y los iconos vuelven a la esquina, como en Windows 10.",
                    null, "taskbar", 22000,
                    PrefValue.D(HKCU, Advanced, "TaskbarAl", 0, 1, false)),
                Make("end-task", GroupTaskbar, "Finalizar tarea desde la barra de tareas",
                    "Añade 'Finalizar tarea' al menú del botón derecho de cada app en la barra.",
                    null, "taskbar", 22631,
                    PrefValue.DOrAbsent(HKCU, Advanced + @"\TaskbarDeveloperSettings", "TaskbarEndTask", 1)),

                // ---- Arranque y errores
                Make("numlock", GroupBoot, "Bloq Num activado al iniciar sesión",
                    "El teclado numérico queda listo sin tener que pulsar la tecla.",
                    "En el próximo inicio de sesión", null, 0,
                    PrefValue.S(HKCU, @"Control Panel\Keyboard", "InitialKeyboardIndicators", "2", "0", false)),
                Make("verbose-logon", GroupBoot, "Mensajes detallados al iniciar y apagar",
                    "En lugar de 'Espere', Windows dice qué está haciendo. Útil si el arranque o el apagado se quedan parados.",
                    "En el próximo arranque", null, 0,
                    PrefValue.D(HKLM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "VerboseStatus", 1, 0, false)),
                Make("bsod-details", GroupBoot, "Pantallazo azul con datos técnicos",
                    "Si Windows se cuelga, muestra los códigos del error en vez de solo la cara triste. Ayuda a diagnosticar.",
                    "Al reiniciar", null, 0,
                    PrefValue.D(HKLM, @"SYSTEM\CurrentControlSet\Control\CrashControl", "DisplayParameters", 1, 0, false),
                    PrefValue.D(HKLM, @"SYSTEM\CurrentControlSet\Control\CrashControl", "DisableEmoticon", 1, 0, false))
            };
        }

        /// <summary>Las preferencias que existen en esta versión de Windows.</summary>
        public static List<Preference> Available()
        {
            int build = Environment.OSVersion.Version.Build;
            List<Preference> l = new List<Preference>();
            foreach (Preference p in Catalog) if (p.MinBuild <= build) l.Add(p);
            return l;
        }

        public static Preference[] All { get { return Catalog; } }

        /// <summary>Busca por el identificador del diario ("pref-...").</summary>
        public static Preference Find(string journalId)
        {
            if (journalId == null || !journalId.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase)) return null;
            foreach (Preference p in Catalog)
                if (string.Equals(p.JournalId, journalId, StringComparison.OrdinalIgnoreCase)) return p;
            return null;
        }

        private static bool IsOn(PrefValue v)
        {
            RegistryValueKind kind;
            object cur = Reg.Get(v.Hive, v.Path, v.Name, out kind);
            if (cur == null) return v.MissingIsOn;
            return Reg.Matches(v.Hive, v.Path, v.Name, v.On, v.Kind);
        }

        /// <summary>Estado actual leído del registro: activada solo si todos sus valores lo están. Solo lectura.</summary>
        public static bool Get(Preference p)
        {
            foreach (PrefValue v in p.Values) if (!IsOn(v)) return false;
            return true;
        }

        /// <summary>
        /// Cambia la preferencia. Si TweakLedger ya la había cambiado, primero devuelve lo que había (así el diario
        /// nunca acumula cambios de ida y vuelta); solo escribe si después de eso todavía hace falta.
        /// Devuelve null si salió bien, o el motivo del fallo.
        /// </summary>
        public static string Set(Preference p, bool on)
        {
            string id = p.JournalId;
            bool wrote = false;
            try
            {
                if (Backup.HasEntries(id))
                {
                    RunResult r = Restorer.Revert(id, null);
                    if (!r.Ok) return string.Join(" ", r.Messages.ToArray());
                }
                if (Get(p) != on)
                {
                    wrote = true;
                    Ctx ctx = new Ctx(id);
                    foreach (PrefValue v in p.Values)
                    {
                        if (v.Path.IndexOf(@"\Policies\", StringComparison.OrdinalIgnoreCase) >= 0) ctx.TrackNewKey(v.Hive, v.Path);
                        object target = on ? v.On : v.Off;
                        if (target == null) ctx.DeleteValue(v.Hive, v.Path, v.Name);
                        else ctx.SetValue(v.Hive, v.Path, v.Name, target, v.Kind);
                    }
                    string problem = ctx.Warnings.Count > 0 ? string.Join(" ", ctx.Warnings.ToArray()) : (Get(p) != on ? "Windows no aceptó el cambio." : null);
                    if (problem != null) { Rollback(id); return problem; }
                }
                RefreshShell(p);
                Logger.Info("Preferencia {0}: {1}", p.Id, on ? "activada" : "desactivada");
                return null;
            }
            catch (Exception ex)
            {
                Logger.Warn("Preferencia {0}: {1}", p.Id, ex.Message);
                if (wrote) Rollback(id);
                return ex.Message;
            }
        }

        /// <summary>Un cambio que falló a medias se deshace: no queda nada escrito ni anotado en el diario.</summary>
        private static void Rollback(string journalId)
        {
            try { if (Backup.HasEntries(journalId)) Restorer.Revert(journalId, null); }
            catch (Exception ex) { Logger.Warn("No se pudo deshacer {0}: {1}", journalId, ex.Message); }
        }

        /// <summary>Avisa a Windows para que aplique el cambio sin reiniciar el Explorador. Nunca falla.</summary>
        public static void RefreshShell(Preference p)
        {
            try
            {
                if (p == null || p.Refresh == null) return;
                if (p.Refresh == "explorer")
                {
                    Native.SHChangeNotify(Native.SHCNE_ASSOCCHANGED, Native.SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero);
                    Native.BroadcastSettingChange("ShellState");
                }
                else if (p.Refresh == "theme") Native.BroadcastSettingChange("ImmersiveColorSet");
                else if (p.Refresh == "taskbar") Native.BroadcastSettingChange("TraySettings");
            }
            catch (Exception ex) { Logger.Warn("Aviso de cambio a Windows: {0}", ex.Message); }
        }
    }
}
