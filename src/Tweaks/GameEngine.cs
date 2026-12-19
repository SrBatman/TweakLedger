using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    /// <summary>
    /// Perfiles por juego: detecta los juegos conocidos y crea, para cada uno, sus ajustes (archivo de ajustes del juego, perfil
    /// del driver NVIDIA y prioridad de CPU). Reglas del archivo de ajustes: solo se cambian opciones que el menú del propio juego
    /// ofrece, solo si la clave ya está en el archivo, con el juego cerrado y guardando antes el valor anterior de cada una.
    /// </summary>
    public static class GameProfiles
    {
        /// <summary>Entrada del diario: una opción del archivo de ajustes de un juego. Target = archivo, Name = "sección|clave",
        /// Data = valor anterior, Extra = "formato;proceso1|proceso2".</summary>
        public const string ConfigKind = "gamecfg";
        /// <summary>Entrada del diario: un valor del perfil de NVIDIA de un juego. Target = ejecutable, Name = id del ajuste en
        /// hexadecimal, Existed = lo había fijado el usuario en ese perfil, Data = valor anterior.</summary>
        public const string NvAppKind = "nvapp";

        private static readonly object Sync = new object();
        private static List<GameDef> defs;
        private static readonly Dictionary<string, NvApi.AppProfile> nvCache = new Dictionary<string, NvApi.AppProfile>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Juegos que TweakLedger conoce, en el orden en que se muestran.</summary>
        public static List<GameDef> Defs
        {
            get
            {
                lock (Sync)
                {
                    if (defs == null) defs = GameDefs.Build();
                    return defs;
                }
            }
        }

        public static GameDef Def(string key)
        {
            foreach (GameDef d in Defs) if (string.Equals(d.Key, key, StringComparison.OrdinalIgnoreCase)) return d;
            return null;
        }

        /// <summary>Juego al que pertenece un proceso, o null.</summary>
        public static GameDef DefOfExe(string exe)
        {
            foreach (GameDef d in Defs)
                foreach (string x in d.Exes)
                    if (string.Equals(x, exe, StringComparison.OrdinalIgnoreCase)) return d;
            return null;
        }

        /// <summary>Procesos de todos los juegos conocidos.</summary>
        public static List<string> AllExes()
        {
            List<string> l = new List<string>();
            foreach (GameDef d in Defs) l.AddRange(d.Exes);
            return l;
        }

        /// <summary>Olvida lo leído del driver NVIDIA: la próxima consulta vuelve a preguntar. Se llama antes de cada lectura de estados.</summary>
        public static void Invalidate()
        {
            lock (Sync) nvCache.Clear();
        }

        // ------------------------------------------------------------------ detección

        public static List<GameInfo> Detect(GameLibrary lib)
        {
            List<GameInfo> l = new List<GameInfo>();
            foreach (GameDef d in Defs) l.Add(Locate(d, lib));
            return l;
        }

        private static string ExistingDir(string path)
        {
            try { return (!string.IsNullOrEmpty(path) && Directory.Exists(path)) ? path : null; } catch { return null; }
        }

        /// <summary>Archivo de ajustes del juego en este equipo, o null si todavía no existe.</summary>
        public static string ConfigOf(GameDef d, GameLibrary lib)
        {
            try { return d.FindConfig != null ? GameLibrary.IfFile(d.FindConfig(lib)) : null; }
            catch (Exception ex) { Logger.Warn("Ajustes de {0}: {1}", d.Name, ex.Message); return null; }
        }

        public static GameInfo Locate(GameDef d, GameLibrary lib)
        {
            GameInfo g = new GameInfo();
            g.Def = d;
            try
            {
                if (d.FindExe != null)
                {
                    string exe = GameLibrary.IfFile(d.FindExe(lib));
                    if (exe != null) { g.ExePath = exe; g.InstallDir = Path.GetDirectoryName(exe); }
                }
                if (g.InstallDir == null && d.FindInstall != null) g.InstallDir = ExistingDir(d.FindInstall(lib));
                if (g.InstallDir == null && d.SteamApp > 0) g.InstallDir = lib.SteamAppDir(d.SteamApp);
                if (g.ExePath == null && g.InstallDir != null)
                {
                    foreach (string rel in d.ExeInInstall)
                    {
                        string exe = GameLibrary.IfFile(Path.Combine(g.InstallDir, rel));
                        if (exe != null) { g.ExePath = exe; break; }
                    }
                }
                if (g.ExePath != null)
                {
                    // Los demás ejecutables del juego (uno por API gráfica) están en la misma carpeta que el principal.
                    string dir = Path.GetDirectoryName(g.ExePath);
                    foreach (string name in d.Exes)
                    {
                        string exe = GameLibrary.IfFile(Path.Combine(dir, name));
                        if (exe != null && !g.ExePaths.Contains(exe)) g.ExePaths.Add(exe);
                    }
                    if (!g.ExePaths.Contains(g.ExePath)) g.ExePaths.Insert(0, g.ExePath);
                }
                if (g.InstallDir != null)
                {
                    // La carpeta raíz que indica el juego solo vale si de verdad contiene lo que se detectó.
                    string root = d.FindRoot != null ? ExistingDir(d.FindRoot(lib)) : null;
                    g.RootDir = (root != null && GameUninstall.Inside(g.InstallDir, root)) ? GameUninstall.NormDir(root) : g.InstallDir;
                }
            }
            catch (Exception ex) { Logger.Warn("Detectar {0}: {1}", d.Name, ex.Message); }
            g.ConfigFile = ConfigOf(d, lib);
            // Con lanzadores que TweakLedger no sabe leer (o juegos movidos de carpeta), que exista el archivo de ajustes ya indica
            // que el juego se usa aquí. Salvo que el usuario lo desinstalara desde TweakLedger: ese archivo es lo que suele quedar.
            g.Installed = g.InstallDir != null || (g.ConfigFile != null && !lib.Gone.Contains(d.Key));
            return g;
        }

        // ------------------------------------------------------------------ ajustes de cada juego

        /// <summary>Ajustes de todos los juegos conocidos (los de un juego que no está instalado quedan como no disponibles).</summary>
        public static List<Tweak> Tweaks(CatalogEnv env)
        {
            List<Tweak> l = new List<Tweak>();
            foreach (GameInfo g in env.Games)
            {
                GameDef d = g.Def;
                if (d.Settings.Length > 0) l.Add(ConfigTweak(g, env.Library, "game-" + d.Key + "-config", env.Hw != null && env.Hw.HasNvidia));
                l.Add(NvidiaTweak(env.Hw, g, "game-" + d.Key + "-nvidia"));
                l.Add(FullscreenOpt.Tweak(g, env.Library, "game-" + d.Key + "-fso", env.Hw != null ? env.Hw.OsBuild : 0));
                Tweak p = Catalog.GamePriority("prio-" + d.Key, d.Name, d.Exes, g.Installed, d.PriorityRisk, d.PriorityNote);
                p.Game = d.Key;
                p.Short = "Prioridad alta de CPU";
                if (p.Summary == null) p.Summary = "Beneficio no demostrado. Puede quitar tiempo a los hilos de audio y de entrada.";
                l.Add(p);
            }
            return l;
        }

        private static ConfigDoc TryLoad(string file, ConfigFormat format)
        {
            try { return ConfigDoc.Load(file, format); }
            catch (Exception ex) { Logger.Warn("No se pudo leer {0}: {1}", file, ex.Message); return null; }
        }

        private static string Lower(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            int end = s.IndexOf(' ');
            if (end < 0) end = s.Length;
            for (int i = 1; i < end; i++) if (char.IsUpper(s[i])) return s;   // siglas y marcas: NVIDIA, VSync, FidelityFX
            return char.ToLowerInvariant(s[0]) + s.Substring(1);
        }

        /// <summary>
        /// Ajuste que edita el archivo de ajustes de un juego. Público para que la autoprueba lo ejercite con un juego inventado
        /// en una carpeta temporal.
        /// </summary>
        /// <param name="nvidia">El equipo tiene una gráfica NVIDIA: las opciones que solo existen con ella (Reflex) se tocan.</param>
        public static Tweak ConfigTweak(GameInfo g, GameLibrary lib, string id, bool nvidia)
        {
            GameDef d = g.Def;
            Tweak t = new Tweak();
            t.Id = id;
            t.Category = Catalog.CatJuegos;
            t.Game = d.Key;
            t.Name = d.Name + ": ajustes competitivos";
            t.Short = "Ajustes competitivos del juego";
            List<string> what = new List<string>();
            foreach (GameSetting s in d.Settings) what.Add(Lower(s.Label) + " (" + Lower(s.NameOf(s.Want)) + ")");
            t.Summary = "Pone en el archivo de ajustes del juego las opciones que más pesan en FPS y latencia. Cierra el juego antes.";
            t.Description = "Cambia en el archivo de ajustes de " + d.Name + " estas opciones: " + string.Join(", ", what.ToArray()) + ". " +
                "Son opciones que el propio menú del juego ofrece; TweakLedger solo toca las que ya están en el archivo, no añade ninguna y deja el resto igual. " +
                "Antes guarda una copia completa del archivo y el valor anterior de cada opción, así que al revertir cada una vuelve a como estaba. " +
                "Cierra el juego antes de aplicar o revertir: al salir, el juego vuelve a escribir su archivo." +
                (d.ConfigNote.Length > 0 ? " " + d.ConfigNote : "") +
                (d.Untested ? " Este perfil todavía no se ha probado en una instalación real de " + d.Name + ": mira en el juego que todo quedó como esperas." : "");
            t.Risk = Risk.Moderado;
            t.Impact = "Medio";
            t.NeedsClosed = d.Exes;
            t.NoDrift = true;
            Func<string> file = () =>
            {
                string f = ConfigOf(d, lib);
                if (f != null) g.ConfigFile = f;
                return f;
            };
            t.Unavailable = () =>
            {
                if (!g.Installed) return d.Name + " no está instalado";
                string f = file();
                if (f == null) return "no se encontró el archivo de ajustes de " + d.Name + " (abre el juego una vez y ciérralo)";
                ConfigDoc doc = TryLoad(f, d.Format);
                if (doc == null) return "no se pudo leer el archivo de ajustes de " + d.Name;
                foreach (GameSetting s in d.Settings) if (s.Applies(doc, nvidia)) return null;
                return "el archivo de ajustes de " + d.Name + " no tiene ninguna de las opciones que TweakLedger conoce (el juego pudo cambiar su formato)";
            };
            t.Check = () =>
            {
                string f = file();
                ConfigDoc doc = f != null ? TryLoad(f, d.Format) : null;
                if (doc == null) return TweakState.Unknown;
                int present = 0, ok = 0;
                foreach (GameSetting s in d.Settings)
                {
                    if (!s.Applies(doc, nvidia)) continue;
                    present++;
                    if (s.Ok(doc.Get(s.Section, s.Key))) ok++;
                }
                if (present == 0) return TweakState.Unknown;
                if (ok == present) return TweakState.Applied;
                return ok > 0 ? TweakState.Partial : TweakState.NotApplied;
            };
            t.Preview = () =>
            {
                List<string[]> rows = new List<string[]>();
                string f = file();
                ConfigDoc doc = f != null ? TryLoad(f, d.Format) : null;
                if (doc == null) return rows;
                foreach (GameSetting s in d.Settings)
                {
                    if (!s.Applies(doc, nvidia)) continue;
                    string cur = doc.Get(s.Section, s.Key);
                    rows.Add(new[] { s.Label, s.NameOf(cur), s.Ok(cur) ? null : s.NameOf(s.Want) });
                }
                return rows;
            };
            t.Apply = ctx =>
            {
                // Lo que impide empezar no es un error inesperado: se dice el motivo y no se toca ni se anota nada.
                string open = t.RunningBlocker();
                if (open != null) { ctx.Warn("{0}", d.Name + " está abierto: ciérralo y vuelve a aplicar."); return; }
                string f = file();
                if (f == null) { ctx.Warn("{0}", "no se encontró el archivo de ajustes de " + d.Name + "."); return; }
                string locked = ConfigDoc.WhyNotWritable(f);
                if (locked != null) { ctx.Warn("{0}", locked); return; }
                ConfigDoc doc = ConfigDoc.Load(f, d.Format);
                List<GameSetting> change = new List<GameSetting>();
                foreach (GameSetting s in d.Settings)
                {
                    string cur = doc.Get(s.Section, s.Key);
                    if (cur == null) { ctx.Log("{0}: la opción '{1}' no está en el archivo (no se añade)", d.Name, s.Label); continue; }
                    if (!s.Applies(doc, nvidia)) { ctx.Log("{0}: la opción '{1}' no rige en este equipo o con la calidad elegida en el juego (no se toca)", d.Name, s.Label); continue; }
                    if (!s.Ok(cur)) change.Add(s);
                }
                if (change.Count == 0) { ctx.Log("{0}: todas las opciones ya estaban así", d.Name); return; }
                string copy = SafetyCopy(ctx.TweakId, f);
                string extra = d.Format.ToString() + ";" + string.Join("|", d.Exes);
                foreach (GameSetting s in change)
                {
                    string cur = doc.Get(s.Section, s.Key);
                    // El valor anterior queda en el diario antes de guardar el archivo.
                    ctx.Record(ConfigKind, f, (s.Section ?? "") + "|" + s.Key, true, cur, extra);
                    doc.Set(s.Section, s.Key, s.Want);
                    ctx.Log("{0}: {1} -> {2}", s.Label, s.NameOf(cur), s.NameOf(s.Want));
                }
                doc.Save(f);
                ctx.Log("Guardado {0} (copia completa del original en {1})", f, copy);
            };
            return t;
        }

        /// <summary>Copia completa del archivo antes de editarlo. No es lo que se usa para revertir (eso va opción por opción): es un seguro.</summary>
        private static string SafetyCopy(string tweakId, string file)
        {
            try
            {
                Directory.CreateDirectory(AppInfo.FilesBackupDir);
                string copy = Path.Combine(AppInfo.FilesBackupDir,
                    tweakId + "-" + DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture) + "-" + Path.GetFileName(file));
                File.WriteAllBytes(copy, UserRights.Read(file));
                return copy;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("no se pudo guardar la copia de seguridad del archivo (" + ex.Message + "), así que no se cambió nada.");
            }
        }

        /// <summary>Devuelve una opción del archivo de un juego a su valor anterior. null si quedó bien; si no, el motivo.</summary>
        public static string RevertConfig(UndoEntry e)
        {
            string file = e.Target;
            if (string.IsNullOrEmpty(file) || !File.Exists(file))
            {
                Logger.Info("El archivo {0} ya no existe: no hay nada que devolver", file);
                return null;
            }
            string[] extra = (e.Extra ?? "").Split(';');
            ConfigFormat format;
            if (!Enum.TryParse<ConfigFormat>(extra[0], true, out format)) return "el diario no dice el formato de " + Path.GetFileName(file);
            if (extra.Length > 1)
            {
                foreach (string exe in extra[1].Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!Catalog.IsRunning(exe)) continue;
                    GameDef d = DefOfExe(exe);
                    return "cierra " + (d != null ? d.Name : Path.GetFileNameWithoutExtension(exe)) + " y vuelve a revertir (el juego vuelve a escribir sus ajustes al salir)";
                }
            }
            int bar = (e.Name ?? "").IndexOf('|');
            if (bar < 0) return "entrada del diario incompleta para " + Path.GetFileName(file);
            string section = e.Name.Substring(0, bar), key = e.Name.Substring(bar + 1);
            string locked = ConfigDoc.WhyNotWritable(file);
            if (locked != null) return locked;
            ConfigDoc doc = ConfigDoc.Load(file, format);
            if (!doc.Set(section.Length == 0 ? null : section, key, e.Data ?? ""))
            {
                Logger.Info("{0}: la opción {1} ya no está en el archivo; no hay nada que devolver", Path.GetFileName(file), key);
                return null;
            }
            if (doc.Dirty) doc.Save(file);
            return null;
        }

        // ------------------------------------------------------------------ perfil de NVIDIA de un juego

        /// <summary>Pares (ajuste, valor) del perfil competitivo de NVIDIA para un juego.</summary>
        public static readonly uint[] NvWanted =
        {
            GpuSettings.NvPowerMode, GpuSettings.NvPowerPreferMax,
            GpuSettings.NvTextureQuality, GpuSettings.NvTextureHighPerformance,
            GpuSettings.NvPreferredRefresh, GpuSettings.NvRefreshHighest
        };

        private static readonly uint[] NvIds = { GpuSettings.NvPowerMode, GpuSettings.NvTextureQuality, GpuSettings.NvPreferredRefresh };

        public static string NvLabel(uint id)
        {
            if (id == GpuSettings.NvPowerMode) return "Modo de energía";
            if (id == GpuSettings.NvTextureQuality) return "Filtrado de texturas";
            if (id == GpuSettings.NvPreferredRefresh) return "Frecuencia preferida";
            if (id == GpuSettings.NvLowLatencyCpl) return "Modo de latencia baja";
            if (id == GpuSettings.NvVsync) return "Sincronización vertical";
            if (id == GpuSettings.NvFrameLimiter) return "Límite de FPS";
            return "0x" + id.ToString("X8", CultureInfo.InvariantCulture);
        }

        /// <summary>Nombre de un valor tal como lo muestra el Panel de control de NVIDIA.</summary>
        public static string NvValueName(uint id, uint value)
        {
            if (id == GpuSettings.NvPowerMode)
            {
                switch (value)
                {
                    case 0: return "Adaptable";
                    case 1: return "Máximo rendimiento";
                    case 2: return "Lo decide el driver";
                    case 3: return "Rendimiento constante";
                    case 4: return "Mínimo consumo";
                    case 5: return "Normal";
                }
            }
            else if (id == GpuSettings.NvTextureQuality)
            {
                switch (value)
                {
                    case 0xFFFFFFF6: return "Alta calidad";
                    case 0: return "Calidad";
                    case 0xA: return "Rendimiento";
                    case 0x14: return "Alto rendimiento";
                }
            }
            else if (id == GpuSettings.NvPreferredRefresh)
            {
                switch (value)
                {
                    case 0: return "La que pida el juego";
                    case 1: return "La más alta";
                }
            }
            else if (id == GpuSettings.NvLowLatencyCpl)
            {
                switch (value)
                {
                    case 0: return "Desactivado";
                    case 1: return "Activado";
                    case 2: return "Ultra";
                }
            }
            else if (id == GpuSettings.NvVsync)
            {
                // Valores de NvApiDriverSettings.h (VSYNCMODE_*).
                switch (value)
                {
                    case 0x60925292: return "La decide el juego";
                    case 0x08416747: return "Desactivada";
                    case 0x47814940: return "Activada";
                    case 0x18888888: return "Rápida";
                    case 0x32610244: return "Mitad de la frecuencia";
                    case 0x71271021: return "Un tercio de la frecuencia";
                    case 0x13245256: return "Un cuarto de la frecuencia";
                }
            }
            else if (id == GpuSettings.NvFrameLimiter)
            {
                return value == 0 ? "Sin límite" : value.ToString(CultureInfo.InvariantCulture) + " FPS";
            }
            return "valor " + value.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Cómo tiene el driver de NVIDIA configurado un juego: lo que se enseña en su página.</summary>
        public sealed class NvView
        {
            /// <summary>El driver no respondió: el motivo.</summary>
            public string Error;
            /// <summary>Nombre del perfil del driver para el juego; null si el driver no trae ninguno.</summary>
            public string Profile;
            /// <summary>Filas (ajuste, valor vigente, de dónde sale ese valor).</summary>
            public List<string[]> Rows = new List<string[]>();
        }

        /// <summary>Ajustes del perfil que se enseñan: los tres que TweakLedger escribe y los tres que más se preguntan.</summary>
        private static readonly uint[] NvShown =
        {
            GpuSettings.NvPowerMode, GpuSettings.NvTextureQuality, GpuSettings.NvPreferredRefresh,
            GpuSettings.NvLowLatencyCpl, GpuSettings.NvVsync, GpuSettings.NvFrameLimiter
        };

        /// <summary>
        /// Lee, sin cambiar nada, el valor que rige para el juego en cada uno de esos ajustes y de dónde sale: del perfil del
        /// juego (puesto por el usuario o de fábrica), de la configuración global, o el valor por defecto del driver.
        /// </summary>
        public static NvView NvProfileView(GameDef d)
        {
            NvView v = new NvView();
            foreach (string exe in d.Exes)
            {
                NvApi.AppProfile p = NvApi.ReadApp(exe, NvShown);
                if (p.Error != null) { v.Error = p.Error; return v; }
                if (!p.Found) continue;
                v.Profile = p.Name;
                foreach (uint id in NvShown)
                {
                    uint cur;
                    if (p.Values.TryGetValue(id, out cur))
                    {
                        string from = p.Inherited.Contains(id) ? "Configuración global" : (p.UserSet.Contains(id) ? "Perfil del juego" : "De fábrica para este juego");
                        v.Rows.Add(new[] { NvLabel(id), NvValueName(id, cur), from });
                        continue;
                    }
                    // Nadie lo ha definido: rige el valor por defecto del driver, si el driver lo dice.
                    NvApi.SettingInfo info = NvApi.Describe(id);
                    v.Rows.Add(new[] { NvLabel(id), info.Default.HasValue ? NvValueName(id, info.Default.Value) : "Sin definir", "Valor por defecto del driver" });
                }
                return v;
            }
            return v;
        }

        private sealed class NvHit
        {
            public string Exe, Error;
            public NvApi.AppProfile Profile;
        }

        private static NvApi.AppProfile ReadProfile(string exe, bool fresh)
        {
            NvApi.AppProfile p;
            if (!fresh)
            {
                lock (Sync) { if (nvCache.TryGetValue(exe, out p)) return p; }
            }
            p = NvApi.ReadApp(exe, NvIds);
            if (p.Error == null) lock (Sync) { nvCache[exe] = p; }
            return p;
        }

        /// <summary>El perfil que el driver tiene para el juego: se prueba con cada uno de sus ejecutables hasta dar con uno.</summary>
        private static NvHit FindProfile(GameDef d, bool fresh)
        {
            NvHit hit = new NvHit();
            foreach (string exe in d.Exes)
            {
                NvApi.AppProfile p = ReadProfile(exe, fresh);
                if (p.Error != null) { hit.Error = p.Error; return hit; }
                if (p.Found) { hit.Exe = exe; hit.Profile = p; return hit; }
            }
            return hit;
        }

        public static Tweak NvidiaTweak(HardwareInfo hw, GameInfo g, string id)
        {
            GameDef d = g.Def;
            Tweak t = new Tweak();
            t.Id = id;
            t.Category = Catalog.CatJuegos;
            t.Game = d.Key;
            t.Name = d.Name + ": perfil de NVIDIA";
            t.Short = "Perfil de NVIDIA para este juego";
            t.Summary = "La gráfica rinde al máximo solo mientras este juego está abierto. El resto de programas no cambia.";
            t.Description = "Escribe tres valores en el perfil que el driver de NVIDIA ya trae para " + d.Name + " (el de «Configuración de programa» del Panel de control de NVIDIA). " +
                "Solo actúan mientras el juego está abierto: modo de energía en máximo rendimiento, para que la gráfica no baje de frecuencia en las escenas ligeras; " +
                "filtrado de texturas en alto rendimiento, que da algo más de FPS a cambio de un leve brillo en las texturas lejanas; y la frecuencia de actualización más alta del monitor. " +
                "Tu configuración global y los demás programas quedan como están. No crea ni borra perfiles, y al revertir vuelve el valor que había en cada uno. " +
                "Si el juego está abierto, lo nota la próxima vez que lo abras." +
                (hw != null && hw.IsLaptop ? " En un portátil, mientras juegas gasta más batería y calienta algo más." : "");
            t.Risk = Risk.Seguro;
            t.Impact = "Bajo";
            int n = NvWanted.Length / 2;
            t.Unavailable = () =>
            {
                if (!g.Installed) return d.Name + " no está instalado";
                string why = GpuSettings.NvWhyNot(hw, 0.0, NvWanted);
                if (why != null) return why;
                NvHit h = FindProfile(d, false);
                if (h.Error != null || h.Profile != null) return null;   // si no se pudo preguntar, el estado saldrá como "sin verificar"
                return "tu driver de NVIDIA no trae un perfil para " + d.Name + " (actualiza el driver)";
            };
            t.Check = () =>
            {
                NvHit h = FindProfile(d, false);
                if (h.Profile == null) return TweakState.Unknown;
                int ok = 0;
                for (int i = 0; i < n; i++)
                {
                    uint v;
                    if (h.Profile.Values.TryGetValue(NvWanted[2 * i], out v) && v == NvWanted[2 * i + 1]) ok++;
                }
                if (ok == n) return TweakState.Applied;
                return ok > 0 ? TweakState.Partial : TweakState.NotApplied;
            };
            t.Preview = () =>
            {
                List<string[]> rows = new List<string[]>();
                NvHit h = FindProfile(d, false);
                if (h.Profile == null) return rows;
                for (int i = 0; i < n; i++)
                {
                    uint sid = NvWanted[2 * i], want = NvWanted[2 * i + 1], cur;
                    bool has = h.Profile.Values.TryGetValue(sid, out cur);
                    rows.Add(new[] { NvLabel(sid), has ? NvValueName(sid, cur) : "Sin definir", (has && cur == want) ? null : NvValueName(sid, want) });
                }
                return rows;
            };
            t.Apply = ctx =>
            {
                NvHit h = FindProfile(d, true);
                if (h.Error != null) throw new InvalidOperationException("NVAPI: " + h.Error);
                if (h.Profile == null) { ctx.Warn("{0}", "el driver de NVIDIA no tiene un perfil para " + d.Name + "."); return; }
                try
                {
                    for (int i = 0; i < n; i++)
                    {
                        uint sid = NvWanted[2 * i], want = NvWanted[2 * i + 1], cur;
                        bool has = h.Profile.Values.TryGetValue(sid, out cur);
                        if (has && cur == want) continue;   // ya rige ese valor para el juego: nada que cambiar ni que anotar
                        ctx.Record(NvAppKind, h.Exe, sid.ToString("X8", CultureInfo.InvariantCulture), has && h.Profile.UserSet.Contains(sid),
                                   has ? cur.ToString(CultureInfo.InvariantCulture) : null, h.Profile.Name);
                        string err = NvApi.SetAppDword(h.Exe, sid, want);
                        if (err != null) ctx.Warn("NVIDIA, perfil '{0}': {1}", h.Profile.Name, err);
                        else ctx.Log("NVIDIA, perfil '{0}': {1} = {2}", h.Profile.Name, NvLabel(sid), NvValueName(sid, want));
                    }
                }
                finally { Invalidate(); }
            };
            return t;
        }

        /// <summary>Devuelve un valor del perfil de NVIDIA de un juego a como estaba. null si quedó bien; si no, el motivo.</summary>
        public static string RevertNvApp(UndoEntry e)
        {
            if (!NvApi.DriverPresent)
            {
                Logger.Info("El driver de NVIDIA ya no está instalado: no hay nada que devolver en {0}", e.Target);
                return null;
            }
            uint id = uint.Parse(e.Name, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            string err;
            try
            {
                err = (e.Existed && !string.IsNullOrEmpty(e.Data))
                    ? NvApi.SetAppDword(e.Target, id, uint.Parse(e.Data, CultureInfo.InvariantCulture))
                    : NvApi.RestoreAppDefault(e.Target, id);
            }
            finally { Invalidate(); }
            return err == null ? null : "NVIDIA, " + NvLabel(id) + " de " + e.Target + ": " + err;
        }
    }
}
