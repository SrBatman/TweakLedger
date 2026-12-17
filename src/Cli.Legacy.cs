using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TweakLedger.Core;

namespace TweakLedger
{
    internal static partial class Cli
    {
        private static string JournalText(string dir) { return File.ReadAllText(Path.Combine(dir, "backup.json"), Encoding.UTF8); }

        private static BackupStore Journal(string dir) { return Json.Deserialize<BackupStore>(JournalText(dir)); }

        /// <summary>Anota un cambio inventado en el diario de una carpeta, como hace el programa al aplicar un ajuste.</summary>
        private static void AddToJournal(string dir, string tweakId, DateTime when)
        {
            string file = Path.Combine(dir, "backup.json");
            BackupStore s = File.Exists(file) ? Journal(dir) : new BackupStore();
            s.Entries.Add(new UndoEntry { TweakId = tweakId, Kind = "reg", Target = @"HKCU\Software\Prueba", Name = tweakId, Existed = true, ValueKind = "DWord", Data = "1" });
            s.Applied[tweakId] = Fmt.Now();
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

        /// <summary>Traslado de los datos de cuando el programa se llamaba FrameForge, con carpetas y datos inventados.</summary>
        private static void TestLegacyData(TestLog T)
        {
            string root = Path.Combine(Path.GetTempPath(), "tweakledger-selftest-traslado-" + Guid.NewGuid().ToString("N"));
            DateTime day = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            try
            {
                string old = Path.Combine(root, AppInfo.LegacyName), now = Path.Combine(root, AppInfo.Name), detail;

                // 1. Un PC que nunca tuvo la versión anterior: no se crea nada.
                LegacyOutcome r = LegacyData.Adopt(old, now, out detail);
                T.Check("Sin datos antiguos no hace nada", r == LegacyOutcome.Nothing && !Directory.Exists(now), r.ToString());

                // 2. Primer arranque con datos antiguos.
                string copy = Path.Combine(old, "files", "prueba-20260101000000-juego.ini");
                WriteText(copy, "[Juego]\r\nCalidad=1\r\n");
                WriteText(Path.Combine(old, "settings.json"), "{\"SettingsVersion\":2,\"BoostAuto\":true}");
                WriteText(Path.Combine(old, "logs", AppInfo.LegacyName.ToLowerInvariant() + "-20260101.log"), "registro antiguo");
                BackupStore s = new BackupStore();
                s.Entries.Add(new UndoEntry { TweakId = "prueba-archivo", Kind = "file", Target = Path.Combine(root, "juego.ini"), Name = "juego.ini", Existed = true, Data = copy });
                s.Applied["prueba-archivo"] = Fmt.Now();
                Json.WriteFile(Path.Combine(old, "backup.json"), s);
                AddToJournal(old, "prueba-registro", day);
                string before = Snapshot(old);
                r = LegacyData.Adopt(old, now, out detail);
                BackupStore got = Journal(now);
                T.Check("Primer arranque: trae el diario completo",
                    r == LegacyOutcome.Copied && got.Entries.Count == 2 && got.Applied.Count == 2 && got.Entries[1].Name == "prueba-registro" && got.Entries[1].Data == "1", detail);
                T.Check("Primer arranque: las copias de archivos del diario apuntan a la carpeta nueva",
                    got.Entries[0].Data == Path.Combine(now, "files", Path.GetFileName(copy)) && File.ReadAllText(got.Entries[0].Data) == File.ReadAllText(copy), null);
                T.Check("Primer arranque: trae los ajustes y el registro, este con el nombre nuevo",
                    File.ReadAllText(Path.Combine(now, "settings.json")) == File.ReadAllText(Path.Combine(old, "settings.json")) &&
                    File.Exists(Path.Combine(now, "logs", AppInfo.Name.ToLowerInvariant() + "-20260101.log")), null);
                T.Check("La carpeta antigua queda como estaba", Snapshot(old) == before, null);

                // 3. Los arranques siguientes no tienen nada que hacer.
                before = Snapshot(now);
                r = LegacyData.Adopt(old, now, out detail);
                T.Check("Segundo arranque: no vuelve a copiar", r == LegacyOutcome.Nothing && Snapshot(now) == before, r.ToString());

                // 4. Se volvió a usar la versión antigua sin haber cambiado nada aquí: sus cambios también se traen, sin pisar los ajustes.
                WriteText(Path.Combine(now, "settings.json"), "{\"SettingsVersion\":2,\"BoostAuto\":false}");
                AddToJournal(old, "prueba-despues", day.AddDays(1));
                r = LegacyData.Adopt(old, now, out detail);
                T.Check("Cambios posteriores con la versión antigua: se traen si el diario de aquí sigue intacto",
                    r == LegacyOutcome.Copied && Journal(now).Entries.Count == 3 && File.ReadAllText(Path.Combine(now, "settings.json")).Contains("false"), r.ToString());

                // 5. Cada diario cambió por su lado: no se mezclan y se avisa una sola vez.
                AddToJournal(now, "prueba-aqui", day.AddDays(2));
                AddToJournal(old, "prueba-alli", day.AddDays(3));
                string mine = JournalText(now);
                r = LegacyData.Adopt(old, now, out detail);
                string told = detail;
                LegacyOutcome again = LegacyData.Adopt(old, now, out detail);
                T.Check("Dos diarios distintos: no se mezclan y se avisa una sola vez",
                    r == LegacyOutcome.Separate && !string.IsNullOrEmpty(told) && again == LegacyOutcome.Nothing && JournalText(now) == mine, r + ", " + again);

                // 6. Traslado cortado a medias (un apagón, por ejemplo): el siguiente arranque lo repite entero.
                string half = Path.Combine(root, "a medias");
                WriteText(Path.Combine(half, LegacyData.NoteName), "estado=copiando\r\n");
                WriteText(Path.Combine(half, "backup.json"), "{\"Entries\":[");
                r = LegacyData.Adopt(old, half, out detail);
                T.Check("Traslado cortado a medias: se repite entero", r == LegacyOutcome.Copied && Journal(half).Entries.Count == 4 && File.Exists(Path.Combine(half, "settings.json")), r.ToString());

                // 7. La carpeta nueva ya tenía su propio diario.
                string own = Path.Combine(root, "propio");
                AddToJournal(own, "prueba-propia", day);
                r = LegacyData.Adopt(old, own, out detail);
                T.Check("Un diario propio no se pisa", r == LegacyOutcome.Separate && Journal(own).Entries.Count == 1 && Journal(own).Applied.ContainsKey("prueba-propia"), r.ToString());

                // 8. Otro programa tiene abierto el diario antiguo: falla a la vista, sin dejar uno vacío, y el siguiente intento lo completa.
                string busy = Path.Combine(root, "en uso");
                bool threw = false;
                using (new FileStream(Path.Combine(old, "backup.json"), FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    try { LegacyData.Adopt(old, busy, out detail); }
                    catch (IOException) { threw = true; }
                }
                bool none = !File.Exists(Path.Combine(busy, "backup.json"));
                r = LegacyData.Adopt(old, busy, out detail);
                T.Check("Diario antiguo en uso: falla a la vista y se completa al reintentar", threw && none && r == LegacyOutcome.Copied && Journal(busy).Entries.Count == 4, r.ToString());

                // 9. Diario antiguo dañado: se copia tal cual; al leerlo se usará su copia .bak, como siempre.
                string broken = Path.Combine(root, "roto"), fromBroken = Path.Combine(root, "desde roto");
                WriteText(Path.Combine(broken, "backup.json"), "{\"Entries\":[ esto no es un diario");
                r = LegacyData.Adopt(broken, fromBroken, out detail);
                T.Check("Diario antiguo dañado: se copia tal cual", r == LegacyOutcome.Copied && JournalText(fromBroken) == JournalText(broken), r.ToString());
            }
            finally { try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { } }

            T.Check("El registro del día lleva el nombre nuevo, como los que trae el traslado",
                Path.GetFileName(Logger.LogFile).StartsWith(AppInfo.Name.ToLowerInvariant() + "-", StringComparison.Ordinal), Path.GetFileName(Logger.LogFile));
        }
    }
}
