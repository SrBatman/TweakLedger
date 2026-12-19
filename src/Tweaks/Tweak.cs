using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TweakLedger.Core;
using Microsoft.Win32;

namespace TweakLedger.Tweaks
{
    public enum Risk { Seguro, Moderado, Avanzado }

    public enum TweakState { Applied, NotApplied, Partial, Unknown, NotAvailable }

    /// <summary>Una optimizacion individual.</summary>
    public sealed class Tweak
    {
        public string Id;
        public string Category;
        public string Name;
        public string Description;
        public string Impact = "Medio";      // Alto / Medio / Bajo
        public Risk Risk = Risk.Seguro;
        public bool Recommended;
        public bool NeedsReboot;
        public Func<TweakState> Check;
        public Action<Ctx> Apply;
        public Action AfterRevert;
        /// <summary>Valores del registro que escribe, si los tiene en una lista. JournalGuard reconoce por ellos sus cambios en un diario.</summary>
        public IList<RegSet> Sets;
        /// <summary>Devuelve el motivo si NO esta disponible en este equipo (null = disponible).</summary>
        public Func<string> Unavailable;

        /// <summary>Juego al que pertenece (clave de GameDef). Estos ajustes se muestran en la página Juegos; null = ajuste general.</summary>
        public string Game;
        /// <summary>Título corto para la página Juegos, donde el nombre del juego ya está en la cabecera.</summary>
        public string Short;
        /// <summary>Beneficio en una línea para la fila del ajuste. Si falta se usa la primera frase de la descripción.</summary>
        public string Summary;
        /// <summary>
        /// Si deja de estar activo no se avisa en Inicio: el usuario puede cambiar esas opciones desde el menú del juego,
        /// y eso es una decisión suya, no algo que se haya deshecho solo.
        /// </summary>
        public bool NoDrift;
        /// <summary>Procesos que deben estar cerrados para aplicar o revertir (el juego sobrescribe sus ajustes al salir).</summary>
        public string[] NeedsClosed;
        /// <summary>Tabla "opción, ahora, después" para el detalle: qué cambiaría exactamente en este equipo.</summary>
        public Func<List<string[]>> Preview;
        /// <summary>
        /// No se lista en Optimizar ni cuenta para la puntuación: lo maneja un control de otra página (la casilla de inicio con
        /// Windows de Game Boost). Pasa por el diario igual que los demás, así que aparece en Historial y se puede revertir.
        /// </summary>
        public bool Hidden;

