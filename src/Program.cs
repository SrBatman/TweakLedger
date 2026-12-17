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

        /// <summary>Informes y pruebas: no abren la ventana de trabajo. Son los únicos que admiten --datos.</summary>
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
            try
            {
                // Proceso auxiliar del driver AMD: hace una consulta o un cambio y termina. No abre ventana ni escribe en el registro de sucesos.
                if (args.Length > 0 && args[0].ToLowerInvariant() == "--amd-helper") return AmdHelper.Execute(args);

                string dataRoot = TakeOption(ref args, "--datos");
                string mode = args.Length > 0 ? args[0].ToLowerInvariant() : "";
                // --tray: arranque con Windows para Game Boost automático; oculto junto al reloj y sin avisos de ningún tipo.
                // --wait: reapertura con permisos; espera a que la ventana anterior termine de cerrarse.
                bool tray = mode == BoostAuto.TrayArg, waitPrevious = mode == "--wait";
                string shots = mode == "--screenshots" && args.Length > 1 ? args[1] : null;
                bool report = mode == "--screenshots" ? shots != null : Array.IndexOf(Reports, mode) >= 0;
                if (dataRoot != null)
                {
                    if (!report || dataRoot.Length == 0)
                    {
                        // La ventana usa siempre los datos del equipo: con otros, lo que aplicara no quedaría en el diario de verdad.
                        MessageBox.Show("--datos va seguido de una carpeta y solo sirve junto a " + string.Join(", ", Reports) + ".", "TweakLedger",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return 2;
                    }
                    AppInfo.UseDataRoot(dataRoot);
                }
                if (!report && WindowOpen(LegacyInstanceName))
                {
                    if (!tray)
                        MessageBox.Show("FrameForge está abierto, quizá junto al reloj. Es este mismo programa con su nombre anterior.\n\n" +
                                        "Ciérralo (clic derecho en su icono > «Salir de FrameForge») y vuelve a abrir TweakLedger: copiará tus datos " +
                                        "y desde aquí podrás revertir todo lo que ya tenías aplicado.",
                            "TweakLedger", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }
                try { LegacyData.AtStartup(); }
                catch (Exception ex)
                {
                    Logger.Error("No se pudieron copiar los datos de {0}: {1}", AppInfo.LegacyName, ex.ToString());
                    if (!report && !tray)
                        MessageBox.Show("No se pudieron copiar tus datos de FrameForge, el nombre anterior de TweakLedger: " + ex.Message + "\n\n" +
                                        "Sin ellos no sabría deshacer lo que ya tienes aplicado, así que no se abre. Los originales siguen en " +
                                        AppInfo.LegacyDataDir + ".\n\nVuelve a abrirlo en un momento.",
                            "TweakLedger", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return 3;
                }
                Logger.Info("TweakLedger {0} iniciado (modo='{1}', admin={2})", AppInfo.Version, mode, Elevation.IsAdmin());

                if (mode == "--analyze")
                    return Cli.Analyze(args.Length > 1 ? args[1] : Path.Combine(AppInfo.DataDir, "analisis.txt"));
                if (mode == "--gpu-report")
                    return Cli.GpuReport(args.Length > 1 ? args[1] : Path.Combine(AppInfo.DataDir, "graficos.txt"));
                if (mode == "--games-report")
                    return Cli.GamesReport(args.Length > 1 ? args[1] : Path.Combine(AppInfo.DataDir, "juegos.txt"));
                if (mode == "--measure")
                {
                    int seconds = 15;
                    if (args.Length > 1) int.TryParse(args[1], out seconds);
                    return Cli.Measure(Math.Max(5, Math.Min(600, seconds)), args.Length > 2 ? args[2] : Path.Combine(AppInfo.DataDir, "medicion.txt"));
                }
                if (mode == "--selftest")
                {
                    string outFile = args.Length > 1 ? args[1] : Path.Combine(AppInfo.DataDir, "selftest.txt");
                    if (!AppInfo.CustomData && WindowOpen(InstanceName))
                    {
                        // La autoprueba escribe y borra entradas de prueba en el diario: nunca con una ventana abierta.
                        try { File.WriteAllText(outFile, "RESULTADO: NO EJECUTADA. Cierra TweakLedger antes de lanzar la autoprueba." + Environment.NewLine); } catch { }
                        return 2;
                    }
                    return Cli.SelfTest(outFile);
                }

                // Con el modo automático apagado no hay nada que vigilar, y sin permisos de administrador Game Boost no podría actuar.
                if (tray && (!BoostAuto.Enabled || !Elevation.IsAdmin())) return 0;

                if (Environment.OSVersion.Version.Major < 10)
                {
                    if (tray) return 0;
                    // Los ajustes están pensados para Windows 10 y 11: en versiones anteriores podrían no existir o hacer otra cosa.
                    MessageBox.Show("TweakLedger funciona en Windows 10 y Windows 11. Esta versión de Windows no es compatible.", "TweakLedger", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) =>
                {
                    Logger.Error("Excepcion en la interfaz: {0}", e.Exception.ToString());
                    if (MainForm.InTray) return;   // oculto junto al reloj: no se interrumpe el juego con un aviso
                    MessageBox.Show("Error inesperado: " + e.Exception.Message + "\n\nDetalles en la página Registro.", "TweakLedger",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Logger.Error("Excepcion no controlada: {0}", Convert.ToString(e.ExceptionObject));

                if (!Elevation.IsAdmin() && shots == null && !tray)
                {
                    MessageBox.Show("TweakLedger necesita permisos de administrador para aplicar optimizaciones.\n\n" +
                                    "Cierra y ábrelo con clic derecho > 'Ejecutar como administrador'.\n" +
                                    "Puedes seguir para ver el diagnóstico, pero muchos cambios fallarán.",
                        "TweakLedger", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                if (shots != null)
                {
                    // Las capturas son de solo lectura y pueden convivir con una ventana abierta.
                    Application.Run(new MainForm(shots));
                    return 0;
                }
                Mutex one = null;
                bool first = false;
                try { one = new Mutex(true, InstanceName, out first); }
                catch (UnauthorizedAccessException) { first = false; }
                try
                {
                    if (!first)
                    {
                        if (tray) return 0;                              // ya hay un TweakLedger abierto: es el que vigila
                        if (!waitPrevious && SignalShow()) return 0;     // el que está abierto (quizá junto al reloj) muestra su ventana
                        if (one != null)
                        {
                            // Al reabrir con permisos, la ventana anterior puede estar terminando de cerrarse: se le da un momento.
                            try { first = one.WaitOne(4000); }
                            catch (AbandonedMutexException) { first = true; }
                        }
                        if (!first)
                        {
                            if (SignalShow()) return 0;
                            MessageBox.Show("TweakLedger ya está abierto. Usa esa ventana, o ciérrala antes de abrir otra.", "TweakLedger",
                                MessageBoxButtons.OK, MessageBoxIcon.Information);
                            return 0;
                        }
                    }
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
                    return 0;
                }
                finally
                {
                    if (one != null)
                    {
                        if (first) { try { one.ReleaseMutex(); } catch { } }
                        one.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Error fatal: {0}", ex.ToString());
                try { MessageBox.Show("Error fatal: " + ex.Message, "TweakLedger", MessageBoxButtons.OK, MessageBoxIcon.Error); } catch { }
                return 1;
            }
        }
    }
}
