using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Game Boost automático. Mientras está activado, TweakLedger vive junto al reloj: cerrar la ventana solo la oculta, un
    /// temporizador mira cada pocos segundos si hay un juego abierto y BoostAutoLogic decide cuándo activar y desactivar.
    /// Nunca abre diálogos ni quita el foco (el usuario está abriendo un juego) y espera si hay otra tarea o un diálogo abierto.
    /// En modo captura no arranca nada de esto.
    /// </summary>
    public sealed partial class MainForm
    {
        /// <summary>La ventana está oculta junto al reloj: un error inesperado solo se anota, no interrumpe el juego con un aviso.</summary>
        internal static bool InTray;

        private NotifyIcon tray;
        private ToolStripMenuItem trayAuto;
        private Timer autoTimer;
        private readonly BoostAutoLogic autoLogic = new BoostAutoLogic();
        private bool startHidden, exiting, autoStateLoaded;
        private int asking;      // diálogos propios abiertos ahora mismo

        internal bool AutoBoost { get { return BoostAuto.Enabled; } }

        /// <summary>Game Boost está activo y se desactivará solo al cerrar el juego.</summary>
        internal bool AutoOwned { get { return autoLogic.Owned && GameBoost.Active; } }

        internal string AutoGame { get { return autoLogic.Game; } }

        // ------------------------------------------------------------------ vigilancia

        /// <summary>Arranca o para la vigilancia de juegos y el icono junto al reloj según la preferencia guardada.</summary>
        internal void SyncAutoBoost()
        {
            if (Ui.Static) return;
            try
            {
                // Sin permisos de administrador Game Boost no puede cambiar nada: no se vigila ni se deja el icono junto al reloj.
                if (BoostAuto.Enabled && CanChange)
                {
                    if (!autoStateLoaded)
                    {
                        // Si TweakLedger se cerró (o el PC se apagó) con Game Boost activado por un juego, al volver se sabe
                        // que era del modo automático y se desactiva solo en cuanto no haya ningún juego abierto.
                        autoStateLoaded = true;
                        lock (UserSettings.Gate)
                        {
                            UserSettings s = UserSettings.Current;
                            autoLogic.Owned = s.BoostAutoOwned && s.BoostActive;
                            autoLogic.Game = autoLogic.Owned ? s.BoostAutoGame : null;
                        }
                    }
                    EnsureTray();
                    tray.Visible = true;
                    if (autoTimer == null)
                    {
                        autoTimer = new Timer();
                        autoTimer.Interval = 3000;
                        autoTimer.Tick += (s, e) => AutoTick();
                    }
                    autoTimer.Start();
                }
                else
                {
                    if (autoTimer != null) autoTimer.Stop();
                    autoLogic.Owned = false;
                    autoLogic.Game = null;
                    autoLogic.Suppressed = false;
                    autoStateLoaded = false;
                    if (tray != null) tray.Visible = false;
                    if (InTray) ShowFromTray();      // sin icono no habría forma de volver a la ventana
                }
                UpdateTray();
            }
            catch (Exception ex) { Ui.Warn("Game Boost automático", ex); }
        }

        private void AutoTick()
        {
            try
            {
                if (Ui.Static || Busy || asking > 0 || !CanChange || !BoostAuto.Enabled) return;
                string game = BoostAuto.RunningGame();
                bool owned = autoLogic.Owned;
                string before = autoLogic.Game;
                BoostAutoLogic.Act act = autoLogic.Tick(game, GameBoost.Active, DateTime.UtcNow);
                if (act == BoostAutoLogic.Act.Activate)
                {
                    Logger.Info("Game Boost automático: se abrió {0}", game);
                    Boost.ActivateAuto(game, ok =>
                    {
                        if (ok) autoLogic.Activated(game);
                        else autoLogic.Failed(BoostAutoLogic.Act.Activate, DateTime.UtcNow);
                        SaveAutoState();
                        UpdateTray();
                    });
                }
                else if (act == BoostAutoLogic.Act.Deactivate)
                {
                    string closed = autoLogic.Game;
                    Logger.Info("Game Boost automático: se cerró {0}", closed ?? "el juego");
                    Boost.DeactivateAuto(closed, ok =>
                    {
                        if (ok) autoLogic.Deactivated();
                        else autoLogic.Failed(BoostAutoLogic.Act.Deactivate, DateTime.UtcNow);
                        SaveAutoState();
                        UpdateTray();
                    });
                }
                if (owned != autoLogic.Owned || before != autoLogic.Game)
                {
                    SaveAutoState();
                    NotifyData();
                }
                UpdateTray();
            }
            catch (Exception ex) { Ui.Warn("Game Boost automático", ex); }
        }

        private void SaveAutoState()
        {
            lock (UserSettings.Gate)
            {
                UserSettings s = UserSettings.Current;
                if (s.BoostAutoOwned == autoLogic.Owned && s.BoostAutoGame == autoLogic.Game) return;
                s.BoostAutoOwned = autoLogic.Owned;
                s.BoostAutoGame = autoLogic.Game;
                s.Save();
            }
        }

        /// <summary>Activa o desactiva Game Boost automático (la casilla de su página y el menú del icono).</summary>
        internal void SetAutoBoost(bool on)
        {
            if (Ui.Static || Busy || (on && !CanChange)) return;
            BoostAuto.SetEnabled(on);
            SyncAutoBoost();
            NotifyData();
            if (on) ToastMsg("Game Boost automático activado. Al cerrar la ventana, TweakLedger se queda junto al reloj.");
            else if (Backup.HasEntries(BoostAuto.TweakId))
            {
                // Sin modo automático no tiene sentido que TweakLedger se abra con Windows: su tarea de inicio se quita también.
                RevertOne(BoostAuto.TweakId, BoostAuto.AutostartTitle);
            }
        }

        /// <summary>Crea o quita la tarea que abre TweakLedger junto al reloj al iniciar sesión. Pasa por el diario como cualquier ajuste.</summary>
        internal void SetAutostart(bool on)
        {
            if (Ui.Static || Busy || !CanChange) return;
            Tweak t = Find(BoostAuto.TweakId);
            if (t == null) return;
            if (on) RunBatch(new List<Tweak> { t }, new List<Tweak>(), false);
            else if (Backup.HasEntries(t.Id)) RevertOne(t.Id, Meta.Title(t));
            else
            {
                // La tarea existe pero no está en el diario (lo borró una reinstalación, por ejemplo): se quita igualmente.
                string err = null;
                RunTask("Quitando el inicio con Windows…", ctx => { if (Tasks.Delete(BoostAuto.TaskName, out err)) Tasks.Delete(BoostAuto.LegacyTaskName, out err); }, ctx =>
                {
                    if (err != null || ctx.Error != null)
                        ShowResult(Tone.Warning, Lang.F("No se pudo quitar la tarea de inicio. {0}", Copy.Reason(err ?? ctx.Error.Message)), false, false);
                    else HideActivity();
                    RefreshStates(null);
                });
            }
        }

        // ------------------------------------------------------------------ icono junto al reloj

        private void EnsureTray()
        {
            if (tray != null) return;
            tray = new NotifyIcon();
            tray.Icon = Icon ?? SystemIcons.Application;
            tray.Text = AppInfo.Name;
            ContextMenuStrip m = new ContextMenuStrip();
            ToolStripMenuItem open = new ToolStripMenuItem();
            open.Font = new Font(open.Font, FontStyle.Bold);
            open.Click += (s, e) => ShowFromTray();
            trayAuto = new ToolStripMenuItem();
            trayAuto.Click += (s, e) => SetAutoBoost(!BoostAuto.Enabled);
            ToolStripMenuItem quit = new ToolStripMenuItem();
            quit.Click += (s, e) => ExitFromTray();
            m.Items.Add(open);
            m.Items.Add(trayAuto);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(quit);
            m.Opening += (s, e) =>
            {
                open.Text = Lang.T("Abrir TweakLedger");
                trayAuto.Text = Lang.T("Game Boost automático");
                quit.Text = Lang.T("Salir de TweakLedger");
                trayAuto.Checked = BoostAuto.Enabled;
                trayAuto.Enabled = !Busy;
            };
            tray.ContextMenuStrip = m;
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowFromTray(); };
            tray.BalloonTipClicked += (s, e) => BalloonClicked();
        }

        private void UpdateTray()
        {
            if (tray == null) return;
            try
            {
                string state = null;
                if (GameBoost.Active) state = AutoOwned && !string.IsNullOrEmpty(autoLogic.Game) ? Lang.F("Game Boost activo ({0})", autoLogic.Game) : "Game Boost activo";
                else if (BoostAuto.Enabled) state = "esperando a que abras un juego";
                string text = state == null ? AppInfo.Name : AppInfo.Name + " · " + Lang.T(state);
                tray.Text = text.Length > 63 ? text.Substring(0, 63) : text;   // Windows no admite más
            }
            catch { }
        }

        private void HideToTray()
        {
            InTray = true;
            Hide();
            if (tray == null || Recall("trayTip", null) != null) return;
            Persist("trayTip", "1");
            balloonAnchor = null;      // este aviso no lleva a ninguna fila
            try
            {
                tray.ShowBalloonTip(6000, Lang.T("TweakLedger sigue abierto"),
                    Lang.T("Se queda junto al reloj para activar Game Boost cuando abras un juego. Para cerrarlo del todo: clic derecho en su icono y «Salir de TweakLedger»."),
                    ToolTipIcon.Info);
            }
            catch { }
        }

        /// <summary>Muestra la ventana y la trae al frente (desde el icono, o cuando se vuelve a abrir TweakLedger estando ya abierto).</summary>
        internal void ShowFromTray()
        {
            try
            {
                InTray = false;
                startHidden = false;
                Show();
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                Activate();
                // Cuando lo pide otro proceso, Windows no deja pasar al frente sin este rodeo.
                bool top = TopMost;
                TopMost = true;
                TopMost = top;
            }
            catch (Exception ex) { Ui.Warn("mostrar la ventana", ex); }
        }

        private void ExitFromTray()
        {
            exiting = true;
            try
            {
                if (Busy || Staged.Count > 0) ShowFromTray();    // el cierre va a preguntar: que se vea la ventana
                Close();
            }
            finally { exiting = false; }
        }

        private void DisposeTray()
        {
            try
            {
                if (autoTimer != null) { autoTimer.Stop(); autoTimer.Dispose(); autoTimer = null; }
                if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            }
            catch { }
        }

        protected override void SetVisibleCore(bool value)
        {
            if (value && startHidden)
            {
                // Arranque con Windows: la ventana se crea (hace falta para recibir avisos de otros hilos) pero no se enseña.
                if (!IsHandleCreated) CreateHandle();
                InTray = true;
                base.SetVisibleCore(false);
                return;
            }
            base.SetVisibleCore(value);
        }
    }
}
