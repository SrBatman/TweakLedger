using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>Datos de presentación de un ajuste (ux-spec 10.2 a 10.4), indexados por su id del catálogo.</summary>
    internal sealed class TweakMeta
    {
        public string Title, Benefit, Topic, Keywords;
        public bool CutsNetwork, FlickersDisplay;
    }

    internal sealed class CleanMeta
    {
        public string Name, Line;
        public int Group;   // 0 seguro, 1 con precaución, 2 mantenimiento
    }

    /// <summary>Tablas de nombres y textos de la especificación de UX.</summary>
    internal static class Meta
    {
        public const string TopicPower = "Energía y CPU";
        public const string TopicGpu = "Pantalla y GPU";
        public const string TopicInput = "Mouse y teclado";
        public const string TopicNet = "Red";
        public const string TopicUi = "Interfaz de Windows";
        public const string TopicBg = "Segundo plano";
        public const string TopicGames = "Juegos";
        public const string TopicBrowsers = "Navegadores";

        public static readonly string[] Topics = { TopicPower, TopicGpu, TopicInput, TopicNet, TopicUi, TopicBg, TopicBrowsers, TopicGames };
        public static readonly string[] Levels = { "Recomendados", "Opcionales", "Experimentales" };
        public static readonly string[] LevelTag = { "Recomendado", "Opcional", "Experimental" };
        public static readonly string[] LevelIntro =
        {
            "Los que conviene tener activos en este PC. Todos se pueden revertir.",
            "Dependen de cómo uses el PC. Lee cada uno antes de activarlo.",
            "Sin beneficio comprobado. Activa uno a la vez y mide el resultado."
        };

        private static readonly Dictionary<string, TweakMeta> Tweaks = BuildTweaks();

        private static void Add(Dictionary<string, TweakMeta> d, string id, string title, string benefit, string topic, string keywords)
        {
            TweakMeta m = new TweakMeta();
            m.Title = title;
            m.Benefit = benefit;
            m.Topic = topic;
            m.Keywords = keywords;
            d[id] = m;
        }

        private static Dictionary<string, TweakMeta> BuildTweaks()
        {
            Dictionary<string, TweakMeta> d = new Dictionary<string, TweakMeta>(StringComparer.OrdinalIgnoreCase);
            Add(d, "power-plan", "Plan de energía para juegos", "Evita que la CPU aparque núcleos y que los USB entren en ahorro. Respuesta más constante.", TopicPower, "alto rendimiento, core parking");
            Add(d, "mmcss", "Menos CPU reservada para segundo plano", "Reserva 10% de CPU para tareas de fondo en lugar de 20%. Efecto pequeño.", TopicPower, "MMCSS, SystemResponsiveness");
            Add(d, "bcd-timers", "Relojes del sistema por defecto", "Quita relojes forzados por guías antiguas que añaden latencia. Si no hay, no cambia nada.", TopicPower, "HPET, useplatformclock, useplatformtick");
            Add(d, "refresh-max", "Monitores a su frecuencia máxima", "Pone cada monitor en sus Hz más altos. Es de lo que más se nota en fluidez.", TopicGpu, "Hz, tasa de refresco");
            Add(d, "game-mode", "Modo de juego de Windows", "Windows prioriza el juego en primer plano y pausa Windows Update mientras juegas.", TopicGpu, "Game Mode");
            Add(d, "game-dvr", "Xbox Game Bar sin grabación de fondo", "Apaga la captura de clips en segundo plano, que usa GPU y disco. Win+G sigue funcionando.", TopicGpu, "Game DVR, captura");
            Add(d, "nv-shadercache", "NVIDIA: caché de sombreadores de 16 GB", "El driver conserva más sombreadores compilados: menos tirones tras cada parche o partida.", TopicGpu, "shader cache, tamaño de caché, stutter");
            Add(d, "nv-texfilter", "NVIDIA: filtrado en alto rendimiento", "Cerca de 1% más de FPS en gráficas modestas, con un ligero brillo en texturas lejanas. No cambia la latencia.", TopicGpu, "filtrado de texturas");
            Add(d, "mouse-accel", "Mouse sin aceleración", "Movimiento 1:1 en el escritorio y los menús. Dentro del juego la puntería no cambia.", TopicInput, "precisión del puntero");
            Add(d, "accessibility-keys", "Sin avisos de teclas especiales", "Pulsar Shift cinco veces deja de abrir una ventana en mitad de la partida.", TopicInput, "Sticky Keys, teclas de filtro");
            Add(d, "usb-power", "USB sin ahorro de energía", "Windows no apaga mouse, teclado ni auriculares USB para ahorrar. Evita microcortes.", TopicInput, "HID, suspensión selectiva");
            Add(d, "nic-power", "Tarjeta de red sin ahorro de energía", "El enlace no entra en reposo entre paquetes. La red se corta unos segundos al aplicarlo.", TopicNet, "EEE, Green Ethernet");
            Add(d, "nic-intmod", "Red sin agrupar interrupciones", "La tarjeta avisa de cada paquete al instante. Mejora de microsegundos, no de milisegundos.", TopicNet, "Interrupt Moderation");
            Add(d, "delivery-opt", "Windows Update sin compartir subida", "Windows deja de usar tu conexión para enviar actualizaciones a otros equipos.", TopicNet, "P2P, Optimización de distribución");

            Add(d, "suggestions", "Sin anuncios ni apps instaladas solas", "Quita sugerencias, apps promocionadas y la búsqueda web de Bing del menú Inicio.", TopicUi, "publicidad, Bing");
            Add(d, "telemetry", "Telemetría de Windows al mínimo", "Detiene servicios y tareas de recopilación que causan picos de CPU y disco al azar.", TopicBg, "DiagTrack");
            Add(d, "services-extra", "Sin servicios de mapas ni modo demo", "Apaga mapas sin conexión y el modo demo de tienda. No toca Xbox, Store, audio ni red.", TopicBg, "MapsBroker, RetailDemo, TrkWks");
            Add(d, "fortnite-ini", "Fortnite en pantalla completa sin VSync", "Edita la configuración con copia de seguridad. También quita el desenfoque de movimiento.", TopicGames, "GameUserSettings");
            Add(d, "keyboard-repeat", "Repetición de teclado más rápida", "Una tecla mantenida se repite antes. No reduce la latencia de la primera pulsación.", TopicInput, "repetición");
            Add(d, "qos-games", "Tráfico de juego con marca prioritaria", "Solo sirve si tu router respeta la marca DSCP. Muchos routers domésticos la ignoran.", TopicNet, "QoS, DSCP 46");
            Add(d, "fast-startup", "Sin Inicio rápido de Windows", "Cada encendido arranca limpio, sin arrastrar estado de drivers. Tarda unos segundos más.", TopicPower, "Fast Startup, hiberboot");
            Add(d, "bg-apps", "Apps de la Store sin segundo plano", "Correo, Tiempo y otras dejan de ejecutarse de fondo. Algunas no avisarán hasta que las abras.", TopicBg, "apps en segundo plano");
            Add(d, "edge-bg", "Edge y Chrome sin segundo plano", "Se cierran del todo al cerrar la ventana. Mostrarán el aviso de navegador administrado.", TopicBrowsers, "Startup Boost");
            Add(d, "wsearch", "Sin indexación de archivos", "Menos picos de disco. Buscar dentro de archivos y en Outlook será más lento.", TopicBg, "Windows Search");
            Add(d, "spooler", "Sin cola de impresión", "Solo si no imprimes: también deja de funcionar Imprimir a PDF.", TopicBg, "Spooler, impresora");
            Add(d, "mem-compression", "Sin compresión de memoria", "Con mucha RAM, la CPU deja de gastar ciclos en comprimir memoria. Mejora pequeña.", TopicBg, "MMAgent");
            Add(d, "bcd-dynamictick", "Temporizador del sistema sin pausas", "Hay quien nota fotogramas más estables, sin pruebas controladas. Sube el consumo en reposo.", TopicPower, "disabledynamictick");
            Add(d, "prio-sep", "Turnos de CPU cortos y fijos", "Cambia cómo Windows reparte la CPU con el primer plano. No hay mediciones serias a favor.", TopicPower, "Win32PrioritySeparation");
            Add(d, "hags", "Programación de GPU por hardware", "Efecto medido de 1% a 3%, a favor o en contra según el juego. Pruébalo de ambas formas.", TopicGpu, "HAGS");
            Add(d, "nv-power", "NVIDIA: máximo rendimiento siempre", "La GPU no baja frecuencias: más consumo y calor, sin FPS extra medidos. Solo en sobremesa.", TopicGpu, "modo de energía, prefer maximum performance");
            Add(d, "msi-gpu", "Interrupciones MSI en la tarjeta gráfica", "NVIDIA suele activarlo solo. Reinstalar el driver puede deshacerlo. Pruébalo y mide.", TopicGpu, "MSI mode");
            Add(d, "msi-nic", "Interrupciones MSI en la tarjeta de red", "Los drivers oficiales ya lo activan. Si te quedas sin red al reiniciar, revierte este ajuste.", TopicNet, "MSI mode");
            Add(d, "prio-fortnite", "Fortnite con prioridad alta de CPU", "Beneficio no demostrado. Puede quitar tiempo a los hilos de audio y de entrada.", TopicGames, "IFEO");
            Add(d, "prio-valorant", "Valorant con prioridad alta de CPU", "Beneficio no demostrado. Si Valorant da un error VAN, revierte este ajuste primero.", TopicGames, "IFEO, Vanguard");
            // ajustes nuevos del motor v2 (10.3), con los ids que quedaron en Catalog.cs
            Add(d, "animations-off", "Windows sin animaciones", "Ventanas y menús aparecen al instante. Solo afecta al escritorio, no a los FPS.", TopicUi, "animaciones");
            Add(d, "effects-off", "Sin sombras ni transparencias", "Escritorio más plano y algo más ligero. Es un cambio estético; no sube los FPS.", TopicUi, "sombras, transparencia, Aero Peek");
            Add(d, "menu-delay", "Menús sin retardo", "Los menús se despliegan al instante en lugar de esperar una fracción de segundo.", TopicUi, "MenuShowDelay");
            Add(d, "feeds-off", "Barra de tareas sin extras", "Oculta Noticias e intereses, los Widgets, Reunirse ahora y los destacados de búsqueda.", TopicUi, "noticias, Meet Now, feeds");
            Add(d, "onedrive-off", "OneDrive desactivado", "No arranca ni sincroniza en segundo plano. Tus archivos en la nube no se borran.", TopicBg, "OneDrive");
            Add(d, "tasks-extra", "Sin tareas programadas prescindibles", "Desactiva tareas de mantenimiento prescindibles que despiertan el disco y la CPU.", TopicBg, "Programador de tareas");
            Add(d, "hibernate-off", "Sin hibernación", "Libera el espacio del archivo de hibernación en el disco de Windows. Dejan de estar disponibles Hibernar y el Inicio rápido.", TopicPower, "hiberfil, powercfg");
            // niveles de Office (10.4)
            Add(d, "office-idle", "Office en reposo", "Office funciona, pero su servicio y sus tareas dejan de estar activos todo el tiempo.", "Office", "Click-to-Run");
            Add(d, "office-off", "Office desactivado", "Las apps de Office no abren hasta que lo reactives. Tus documentos no se tocan.", "Office", "Click-to-Run");
            // añadidos en la 2.1
            Add(d, "services-manual", "Servicios poco usados en manual", "Fax, escáneres, sensores y similares solo arrancan si algo los pide. Casi todos ya están así.", TopicBg, "fax, WIA, tarjeta inteligente, servicios");
            Add(d, "wpbt-off", "Sin programas instalados por la BIOS", "Windows deja de ejecutar el instalador que la placa guarda en la BIOS, como el de Armoury Crate.", TopicBg, "WPBT, ASUS, AsusUpdateCheck, Armoury Crate");
            Add(d, "device-apps-off", "Sin apps que se instalan al conectar dispositivos", "Al enchufar un periférico, Windows no descarga solo el programa del fabricante.", TopicBg, "Razer Synapse, coinstaller, metadatos");
            Add(d, "location-off", "Ubicación desactivada", "Ninguna app sabe dónde estás. Lo notan El Tiempo, Mapas y la Luz nocturna con horario solar.", TopicBg, "localización, GPS, lfsvc");
            Add(d, "copilot-off", "Copilot y la IA de Windows desactivados", "Apaga Copilot, Recall y la IA de Paint y del Bloc de notas. En Windows 10 apenas cambia nada.", TopicUi, "Recall, inteligencia artificial, IA");
            Add(d, "edge-extras-off", "Edge sin funciones extra", "Sin asistente de compras, barra lateral, Recompensas ni avisos. Mostrará el aviso de navegador administrado.", TopicBrowsers, "debloat, shopping, sidebar");
            Add(d, "brave-extras-off", "Brave sin funciones extra", "Sin Recompensas, cartera, VPN, Leo ni Noticias. Mostrará el aviso de navegador administrado.", TopicBrowsers, "debloat, rewards, wallet, Leo");
            Add(d, "mpo-off", "Sin superposiciones multiplano (MPO)", "Arreglo conocido para parpadeos y tirones en ventanas con dos monitores. Sin esos síntomas, no lo actives.", TopicGpu, "MPO, OverlayTestMode, parpadeo");
            Add(d, "nv-lowlatency", "NVIDIA: modo de latencia baja", "El procesador prepara un solo fotograma por adelantado: menos retraso cuando la gráfica va al límite.", TopicGpu, "low latency mode, pre-rendered frames, input lag, Reflex");
            Add(d, "nv-refresh", "NVIDIA: frecuencia preferida, la más alta", "Los juegos antiguos en pantalla completa usan los Hz máximos del monitor aunque pidan 60.", TopicGpu, "preferred refresh rate, Hz, 144, 240");
            Add(d, "amd-antilag", "AMD: Radeon Anti-Lag", "El procesador no se adelanta a la gráfica: unos milisegundos menos de retraso. Sin probar aún en una Radeon real.", TopicGpu, "anti-lag, antilag, input lag, Radeon, Adrenalin");
            Add(d, "amd-latency", "AMD: sin funciones que añaden retraso", "Apaga Chill, Enhanced Sync, el límite de FPS del driver y Fluid Motion Frames si estaban activos. Sin probar aún en una Radeon real.", TopicGpu, "chill, enhanced sync, FRTC, AFMF, fluid motion frames, Radeon, Adrenalin");
            Add(d, "win-flip", "Juegos en ventana optimizados (Windows 11)", "Los juegos DirectX 10 y 11 en ventana o sin bordes usan el modo de presentación moderno: menos latencia.", TopicGpu, "flip model, SwapEffectUpgrade, borderless, ventana sin bordes");
            Add(d, "gpu-pref-games", "Juegos en la gráfica dedicada", "En equipos con gráfica integrada y dedicada, tus juegos arrancan siempre con la dedicada.", TopicGpu, "portátil, Optimus, híbrida, GpuPreference, alto rendimiento");
            Add(d, DnsTool.TweakId, "Servidor DNS cambiado", "", "Herramientas", "");
            Add(d, StartupManager.UserServicesTweakId, "Servicios cambiados en Arranque", "", "Arranque", "");
            d["nic-power"].CutsNetwork = true;
            d["nic-intmod"].CutsNetwork = true;
            d["refresh-max"].FlickersDisplay = true;
            return d;
        }

        private static TweakMeta Of(string id)
        {
            TweakMeta m;
            return (id != null && Tweaks.TryGetValue(id, out m)) ? m : null;
        }

        public static string Title(Tweak t) { TweakMeta m = Of(t.Id); return m != null ? m.Title : t.Name; }

        public static string TitleOf(string id, string fallback)
        {
            TweakMeta m = Of(id);
            if (m != null) return m.Title;
            Preference p = Preferences.Find(id);
            return p != null ? Lang.F("Preferencia: {0}", p.Title) : fallback;
        }

        /// <summary>Línea de beneficio; si el id no está en la tabla, la primera frase de la descripción del motor.</summary>
        public static string Benefit(Tweak t)
        {
            TweakMeta m = Of(t.Id);
            if (m != null && !string.IsNullOrEmpty(m.Benefit)) return m.Benefit;
            if (!string.IsNullOrEmpty(t.Summary)) return t.Summary;
            return Copy.FirstSentence(t.Description ?? "", 20);
        }

        public static string Topic(Tweak t)
        {
            TweakMeta m = Of(t.Id);
            if (m != null) return m.Topic;
            if (t.Category == Catalog.CatGpu) return TopicGpu;
            if (t.Category == Catalog.CatInput) return TopicInput;
            if (t.Category == Catalog.CatRed) return TopicNet;
            if (t.Category == Catalog.CatWin) return TopicUi;
            if (t.Category == Catalog.CatServ) return TopicBg;
            if (t.Category == Catalog.CatJuegos) return TopicGames;
            return TopicPower;
        }

        /// <summary>0 recomendados, 1 opcionales, 2 experimentales (ux-spec 2.5).</summary>
        public static int Level(Tweak t)
        {
            if (t.Recommended) return 0;
            return t.Category == Catalog.CatAvz ? 2 : 1;
        }

        public static bool CutsNetwork(string id) { TweakMeta m = Of(id); return m != null && m.CutsNetwork; }
        public static bool FlickersDisplay(string id) { TweakMeta m = Of(id); return m != null && m.FlickersDisplay; }

        /// <summary>Texto en el que busca Optimizar: título, beneficio, descripción, tema, palabras clave e id, sin acentos y en el idioma puesto.</summary>
        public static string SearchText(Tweak t)
        {
            TweakMeta m = Of(t.Id);
            string[] texts = { Title(t), Benefit(t), t.Description, Topic(t), t.Name, t.Id, m != null ? m.Keywords : "" };
            return Fold(string.Join(" ", Array.ConvertAll<string, string>(texts, Lang.T)));
        }

        /// <summary>Minúsculas y sin acentos, para comparar búsquedas.</summary>
        public static string Fold(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            string n = s.Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder(n.Length);
            foreach (char c in n)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        // ------------------------------------------------------------------ limpieza (10.5)

        private static readonly Dictionary<string, CleanMeta> Clean = BuildClean();

        private static void AddClean(Dictionary<string, CleanMeta> d, string id, string name, string line, int group)
        {
            CleanMeta m = new CleanMeta();
            m.Name = name;
            m.Line = line;
            m.Group = group;
            d[id] = m;
        }

        private static Dictionary<string, CleanMeta> BuildClean()
        {
            Dictionary<string, CleanMeta> d = new Dictionary<string, CleanMeta>(StringComparer.OrdinalIgnoreCase);
            AddClean(d, "temp-user", "Archivos temporales del usuario", "Restos de instaladores, navegadores y apps con más de 24 horas.", 0);
            AddClean(d, "temp-win", "Archivos temporales de Windows", "Contenido de la carpeta Temp de Windows con más de 24 horas.", 0);
            AddClean(d, "wu-cache", "Descargas de Windows Update", "Instaladores de actualizaciones que ya se aplicaron.", 0);
            AddClean(d, "do-cache", "Caché de actualizaciones compartidas", "Copias que Windows guarda para enviar actualizaciones a otros equipos.", 0);
            AddClean(d, "wer", "Informes de errores de Windows", "Reportes de fallos ya enviados o en cola.", 0);
            AddClean(d, "dumps", "Volcados de memoria", "Archivos que quedan cuando un programa falla. Solo sirven para depurar.", 0);
            AddClean(d, "game-logs", "Registros de los juegos", "Registros y fallos de Fortnite, Valorant, Epic y Riot. No toca partidas ni ajustes.", 0);
            AddClean(d, "cbs-logs", "Registros de mantenimiento de Windows", "Registros de CBS y DISM con más de 7 días.", 0);
            AddClean(d, "thumbs", "Caché de miniaturas", "Windows la vuelve a crear sola. Las carpetas con imágenes tardarán más la primera vez.", 1);
            AddClean(d, "dx-shaders", "Caché de sombreadores de DirectX", "Solo tras actualizar drivers o si hay tirones raros. Habrá tirones mientras se regenera.", 1);
            AddClean(d, "nv-shaders", "Caché de sombreadores de NVIDIA", "Solo tras actualizar el driver. Las primeras partidas tendrán tirones.", 1);
            AddClean(d, "recycle", "Papelera de reciclaje", "Vacía la papelera de todas las unidades. No podrás recuperar esos archivos.", 1);
            AddClean(d, "trim", "Optimizar unidades SSD", "Ejecuta TRIM en cada SSD para mantener su velocidad de escritura. No borra nada.", 2);
            AddClean(d, "dism", "Limpieza de componentes de Windows", "Tarda de 5 a 15 minutos. Después no podrás desinstalar actualizaciones antiguas.", 2);
            return d;
        }

        public static readonly string[] CleanGroups = { "Seguro de borrar", "Con precaución", "Mantenimiento del disco" };

        public static string CleanName(CleanTarget t) { CleanMeta m; return Clean.TryGetValue(t.Id, out m) ? m.Name : t.Name; }
        public static string CleanLine(CleanTarget t) { CleanMeta m; return Clean.TryGetValue(t.Id, out m) ? m.Line : t.Description; }

        public static int CleanGroup(CleanTarget t)
        {
            CleanMeta m;
            if (Clean.TryGetValue(t.Id, out m)) return m.Group;
            return t.DefaultChecked ? 0 : 1;
        }

        /// <summary>Marcado por defecto según la especificación: lo seguro y TRIM sí; lo delicado y DISM no.</summary>
        public static bool CleanDefault(CleanTarget t)
        {
            CleanMeta m;
            if (!Clean.TryGetValue(t.Id, out m)) return t.DefaultChecked;
            return m.Group == 0 || t.Id == "trim";
        }
    }
}
