using System;
using System.Collections.Generic;
using System.IO;
using TweakLedger.Core;
using TweakLedger.Tweaks;
using Microsoft.Win32;

namespace TweakLedger
{
    /// <summary>
    /// Autoprueba de lo que acompaña a la tarjeta de un juego: la casilla de pantalla completa, su imagen y el plan para
    /// desinstalarlo. Todo ocurre en una carpeta temporal y en una clave de registro propia: no se abre ningún desinstalador
    /// ni se tocan las opciones de compatibilidad reales de ningún programa.
    /// </summary>
    internal static partial class Cli
    {
        private static bool SamePath(string a, string b)
        {
            return a != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        private static void WriteBytes(string path, byte[] data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, data);
        }

        /// <summary>Cabecera de un BMP de ese tamaño (un alto negativo indica filas de arriba abajo).</summary>
        private static byte[] BmpHeader(int width, int height)
        {
            byte[] b = new byte[54];
            b[0] = (byte)'B';
            b[1] = (byte)'M';
            BitConverter.GetBytes(54).CopyTo(b, 10);
            BitConverter.GetBytes(40).CopyTo(b, 14);
            BitConverter.GetBytes(width).CopyTo(b, 18);
            BitConverter.GetBytes(height).CopyTo(b, 22);
            return b;
        }

        /// <summary>Cabecera de un .ico con una imagen por cada lado indicado (256 se escribe como 0).</summary>
        private static byte[] IcoHeader(params int[] sides)
        {
            byte[] b = new byte[6 + 16 * sides.Length];
            b[2] = 1;
            b[4] = (byte)sides.Length;
            for (int i = 0; i < sides.Length; i++)
            {
                byte side = (byte)(sides[i] >= 256 ? 0 : sides[i]);
                b[6 + i * 16] = side;
                b[6 + i * 16 + 1] = side;
            }
            return b;
        }

        private static UninstallEntry FakeEntry(string name, string location, string command)
        {
            UninstallEntry e = new UninstallEntry();
            e.Hive = "HKLM";
            e.DisplayName = name;
            e.InstallLocation = location;
            e.UninstallString = command;
            return e;
        }

