using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Win32;

namespace TweakLedger.Core
{
    /// <summary>Una operacion de deshacer: guarda el estado ORIGINAL antes de modificarlo.</summary>
    public sealed class UndoEntry
    {
        public string TweakId { get; set; }
        public string Kind { get; set; }
        public string Target { get; set; }
        public string Name { get; set; }
        public bool Existed { get; set; }
        public string ValueKind { get; set; }
        public string Data { get; set; }
        public string Extra { get; set; }
        public string Timestamp { get; set; }
    }

    public sealed class BackupStore
    {
        public List<UndoEntry> Entries { get; set; }
        public Dictionary<string, string> Applied { get; set; }

        public BackupStore()
        {
            Entries = new List<UndoEntry>();
            Applied = new Dictionary<string, string>();
        }
    }

    /// <summary>Diario de respaldo persistente: backup.json en la carpeta de datos (AppInfo.DataDir).</summary>
    public static class Backup
    {
        private static readonly object Sync = new object();
        private static BackupStore store;

        private static BackupStore S
        {
            get
            {
                if (store == null) store = Load();
                return store;
            }
        }

        private static BackupStore TryRead(string path)
        {
            if (!File.Exists(path)) return null;
            BackupStore s = Json.Deserialize<BackupStore>(File.ReadAllText(path, Encoding.UTF8));
            if (s == null) return null;
            if (s.Entries == null) s.Entries = new List<UndoEntry>();
            if (s.Applied == null) s.Applied = new Dictionary<string, string>();
            return s;
        }

        private static BackupStore Load()
        {
            try
            {
                BackupStore s = TryRead(AppInfo.BackupFile);
                if (s != null) return s;
            }
            catch (Exception ex)
            {
                Logger.Error("backup.json dañado ({0}); se intenta la copia anterior backup.json.bak", ex.Message);
                try { File.Copy(AppInfo.BackupFile, AppInfo.BackupFile + ".corrupto-" + DateTime.Now.Ticks, true); } catch { }
                try
                {
                    BackupStore b = TryRead(AppInfo.BackupFile + ".bak");
                    if (b != null) return b;
                }
                catch (Exception ex2) { Logger.Error("backup.json.bak también dañado: {0}", ex2.Message); }
            }
            return new BackupStore();
        }

        private static void Save()
        {
            Json.WriteFile(AppInfo.BackupFile, S);
        }

