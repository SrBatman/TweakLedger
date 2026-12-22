using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Text;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    /// <summary>
    /// Decide cuándo activar y desactivar Game Boost solo. Es lógica pura: no mira procesos ni el reloj. Quien la usa le dice
    /// en cada paso qué juego hay abierto, si Game Boost está activo y qué hora es, y ella responde qué toca hacer ahora.
    ///  - Con un juego abierto durante StartDelay y Game Boost apagado: activar.
    ///  - Sin ningún juego durante StopDelay y Game Boost activo "en propiedad": desactivar. Lo está cuando lo activó el modo
    ///    automático o cuando hubo un juego abierto mientras estaba activo (aunque lo encendiera el usuario).
    ///  - Si el usuario lo desactiva a mano con el juego abierto, no se vuelve a activar hasta que cierre el juego.
    ///  - Tras un fallo se espera RetryDelay; al tercero seguido se deja de insistir.
    /// La respuesta no cambia el estado: si quien la usa no puede actuar ahora (hay otra tarea en curso), el siguiente paso
    /// vuelve a pedir lo mismo. Solo Activated, Deactivated y Failed lo cambian.
    /// </summary>
    public sealed class BoostAutoLogic
    {
        public enum Act { None, Activate, Deactivate }

        public TimeSpan StartDelay = TimeSpan.FromSeconds(3);
        public TimeSpan StopDelay = TimeSpan.FromSeconds(12);
        public TimeSpan RetryDelay = TimeSpan.FromSeconds(20);
        public int MaxFailures = 3;

        /// <summary>Game Boost está activo por el modo automático: se desactivará solo al cerrar el juego.</summary>
        public bool Owned;
        /// <summary>El usuario lo desactivó a mano con el juego abierto (o falló varias veces): no se reintenta hasta que cierre el juego.</summary>
        public bool Suppressed;
        /// <summary>Juego por el que está activo (nombre visible).</summary>
        public string Game;

        private DateTime seenSince = DateTime.MinValue, goneSince = DateTime.MinValue, notBefore = DateTime.MinValue;
        private int startFailures, stopFailures;

        public Act Tick(string game, bool active, DateTime now)
        {
            bool running = !string.IsNullOrEmpty(game);
            if (running)
            {
                goneSince = DateTime.MinValue;
                stopFailures = 0;
                if (seenSince == DateTime.MinValue) seenSince = now;
            }
            else
            {
                seenSince = DateTime.MinValue;
                if (goneSince == DateTime.MinValue) goneSince = now;
                Suppressed = false;       // el juego se cerró: la próxima vez vuelve a activarse solo
                startFailures = 0;
            }

            if (Owned && !active)
            {
                // Alguien lo desactivó a mano mientras el modo automático lo tenía activo.
                Owned = false;
                Game = null;
                if (running) Suppressed = true;
            }
            if (running && active && !Owned)
            {
                // Estaba activo (lo encendió el usuario) y hay un juego abierto: al cerrarlo se desactiva igual.
                Owned = true;
                Game = game;
            }

            if (now < notBefore) return Act.None;
            if (running)
            {
                if (active || Suppressed) return Act.None;
                return now - seenSince >= StartDelay ? Act.Activate : Act.None;
            }
            return active && Owned && now - goneSince >= StopDelay ? Act.Deactivate : Act.None;
        }

        public void Activated(string game)
        {
            Owned = true;
            Game = game;
            startFailures = 0;
        }

        public void Deactivated()
        {
            Owned = false;
            Game = null;
            stopFailures = 0;
        }

        /// <summary>La acción pedida no se pudo completar: se espera antes de reintentar y, tras varios fallos, se deja de insistir.</summary>
        public void Failed(Act what, DateTime now)
        {
            notBefore = now + RetryDelay;
            if (what == Act.Activate)
            {
                if (++startFailures >= MaxFailures) Suppressed = true;
            }
            else if (what == Act.Deactivate)
            {
                if (++stopFailures >= MaxFailures)
                {
                    // No se pudo desactivar: queda activo y en manos del usuario.
                    Owned = false;
                    Game = null;
                }
            }
        }
    }

    /// <summary>
    /// Lista de procesos en ejecución por la vía más barata: una instantánea del sistema, sin abrir ningún proceso.
    /// Es lo que consulta el modo automático cada pocos segundos, también mientras se juega.
    /// </summary>
    public static class ProcessSnapshot
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PROCESSENTRY32
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID;
            public uint cntThreads;
            public uint th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExeFile;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")]
        private static extern bool Process32First(IntPtr snapshot, ref PROCESSENTRY32 entry);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")]
        private static extern bool Process32Next(IntPtr snapshot, ref PROCESSENTRY32 entry);

        [DllImport("kernel32.dll")]
        private static extern bool ProcessIdToSessionId(uint processId, out uint sessionId);

        /// <summary>Nombre del ejecutable (con .exe) e identificador de cada proceso. Lista vacía si Windows no la entrega.</summary>
        public static List<KeyValuePair<string, int>> List()
        {
            List<KeyValuePair<string, int>> l = new List<KeyValuePair<string, int>>();
            IntPtr snap = CreateToolhelp32Snapshot(2 /* TH32CS_SNAPPROCESS */, 0);
            if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return l;
            try
            {
                PROCESSENTRY32 e = new PROCESSENTRY32();
                e.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32));
                if (!Process32First(snap, ref e)) return l;
                do
                {
                    if (!string.IsNullOrEmpty(e.szExeFile)) l.Add(new KeyValuePair<string, int>(e.szExeFile, unchecked((int)e.th32ProcessID)));
                    e.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32));
                }
                while (Process32Next(snap, ref e));
            }
            finally { Native.CloseHandle(snap); }
            return l;
        }

        /// <summary>False solo si se sabe que el proceso es de otra sesión de Windows (otro usuario con la sesión abierta).</summary>
        public static bool InSession(int pid, int session)
        {
            uint s;
            try { return !ProcessIdToSessionId(unchecked((uint)pid), out s) || (int)s == session; }
            catch { return true; }
        }
    }

    /// <summary>
    /// Game Boost automático: qué juegos lo disparan, cómo se detectan y la tarea de Windows que abre TweakLedger junto al
    /// reloj al iniciar sesión. La vigilancia en sí (temporizador e icono) vive en la ventana: aquí no hay hilos ni estado.
    /// </summary>
    public static class BoostAuto
    {
        public const string TweakId = "boost-autostart";
        /// <summary>Tipo de entrada del diario: una tarea programada que creó TweakLedger (al revertir se borra).</summary>
        public const string TaskKind = "logontask";
        /// <summary>Tipo de entrada del diario: la copia del programa que abre esa tarea (al revertir se borra; ver InstalledCopy).</summary>
        public const string CopyKind = "logoncopy";
        public const string TaskName = "TweakLedger Game Boost";
        /// <summary>La misma tarea creada por las versiones que se llamaban FrameForge: abre aquel ejecutable, así que sobra junto a la nueva.</summary>
        public const string LegacyTaskName = AppInfo.LegacyName + " Game Boost";
        public const string TrayArg = "--tray";
        public const string AutostartTitle = "Abrir TweakLedger al iniciar Windows";

        private static int session = -1;

        public static bool Enabled
        {
            get { lock (UserSettings.Gate) return UserSettings.Current.BoostAuto; }
        }

        public static void SetEnabled(bool on)
        {
            lock (UserSettings.Gate)
            {
                UserSettings s = UserSettings.Current;
                s.BoostAuto = on;
                if (!on)
                {
                    s.BoostAutoOwned = false;
                    s.BoostAutoGame = null;
                }
                s.Save();
            }
        }

        // ------------------------------------------------------------------ juegos que lo activan

        /// <summary>Juegos añadidos por el usuario (nombre del archivo, con .exe).</summary>
        public static List<string> CustomGames()
        {
            lock (UserSettings.Gate) return new List<string>(UserSettings.Current.BoostAutoGames);
        }

        /// <summary>Añade un juego por su ejecutable. Devuelve null si se añadió, o el motivo por el que no.</summary>
        public static string AddGame(string path)
        {
            string exe;
            try { exe = Path.GetFileName(path ?? ""); }
            catch { exe = ""; }
            if (string.IsNullOrEmpty(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return "Elige el archivo .exe del juego.";
            if (GameProfiles.DefOfExe(exe) != null) return "TweakLedger ya conoce ese juego.";
            if (Games.Protected.Contains(Path.GetFileNameWithoutExtension(exe))) return "Ese programa es parte de Windows, de un lanzador o de un anti-cheat, no un juego.";
            lock (UserSettings.Gate)
            {
                UserSettings s = UserSettings.Current;
                foreach (string g in s.BoostAutoGames) if (string.Equals(g, exe, StringComparison.OrdinalIgnoreCase)) return "Ese juego ya estaba en la lista.";
                s.BoostAutoGames.Add(exe);
                s.Save();
            }
            return null;
        }

        public static void RemoveGame(string exe)
        {
            lock (UserSettings.Gate)
            {
                UserSettings s = UserSettings.Current;
                if (s.BoostAutoGames.RemoveAll(g => string.Equals(g, exe, StringComparison.OrdinalIgnoreCase)) > 0) s.Save();
            }
        }

        /// <summary>El proceso (nombre sin .exe) es un juego que añadió el usuario.</summary>
        public static bool IsCustomGame(string processName)
        {
            if (string.IsNullOrEmpty(processName)) return false;
            lock (UserSettings.Gate)
            {
                foreach (string g in UserSettings.Current.BoostAutoGames)
                    if (string.Equals(Path.GetFileNameWithoutExtension(g), processName, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>Ejecutables que disparan el modo automático: los de todos los juegos conocidos (estén o no instalados) y los añadidos.</summary>
        public static HashSet<string> Watched()
        {
            HashSet<string> h = new HashSet<string>(GameProfiles.AllExes(), StringComparer.OrdinalIgnoreCase);
            foreach (string g in CustomGames()) h.Add(g);
            return h;
        }

        public static string DisplayName(string exe)
        {
            GameDef d = GameProfiles.DefOfExe(exe);
            return d != null ? d.Name : Path.GetFileNameWithoutExtension(exe);
        }

        /// <summary>Nombre visible del primer juego vigilado que está abierto en esta sesión de Windows, o null si no hay ninguno.</summary>
        public static string RunningGame()
        {
            return RunningGame(ProcessSnapshot.List());
        }

        public static string RunningGame(List<KeyValuePair<string, int>> processes)
        {
            if (session < 0)
            {
                try { using (Process me = Process.GetCurrentProcess()) session = me.SessionId; }
                catch { session = 0; }
            }
            HashSet<string> watched = Watched();
            foreach (KeyValuePair<string, int> p in processes)
            {
                if (!watched.Contains(p.Key)) continue;
                if (p.Value > 0 && !ProcessSnapshot.InSession(p.Value, session)) continue;
                return DisplayName(p.Key);
            }
            return null;
        }

        // ------------------------------------------------------------------ abrir con Windows (tarea programada)

        [DllImport("wtsapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool WTSQuerySessionInformationW(IntPtr server, int sessionId, int infoClass, out IntPtr buffer, out int bytes);

        [DllImport("wtsapi32.dll")]
        private static extern void WTSFreeMemory(IntPtr memory);

        /// <summary>Usuario que inició la sesión de Windows en la que corre TweakLedger, o null si no se pudo leer.</summary>
        public static string SessionUser()
        {
            try
            {
                IntPtr buf;
                int bytes;
                if (!WTSQuerySessionInformationW(IntPtr.Zero, -1 /* la sesión actual */, 5 /* WTSUserName */, out buf, out bytes) || buf == IntPtr.Zero) return null;
                try { return Marshal.PtrToStringUni(buf); }
                finally { WTSFreeMemory(buf); }
            }
            catch { return null; }
        }

        /// <summary>
        /// Definición de la tarea: al iniciar sesión ese usuario (30 s después, para no competir con el arranque), abre
        /// TweakLedger con --tray usando los permisos más altos de su cuenta, sin límite de tiempo y con prioridad normal.
        /// </summary>
        public static string TaskXml(string exePath, string userSid)
        {
            const string template = @"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo>
    <Author>TweakLedger</Author>
    <Description>Abre TweakLedger junto al reloj al iniciar sesión para activar Game Boost cuando se abre un juego. Se quita desactivando esa opción en TweakLedger.</Description>
  </RegistrationInfo>
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
      <UserId>{SID}</UserId>
      <Delay>PT30S</Delay>
    </LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id=""Author"">
      <UserId>{SID}</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>false</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings>
      <StopOnIdleEnd>false</StopOnIdleEnd>
      <RestartOnIdle>false</RestartOnIdle>
    </IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>5</Priority>
  </Settings>
  <Actions Context=""Author"">
    <Exec>
      <Command>""{EXE}""</Command>
      <Arguments>{ARG}</Arguments>
    </Exec>
  </Actions>
</Task>";
            return template.Replace("{SID}", SecurityElement.Escape(userSid ?? ""))
                           .Replace("{EXE}", SecurityElement.Escape(exePath ?? ""))
                           .Replace("{ARG}", TrayArg);
        }

        /// <summary>
        /// Lo que hay entre dos marcas de la definición de una tarea, tal como está escrito. El Programador de tareas la devuelve
        /// siempre con la misma forma, sin comentarios y con los «&lt;» del texto y de los atributos escritos como «&amp;lt;», así
        /// que hasta la cuenta una marca es una marca de verdad. Descodificado ya no: lo que llevara dentro un atributo pasaría
        /// por una. Por eso solo se descodifica el valor final.
        /// </summary>
        private static string Raw(string text, string open, string close)
        {
            if (text == null) return null;
            int a = text.IndexOf(open, StringComparison.OrdinalIgnoreCase);
            if (a < 0) return null;
            a += open.Length;
            int b = text.IndexOf(close, a, StringComparison.OrdinalIgnoreCase);
            return b < 0 ? null : text.Substring(a, b - a);
        }

        /// <summary>El valor que hay entre dos marcas, ya descodificado.</summary>
        private static string Between(string text, string open, string close)
        {
            string raw = Raw(text, open, close);
            return raw == null ? null : raw.Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"").Replace("&apos;", "'").Replace("&amp;", "&");
        }

        /// <summary>Programa que abre una tarea ya registrada (su XML), sin comillas. null si no tiene acción de programa.</summary>
        public static string CommandOf(string taskXml)
        {
            string c = Between(taskXml, "<Command>", "</Command>");
            return c == null ? null : c.Trim().Trim('"');
        }

        public static string ArgumentsOf(string taskXml)
        {
            return Between(taskXml, "<Arguments>", "</Arguments>") ?? "";
        }

        /// <summary>Cuenta con la que corre una tarea ya registrada (su identificador de seguridad), o null.</summary>
        public static string UserOf(string taskXml)
        {
            // El identificador que lleva delante (Principal id="...") es texto libre: puede decir lo que quiera quien registró la tarea.
            string user = Between(Raw(taskXml, "<Principals>", "</Principals>"), "<UserId>", "</UserId>");
            return user != null && user.StartsWith("S-1-", StringComparison.OrdinalIgnoreCase) ? user : null;
        }

        /// <summary>
        /// ¿Abre la copia protegida? Solo dice algo de una tarea propia (IsOwn): los datos libres de una tarea (Data) se devuelven
        /// tal cual y van antes que su programa, así que quien registre otra puede llevar escrito ahí el que quiera.
        /// </summary>
        private static bool OpensCopy(string taskXml)
        {
            return string.Equals(CommandOf(taskXml), InstalledCopy.Real.Exe, StringComparison.OrdinalIgnoreCase) &&
                   ArgumentsOf(taskXml).IndexOf(TrayArg, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// ¿Es de TweakLedger una tarea? La suya es la que se abre de verdad con permisos de administrador: pide el nivel más alto
        /// de permisos de su cuenta y esa cuenta es de administrador. Una así solo la registra quien ya tiene esos permisos: a una
        /// cuenta de administrador que no los ha pedido, Windows no se lo permite; y una cuenta normal puede pedir «el nivel más
        /// alto» para sí misma, pero el suyo son los permisos de siempre. Otra tarea con el mismo nombre no es de TweakLedger, y lo
        /// que diga no se sigue.
        /// </summary>
        /// <param name="asksHighest">Lo que dice Tasks.AsksHighest de esa tarea.</param>
        internal static bool IsOwn(bool? asksHighest, string taskXml)
        {
            return asksHighest == true && Elevation.IsAdministrator(UserOf(taskXml));
        }

        /// <summary>
        /// ¿Está ya la tarea como la dejaría esta versión? Lo está la de TweakLedger, habilitada, que abre su copia protegida para
        /// esa cuenta: las versiones anteriores abrían el programa donde estuviera. Esa no se toca (ver PutAutostart). Si una
        /// versión cambia algo más de la definición, aquí tiene que notarse.
        /// </summary>
        /// <param name="own">Lo que dice IsOwn de esa tarea.</param>
        /// <param name="enabled">Lo que dice Tasks.IsEnabled de esa tarea.</param>
        internal static bool IsCurrent(bool own, bool? enabled, string taskXml, string userSid)
        {
            return own && enabled == true && OpensCopy(taskXml) && string.Equals(UserOf(taskXml), userSid, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Nombre de la tarea de inicio que hizo TweakLedger, con el de hoy o con el de cuando se llamaba FrameForge; null si no hay.</summary>
        private static string OwnTask()
        {
            foreach (string name in new[] { TaskName, LegacyTaskName })
            {
                bool? highest = Tasks.AsksHighest(@"\" + name);
                if (highest == true && IsOwn(highest, Tasks.Xml(@"\" + name))) return name;
            }
            return null;
        }

        /// <summary>
        /// Aplicado = la tarea existe, está habilitada y abre la copia protegida. Parcial = existe pero está deshabilitada, abre otro
        /// archivo, falta la copia o es la tarea que dejó una versión llamada FrameForge.
        /// </summary>
        public static TweakState AutostartState()
        {
            string name = OwnTask();
            if (name != TaskName) return name == null ? TweakState.NotApplied : TweakState.Partial;
            return OpensCopy(Tasks.Xml(@"\" + TaskName)) && Tasks.IsEnabled(@"\" + TaskName) == true && InstalledCopy.Real.Trusted ? TweakState.Applied : TweakState.Partial;
        }

        /// <summary>
        /// Al abrir la ventana: si TweakLedger se abre con Windows, deja su copia en esta versión. También pasa a la copia una tarea de
        /// las que hacían las versiones anteriores, que abrían el programa en la carpeta donde estuviera. Si el usuario borró o
        /// deshabilitó la tarea por su cuenta, no se toca.
        ///
        /// Se decide por la tarea y no por el diario: la de una versión anterior abre con permisos de administrador un programa que
        /// está donde otros pueden cambiarlo, y hay que pasarla a la copia aunque su anotación no se haya podido traer.
        /// </summary>
        public static void RefreshAutostart()
        {
            try
            {
                string name = OwnTask();
                if (name == null || Tasks.IsEnabled(@"\" + name) != true) return;
                string xml = Tasks.Xml(@"\" + name);
                if (xml == null) return;
                if (name == TaskName && OpensCopy(xml) && !InstalledCopy.Real.Outdated) return;
                string user = UserOf(xml);      // sigue siendo la de la misma cuenta, aunque la ventana la abra otra
                if (user == null && WhyNoAutostart() != null) return;
                Ctx ctx = new Ctx(TweakId);
                ctx.Log("El inicio con Windows se pone al día");
                PutAutostart(ctx, user);
                if (ctx.Warnings.Count > 0) RefreshTrouble = ctx.Warnings;
            }
            catch (Exception ex)
            {
                Logger.Warn("No se pudo poner al día el inicio con Windows: {0}", ex.Message);
                RefreshTrouble = new List<string> { ex.Message };
            }
        }

        /// <summary>
        /// Lo que no salió bien en este arranque al poner al día el inicio con Windows, para que la ventana lo cuente: nadie ha
        /// pedido nada, y sin decirlo el usuario se enteraría el día que TweakLedger no se abriera. null si no falló nada.
        /// </summary>
        public static List<string> RefreshTrouble { get; private set; }

        private static void PutAutostart(Ctx ctx, string userSid)
        {
            if (userSid == null) using (WindowsIdentity me = WindowsIdentity.GetCurrent()) userSid = me.User.Value;
            InstalledCopy copy = InstalledCopy.Real;
            string old = Tasks.Xml(@"\" + TaskName);
            bool hadTask = IsOwn(Tasks.AsksHighest(@"\" + TaskName), old), hadCopy = File.Exists(copy.Exe), hadEntries = Backup.HasEntries(TweakId);
            // Se anota antes de hacerlo. La copia va primero porque se revierte en orden inverso: antes la tarea y después lo que abre.
            if (!hadCopy) ctx.Record(CopyKind, null, copy.Exe, false, null, null);
            ctx.Record(TaskKind, null, TaskName, false, null, null);
            string err = null, trouble = "No se pudo guardar la copia que abre la tarea de inicio: {0}";
            try
            {
                if (copy.Update()) ctx.Log("Copia de TweakLedger {0} guardada en {1}", AppInfo.Version, copy.Exe);
            }
            catch (IOException ex) { err = ex.Message; }
            catch (UnauthorizedAccessException ex) { err = ex.Message; }
            // La tarea de TweakLedger que ya abre esa copia para esta cuenta, y está habilitada, se deja como está: no hay nada que
            // cambiarle, y así no deja de abrirse con Windows porque algo falle al rehacerla. Cualquier otra cosa con ese nombre se
            // quita y la tarea se crea de nuevo, también la de una versión anterior, que cambiaba la que hubiera: cambiada seguiría
            // siendo la misma tarea, con los permisos que tuviera sobre ella quien la creó. Si otro programa pone una entre medias,
            // el registro falla en vez de quedarse con la suya.
            bool keep = IsCurrent(hadTask, Tasks.IsEnabled(@"\" + TaskName), old, userSid), removed = false, put = false;
            if (err == null)
            {
                if (keep) put = true;
                else
                {
                    trouble = "No se pudo quitar la que había para crear de nuevo la tarea de inicio: {0}";
                    removed = Tasks.Delete(TaskName, out err);
                    if (removed)
                    {
                        trouble = "No se pudo crear la tarea de inicio: {0}";
                        put = Tasks.Create(TaskName, TaskXml(copy.Exe, userSid), out err);
                    }
                }
            }
            if (put)
            {
                ctx.Log("Tarea '{0}' {1}: abre {2} {3} al iniciar sesión", TaskName, keep ? "sin cambios" : hadTask ? "creada de nuevo" : "creada", copy.Exe, TrayArg);
                if (!Tasks.Delete(LegacyTaskName, out err)) ctx.Warn("No se pudo quitar la tarea anterior '{0}': {1}", LegacyTaskName, err);
                return;
            }
            ctx.Warn(trouble, err);
            if (hadTask)
            {
                if (removed) ctx.Warn("La que había ya se había quitado para crearla de nuevo: TweakLedger no se abrirá con Windows hasta activarlo otra vez en Game Boost");
                return;
            }
            // No llegó a ponerse: no queda nada que deshacer.
            if (!hadEntries) Backup.Forget(TweakId);
            if (hadCopy) return;
            try { copy.Remove(); }
            catch (IOException ex) { ctx.Log("La copia {0} no se pudo quitar: {1}", copy.Exe, ex.Message); }
            catch (UnauthorizedAccessException ex) { ctx.Log("La copia {0} no se pudo quitar: {1}", copy.Exe, ex.Message); }
        }

        /// <summary>Motivo por el que este equipo o esta cuenta no puede abrir TweakLedger con Windows, o null.</summary>
        public static string WhyNoAutostart()
        {
            string su = SessionUser();
            if (!string.IsNullOrEmpty(su) && !string.Equals(su, Environment.UserName, StringComparison.OrdinalIgnoreCase))
                return Lang.F("TweakLedger se abrió con otra cuenta de Windows ({0}), distinta de la que inició sesión ({1}), así que no puede abrirse solo con tu sesión.", Environment.UserName, su);
            return null;
        }

        /// <summary>
        /// Ajuste oculto (no sale en Optimizar): lo maneja la casilla de la página Game Boost, pero pasa por el diario como
        /// cualquier otro cambio, así que aparece en Historial y "Revertir todo" también lo deshace.
        /// </summary>
        public static Tweak AutostartTweak()
        {
            Tweak t = new Tweak();
            t.Id = TweakId;
            t.Category = Catalog.CatJuegos;
            t.Name = AutostartTitle;
            t.Description = Lang.F("Crea una tarea programada de Windows («{0}») que abre TweakLedger junto al reloj, sin ventana, medio minuto después de iniciar sesión. " +
                            "Así Game Boost automático funciona sin abrir TweakLedger a mano. Lo que abre es una copia que se guarda en Archivos de programa, donde solo un " +
                            "administrador puede cambiarla. Al revertirlo se borran la tarea y la copia, salvo que sea la que está abierta.", TaskName);
            t.Impact = "Bajo";
            t.Risk = Risk.Seguro;
            t.Hidden = true;
            t.NoDrift = true;
            t.Unavailable = WhyNoAutostart;
            t.Check = AutostartState;
            t.Apply = ctx => PutAutostart(ctx, null);
            return t;
        }
    }
}
