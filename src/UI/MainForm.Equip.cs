using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Vigilancia de solo lectura del equipo. Mientras hay un juego abierto se mide la temperatura de la gráfica, se avisa si
    /// llega a su límite y, al cerrarlo, se guarda la máxima de la sesión; cuando TweakLedger arranca oculto con Windows se mira
    /// la salud de los discos y solo se avisa si alguno va mal. Nada de esto cambia el sistema. En modo captura no arranca.
    /// </summary>
    public sealed partial class MainForm
    {
        private Timer equipTimer, diskTimer;
        private readonly ThermalWatch thermalWatch = new ThermalWatch();
        private readonly Dictionary<string, double> thermalPeaks = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        private string balloonAnchor;      // fila de Equipo que abre el clic en la última notificación de Windows, o null

        /// <summary>Juego cuya temperatura se está siguiendo ahora, o null.</summary>
        internal string ThermalGame { get { return thermalWatch.Game; } }

        internal void StartEquipWatch()
        {
            if (Ui.Static || equipTimer != null) return;
            equipTimer = new Timer();
            equipTimer.Interval = 5000;
            equipTimer.Tick += (s, e) => EquipTick();
            equipTimer.Start();
        }

        /// <summary>
        /// Arranque con Windows: el análisis no corre hasta que se abre la ventana, así que los discos se miran aparte, con el
        /// equipo ya asentado, para poder avisar aunque el usuario no abra TweakLedger en semanas.
        /// </summary>
        private void ScheduleDiskCheck()
        {
            if (Ui.Static || diskTimer != null) return;
            diskTimer = new Timer();
            diskTimer.Interval = 90000;
            diskTimer.Tick += (s, e) => { diskTimer.Stop(); CheckDisksQuietly(); };
            diskTimer.Start();
        }

        private void StopEquipWatch()
        {
            try
            {
                if (equipTimer != null) { equipTimer.Stop(); equipTimer.Dispose(); equipTimer = null; }
                if (diskTimer != null) { diskTimer.Stop(); diskTimer.Dispose(); diskTimer = null; }
            }
            catch { }
        }

        /// <summary>Lee la temperatura de las tarjetas gráficas y anota la más alta que se ha visto de cada una.</summary>
        internal List<GpuThermal> SampleThermals()
        {
            List<GpuThermal> l = GpuSensors.Read();
            foreach (GpuThermal t in l)
            {
                string key = t.Name ?? "";
                double max;
                if (!thermalPeaks.TryGetValue(key, out max) || t.Celsius > max) thermalPeaks[key] = t.Celsius;
            }
            return l;
        }

        /// <summary>La temperatura más alta medida a esa tarjeta desde que se abrió TweakLedger (0 = aún no se ha medido).</summary>
        internal double ThermalPeak(string gpu)
        {
            double v;
            return thermalPeaks.TryGetValue(gpu ?? "", out v) ? v : 0;
        }

        private void EquipTick()
        {
            try
            {
                string game = BoostAuto.RunningGame();
                GpuThermal reading = game != null ? ThermalRules.Hottest(SampleThermals()) : null;
                ThermalWatch.Result res = thermalWatch.Tick(game, reading, DateTime.Now);
                if (res.Hot != null) NotifyHot(game, res.Hot);
                if (res.Ended != null) SessionEnded(res.Ended);
            }
            catch (Exception ex) { Logger.Warn("Vigilancia de temperatura: {0}", ex.Message); }
        }

        /// <summary>La gráfica acaba de llegar a su límite con un juego abierto.</summary>
        private void NotifyHot(string game, GpuThermal t)
        {
            string text = EquipText.HotNow(t);
            Logger.Warn("Temperatura con {0}: {1}", game, text);
            // Con un juego a pantalla completa Windows suele guardar las notificaciones: el aviso que no se pierde es el de
            // la sesión, que queda en Inicio y en Equipo al cerrar el juego.
            if (InTray) Balloon("Tarjeta gráfica muy caliente", text, ToolTipIcon.Warning, "temps");
            else ToastMsg(text, "Ver", () => OpenEquipo("temps"));
        }

        private void SessionEnded(ThermalSession s)
        {
            Logger.Info("Sesión de juego: {0}, {1} min, gráfica a {2} °C como máximo", s.Game, s.Minutes, s.PeakC.ToString("0.0", CultureInfo.InvariantCulture));
            Persist(EquipmentReport.ThermalKey, s.Format());
            if (Report != null && Report.Equip != null)
            {
                Report.Equip.LastSession = s;
                RebuildEquipFindings();
            }
            NotifyData();
            if (s.Level < 1) return;
            string text = EquipText.HotSession(s);
            if (InTray) Balloon("La gráfica llegó a su límite", text, ToolTipIcon.Warning, "temps");
            else ToastMsg(text, "Ver", () => OpenEquipo("temps"));
        }

        /// <summary>Rehace los avisos de Inicio que salen de la lectura del equipo, sin esperar a otro análisis.</summary>
        private void RebuildEquipFindings()
        {
            if (Report == null || Report.Equip == null) return;
            // El aviso de la velocidad de la memoria ("ram-profile") es del analizador, no de esta lectura: se conserva.
            Report.Findings.RemoveAll(f => f.Page == EquipmentReport.PageKey && f.Anchor != "ram-profile");
            Report.Findings.AddRange(Report.Equip.Findings());
            Report.Findings.Sort((a, b) => a.Severity.CompareTo(b.Severity));
            AdviceStamp++;
        }

        /// <summary>Sustituye la lectura del equipo por una nueva (F5 en la página Equipo) y rehace sus avisos de Inicio.</summary>
        internal void SetEquip(EquipmentReport fresh)
        {
            if (Report == null || fresh == null) return;
            Report.Equip = fresh;
            RebuildEquipFindings();
            NotifyData();
        }

        /// <summary>El usuario eligió otra marca para las guías de BIOS: los pasos de Inicio se redactan de nuevo.</summary>
        internal void BrandChanged()
        {
            AdviceStamp++;
            NotifyData();
        }

        internal void OpenEquipo(string anchor)
        {
            Navigate(Equipo.Key);
            Equipo.Reveal(anchor);
        }

        /// <summary>Notificación de Windows desde el icono junto al reloj (solo existe con Game Boost automático).</summary>
        private void Balloon(string title, string text, ToolTipIcon icon, string anchor)
        {
            if (tray == null || !tray.Visible) return;
            try
            {
                balloonAnchor = anchor;
                tray.ShowBalloonTip(10000, Lang.T(title), Lang.T(text), icon);
            }
            catch { }
        }

        private void BalloonClicked()
        {
            string anchor = balloonAnchor;
            balloonAnchor = null;
            if (anchor == null) return;
            ShowFromTray();
            OpenEquipo(anchor);
        }

        private void CheckDisksQuietly()
        {
            // Si la ventana ya se abrió, el análisis completo ya miró los discos y lo cuenta en Inicio.
            if (Ui.Static || !InTray || Report != null || Analyzing) return;
            List<DiskInfo> disks = null;
            RunRead("salud de los discos", () => { disks = EquipmentReport.ReadDisks(); }, error =>
            {
                if (error != null || disks == null) return;
                DiskInfo worst = DiskRules.Worst(disks);
                string sig = DiskRules.Signature(disks), seen = Recall("diskAlert", "");
                if (worst == null)
                {
                    if (seen.Length > 0) Persist("diskAlert", "");
                    return;
                }
                // "En riesgo" se avisa en cada arranque; "Atención", una sola vez mientras el disco no cuente algo nuevo.
                if (worst.Verdict.Level != DiskLevel.Bad && seen == sig) return;
                Persist("diskAlert", sig);
                string[] alert = DiskRules.Alert(worst);
                Logger.Warn("Salud de los discos: {0}. {1}", alert[0], alert[1]);
                Balloon(alert[0], alert[1], ToolTipIcon.Warning, "disk-" + worst.Number);
            });
        }
    }
}
