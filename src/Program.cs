using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using TweakLedger.Core;
using TweakLedger.Tweaks;
using TweakLedger.UI;

namespace TweakLedger
{
    internal static class Program
    {
        /// <summary>
        /// Marca de "hay una ventana de TweakLedger abierta". Dos ventanas a la vez guardarían el diario de cambios
        /// cada una por su lado y la última en escribir borraría lo que anotó la otra.
        /// </summary>
        private const string InstanceName = @"Global\TweakLedger-ventana-abierta";

        /// <summary>La misma marca en las versiones que se llamaban FrameForge: los dos abiertos a la vez llevarían dos diarios distintos.</summary>
        private const string LegacyInstanceName = @"Global\" + AppInfo.LegacyName + "-ventana-abierta";

        /// <summary>
        /// Versión de la ventana abierta. Junto al reloj puede estar la copia que se abrió con Windows: si es de otra versión, enseñar
        /// su ventana a quien acaba de abrir una más nueva sería confuso.
        /// </summary>
        private const string VersionName = @"Global\TweakLedger-version-" + AppInfo.Version;

        /// <summary>
        /// Aviso para el TweakLedger que ya está abierto (quizá oculto junto al reloj, con Game Boost automático): "muestra tu
        /// ventana". Así, abrirlo de nuevo enseña la ventana en vez de decir que ya está abierto.
        /// </summary>
        private const string ShowName = @"Global\TweakLedger-mostrar-ventana";

        private static bool SignalShow()
        {
            try
            {
                EventWaitHandle h;
                if (!EventWaitHandle.TryOpenExisting(ShowName, out h)) return false;
                using (h) return h.Set();
            }
            catch { return false; }
        }

        private static bool WindowOpen(string instance)
        {
            try
            {
                Mutex m;
                if (!Mutex.TryOpenExisting(instance, out m)) return false;
                m.Dispose();
                return true;
            }
            catch (UnauthorizedAccessException) { return true; }   // existe, pero la creó una ventana con más permisos
            catch { return false; }
        }

        private static bool OtherVersionOpen()
        {
            // La marca de la versión se pone justo después que la de la ventana: si falta, se le da un momento.
            for (int i = 0; i < 10; i++)
            {
                if (WindowOpen(VersionName)) return false;
                Thread.Sleep(100);
            }
            return WindowOpen(InstanceName);
        }

        private static void Tell(string text, MessageBoxIcon icon)
        {
            MessageBox.Show(Lang.T(text), AppInfo.Name, MessageBoxButtons.OK, icon);
        }

        /// <summary>Informes y pruebas: no abren la ventana de trabajo. Son los únicos que admiten --datos y --lang.</summary>
        private static readonly string[] Reports = { "--analyze", "--gpu-report", "--games-report", "--measure", "--selftest", "--screenshots" };

