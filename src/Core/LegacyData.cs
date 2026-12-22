using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace TweakLedger.Core
{
    /// <summary>Qué pasó al arrancar con los datos que guardó el programa cuando se llamaba FrameForge.</summary>
    public enum LegacyOutcome
    {
        /// <summary>No había nada nuevo que traer.</summary>
        Nothing,
        /// <summary>Se acaban de traer a la carpeta nueva.</summary>
        Copied,
        /// <summary>FrameForge tiene cambios que este diario no conoce: cada programa se queda con los suyos.</summary>
        Separate
    }

    /// <summary>Lo que hizo un arranque con los datos de antes.</summary>
    public sealed class LegacyResult
    {
        public LegacyOutcome Outcome;
        /// <summary>
        /// Carpeta de datos en la que otros podían escribir y de la que se trajo lo que se reconoció: la que hubo que apartar, o la
        /// que usaba la versión 3.4.0. null si no hubo ninguna.
        /// </summary>
        public string Aside;
        /// <summary>Entradas de diario que se trajeron, y las que no pasaron el filtro.</summary>
        public int Entries, Refused;
        /// <summary>Había un diario, pero no se pudo leer.</summary>
        public bool Unreadable;
        /// <summary>Carpeta de la que salió lo que no se trajo: allí sigue todo.</summary>
        public string Source;

        /// <summary>Lo que el usuario tiene que saber, como pares de frase y explicación. Vacío si todo fue bien.</summary>
        public List<string[]> Warnings()
        {
            List<string[]> l = new List<string[]>();
            if (Aside != null)
                l.Add(new[] { "Otras cuentas de este equipo podían cambiar los datos de TweakLedger.",
                    Lang.F("Ahora están en una carpeta nueva que solo puede cambiar un administrador, con lo que se ha reconocido de la anterior. La anterior queda en " +
                    "{0} y puedes borrarla cuando veas que tu Historial está completo.", Aside) });
            if (Outcome == LegacyOutcome.Separate)
                l.Add(new[] { Lang.F("Hay cambios hechos con {0} que no salen en este Historial.", AppInfo.LegacyName),
                    Lang.F("Para revertirlos, abre {0}.", AppInfo.LegacyName) });
            if (Unreadable)
                l.Add(new[] { "El Historial anterior no se ha podido leer.",
                    Lang.F("Lo que tenías aplicado sigue puesto, pero no se puede revertir desde aquí. El archivo está en {0}.", Source) });
            if (Refused > 0)
                l.Add(new[] { Lang.N(Refused, "Un cambio del Historial anterior no se ha traído.", "{0} cambios del Historial anterior no se han traído."),
                    Lang.F("No coinciden con nada que haga TweakLedger y cualquier programa pudo escribirlos, así que revertirlos no sería seguro. El motivo de cada uno está en " +
                    "Historial, en la pestaña Registro técnico, y todo sigue en {0}.", Source) });
            return l;
        }
    }

    /// <summary>
    /// Prepara la carpeta de datos al arrancar. Primero se asegura de que es de fiar (ver ProtectedFolder); si no lo es, la aparta y
    /// empieza otra. Después trae lo que hubiera en la apartada y, solo la primera vez, lo que las versiones anteriores guardaron
    /// en ProgramData: la 3.4.0 en %ProgramData%\TweakLedger y las que se llamaban FrameForge, hasta la 3.3.1, en
    /// %ProgramData%\FrameForge. Sin ese diario no se puede deshacer lo que ya está aplicado.
    ///
    /// En todas esas carpetas podía escribir cualquiera, y lo que dice el diario se ejecuta después como administrador. Por eso no
    /// se copia ningún archivo tal cual: se lee su contenido y cada entrada pasa por un filtro (ver JournalGuard). Las de
    /// ProgramData nunca se cambian: quien vuelva a abrir una versión anterior encuentra sus datos como estaban.
    /// </summary>
    public static class LegacyData
    {
        /// <summary>Nota que queda en la carpeta de datos: si ya se trajo todo y qué diario de FrameForge se conoce.</summary>
        public const string NoteName = "traslado.txt";

        private const string Journal = "backup.json", Settings = "settings.json", Previous = ".bak", Files = "files", Logs = "logs";
        private const string Copying = "copiando", Done = "listo";
        private const int MaxBytes = 16 << 20, MaxEntries = 5000, MaxLogs = 60, MaxLogBytes = 4 << 20;

        /// <summary>Resultado de este arranque, para que la ventana lo cuente.</summary>
        public static LegacyResult Result { get; private set; }

        /// <summary>
        /// Se llama al arrancar, antes de leer o escribir ningún dato propio (el registro incluido). Si la carpeta no se puede
        /// proteger, o no se puede leer lo que había en otra, lanza una excepción con el texto para el usuario: seguir con un diario
        /// vacío dejaría sin deshacer lo que ya está aplicado, y seguir con uno ajeno sería obedecer a quien lo escribió.
        /// </summary>
        /// <param name="whyNot">Motivo para no aceptar una entrada de un diario que pudo escribir cualquiera; null = se acepta.</param>
        public static void AtStartup(Func<UndoEntry, string> whyNot)
        {
            Result = new LegacyResult();
            bool real = !AppInfo.CustomData;
            if (real && AppInfo.ProgramDir.Length == 0) throw new IOException("Windows no dice dónde está la carpeta Archivos de programa, y ahí guarda TweakLedger lo que cambia.");
            if (real && !Elevation.IsAdmin())
            {
                // Sin permisos no se puede proteger nada, y tampoco se podría aplicar ni revertir: solo se lee lo que haya, si es de fiar.
                ProtectedFolder rules = ProtectedFolder.ForAdmins;
                string why = Directory.Exists(AppInfo.DataDir) ? rules.WhyNotParent(AppInfo.DataDir) ?? rules.WhyNot(AppInfo.DataDir, Files, Logs) : null;
                if (why != null)
                    throw new IOException(Lang.F("Otras cuentas de este equipo pueden cambiar la carpeta de datos de TweakLedger ({0}).\n\n" +
                        "Ábrelo como administrador (clic derecho > «Ejecutar como administrador») y la cambiará por una segura.", why));
                AppInfo.DataReady = true;
                return;
            }
            Mutex one = null;
            bool mine = false;
            try
            {
                // Dos arranques a la vez no pueden estar trayendo los mismos archivos.
                try
                {
                    one = new Mutex(false, @"Global\TweakLedger-traslado");
                    mine = one.WaitOne(15000);
                    if (!mine) throw new IOException("Otro arranque de TweakLedger está preparando todavía la carpeta de datos. Vuelve a abrirlo en un momento.");
                }
                catch (AbandonedMutexException) { mine = true; }
                catch (UnauthorizedAccessException) { }   // lo creó un arranque con más permisos

                string aside = null;
                if (real)
                {
                    aside = Secure(AppInfo.DataDir, ProtectedFolder.ForAdmins);
                    AppInfo.DataReady = true;
                }
                try { Result = Adopt(AppInfo.LegacyDataDir, AppInfo.FormerDataDir, AppInfo.DataDir, aside, whyNot); }
                catch (Exception ex)
                {
                    throw new IOException(Lang.F("No se pudieron traer los datos que ya tenías: {0}\n\n" +
                        "Sin ellos no sabría deshacer lo que ya tienes aplicado, así que no se abre. Siguen donde estaban.\n\nVuelve a abrirlo en un momento.", ex.Message), ex);
                }
                finally
                {
                    // Después de traer el registro anterior: si se anotara antes, el de hoy ya existiría y no se traería.
                    if (aside != null) Logger.Warn("La carpeta de datos no era de fiar ({0}). Queda apartada en {1}", lastReason, aside);
                }
            }
            finally
            {
                if (one != null)
                {
                    if (mine) one.ReleaseMutex();
                    one.Dispose();
                }
            }
        }

        private static string lastReason;

        /// <summary>
        /// Deja esa carpeta creada y con los permisos que debe tener. Si la que hay no es de fiar le cambia el nombre, y devuelve la
        /// ruta en la que queda. Lanza una excepción si no se puede: con una carpeta ajena no se sigue.
        /// </summary>
        internal static string Secure(string dir, ProtectedFolder rules)
        {
            // La de encima no se aparta: en Archivos de programa solo pudo dejarla así un administrador, y puede que TweakLedger se
            // haya abierto desde ella.
            string parent = Path.GetDirectoryName(dir), above;
            try
            {
                rules.Create(parent);       // si ya existe no la toca
                above = rules.WhyNotParent(dir);
            }
            catch (IOException ex) { above = ex.Message; }
            catch (UnauthorizedAccessException ex) { above = ex.Message; }
            if (above != null)
                throw new IOException(Lang.F("TweakLedger guarda sus datos dentro de {0}, y esa carpeta no es segura ({1}).\n\n" +
                    "Lo que hubiera en ella se ejecutaría como administrador, así que TweakLedger no la usa ni se abre.\n\n" +
                    "Cámbiale el nombre a esa carpeta y vuelve a abrirlo: creará una nueva.", parent, above));

            string aside = null, trouble = null;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                if (trouble != null) Thread.Sleep(300);      // algo la tiene abierta: suele ser cosa de un momento
                trouble = null;
                try
                {
                    if (!File.Exists(dir)) rules.Create(dir);
                    string why = rules.WhyNot(dir, Files, Logs);
                    if (why == null) return aside;
                    lastReason = why;
                    string moved = ProtectedFolder.SetAside(dir);
                    if (aside == null) aside = moved;        // si apareciera otra después, la de antes es la primera
                }
                catch (IOException ex) { trouble = ex.Message; }
                catch (UnauthorizedAccessException ex) { trouble = ex.Message; }
            }
            if (lastReason == null) throw new IOException(Lang.F("No se pudo preparar la carpeta de datos de TweakLedger, {0}: {1}", dir, trouble));
            throw new IOException(Lang.F("Otras cuentas de este equipo pueden cambiar la carpeta de datos de TweakLedger ({0}), y Windows no deja apartarla" +
                "{1}\n\nLo que hay en ella se ejecutaría como administrador, así que TweakLedger no la usa ni se abre.\n\n" +
                "Reinicia el equipo y vuelve a abrirlo. Si sigue igual, cambia el nombre de esta carpeta: {2}", lastReason, trouble != null ? Lang.F(": {0}", trouble) : ".", dir));
        }

        /// <summary>
        /// Trae a newDir lo que falte de las otras. Solo trabaja con las carpetas que recibe: la autoprueba le da las suyas.
        /// legacyDir es la de FrameForge y formerDir la de la versión 3.4.0; las dos pueden ser null.
        /// </summary>
        internal static LegacyResult Adopt(string legacyDir, string formerDir, string newDir, string aside, Func<UndoEntry, string> whyNot)
        {
            LegacyResult r = new LegacyResult();
            string note = Path.Combine(newDir, NoteName);
            Dictionary<string, string> last = ParseNote(File.Exists(note) ? File.ReadAllText(note, Encoding.UTF8) : "");

            // Carpetas de TweakLedger en las que podía escribir cualquiera, de la más reciente a la más antigua: la que se apartó en
            // este arranque (o en uno que se cortó antes de traer todo lo suyo) y la de la versión 3.4.0, que solo cuenta mientras
            // aquí no haya nada. Se deja de buscar en cuanto una trae algún cambio.
            bool interrupted = last["estado"] == Copying, empty = last["estado"] == "" && !File.Exists(Path.Combine(newDir, Journal));
            if (aside == null && interrupted && last["origen"].StartsWith(newDir + ProtectedFolder.AsideMark, StringComparison.OrdinalIgnoreCase))
                aside = last["origen"];
            List<string> ours = new List<string>();
            if (aside != null) ours.Add(aside);
            if (formerDir != null && Directory.Exists(formerDir) &&
                (aside != null || empty || (interrupted && string.Equals(last["origen"], formerDir, StringComparison.OrdinalIgnoreCase))))
                ours.Add(formerDir);
            foreach (string from in ours)
            {
                WriteNote(note, Copying, from, "");
                last = ParseNote(ReadText(from, NoteName));
                int had = r.Entries, refused = r.Refused;
                bool settings = Bring(from, newDir, AppInfo.Name, whyNot, r);
                // La apartada se cuenta siempre, porque ya no está donde estaba. La otra, solo si tenía algo.
                if (r.Aside == null && (from == aside || settings || r.Entries > had || r.Refused > refused || r.Unreadable)) r.Aside = from;
                Logger.Info("Traído de {0}: {1} cambios del diario ({2} sin reconocer)", from, r.Entries - had, r.Refused - refused);
                if (r.Entries > 0) break;
            }
            // Lo que la nota de aquella carpeta diga de FrameForge solo vale si allí estaba también el diario con lo suyo.
            if (ours.Count > 0 && (last["estado"] != Done || r.Entries == 0)) last = ParseNote("");

            string theirs = legacyDir == null ? "" : Print(Path.Combine(legacyDir, Journal));
            bool done = last["estado"] == Done;
            interrupted = last["estado"] == Copying;
            if (done || (!interrupted && File.Exists(Path.Combine(newDir, Journal))))
            {
                // Lo de FrameForge se trae una sola vez: a partir de ahí su carpeta, en la que puede escribir cualquiera, ya no cambia
                // este diario. Mezclar dos diarios, además, podría perder el valor original de algún ajuste.
                if (theirs.Length > 0 && theirs != last["diario"])
                {
                    r.Outcome = LegacyOutcome.Separate;
                    Logger.Warn("Hay cambios hechos con {0} que no están en este diario. Para revertirlos, abre {0} (su diario sigue en {1}).", AppInfo.LegacyName, legacyDir);
                }
                if (done && r.Outcome == LegacyOutcome.Nothing && r.Aside == null) return r;
            }
            else if (legacyDir != null && Directory.Exists(legacyDir))
            {
                WriteNote(note, Copying, legacyDir, "");
                int before = r.Entries, refused = r.Refused;
                bool settings = Bring(legacyDir, newDir, AppInfo.LegacyName, whyNot, r);
                if (r.Entries > before || settings) r.Outcome = LegacyOutcome.Copied;
                Logger.Info("Datos de {0} traídos de {1}: {2} cambios del diario ({3} sin reconocer){4}. Aquella carpeta queda como estaba.",
                    AppInfo.LegacyName, legacyDir, r.Entries - before, r.Refused - refused, settings ? " y los ajustes" : "");
            }
            WriteNote(note, Done, legacyDir ?? "", theirs);      // así se avisa una sola vez por cada cambio
            return r;
        }

        // ------------------------------------------------------------------ traer de una carpeta en la que podía escribir cualquiera

        /// <summary>Trae el registro, el diario y los ajustes. Devuelve si trajo los ajustes; lo demás queda en r.</summary>
        private static bool Bring(string from, string to, string name, Func<UndoEntry, string> whyNot, LegacyResult r)
        {
            BringLogs(from, to, name);      // antes de escribir nada en el de hoy
            BringJournal(from, to, whyNot, r);
            string target = Path.Combine(to, Settings);
            UserSettings s = File.Exists(target) ? null : ReadJson<UserSettings>(from, Settings);
            if (s == null) return false;
            // El permiso para cerrar programas sin preguntar no se hereda de un archivo que pudo escribir otro: se pide una vez más.
            if (s.Ui != null) s.Ui.Remove(UserSettings.BoostConfirmedKey);
            Json.WriteFile(target, s);
            return true;
        }

        private static void BringJournal(string from, string to, Func<UndoEntry, string> whyNot, LegacyResult r)
        {
            string target = Path.Combine(to, Journal);
            BackupStore mine = new BackupStore();
            if (File.Exists(Path.Combine(from, Journal)))
            {
                BackupStore theirs = ReadJson<BackupStore>(from, Journal) ?? ReadJson<BackupStore>(from, Journal + Previous);
                if (theirs == null || theirs.Entries == null) { r.Unreadable = true; r.Source = from; }
                else foreach (UndoEntry e in theirs.Entries)
                {
                    string why = e == null ? "está vacía" : mine.Entries.Count >= MaxEntries ? "hay demasiadas" : whyNot(e);
                    if (why == null && e.Kind == "file") why = BringCopy(e, from, to);
                    if (why != null)
                    {
                        r.Source = from;
                        if (++r.Refused <= 200) Logger.Warn("Del diario anterior no se trae {0}: {1}", e == null ? "una entrada" : OneLine(e.TweakId + " " + e.Kind + " " + e.Target + " " + e.Name), why);
                        continue;
                    }
                    string when;
                    if (theirs.Applied == null || !theirs.Applied.TryGetValue(e.TweakId, out when) || !IsDate(when)) when = IsDate(e.Timestamp) ? e.Timestamp : Fmt.Now();
                    if (!IsDate(e.Timestamp)) e.Timestamp = when;
                    mine.Entries.Add(e);
                    mine.Applied[e.TweakId] = when;
                }
            }
            r.Entries += mine.Entries.Count;
            if (mine.Entries.Count > 0) Json.WriteFile(target, mine);
            else File.Delete(target);       // lo que dejara un intento anterior que se cortó
        }

        /// <summary>Trae la copia de un archivo que guardó el diario y hace que la entrada apunte a ella. null si salió bien.</summary>
        private static string BringCopy(UndoEntry e, string from, string to)
        {
            // De la ruta anotada solo vale el nombre: las copias están siempre en la misma carpeta, y allí empiezan por el ajuste.
            string name = (e.Data ?? "").Substring((e.Data ?? "").LastIndexOf('\\') + 1);
            if (!name.StartsWith(e.TweakId + "-", StringComparison.OrdinalIgnoreCase) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return "no dice dónde está su copia";
            byte[] b;
            try { b = SafeFile.Read(from, Files + "\\" + name, MaxBytes); }
            catch (IOException) { throw; }
            catch (Exception ex) { return ex.Message; }
            if (b == null) return "falta su copia";
            string dir = Path.Combine(to, Files);
            Directory.CreateDirectory(dir);
            e.Data = Path.Combine(dir, name);
            File.WriteAllBytes(e.Data, b);
            return null;
        }

        /// <summary>El registro solo se consulta: lo que no se pueda traer se queda sin traer.</summary>
        private static void BringLogs(string from, string to, string name)
        {
            string was = name.ToLowerInvariant() + "-", now = AppInfo.Name.ToLowerInvariant() + "-", dir = Path.Combine(to, Logs);
            List<string> days = new List<string>();
            try
            {
                if (!Directory.Exists(Path.Combine(from, Logs))) return;
                foreach (string f in Directory.GetFiles(Path.Combine(from, Logs), was + "*.log"))
                {
                    string day = Path.GetFileName(f).Substring(was.Length);
                    if (Regex.IsMatch(day, @"\A\d{8}\.log\z")) days.Add(day);
                }
                Directory.CreateDirectory(dir);
            }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            days.Sort(StringComparer.Ordinal);
            for (int i = Math.Max(0, days.Count - MaxLogs); i < days.Count; i++)
            {
                try
                {
                    string target = Path.Combine(dir, now + days[i]);
                    byte[] b = File.Exists(target) ? null : SafeFile.Read(from, Logs + "\\" + was + days[i], MaxLogBytes);
                    if (b != null) File.WriteAllBytes(target, b);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (InvalidDataException) { }
            }
        }

        // ------------------------------------------------------------------ piezas

        private static string ReadText(string dir, string name)
        {
            try
            {
                byte[] b = SafeFile.Read(dir, name, MaxBytes);
                return b == null ? "" : Text(b);
            }
            catch (UnauthorizedAccessException) { return ""; }
            catch (InvalidDataException) { return ""; }
        }

        /// <summary>
        /// null si el archivo no está, o si no es un archivo normal o no se entiende (se anota por qué). Que otro programa lo tenga
        /// abierto es otra cosa, y pasajera: se lanza la excepción para volver a intentarlo.
        /// </summary>
        private static T ReadJson<T>(string dir, string name) where T : class
        {
            try
            {
                byte[] b = SafeFile.Read(dir, name, MaxBytes);
                return b == null ? null : Json.Deserialize<T>(Text(b));
            }
            catch (IOException) { throw; }
            catch (Exception ex)
            {
                Logger.Warn("No se puede usar {0} de {1}: {2}", name, dir, OneLine(ex.Message));
                return null;
            }
        }

        private static string Text(byte[] b)
        {
            using (StreamReader r = new StreamReader(new MemoryStream(b), Encoding.UTF8)) return r.ReadToEnd();
        }

        /// <summary>Un texto ajeno, en una sola línea y sin pasarse, para el registro.</summary>
        private static string OneLine(string s)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in s)
            {
                if (sb.Length == 300) return sb.Append('…').ToString();
                sb.Append(char.IsControl(c) ? ' ' : c);
            }
            return sb.ToString();
        }

        private static bool IsDate(string s)
        {
            DateTime d;
            return DateTime.TryParseExact(s, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d);
        }

        /// <summary>Fecha y tamaño de un archivo: basta para saber si cambió. Vacío si no existe.</summary>
        private static string Print(string file)
        {
            FileInfo f = new FileInfo(file);
            return f.Exists ? f.LastWriteTimeUtc.ToString("o", CultureInfo.InvariantCulture) + " " + f.Length.ToString(CultureInfo.InvariantCulture) : "";
        }

        private static Dictionary<string, string> ParseNote(string text)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            d["estado"] = d["origen"] = d["diario"] = "";
            foreach (string line in text.Split('\n'))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) d[line.Substring(0, eq)] = line.Substring(eq + 1).TrimEnd('\r');
            }
            return d;
        }

        private static void WriteNote(string path, string state, string from, string theirs)
        {
            File.WriteAllLines(path, new[]
            {
                "TweakLedger usa este archivo para no traer dos veces los datos de cuando se llamaba " + AppInfo.LegacyName + ".",
                "estado=" + state,
                "origen=" + from,
                "diario=" + theirs
            }, new UTF8Encoding(false));
        }
    }
}
