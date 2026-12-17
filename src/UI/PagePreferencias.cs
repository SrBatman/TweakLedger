using System;
using System.Collections.Generic;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Preferencias: ajustes de comodidad de Windows que no cambian el rendimiento. Cada interruptor muestra el
    /// estado real del equipo y se aplica al instante; el valor original queda en Historial, como con los ajustes.
    /// </summary>
    internal sealed class PagePreferencias : Page
    {
        private readonly HashSet<string> working = new HashSet<string>();
        private readonly Dictionary<string, string> errors = new Dictionary<string, string>();
        private List<Preference> prefs;

        public PagePreferencias(MainForm app)
            : base(app, "preferencias", "Preferencias", "Comodidad de Windows. No cambian el rendimiento y se pueden revertir", Tk.IcPrefs)
        {
            List.Toggled += OnToggled;
        }

        public override void Shown() { Rebuild(); }
        public override void Reload() { Rebuild(); }
        public override void DataChanged() { if (Visible) Rebuild(); }

        public override void BusyChanged()
        {
            base.BusyChanged();
            if (Visible) Rebuild();
        }

        private static string RowId(Preference p) { return "pref-" + p.Id; }

        private void Rebuild()
        {
            List<Row> rows = new List<Row>();
            try
            {
                if (prefs == null) prefs = Preferences.Available();
                bool can = App.CanChange;
                foreach (string group in Preferences.Groups)
                {
                    bool head = false;
                    foreach (Preference p in prefs)
                    {
                        if (p.Group != group) continue;
                        if (!head) { rows.Add(Row.Section(group, null)); head = true; }
                        Row r = Row.Item(RowId(p), p.Title, p.Note);
                        r.Data = p;
                        if (working.Contains(p.Id)) r.Busy = true;
                        else
                        {
                            r.Trail = Trail.Toggle;
                            r.On = Preferences.Get(p);
                            r.Disabled = !can;
                        }
                        if (p.Effect != null) r.Tag(p.Effect, Tone.Neutral);
                        string err;
                        if (errors.TryGetValue(p.Id, out err)) r.Error = err;
                        rows.Add(r);
                    }
                }
                rows.Add(Row.Foot("El interruptor muestra cómo está tu Windows ahora. Lo que cambies aquí queda en Historial y vuelve a como estaba con Revertir."));
            }
            catch (Exception ex)
            {
                Logger.Error("Preferencias: {0}", ex.ToString());
                rows.Clear();
                rows.Add(Row.EmptyState(Tk.IcWarning, "No se pudieron leer las preferencias de Windows.", null, true));
            }
            List.SetRows(rows);
        }

        private void OnToggled(Row r)
        {
            Preference p = r.Data as Preference;
            if (p == null) return;
            Change(p, r.On, true);
        }

        /// <summary>Aplica el cambio en segundo plano (avisar a Windows puede tardar un instante) y ofrece deshacerlo.</summary>
        private void Change(Preference p, bool on, bool offerUndo)
        {
            if (Ui.Static || App.Busy || working.Contains(p.Id)) { Rebuild(); return; }
            working.Add(p.Id);
            Rebuild();
            string err = null;
            App.RunRead("preferencia " + p.Id, () => { err = Preferences.Set(p, on); }, error =>
            {
                working.Remove(p.Id);
                if (error != null) err = error.Message;
                if (err != null)
                {
                    errors[p.Id] = "No se pudo cambiar: " + Copy.Reason(err);
                    Logger.Warn("Preferencia {0}: {1}", p.Id, err);
                }
                else
                {
                    errors.Remove(p.Id);
                    string text = (on ? "Activado: " : "Desactivado: ") + p.Title;
                    if (offerUndo) App.ToastMsg(text, "Deshacer", () => Change(p, !on, false));
                    else App.ToastMsg(text);
                }
                App.NotifyData();
            });
        }
    }
}
