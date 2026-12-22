using System;
using System.Collections.Generic;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    /// <summary>Un servicio DNS público que se puede fijar en el adaptador de red.</summary>
    public sealed class DnsProvider
    {
        public readonly string Id, Name, Note;
        public readonly string[] V4, V6;

        public DnsProvider(string id, string name, string note, string[] v4, string[] v6)
        {
            Id = id; Name = name; Note = note; V4 = v4; V6 = v6;
        }
    }

    /// <summary>Servidores DNS fijados a mano en el adaptador activo (ninguno = automático, los da el router).</summary>
    public sealed class DnsState
    {
        public bool Found;                      // hay un adaptador de red activo
        public string Alias, Guid;
        public string[] V4 = new string[0];
        public string[] V6 = new string[0];
        /// <summary>null = automático; DnsTool.Custom = fijado a mano con otros servidores; o el Id de un proveedor.</summary>
        public string ProviderId;
    }

    /// <summary>
    /// Cambio del servidor DNS del adaptador activo. La primera vez que se cambia, lo que había queda anotado en el
    /// diario (como los comandos que lo restauran), así que se puede revertir desde Historial.
    /// </summary>
    public static class DnsTool
    {
        public const string TweakId = "user-dns";
        public const string Custom = "custom";
        public const string UndoKind = "netshcmd";

        public static readonly DnsProvider[] Providers =
        {
            new DnsProvider("cloudflare", "Cloudflare", "Suele ser el más rápido y está centrado en la privacidad.",
                new[] { "1.1.1.1", "1.0.0.1" }, new[] { "2606:4700:4700::1111", "2606:4700:4700::1001" }),
            new DnsProvider("google", "Google", "Muy estable, con servidores en todo el mundo.",
                new[] { "8.8.8.8", "8.8.4.4" }, new[] { "2001:4860:4860::8888", "2001:4860:4860::8844" }),
            new DnsProvider("quad9", "Quad9", "Bloquea dominios conocidos de malware y phishing.",
                new[] { "9.9.9.9", "149.112.112.112" }, new[] { "2620:fe::fe", "2620:fe::9" }),
            new DnsProvider("adguard", "AdGuard", "Bloquea anuncios y rastreadores en todo el PC. Alguna web puede fallar.",
                new[] { "94.140.14.14", "94.140.15.15" }, new[] { "2a10:50c0::ad1:ff", "2a10:50c0::ad2:ff" })
        };

        public static DnsProvider Find(string id)
        {
            foreach (DnsProvider p in Providers) if (p.Id == id) return p;
            return null;
        }

        private static string[] Split(string s)
        {
            if (string.IsNullOrEmpty(s)) return new string[0];
            return s.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>Lee la configuración actual. Solo lectura.</summary>
        public static DnsState Read()
        {
            DnsState st = new DnsState();
            NicInfo n = Nic.FindActive();
            if (n == null || string.IsNullOrEmpty(n.Guid) || string.IsNullOrEmpty(n.Name)) return st;
            st.Found = true;
            st.Alias = n.Name;
            st.Guid = n.Guid;
            st.V4 = Split(Reg.GetString("HKLM", @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + n.Guid, "NameServer"));
            st.V6 = Split(Reg.GetString("HKLM", @"SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters\Interfaces\" + n.Guid, "NameServer"));
            if (st.V4.Length == 0 && st.V6.Length == 0) return st;
            st.ProviderId = Custom;
            foreach (DnsProvider p in Providers)
                if (st.V4.Length > 0 && string.Equals(st.V4[0], p.V4[0], StringComparison.OrdinalIgnoreCase)) st.ProviderId = p.Id;
            return st;
        }

        /// <summary>Argumentos de netsh que dejan el adaptador con esos servidores (listas vacías = automático), en orden de ejecución.</summary>
        public static List<string> Commands(string alias, string[] v4, string[] v6)
        {
            List<string> l = new List<string>();
            string name = "name=\"" + alias.Replace("\"", "") + "\"";
            if (v4 == null || v4.Length == 0) l.Add("interface ipv4 set dnsservers " + name + " source=dhcp");
            else
            {
                l.Add("interface ipv4 set dnsservers " + name + " source=static address=" + v4[0] + " register=primary validate=no");
                for (int i = 1; i < v4.Length; i++) l.Add("interface ipv4 add dnsservers " + name + " address=" + v4[i] + " index=" + (i + 1) + " validate=no");
            }
            if (v6 == null || v6.Length == 0) l.Add("interface ipv6 set dnsservers " + name + " source=dhcp");
            else
            {
                l.Add("interface ipv6 set dnsservers " + name + " source=static address=" + v6[0] + " validate=no");
                for (int i = 1; i < v6.Length; i++) l.Add("interface ipv6 add dnsservers " + name + " address=" + v6[i] + " index=" + (i + 1) + " validate=no");
            }
            return l;
        }

        /// <summary>Los fallos de IPv6 no cuentan: el adaptador puede no tenerlo activo.</summary>
        public static bool IsOptional(string command)
        {
            return command != null && command.IndexOf(" ipv6 ", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool OriginalWasAutomatic()
        {
            List<UndoEntry> entries = Backup.EntriesFor(TweakId);
            if (entries.Count == 0) return false;
            foreach (UndoEntry e in entries)
                if ((e.Data ?? "").IndexOf("source=dhcp", StringComparison.OrdinalIgnoreCase) < 0) return false;
            return true;
        }

        /// <summary>
        /// Fija los servidores del proveedor en el adaptador activo; providerId null vuelve a automático.
        /// Devuelve null si salió bien, o el motivo del fallo.
        /// </summary>
        public static string Set(string providerId)
        {
            DnsProvider p = null;
            if (providerId != null)
            {
                p = Find(providerId);
                if (p == null) return "Servidor DNS desconocido.";
            }
            DnsState cur = Read();
            if (!cur.Found) return "No se encontró un adaptador de red activo.";

            Ctx ctx = new Ctx(TweakId);
            bool fresh = !Backup.HasEntries(TweakId);
            if (fresh)
            {
                // Solo la primera vez: así el diario conserva siempre lo que había antes de que TweakLedger tocara el DNS.
                // Revertir procesa las entradas de la última a la primera, por eso se anotan en orden inverso al de ejecución.
                List<string> restore = Commands(cur.Alias, cur.V4, cur.V6);
                for (int i = restore.Count - 1; i >= 0; i--)
                    ctx.Record(UndoKind, cur.Guid, "dns-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), true, restore[i], null);
            }

            string error = null;
            foreach (string cmd in Commands(cur.Alias, p == null ? null : p.V4, p == null ? null : p.V6))
            {
                ShellResult r = Shell.Run(Shell.Sys("netsh.exe"), cmd, 30000);
                if (r.Ok) Logger.Info("DNS: netsh {0}", cmd);
                else
                {
                    Logger.Warn("DNS: netsh {0} -> {1}", cmd, r.Combined.Trim());
                    if (!IsOptional(cmd) && error == null) error = r.Combined.Trim();
                }
            }
            Shell.Run(Shell.Sys("ipconfig.exe"), "/flushdns", 15000);

            if (error != null && fresh)
            {
                // No se pudo cambiar: se deshace lo que alcanzó a aplicarse y no queda nada anotado en el diario.
                Restorer.Revert(TweakId, null);
                return error;
            }

            if (error == null && p == null && OriginalWasAutomatic()) Backup.Forget(TweakId);   // volvió a como estaba: no queda nada que revertir
            else if (Backup.HasEntries(TweakId)) Backup.MarkApplied(TweakId);
            return error;
        }
    }

    /// <summary>Reparaciones estándar de Windows. No son ajustes: no se guardan en el diario ni se pueden deshacer.</summary>
    public static class RepairTools
    {
        /// <summary>
        /// DISM (repara la imagen de Windows) y después SFC (repara los archivos del sistema). Puede tardar media hora.
        /// Si cancel devuelve true se termina la herramienta en curso y no se sigue con la siguiente.
        /// </summary>
        public static bool SystemFiles(Action<string> progress, List<string> lines, Func<bool> cancel)
        {
            if (progress != null) progress("Comprobando la imagen de Windows (DISM)… Puede tardar 10 minutos o más.");
            ShellResult d = Shell.Run(Shell.Sys("Dism.exe"), "/Online /Cleanup-Image /RestoreHealth", 3600000, cancel);
            Logger.Info("DISM RestoreHealth: código {0}", d.ExitCode);
            if (d.ExitCode == Shell.Cancelled) { lines.Add("Detenido durante la comprobación de la imagen de Windows (DISM)."); return false; }
            lines.Add(d.ExitCode == 0 ? "DISM: la imagen de Windows está bien o se reparó." : Lang.F("DISM terminó con el código {0}.", d.ExitCode));

            if (progress != null) progress("Comprobando los archivos del sistema (SFC)… Puede tardar 10 minutos o más.");
            ShellResult s = Shell.Run(Shell.Sys("sfc.exe"), "/scannow", 3600000, cancel);
            Logger.Info("SFC scannow: código {0}", s.ExitCode);
            if (s.ExitCode == Shell.Cancelled) { lines.Add("Detenido durante la comprobación de archivos (SFC)."); return false; }
            lines.Add(s.ExitCode == 0 ? "SFC: terminó sin errores pendientes." : Lang.F("SFC terminó con el código {0}. El detalle está en C:\\Windows\\Logs\\CBS\\CBS.log.", s.ExitCode));
            return d.ExitCode == 0 && s.ExitCode == 0;
        }

        /// <summary>Reinicia Winsock y TCP/IP y vacía la caché DNS. Hace falta reiniciar Windows después.</summary>
        public static bool ResetNetwork(List<string> lines)
        {
            ShellResult w = Shell.Run(Shell.Sys("netsh.exe"), "winsock reset", 60000);
            Logger.Info("netsh winsock reset: código {0}", w.ExitCode);
            lines.Add(w.Ok ? "Winsock restablecido." : Lang.F("No se pudo restablecer Winsock (código {0}).", w.ExitCode));

            // "int ip reset" suele devolver 1 por una clave protegida aunque el resto se restablece: se informa, no se da por fallo.
            ShellResult i = Shell.Run(Shell.Sys("netsh.exe"), "int ip reset", 60000);
            Logger.Info("netsh int ip reset: código {0}", i.ExitCode);
            lines.Add(i.Ok ? "TCP/IP restablecido." : "TCP/IP restablecido en parte (Windows protege una de sus claves).");

            ShellResult f = Shell.Run(Shell.Sys("ipconfig.exe"), "/flushdns", 15000);
            lines.Add(f.Ok ? "Caché DNS vacía." : "No se pudo vaciar la caché DNS.");
            return w.Ok;
        }
    }

    /// <summary>Acceso directo a un panel clásico de Windows.</summary>
    public sealed class WindowsPanel
    {
        public readonly string Title, Exe, Args;
        public WindowsPanel(string title, string exe, string args) { Title = title; Exe = exe; Args = args; }
    }

    public static class WindowsPanels
    {
        public static readonly WindowsPanel[] Items =
        {
            new WindowsPanel("Panel de control", "control.exe", ""),
            new WindowsPanel("Conexiones de red", "control.exe", "ncpa.cpl"),
            new WindowsPanel("Opciones de energía", "control.exe", "powercfg.cpl"),
            new WindowsPanel("Sonido", "control.exe", "mmsys.cpl"),
            new WindowsPanel("Propiedades del mouse", "control.exe", "main.cpl"),
            new WindowsPanel("Propiedades del sistema", "control.exe", "sysdm.cpl"),
            new WindowsPanel("Programas y características", "control.exe", "appwiz.cpl"),
            new WindowsPanel("Dispositivos e impresoras", "control.exe", "printers"),
            new WindowsPanel("Firewall de Windows Defender", "control.exe", "firewall.cpl"),
            new WindowsPanel("Seguridad y mantenimiento", "control.exe", "wscui.cpl"),
            new WindowsPanel("Restaurar sistema", "rstrui.exe", ""),
            new WindowsPanel("Administración de equipos", "mmc.exe", "compmgmt.msc"),
            new WindowsPanel("Región", "control.exe", "intl.cpl"),
            new WindowsPanel("Fecha y hora", "control.exe", "timedate.cpl")
        };

        /// <summary>
        /// Abre el panel con los permisos normales del usuario, como desde el menú Inicio: el que necesita los de administrador los
        /// pide él. Con los de TweakLedger, todo lo que se abriera después desde esa ventana correría como administrador. Espera al
        /// Explorador, que puede tardar: no se llama desde el hilo de la ventana. Devuelve null o el error.
        /// </summary>
        public static string Open(WindowsPanel p)
        {
            // En la carpeta de Windows: ahí se buscan los que se piden por su nombre (.cpl y .msc).
            return Unelevated.Start(Shell.Sys(p.Exe), p.Args, Environment.SystemDirectory);
        }
    }
}
