using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace TweakLedger.Core
{
    /// <summary>Qué pasó al arrancar con los datos que guardó el programa cuando se llamaba FrameForge.</summary>
    public enum LegacyOutcome
    {
        /// <summary>No había nada nuevo que traer.</summary>
        Nothing,
        /// <summary>Se acaban de copiar a la carpeta nueva.</summary>
        Copied,
        /// <summary>FrameForge tiene cambios que esta carpeta no conoce y aquí ya hay otros: cada diario se queda con los suyos.</summary>
        Separate
    }

    /// <summary>
    /// Hasta la versión 3.3.1 el programa se llamaba FrameForge y guardaba su diario en %ProgramData%\FrameForge. Sin ese diario no
    /// se puede deshacer lo que ya está aplicado, así que el primer arranque con el nombre nuevo lo copia a la carpeta nueva. La
    /// antigua solo se lee: quien vuelva a abrir aquella versión encuentra sus datos como estaban.
    /// </summary>
    public static class LegacyData
    {
        /// <summary>Nota que deja el traslado en la carpeta nueva: si terminó, qué diario antiguo conoce y cuál escribió él.</summary>
        public const string NoteName = "traslado.txt";

        private const string Journal = "backup.json", Settings = "settings.json", Previous = ".bak";
        private const string Copying = "copiando", Done = "listo";

        /// <summary>Resultado de este arranque, para que la ventana lo cuente.</summary>
        public static LegacyOutcome Outcome { get; private set; }

        /// <summary>
        /// Se llama al arrancar, antes de leer o escribir ningún dato propio (el registro incluido). Si el diario o los ajustes no se
        /// pueden copiar, lanza la excepción: seguir con un diario vacío dejaría sin deshacer lo que ya está aplicado.
        /// </summary>
        public static void AtStartup()
        {
            if (!Directory.Exists(AppInfo.LegacyDataDir)) return;
            string detail;
            Mutex one = null;
            bool mine = false;
            try
            {
                // Dos arranques a la vez no pueden estar copiando los mismos archivos.
                try
                {
                    one = new Mutex(false, @"Global\TweakLedger-traslado");
                    mine = one.WaitOne(15000);
                    if (!mine) throw new TimeoutException("otro arranque de TweakLedger los está copiando todavía");
                }
                catch (AbandonedMutexException) { mine = true; }
                catch (UnauthorizedAccessException) { }   // lo creó un arranque con más permisos
                Outcome = Adopt(AppInfo.LegacyDataDir, Path.Combine(AppInfo.DataRoot, AppInfo.Name), out detail);
            }
            finally
            {
                if (one != null)
                {
                    if (mine) one.ReleaseMutex();
                    one.Dispose();
                }
            }
            if (Outcome == LegacyOutcome.Copied) Logger.Info("{0}", detail);
            else if (Outcome == LegacyOutcome.Separate) Logger.Warn("{0}", detail);
        }

        /// <summary>Trae a newDir lo que falte de legacyDir. Solo trabaja con esas dos carpetas: la autoprueba le da otras.</summary>
        public static LegacyOutcome Adopt(string legacyDir, string newDir, out string detail)
        {
            detail = null;
            string note = Path.Combine(newDir, NoteName), newJournal = Path.Combine(newDir, Journal), newSettings = Path.Combine(newDir, Settings);
            Dictionary<string, string> last = ReadNote(note);
            bool done = last["estado"] == Done, interrupted = last["estado"] == Copying;
            string theirs = Print(Path.Combine(legacyDir, Journal));

            bool journal = theirs.Length > 0 && !(done && theirs == last["diario"]);
            bool settings = !done && File.Exists(Path.Combine(legacyDir, Settings)) && !File.Exists(newSettings);
            if (!journal && !settings) return LegacyOutcome.Nothing;

            // El diario de aquí solo se reemplaza si es la copia que hizo un traslado anterior y nadie lo ha cambiado desde entonces.
            // Mezclar dos diarios podría perder el valor original de algún ajuste: en ese caso cada uno se queda con lo suyo.
            string ours = Print(newJournal);
            if (journal && !interrupted && ours.Length > 0 && ours != last["copia"])
            {
                WriteNote(note, Done, legacyDir, theirs, last["copia"]);   // así se avisa una sola vez por cada cambio
                detail = "Hay cambios hechos con " + AppInfo.LegacyName + " que no están en este diario. Para revertirlos, abre " + AppInfo.LegacyName +
                         " (su diario sigue en " + legacyDir + ").";
                return LegacyOutcome.Separate;
            }

            Directory.CreateDirectory(newDir);
            WriteNote(note, Copying, legacyDir, "", "");
            int files = 0, logs = 0;
            if (journal)
            {
                string[] copies = FilesIn(legacyDir, "files");
                if (copies.Length > 0) Directory.CreateDirectory(Path.Combine(newDir, "files"));
                foreach (string f in copies) CopyWhole(f, Path.Combine(newDir, "files", Path.GetFileName(f)));
                files = copies.Length;
                CopyWhole(Path.Combine(legacyDir, Journal + Previous), newJournal + Previous);
                CopyWhole(Path.Combine(legacyDir, Journal), newJournal);
                Repoint(newJournal, legacyDir, newDir);
            }
            if (settings)
            {
                CopyWhole(Path.Combine(legacyDir, Settings + Previous), newSettings + Previous);
                CopyWhole(Path.Combine(legacyDir, Settings), newSettings);
            }
            if (!done) logs = CopyLogs(legacyDir, newDir);
            WriteNote(note, Done, legacyDir, theirs, journal ? Print(newJournal) : "");
            detail = "Datos de " + AppInfo.LegacyName + " copiados desde " + legacyDir + ": " + (journal ? "diario" : "") + (journal && settings ? " y " : "") +
                     (settings ? "ajustes" : "") + " (" + files + " copias de archivos, " + logs + " registros). Aquella carpeta queda como estaba.";
            return LegacyOutcome.Copied;
        }

        // ------------------------------------------------------------------ piezas

        private static string[] FilesIn(string dir, string sub)
        {
            string d = Path.Combine(dir, sub);
            return Directory.Exists(d) ? Directory.GetFiles(d) : new string[0];
        }

        /// <summary>Copia un archivo de forma que en el destino solo aparezca entero.</summary>
        private static void CopyWhole(string from, string to)
        {
            if (!File.Exists(from)) return;
            File.Copy(from, to + ".tmp", true);
            File.Delete(to);
            File.Move(to + ".tmp", to);
        }

        /// <summary>El registro solo se consulta: si algún archivo no se puede copiar, el traslado sigue.</summary>
        private static int CopyLogs(string legacyDir, string newDir)
        {
            int n = 0;
            string was = AppInfo.LegacyName.ToLowerInvariant() + "-", now = AppInfo.Name.ToLowerInvariant() + "-";
            try
            {
                string[] logs = FilesIn(legacyDir, "logs");
                if (logs.Length > 0) Directory.CreateDirectory(Path.Combine(newDir, "logs"));
                foreach (string f in logs)
                {
                    string name = Path.GetFileName(f);
                    if (name.StartsWith(was, StringComparison.OrdinalIgnoreCase)) name = now + name.Substring(was.Length);
                    string to = Path.Combine(newDir, "logs", name);
                    if (File.Exists(to)) continue;
                    File.Copy(f, to);
                    n++;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return n;
        }

        /// <summary>Las copias de archivos se anotan en el diario con su ruta completa: pasan a apuntar a las de la carpeta nueva.</summary>
        private static void Repoint(string journal, string legacyDir, string newDir)
        {
            BackupStore s;
            try { s = Json.Deserialize<BackupStore>(File.ReadAllText(journal, Encoding.UTF8)); }
            catch (ArgumentException) { return; }           // dañado: Backup lo detecta al leerlo y usa la copia .bak
            catch (InvalidOperationException) { return; }
            if (s == null || s.Entries == null) return;
            string prefix = legacyDir.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            bool changed = false;
            foreach (UndoEntry e in s.Entries)
            {
                if (e == null || e.Data == null || !e.Data.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                string here = Path.Combine(newDir, e.Data.Substring(prefix.Length));
                if (!File.Exists(here)) continue;
                e.Data = here;
                changed = true;
            }
            if (changed) Json.WriteFile(journal, s);
        }

        /// <summary>Fecha y tamaño de un archivo: basta para saber si cambió. Vacío si no existe.</summary>
        private static string Print(string file)
        {
            FileInfo f = new FileInfo(file);
            return f.Exists ? f.LastWriteTimeUtc.ToString("o", CultureInfo.InvariantCulture) + " " + f.Length.ToString(CultureInfo.InvariantCulture) : "";
        }

        private static Dictionary<string, string> ReadNote(string path)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            d["estado"] = d["diario"] = d["copia"] = "";
            if (!File.Exists(path)) return d;
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) d[line.Substring(0, eq)] = line.Substring(eq + 1);
            }
            return d;
        }

        private static void WriteNote(string path, string state, string from, string theirs, string copy)
        {
            File.WriteAllLines(path, new[]
            {
                "TweakLedger usa este archivo para no copiar dos veces los datos de cuando se llamaba " + AppInfo.LegacyName + ".",
                "estado=" + state,
                "origen=" + from,
                "diario=" + theirs,
                "copia=" + copy
            }, new UTF8Encoding(false));
        }
    }
}
