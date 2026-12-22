using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Modo captura (--screenshots): la ventana vive fuera de la pantalla y sin activarse, recorre cada página y
    /// guarda un PNG de su área cliente. Es de solo lectura: RunTask, Ask, Persist y los cambios instantáneos
    /// están cortados por Ui.Static, así que no puede aplicar, revertir, limpiar, quitar ni activar nada.
    /// </summary>
    public sealed partial class MainForm
    {
        private sealed class Shot
        {
            public string Name;
            public Action Prepare, After;
            public Func<bool> Ready;
        }

        private bool capturing, shotToasts;

        private void BeginCapture()
        {
            if (capturing || screenshotDir == null) return;
            capturing = true;
            Lang.Missing = new HashSet<string>();
            List<string> cut = new List<string>();
            List<Shot> shots = BuildShots();
            int index = -1, waited = 0;
            bool prepared = false;
            Timer t = new Timer();
            t.Interval = 200;
            t.Tick += (s, e) =>
            {
                try
                {
                    if (!prepared)
                    {
                        index++;
                        if (index >= shots.Count) { t.Stop(); SaveTexts("untranslated.txt", Lang.Missing); SaveTexts("cut.txt", cut); Close(); return; }
                        if (shots[index].Prepare != null) shots[index].Prepare();
                        prepared = true;
                        waited = 0;
                        return;
                    }
                    waited += t.Interval;
                    Shot sh = shots[index];
                    if (sh.Ready != null && !sh.Ready() && waited < 9000) return;
                    if (waited < 600) return;
                    prepared = false;
                    Gfx.Cut = new HashSet<string>();
                    SaveShot(sh.Name);
                    foreach (string text in Gfx.Cut) cut.Add(sh.Name + ": " + text);
                    if (sh.After != null) sh.After();
                }
                catch (Exception ex)
                {
                    Logger.Error("Captura {0}: {1}", index, ex.ToString());
                    prepared = false;
                }
            };
            t.Start();
        }

        /// <summary>
        /// Al lado de las capturas, dos listas para revisar un idioma: los textos que se han pintado sin traducción (lo normal es que
        /// solo sean nombres, rutas y cifras) y los que no han cabido en su sitio.
        /// </summary>
        private void SaveTexts(string file, IEnumerable<string> texts)
        {
            List<string> lines = new List<string>(texts);
            lines.Sort(StringComparer.CurrentCulture);
            File.WriteAllLines(Path.Combine(screenshotDir, file), lines.ConvertAll(s => s.Replace("\n", "\\n")));
        }

        private static Shot Make(string name, Action prepare) { Shot s = new Shot(); s.Name = name; s.Prepare = prepare; return s; }

        private List<Shot> BuildShots()
        {
            List<Shot> l = new List<Shot>();
            // una captura por página, en el orden de la barra lateral
            l.Add(Make("1-inicio", () => Navigate(Inicio.Key)));
            Shot boost = Make("2-boost", () => Navigate(Boost.Key));
            boost.Ready = () => Boost.Loaded;
            l.Add(boost);
            l.Add(Make("3-optimizar", () => Navigate(Optimizar.Key)));
            l.Add(Make("4-limpieza", () => Navigate(Limpieza.Key)));
            l.Add(Make("5-arranque", () => Navigate(Arranque.Key)));
            l.Add(Make("6-apps", () => Navigate(Apps.Key)));
            l.Add(Make("7-historial", () => Navigate(Historial.Key)));

            // estados y pestañas secundarias (solo presentación: nada de esto toca el sistema)
            List<string> stagedIds = new List<string>();
            l.Add(Make("8-optimizar-pendientes", () =>
            {
                Navigate(Optimizar.Key);
                List<Tweak> pending = PendingRecommended();
                for (int i = 0; i < Math.Min(3, pending.Count); i++) { Staged[pending[i].Id] = true; stagedIds.Add(pending[i].Id); }
                foreach (Tweak tw in Tweaks)
                {
                    if (!IsOurs(tw.Id) || !InOptimizar(tw)) continue;
                    Staged[tw.Id] = false;
                    stagedIds.Add(tw.Id);
                    break;
                }
                NotifyData();
                if (pending.Count > 1) Optimizar.Reveal(pending[1].Id);
                Optimizar.HoverForShot(pending.Count > 2 ? pending[2].Id : null);
            }));
            l.Add(Make("9-dialogo-revisar", null));
            l[l.Count - 1].Prepare = () => { };
            l[l.Count - 1].After = () => { Staged.Clear(); NotifyData(); };
            l.Add(Make("10-dialogo-peligro", () => Navigate(Apps.Key)));
            l.Add(Make("11-arranque-servicios", () => { Navigate(Arranque.Key); Arranque.ShowTab(1); }));
            l.Add(Make("33-arranque-servicio-desplegado", () => Arranque.ExpandFirstServiceForShot()));
            l[l.Count - 1].After = () => Arranque.ShowTab(0);
            l.Add(Make("12-apps-office", () => { Navigate(Apps.Key); Apps.ShowTab(1); }));
            l[l.Count - 1].After = () => Apps.ShowTab(0);
            l.Add(Make("13-historial-registro", () => { Navigate(Historial.Key); Historial.ShowLog(); }));
            Shot tools = Make("22-herramientas", () => Navigate(Herramientas.Key));
            tools.Ready = () => Herramientas.Loaded;
            l.Add(tools);
            l.Add(Make("26-preferencias", () => Navigate(Preferencias.Key)));
            l.Add(Make("14-inicio-desplegado", () => { Navigate(Inicio.Key); Inicio.ExpandForShot(true); }));
            l.Add(Make("15-inicio-menu", () => Inicio.OpenMenuForShot()));
            l[l.Count - 1].After = () => { menu.CloseMenu(); Inicio.ExpandForShot(false); };
            l.Add(Make("16-sin-permisos", () => { showElevated = false; UpdateBanners(); NotifyData(); Navigate(Optimizar.Key); }));
            l[l.Count - 1].After = () => { showElevated = true; UpdateBanners(); NotifyData(); };
            l.Add(Make("17-muestra-actividad-y-aviso", () =>
            {
                Navigate(Optimizar.Key);
                activity.Progress("Aplicando 3 de 5 · Tarjeta de red sin ahorro de energía", 2, 5, "stop", "Detener");
                shotToasts = true;
                ToastMsg("Cambios descartados", "Deshacer", null);
            }));
            l[l.Count - 1].After = () => { shotToasts = false; toast.HideToast(); activity.Dismiss(); };
            l.Add(Make("18-muestra-resultado", () =>
            {
                Navigate(Limpieza.Key);
                activity.Result(Tone.Warning, "4 de 5 cambios aplicados. 1 no se pudo aplicar.", "details", "Ver detalles", null, null, false);
            }));
            l[l.Count - 1].After = () => activity.Dismiss();
            Size normal = Size;
            l.Add(Make("19-minimo-inicio", () => { Size = MinimumSize; Navigate(Inicio.Key); }));
            l.Add(Make("20-minimo-boost", () => Navigate(Boost.Key)));
            l.Add(Make("21-minimo-optimizar", () => Navigate(Optimizar.Key)));
            l[l.Count - 1].After = () => { Size = normal; };
            // pantalla pequeña (un portátil de 1366 x 768 al 125% deja unos 1090 x 580): por debajo del mínimo de diseño
            Size normalMin = MinimumSize;
            l.Add(Make("27-pequena-inicio", () => { MinimumSize = new Size(Tk.S(1020), Tk.S(580)); Size = MinimumSize; Navigate(Inicio.Key); }));
            l.Add(Make("28-pequena-optimizar", () => Navigate(Optimizar.Key)));
            l.Add(Make("29-pequena-boost", () => Navigate(Boost.Key)));
            l.Add(Make("30-pequena-herramientas", () => Navigate(Herramientas.Key)));
            l[l.Count - 1].After = () => { MinimumSize = normalMin; Size = normal; };
            // pestañas de Optimizar con los ajustes añadidos en la 2.1
            l.Add(Make("23-optimizar-opcionales", () => { Navigate(Optimizar.Key); Optimizar.Reveal("wpbt-off"); }));
            l.Add(Make("24-optimizar-navegadores", () => Optimizar.Reveal("edge-extras-off")));
            l.Add(Make("25-optimizar-experimentales", () => Optimizar.Reveal("mpo-off")));
            // ajustes del driver gráfico (dependen del fabricante y de la versión del driver)
            l.Add(Make("31-optimizar-graficos", () => Optimizar.Reveal("nv-lowlatency")));
            // ajustes que este equipo no admite (otra marca de gráfica, otra versión de Windows): plegados, con el motivo
            l.Add(Make("32-optimizar-no-disponibles", () => Optimizar.Reveal("amd-antilag")));
            l.Add(Make("34-medir", () => Navigate(Medir.Key)));
            l.Add(Make("35-medir-ejemplo", () => Medir.ShowSampleForShot()));
            l[l.Count - 1].After = () => Medir.HideSampleForShot();
            // perfiles por juego (3.2): la lista, lo que cambiaría un perfil en este equipo y la guía de menú
            l.Add(Make("36-juegos", () => Navigate(Juegos.Key)));
            l[l.Count - 1].Ready = () => Juegos.ReadyForShot;
            l.Add(Make("37-juegos-perfil", () => Juegos.RevealFirstForShot("-nvidia")));
            l[l.Count - 1].Ready = () => Juegos.ReadyForShot;
            l.Add(Make("38-juegos-guia", () => Juegos.RevealFirstForShot(null)));
            l[l.Count - 1].Ready = () => Juegos.ReadyForShot;
            // Game Boost automático (3.2): la sección con sus dos casillas y los juegos que lo activan (de muestra: no enciende nada)
            Shot auto = Make("39-boost-automatico", () => { Navigate(Boost.Key); Boost.AutoForShot(true); });
            auto.Ready = () => Boost.Loaded;
            auto.After = () => Boost.AutoForShot(false);
            l.Add(auto);
            // Equipo (3.2): primero con la lectura real de este equipo, después con datos de ejemplo que enseñan los estados de aviso
            l.Add(Make("40-equipo", () => Navigate(Equipo.Key)));
            l.Add(Make("41-equipo-memoria", () => Equipo.Reveal("ram-channels")));
            l.Add(Make("42-equipo-perfil", () => Equipo.Reveal("ram-profile")));
            l.Add(Make("43-equipo-rebar", () => Equipo.Reveal("rebar")));
            l.Add(Make("44-equipo-bios", () => { Equipo.SampleForShot(false, null); Equipo.ScrollToForShot("bios"); }));
            l.Add(Make("45-equipo-disco", () => Equipo.Reveal("disk-1")));
            l.Add(Make("46-equipo-temperatura", () => Equipo.Reveal("gpu-0")));
            l.Add(Make("47-equipo-ejemplo", () => Equipo.SampleForShot(true, null)));
            l.Add(Make("48-equipo-ejemplo-rebar", () => Equipo.Reveal("rebar")));
            l.Add(Make("49-equipo-ejemplo-disco", () => Equipo.Reveal("disk-2")));
            l.Add(Make("50-equipo-ejemplo-sesion", () => Equipo.Reveal("temps")));
            l.Add(Make("51-equipo-ejemplo-asus", () => { Equipo.SampleForShot(true, "asus"); Equipo.Reveal("ram-channels"); }));
            l.Add(Make("52-minimo-equipo", () => { Equipo.SampleForShot(true, null); Size = MinimumSize; Equipo.ScrollToForShot("bios"); }));
            l[l.Count - 1].After = () => { Size = normal; Equipo.SampleForShot(false, null); };
            l.Add(Make("53-inicio-equipo", () => { Navigate(Inicio.Key); Inicio.ExpandEquipForShot(); }));
            l[l.Count - 1].After = () => Inicio.ExpandForShot(false);
            // Juegos (3.3): la cuadrícula de carátulas, la vista de un juego con sus tres secciones, el menú de los tres puntos,
            // los diálogos de «Desinstalar…» (con planes de ejemplo: en este modo no se abre nada) y la búsqueda de Optimizar.
            // Los clics pasan por las zonas que la lista registra al pintarse, igual que los del ratón: si una tarjeta dejara de
            // abrir su juego o su menú, quedaría anotado en el registro como aviso.
            Func<bool> gamesReady = () => Juegos.ReadyForShot;
            l.Add(Make("54-juegos-cuadricula", () => { Navigate(Juegos.Key); Juegos.HoverFirstForShot(); }));
            l[l.Count - 1].Ready = gamesReady;
            l.Add(Make("55-juegos-cuadricula-ejemplo", () => Juegos.SampleForShot(true)));
            l[l.Count - 1].Ready = gamesReady;
            l.Add(Make("56-juegos-menu", () => { Juegos.SampleForShot(false); ShotCardClick("el botón de los tres puntos de una tarjeta", 1); }));
            l[l.Count - 1].Ready = gamesReady;
            l[l.Count - 1].After = () => CloseMenuForShot();
            l.Add(Make("65-juegos-menu-clic-derecho", () => ShotCardClick("el clic derecho sobre una tarjeta", 2)));
            l[l.Count - 1].After = () => CloseMenuForShot();
            l.Add(Make("57-juego", () => ShotCardClick("la tarjeta de un juego", 0)));
            l[l.Count - 1].Ready = gamesReady;
            l.Add(Make("58-juego-driver", () => Juegos.ScrollToForShot("nv-view")));
            l[l.Count - 1].Ready = gamesReady;
            l.Add(Make("59-juego-pantalla-completa", () => Juegos.RevealAvailableForShot("-fso")));
            l[l.Count - 1].Ready = gamesReady;
            l.Add(Make("66-juegos-volver", () => { Juegos.TopForShot(); PaintForShot(); ShotClick("«Todos los juegos»", Juegos.ClickBackForShot()); }));
            l[l.Count - 1].Ready = gamesReady;
            l.Add(Make("60-dialogo-desinstalar", () => Juegos.GridForShot()));
            l.Add(Make("61-dialogo-desinstalar-pasos", () => { }));
            l.Add(Make("62-optimizar-busqueda-juegos", () => { Navigate(Optimizar.Key); Optimizar.SearchForShot(Lang.T("pantalla completa")); }));
            l[l.Count - 1].After = () => Optimizar.SearchForShot("");
            l.Add(Make("63-minimo-juegos", () => { Size = MinimumSize; Navigate(Juegos.Key); Juegos.SampleForShot(true); }));
            l[l.Count - 1].Ready = gamesReady;
            l[l.Count - 1].After = () => Juegos.SampleForShot(false);
            l.Add(Make("64-minimo-juego", () => Juegos.OpenFirstForShot()));
            l[l.Count - 1].Ready = gamesReady;
            l[l.Count - 1].After = () => { Size = normal; Juegos.GridForShot(); };
            l.Add(Make("67-idioma", () => { Navigate(Preferencias.Key); OpenLanguageMenu(sidebar.RectangleToScreen(sidebar.Globe.Bounds)); }));
            l[l.Count - 1].After = () => menu.CloseMenu();
            return l;
        }

        /// <summary>
        /// Guarda el área cliente (1204 x 761 con la ventana por defecto, el mismo marco que usan las pruebas de la
        /// especificación visual). La barra de título no se incluye: la pinta DWM y DrawToBitmap solo obtendría
        /// una réplica clásica que no es lo que ve el usuario.
        /// </summary>
        private void SaveShot(string name)
        {
            Directory.CreateDirectory(screenshotDir);
            string file = Path.Combine(screenshotDir, name + ".png");
            if (name == "9-dialogo-revisar")
            {
                List<Tweak> a, r;
                CaptureDialog(file, BuildReview(out a, out r));
                return;
            }
            if (name == "10-dialogo-peligro")
            {
                DialogSpec d = SampleDangerDialog();
                if (d != null) CaptureDialog(file, d);
                return;
            }
            if (name == "60-dialogo-desinstalar" || name == "61-dialogo-desinstalar-pasos")
            {
                DialogSpec d = SampleUninstallDialog(name == "60-dialogo-desinstalar");
                if (d != null) CaptureDialog(file, d);
                return;
            }
            using (Bitmap client = SnapshotClient()) client.Save(file, ImageFormat.Png);
        }

        /// <summary>Pinta la ventana sin guardarla: al pintarse, las listas registran las zonas que un clic puede accionar.</summary>
        private void PaintForShot()
        {
            using (Bitmap b = SnapshotClient()) { }
        }

        /// <summary>Deja constancia de un clic simulado que no hizo lo que debía.</summary>
        private static void ShotClick(string what, bool worked)
        {
            if (!worked) Logger.Warn("Capturas: {0} no respondió al clic", what);
        }

        /// <summary>
        /// Pulsa la primera tarjeta de Juegos: su carátula (0, debe abrir el juego), sus tres puntos (1) o con el botón
        /// derecho (2); en los dos últimos casos debe quedar un menú abierto. Sin juegos instalados no hay nada que pulsar.
        /// </summary>
        private void ShotCardClick(string what, int kind)
        {
            PaintForShot();
            if (!Juegos.HasCardForShot) return;
            bool ok = Juegos.ClickFirstForShot(kind);
            if (ok && kind != 0) ok = menu.IsOpen;
            ShotClick(what, ok);
        }

        /// <summary>
        /// Los dos diálogos de «Desinstalar…» (con desinstalador y con pasos), con un plan que GameUninstall calcula sobre una
        /// carpeta y una lista de programas inventadas. Solo para verlos: aquí no se abre ni se desinstala nada.
        /// </summary>
        private DialogSpec SampleUninstallDialog(bool direct)
        {
            if (Env == null || Env.Games == null || Env.Games.Count == 0) return null;
            GameInfo real = Env.Games[0];
            foreach (GameInfo x in Env.Games) if (x.Installed) { real = x; break; }
            const string dir = @"C:\Juegos\Ejemplo";
            GameInfo g = new GameInfo();
            g.Def = real.Def;
            g.Installed = true;
            g.InstallDir = dir;
            g.RootDir = dir;
            GameLibrary lib = new GameLibrary();
            List<UninstallEntry> entries = new List<UninstallEntry>();
            if (direct)
            {
                UninstallEntry e = new UninstallEntry();
                e.Hive = "HKLM";
                e.DisplayName = real.Def.Name;
                e.InstallLocation = dir;
                e.UninstallString = "\"" + dir + "\\unins000.exe\"";
                entries.Add(e);
            }
            else lib.EpicDirs.Add(dir);
            UninstallPlan plan = GameUninstall.Plan(g, lib, entries, p => direct);
            return BuildUninstallDialog(g, plan, direct ? 2 : 0);
        }

        /// <summary>Pinta un diálogo sin mostrarlo de forma modal ni activarlo; sus botones no se pulsan nunca.</summary>
        private void CaptureDialog(string file, DialogSpec spec)
        {
            using (Bitmap shot = SnapshotClient())
            using (DialogForm d = new DialogForm(spec, shot, RectangleToScreen(ClientRectangle), true))
            {
                d.Show();
                using (Bitmap bmp = new Bitmap(d.Width, d.Height))
                {
                    d.DrawToBitmap(bmp, new Rectangle(0, 0, d.Width, d.Height));
                    bmp.Save(file, ImageFormat.Png);
                }
                d.Close();
            }
        }

        /// <summary>D4 con las apps sugeridas que hay de verdad en el equipo (solo para ver el diálogo de peligro).</summary>
        private DialogSpec SampleDangerDialog()
        {
            if (AppList == null) return null;
            List<AppxInfo> list = new List<AppxInfo>();
            foreach (AppxInfo a in AppList) if (a.Recommended && !a.Locked) list.Add(a);
            if (list.Count == 0) foreach (AppxInfo a in AppList) if (!a.Locked && list.Count < 3) list.Add(a);
            if (list.Count == 0) return null;
            DialogSpec d = new DialogSpec();
            d.Kind = DialogKind.Danger;
            d.Title = Copy.N(list.Count, "Quitar {0} app", "Quitar {0} apps");
            d.Action = d.Title;
            d.Body = "Se quitarán de tu cuenta de Windows:";
            d.Items = new List<Row>();
            int show = list.Count <= 7 ? list.Count : 6;
            for (int i = 0; i < show; i++)
            {
                Row r = Row.Item(list[i].Name, list[i].Title, null);
                r.Static = true;
                d.Items.Add(r);
            }
            if (list.Count > show)
            {
                Row more = Row.Item("more", Lang.F("y {0} más", list.Count - show), null);
                more.Clickable = true;
                d.Items.Add(more);
            }
            d.Note("TweakLedger no puede deshacer esta acción. Si más adelante quieres alguna, instálala de nuevo desde Microsoft Store.");
            return d;
        }
    }
}
