using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    /// <summary>
    /// Filtro para un diario que viene de una carpeta en la que podía escribir cualquiera: la de una versión anterior, o una de
    /// TweakLedger que hubo que apartar. Revertir hace con permisos de administrador lo que dice cada entrada, así que solo
    /// pasan las que TweakLedger pudo escribir: cada una ha de ser de un ajuste que hace ese cambio, en ese sitio y con un dato
    /// de los que ese ajuste pudo encontrar ahí. Lo que no se reconoce no se trae.
    ///
    /// Los casos son los de Restorer. Un ajuste hecho con RegTweak, o que rellene Tweak.Sets, ya cuenta; el que escriba de otra
    /// forma hay que añadirlo en Load.
    /// </summary>
    public static class JournalGuard
    {
        private static readonly Regex Control = new Regex(@"[\x00-\x1f\x7f]");
        private static readonly Regex Ascii = new Regex(@"\A[\x20-\x7e]*\z");
        private static readonly Regex TweakIds = new Regex(@"\A[a-z0-9][a-z0-9-]{0,63}\z");
        private static readonly Regex Guids = new Regex(@"\A\{?[0-9A-Fa-f]{8}-([0-9A-Fa-f]{4}-){3}[0-9A-Fa-f]{12}\}?\z");
        private static readonly Regex Uint = new Regex(@"\A[0-9]{1,10}\z");
        /// <summary>
        /// Un texto como los que hay en el registro donde escribe TweakLedger: números, palabras y pares "opción=valor;". No cabe
        /// nada con lo que se escriba una ruta, una orden o una variable.
        /// </summary>
        private static readonly Regex PlainText = new Regex(@"\A[A-Za-z0-9=;.,_&-]{0,200}\z");
        private static readonly Regex LocalFile = new Regex(@"\A[A-Za-z]:\\(?:(?!\.\.?\\)[^\\/:*?""<>|]+\\)*[^\\/:*?""<>|]+\z");
        private static readonly Regex Display = new Regex(@"\A\\\\\.\\DISPLAY[0-9]{1,3}\z");
        private static readonly Regex Hertz = new Regex(@"\A[1-9][0-9]{1,2}\z");

        private static readonly Regex NicClass = Key(@"HKLM\\SYSTEM\\CurrentControlSet\\Control\\Class\\\{4d36e972-e325-11ce-bfc1-08002be10318\}\\[0-9]{4}");
        private static readonly Regex MsiKey = Key(@"HKLM\\SYSTEM\\CurrentControlSet\\Enum\\([^\\]+\\[^\\]+\\[^\\]+)\\Device Parameters\\Interrupt Management\\MessageSignaledInterruptProperties");
        private const string GraphicsClass = "{4d36e968-e325-11ce-bfc1-08002be10318}", NetworkClass = "{4d36e972-e325-11ce-bfc1-08002be10318}";
        private const string DxKey = "HKCU\\" + Catalog.DxPrefsKey;

        private const string RareServicesId = "services-manual", GpuPrefId = "gpu-pref-games", MsiGpuId = "msi-gpu", MsiNicId = "msi-nic";
        /// <summary>En lugar de la clave de la tarjeta de red, que en cada equipo es otra.</summary>
        private const string AnyNic = "(tarjeta de red)";
        /// <summary>Separa las partes de lo que hace un ajuste. Ningún texto del diario lleva un salto de línea, así que dos cambios distintos nunca se confunden.</summary>
        private const string Sep = "\n";
        private const string Other = "ese ajuste no cambia eso, o no con ese dato", BadData = "el dato no es válido";

        private static readonly object Sync = new object();
        private static bool loaded;
        /// <summary>Lo que hace cada ajuste: "ajuste, tipo de cambio, dónde". En el registro, dónde es "clave, valor" o la clave que crea.</summary>
        private static readonly HashSet<string> writes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>Valores del registro ("clave, valor") que, si ya estaban, solo pudieron tener este texto.</summary>
        private static readonly Dictionary<string, string> texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static HashSet<string> thirdParty;
        private static GameLibrary library;

        private static Regex Key(string pattern)
        {
            return new Regex(@"\A(?:" + pattern + @")\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        /// <summary>null si ese ajuste de TweakLedger pudo escribir esa entrada; si no, el motivo.</summary>
        public static string WhyNot(UndoEntry e)
        {
            foreach (string s in new[] { e.TweakId, e.Kind, e.Target, e.Name, e.ValueKind, e.Data, e.Extra })
                if (s != null && (s.Length > 100000 || Control.IsMatch(s))) return "tiene un texto que no es normal";
            if (!TweakIds.IsMatch(e.TweakId ?? "")) return "no dice de qué ajuste es";
            Load();
            string id = e.TweakId, target = e.Target ?? "", name = e.Name ?? "", data = e.Data ?? "", extra = e.Extra ?? "";
            GameDef game;
            bool ok;
            switch (e.Kind)
            {
                case "reg": return Registry(e, target, name, data);
                case "regkey": ok = !e.Existed && Ascii.IsMatch(target) && (Does(e, target) || IsCard(id, MsiKey.Match(target))); break;
                case "service":
                    if (extra != "" && extra != "0" && extra != "1") return BadData;
                    // Se anota el inicio que tenía. De los poco usados solo se tocan los que estaban en automático.
                    if (Does(e, name)) ok = data == "2" || (id != RareServicesId && (data == "3" || data == "4"));
                    else ok = id == StartupManager.UserServicesTweakId && data == "2" && IsThirdParty(name);
                    break;
                // Las tareas, los efectos, la compresión de memoria, la hibernación y el ahorro de energía de un dispositivo solo
                // se apagan, y solo si estaban encendidos: eso es lo único que pudo quedar anotado.
                case "task": case "spi": ok = Does(e, name) && data == "True"; break;
                case "mmagent": case "spianim": ok = Does(e, "") && data == "True"; break;
                case "hibernate": ok = Does(e, "") && data == "on"; break;
                case "wmipower": ok = Does(e, "") && DevicePower.IsInputPath(target) && data == "True"; break;
                case "bcd":
                    // Windows escribe "Sí" o "No" en su idioma, y así se anota lo que no se reconoce.
                    ok = Does(e, name) && (!e.Existed || Regex.IsMatch(data, @"\A\p{L}{1,12}\z"));
                    break;
                case "power": ok = Does(e, "") && string.Equals(name, PowerPlans.TweakLedgerPlan, StringComparison.OrdinalIgnoreCase) && (data == "" || Guids.IsMatch(data)); break;
                case "nvdrs": ok = target == "global" && Does(e, name) && (Uint32(data) || (!e.Existed && data == "")); break;
                case "adlx": ok = (target == "discrete" || target == "any") && Does(e, name) && (data == "0" || data == "1"); break;
                case "display": ok = Does(e, "") && Display.IsMatch(target) && Hertz.IsMatch(data); break;
                case "file": ok = Does(e, "") && e.Existed && Same(target, GameLocator.FortniteIni()); break;
                case "netshcmd": return Does(e, "") ? Dns(data) : Other;
                case "nicrestart": ok = Does(e, "") && Guids.IsMatch(target); break;
                case BoostAuto.TaskKind: ok = Does(e, name); break;
                case BoostAuto.CopyKind: ok = Does(e, "") && Same(name, InstalledCopy.Real.Exe); break;
                case GameProfiles.ConfigKind:
                    // El archivo ha de ser el que TweakLedger editaría hoy para ese juego: ningún otro es cosa suya.
                    game = GameOf(id, "-config");
                    ok = game != null && IsSetting(game, name) && extra == game.Format + ";" + string.Join("|", game.Exes) &&
                         Same(target, GameProfiles.ConfigOf(game, library ?? (library = GameLibrary.Places()))) && data.Length <= 200 && data.IndexOf('"') < 0;
                    break;
                case GameProfiles.NvAppKind: ok = Does(e, target + Sep + name) && (Uint32(data) || data == ""); break;
                case FullscreenOpt.Kind:
                    game = GameOf(id, "-fso");
                    ok = game != null && Same(target, FullscreenOpt.Hive + "\\" + FullscreenOpt.LayersKey) && LocalFile.IsMatch(name) && IsProgram(game, name) &&
                         (extra == "" || extra == FullscreenOpt.Flag) && data.Length <= 200;
                    break;
                default: return "es un tipo de cambio que TweakLedger no hace";
            }
            return ok ? null : Other;
        }

        /// <summary>¿Hace ese ajuste un cambio de ese tipo ahí?</summary>
        private static bool Does(UndoEntry e, string where)
        {
            return writes.Contains(e.TweakId + Sep + e.Kind + Sep + where);
        }

        private static bool Same(string a, string b)
        {
            return b != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        // ------------------------------------------------------------------ registro

        private static string Registry(UndoEntry e, string key, string name, string data)
        {
            if (!Ascii.IsMatch(key)) return Other;
            Match msi = MsiKey.Match(key);
            bool ok, number = false;
            if (NicClass.IsMatch(key)) ok = number = Does(e, AnyNic + Sep + name);
            else if (msi.Success) ok = number = name == "MSISupported" && IsCard(e.TweakId, msi);
            else if (Same(key, DxKey) && LocalFile.IsMatch(name)) ok = e.TweakId == GpuPrefId && GameProfiles.DefOfExe(name.Substring(name.LastIndexOf('\\') + 1)) != null;
            else ok = Does(e, key + Sep + name);
            if (!ok) return "ese ajuste no cambia ese valor del registro";
            if (!e.Existed) return null;        // deshacerlo es borrar el valor
            if (number && !Uint.IsMatch(data)) return BadData;
            switch (e.ValueKind)
            {
                case "DWord": return Uint32(data) ? null : BadData;
                case "String": case "ExpandString":
                    string only;
                    return (texts.TryGetValue(key + Sep + name, out only) ? data == only : PlainText.IsMatch(data)) ? null : BadData;
                case "QWord": case "Binary":
                    try { Reg.Deserialize(data, (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), e.ValueKind)); return null; }
                    catch (SystemException) { return BadData; }
                default: return "el tipo del dato no es válido";
            }
        }

        private static bool Uint32(string s)
        {
            uint n;
            return uint.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n);
        }

        /// <summary>
        /// La clave de las interrupciones es la de una tarjeta gráfica (en su ajuste) o de red (en el suyo). El mismo cambio en
        /// otro dispositivo (el disco, por ejemplo) podría impedir que Windows arranque.
        /// </summary>
        private static bool IsCard(string id, Match msiKey)
        {
            string wanted = id == MsiGpuId ? GraphicsClass : id == MsiNicId ? NetworkClass : null;
            return wanted != null && msiKey.Success && Same(Reg.GetString("HKLM", @"SYSTEM\CurrentControlSet\Enum\" + msiKey.Groups[1].Value, "ClassGUID"), wanted);
        }

        // ------------------------------------------------------------------ lo que hace cada ajuste

        private static void Add(string id, string kind, params string[] where)
        {
            foreach (string w in where) writes.Add(id + Sep + kind + Sep + w);
        }

        private static void Values(string id, string key, params string[] names)
        {
            foreach (string n in names) Add(id, "reg", key + Sep + n);
            // Como hacen los ajustes: la clave de una directiva la crean ellos si falta, y al revertir se borra si quedó vacía.
            if (key.IndexOf(@"\Policies\", StringComparison.OrdinalIgnoreCase) >= 0) Add(id, "regkey", key);
        }

        private static void Nvidia(string id, params uint[] settings)
        {
            foreach (uint s in settings) Add(id, "nvdrs", s.ToString("X8", CultureInfo.InvariantCulture));
        }

        private static void Load()
        {
            lock (Sync)
            {
                if (loaded) return;

                // Lo que declaran los ajustes. Sin equipo y con un Windows posterior a todos, el catálogo los incluye aunque aquí no apliquen.
                CatalogEnv env = new CatalogEnv();
                env.Hw.OsBuild = int.MaxValue;
                foreach (Tweak t in Catalog.Build(env))
                    if (t.Sets != null) foreach (RegSet s in t.Sets) Values(t.Id, s.Hive + "\\" + s.Path, s.Name);
                foreach (Preference p in Preferences.All)
                    foreach (PrefValue v in p.Values) Values(p.JournalId, v.Hive + "\\" + v.Path, v.Name);

                // Lo que escriben a mano.
                Values("game-mode", @"HKCU\Software\Microsoft\GameBar", "AutoGameModeEnabled", "AllowAutoGameMode");
                Values("win-flip", DxKey, "DirectXUserGlobalSettings");
                Add("win-flip", "regkey", DxKey);
                Add(GpuPrefId, "regkey", DxKey);
                Values("animations-off", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting");
                Add("animations-off", "spianim", "");
                foreach (SpiEffect s in Spi.Animations) Add("animations-off", "spi", s.Set.ToString("X4", CultureInfo.InvariantCulture));
                foreach (SpiEffect s in Spi.Shadows) Add("effects-off", "spi", s.Set.ToString("X4", CultureInfo.InvariantCulture));
                Values("telemetry", @"HKLM\SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry");
                Add("telemetry", "service", "DiagTrack", "dmwappushservice");
                Add("telemetry", "task", Catalog.TelemetryTasks);
                Add("tasks-extra", "task", Catalog.JunkTasks);
                Add("services-extra", "service", "MapsBroker", "RetailDemo", "TrkWks");
                Add("wsearch", "service", "WSearch");
                Add("spooler", "service", "Spooler");
                Add(RareServicesId, "service", Catalog.RareServices);
                Values("wpbt-off", @"HKLM\SYSTEM\CurrentControlSet\Control\Session Manager", "DisableWpbtExecution");
                Add("wpbt-off", "service", Catalog.AsusStub);
                Add("brave-extras-off", "regkey", @"HKLM\SOFTWARE\Policies\BraveSoftware");
                Add("bcd-timers", "bcd", "useplatformclock", "useplatformtick");
                Add("bcd-dynamictick", "bcd", "disabledynamictick");
                Add("power-plan", "power", "");
                Add("mem-compression", "mmagent", "");
                Add("hibernate-off", "hibernate", "");
                Add("refresh-max", "display", "");
                Add("usb-power", "wmipower", "");
                Add("fortnite-ini", "file", "");
                Add(DnsTool.TweakId, "netshcmd", "");
                Add(BoostAuto.TweakId, BoostAuto.TaskKind, BoostAuto.TaskName, BoostAuto.LegacyTaskName);
                Add(BoostAuto.TweakId, BoostAuto.CopyKind, "");

                Add("nic-power", "nicrestart", "");
                Add("nic-power", "reg", AnyNic + Sep + "PnPCapabilities");
                foreach (string keyword in Catalog.NicPowerKeywords) Add("nic-power", "reg", AnyNic + Sep + keyword);
                Add("nic-intmod", "nicrestart", "");
                Add("nic-intmod", "reg", AnyNic + Sep + "*InterruptModeration");

                Nvidia("nv-shadercache", GpuSettings.NvShaderCache, GpuSettings.NvShaderCacheSize);
                Nvidia("nv-lowlatency", GpuSettings.NvPrerenderLimit, GpuSettings.NvLowLatencyCpl);
                Nvidia("nv-refresh", GpuSettings.NvPreferredRefresh);
                Nvidia("nv-texfilter", GpuSettings.NvTextureQuality);
                Nvidia("nv-power", GpuSettings.NvPowerMode);
                Add("amd-antilag", "adlx", "antilag", "chill");
                Add("amd-latency", "adlx", "chill", "esync", "frtc", "afmf");

                const string office = @"HKCU\Software\Policies\Microsoft\office";
                Add(Catalog.OfficeIdleId, "regkey", office, office + @"\common");
                Values(Catalog.OfficeIdleId, office + @"\common\clienttelemetry", "SendTelemetry");
                foreach (string id in new[] { Catalog.OfficeIdleId, Catalog.OfficeOffId })
                {
                    Add(id, "service", Office.ServiceName);
                    Add(id, "task", Catalog.OfficeIdleTasks);
                }
                Add(Catalog.OfficeOffId, "task", Catalog.OfficeOtherTasks);

                const string qos = @"HKLM\SOFTWARE\Policies\Microsoft\Windows\QoS", nla = @"HKLM\SYSTEM\CurrentControlSet\Services\Tcpip\QoS";
                Add("qos-games", "regkey", qos, nla);
                Values("qos-games", nla, "Do not use NLA");
                foreach (string app in new[] { AppInfo.Name, AppInfo.LegacyName })
                    foreach (string[] g in new[] { new[] { "Fortnite", Games.FortniteExe }, new[] { "Valorant", Games.ValorantExe } })
                    {
                        string key = qos + "\\" + app + "-" + g[0];
                        for (int i = 0; i < Catalog.QosPolicy.Length; i += 2)
                        {
                            Values("qos-games", key, Catalog.QosPolicy[i]);
                            // Una directiva que ya estaba solo vuelve con lo que pone el ajuste: con otro programa u otro límite sería otra.
                            texts[key + Sep + Catalog.QosPolicy[i]] = Catalog.QosPolicy[i + 1] ?? g[1];
                        }
                    }

                foreach (GameDef d in GameProfiles.Defs)
                    foreach (string exe in d.Exes)
                    {
                        string key = "HKLM\\" + Catalog.IFEO + "\\" + exe;
                        Add("prio-" + d.Key, "regkey", key, key + @"\PerfOptions");
                        Values("prio-" + d.Key, key + @"\PerfOptions", "CpuPriorityClass");
                        for (int i = 0; i < GameProfiles.NvWanted.Length; i += 2)
                            Add("game-" + d.Key + "-nvidia", GameProfiles.NvAppKind, exe + Sep + GameProfiles.NvWanted[i].ToString("X8", CultureInfo.InvariantCulture));
                    }
                loaded = true;
            }
        }

        // ------------------------------------------------------------------ lo demás

        /// <summary>
        /// Un servicio de otro programa, como los que se pasan a Manual desde Arranque. Uno de Windows no: los que trae apagados
        /// (el registro remoto, por ejemplo) lo están por seguridad. El de un programa que ya no está no hace nada.
        /// </summary>
        private static bool IsThirdParty(string name)
        {
            if (!Regex.IsMatch(name, @"\A[^""\\/]{1,256}\z")) return false;
            if (thirdParty == null)
            {
                thirdParty = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (ServiceItem s in StartupManager.ThirdPartyServices(true)) thirdParty.Add(s.Name);
            }
            return thirdParty.Contains(name) || !Services.Exists(name);
        }

        /// <summary>Una orden como las de DnsTool, para volver a automático o a un servidor de los que ofrece TweakLedger.</summary>
        private static string Dns(string command)
        {
            Match m = Regex.Match(command, "\\Ainterface ipv[46] (?:set|add) dnsservers name=\"([^\"]+)\" (?:source=dhcp|(?:source=static )?address=(\\S+) .*)\\z");
            if (!m.Success) return "no es una orden de TweakLedger";
            string[] servers = null;
            if (m.Groups[2].Success)
            {
                bool known = false;
                foreach (DnsProvider p in DnsTool.Providers)
                    known |= Array.IndexOf(p.V4, m.Groups[2].Value) >= 0 || Array.IndexOf(p.V6, m.Groups[2].Value) >= 0;
                if (!known) return "el servidor DNS " + m.Groups[2].Value + " no es de los que ofrece TweakLedger; ponlo a mano si es tuyo";
                servers = new string[8];
                for (int i = 0; i < servers.Length; i++) servers[i] = m.Groups[2].Value;
            }
            return DnsTool.Commands(m.Groups[1].Value, servers, servers).Contains(command) ? null : "no es una orden de TweakLedger";
        }

        /// <summary>El juego del ajuste "game-(juego)(final)", o null.</summary>
        private static GameDef GameOf(string id, string ending)
        {
            foreach (GameDef d in GameProfiles.Defs) if (id == "game-" + d.Key + ending) return d;
            return null;
        }

        /// <summary>Una opción de las que TweakLedger edita en el archivo de ese juego.</summary>
        private static bool IsSetting(GameDef d, string option)
        {
            foreach (GameSetting s in d.Settings) if ((s.Section ?? "") + "|" + s.Key == option) return true;
            return false;
        }

        /// <summary>Un programa de ese juego: uno de sus procesos, o de los otros en los que su estudio indica marcar la casilla.</summary>
        private static bool IsProgram(GameDef d, string path)
        {
            string exe = path.Substring(path.LastIndexOf('\\') + 1);
            foreach (string own in d.Exes) if (Same(exe, own)) return true;
            foreach (string also in d.FsoAlso) if (Same(exe, also.Substring(also.LastIndexOf('\\') + 1))) return true;
            return false;
        }
    }
}
