using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger
{
    internal static partial class Cli
    {
        private static string JournalText(string dir) { return File.ReadAllText(Path.Combine(dir, "backup.json"), Encoding.UTF8); }

        private static BackupStore Journal(string dir) { return Json.Deserialize<BackupStore>(JournalText(dir)); }

        /// <summary>Anota un cambio de una opción de Windows en el diario de una carpeta, como hace el programa al aplicar un ajuste.</summary>
        private static void AddToJournal(string dir, string tweakId, DateTime when)
        {
            AddToJournal(dir, when, new UndoEntry { TweakId = tweakId, Kind = "reg", Target = @"HKCU\Control Panel\Desktop", Name = "MenuShowDelay", Existed = true, ValueKind = "String", Data = "400" });
        }

        private static void AddToJournal(string dir, DateTime when, params UndoEntry[] entries)
        {
            string file = Path.Combine(dir, "backup.json");
            BackupStore s = File.Exists(file) ? Journal(dir) : new BackupStore();
            foreach (UndoEntry e in entries)
            {
                s.Entries.Add(e);
                s.Applied[e.TweakId] = Fmt.Now();
            }
            Directory.CreateDirectory(dir);
            Json.WriteFile(file, s);
            File.SetLastWriteTimeUtc(file, when);
        }

        /// <summary>Nombre, tamaño y fecha de cada archivo de una carpeta: si dos fotos coinciden, nadie la tocó.</summary>
        private static string Snapshot(string dir)
        {
            List<string> l = new List<string>();
            foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                l.Add(f.Substring(dir.Length) + "|" + new FileInfo(f).Length + "|" + File.GetLastWriteTimeUtc(f).Ticks);
            l.Sort(StringComparer.Ordinal);
            return string.Join("\n", l.ToArray());
        }

        private static string NewFolder(params string[] parts)
        {
            string dir = Path.Combine(parts);
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>Traslado de los datos de cuando el programa se llamaba FrameForge, con carpetas y datos inventados.</summary>
        private static void TestLegacyData(TestLog T)
        {
            string root = Path.Combine(Path.GetTempPath(), "tweakledger-selftest-traslado-" + Guid.NewGuid().ToString("N"));
            DateTime day = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            Func<string, string, string, LegacyResult> adopt = (from, to, aside) => LegacyData.Adopt(from, null, to, aside, JournalGuard.WhyNot);
            try
            {
                string old = Path.Combine(root, AppInfo.LegacyName), now = NewFolder(root, AppInfo.Name);

                // 1. Un PC que nunca tuvo la versión anterior: no hay nada que traer.
                LegacyResult r = adopt(old, now, null);
                T.Check("Sin datos antiguos no trae nada", r.Outcome == LegacyOutcome.Nothing && r.Warnings().Count == 0 && !File.Exists(Path.Combine(now, "backup.json")) &&
                    !File.Exists(Path.Combine(now, "settings.json")), r.Outcome.ToString());

                // 2. Primer arranque con datos antiguos.
                now = NewFolder(root, "primero", AppInfo.Name);
                // El diario solo nombra el archivo del juego: al traerlo no se toca. Ha de ser el de este equipo, que es el único que pasa el filtro.
                string ini = GameLocator.FortniteIni();
                string copy = Path.Combine(old, "files", "fortnite-ini-20260101000000-GameUserSettings.ini");
                WriteText(copy, "[Juego]\r\nCalidad=1\r\n");
                WriteText(Path.Combine(old, "settings.json"), "{\"SettingsVersion\":2,\"BoostAuto\":true,\"BoostActions\":{\"una app\":2},\"Ui\":{\"boostConfirmed\":\"una app\",\"optTab\":\"gpu\"}}");
                WriteText(Path.Combine(old, "logs", AppInfo.LegacyName.ToLowerInvariant() + "-20260101.log"), "registro antiguo");
                AddToJournal(old, day, new UndoEntry { TweakId = "fortnite-ini", Kind = "file", Target = ini, Name = "GameUserSettings.ini", Existed = true, Data = copy });
                AddToJournal(old, "menu-delay", day);
                string before = Snapshot(old);
                r = adopt(old, now, null);
                BackupStore got = Journal(now);
                T.Check("Primer arranque: trae el diario completo", r.Outcome == LegacyOutcome.Copied && r.Entries == 2 && r.Refused == 0 && r.Warnings().Count == 0 &&
                    got.Entries.Count == 2 && got.Applied.Count == 2 && got.Entries[1].Name == "MenuShowDelay" && got.Entries[1].Data == "400", r.Entries + " y " + r.Refused);
                T.Check("Primer arranque: las copias de archivos del diario apuntan a la carpeta nueva",
                    got.Entries[0].Data == Path.Combine(now, "files", Path.GetFileName(copy)) && File.ReadAllText(got.Entries[0].Data) == File.ReadAllText(copy), got.Entries[0].Data);
                UserSettings us = Json.Deserialize<UserSettings>(File.ReadAllText(Path.Combine(now, "settings.json")));
                T.Check("Primer arranque: trae los ajustes, y cerrar programas sin preguntar se vuelve a confirmar",
                    us.BoostAuto && us.BoostActions["una app"] == 2 && us.Ui["optTab"] == "gpu" && !us.Ui.ContainsKey(UserSettings.BoostConfirmedKey), null);
                T.Check("Primer arranque: trae el registro, con el nombre nuevo",
                    File.ReadAllText(Path.Combine(now, "logs", AppInfo.Name.ToLowerInvariant() + "-20260101.log")) == "registro antiguo", null);
                T.Check("La carpeta antigua queda como estaba", Snapshot(old) == before, null);

                // 3. Los arranques siguientes no tienen nada que hacer.
                before = Snapshot(now);
                r = adopt(old, now, null);
                T.Check("Segundo arranque: no vuelve a copiar", r.Outcome == LegacyOutcome.Nothing && Snapshot(now) == before, r.Outcome.ToString());

                // 4. FrameForge cambia después: sus cambios ya no se traen, porque en su carpeta escribe cualquiera. Se avisa una sola vez.
                string mine = JournalText(now);
                AddToJournal(old, "menu-delay", day.AddDays(3));
                r = adopt(old, now, null);
                LegacyResult again = adopt(old, now, null);
                T.Check("Cambios posteriores con la versión antigua: no tocan este diario y se avisa una sola vez",
                    r.Outcome == LegacyOutcome.Separate && r.Warnings().Count == 1 && again.Outcome == LegacyOutcome.Nothing && JournalText(now) == mine, r.Outcome + ", " + again.Outcome);

                // 5. Traslado cortado a medias (un apagón, por ejemplo): el siguiente arranque lo repite entero.
                string half = NewFolder(root, "a medias");
                WriteText(Path.Combine(half, LegacyData.NoteName), "estado=copiando\r\norigen=" + old + "\r\n");
                WriteText(Path.Combine(half, "backup.json"), "{\"Entries\":[");
                r = adopt(old, half, null);
                T.Check("Traslado cortado a medias: se repite entero", r.Outcome == LegacyOutcome.Copied && Journal(half).Entries.Count == 3 && File.Exists(Path.Combine(half, "settings.json")), r.Outcome.ToString());

                // 6. La carpeta nueva ya tenía su propio diario.
                string own = Path.Combine(root, "propio");
                AddToJournal(own, "menu-delay", day);
                r = adopt(old, own, null);
                T.Check("Un diario propio no se pisa", r.Outcome == LegacyOutcome.Separate && Journal(own).Entries.Count == 1, r.Outcome.ToString());

                // 7. Otro programa tiene abierto el diario antiguo: falla a la vista, sin dejar uno vacío, y el siguiente intento lo completa.
                string busy = NewFolder(root, "en uso");
                bool threw = false;
                using (new FileStream(Path.Combine(old, "backup.json"), FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    try { adopt(old, busy, null); }
                    catch (IOException) { threw = true; }
                }
                bool none = !File.Exists(Path.Combine(busy, "backup.json"));
                r = adopt(old, busy, null);
                T.Check("Diario antiguo en uso: falla a la vista y se completa al reintentar", threw && none && r.Outcome == LegacyOutcome.Copied && Journal(busy).Entries.Count == 3, r.Outcome.ToString());

                // 8. Diario antiguo dañado: se usa su copia .bak; si tampoco se entiende, se dice y no se inventa uno vacío.
                string broken = Path.Combine(root, "roto"), fromBroken = NewFolder(root, "desde roto");
                AddToJournal(broken, "menu-delay", day);
                File.Move(Path.Combine(broken, "backup.json"), Path.Combine(broken, "backup.json.bak"));
                WriteText(Path.Combine(broken, "backup.json"), "{\"Entries\":[ esto no es un diario");
                r = adopt(broken, fromBroken, null);
                T.Check("Diario antiguo dañado: trae lo que dice su copia .bak", r.Outcome == LegacyOutcome.Copied && !r.Unreadable && Journal(fromBroken).Entries.Count == 1, r.Outcome.ToString());
                WriteText(Path.Combine(broken, "backup.json.bak"), "tampoco");
                string fromWorse = NewFolder(root, "desde peor");
                r = adopt(broken, fromWorse, null);
                T.Check("Diario antiguo sin arreglo: lo dice", r.Unreadable && r.Warnings().Count == 1 && !File.Exists(Path.Combine(fromWorse, "backup.json")), null);
            }
            finally { try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { } }

            T.Check("El registro del día lleva el nombre nuevo, como los que trae el traslado",
                Path.GetFileName(Logger.LogFile).StartsWith(AppInfo.Name.ToLowerInvariant() + "-", StringComparison.Ordinal), Path.GetFileName(Logger.LogFile));
        }
    }
}