        private static void TestGameExtras(TestLog T)
        {
            const string F = FullscreenOpt.Flag;

            // 1. La palabra de la casilla dentro del texto de compatibilidad de un programa.
            T.Check("Casilla: en un programa sin opciones se crea el texto",
                FullscreenOpt.AddFlag(null, F) == "~ " + F && FullscreenOpt.AddFlag("  ", F) == "~ " + F, FullscreenOpt.AddFlag(null, F));
            T.Check("Casilla: se añade al final y conserva las otras opciones",
                FullscreenOpt.AddFlag("~ HIGHDPIAWARE", F) == "~ HIGHDPIAWARE " + F, FullscreenOpt.AddFlag("~ HIGHDPIAWARE", F));
            T.Check("Casilla: no se duplica, tampoco escrita con otras mayúsculas",
                FullscreenOpt.AddFlag("~ " + F.ToLowerInvariant(), F) == "~ " + F.ToLowerInvariant(), null);
            T.Check("Casilla: al quitarla quedan las demás opciones",
                FullscreenOpt.RemoveFlag("~ HIGHDPIAWARE " + F + " RUNASADMIN", F) == "~ HIGHDPIAWARE RUNASADMIN", FullscreenOpt.RemoveFlag("~ HIGHDPIAWARE " + F + " RUNASADMIN", F));
            T.Check("Casilla: si era la única opción, el valor sobra",
                FullscreenOpt.RemoveFlag("~ " + F, F) == null && FullscreenOpt.RemoveFlag(F, F) == null && FullscreenOpt.RemoveFlag(null, F) == null, null);
            T.Check("Casilla: una palabra parecida no cuenta",
                !FullscreenOpt.HasFlag("~ " + F + "X", F) && !FullscreenOpt.HasFlag(null, F) && FullscreenOpt.HasFlag("~   " + F + " ", F), null);

            // Qué juegos la ofrecen: los que solo usan DirectX 12 dicen por qué no.
            GameDef fortnite = null, valorant = null;
            foreach (GameDef def in GameProfiles.Defs)
            {
                if (def.Key == "fortnite") fortnite = def;
                if (def.Key == "valorant") valorant = def;
            }
            T.Check("Casilla: un juego que solo usa DirectX 12 no la ofrece y dice por qué; uno de DirectX 11 sí",
                fortnite != null && valorant != null && fortnite.FsoWhyNot != null && fortnite.FsoWhyNot.Contains("DirectX 12") && valorant.FsoWhyNot == null, null);

            const string box = @"Software\TweakLedger-SelfTest";
            const string layers = box + @"\Layers";
            const string id = "selftest-fso";
            string root = Path.Combine(Path.GetTempPath(), "tweakledger-selftest-extras-" + Guid.NewGuid().ToString("N"));
            try
            {
                Backup.Forget(id);

                // 2. Un juego inventado con tres programas: el que dibuja el juego, el arranque del anticheat y el que indica el estudio.
                string install = Path.Combine(root, "Juegos", "Juego de prueba");
                string render = Path.Combine(install, "bin", "tweakledger-selftest-fso.exe");
                string boot = Path.Combine(install, "bin", "tweakledger-selftest-fso-arranque.exe");
                string also = Path.Combine(install, "Abrir juego.exe");
                WriteText(render, "");
                WriteText(boot, "");
                WriteText(also, "");
                GameLibrary lib = new GameLibrary();
                GameDef d = new GameDef();
                d.Key = "selftest-fso";
                d.Name = "Juego de prueba";
                d.Exes = new[] { "tweakledger-selftest-fso.exe", "tweakledger-selftest-fso-arranque.exe" };
                d.RenderExes = new[] { "tweakledger-selftest-fso.exe" };
                d.FsoAlso = new[] { "Abrir juego.exe" };
                d.FindExe = l => render;
                d.FindRoot = l => install;
                GameInfo g = GameProfiles.Locate(d, lib);
                List<string> targets = FullscreenOpt.Targets(g);
                bool two = g.ExePaths.Count == 2 && targets.Count == 2 && SamePath(targets[0], render) && SamePath(targets[1], also);
                T.Check("Casilla: va en el programa que dibuja el juego y en el que indica su estudio, no en el arranque del anticheat",
                    two, string.Join(" | ", targets.ToArray()));
                T.Check("Carpeta raíz del juego: la que indica el juego, si contiene lo detectado", SamePath(g.RootDir, install) && SamePath(g.InstallDir, Path.Combine(install, "bin")), g.RootDir);
                Tweak t = FullscreenOpt.Tweak(g, lib, id, 19045, layers);
                if (two)
                {
                    T.Check("Casilla: disponible y sin marcar", t.SafeCheck() == TweakState.NotApplied, t.SafeCheck() + " " + t.UnavailableReason());
                    // El usuario ya tenía otra opción de compatibilidad en uno de los programas.
                    Reg.Set("HKCU", layers, targets[1], "~ HIGHDPIAWARE", RegistryValueKind.String);
                    RunResult ar = TweakRunner.Apply(t);
                    T.Check("Casilla: aplicar sin errores", ar.Ok, string.Join("; ", ar.Messages.ToArray()));
                    T.Check("Casilla: marcada en los dos programas, con la otra opción intacta",
                        Reg.GetString("HKCU", layers, targets[0]) == "~ " + F && Reg.GetString("HKCU", layers, targets[1]) == "~ HIGHDPIAWARE " + F,
                        Reg.GetString("HKCU", layers, targets[0]) + " | " + Reg.GetString("HKCU", layers, targets[1]));
                    T.Check("Casilla: el arranque del anticheat no se toca", Reg.Get("HKCU", layers, boot) == null, null);
                    T.Check("Casilla: activa, con los dos textos anteriores en el diario",
                        t.SafeCheck() == TweakState.Applied && Backup.EntriesFor(id).Count == 2, t.SafeCheck() + ", entradas=" + Backup.EntriesFor(id).Count);
                    List<string[]> pv = t.Preview();
                    T.Check("Casilla: la vista previa nombra cada programa y dice que ya está así",
                        pv.Count == 2 && pv[0][0] == "tweakledger-selftest-fso.exe" && pv[0][1] == "Deshabilitadas" && pv[0][2] == null,
                        pv.Count > 0 ? pv[0][0] + ": " + pv[0][1] : "sin filas");
                    T.Check("Búsqueda: el ajuste de un juego se encuentra por el juego y por lo que hace",
                        UI.Meta.SearchText(t).Contains(UI.Meta.Fold("Juego de Prueba")) && UI.Meta.SearchText(t).Contains(UI.Meta.Fold("PANTALLA COMPLETA")) &&
                        !UI.Meta.SearchText(t).Contains("frigorifico"), null);

                    // El usuario marca después otra opción en ese programa: al revertir solo se va la palabra de TweakLedger.
                    Reg.Set("HKCU", layers, targets[0], "~ " + F + " RUNASADMIN", RegistryValueKind.String);
                    RunResult rr = Restorer.Revert(id, null);
                    T.Check("Casilla: revertir sin errores", rr.Ok, string.Join("; ", rr.Messages.ToArray()));
                    T.Check("Casilla: al revertir solo se quita esa palabra",
                        Reg.GetString("HKCU", layers, targets[0]) == "~ RUNASADMIN" && Reg.GetString("HKCU", layers, targets[1]) == "~ HIGHDPIAWARE",
                        Reg.GetString("HKCU", layers, targets[0]) + " | " + Reg.GetString("HKCU", layers, targets[1]));
                    T.Check("Casilla: diario limpio y sin marcar",
                        !Backup.HasEntries(id) && !Backup.WasApplied(id) && t.SafeCheck() == TweakState.NotApplied, t.SafeCheck().ToString());

                    // Sin ninguna otra opción: el valor entero es de TweakLedger y al revertir desaparece.
                    Reg.DeleteValue("HKCU", layers, targets[0]);
                    Reg.DeleteValue("HKCU", layers, targets[1]);
                    TweakRunner.Apply(t);
                    bool both = t.SafeCheck() == TweakState.Applied;
                    Restorer.Revert(id, null);
                    T.Check("Casilla: si era la única opción, al revertir no queda rastro",
                        both && Reg.Get("HKCU", layers, targets[0]) == null && Reg.Get("HKCU", layers, targets[1]) == null && !Backup.HasEntries(id), null);

                    // El programa ya tenía un texto sin ninguna opción (solo el "~" inicial): al revertir vuelve tal cual, no se borra.
                    Reg.Set("HKCU", layers, targets[0], "~", RegistryValueKind.String);
                    TweakRunner.Apply(t);
                    bool marked = Reg.GetString("HKCU", layers, targets[0]) == "~ " + F;
                    Restorer.Revert(id, null);
                    T.Check("Casilla: al revertir vuelve exactamente el texto que había",
                        marked && Reg.GetString("HKCU", layers, targets[0]) == "~" && Reg.Get("HKCU", layers, targets[1]) == null && !Backup.HasEntries(id),
                        "«" + Reg.GetString("HKCU", layers, targets[0]) + "»");
                    Reg.DeleteValue("HKCU", layers, targets[0]);

                    // El usuario la marcó a mano en uno solo: parcial. Completar anota solo el otro, y revertir deja la suya.
                    Reg.Set("HKCU", layers, targets[0], "~ " + F, RegistryValueKind.String);
                    T.Check("Casilla: marcada a mano en un solo programa, parcial", t.SafeCheck() == TweakState.Partial, t.SafeCheck().ToString());
                    RunResult pr = TweakRunner.Apply(t);
                    T.Check("Casilla: completar solo anota el programa que faltaba",
                        pr.Ok && Backup.EntriesFor(id).Count == 1 && t.SafeCheck() == TweakState.Applied, "entradas=" + Backup.EntriesFor(id).Count);
                    Restorer.Revert(id, null);
                    T.Check("Casilla: al revertir, la que marcó el usuario sigue marcada",
                        Reg.GetString("HKCU", layers, targets[0]) == "~ " + F && Reg.Get("HKCU", layers, targets[1]) == null && !Backup.HasEntries(id), null);
                }

                Tweak old = FullscreenOpt.Tweak(g, lib, id, 14393, layers);
                T.Check("Casilla: no se ofrece en un Windows anterior a la versión 1703",
                    old.SafeCheck() == TweakState.NotAvailable && (old.UnavailableReason() ?? "").Contains("1703"), old.UnavailableReason());
                d.FsoWhyNot = "Juego de prueba solo usa DirectX 12";
                T.Check("Casilla: no se ofrece en un juego que solo usa DirectX 12",
                    t.SafeCheck() == TweakState.NotAvailable && (t.UnavailableReason() ?? "").Contains("DirectX 12"), t.UnavailableReason());
                d.FsoWhyNot = null;
                Tweak other = FullscreenOpt.Tweak(g, lib, id, 19045, layers, true);
                T.Check("Casilla: no se ofrece si TweakLedger corre con otra cuenta que la que inició sesión (se guarda por usuario)",
                    other.SafeCheck() == TweakState.NotAvailable && (other.UnavailableReason() ?? "").Contains("cuenta"), other.UnavailableReason());

                // 3. Un juego que solo se reconoce por su archivo de ajustes, y que el usuario quitó de la lista.
                string cfg = Path.Combine(root, "ajustes", "juego.cfg");
                WriteText(cfg, "x=1\r\n");
                GameDef only = new GameDef();
                only.Key = "selftest-solo";
                only.Name = "Juego sin carpeta";
                only.Exes = new[] { "tweakledger-selftest-solo.exe" };
                only.FindConfig = l => cfg;
                GameInfo seen = GameProfiles.Locate(only, lib);
                T.Check("Juego reconocido solo por su archivo de ajustes", seen.Installed && seen.InstallDir == null && seen.RootDir == null, null);
                lib.Gone.Add(only.Key);
                T.Check("Quitado de la lista: su archivo de ajustes ya no basta para darlo por instalado", !GameProfiles.Locate(only, lib).Installed, null);
                lib.Gone.Add(d.Key);
                T.Check("Quitado de la lista pero con su carpeta en el disco: vuelve a contar", GameProfiles.Locate(d, lib).Installed, null);
                lib.Gone.Clear();

                // 4. Cómo se desinstalaría (solo se decide qué abrir: aquí no se abre nada).
                HashSet<string> files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                Func<string, bool> exists = p => files.Contains(p);
                string msi = Path.Combine(Environment.SystemDirectory, "MsiExec.exe");
                files.Add(@"C:\Juegos\Prueba\unins000.exe");
                files.Add(@"C:\Riot Games\Riot Client\RiotClientServices.exe");
                files.Add(@"C:\Otro\quitar.exe");
                files.Add(@"C:\Lanzador\quitar.exe");
                files.Add(msi);
                string exe, args;
                T.Check("Orden de desinstalación entre comillas",
                    GameUninstall.SplitCommand("\"C:\\Juegos\\Prueba\\unins000.exe\" /SILENT /x", exists, out exe, out args) &&
                    exe == @"C:\Juegos\Prueba\unins000.exe" && args == "/SILENT /x", exe + " | " + args);
                T.Check("Orden de desinstalación sin comillas y con espacios en la ruta",
                    GameUninstall.SplitCommand(@"C:\Riot Games\Riot Client\RiotClientServices.exe --uninstall-product=prueba --uninstall-patchline=live", exists, out exe, out args) &&
                    exe == @"C:\Riot Games\Riot Client\RiotClientServices.exe" && args == "--uninstall-product=prueba --uninstall-patchline=live", exe + " | " + args);
                T.Check("Paquete MSI: /I (reparar) pasa a /X (desinstalar)",
                    GameUninstall.SplitCommand("MsiExec.exe /I{11111111-2222-3333-4444-555555555555}", exists, out exe, out args) &&
                    SamePath(exe, msi) && args == "/X{11111111-2222-3333-4444-555555555555}", exe + " | " + args);
                T.Check("Órdenes que no se abren: vacía, comillas sin cerrar, programa que no existe y algo que no es un .exe",
                    !GameUninstall.SplitCommand("", exists, out exe, out args) && !GameUninstall.SplitCommand(null, exists, out exe, out args) &&
                    !GameUninstall.SplitCommand("\"C:\\Juegos\\Prueba\\unins000.exe /x", exists, out exe, out args) &&
                    !GameUninstall.SplitCommand("\"C:\\No\\existe.exe\" /x", exists, out exe, out args) &&
                    !GameUninstall.SplitCommand(@"C:\Juegos\Prueba\quitar.bat /x", exists, out exe, out args), null);
                // Una ruta sin unidad se buscaría desde la carpeta de quien la abre: no se sabe qué programa es.
                files.Add(@"sub\quitar.exe");
                files.Add(@"\Juegos\quitar.exe");
                T.Check("Órdenes con una ruta que no es completa: no se abren aunque el archivo exista",
                    !GameUninstall.SplitCommand("\"sub\\quitar.exe\" /x", exists, out exe, out args) &&
                    !GameUninstall.SplitCommand(@"sub\quitar.exe /x", exists, out exe, out args) &&
                    !GameUninstall.SplitCommand(@"\Juegos\quitar.exe /x", exists, out exe, out args) &&
                    GameUninstall.SplitCommand(@"\\servidor\juegos\quitar.exe /x", p => true, out exe, out args) && exe == @"\\servidor\juegos\quitar.exe", exe);

                GameDef pd = new GameDef();
                pd.Key = "selftest-plan";
                pd.Name = "Juego de prueba";
                pd.Exes = new[] { "tweakledger-selftest-plan.exe" };
                pd.UninstallNames = new[] { "Juego de prueba: edición completa" };
                GameInfo pg = new GameInfo();
                pg.Def = pd;
                pg.Installed = true;
                pg.InstallDir = @"C:\Juegos\Prueba\bin";
                pg.RootDir = @"C:\Juegos\Prueba";
                List<UninstallEntry> entries = new List<UninstallEntry>();
                // otro nombre, aunque su carpeta contenga la del juego (así figura un lanzador entero)
                entries.Add(FakeEntry("Lanzador de juegos", @"C:\Juegos\", "\"C:\\Juegos\\Prueba\\unins000.exe\""));
                // el mismo nombre en otra carpeta, y el mismo nombre con una carpeta demasiado general
                entries.Add(FakeEntry("Juego de prueba", @"D:\Otro\Sitio", "\"C:\\Otro\\quitar.exe\""));
                entries.Add(FakeEntry("Juego de prueba", @"C:\Juegos", "\"C:\\Lanzador\\quitar.exe\""));
                // el suyo: figura con otro nombre (marca registrada, mayúsculas) y con la carpeta entre comillas
                entries.Add(FakeEntry("JUEGO DE PRUEBA\u00AE: Edición completa", "\"C:\\Juegos\\Prueba\\\"", "\"C:\\Juegos\\Prueba\\unins000.exe\" /x"));
                UninstallPlan p1 = GameUninstall.Plan(pg, lib, entries, exists);
                T.Check("Desinstalar: el desinstalador registrado, por nombre y por carpeta a la vez",
                    p1.Direct && p1.File == @"C:\Juegos\Prueba\unins000.exe" && p1.Args == "/x" && p1.Via == "el desinstalador de Juego de prueba",
                    p1.Direct + " " + p1.File + " " + p1.Args);
                entries.RemoveAt(3);
                UninstallPlan p2 = GameUninstall.Plan(pg, lib, entries, exists);
                T.Check("Desinstalar: ni el lanzador que contiene su carpeta ni un tocayo de otra carpeta se toman por el suyo",
                    !p2.Direct && p2.File.Length == 0 && p2.Via == "Windows" && p2.Steps.Length == 3 && p2.OpenTarget == "ms-settings:appsfeatures", p2.Via + " " + p2.File);
                lib.EpicDirs.Add(@"C:\Juegos\Prueba");
                UninstallPlan p3 = GameUninstall.Plan(pg, lib, entries, exists);
                T.Check("Desinstalar: un juego de Epic se quita desde su biblioteca (pasos, sin desinstalador)",
                    !p3.Direct && p3.File.Length == 0 && p3.Via == "Epic Games Launcher" && p3.Steps.Length == 3 && p3.OpenTarget == "com.epicgames.launcher://store/library", p3.Via);
                lib.EpicDirs.Clear();
                GameInfo loose = new GameInfo();
                loose.Def = pd;
                loose.Installed = true;
                UninstallPlan p4 = GameUninstall.Plan(loose, lib, entries, exists);
                T.Check("Desinstalar: sin carpeta conocida se explican los pasos de Windows",
                    !p4.Direct && p4.Via == "Windows" && p4.Why.Contains("archivo de ajustes") && p4.Steps.Length == 3, p4.Why);

                string steam = Path.Combine(root, "Steam");
                string one = new string(Path.DirectorySeparatorChar, 1), twoBars = new string(Path.DirectorySeparatorChar, 2);
                WriteText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"),
                    "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"" + steam.Replace(one, twoBars) + "\"\n\t}\n}\n");
                WriteText(Path.Combine(steam, "steamapps", "appmanifest_999.acf"), "\"AppState\"\n{\n\t\"appid\"\t\t\"999\"\n\t\"installdir\"\t\t\"Juego de Steam\"\n}\n");
                string steamExe = Path.Combine(steam, "steamapps", "common", "Juego de Steam", "tweakledger-selftest-steam.exe");
                WriteText(steamExe, "");
                GameLibrary slib = new GameLibrary();
                slib.SteamRoots.Add(steam);
                GameDef sd = new GameDef();
                sd.Key = "selftest-steam";
                sd.Name = "Juego de Steam";
                sd.Exes = new[] { "tweakledger-selftest-steam.exe" };
                sd.SteamApp = 999;
                sd.ExeInInstall = new[] { "tweakledger-selftest-steam.exe" };
                GameInfo sg = GameProfiles.Locate(sd, slib);
                UninstallPlan p5 = GameUninstall.Plan(sg, slib, entries, exists);
                T.Check("Desinstalar: un juego de Steam abre la ventana de Steam, que es quien pregunta",
                    sg.InstallDir != null && p5.Direct && p5.File == "steam://uninstall/999" && p5.Args.Length == 0 && p5.Via == "Steam", p5.Via + " " + p5.File);

                // 5. La imagen de la tarjeta: solo archivos que ya están en el disco.
                T.Check("Carátula de Steam: orden de preferencia entre sus variantes",
                    GameArt.PosterRank("999_library_600x900.jpg", "999") == 0 && GameArt.PosterRank("library_600x900.jpg", "999") == 0 &&
                    GameArt.PosterRank("library_capsule.jpg", "999") == 1 && GameArt.PosterRank("library_600x900_spanish.jpg", "999") == 2 &&
                    GameArt.PosterRank("library_capsule_2x.PNG", "999") == 5 && GameArt.PosterRank("library_hero.jpg", "999") == -1 &&
                    GameArt.PosterRank("library_600x900.txt", "999") == -1 && GameArt.PosterRank(null, "999") == -1, null);
                string cache = Path.Combine(steam, "appcache", "librarycache");
                T.Check("Carátula de Steam: sin caché no hay imagen", GameArt.SteamPoster(999, slib) == null, GameArt.SteamPoster(999, slib));
                string capsule = Path.Combine(cache, "999", "0123abcd", "library_capsule.jpg");
                WriteText(capsule, "x");
                WriteText(Path.Combine(cache, "999", "library_600x900_2x.jpg"), "x");
                WriteText(Path.Combine(cache, "999", "library_hero.jpg"), "x");
                T.Check("Carátula de Steam: la de tamaño normal antes que la doble, y nunca el fondo apaisado",
                    SamePath(GameArt.SteamPoster(999, slib), capsule), GameArt.SteamPoster(999, slib));
                string flat = Path.Combine(cache, "999_library_600x900.jpg");
                WriteText(flat, "x");
                T.Check("Carátula de Steam: el archivo suelto del formato antiguo", SamePath(GameArt.SteamPoster(999, slib), flat), GameArt.SteamPoster(999, slib));
                T.Check("Carátula de Steam: otro juego no la toma prestada",
                    GameArt.SteamPoster(998, slib) == null && GameArt.SteamPoster(0, slib) == null && GameArt.SteamPoster(999, null) == null, null);
                GameArtFile poster = GameArt.Find(sg, slib);
                T.Check("Imagen de la tarjeta: la carátula que Steam ya guardó", poster.Kind == ArtKind.Poster && SamePath(poster.Path, flat), poster.Kind + " " + poster.Path);

                // Un juego hecho con Unreal: su ilustración de arranque solo sirve si es vertical.
                string ue = Path.Combine(root, "Unreal", "Juego");
                string ueExe = Path.Combine(ue, "Binaries", "Win64", "tweakledger-selftest-ue.exe");
                string splash = Path.Combine(ue, "Content", "Splash", "Splash.bmp");
                WriteText(ueExe, "");
                WriteBytes(splash, BmpHeader(640, -738));
                int bw, bh;
                T.Check("BMP: tamaño leído de la cabecera, también con filas de arriba abajo", GameArt.BmpSize(splash, out bw, out bh) && bw == 640 && bh == 738, bw + "x" + bh);
                T.Check("Ilustración de arranque vertical: sirve de carátula", SamePath(GameArt.UnrealSplash(ueExe), splash), GameArt.UnrealSplash(ueExe));
                GameDef ud = new GameDef();
                ud.Key = "selftest-ue";
                ud.Name = "Juego de Unreal";
                ud.Exes = new[] { "tweakledger-selftest-ue.exe" };
                ud.FindExe = l => ueExe;
                GameInfo ug = GameProfiles.Locate(ud, lib);
                GameArtFile art = GameArt.Find(ug, lib);
                T.Check("Imagen de la tarjeta: la ilustración de arranque del juego", art.Kind == ArtKind.Poster && SamePath(art.Path, splash), art.Kind + " " + art.Path);
                WriteBytes(splash, BmpHeader(1280, 720));
                T.Check("Ilustración de arranque apaisada: no se usa", GameArt.UnrealSplash(ueExe) == null, null);
                art = GameArt.Find(ug, lib);
                T.Check("Imagen de la tarjeta: sin carátula, el icono del programa", art.Kind == ArtKind.Icon && SamePath(art.Path, ueExe), art.Kind + " " + art.Path);
                WriteBytes(splash, new byte[] { 1, 2, 3 });
                T.Check("Un archivo que no es un BMP: no se usa",
                    !GameArt.BmpSize(splash, out bw, out bh) && GameArt.UnrealSplash(ueExe) == null && GameArt.UnrealSplash(null) == null, null);
                art = GameArt.Find(loose, lib);
                T.Check("Imagen de la tarjeta: sin programa en el disco, ninguna", art.Kind == ArtKind.None && art.Path == null, art.Kind.ToString());

                string ico = Path.Combine(root, "icono.ico");
                WriteBytes(ico, IcoHeader(16, 256, 48));
                T.Check("Icono: lado de su imagen más grande", UI.GameCovers.LargestIcoFrame(ico) == 256, UI.GameCovers.LargestIcoFrame(ico).ToString());
                WriteBytes(ico, IcoHeader(16, 48, 32));
                T.Check("Icono: sin imagen de 256, la mayor que tenga", UI.GameCovers.LargestIcoFrame(ico) == 48, UI.GameCovers.LargestIcoFrame(ico).ToString());
                T.Check("Icono: un archivo que no es un .ico",
                    UI.GameCovers.LargestIcoFrame(splash) == 0 && UI.GameCovers.LargestIcoFrame(Path.Combine(root, "no-existe.ico")) == 0, null);
            }
            finally
            {
                Backup.Forget(id);
                try { Directory.Delete(root, true); } catch { }
                using (RegistryKey hkcu = Reg.OpenRoot("HKCU")) hkcu.DeleteSubKeyTree(box, false);
            }
            T.Check("Clave de prueba de la casilla borrada", !Reg.KeyExists("HKCU", box), null);

            // 6. Los valores del archivo de ajustes de Fortnite, dichos con palabras.
            T.Check("Fortnite: los modos de pantalla con su nombre",
                Catalog.FortniteMode("0") == "Pantalla completa" && Catalog.FortniteMode(" 1 ") == "Pantalla completa en ventana" &&
                Catalog.FortniteMode("2") == "Ventana" && Catalog.FortniteMode(null) == "Sin definir" && Catalog.FortniteMode("7") == "valor 7", null);
            T.Check("Fortnite: los interruptores con palabras",
                Catalog.IniSwitch("False") == "Desactivado" && Catalog.IniSwitch("true") == "Activado" && Catalog.IniSwitch("") == "Sin definir" &&
                Catalog.IniSwitch("3") == "valor 3" && Catalog.IniIsOff(" false ") && !Catalog.IniIsOff(null), null);
        }
    }
}
