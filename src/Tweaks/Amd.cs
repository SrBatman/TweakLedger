using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    /// <summary>
    /// Ajustes del driver AMD vistos desde la ventana. La ventana nunca carga la librería del driver: cada lectura y cada
    /// cambio los hace un proceso auxiliar (el mismo exe con --amd-helper) que devuelve el resultado en un archivo.
    /// </summary>
    public static class Amd
    {
        private static readonly object Sync = new object();
        private static AmdState cached;
        private static string cachedScope;

        /// <summary>Texto que acompaña a cada ajuste de AMD mientras nadie lo haya confirmado en hardware real.</summary>
        public const string Untested =
            "Función nueva: aún no se ha probado en una Radeon real. Cada cambio se comprueba leyéndolo de vuelta y queda anotado en Historial.";

        /// <summary>
        /// "discrete" si hay una Radeon dedicada; "any" si la gráfica con la que se juega es una AMD integrada;
        /// null si el equipo no tiene AMD o su AMD integrada no es la que usan los juegos.
        /// </summary>
        public static string Scope(HardwareInfo hw)
        {
            GpuInfo g = hw != null ? hw.Find(GpuInfo.Amd) : null;
            if (g == null) return null;
            if (!g.Integrated) return "discrete";
            return hw.MainGpu == g ? "any" : null;
        }

        /// <summary>Olvida lo leído: la siguiente consulta vuelve a preguntar al driver.</summary>
        public static void Invalidate()
        {
            lock (Sync) { cached = null; cachedScope = null; }
        }

        private static AmdState Fail(string why)
        {
            AmdState s = new AmdState();
            s.Error = why;
            return s;
        }

        private static AmdState RunHelper(string scope, string command, string extra)
        {
            // El resultado pasa por un archivo: con permisos de administrador, en la carpeta de datos, donde nadie más puede cambiarlo.
            string dir = AppInfo.CustomData || Elevation.IsAdmin() ? AppInfo.DataDir : Path.GetTempPath();
            string file = Path.Combine(dir, "tweakledger-amd-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                string exe = OwnExe.ToRun;
                string args = "--amd-helper \"" + file + "\" " + command + " " + scope + (string.IsNullOrEmpty(extra) ? "" : " " + extra) +
                              (AdlxLoader.Simulation == null ? "" : " " + AmdHelper.SimulationArg + " \"" + AdlxLoader.Simulation + "\"");
                ShellResult r = Shell.Run(exe, args, 30000);
                if (File.Exists(file)) return AmdState.Parse(File.ReadAllText(file, Encoding.UTF8));
                if (r.ExitCode == -1) return Fail("el driver no respondió a tiempo");
                if (r.ExitCode == -2) return Fail(Lang.F("no se pudo iniciar el proceso auxiliar: {0}", (r.Error ?? "").Trim()));
                return Fail(Lang.F("el proceso auxiliar terminó sin resultado (código {0})", r.ExitCode));
            }
            catch (Exception ex) { return Fail(ex.Message); }
            finally { try { File.Delete(file); } catch { } }
        }

        /// <summary>Estado de las funciones del driver para la gráfica de ese ámbito ("discrete" o "any"). Se recuerda hasta Invalidate.</summary>
        public static AmdState ReadScope(string scope)
        {
            if (scope == null) return Fail("el equipo no tiene una gráfica AMD con la que se juegue");
            lock (Sync) { if (cached != null && cachedScope == scope) return cached; }
            AmdState s = AdlxLoader.Present ? RunHelper(scope, "read", null) : Fail("el driver no incluye la librería ADLX");
            lock (Sync) { cached = s; cachedScope = scope; }
            return s;
        }

        public static AmdState Read(HardwareInfo hw) { return ReadScope(Scope(hw)); }

        /// <summary>Pide al driver los cambios, en orden, y devuelve el estado posterior con el resultado de cada uno.</summary>
        public static AmdState Set(string scope, List<KeyValuePair<string, bool>> changes)
        {
            if (scope != "discrete" && scope != "any") return Fail("ámbito no válido");
            if (!AdlxLoader.Present) return Fail("el driver no incluye la librería ADLX");
            StringBuilder extra = new StringBuilder();
            foreach (KeyValuePair<string, bool> c in changes)
            {
                if (Adlx.Find(c.Key) == null) return Fail(Lang.F("función desconocida: {0}", c.Key));
                if (extra.Length > 0) extra.Append(' ');
                extra.Append(c.Key).Append('=').Append(c.Value ? '1' : '0');
            }
            Invalidate();
            AmdState s = RunHelper(scope, "set", extra.ToString());
            if (s.Error == null) lock (Sync) { cached = s; cachedScope = scope; }
            return s;
        }

        /// <summary>null si al menos una de esas funciones se puede usar en este equipo; si no, el motivo en una frase.</summary>
        public static string WhyNot(HardwareInfo hw, params string[] keys)
        {
            GpuInfo g = hw != null ? hw.Find(GpuInfo.Amd) : null;
            if (g == null) return "el equipo no tiene una gráfica AMD";
            string scope = Scope(hw);
            if (scope == null) return "la gráfica AMD de este equipo es la integrada y los juegos usan la dedicada";
            if (!AdlxLoader.Present) return "tu driver AMD no trae la librería ADLX (llegó con Adrenalin 23.2.1): actualiza el driver";
            AmdState s = ReadScope(scope);
            if (s.Error != null) return Lang.F("no se pudo consultar el driver AMD ({0})", s.Error);
            foreach (string k in keys)
            {
                AmdFeature f = s.Get(k);
                if (f != null && f.Supported) return null;
            }
            return keys.Length == 1 ? "tu gráfica o tu driver no admiten esta función" : "tu gráfica o tu driver no admiten ninguna de estas funciones";
        }

        /// <summary>Nombre para el usuario de una función ("Radeon Anti-Lag").</summary>
        public static string Label(string key)
        {
            AdlxFeatureDef d = Adlx.Find(key);
            return d != null ? d.Label : key;
        }
    }
}
