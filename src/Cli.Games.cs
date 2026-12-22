using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger
{
    /// <summary>Perfiles por juego en línea de comandos: informe de solo lectura (--games-report) y su parte de la autoprueba.</summary>
    internal static partial class Cli
    {
        /// <summary>
        /// Informe de solo lectura: qué juegos conocidos hay en el equipo, dónde guardan sus ajustes, qué cambiaría cada perfil
        /// y qué perfil tiene el driver de NVIDIA para cada uno. Es lo que se pide adjuntar al avisar de un juego mal detectado.
        /// </summary>
        public static int GamesReport(string outFile)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                CatalogEnv env = CatalogEnv.Detect();
                List<Tweak> tweaks = Catalog.Build(env);
                GameProfiles.Invalidate();
                sb.AppendLine(Lang.Say("TweakLedger {0} · juegos detectados (solo lectura) · {1}", AppInfo.Version, Fmt.Now()));
                sb.AppendLine();
                sb.AppendLine(Fmt.Row("Bibliotecas de Steam:", env.Library.SteamLibraries().Count == 0 ? "ninguna" : string.Join(" | ", env.Library.SteamLibraries().ToArray()), 22));
                sb.AppendLine(Fmt.Row("Juegos de Epic:", env.Library.EpicDirs.Count == 0 ? "ninguno" : string.Join(" | ", env.Library.EpicDirs.ToArray()), 22));
                sb.AppendLine(Fmt.Row("Documentos:", env.Library.Documents, 22));
                sb.AppendLine(Fmt.Row("Partidas guardadas:", env.Library.SavedGames, 22));
                sb.AppendLine();
                foreach (GameInfo g in env.Games)
                {
                    GameDef d = g.Def;
                    sb.AppendLine("== " + d.Name + " ==  " + Lang.T(g.Installed ? "instalado" : "no encontrado"));
                    sb.AppendLine("  " + Fmt.Row("Procesos:", string.Join(", ", d.Exes), 20));
                    if (g.Installed)
                    {
                        sb.AppendLine("  " + Fmt.Row("Carpeta:", g.InstallDir ?? "no localizada (se reconoce por su archivo de ajustes)", 20));
                        sb.AppendLine("  " + Fmt.Row("Ejecutables:", g.ExePaths.Count == 0 ? "no localizados" : string.Join(" | ", g.ExePaths.ToArray()), 20));
                        GameArtFile art = GameArt.Find(g, env.Library);
                        sb.AppendLine("  " + Fmt.Row("Imagen:", art.Kind == ArtKind.None ? "ninguna (su tarjeta muestra el símbolo de Juegos)"
                            : Lang.F(art.Kind == ArtKind.Poster ? "carátula · {0}" : "icono · {0}", art.Path), 20));
                        sb.AppendLine("  " + Fmt.Row("Para desinstalar:", UninstallText(g, env.Library), 20));
                    }
                    if (d.FindConfig != null) sb.AppendLine("  " + Fmt.Row("Archivo de ajustes:", g.ConfigFile ?? "no encontrado", 20));
                    if (d.Settings.Length == 0 && !string.IsNullOrEmpty(d.ConfigWhyNot)) sb.AppendLine("  " + Lang.Say("TweakLedger no edita su archivo: {0}", d.ConfigWhyNot));
                    foreach (Tweak t in tweaks)
                    {
                        if (t.Game != d.Key) continue;
                        TweakState st = t.SafeCheck();
                        sb.AppendLine("  [" + Fmt.Fill(Lang.T(Tweak.StateText(st)), 11) + "] " + Lang.T(t.Name) + " (" + t.Id + ")" + Why(t, st));
                        if (st == TweakState.NotAvailable || t.Preview == null) continue;
                        List<string[]> rows = null;
                        try { rows = t.Preview(); } catch (Exception ex) { sb.AppendLine("      " + Lang.Say("(no se pudo leer: {0})", ex.Message)); }
                        if (rows == null) continue;
                        foreach (string[] r in rows)
                            sb.AppendLine("      " + Fmt.Fill(Lang.T(r[0]), 28) + " " + Lang.T(r[1]) + (r[2] == null ? "  " + Lang.T("(ya está así)") : "  ->  " + Lang.T(r[2])));
                    }
                    if (d.MenuGuide.Length > 0)
                    {
                        sb.AppendLine("  " + Lang.T("En el menú del juego:"));
                        foreach (string line in d.MenuGuide) sb.AppendLine("      - " + Lang.T(line));
                    }
                    sb.AppendLine();
                }
                Emit(outFile, sb.ToString());
                return 0;
            }
            catch (Exception ex)
            {
                Logger.Error("Informe de juegos: {0}", ex.ToString());
                return 1;
            }
        }

        /// <summary>Cómo se desinstalaría un juego desde su tarjeta, en una línea. Solo lo consulta: no abre nada.</summary>
        private static string UninstallText(GameInfo g, GameLibrary lib)
        {
            try
            {
                UninstallPlan p = GameUninstall.Plan(g, lib);
                if (p.Direct) return Lang.F("{0} · {1}", p.Via, p.File + (p.Args.Length > 0 ? " " + p.Args : ""));
                return p.OpenTarget == null ? Lang.F("{0}: no hay desinstalador que abrir, se explican los pasos", p.Via)
                                            : Lang.F("{0}: no hay desinstalador que abrir, se explican los pasos y se ofrece abrir {1}", p.Via, p.OpenTarget);
            }
            catch (Exception ex) { return Lang.F("no se pudo consultar ({0})", ex.Message); }
        }

        // ------------------------------------------------------------------ autoprueba

        private static void WriteText(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }

        private static void TestGames(TestLog T)
        {
            // 1. Las definiciones son coherentes: cada opción tiene nombre para el valor que escribe y ningún juego repite clave ni proceso.
            HashSet<string> keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase), exes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> bad = new List<string>();
            foreach (GameDef d in GameProfiles.Defs)
            {
                if (string.IsNullOrEmpty(d.Key) || string.IsNullOrEmpty(d.Name) || d.Exes.Length == 0 || !keys.Add(d.Key)) bad.Add(d.Key ?? "(sin clave)");
                foreach (string exe in d.Exes) if (!exes.Add(exe)) bad.Add(d.Key + ": " + exe + " repetido");
                if (d.Settings.Length > 0 && d.FindConfig == null) bad.Add(d.Key + ": opciones sin archivo");
                if (d.Settings.Length == 0 && d.MenuGuide.Length == 0) bad.Add(d.Key + ": sin opciones ni guía de menú");
                foreach (GameSetting s in d.Settings)
                {
                    if (string.IsNullOrEmpty(s.Label) || string.IsNullOrEmpty(s.Key) || string.IsNullOrEmpty(s.Want)) bad.Add(d.Key + ": opción incompleta");
                    else if (s.NameOf(s.Want) == s.Want && s.Names.Length > 0) bad.Add(d.Key + ": " + s.Key + " no nombra el valor " + s.Want);
                    if (d.Format != ConfigFormat.Ini && s.Section != null) bad.Add(d.Key + ": " + s.Key + " con sección en un formato sin secciones");
                }
            }
            T.Check("Definiciones de juegos coherentes (" + GameProfiles.Defs.Count + " juegos)", bad.Count == 0, string.Join("; ", bad.ToArray()));
            T.Check("Procesos de juego conocidos", GameProfiles.DefOfExe("CS2.EXE") != null && GameProfiles.DefOfExe("notepad.exe") == null, null);

            // Opciones condicionadas: solo rigen con su condición (calidad «personalizada») o con gráfica NVIDIA; si no, no se tocan.
            ConfigDoc custom = ConfigDoc.Parse(Encoding.UTF8.GetBytes("[QUALITY]\r\nOverallQualityLevelName=Custom\r\nAO=2\r\n[DISPLAY]\r\nReflex=1\r\n"), ConfigFormat.Ini);
            ConfigDoc preset = ConfigDoc.Parse(Encoding.UTF8.GetBytes("[QUALITY]\r\nOverallQualityLevelName=High\r\nAO=2\r\n"), ConfigFormat.Ini);
            GameSetting ao = new GameSetting("Oclusión ambiental", "QUALITY", "AO", "0", "0=Desactivada").OnlyIf("QUALITY", "OverallQualityLevelName", "Custom");
            GameSetting reflex = new GameSetting("NVIDIA Reflex", "DISPLAY", "Reflex", "2", "2=Activado + Boost").Nvidia();
            T.Check("Opción condicionada: rige cuando se cumple su condición", ao.Applies(custom, false), null);
            T.Check("Opción condicionada: no se toca con un preajuste de calidad", !ao.Applies(preset, false), null);
            T.Check("Opción de NVIDIA: solo con gráfica NVIDIA", reflex.Applies(custom, true) && !reflex.Applies(custom, false), null);
            T.Check("Opción que el archivo no trae: no se añade", !reflex.Applies(preset, true), null);

            // Motivos de un fallo: lo que TweakLedger se niega a tocar se dice como es, y el nombre del ajuste (que viaja en el
            // texto) no se confunde con el motivo.
            T.Check("Motivo: juego abierto, al aplicar y al revertir",
                UI.Copy.Reason("Juego de prueba: ajustes competitivos: Juego de prueba está abierto: ciérralo y vuelve a aplicar.").StartsWith("El juego estaba abierto", StringComparison.Ordinal) &&
                UI.Copy.Reason("game-prueba-config: cierra Juego de prueba y vuelve a revertir (el juego vuelve a escribir sus ajustes al salir)").StartsWith("El juego estaba abierto", StringComparison.Ordinal) &&
                UI.Copy.Reason("fortnite-ini: cierra Fortnite y vuelve a revertir (el juego sobrescribe su configuración al salir)").StartsWith("El juego estaba abierto", StringComparison.Ordinal), null);
            T.Check("Motivo: un fallo cualquiera de un ajuste de Fortnite no se cuenta como «estaba abierto»",
                !UI.Copy.Reason("game-fortnite-nvidia: NVIDIA, Modo de energía de FortniteClient-Win64-Shipping.exe: el driver devolvió un error").Contains("abierto") &&
                !UI.Copy.Reason("Fortnite: perfil de NVIDIA: NVIDIA, perfil 'Fortnite': el driver devolvió un error").Contains("abierto"), null);
            T.Check("Motivo: sin archivo de ajustes, sin copia de seguridad y sin perfil de NVIDIA",
                UI.Copy.Reason("Juego: ajustes competitivos: no se encontró el archivo de ajustes de Juego.").StartsWith("No se encontró el archivo de ajustes", StringComparison.Ordinal) &&
                UI.Copy.Reason("Juego: ajustes competitivos: Error inesperado: no se pudo guardar la copia de seguridad del archivo (disco lleno), así que no se cambió nada.").StartsWith("No se pudo guardar la copia de seguridad", StringComparison.Ordinal) &&
                UI.Copy.Reason("Juego: perfil de NVIDIA: el driver de NVIDIA no tiene un perfil para Juego.").StartsWith("El driver de NVIDIA no trae un perfil", StringComparison.Ordinal), null);
            T.Check("Motivo: archivo en uso (también con el texto de Windows en español), permisos y causa desconocida",
                UI.Copy.Reason("El proceso no tiene acceso al archivo porque está siendo utilizado por otro proceso.").StartsWith("El archivo está en uso", StringComparison.Ordinal) &&
                UI.Copy.Reason("Acceso denegado a la ruta de acceso.").StartsWith("Hacen falta permisos", StringComparison.Ordinal) &&
                UI.Copy.Reason("algo que nadie esperaba").Contains("registro") && UI.Copy.Reason(null).Contains("registro"), null);

            const string id = "selftest-game";
            string root = Path.Combine(Path.GetTempPath(), "tweakledger-selftest-games-" + Guid.NewGuid().ToString("N"));
            string one = new string(Path.DirectorySeparatorChar, 1), two = new string(Path.DirectorySeparatorChar, 2);
            try
            {
                Backup.Forget(id);
                // 2. Biblioteca de Steam inventada: dos bibliotecas, un juego en la segunda y dos cuentas con ajustes.
                string steam = Path.Combine(root, "Steam"), lib2 = Path.Combine(root, "Otra biblioteca");
                WriteText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"),
                    "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"" + steam.Replace(one, two) + "\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"" + lib2.Replace(one, two) + "\"\n\t}\n}\n");
                WriteText(Path.Combine(lib2, "steamapps", "appmanifest_999.acf"), "\"AppState\"\n{\n\t\"appid\"\t\t\"999\"\n\t\"installdir\"\t\t\"Juego de prueba\"\n}\n");
                string install = Path.Combine(lib2, "steamapps", "common", "Juego de prueba");
                WriteText(Path.Combine(install, "bin", "tweakledger-selftest-game.exe"), "");
                WriteText(Path.Combine(install, "bin", "tweakledger-selftest-game_dx12.exe"), "");
                string video = "\"video.cfg\"\r\n{\r\n\t\"setting.vsync\"\t\t\"1\"\r\n\t\"setting.shadows\"\t\t\"3\"\r\n\t\"setting.fullscreen\"\t\t\"1\"\r\n\t\"setting.sensitivity\"\t\t\"2.5\"\r\n}\r\n";
                string oldCfg = Path.Combine(steam, "userdata", "111", "999", "local", "cfg", "video.txt");
                string newCfg = Path.Combine(steam, "userdata", "222", "999", "local", "cfg", "video.txt");
                WriteText(oldCfg, video);
                WriteText(newCfg, video);
                File.SetLastWriteTimeUtc(oldCfg, DateTime.UtcNow.AddDays(-30));

                GameLibrary lib = new GameLibrary();
                lib.SteamRoots.Add(steam);
                T.Check("Steam: bibliotecas leídas de libraryfolders.vdf", lib.SteamLibraries().Count == 2, "bibliotecas=" + lib.SteamLibraries().Count);
                T.Check("Steam: carpeta del juego por su manifiesto", string.Equals(lib.SteamAppDir(999), install, StringComparison.OrdinalIgnoreCase), lib.SteamAppDir(999));
                T.Check("Steam: juego no instalado", lib.SteamAppDir(998) == null, null);
                T.Check("Steam: ajustes de la cuenta usada más recientemente", string.Equals(lib.SteamUserFile(999, Path.Combine("local", "cfg", "video.txt")), newCfg, StringComparison.OrdinalIgnoreCase), null);

                // 3. Un juego inventado con su perfil: se aplica y se revierte sobre el archivo temporal.
                GameDef d = new GameDef();
                d.Key = "selftest";
                d.Name = "Juego de prueba";
                d.Exes = new[] { "tweakledger-selftest-game.exe", "tweakledger-selftest-game_dx12.exe" };
                d.SteamApp = 999;
                d.ExeInInstall = new[] { Path.Combine("bin", "tweakledger-selftest-game.exe") };
                d.Format = ConfigFormat.KeyValues;
                d.FindConfig = l => l.SteamUserFile(999, Path.Combine("local", "cfg", "video.txt"));
                d.Settings = new[]
                {
                    new GameSetting("Sincronización vertical", null, "setting.vsync", "0", "0=Desactivada;1=Activada"),
                    new GameSetting("Sombras", null, "setting.shadows", "0", "0=Bajas;1=Medias;2=Altas;3=Muy altas", "1"),
                    new GameSetting("Pantalla completa", null, "setting.fullscreen", "1", "0=Ventana;1=Pantalla completa"),
                    new GameSetting("Opción que este archivo no tiene", null, "setting.missing", "0", "0=No;1=Sí")
                };
                GameInfo g = GameProfiles.Locate(d, lib);
                T.Check("Juego detectado con sus dos ejecutables", g.Installed && g.ExePaths.Count == 2 && g.ConfigFile != null, "exes=" + g.ExePaths.Count);
                Tweak t = GameProfiles.ConfigTweak(g, lib, id, false);
                T.Check("Perfil disponible y parcial (una opción ya estaba bien)", t.SafeCheck() == TweakState.Partial, t.SafeCheck() + " " + t.UnavailableReason());
                List<string[]> pv = t.Preview();
                T.Check("Vista previa con nombres del menú", pv.Count == 3 && pv[0][1] == "Activada" && pv[0][2] == "Desactivada" && pv[1][1] == "Muy altas" && pv[2][2] == null,
                    pv.Count > 0 ? pv[0][1] + " -> " + pv[0][2] : "sin filas");

                RunResult ar = TweakRunner.Apply(t);
                string applied = File.ReadAllText(newCfg);
                T.Check("Aplicar perfil sin errores", ar.Ok, string.Join("; ", ar.Messages.ToArray()));
                T.Check("Solo cambian las dos opciones previstas",
                    applied == video.Replace("\"setting.vsync\"\t\t\"1\"", "\"setting.vsync\"\t\t\"0\"").Replace("\"setting.shadows\"\t\t\"3\"", "\"setting.shadows\"\t\t\"0\""), null);
                T.Check("No se añade la opción que faltaba", applied.IndexOf("setting.missing", StringComparison.Ordinal) < 0, null);
                T.Check("La otra cuenta no se toca", File.ReadAllText(oldCfg) == video, null);
                T.Check("Dos valores anteriores en el diario", Backup.EntriesFor(id).Count == 2, "entradas=" + Backup.EntriesFor(id).Count);
                T.Check("Perfil activo", t.SafeCheck() == TweakState.Applied, t.SafeCheck().ToString());

                // El usuario cambia otra cosa dentro del juego después de aplicar: al revertir no se debe perder.
                File.WriteAllText(newCfg, applied.Replace("\"2.5\"", "\"1.8\""), new UTF8Encoding(false));
                RunResult rr = Restorer.Revert(id, null);
                T.Check("Revertir perfil sin errores", rr.Ok, string.Join("; ", rr.Messages.ToArray()));
                T.Check("Cada opción vuelve a su valor y lo demás se conserva", File.ReadAllText(newCfg) == video.Replace("\"2.5\"", "\"1.8\""), null);
                T.Check("Diario limpio tras revertir", !Backup.HasEntries(id) && !Backup.WasApplied(id), null);

                // Un valor aceptado como bueno no se toca.
                File.WriteAllText(newCfg, video.Replace("\"setting.shadows\"\t\t\"3\"", "\"setting.shadows\"\t\t\"1\""), new UTF8Encoding(false));
                TweakRunner.Apply(t);
                T.Check("Un valor aceptable se deja como está", File.ReadAllText(newCfg).Contains("\"setting.shadows\"\t\t\"1\"") && Backup.EntriesFor(id).Count == 1, "entradas=" + Backup.EntriesFor(id).Count);

                // El usuario marca el archivo como solo lectura después de aplicar: revertir lo dice y la entrada sigue en el diario.
                string accepted = video.Replace("\"setting.shadows\"\t\t\"3\"", "\"setting.shadows\"\t\t\"1\"");
                File.SetAttributes(newCfg, FileAttributes.ReadOnly);
                RunResult rl = Restorer.Revert(id, null);
                File.SetAttributes(newCfg, FileAttributes.Normal);
                string rlText = string.Join(" ", rl.Messages.ToArray());
                T.Check("Revertir con el archivo de solo lectura: se avisa y la entrada sigue en el diario",
                    !rl.Ok && Backup.EntriesFor(id).Count == 1 && UI.Copy.Reason(rlText).Contains("solo lectura"), rlText);
                RunResult rl2 = Restorer.Revert(id, null);
                T.Check("Revertir al quitar la marca: vuelve el valor y el diario queda limpio",
                    rl2.Ok && !Backup.HasEntries(id) && File.ReadAllText(newCfg) == accepted, string.Join("; ", rl2.Messages.ToArray()));

                // Archivo de solo lectura: no se cambia nada y no queda nada en el diario.
                File.SetAttributes(newCfg, FileAttributes.ReadOnly);
                RunResult ro = TweakRunner.Apply(t);
                File.SetAttributes(newCfg, FileAttributes.Normal);
                T.Check("Archivo de solo lectura: se avisa y no se anota nada", !ro.Ok && !Backup.HasEntries(id) && File.ReadAllText(newCfg) == accepted, string.Join("; ", ro.Messages.ToArray()));
                // El motivo llega a la pantalla como es: ni «error inesperado» ni «Windows rechazó el cambio».
                string roText = string.Join(" ", ro.Messages.ToArray());
                T.Check("Archivo de solo lectura: el motivo se dice en claro",
                    roText.IndexOf("inesperado", StringComparison.OrdinalIgnoreCase) < 0 && UI.Copy.Reason(roText).Contains("solo lectura"), UI.Copy.Reason(roText));

                // Copia completa de un archivo (así guarda el suyo el ajuste de Fortnite): con el archivo de solo lectura,
                // revertir lo dice en vez de fallar con un «acceso denegado», y al quitar la marca devuelve el original.
                string plain = Path.Combine(root, "ajustes.ini");
                WriteText(plain, "[A]\r\nx=1\r\n");
                Tweak whole = new Tweak();
                whole.Id = id;
                whole.Name = "Archivo de prueba";
                whole.Apply = ctx => { ctx.BackupFile(plain); File.WriteAllText(plain, "[A]\r\nx=2\r\n", new UTF8Encoding(false)); };
                TweakRunner.Apply(whole);
                File.SetAttributes(plain, FileAttributes.ReadOnly);
                RunResult wr = Restorer.Revert(id, null);
                File.SetAttributes(plain, FileAttributes.Normal);
                string wrText = string.Join(" ", wr.Messages.ToArray());
                T.Check("Copia de un archivo de solo lectura: revertir avisa y conserva la entrada",
                    !wr.Ok && Backup.HasEntries(id) && File.ReadAllText(plain) == "[A]\r\nx=2\r\n" && UI.Copy.Reason(wrText).Contains("solo lectura"), wrText);
                RunResult wr2 = Restorer.Revert(id, null);
                T.Check("Copia de un archivo: al quitar la marca vuelve el contenido original",
                    wr2.Ok && !Backup.HasEntries(id) && File.ReadAllText(plain) == "[A]\r\nx=1\r\n", string.Join("; ", wr2.Messages.ToArray()));

                // Sin archivo de ajustes el perfil no está disponible, con su motivo.
                File.Delete(newCfg);
                File.Delete(oldCfg);
                T.Check("Sin archivo de ajustes: no disponible", t.SafeCheck() == TweakState.NotAvailable && (t.UnavailableReason() ?? "").Contains("abre el juego"), t.UnavailableReason());
            }
            finally
            {
                Backup.Forget(id);
                try { Directory.Delete(root, true); } catch { }
                try
                {
                    foreach (string f in Directory.GetFiles(AppInfo.FilesBackupDir, id + "-*")) File.Delete(f);
                }
                catch { }
            }

            // 4. Prioridad de CPU con varios ejecutables: solo lectura del estado.
            Tweak prio = Catalog.GamePriority("selftest-prio", "Juego de prueba", new[] { "tweakledger-selftest-a.exe", "tweakledger-selftest-b.exe" }, true, Risk.Moderado, "");
            T.Check("Prioridad: sin aplicar en ejecutables inventados", prio.SafeCheck() == TweakState.NotApplied, prio.SafeCheck().ToString());

            // 5. Perfiles de NVIDIA: solo lectura, y solo si hay driver.
            if (NvApi.DriverPresent)
            {
                int found = 0;
                string err = null;
                foreach (GameDef d in GameProfiles.Defs)
                {
                    NvApi.AppProfile p = NvApi.ReadApp(d.Exes[0], GpuSettings.NvPowerMode);
                    if (p.Error != null) err = d.Name + ": " + p.Error;
                    else if (p.Found) found++;
                }
                T.Check("NVIDIA: perfiles por juego consultados sin error", err == null, err);
                T.Info("NVIDIA: el driver trae perfil para " + found + " de " + GameProfiles.Defs.Count + " juegos");
                NvApi.AppProfile none = NvApi.ReadApp("tweakledger-no-existe.exe", GpuSettings.NvPowerMode);
                T.Check("NVIDIA: un programa desconocido no tiene perfil", none.Error == null && !none.Found, none.Error);
            }
            else T.Info("NVIDIA: sin driver, no se consultan perfiles");
            T.Check("NVIDIA: nombres de valores", GameProfiles.NvValueName(GpuSettings.NvPowerMode, 1) == "Máximo rendimiento" && GameProfiles.NvValueName(GpuSettings.NvTextureQuality, 0x14) == "Alto rendimiento", null);
        }
    }
}
