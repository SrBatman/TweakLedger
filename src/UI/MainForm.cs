using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Ventana principal: barra lateral, página visible, barra de actividad, aviso breve y menú flotante.
    /// El modelo y las tareas están en MainForm.Model.cs y MainForm.Tasks.cs; las capturas, en MainForm.Shots.cs.
    /// </summary>
    public sealed partial class MainForm : Form, IMessageFilter
    {
        private readonly string screenshotDir;
        private readonly Sidebar sidebar;
        private readonly ActivityBar activity;
        private readonly Toast toast;
        private readonly MenuPopup menu;
        private readonly List<Page> pages = new List<Page>();
        private Page current;

        internal PageInicio Inicio;
        internal PageBoost Boost;
        internal PageMedir Medir;
        internal PageOptimizar Optimizar;
        internal PageJuegos Juegos;
        internal PageEquipo Equipo;
        internal PageLimpieza Limpieza;
        internal PageArranque Arranque;
        internal PageApps Apps;
        internal PageHerramientas Herramientas;
        internal PagePreferencias Preferencias;
        internal PageHistorial Historial;

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point p);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);

        /// <summary>Ventana (control) que hay bajo un punto de la pantalla.</summary>
        internal static IntPtr HwndAt(Point screen) { return WindowFromPoint(screen); }

        public MainForm(string screenshotDir)
        {
            this.screenshotDir = screenshotDir;
            Ui.Static = screenshotDir != null;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Tk.Scale = g.DpiX / 96f;

            Text = AppInfo.Name;
            BackColor = Tk.Canvas;
            ForeColor = Tk.T1;
            Font = Tk.FBody;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Size size = new Size(Tk.S(Tk.WindowW), Tk.S(Tk.WindowH));
            Size min = new Size(Tk.S(Tk.WindowMinW), Tk.S(Tk.WindowMinH));
            if (!Ui.Static)
            {
                // Pantallas pequeñas o con mucha escala (un portátil de 1366 x 768, o 1080p al 150%): la ventana nunca
                // puede ser mayor que el escritorio, o la barra de acciones de abajo quedaría fuera de la pantalla.
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                size = new Size(Math.Min(size.Width, wa.Width), Math.Min(size.Height, wa.Height));
                min = new Size(Math.Min(min.Width, size.Width), Math.Min(min.Height, size.Height));
            }
            MinimumSize = min;
            Size = size;
            try { Icon = MakeIcon(); } catch (Exception ex) { Ui.Warn("icono", ex); }
            if (Ui.Static)
            {
                StartPosition = FormStartPosition.Manual;
                Location = new Point(-6000, -6000);
                ShowInTaskbar = false;
            }
            else StartPosition = FormStartPosition.CenterScreen;

            Ui.ReadMotion();
            Elevated = Elevation.IsAdmin();
            showElevated = Elevated || Ui.Static;

            sidebar = new Sidebar();
            activity = new ActivityBar();
            toast = new Toast();
            menu = new MenuPopup();
            Controls.Add(menu);
            Controls.Add(toast);
            Controls.Add(activity);
            Controls.Add(sidebar);

            Inicio = new PageInicio(this);
            Boost = new PageBoost(this);
            Optimizar = new PageOptimizar(this);
            Juegos = new PageJuegos(this);
            Equipo = new PageEquipo(this);
            Limpieza = new PageLimpieza(this);
            Arranque = new PageArranque(this);
            Apps = new PageApps(this);
            Herramientas = new PageHerramientas(this);
            Preferencias = new PagePreferencias(this);
            Medir = new PageMedir(this);
            Historial = new PageHistorial(this);
            pages.AddRange(new Page[] { Inicio, Boost, Medir, Optimizar, Juegos, Equipo, Limpieza, Arranque, Apps, Herramientas, Preferencias, Historial });
            foreach (Page p in pages)
            {
                sidebar.Add(p.Key, p.Title, p.Glyph, p == Historial);
                Controls.Add(p);
            }

            sidebar.Navigate += key => Navigate(key);
            sidebar.RestartClicked += (s, e) => AskRestart();
            activity.ShownChanged += (s, e) => LayoutShell();
            activity.ActionClicked += OnActivityAction;

            InitModel();
            UpdateBanners();
            Navigate(Inicio.Key);
            LayoutShell();

            Application.AddMessageFilter(this);
            Logger.LineWritten += OnLogLine;
            FormClosed += (s, e) =>
            {
                Logger.LineWritten -= OnLogLine;
                Application.RemoveMessageFilter(this);
                StopEquipWatch();
                StopUninstallWatch();
                DisposeTray();
            };
            // El aviso de los datos de antes va el último: si hay los dos, es el que se queda a la vista, con lo del otro dentro.
            Shown += (s, e) => { StartAnalysis(); TellAutostart(); TellLegacyData(); };
            SyncAutoBoost();
            StartEquipWatch();
        }

        /// <summary>hidden = arranque con Windows: la ventana se crea oculta, junto al reloj, hasta que el usuario la pida.</summary>
        public MainForm(string screenshotDir, bool hidden) : this(screenshotDir)
        {
            startHidden = hidden && !Ui.Static;
            if (startHidden) ScheduleDiskCheck();
        }

        private static Icon MakeIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    Gfx.Prep(g);
                    g.Clear(Color.Transparent);
                    Sidebar.Brand(g, 2, 2, 28);
                }
                // Icon.FromHandle no es dueño del identificador: se clona y se libera el original.
                IntPtr h = bmp.GetHicon();
                try { using (Icon tmp = Icon.FromHandle(h)) return (Icon)tmp.Clone(); }
                finally { DestroyIcon(h); }
            }
        }

        // ------------------------------------------------------------------ ventana

        protected override bool ShowWithoutActivation { get { return Ui.Static; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                if (Ui.Static) cp.ExStyle |= 0x08000000;   // WS_EX_NOACTIVATE: las capturas nunca quitan el foco al juego
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int on = 1;
                if (Native.DwmSetWindowAttribute(Handle, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, 4) != 0)
                    Native.DwmSetWindowAttribute(Handle, Native.DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref on, 4);
            }
            catch (Exception ex) { Ui.Warn("barra de título oscura", ex); }
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            try { e.Graphics.Clear(Tk.Canvas); } catch { }
        }

        protected override void OnClientSizeChanged(EventArgs e)
        {
            base.OnClientSizeChanged(e);
            LayoutShell();
        }

        private void LayoutShell()
        {
            try
            {
                if (sidebar == null || WindowState == FormWindowState.Minimized) return;
                int cw = ClientSize.Width, ch = ClientSize.Height, sw = Tk.S(Tk.SidebarW);
                if (cw <= sw || ch <= 0) return;
                sidebar.SetBounds(0, 0, sw, ch);
                int ah = activity.Shown ? Tk.S(Tk.ActivityH) : 0;
                activity.SetBounds(sw, ch - Tk.S(Tk.ActivityH), cw - sw, Tk.S(Tk.ActivityH));
                foreach (Page p in pages) p.SetBounds(sw, 0, cw - sw, ch - ah);
                if (toast.Visible) toast.HideToast();
                menu.CloseMenu();
            }
            catch (Exception ex) { Ui.Warn("colocar ventana", ex); }
        }

        // ------------------------------------------------------------------ navegación

        internal Page Current { get { return current; } }

        internal void Navigate(string key)
        {
            foreach (Page p in pages)
            {
                if (p.Key != key) continue;
                if (p == current)
                {
                    try { p.Reselected(); }
                    catch (Exception ex) { Ui.Warn("volver a " + key, ex); }
                    return;
                }
                Page old = current;
                current = p;
                menu.CloseMenu();
                toast.HideToast();
                sidebar.Select(key);
                try
                {
                    p.Visible = true;
                    p.BringToFront();
                    activity.BringToFront();
                    if (old != null) old.Visible = false;
                    p.Arrange();
                    p.Shown();
                }
                catch (Exception ex) { Logger.Error("Mostrar página {0}: {1}", key, ex.ToString()); }
                return;
            }
        }

        // ------------------------------------------------------------------ avisos, diálogos, menú

        /// <summary>Aviso breve para acciones instantáneas y reversibles (nunca para errores).</summary>
        internal void ToastMsg(string text, string action, Action onAction)
        {
            if (Ui.Static && screenshotDir != null && !shotToasts) return;
            if (current == null) return;
            int x = current.Left + current.ColumnX;
            toast.ShowToast(text, action, onAction, x, current.ColumnW, current.Top + current.BodyBottom - Tk.S(16));
        }

        internal void ToastMsg(string text) { ToastMsg(text, null, null); }

        /// <summary>Lo que hay que contar si al arrancar no se pudo poner al día el inicio con Windows (ver BoostAuto.RefreshAutostart). Vacía si se pudo.</summary>
        private static List<string[]> AutostartTrouble()
        {
            List<string[]> lines = new List<string[]>();
            if (BoostAuto.RefreshTrouble == null) return lines;
            foreach (string what in BoostAuto.RefreshTrouble) lines.Add(new[] { "warn", BoostAuto.AutostartTitle, what });
            lines.Add(new[] { "info", "Qué puedes hacer", "Mira en la página Game Boost si «" + BoostAuto.AutostartTitle + "» sigue marcado y, si no, márcalo de nuevo." });
            return lines;
        }

        private void TellAutostart()
        {
            List<string[]> lines = AutostartTrouble();
            if (Ui.Static || lines.Count == 0) return;
            SetDetails("Inicio con Windows", lines);
            ShowResult(Tone.Warning, "El inicio con Windows no se pudo poner al día", true, false);
        }

        /// <summary>Cuenta qué pasó al arrancar con los datos de cuando el programa se llamaba FrameForge (ver LegacyData).</summary>
        private void TellLegacyData()
        {
            if (Ui.Static || LegacyData.Result == null) return;
            List<string[]> warnings = LegacyData.Result.Warnings();
            if (warnings.Count == 0)
            {
                if (LegacyData.Result.Outcome == LegacyOutcome.Copied)
                    ToastMsg("Tus datos de FrameForge, el nombre anterior de TweakLedger, ya están aquí.");
                return;
            }
            List<string[]> lines = new List<string[]>();
            foreach (string[] w in warnings) lines.Add(new[] { "warn", w[0], w[1] });
            lines.AddRange(AutostartTrouble());     // este aviso ocupa el sitio del otro: si lo había, se cuenta también aquí
            SetDetails("Tus datos de antes", lines);
            ShowResult(Tone.Warning, warnings[0][0], true, false);
        }

        /// <summary>Diálogo modal. En modo captura no se muestra nunca y devuelve "descartado".</summary>
        internal DialogAnswer Ask(DialogSpec spec)
        {
            if (Ui.Static) return new DialogAnswer();
            menu.CloseMenu();
            toast.HideToast();
            using (Bitmap shot = SnapshotClient())
            using (DialogForm d = new DialogForm(spec, shot, RectangleToScreen(ClientRectangle), false))
            {
                asking++;       // con un diálogo abierto, Game Boost automático espera: no puede cruzarse con lo que se está confirmando
                try { d.ShowDialog(this); }
                finally { asking--; }
                return d.Answer;
            }
        }

        /// <summary>Imagen del área cliente tal como está (fondo de los diálogos y base de las capturas).</summary>
        internal Bitmap SnapshotClient()
        {
            Bitmap client = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height));
            try
            {
                using (Bitmap full = new Bitmap(Width, Height))
                {
                    DrawToBitmap(full, new Rectangle(0, 0, Width, Height));
                    Point origin = PointToScreen(Point.Empty);
                    using (Graphics g = Graphics.FromImage(client))
                    {
                        g.DrawImage(full, new Rectangle(0, 0, client.Width, client.Height),
                                    new Rectangle(origin.X - Left, origin.Y - Top, client.Width, client.Height), GraphicsUnit.Pixel);
                        // DrawToBitmap pinta los controles hermanos sin respetar el orden de apilado, así que las
                        // superficies flotantes (aviso breve, menú) se vuelven a pintar encima, con su propia forma.
                        foreach (Control f in new Control[] { toast, menu })
                        {
                            if (!f.Visible || f.Width <= 0 || f.Height <= 0) continue;
                            using (Bitmap b = new Bitmap(f.Width, f.Height))
                            {
                                f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height));
                                if (f.Region != null)
                                {
                                    using (Region clip = f.Region.Clone())
                                    {
                                        clip.Translate(f.Left, f.Top);
                                        g.Clip = clip;
                                        g.DrawImageUnscaled(b, f.Left, f.Top);
                                        g.ResetClip();
                                    }
                                }
                                else g.DrawImageUnscaled(b, f.Left, f.Top);
                            }
                        }
                    }
                }
            }
            catch (Exception ex) { Ui.Warn("captura de fondo", ex); }
            return client;
        }

        internal void OpenMenu(Control anchor, string[] items, Action[] handlers)
        {
            Rectangle r = RectangleToClient(anchor.RectangleToScreen(anchor.ClientRectangle));
            FControl f = anchor as FControl;
            if (f != null) r.Inflate(-f.Halo, -f.Halo);
            menu.Open(r, items, handlers);
        }

        /// <summary>Abre el menú bajo un rectángulo dado en coordenadas de pantalla (botones pintados dentro de una lista).</summary>
        internal void OpenMenuAt(Rectangle screenRect, string[] items, Action[] handlers)
        {
            OpenMenuAt(screenRect, items, handlers, false);
        }

        /// <param name="atPoint">El rectángulo es el punto de un clic derecho: el menú nace ahí.</param>
        internal void OpenMenuAt(Rectangle screenRect, string[] items, Action[] handlers, bool atPoint)
        {
            OpenMenuAt(screenRect, items, handlers, atPoint, Rectangle.Empty);
        }

        /// <param name="screenWithin">Franja, en coordenadas de pantalla, de la que el menú no debe salirse por los lados.</param>
        internal void OpenMenuAt(Rectangle screenRect, string[] items, Action[] handlers, bool atPoint, Rectangle screenWithin)
        {
            Rectangle within = screenWithin.Width > 0 ? RectangleToClient(screenWithin) : Rectangle.Empty;
            menu.Open(RectangleToClient(screenRect), items, handlers, atPoint, within);
        }

        /// <summary>Solo para las capturas: cierra el menú abierto.</summary>
        internal void CloseMenuForShot() { menu.CloseMenu(); }

        internal void PostUi(Action a)
        {
            if (a == null) return;
            try
            {
                if (IsDisposed || !IsHandleCreated) return;
                BeginInvoke((Action)(() =>
                {
                    try { a(); }
                    catch (Exception ex) { Logger.Error("Interfaz: {0}", ex.ToString()); }
                }));
            }
            catch (InvalidOperationException) { /* ventana cerrada */ }
        }

        internal static void OpenFolder(string path)
        {
            if (Ui.Static) return;
            string explorer = Path.Combine(Path.GetDirectoryName(Environment.SystemDirectory), "explorer.exe");
            // Con los permisos normales del usuario: desde una ventana del Explorador con los de TweakLedger se abriría como
            // administrador todo lo demás. En otro hilo, porque espera a que el Explorador responda.
            System.Threading.ThreadPool.QueueUserWorkItem(state =>
            {
                string error = Unelevated.Start(explorer, "\"" + path + "\"", null);
                if (error != null) Logger.Warn("No se pudo abrir {0}: {1}", path, error);
            });
        }

        internal static void CopyText(string text)
        {
            if (Ui.Static) return;
            try { Clipboard.SetText(string.IsNullOrEmpty(text) ? " " : text); }
            catch (Exception ex) { Logger.Warn("No se pudo copiar al portapapeles: {0}", ex.Message); }
        }

        // ------------------------------------------------------------------ teclado y rueda

        public bool PreFilterMessage(ref Message m)
        {
            try
            {
                const int WM_KEYDOWN = 0x100, WM_LBUTTONDOWN = 0x201, WM_RBUTTONDOWN = 0x204, WM_NCLBUTTONDOWN = 0xA1, WM_MOUSEWHEEL = 0x20A;
                if (m.Msg == WM_KEYDOWN)
                {
                    Keys k = (Keys)(int)m.WParam;
                    if ((k == Keys.Tab || k == Keys.Up || k == Keys.Down || k == Keys.Left || k == Keys.Right) && !Ui.KeyboardMode)
                    {
                        Ui.KeyboardMode = true;
                        Control f = FindFocused(this);
                        if (f != null) f.Invalidate();
                    }
                }
                else if (m.Msg == WM_LBUTTONDOWN || m.Msg == WM_RBUTTONDOWN || m.Msg == WM_NCLBUTTONDOWN)
                {
                    if (Ui.KeyboardMode)
                    {
                        Ui.KeyboardMode = false;
                        Control f = FindFocused(this);
                        if (f != null) f.Invalidate();
                    }
                    if (menu.IsOpen && m.HWnd != menu.Handle) menu.CloseMenu();
                }
                else if (m.Msg == WM_MOUSEWHEEL)
                {
                    Control c = Control.FromChildHandle(WindowFromPoint(Cursor.Position));
                    int delta = (short)((long)m.WParam >> 16);
                    while (c != null)
                    {
                        VList v = c as VList;
                        if (v != null) { v.Wheel(delta); return true; }
                        LogView l = c as LogView;
                        if (l != null) { l.Wheel(delta); return true; }
                        c = c.Parent;
                    }
                }
            }
            catch (Exception ex) { Ui.Warn("filtro de mensajes", ex); }
            return false;
        }

        private static Control FindFocused(Control root)
        {
            ContainerControl cc = root as ContainerControl;
            Control c = cc != null ? cc.ActiveControl : null;
            while (c is ContainerControl && ((ContainerControl)c).ActiveControl != null) c = ((ContainerControl)c).ActiveControl;
            return c;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            try
            {
                if (e.Control && e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D9 && e.KeyCode - Keys.D1 < pages.Count)
                {
                    Navigate(pages[e.KeyCode - Keys.D1].Key);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
                else if (e.KeyCode == Keys.F5 && current != null) { current.Reload(); e.Handled = true; }
                else if (e.Control && e.KeyCode == Keys.F)
                {
                    Navigate(Optimizar.Key);
                    Optimizar.FocusSearch();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
                else if (e.Control && e.KeyCode == Keys.Enter && current == Optimizar && Staged.Count > 0)
                {
                    ReviewStaged();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            }
            catch (Exception ex) { Ui.Warn("atajo de teclado", ex); }
        }

        // ------------------------------------------------------------------ cierre

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (Ui.Static || e.CloseReason != CloseReason.UserClosing) return;
            if (!exiting && tray != null && tray.Visible && BoostAuto.Enabled)
            {
                // Con Game Boost automático, cerrar la ventana la deja junto al reloj: TweakLedger tiene que seguir abierto para
                // ver cuándo se abre un juego. Para salir del todo está el menú de su icono.
                e.Cancel = true;
                HideToTray();
                return;
            }
            if (Busy)
            {
                // No se deja cerrar a mitad de una tarea: el sistema podría quedar con cambios a medias.
                e.Cancel = true;
                DialogSpec d = new DialogSpec();
                d.Kind = DialogKind.Info;
                d.Title = "Hay una tarea en curso";
                d.Body = "Espera a que termine antes de cerrar TweakLedger, para no dejar cambios a medias.";
                d.Cancel = "Entendido";
                Ask(d);
                return;
            }
            if (Staged.Count > 0)
            {
                DialogSpec d = new DialogSpec();
                d.Title = Copy.N(Staged.Count, "Tienes {0} cambio sin aplicar", "Tienes {0} cambios sin aplicar");
                d.Body = "Si sales ahora se descartan. Tu PC queda como está.";
                d.Cancel = "Salir sin aplicar";
                d.Action = "Seguir aquí";
                if (Ask(d).Result != 0) e.Cancel = true;
            }
        }
    }
}