        /// <summary>Nombre del primero de esos procesos que está abierto, o null.</summary>
        public string RunningBlocker()
        {
            if (NeedsClosed == null) return null;
            foreach (string exe in NeedsClosed)
            {
                try
                {
                    System.Diagnostics.Process[] ps = System.Diagnostics.Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe));
                    bool running = ps.Length > 0;
                    foreach (System.Diagnostics.Process p in ps) p.Dispose();
                    if (running) return exe;
                }
                catch { }
            }
            return null;
        }

        public string UnavailableReason()
        {
            if (Unavailable == null) return null;
            try { return Unavailable(); } catch (Exception ex) { return ex.Message; }
        }

        public TweakState SafeCheck()
        {
            try
            {
                if (UnavailableReason() != null) return TweakState.NotAvailable;
                return Check == null ? TweakState.Unknown : Check();
            }
            catch { return TweakState.Unknown; }
        }

        public static string StateText(TweakState s)
        {
            switch (s)
            {
                case TweakState.Applied: return "Aplicado";
                case TweakState.NotApplied: return "Pendiente";
                case TweakState.Partial: return "Parcial";
                case TweakState.NotAvailable: return "No aplica";
                default: return "Desconocido";
            }
        }
    }

    /// <summary>Un valor de registro deseado.</summary>
    public sealed class RegSet
    {
        public string Hive, Path, Name;
        public object Value;
        public RegistryValueKind Kind;

        public RegSet(string hive, string path, string name, object value, RegistryValueKind kind)
        {
            Hive = hive; Path = path; Name = name; Value = value; Kind = kind;
        }

        public static RegSet D(string hive, string path, string name, uint value)
        {
            return new RegSet(hive, path, name, unchecked((int)value), RegistryValueKind.DWord);
        }

        public static RegSet S(string hive, string path, string name, string value)
        {
            return new RegSet(hive, path, name, value, RegistryValueKind.String);
        }

        public bool IsSet() { return Reg.Matches(Hive, Path, Name, Value, Kind); }

        public void ApplyTo(Ctx ctx) { ctx.SetValue(Hive, Path, Name, Value, Kind); }

        public static TweakState StateOf(IList<RegSet> sets)
        {
            int ok = 0;
            foreach (RegSet s in sets) if (s.IsSet()) ok++;
            if (ok == sets.Count) return TweakState.Applied;
            return ok == 0 ? TweakState.NotApplied : TweakState.Partial;
        }
    }

    public sealed class RunResult
    {
        public bool Ok;
        public bool Reboot;
        public List<string> Messages = new List<string>();
    }

    /// <summary>Aplica una optimizacion con manejo de errores y registro de respaldo.</summary>
    public static class TweakRunner
    {
        public static RunResult Apply(Tweak t)
        {
            RunResult rr = new RunResult();
            Ctx ctx = new Ctx(t.Id);
            Logger.Info("Aplicando: {0}", t.Name);
            try
            {
                string why = t.UnavailableReason();
                if (why != null)
                {
                    rr.Ok = true;
                    rr.Messages.Add(t.Name + ": no aplica (" + why + ")");
                    return rr;
                }
                t.Apply(ctx);
                rr.Ok = ctx.Warnings.Count == 0;
            }
            catch (Exception ex)
            {
                rr.Ok = false;
                ctx.Warn("Error inesperado: {0}", ex.Message);
            }
            if (Backup.HasEntries(t.Id)) Backup.MarkApplied(t.Id);
            rr.Reboot = ctx.RebootRequired || t.NeedsReboot;
            foreach (string w in ctx.Warnings) rr.Messages.Add(t.Name + ": " + w);
            return rr;
        }
    }

    /// <summary>Deshace las optimizaciones usando el diario de respaldo.</summary>
    public static class Restorer
    {
        public static RunResult Revert(string tweakId, Action afterRevert)
        {
            RunResult rr = new RunResult();
            List<UndoEntry> entries = Backup.EntriesFor(tweakId);
            List<UndoEntry> done = new List<UndoEntry>();
            Logger.Info("Revirtiendo: {0} ({1} cambios)", tweakId, entries.Count);
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                UndoEntry e = entries[i];
                try
                {
                    string err = RevertEntry(e);
                    if (err == null) done.Add(e);
                    else rr.Messages.Add(tweakId + ": " + err);
                }
                catch (Exception ex)
                {
                    rr.Messages.Add(tweakId + ": " + e.Kind + " " + e.Name + " -> " + ex.Message);
                }
            }
            Backup.RemoveEntries(tweakId, done, done.Count == entries.Count);
            if (afterRevert != null)
            {
                try { afterRevert(); } catch (Exception ex) { rr.Messages.Add(tweakId + ": " + ex.Message); }
            }
            foreach (string m in rr.Messages) Logger.Warn(m);
            rr.Ok = rr.Messages.Count == 0;
            return rr;
        }

        /// <summary>Devuelve null si se restauro bien, o el texto del error.</summary>
        private static string RevertEntry(UndoEntry e)
        {
            switch (e.Kind)
            {
                case "reg":
                    {
                        int s = e.Target.IndexOf('\\');
                        string hive = e.Target.Substring(0, s);
                        string path = e.Target.Substring(s + 1);
                        if (e.Existed)
                        {
                            RegistryValueKind kind = (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), e.ValueKind);
                            Reg.Set(hive, path, e.Name, Reg.Deserialize(e.Data, kind), kind);
                        }
                        else
                        {
                            Reg.DeleteValue(hive, path, e.Name);
                        }
                        return null;
                    }
                case "regkey":
                    {
                        if (e.Existed) return null;
                        int s = e.Target.IndexOf('\\');
                        string hive = e.Target.Substring(0, s);
                        string path = e.Target.Substring(s + 1);
                        using (RegistryKey root = Reg.OpenRoot(hive))
                        {
                            // Solo se borra si quedó vacía: otro ajuste o una preferencia puede haber escrito en la misma clave
                            // después de que este la creara, y esos valores no son suyos para borrarlos.
                            bool empty;
                            using (RegistryKey k = root.OpenSubKey(path))
                            {
                                if (k == null) return null;
                                empty = k.ValueCount == 0 && k.SubKeyCount == 0;
                            }
                            if (empty) root.DeleteSubKey(path, false);
                            else Logger.Info("Clave {0} conservada: todavía la usa otro ajuste", e.Target);
                        }
                        return null;
                    }
                case "service":
                    {
                        int start = int.Parse(e.Data, CultureInfo.InvariantCulture);
                        string mode = Services.ModeOf(start, e.Extra == "1");
                        if (mode == null) return null;
                        string err;
                        if (!Services.SetStart(e.Name, mode, out err)) return "servicio " + e.Name + ": " + err;
                        if (start == 2) Services.Start(e.Name);
                        return null;
                    }
                case "task":
                    {
                        string err;
                        if (!Tasks.SetEnabled(e.Name, e.Data == "True", out err)) return "tarea " + e.Name + ": " + err;
                        return null;
                    }
                case "bcd":
                    {
                        if (e.Existed)
                        {
                            ShellResult r = Bcd.Set(e.Name, e.Data);
                            return r.Ok ? null : "bcdedit " + e.Name + ": " + r.Combined.Trim();
                        }
                        Bcd.Delete(e.Name); // si no existe, bcdedit falla pero el estado ya es el original
                        return null;
                    }
                case "power":
                    {
                        // 1) volver al plan original (o a Equilibrado / Alto rendimiento si ya no existe)
                        bool activated = false;
                        foreach (string plan in new[] { e.Data, PowerPlans.Balanced, PowerPlans.HighPerformance })
                        {
                            if (string.IsNullOrEmpty(plan) || string.Equals(plan, e.Name, StringComparison.OrdinalIgnoreCase)) continue;
                            if (PowerPlans.Cfg("/setactive " + plan).Ok) { activated = true; break; }
                        }
                        if (!activated) return "no se pudo reactivar el plan de energía original";
                        // 2) solo entonces borrar el plan de TweakLedger
                        if (!string.IsNullOrEmpty(e.Name) && PowerPlans.Exists(e.Name))
                        {
                            ShellResult d = PowerPlans.Cfg("/delete " + e.Name);
                            if (!d.Ok) return "no se pudo borrar el plan TweakLedger: " + d.Combined.Trim();
                        }
                        return null;
                    }
                case "mmagent":
                    {
                        ShellResult r = Shell.PowerShell(e.Data == "True" ? "Enable-MMAgent -MemoryCompression" : "Disable-MMAgent -MemoryCompression", 120000);
                        return r.Ok ? null : "MMAgent: " + r.Error.Trim();
                    }
                case "nvdrs":
                    {
                        uint id = uint.Parse(e.Name, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                        string err = e.Existed
                            ? NvApi.SetGlobalDword(id, uint.Parse(e.Data, CultureInfo.InvariantCulture))
                            : NvApi.RestoreGlobalDefault(id);
                        return err == null ? null : "NVIDIA 0x" + e.Name + ": " + err;
                    }
                case "adlx":
                    {
                        // Función del driver AMD: Target es el ámbito de la gráfica ("discrete" o "any"), Name la función y Data su estado original.
                        if (!AdlxLoader.Present)
                        {
                            Logger.Info("El driver AMD ya no está instalado: no hay nada que devolver en {0}", e.Name);
                            return null;
                        }
                        List<KeyValuePair<string, bool>> change = new List<KeyValuePair<string, bool>>();
                        change.Add(new KeyValuePair<string, bool>(e.Name, e.Data == "1"));
                        AmdState s = Amd.Set(e.Target, change);
                        if (s.Error != null) return Amd.Label(e.Name) + ": " + s.Error;
                        string r;
                        s.Results.TryGetValue(e.Name, out r);
                        return (r == "ok" || r == "igual") ? null : Amd.Label(e.Name) + ": el driver no aplicó el cambio (" + (r ?? "sin respuesta") + ")";
                    }
                case "display":
                    {
                        string err;
                        if (!Displays.SetFrequency(e.Target, int.Parse(e.Data, CultureInfo.InvariantCulture), out err)) return "monitor " + e.Target + ": " + err;
                        return null;
                    }
                case "wmipower":
                    {
                        string err = DevicePower.SetAllowTurnOff(e.Target, e.Data == "True");
                        if (err == DevicePower.NotFound) return null; // dispositivo desconectado: Windows lo reinicia al reconectar
                        return err == null ? null : "energía de " + e.Target + ": " + err;
                    }
                case "file":
                    {
                        if (e.Existed)
                        {
                            if (string.IsNullOrEmpty(e.Data) || !File.Exists(e.Data)) return "no se encontró la copia de " + e.Target;
                            if (System.Diagnostics.Process.GetProcessesByName("FortniteClient-Win64-Shipping").Length > 0 &&
                                e.Target.IndexOf("FortniteGame", StringComparison.OrdinalIgnoreCase) >= 0)
                                return "cierra Fortnite y vuelve a revertir (el juego sobrescribe su configuración al salir)";
                            // Un archivo marcado como solo lectura no se pisa: se dice, y la entrada sigue en el diario para reintentar.
                            string whyLocked = File.Exists(e.Target) ? ConfigDoc.WhyNotWritable(e.Target) : null;
                            if (whyLocked != null) return whyLocked;
                            UserRights.Write(e.Target, File.ReadAllBytes(e.Data));
                        }
                        return null;
                    }
                case "spi":
                    {
                        uint setAction = uint.Parse(e.Name, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                        return Spi.Set(setAction, e.Data == "True") ? null : "no se pudo restaurar el efecto visual " + (e.Extra ?? e.Name);
                    }
                case "spianim":
                    {
                        return Spi.SetMinAnimate(e.Data == "True") ? null : "no se pudo restaurar la animación de minimizar/maximizar";
                    }
                case "hibernate":
                    {
                        ShellResult r = PowerPlans.Cfg("/hibernate " + (e.Data == "on" ? "on" : "off"));
                        return r.Ok ? null : "hibernación: " + r.Combined.Trim();
                    }
                case "netshcmd":
                    {
                        // Comando de netsh guardado tal cual (servidor DNS). Un fallo en IPv6 no cuenta: el adaptador puede no tenerlo activo.
                        ShellResult r = Shell.Run(Shell.Sys("netsh.exe"), e.Data ?? "", 30000);
                        if (r.Ok || DnsTool.IsOptional(e.Data)) return null;
                        return "netsh: " + r.Combined.Trim();
                    }
                case "nicrestart":
                    {
                        NicInfo n = Nic.FindActive();
                        if (n != null && string.Equals(n.Guid, e.Target, StringComparison.OrdinalIgnoreCase)) Nic.Restart(n);
                        return null;
                    }
                case BoostAuto.TaskKind:
                    {
                        // Una tarea programada que creó TweakLedger: deshacerla es borrarla. Solo hay dos posibles; ninguna otra es cosa suya.
                        if (e.Name != BoostAuto.TaskName && e.Name != BoostAuto.LegacyTaskName) return null;
                        string err;
                        return Tasks.Delete(e.Name, out err) ? null : "tarea " + e.Name + ": " + err;
                    }
                case BoostAuto.CopyKind:
                    {
                        // La copia que abría esa tarea. Si es el programa que está abierto se queda: quizá el usuario ya no tenga otro.
                        if (!InstalledCopy.Real.Remove()) Logger.Info("{0} se queda: es el TweakLedger que está abierto", InstalledCopy.Real.Exe);
                        return null;
                    }
                case GameProfiles.ConfigKind:
                    return GameProfiles.RevertConfig(e);
                case GameProfiles.NvAppKind:
                    return GameProfiles.RevertNvApp(e);
                case FullscreenOpt.Kind:
                    return FullscreenOpt.Revert(e);
                default:
                    return null;
            }
        }
    }
}
