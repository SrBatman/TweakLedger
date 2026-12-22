using System;
using System.Collections.Generic;
using System.IO;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    /// <summary>
    /// Los juegos que TweakLedger conoce. De cada uno: sus procesos, dónde se instala, dónde guarda sus ajustes y, si el archivo
    /// se puede editar sin riesgo, qué opciones conviene cambiar para competir.
    ///
    /// Criterio para que una opción entre en Settings (lo que TweakLedger escribe): el menú del propio juego la ofrece, el
    /// significado de cada valor está comprobado (lo documenta el propio archivo, lo dice el estudio o coinciden varios archivos
    /// reales) y hay consenso entre quienes compiten. En la práctica son los interruptores de latencia y claridad: VSync, Reflex,
    /// desenfoques y efectos de lente. Los niveles de calidad, que dependen del equipo y del gusto, van a MenuGuide para ponerlos
    /// a mano. Si el estudio prohíbe tocar el archivo no hay Settings y ConfigWhyNot dice por qué.
    /// </summary>
    public static class GameDefs
    {
        private const string NeutralPriorityNote =
            "Es una función de Windows y no modifica el juego, pero su estudio no documenta nada al respecto: si el juego da un error de anti-cheat al arrancar, revierte esto primero.";

        /// <summary>
        /// Juegos que hoy solo usan DirectX 12: no tienen pantalla completa exclusiva a la que volver, así que la casilla
        /// «Deshabilitar optimizaciones de pantalla completa» no cambia nada en ellos y no se ofrece (ver FullscreenOpt).
        /// </summary>
        private static string OnlyDx12(string game, string since)
        {
            return Lang.F("{0} solo usa DirectX 12{1}, y con DirectX 12 esta casilla no cambia nada", game, since);
        }

        private const string OffOnM = "0=Desactivado;1=Activado";
        private const string OffOnF = "0=Desactivada;1=Activada";
        private const string Reflex = "0=Desactivado;1=Activado;2=Activado + Boost";

        public static List<GameDef> Build()
        {
            List<GameDef> l = new List<GameDef>();
            l.Add(Fortnite());
            l.Add(Valorant());
            l.Add(Cs2());
            l.Add(Apex());
            l.Add(Overwatch());
            l.Add(Siege());
            l.Add(Rust());
            l.Add(Rivals());
            return l;
        }

        private static string RegDir(string hive, string path, string name)
        {
            try
            {
                string v = Reg.GetString(hive, path, name);
                if (string.IsNullOrEmpty(v)) return null;
                v = v.Trim().Trim('"').Replace('/', Path.DirectorySeparatorChar).TrimEnd(Path.DirectorySeparatorChar);
                return (v.Length > 0 && Directory.Exists(v)) ? v : null;
            }
            catch { return null; }
        }

        private static GameSetting S(string label, string section, string key, string want, string names, params string[] accept)
        {
            return new GameSetting(label, section, key, want, names, accept);
        }

        // ------------------------------------------------------------------ Fortnite y Valorant (ya estaban)

        private static GameDef Fortnite()
        {
            GameDef d = new GameDef();
            d.Key = "fortnite";
            d.Name = "Fortnite";
            d.Exes = new[] { Games.FortniteExe };
            d.FindExe = lib => GameLocator.FortniteExe();
            d.FindRoot = lib => GameLocator.FortniteDir();
            d.FindConfig = lib => GameLocator.FortniteIni();
            // Epic retiró la opción de DirectX 11 del juego en la versión 40.10; el modo Rendimiento también corre sobre DirectX 12.
            d.FsoWhyNot = OnlyDx12("Fortnite", " (Epic retiró DirectX 11 en la versión 40.10)");
            d.PriorityRisk = Risk.Moderado;
            d.PriorityNote = "Easy Anti-Cheat no lo bloquea, pero tampoco hay ganancia demostrada.";
            d.Untested = false;
            d.MenuGuide = new[]
            {
                "Modo de renderizado: Rendimiento, si buscas el máximo de FPS (se ve más simple).",
                "Límite de fotogramas: el de tu monitor, o ilimitado si la gráfica va sobrada.",
                "NVIDIA Reflex: Activado + Boost. Con una Radeon, Anti-Lag 2 si el juego lo ofrece.",
                "Sombras, efectos y posprocesado: en bajo. Distancia de visión: media o más, para ver antes a los rivales."
            };
            return d;
        }

        private static GameDef Valorant()
        {
            GameDef d = new GameDef();
            d.Key = "valorant";
            d.Name = "Valorant";
            d.Exes = new[] { Games.ValorantExe };
            d.FindExe = lib => GameLocator.ValorantExe();
            d.FindRoot = lib => GameLocator.ValorantDir();
            d.FindIcon = lib => GameLocator.ValorantIcon();
            // Valorant usa DirectX 11. El soporte de Riot indica marcar la casilla en VALORANT.exe (el programa que arranca el
            // juego) cuando hay problemas al cambiar de ventana: se marca ahí y en el programa que lo dibuja.
            d.FsoAlso = new[] { "VALORANT.exe" };
            d.FsoLauncher = lib => GameLocator.RiotClientExe();
            d.FsoNote = "Es la casilla que el soporte de Riot indica marcar en VALORANT.exe cuando el juego da problemas al cambiar de ventana: " +
                "TweakLedger la marca ahí y en el programa que dibuja el juego. Si Riot Client ya la tiene marcada (se ve en la tabla de abajo), " +
                "puede que Valorant ya la herede y no notes diferencia.";
            d.UninstallNote = "Riot pide cerrar antes Riot Client, también el de la bandeja del sistema. Riot Vanguard no se quita con el juego: " +
                "se desinstala aparte en Configuración de Windows > Aplicaciones.";
            d.PriorityRisk = Risk.Avanzado;
            d.PriorityNote = "Riot no documenta nada al respecto y hay reportes de conflictos entre gestores de prioridad y Vanguard: si Valorant da error VAN, revierte esto primero.";
            d.ConfigWhyNot = "Valorant guarda sus ajustes en tu cuenta de Riot y los vuelve a bajar al iniciar sesión, así que editar el archivo local no sirve.";
            d.MenuGuide = new[]
            {
                "General: modo de pantalla en Pantalla completa y «Limitar FPS siempre» desactivado.",
                "NVIDIA Reflex Low Latency: Activado + Boost.",
                "Calidad gráfica: renderizado multihilo activado; materiales, texturas, detalle e interfaz en bajo.",
                "Viñeta, VSync, mejora de claridad, bloom, distorsión y sombras proyectadas: desactivados."
            };
            return d;
        }

        // ------------------------------------------------------------------ juegos añadidos en la 3.2

        private static GameDef Cs2()
        {
            GameDef d = new GameDef();
            d.Key = "cs2";
            d.Name = "Counter-Strike 2";
            d.Exes = new[] { "cs2.exe" };
            d.SteamApp = 730;
            d.ExeInInstall = new[] { @"game\bin\win64\cs2.exe" };
            d.Format = ConfigFormat.KeyValues;
            d.FindConfig = lib => lib.SteamUserFile(730, @"local\cfg\cs2_video.txt");
            // Solo las tres opciones en las que coinciden todos los profesionales consultados y cuyo valor documenta el propio
            // juego. V-Sync y Reflex quedan fuera a propósito: Valve recomienda V-Sync + G-SYNC + Reflex en monitores G-SYNC y
            // los profesionales no coinciden en Reflex. El modo de pantalla usa tres claves cuya combinación no está confirmada.
            d.Settings = new[]
            {
                S("FidelityFX Super Resolution", null, "setting.videocfg_fsr_detail", "0", "0=Desactivado;1=Ultracalidad;2=Calidad;3=Equilibrado;4=Rendimiento"),
                S("Sombras dinámicas", null, "setting.videocfg_dynamic_shadows", "1", "0=Solo el sol;1=Todas"),
                S("Alto rango dinámico", null, "setting.videocfg_hdr_detail", "-1", "-1=Calidad;3=Rendimiento")
            };
            d.ConfigNote = "Si abres el juego con la opción de lanzamiento -autoconfig, CS2 restablece sus ajustes de vídeo en cada arranque.";
            // CS2 usa DirectX 11 salvo que se abra con -vulkan.
            d.FsoNote = "Si abres CS2 con la opción de lanzamiento -vulkan, no se sabe que la casilla tenga efecto.";
            d.MenuGuide = new[]
            {
                "Modo de pantalla: Pantalla completa. «Mejorar contraste de jugadores»: activado.",
                "V-Sync: desactivado. Solo si usas G-SYNC, Valve recomienda V-Sync, G-SYNC y NVIDIA Reflex a la vez.",
                "Sombras dinámicas: Todas. Alto rango dinámico: Calidad. FidelityFX Super Resolution: desactivado.",
                "Detalle de sombreado y detalle de partículas: Bajo.",
                "Antialiasing, calidad de sombras, texturas, NVIDIA Reflex y límite de FPS: a tu gusto; ni los profesionales coinciden."
            };
            d.PriorityNote = NeutralPriorityNote;
            return d;
        }

        private static GameDef Apex()
        {
            GameDef d = new GameDef();
            d.Key = "apex";
            d.Name = "Apex Legends";
            d.Exes = new[] { "r5apex_dx12.exe", "r5apex.exe" };
            d.SteamApp = 1172470;
            d.ExeInInstall = new[] { "r5apex_dx12.exe", "r5apex.exe" };
            d.FindInstall = lib => RegDir("HKLM", @"SOFTWARE\Respawn\Apex", "Install Dir");
            d.Format = ConfigFormat.KeyValues;
            d.FindConfig = lib => lib.SavedGames.Length == 0 ? null : Path.Combine(lib.SavedGames, @"Respawn\Apex\local\videoconfig.txt");
            // Interruptores en los que coinciden la propia ayuda de EA, las guías y los profesionales consultados, y solo el valor
            // "desactivado" (0), que es el único cuyo significado coincide en varias fuentes. El modo de pantalla (dos claves),
            // las sombras solares y los niveles de detalle van a la guía: sus números no están confirmados.
            d.Settings = new[]
            {
                S("Sincronización vertical", null, "setting.mat_vsync_mode", "0", "0=Desactivada"),
                S("Resolución adaptable", null, "setting.dvs_enable", "0", "0=Desactivada"),
                S("Antialiasing", null, "setting.mat_antialias_mode", "0", "0=Ninguno;12=TSAA"),
                S("Oclusión ambiental", null, "setting.ssao_quality", "0", "0=Desactivada"),
                S("Iluminación volumétrica", null, "setting.volumetric_lighting", "0", "0=Desactivada;1=Activada"),
                S("Sombras puntuales dinámicas", null, "setting.shadow_maxdynamic", "0", "0=Desactivadas")
            };
            d.ConfigNote = "EA no documenta este archivo: después de aplicar, abre el juego y comprueba en su menú de vídeo que las opciones quedaron así.";
            // Respawn retiró DirectX 11 en un parche de marzo de 2025.
            d.FsoWhyNot = OnlyDx12("Apex Legends", " desde marzo de 2025");
            d.MenuGuide = new[]
            {
                "Modo de pantalla: Pantalla completa. V-Sync: desactivado. Objetivo de FPS de resolución adaptable: 0.",
                "NVIDIA Reflex: activado, si tu gráfica es NVIDIA. Antialiasing: ninguno.",
                "Oclusión ambiental, iluminación volumétrica y sombras puntuales dinámicas: desactivadas.",
                "Cobertura y detalle de sombras solares, detalle de efectos y ragdolls: Bajo. Marcas de impacto: bajo o desactivadas.",
                "Presupuesto de texturas según la memoria de tu gráfica. Detalle de modelos y campo de visión: a tu gusto."
            };
            d.PriorityNote = "Apex usa el anti-cheat EA Javelin, que trabaja a nivel de kernel, y EA no documenta nada sobre la prioridad: si el juego da un error de anti-cheat al arrancar, revierte esto primero.";
            return d;
        }

        /// <summary>
        /// Overwatch. Documentos\Overwatch\Settings\Settings_v0.ini, con líneas Clave = "valor" bajo [Render.13]. El archivo solo
        /// trae las opciones que el jugador cambió alguna vez; las demás están en su valor por defecto y no figuran.
        /// </summary>
        private static GameDef Overwatch()
        {
            GameDef d = new GameDef();
            d.Key = "overwatch";
            d.Name = "Overwatch";
            d.Exes = new[] { "Overwatch.exe" };
            d.SteamApp = 2357570;
            d.ExeInInstall = new[] { @"_retail_\Overwatch.exe", "Overwatch.exe" };
            d.FindInstall = lib => RegDir("HKLM", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Overwatch", "InstallLocation");
            d.Format = ConfigFormat.Ini;
            d.FindConfig = lib => lib.Documents.Length == 0 ? null : Path.Combine(lib.Documents, @"Overwatch\Settings\Settings_v0.ini");
            // Sección exacta y no "Render.*": si Blizzard cambia el número, el significado de las claves puede haber cambiado
            // y lo prudente es no encontrar nada.
            const string R = "Render.13";
            d.Settings = new[]
            {
                S("Sincronización vertical", R, "VerticalSyncEnabled", "0", OffOnF),
                S("Triple búfer", R, "TripleBufferingEnabled", "0", OffOnM),
                S("Reducir búfer", R, "CpuForceSyncEnabled", "1", OffOnM),
                S("Escala de renderizado dinámica", R, "DynamicRenderScale", "0", OffOnF),
                S("Reflejos locales", R, "LocalReflections", "0", "0=Desactivados;1=Activados")
            };
            d.ConfigNote = "Overwatch solo guarda en su archivo las opciones que has cambiado alguna vez: las que falten siguen en su valor por defecto y hay que ponerlas desde el menú del juego.";
            // DirectX 11 por defecto; DirectX 12 es una opción aparte del menú de vídeo.
            d.FsoNote = "Si en las opciones de vídeo de Overwatch elegiste DirectX 12, la casilla no cambia nada.";
            d.UninstallNames = new[] { "Overwatch 2" };
            d.MenuGuide = new[]
            {
                "Vídeo: sincronización vertical y triple búfer desactivados; «Reducir búfer» activado.",
                "NVIDIA Reflex: Activado + Potenciar, si tu gráfica es NVIDIA.",
                "Escala de renderizado al 100 %, con la escala dinámica desactivada. Campo de visión: 103.",
                "Reflejos locales y reflejos dinámicos: desactivados.",
                "Límite de FPS: personalizado, según tu monitor. El resto de detalles va a gustos: ni los profesionales coinciden."
            };
            d.PriorityNote = NeutralPriorityNote;
            return d;
        }

        /// <summary>
        /// Rainbow Six Siege. Documentos\My Games\Rainbow Six - Siege\(cuenta de Ubisoft)\GameSettings.ini. Las claves de pantalla
        /// las documenta el propio archivo en sus comentarios. Las de [CUSTOM_QUALITY] solo rigen con la calidad "Custom".
        /// Desde 2025 el juego tiene un único ejecutable (DirectX 12); los de DirectX 11 y Vulkan se retiraron.
        /// </summary>
        private static GameDef Siege()
        {
            GameDef d = new GameDef();
            d.Key = "siege";
            d.Name = "Rainbow Six Siege";
            d.Exes = new[] { "RainbowSix.exe" };
            d.SteamApp = 359550;
            d.ExeInInstall = new[] { "RainbowSix.exe" };
            d.FindInstall = lib => RegDir("HKLM", @"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs\635", "InstallDir");
            d.Format = ConfigFormat.Ini;
            d.FindConfig = lib => lib.Documents.Length == 0 ? null
                : GameLibrary.NewestInSubfolders(Path.Combine(lib.Documents, @"My Games\Rainbow Six - Siege"), "GameSettings.ini");
            const string Q = "CUSTOM_QUALITY";
            d.Settings = new[]
            {
                S("Modo de pantalla", "DISPLAY_SETTINGS", "WindowMode", "0", "0=Pantalla completa;1=Ventana;2=Sin bordes"),
                S("Sincronización vertical", "DISPLAY_SETTINGS", "VSync", "0", "0=Desactivada;1=1 fotograma;2=2 fotogramas"),
                S("NVIDIA Reflex", "DISPLAY", "NVReflex", "2", Reflex, "1").Nvidia(),
                S("Oclusión ambiental", Q, "AO", "0", "0=Desactivada").OnlyIf("QUALITY", "OverallQualityLevelName", "Custom"),
                S("Efectos de lente", Q, "LensEffects", "0", "0=Desactivados").OnlyIf("QUALITY", "OverallQualityLevelName", "Custom"),
                S("Profundidad de campo al apuntar", Q, "DOF", "0", "0=Desactivada").OnlyIf("QUALITY", "OverallQualityLevelName", "Custom"),
                S("Escalado adaptativo de renderizado", Q, "AdaptiveRenderScalingTargetFPS", "0", "0=Desactivado").OnlyIf("QUALITY", "OverallQualityLevelName", "Custom")
            };
            d.ConfigNote = "Las opciones de calidad solo se tocan si en el juego tienes la calidad general en «Personalizada»: con un preajuste, el juego las ignora.";
            d.FsoWhyNot = OnlyDx12("Rainbow Six Siege", "");
            d.UninstallNames = new[] { "Tom Clancy's Rainbow Six Siege", "Tom Clancy's Rainbow Six Siege X" };
            d.MenuGuide = new[]
            {
                "Pantalla: modo Pantalla completa, VSync desactivado y la frecuencia de actualización más alta de tu monitor.",
                "NVIDIA Reflex Low Latency: Activado + Boost, si tu gráfica es NVIDIA.",
                "Calidad de sombras: Media (en Baja desaparecen las sombras de los jugadores). Sombreado, reflejos y efectos visuales: Bajo.",
                "Oclusión ambiental, efectos de lente y profundidad de campo al apuntar: desactivados.",
                "Campo de visión, relación de aspecto y escala de renderizado: a tu gusto; ni los profesionales coinciden."
            };
            d.PriorityNote = NeutralPriorityNote;
            return d;
        }

        /// <summary>
        /// Rust. (carpeta del juego)\cfg\client.cfg, una orden por línea: nombre "valor". Facepunch renombra y retira órdenes
        /// a menudo (2025-2026), y limita los valores que daban ventaja: solo se escriben valores dentro del rango del menú.
        /// RustClient.exe es el juego; Rust.exe, el arranque con Easy Anti-Cheat.
        /// </summary>
        private static GameDef Rust()
        {
            GameDef d = new GameDef();
            d.Key = "rust";
            d.Name = "Rust";
            d.Exes = new[] { "RustClient.exe", "Rust.exe" };
            d.SteamApp = 252490;
            d.ExeInInstall = new[] { "RustClient.exe" };
            d.Format = ConfigFormat.Convars;
            d.FindConfig = lib =>
            {
                string dir = lib.SteamAppDir(252490);
                return dir == null ? null : Path.Combine(dir, @"cfg\client.cfg");
            };
            const string M = "False=Desactivado;True=Activado", F = "False=Desactivada;True=Activada";
            d.Settings = new[]
            {
                S("Sincronización vertical", null, "graphics.vsync", "0", OffOnF),
                S("Desenfoque de movimiento", null, "effects.motionblur", "False", M),
                S("Profundidad de campo", null, "graphics.dof", "False", F),
                S("Bloom", null, "effects.bloom", "False", M),
                S("Suciedad de lente", null, "effects.lensdirt", "False", F),
                S("Viñeteado", null, "effects.vignet", "False", M),
                S("Rayos de sol", null, "effects.shafts", "False", "False=Desactivados;True=Activados"),
                S("Oclusión ambiental", null, "effects.ao", "False", F),
                S("NVIDIA Reflex", null, "graphics.reflexmode", "2", Reflex, "1").Nvidia()
            };
            d.ConfigNote = "Facepunch renombra a menudo estas opciones: la que ya no esté en el archivo se deja sin tocar.";
            // La casilla va solo en el juego, no en Rust.exe (el arranque con Easy Anti-Cheat).
            d.RenderExes = new[] { "RustClient.exe" };
            d.FsoNote = "En Rust no está comprobado: solo puede notarse con el modo de pantalla exclusivo del juego.";
            d.MenuGuide = new[]
            {
                "Screen: «VSync» desactivado. «NVIDIA Reflex Mode» en On + Boost, si tu gráfica es NVIDIA.",
                "Image Effects: desenfoque de movimiento, profundidad de campo, bloom, suciedad de lente, viñeteado, rayos de sol y oclusión ambiental, desactivados.",
                "Graphics Quality: hierba, decoración, terreno y partículas al mínimo; calidad y reflejos del agua en 0; «Max Shadow Lights» en 1.",
                "«Parallax Mapping» desactivado, «Anisotropic Filtering» en 1, «Render Scale» en 1 y «Shadow Quality» en Low.",
                "«Tree Quality» y «Object Quality»: en torno a 100. Campo de visión: 90 es lo más habitual."
            };
            d.PriorityNote = NeutralPriorityNote;
            return d;
        }

        /// <summary>
        /// Marvel Rivals. NetEase incluye "modificar archivos .ini de gráficos" en su lista oficial de software y cambios
        /// prohibidos (26 feb 2025, vigente) y en 2026 el juego detecta configuraciones alteradas: TweakLedger no escribe su
        /// GameUserSettings.ini. El archivo solo se busca para saber que el juego se usa en este equipo.
        /// </summary>
        private static GameDef Rivals()
        {
            GameDef d = new GameDef();
            d.Key = "rivals";
            d.Name = "Marvel Rivals";
            d.Exes = new[] { "Marvel-Win64-Shipping.exe" };
            d.SteamApp = 2767030;
            d.ExeInInstall = new[] { @"MarvelGame\Marvel\Binaries\Win64\Marvel-Win64-Shipping.exe" };
            d.FindInstall = lib => lib.EpicDir("MarvelRivals");
            d.Format = ConfigFormat.Ini;
            d.FindConfig = lib => lib.LocalAppData.Length == 0 ? null : Path.Combine(lib.LocalAppData, @"Marvel\Saved\Config\Windows\GameUserSettings.ini");
            d.ConfigWhyNot = "NetEase prohíbe modificar los archivos .ini de gráficos de Marvel Rivals (figura en su lista oficial de software prohibido) y el juego detecta las configuraciones alteradas, así que TweakLedger no toca ese archivo.";
            d.FsoWhyNot = OnlyDx12("Marvel Rivals", "");
            d.MenuGuide = new[]
            {
                "Pantalla: V-Sync desactivado y generación de fotogramas desactivada.",
                "Modo de baja latencia: Activado + Boost con una NVIDIA; con una Radeon, AMD Anti-Lag 2 activado.",
                "Limitar FPS: activado, a la frecuencia de tu monitor o un poco por debajo.",
                "Iluminación global: SSGI en calidad baja (nunca Lumen). Detalle de modelos, posprocesado, efectos y follaje: bajo.",
                "Detalle de sombras: medio, para seguir viendo las sombras de los rivales."
            };
            d.PriorityNote = NeutralPriorityNote;
            return d;
        }
    }
}