        /// <summary>Guarda el original solo la primera vez (si se re-aplica no se pisa el valor original).</summary>
        public static void Record(UndoEntry e)
        {
            lock (Sync)
            {
                foreach (UndoEntry x in S.Entries)
                {
                    if (x.TweakId == e.TweakId && x.Kind == e.Kind &&
                        string.Equals(x.Target, e.Target, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(x.Name, e.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }
                }
                e.Timestamp = Fmt.Now();
                S.Entries.Add(e);
                // Se marca como aplicada YA: si el proceso muere a mitad, igual aparece en "Restaurar".
                if (!S.Applied.ContainsKey(e.TweakId)) S.Applied[e.TweakId] = e.Timestamp;
                Save();
            }
        }

        public static List<UndoEntry> EntriesFor(string tweakId)
        {
            lock (Sync)
            {
                List<UndoEntry> l = new List<UndoEntry>();
                foreach (UndoEntry x in S.Entries) if (x.TweakId == tweakId) l.Add(x);
                return l;
            }
        }

        public static void MarkApplied(string tweakId)
        {
            lock (Sync)
            {
                S.Applied[tweakId] = Fmt.Now();
                Save();
            }
        }

        public static void Forget(string tweakId)
        {
            lock (Sync)
            {
                S.Entries.RemoveAll(x => x.TweakId == tweakId);
                S.Applied.Remove(tweakId);
                Save();
            }
        }

        /// <summary>Elimina solo las entradas indicadas (las que se restauraron con exito).</summary>
        public static void RemoveEntries(string tweakId, List<UndoEntry> done, bool allDone)
        {
            lock (Sync)
            {
                foreach (UndoEntry d in done) S.Entries.Remove(d);
                if (allDone) S.Applied.Remove(tweakId);
                Save();
            }
        }

        public static Dictionary<string, string> AppliedTweaks()
        {
            lock (Sync) { return new Dictionary<string, string>(S.Applied); }
        }

        public static bool WasApplied(string tweakId)
        {
            lock (Sync) { return S.Applied.ContainsKey(tweakId); }
        }

        public static bool HasEntries(string tweakId)
        {
            lock (Sync)
            {
                foreach (UndoEntry x in S.Entries) if (x.TweakId == tweakId) return true;
                return false;
            }
        }
    }

    /// <summary>
    /// Contexto de aplicacion de una optimizacion: cada cambio pasa por aqui para que
    /// el valor original quede respaldado ANTES de modificarlo.
    /// </summary>
    public sealed class Ctx
    {
        public readonly string TweakId;
        public bool RebootRequired;
        public readonly List<string> Warnings = new List<string>();

        public Ctx(string tweakId) { TweakId = tweakId; }

        public void Log(string fmt, params object[] args)
        {
            string m = (args == null || args.Length == 0) ? fmt : string.Format(CultureInfo.InvariantCulture, fmt, args);
            Logger.Info("  [{0}] {1}", TweakId, m);
        }

        public void Warn(string fmt, params object[] args)
        {
            string m = (args == null || args.Length == 0) ? fmt : string.Format(CultureInfo.InvariantCulture, fmt, args);
            Warnings.Add(m);
            Logger.Warn("  [{0}] {1}", TweakId, m);
        }

        // ---------------- Registro ----------------
        public void SetValue(string hive, string path, string name, object value, RegistryValueKind kind)
        {
            RegistryValueKind ok;
            object orig = Reg.Get(hive, path, name, out ok);
            UndoEntry e = new UndoEntry();
            e.TweakId = TweakId;
            e.Kind = "reg";
            e.Target = hive + "\\" + path;
            e.Name = name;
            e.Existed = orig != null;
            e.ValueKind = orig != null ? ok.ToString() : null;
            e.Data = orig != null ? Reg.Serialize(orig, ok) : null;
            Backup.Record(e);
            Reg.Set(hive, path, name, value, kind);
        }

        public void SetDword(string hive, string path, string name, uint value)
        {
            SetValue(hive, path, name, unchecked((int)value), RegistryValueKind.DWord);
        }

        public void SetString(string hive, string path, string name, string value)
        {
            SetValue(hive, path, name, value, RegistryValueKind.String);
        }

        /// <summary>
        /// Si la clave NO existe, registra que TweakLedger la crea, para borrarla completa al revertir.
        /// Llamar ANTES de escribir valores en ella.
        /// </summary>
        public void TrackNewKey(string hive, string path)
        {
            bool? state = Reg.KeyState(hive, path);
            if (state == false) Record("regkey", hive + "\\" + path, "(clave)", false, null, null);
            // true (ya existia) o null (no se pudo comprobar): nunca se marca para borrar
        }

        // ---------------- Efectos visuales (SystemParametersInfo) ----------------
        public void SetSpi(SpiEffect effect, bool value)
        {
            bool? orig = Spi.Get(effect);
            if (!orig.HasValue) { Warn("No se pudo leer el efecto '{0}'", effect.Label); return; }
            if (orig.Value == value) return;
            Record("spi", effect.Get.ToString("X4", CultureInfo.InvariantCulture), effect.Set.ToString("X4", CultureInfo.InvariantCulture),
                   true, orig.Value ? "True" : "False", effect.Label);
            if (!Spi.Set(effect.Set, value)) Warn("No se pudo cambiar el efecto '{0}'", effect.Label);
            else Log("{0}: {1}", effect.Label, value ? "activado" : "desactivado");
        }

        public void SetMinAnimate(bool value)
        {
            bool? orig = Spi.GetMinAnimate();
            if (!orig.HasValue) { Warn("No se pudo leer la animación de minimizar/maximizar"); return; }
            if (orig.Value == value) return;
            Record("spianim", null, "MinAnimate", true, orig.Value ? "True" : "False", null);
            if (!Spi.SetMinAnimate(value)) Warn("No se pudo cambiar la animación de minimizar/maximizar");
            else Log("Animación al minimizar y maximizar: {0}", value ? "activada" : "desactivada");
        }

        public void DeleteValue(string hive, string path, string name)
        {
            RegistryValueKind ok;
            object orig = Reg.Get(hive, path, name, out ok);
            if (orig == null) return;
            UndoEntry e = new UndoEntry();
            e.TweakId = TweakId;
            e.Kind = "reg";
            e.Target = hive + "\\" + path;
            e.Name = name;
            e.Existed = true;
            e.ValueKind = ok.ToString();
            e.Data = Reg.Serialize(orig, ok);
            Backup.Record(e);
            Reg.DeleteValue(hive, path, name);
        }

        // ---------------- Servicios ----------------
        /// <summary>mode: auto | delayed-auto | demand | disabled.</summary>
        public bool SetService(string name, string mode, bool stopNow)
        {
            if (!Services.Exists(name))
            {
                Log("Servicio {0} no existe en este equipo (omitido)", name);
                return true;
            }
            int start = Services.GetStart(name);
            bool delayed = Services.IsDelayed(name);
            UndoEntry e = new UndoEntry();
            e.TweakId = TweakId;
            e.Kind = "service";
            e.Name = name;
            e.Existed = true;
            e.Data = start.ToString(CultureInfo.InvariantCulture);
            e.Extra = delayed ? "1" : "0";
            Backup.Record(e);
            string err;
            if (!Services.SetStart(name, mode, out err))
            {
                Warn("No se pudo cambiar el servicio {0}: {1}", name, err);
                return false;
            }
            Log("Servicio {0}: {1} -> {2}", name, Services.Describe(start, delayed), mode);
            if (stopNow) Services.Stop(name);
            return true;
        }

        // ---------------- Tareas programadas ----------------
        public void SetTask(string path, bool enabled)
        {
            bool? cur = Tasks.IsEnabled(path);
            if (!cur.HasValue)
            {
                Log("Tarea {0} no existe (omitida)", path);
                return;
            }
            if (cur.Value == enabled) return;
            UndoEntry e = new UndoEntry();
            e.TweakId = TweakId;
            e.Kind = "task";
            e.Name = path;
            e.Existed = true;
            e.Data = cur.Value ? "True" : "False";
            Backup.Record(e);
            string err;
            if (!Tasks.SetEnabled(path, enabled, out err)) Warn("No se pudo cambiar la tarea {0}: {1}", path, err);
            else Log("Tarea {0} -> {1}", path, enabled ? "habilitada" : "deshabilitada");
        }

        // ---------------- BCD ----------------
        public void BcdSet(string name, string value)
        {
            bool ok;
            Dictionary<string, string> cur = Bcd.Current(out ok);
            if (!ok) { Warn("No se pudo leer BCD (bcdedit)"); return; }
            string orig;
            bool existed = cur.TryGetValue(name, out orig);
            UndoEntry e = new UndoEntry();
            e.TweakId = TweakId;
            e.Kind = "bcd";
            e.Name = name;
            e.Existed = existed;
            e.Data = existed ? (Bcd.IsYes(orig) ? "yes" : (orig.Trim().ToLowerInvariant() == "no" ? "no" : orig.Trim())) : null;
            Backup.Record(e);
            ShellResult r = Bcd.Set(name, value);
            if (!r.Ok) Warn("bcdedit /set {0} {1} fallo: {2}", name, value, r.Combined.Trim());
            else { Log("BCD {0} = {1}", name, value); RebootRequired = true; }
        }

        public void BcdDelete(string name)
        {
            bool ok;
            Dictionary<string, string> cur = Bcd.Current(out ok);
            if (!ok) { Warn("No se pudo leer BCD (bcdedit)"); return; }
            string orig;
            if (!cur.TryGetValue(name, out orig)) return;
            UndoEntry e = new UndoEntry();
            e.TweakId = TweakId;
            e.Kind = "bcd";
            e.Name = name;
            e.Existed = true;
            e.Data = Bcd.IsYes(orig) ? "yes" : (orig.Trim().ToLowerInvariant() == "no" ? "no" : orig.Trim());
            Backup.Record(e);
            ShellResult r = Bcd.Delete(name);
            if (!r.Ok) Warn("bcdedit /deletevalue {0} fallo: {1}", name, r.Combined.Trim());
            else { Log("BCD {0} eliminado (valor por defecto)", name); RebootRequired = true; }
        }

        // ---------------- Generico ----------------
        public void Record(string kind, string target, string name, bool existed, string data, string extra)
        {
            UndoEntry e = new UndoEntry();
            e.TweakId = TweakId;
            e.Kind = kind;
            e.Target = target;
            e.Name = name;
            e.Existed = existed;
            e.Data = data;
            e.Extra = extra;
            Backup.Record(e);
        }

        /// <summary>Copia de seguridad de un archivo antes de editarlo.</summary>
        public void BackupFile(string path)
        {
            bool existed = File.Exists(path);
            string copy = null;
            if (existed)
            {
                copy = Path.Combine(AppInfo.FilesBackupDir, TweakId + "-" + DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + "-" + Path.GetFileName(path));
                File.WriteAllBytes(copy, UserRights.Read(path));
            }
            Record("file", path, Path.GetFileName(path), existed, copy, null);
        }
    }
}
