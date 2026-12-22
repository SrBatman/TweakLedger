using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger
{
    /// <summary>
    /// Parte de la autoprueba dedicada a Game Boost automático. Todo es lógica pura o lecturas: no activa Game Boost,
    /// no cambia las preferencias y no crea ni borra ninguna tarea programada.
    /// </summary>
    internal static partial class Cli
    {
        private static void TestBoostAuto(TestLog T)
        {
            BoostAutoLogic.Act none = BoostAutoLogic.Act.None, on = BoostAutoLogic.Act.Activate, off = BoostAutoLogic.Act.Deactivate;
            DateTime t0 = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
            const string game = "Juego de prueba";

            // 1. Ciclo normal: abrir el juego activa, cerrarlo desactiva, y un cierre breve (reinicio del juego) no cuenta.
            BoostAutoLogic a = new BoostAutoLogic();
            T.Check("Sin juego y sin Game Boost: nada que hacer", a.Tick(null, false, t0) == none, null);
            T.Check("Juego recién abierto: espera unos segundos", a.Tick(game, false, t0.AddSeconds(1)) == none, null);
            T.Check("Juego abierto 3 s: activar", a.Tick(game, false, t0.AddSeconds(4)) == on, null);
            T.Check("Si no se pudo actuar, lo vuelve a pedir", a.Tick(game, false, t0.AddSeconds(7)) == on && !a.Owned, null);
            a.Activated(game);
            T.Check("Activo con el juego abierto: nada que hacer", a.Tick(game, true, t0.AddSeconds(10)) == none && a.Owned && a.Game == game, null);
            T.Check("Juego recién cerrado: espera", a.Tick(null, true, t0.AddSeconds(13)) == none, null);
            T.Check("Juego reabierto antes de 12 s: sigue activo", a.Tick(game, true, t0.AddSeconds(20)) == none && a.Owned, null);
            a.Tick(null, true, t0.AddSeconds(30));
            T.Check("11 s sin juego: todavía no", a.Tick(null, true, t0.AddSeconds(41)) == none, null);
            T.Check("12 s sin juego: desactivar", a.Tick(null, true, t0.AddSeconds(42)) == off, null);
            a.Deactivated();
            T.Check("Desactivado: vuelve al reposo", a.Tick(null, false, t0.AddSeconds(45)) == none && !a.Owned && a.Game == null, null);

            // 2. Game Boost encendido a mano: sin juego no se toca nunca; si se abre un juego, se desactiva al cerrarlo.
            BoostAutoLogic b = new BoostAutoLogic();
            b.Tick(null, true, t0);
            T.Check("Activado a mano y sin juego: no se desactiva solo", b.Tick(null, true, t0.AddSeconds(600)) == none && !b.Owned, null);
            T.Check("Se abre un juego con Game Boost ya activo: lo adopta", b.Tick(game, true, t0.AddSeconds(601)) == none && b.Owned && b.Game == game, null);
            b.Tick(null, true, t0.AddSeconds(610));
            T.Check("Al cerrar ese juego: desactivar", b.Tick(null, true, t0.AddSeconds(622)) == off, null);

            // 3. El usuario lo desactiva a mano con el juego abierto: no se reactiva hasta que cierre el juego y lo abra de nuevo.
            BoostAutoLogic c = new BoostAutoLogic();
            c.Tick(game, false, t0);
            T.Check("Preparación: pide activar", c.Tick(game, false, t0.AddSeconds(3)) == on, null);
            c.Activated(game);
            T.Check("Desactivado a mano con el juego abierto: no insiste", c.Tick(game, false, t0.AddSeconds(5)) == none && !c.Owned && c.Suppressed, null);
            T.Check("Un minuto después sigue sin insistir", c.Tick(game, false, t0.AddSeconds(60)) == none, null);
            c.Tick(null, false, t0.AddSeconds(61));
            c.Tick(game, false, t0.AddSeconds(62));
            T.Check("Tras cerrar y reabrir el juego: vuelve a activar", c.Tick(game, false, t0.AddSeconds(65)) == on && !c.Suppressed, null);

            // 4. Fallos al activar: espera antes de reintentar y a la tercera deja de insistir hasta el siguiente juego.
            BoostAutoLogic d = new BoostAutoLogic();
            d.Tick(game, false, t0);
            d.Tick(game, false, t0.AddSeconds(3));
            d.Failed(on, t0.AddSeconds(3));
            T.Check("Tras un fallo: espera 20 s", d.Tick(game, false, t0.AddSeconds(10)) == none && d.Tick(game, false, t0.AddSeconds(22)) == none, null);
            T.Check("Pasados los 20 s: reintenta", d.Tick(game, false, t0.AddSeconds(23)) == on, null);
            d.Failed(on, t0.AddSeconds(23));
            T.Check("Segundo reintento", d.Tick(game, false, t0.AddSeconds(43)) == on, null);
            d.Failed(on, t0.AddSeconds(43));
            T.Check("Tercer fallo: deja de insistir", d.Tick(game, false, t0.AddSeconds(200)) == none && d.Suppressed, null);
            d.Tick(null, false, t0.AddSeconds(201));
            d.Tick(game, false, t0.AddSeconds(202));
            T.Check("Con el siguiente juego lo intenta de nuevo", d.Tick(game, false, t0.AddSeconds(205)) == on, null);

            // 5. Fallos al desactivar: a la tercera lo deja activo y en manos del usuario.
            BoostAutoLogic e = new BoostAutoLogic();
            e.Owned = true;         // como queda tras un cierre inesperado: lo recuerda de la sesión anterior
            e.Game = game;
            e.Tick(null, true, t0);
            T.Check("Propiedad recordada de la sesión anterior: desactiva a los 12 s", e.Tick(null, true, t0.AddSeconds(12)) == off, null);
            e.Failed(off, t0.AddSeconds(12));
            T.Check("Fallo al desactivar: espera y reintenta", e.Tick(null, true, t0.AddSeconds(20)) == none && e.Tick(null, true, t0.AddSeconds(32)) == off, null);
            e.Failed(off, t0.AddSeconds(32));
            e.Tick(null, true, t0.AddSeconds(52));
            e.Failed(off, t0.AddSeconds(52));
            T.Check("Tercer fallo al desactivar: lo deja en manos del usuario", e.Tick(null, true, t0.AddSeconds(300)) == none && !e.Owned && e.Game == null, null);

            // 6. Propiedad recordada pero Game Boost ya no está activo (se reinició el equipo): se olvida sin hacer nada.
            BoostAutoLogic f = new BoostAutoLogic();
            f.Owned = true;
            f.Game = game;
            T.Check("Propiedad recordada sin Game Boost activo: se olvida", f.Tick(null, false, t0) == none && !f.Owned && f.Game == null && !f.Suppressed, null);

            // 7. Procesos: la instantánea del sistema incluye a este mismo proceso con su nombre.
            List<KeyValuePair<string, int>> procs = ProcessSnapshot.List();
            int myPid, mySession;
            using (Process me = Process.GetCurrentProcess())
            {
                myPid = me.Id;
                mySession = me.SessionId;
            }
            string myExe = Path.GetFileName(OwnExe.Location);
            bool foundMe = false;
            foreach (KeyValuePair<string, int> p in procs)
                if (p.Value == myPid && string.Equals(p.Key, myExe, StringComparison.OrdinalIgnoreCase)) foundMe = true;
            T.Check("Lista de procesos: incluye a TweakLedger con su nombre", procs.Count > 5 && foundMe, "procesos=" + procs.Count + ", buscado=" + myExe);
            T.Check("Sesión de Windows de un proceso", ProcessSnapshot.InSession(myPid, mySession) && !ProcessSnapshot.InSession(myPid, mySession + 1000), null);

            // 8. Juegos vigilados.
            HashSet<string> watched = BoostAuto.Watched();
            List<string> missing = new List<string>();
            foreach (GameDef def in GameProfiles.Defs)
                foreach (string exe in def.Exes)
                    if (!watched.Contains(exe)) missing.Add(exe);
            T.Check("Todos los procesos de los juegos conocidos disparan el modo automático (" + watched.Count + ")", missing.Count == 0, string.Join(", ", missing.ToArray()));
            List<KeyValuePair<string, int>> fake = new List<KeyValuePair<string, int>>();
            fake.Add(new KeyValuePair<string, int>("explorer.exe", 0));
            fake.Add(new KeyValuePair<string, int>("tweakledger-no-es-un-juego.exe", 0));
            T.Check("Sin juegos abiertos: ninguno detectado", BoostAuto.RunningGame(fake) == null, BoostAuto.RunningGame(fake));
            fake.Add(new KeyValuePair<string, int>("CS2.EXE", 0));
            GameDef cs = GameProfiles.DefOfExe("cs2.exe");
            T.Check("Juego abierto detectado por su proceso, sin distinguir mayúsculas", cs != null && BoostAuto.RunningGame(fake) == cs.Name, BoostAuto.RunningGame(fake));
            fake.Clear();
            fake.Add(new KeyValuePair<string, int>("cs2.exe", myPid));
            T.Check("Un juego de esta sesión de Windows cuenta", cs != null && BoostAuto.RunningGame(fake) == cs.Name, BoostAuto.RunningGame(fake));
            T.Info("Juego vigilado abierto ahora mismo: " + (BoostAuto.RunningGame() ?? "ninguno"));
            T.Info("Modo automático: " + (BoostAuto.Enabled ? "encendido" : "apagado") + ", " + BoostAuto.CustomGames().Count + " juego(s) añadidos a mano");

            // 9. Lo que Game Boost no cierra ni limita, y lo que no se puede añadir como juego (los rechazos no guardan nada).
            T.Check("Game Boost protege juegos y lanzadores", GameBoost.IsProtected("steam") && GameBoost.IsProtected("EpicWebHelper") && GameBoost.IsProtected("cs2") && GameBoost.IsProtected("Battle.net"), null);
            T.Check("Game Boost no protege una app cualquiera", !GameBoost.IsProtected("chrome") && !GameBoost.IsProtected("una-app-cualquiera"), null);
            T.Check("Añadir juego: rechaza lo que no es un .exe", BoostAuto.AddGame("juego.txt") != null && BoostAuto.AddGame(null) != null, null);
            T.Check("Añadir juego: rechaza un juego que ya conoce", BoostAuto.AddGame(Path.Combine("Juegos", "cs2.exe")) != null, null);
            if (Games.Protected.Contains("explorer"))
                T.Check("Añadir juego: rechaza un programa de Windows", BoostAuto.AddGame("explorer.exe") != null, null);

            // 10. Abrir con Windows: la definición de la tarea es válida para el Programador de tareas. No se registra.
            string sid = WindowsIdentity.GetCurrent().User.Value;
            string odd = Path.Combine("C:" + Path.DirectorySeparatorChar, "Mis juegos & utilidades", "Tweak'Ledger.exe");
            string xml = BoostAuto.TaskXml(odd, sid);
            T.Check("Tarea de inicio: la ruta sobrevive al XML", BoostAuto.CommandOf(xml) == odd && BoostAuto.ArgumentsOf(xml) == BoostAuto.TrayArg, BoostAuto.CommandOf(xml));
            T.Check("Tarea de inicio: se reconoce de qué cuenta es", BoostAuto.UserOf(xml) == sid && BoostAuto.UserOf("<Principals><UserId>otra</UserId></Principals>") == null && BoostAuto.UserOf(null) == null, null);
            // De quién es una tarea: la de TweakLedger es la de una cuenta de administrador. La cuenta inventada no existe en ningún equipo.
            const string nobody = "S-1-5-21-1-2-3-4999";
            List<SecurityIdentifier> admins = Elevation.LocalAdministrators();
            bool known = true;
            foreach (SecurityIdentifier account in admins) known &= Elevation.IsAdministrator(account.Value);
            T.Check("Cuentas de administrador: lo son las del grupo de administradores del equipo y ninguna otra",
                known && !Elevation.IsAdministrator(null) && !Elevation.IsAdministrator("no es una cuenta") && !Elevation.IsAdministrator(nobody) && (!Elevation.IsAdmin() || Elevation.IsAdministrator(sid)),
                admins.Count + " en el grupo");
            T.Check("Tarea de inicio: la de una cuenta normal no pasa por la de TweakLedger, pida los permisos que pida",
                !BoostAuto.IsOwn(true, BoostAuto.TaskXml(odd, nobody)) && !BoostAuto.IsOwn(true, "<Principals><UserId>otra</UserId></Principals>") && !BoostAuto.IsOwn(true, null), null);
            string adminSid = Elevation.IsAdmin() ? sid : admins.Count > 0 ? admins[0].Value : null;
            if (adminSid == null) T.Info("Tarea de inicio: Windows no dice qué cuentas son de administrador; no se comprueba cuál es la de TweakLedger");
            else
                T.Check("Tarea de inicio: la de TweakLedger es la de una cuenta de administrador que pide el nivel más alto de permisos",
                    BoostAuto.IsOwn(true, BoostAuto.TaskXml(odd, adminSid)) && !BoostAuto.IsOwn(false, BoostAuto.TaskXml(odd, adminSid)) && !BoostAuto.IsOwn(null, BoostAuto.TaskXml(odd, adminSid)), null);
            // Quien registra una tarea escribe lo que quiera en sus demás datos, y el Programador de tareas se lo guarda: aquí, la
            // cuenta de un administrador dentro del identificador que va delante de la cuenta de verdad, tal como él lo devuelve.
            string forged = BoostAuto.TaskXml(odd, nobody).Replace("<Principal id=\"Author\">", "<Principal id=\"&lt;UserId>" + (adminSid ?? sid) + "&lt;/UserId>\">");
            T.Check("Tarea de inicio: la cuenta es la de la tarea, no la que lleve escrita otro de sus datos",
                forged.Contains("&lt;UserId>") && BoostAuto.UserOf(forged) == nobody && !BoostAuto.IsOwn(true, forged), null);
            string err, err2;
            T.Check("Tarea de inicio: el Programador de tareas acepta la definición (sin registrarla)", Tasks.ValidateXml(xml, out err), err);
            bool rejected = !Tasks.ValidateXml(xml.Replace("<LogonType>InteractiveToken</LogonType>", "<LogonType>NoExiste</LogonType>"), out err2);
            T.Check("Tarea de inicio: una definición rota se rechaza", rejected && !string.IsNullOrEmpty(err2), err2);
            T.Check("Tarea de inicio: una tarea que no existe se lee como ausente", Tasks.Xml(@"\TweakLedger-autoprueba-no-existe") == null, null);
            // El registro real, con la definición real, pero en modo «solo comprobar» del Programador de tareas: no crea nada.
            string err3;
            bool? reg = Tasks.CheckRegistration("TweakLedger-autoprueba-no-existe", BoostAuto.TaskXml(InstalledCopy.Real.Exe, sid), out err3);
            if (reg == null) T.Info("Tarea de inicio: Windows no deja comprobar el registro sin permisos de administrador (" + err3 + ")");
            else T.Check("Tarea de inicio: el servicio acepta registrarla (solo comprobación, no se crea)", reg == true, err3);
            bool left = Tasks.Xml(@"\TweakLedger-autoprueba-no-existe") != null;
            if (left)
            {
                // No debería ocurrir nunca (el modo «solo comprobar» no registra); si ocurriera, la autoprueba no deja rastro.
                string err4;
                Tasks.Delete("TweakLedger-autoprueba-no-existe", out err4);
            }
            T.Check("Tarea de inicio: la comprobación no dejó ninguna tarea", !left, null);
            T.Check("Tarea de inicio: de una que no existe no se dice que sea de TweakLedger", Tasks.AsksHighest(@"\TweakLedger-autoprueba-no-existe") == null, null);
            // Quitar una tarea: que no exista no es un error; cualquier otro fallo sí, y no se toma por «no existe». Ninguna de las
            // dos llamadas de verdad llega a borrar nada: la primera tarea no existe y el nombre vacío no es el de ninguna.
            T.Check("Tarea de inicio: solo «no se encuentra» quiere decir que no hay tarea; otro error no dice si la hay",
                Tasks.IsMissing(new FileNotFoundException()) && Tasks.IsMissing(new TargetInvocationException(new DirectoryNotFoundException())) &&
                !Tasks.IsMissing(new UnauthorizedAccessException()) && !Tasks.IsMissing(new ArgumentException()) &&
                !Tasks.IsMissing(new TargetInvocationException(new COMException("el servicio no está en marcha", unchecked((int)0x80041315)))), null);
            string gone, bad;
            T.Check("Tarea de inicio: quitar una que no existe no es un error", Tasks.Delete("TweakLedger-autoprueba-no-existe", out gone) && gone == null, gone);
            T.Check("Tarea de inicio: si el Programador de tareas falla por otra cosa, no se da por quitada", !Tasks.Delete("", out bad) && !string.IsNullOrEmpty(bad), bad);
            // La que se deja como está es solo la de TweakLedger, habilitada, que ya abre su copia protegida para esa cuenta: ni la de
            // otro, ni la deshabilitada, ni la de otra cuenta, ni la que dejó una versión anterior, que abría el programa donde estuviera.
            string current = BoostAuto.TaskXml(InstalledCopy.Real.Exe, sid);
            T.Check("Tarea de inicio: solo se deja como está la de TweakLedger, habilitada, que ya abre su copia protegida para esa cuenta",
                BoostAuto.IsCurrent(true, true, current, sid) && !BoostAuto.IsCurrent(false, true, current, sid) &&
                !BoostAuto.IsCurrent(true, false, current, sid) && !BoostAuto.IsCurrent(true, null, current, sid) &&
                !BoostAuto.IsCurrent(true, true, xml, sid) && !BoostAuto.IsCurrent(true, true, null, sid) &&
                !BoostAuto.IsCurrent(true, true, current, nobody) && !BoostAuto.IsCurrent(true, true, current, null) &&
                !BoostAuto.IsCurrent(true, true, current.Replace(BoostAuto.TrayArg, "--otra-cosa"), sid), null);

            Tweak auto = BoostAuto.AutostartTweak();
            TweakState st = auto.SafeCheck();
            T.Check("Abrir con Windows: ajuste oculto, de una categoría válida y con estado legible",
                auto.Hidden && Array.IndexOf(Catalog.AllCategories, auto.Category) >= 0 && st != TweakState.Unknown,
                Tweak.StateText(st) + (st == TweakState.NotAvailable ? " -> " + auto.UnavailableReason() : ""));
            T.Info("Abrir con Windows: " + Tweak.StateText(st));
            string su = BoostAuto.SessionUser();
            T.Check("Usuario de la sesión de Windows legible", !string.IsNullOrEmpty(su), null);
            T.Info("La sesión de Windows y este proceso " + (string.Equals(su, Environment.UserName, StringComparison.OrdinalIgnoreCase)
                ? "son de la misma cuenta" : "son de cuentas distintas: abrir con Windows no está disponible"));
        }
    }
}