        /// <summary>Saca de los argumentos "nombre valor" y devuelve el valor: null si no está, vacío si le falta.</summary>
        private static string TakeOption(ref string[] args, string name)
        {
            int i = Array.FindIndex(args, a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
            if (i < 0) return null;
            string value = i + 1 < args.Length ? args[i + 1] : "";
            List<string> rest = new List<string>(args);
            rest.RemoveRange(i, Math.Min(2, args.Length - i));
            args = rest.ToArray();
            return value;
        }

        [STAThread]
        private static int Main(string[] args)
        {
            OwnExe.Protect();       // antes que nada: lo siguiente ya carga librerías
            return Start(args);
        }

        private static int Start(string[] args)
        {
            try
            {
                // Proceso auxiliar del driver AMD: hace una consulta o un cambio y termina. No abre ventana ni escribe en el registro de sucesos.
                if (args.Length > 0 && args[0].ToLowerInvariant() == "--amd-helper") return AmdHelper.Execute(args);

                // Hasta que se puedan leer los ajustes, los avisos salen en el idioma de Windows.
                Lang.Use(null);
                string dataRoot = TakeOption(ref args, "--datos"), language = TakeOption(ref args, "--lang");
                string mode = args.Length > 0 ? args[0].ToLowerInvariant() : "";
                bool report = Array.IndexOf(Reports, mode) >= 0 && (mode != "--screenshots" || args.Length > 1);
                if (dataRoot != null)
                {
                    if (!report || dataRoot.Length == 0)
                    {
                        // La ventana usa siempre los datos del equipo: con otros, lo que aplicara no quedaría en el diario de verdad.
                        Tell(Lang.F("--datos va seguido de una carpeta y solo sirve junto a {0}.", string.Join(", ", Reports)), MessageBoxIcon.Information);
                        return 2;
                    }
                    AppInfo.UseDataRoot(dataRoot);
                }
                if (language != null && (!report || Lang.Find(language) == null))
                {
                    // La ventana usa el que se elige en Preferencias.
                    Tell(Lang.F("--lang va seguido de un idioma ({0}) y solo sirve junto a {1}.",
                        string.Join(", ", Array.ConvertAll(Lang.All, l => l.Code)), string.Join(", ", Reports)), MessageBoxIcon.Information);
                    return 2;
                }
                if (report)
                {
                    if (!PrepareData(mode, true)) return 3;
                    // Lo que mira la autoprueba son los textos en español, que son los que maneja el programa por dentro.
                    if (mode == "--selftest") Lang.Use(Lang.Source);
                    else if (language != null) Lang.Use(language);
                    return Report(mode, args);
                }

                // --tray: arranque con Windows para Game Boost automático; oculto junto al reloj y sin avisos de ningún tipo.
                // --wait: reapertura con permisos; espera a que la ventana anterior termine de cerrarse.
                return Window(mode, mode == BoostAuto.TrayArg, mode == "--wait");
            }
            catch (Exception ex)
            {
                Logger.Error("Error fatal: {0}", ex.ToString());
                try { Tell(Lang.F("Error fatal: {0}", ex.Message), MessageBoxIcon.Error); } catch { }
                return 1;
            }
        }

        /// <summary>Deja lista la carpeta de datos. Si no se puede usar, no se abre nada.</summary>
        private static bool PrepareData(string mode, bool silent)
        {
            try { LegacyData.AtStartup(JournalGuard.WhyNot); }
            catch (Exception ex)
            {
                Logger.Error("La carpeta de datos no está lista: {0}", ex.ToString());
                if (!silent) Tell(ex.Message, MessageBoxIcon.Warning);
                return false;
            }
            Logger.Info("TweakLedger {0} iniciado (modo='{1}', admin={2})", AppInfo.Version, mode, Elevation.IsAdmin());
            Lang.Use(UserSettings.Current.GetUi(MainForm.LanguageKey, null));
            return true;
        }

        private static int Report(string mode, string[] args)
        {
            switch (mode)
            {
                case "--analyze": return Cli.Analyze(OutFile(args, 1, "analisis.txt"));
                case "--gpu-report": return Cli.GpuReport(OutFile(args, 1, "graficos.txt"));
                case "--games-report": return Cli.GamesReport(OutFile(args, 1, "juegos.txt"));
                case "--measure":
                    {
                        int seconds = 15;
                        if (args.Length > 1) int.TryParse(args[1], out seconds);
                        return Cli.Measure(Math.Max(5, Math.Min(600, seconds)), OutFile(args, 2, "medicion.txt"));
                    }
                case "--selftest":
                    {
                        string outFile = OutFile(args, 1, "selftest.txt");
                        if (!AppInfo.CustomData && WindowOpen(InstanceName))
                        {
                            // La autoprueba escribe y borra entradas de prueba en el diario: nunca con una ventana abierta.
                            try { File.WriteAllText(outFile, "RESULTADO: NO EJECUTADA. Cierra TweakLedger antes de lanzar la autoprueba." + Environment.NewLine); } catch { }
                            return 2;
                        }
                        return Cli.SelfTest(outFile);
                    }
                default:
                    // Las capturas son de solo lectura y pueden convivir con una ventana abierta.
                    if (!WindowsSupported(false)) return 0;
                    PrepareWindows();
                    Application.Run(new MainForm(args[1]));
                    return 0;
            }
        }

        private static string OutFile(string[] args, int index, string name)
        {
            return args.Length > index ? args[index] : Path.Combine(AppInfo.DataDir, name);
        }

        /// <summary>Los ajustes están pensados para Windows 10 y 11: en versiones anteriores podrían no existir o hacer otra cosa.</summary>
        private static bool WindowsSupported(bool silent)
        {
            if (Environment.OSVersion.Version.Major >= 10) return true;
            if (!silent) Tell("TweakLedger funciona en Windows 10 y Windows 11. Esta versión de Windows no es compatible.", MessageBoxIcon.Information);
            return false;
        }

        private static void PrepareWindows()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) =>
            {
                Logger.Error("Excepcion en la interfaz: {0}", e.Exception.ToString());
                if (MainForm.InTray) return;   // oculto junto al reloj: no se interrumpe el juego con un aviso
                Tell(Lang.F("Error inesperado: {0}\n\nDetalles en Historial, en la pestaña Registro técnico.", e.Exception.Message), MessageBoxIcon.Error);
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Logger.Error("Excepcion no controlada: {0}", Convert.ToString(e.ExceptionObject));
        }

