using System;
using System.Collections.Generic;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Preferencias: el idioma de TweakLedger y ajustes de comodidad de Windows que no cambian el rendimiento. Cada interruptor
    /// muestra el estado real del equipo y se aplica al instante; el valor original queda en Historial, como con los ajustes.
    /// </summary>
    internal sealed class PagePreferencias : Page
    {
        private readonly HashSet<string> working = new HashSet<string>();
        private readonly Dictionary<string, string> errors = new Dictionary<string, string>();
        private List<Preference> prefs;
        private const string LanguageRow = "language";

        public PagePreferencias(MainForm app)
            : base(app, "preferencias", "Preferencias", "El idioma de TweakLedger y la comodidad de Windows. No cambian el rendimiento", Tk.IcPrefs)
        {
            List.Toggled += OnToggled;
            List.ButtonClicked += r => { if (r.Id == LanguageRow) App.OpenLanguageMenu(List.RectangleToScreen(List.ButtonRect(r))); };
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
            rows.Add(Row.Section(AppInfo.Name, null));
            Row language = Row.Item(LanguageRow, "Idioma (Language)", "El de los menús, los avisos y los informes. El registro técnico se queda en español");
            language.Trail = Trail.Button;
            language.Button = Lang.Choice.Length > 0 ? Lang.Current.Name : Lang.F("Automático: {0}", Lang.Current.Name);
            language.ButtonKind = BtnKind.Secondary;
            rows.Add(language);
            int own = rows.Count;               // lo de TweakLedger sigue ahí aunque Windows no se deje leer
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
                rows.Add(Row.Foot("Cada interruptor muestra cómo está tu Windows ahora. Lo que cambies con él queda en Historial y vuelve a como estaba con Revertir."));
            }
            catch (Exception ex)
            {
                Logger.Error("Preferencias: {0}", ex.ToString());
                rows.RemoveRange(own, rows.Count - own);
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
                    errors[p.Id] = Lang.F("No se pudo cambiar: {0}", Copy.Reason(err));
                    Logger.Warn("Preferencia {0}: {1}", p.Id, err);
                }
                else
                {
                    errors.Remove(p.Id);
                    string text = Lang.F(on ? "Activado: {0}" : "Desactivado: {0}", p.Title);
                    if (offerUndo) App.ToastMsg(text, "Deshacer", () => Change(p, !on, false));
                    else App.ToastMsg(text);
                }
                App.NotifyData();
            });
        }
    }
}