        /// <summary>La ventana de trabajo. Antes de tocar los datos se asegura de ser la única abierta.</summary>
        private static int Window(string mode, bool tray, bool waitPrevious)
        {
            if (WindowOpen(LegacyInstanceName))
            {
                if (!tray)
                    Tell("FrameForge está abierto, quizá junto al reloj. Es este mismo programa con su nombre anterior.\n\n" +
                         "Ciérralo (clic derecho en su icono > «Salir de FrameForge») y vuelve a abrir TweakLedger: copiará tus datos " +
                         "y desde aquí podrás revertir todo lo que ya tenías aplicado.", MessageBoxIcon.Information);
                return 0;
            }
            Mutex one = null, version = null;
            bool first = false;
            try { one = new Mutex(true, InstanceName, out first); }
            catch (UnauthorizedAccessException) { }
            try
            {
                if (!first)
                {
                    if (tray) return 0;                              // ya hay un TweakLedger abierto: es el que vigila
                    if (!waitPrevious)
                    {
                        if (OtherVersionOpen())
                        {
                            Tell(Lang.F("Ya hay otra versión de TweakLedger abierta, quizá junto al reloj.\n\n" +
                                 "Ciérrala (clic derecho en su icono > «Salir de TweakLedger») y vuelve a abrir esta, que es la {0}.", AppInfo.Version), MessageBoxIcon.Information);
                            return 0;
                        }
                        if (SignalShow()) return 0;                  // el que está abierto (quizá junto al reloj) muestra su ventana
                    }
                    if (one != null)
                    {
                        // Al reabrir con permisos, la ventana anterior puede estar terminando de cerrarse: se le da un momento.
                        try { first = one.WaitOne(4000); }
                        catch (AbandonedMutexException) { first = true; }
                    }
                    if (!first)
                    {
                        if (!SignalShow()) Tell("TweakLedger ya está abierto. Usa esa ventana, o ciérrala antes de abrir otra.", MessageBoxIcon.Information);
                        return 0;
                    }
                }
                try { version = new Mutex(false, VersionName); }
                catch (UnauthorizedAccessException) { }

                if (!WindowsSupported(tray)) return 0;
                if (!PrepareData(mode, tray)) return 3;
                // Con el modo automático apagado no hay nada que vigilar, y sin permisos de administrador Game Boost no podría actuar.
                if (tray && (!BoostAuto.Enabled || !Elevation.IsAdmin())) return 0;
                if (Elevation.IsAdmin()) BoostAuto.RefreshAutostart();
                PrepareWindows();
                if (!Elevation.IsAdmin())
                    Tell("TweakLedger necesita permisos de administrador para aplicar optimizaciones.\n\n" +
                         "Cierra y ábrelo con clic derecho > 'Ejecutar como administrador'.\n" +
                         "Puedes seguir para ver el diagnóstico, pero muchos cambios fallarán.", MessageBoxIcon.Warning);
                Show(tray);
                return 0;
            }
            finally
            {
                if (version != null) version.Dispose();
                if (one != null)
                {
                    if (first) { try { one.ReleaseMutex(); } catch { } }
                    one.Dispose();
                }
            }
        }

        private static void Show(bool tray)
        {
            EventWaitHandle show = null;
            RegisteredWaitHandle reg = null;
            try
            {
                MainForm form = new MainForm(null, tray);
                try
                {
                    show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowName);
                    reg = ThreadPool.RegisterWaitForSingleObject(show, (state, timedOut) => form.PostUi(form.ShowFromTray), null, Timeout.Infinite, false);
                }
                catch (Exception ex) { Logger.Warn("Aviso entre instancias no disponible: {0}", ex.Message); }
                Application.Run(form);
            }
            finally
            {
                if (reg != null) reg.Unregister(null);
                if (show != null) show.Dispose();
            }
        }
    }
}
