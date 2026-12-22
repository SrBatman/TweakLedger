using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Apps (ux-spec 5B, visual-spec 7.6): quitar apps preinstaladas (nada marcado de antemano, siempre con
    /// confirmación) y los tres niveles reversibles de Office, con la desinstalación aparte por ser de un solo sentido.
    /// </summary>
    internal sealed class PageApps : Page
    {
        private static readonly string[] OfficeLabel = { "Normal", "En reposo", "Desactivado" };
        private static readonly string[] OfficeLine =
        {
            "Office funciona como siempre, con su servicio y sus tareas siempre activos.",
            "Office funciona, pero su servicio y sus tareas dejan de estar activos todo el tiempo. Puede tardar un poco más en abrir y se actualiza cuando lo usas.",
            "Las apps de Office no abren hasta que lo reactives. Tus documentos no se tocan."
        };
        private static readonly string[] OfficeApps = { "WINWORD", "EXCEL", "POWERPNT", "OUTLOOK", "ONENOTE", "MSACCESS", "MSPUB" };

        private readonly FButton remove;
        private readonly HashSet<string> chosen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> errors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private bool showLocked;
        private string removingName;
        private int officeChoice = -1;

        public PageApps(MainForm app)
            : base(app, "apps", "Apps", "Quita apps preinstaladas y decide cuánto trabaja Office de fondo", Tk.IcApps)
        {
            UseTabs(new[] { "Preinstaladas", "Office" });
            UseBar();
            remove = new FButton("Quitar apps", BtnKind.Danger);
            remove.Click += (s, e) => RemoveSelected();
            Bar.AddButton(remove);

            List.CheckChanged += r =>
            {
                AppxInfo a = r.Data as AppxInfo;
                if (a == null) return;
                if (r.Checked) chosen.Add(a.Name); else chosen.Remove(a.Name);
                UpdateBar();
            };
            List.Expanding += r =>
            {
                AppxInfo a = r.Data as AppxInfo;
                if (a == null) return;
                r.Details = new List<Detail>();
                r.Details.Add(Detail.KeyValue("Paquete", a.Name));
                r.Details.Add(Detail.KeyValue("Grupo", a.Group));
            };
            List.DisclosureClicked += r => { showLocked = !showLocked; Rebuild(); };
            List.Action += OnAction;
        }

        public void ShowTab(int index)
        {
            if (index == 1 && !OfficeInstalled) index = 0;
            Tabs.Selected = index;
            List.ScrollToTop();
            Rebuild();
        }

        private bool OfficeInstalled { get { return App.OfficeInfo != null && App.OfficeInfo.Installed; } }

        protected override void OnTabChanged() { List.ScrollToTop(); Rebuild(); }

        public override void Shown()
        {
            if (!App.AppsLoaded && !App.AppsLoading && App.SharedLoaded) App.LoadApps(null);
            Rebuild();
        }

        public override void Reload()
        {
            if (App.Busy) return;
            if (Tabs.Selected == 1) App.LoadStartup(null); else App.LoadApps(null);
        }

        public override void DataChanged() { if (Visible) Rebuild(); }

        public override void BusyChanged()
        {
            base.BusyChanged();
            remove.Enabled = !App.Busy && App.CanChange;
            remove.Tip = App.Busy ? Copy.BusyTip : null;
            if (Visible) Rebuild();
        }

        private void OnAction(Row r, string id)
        {
            if (id == "button") SelectSuggested();
            else if (id == "empty") Reload();
            else if (id == "apply") ApplyOffice();
            else if (id == "uninstall") UninstallOffice();
            else if (id.StartsWith("level")) { officeChoice = id[5] - '0'; List.Invalidate(); }
        }

        private void Rebuild()
        {
            // Sin Office (Hacer clic y ejecutar) no hay segunda pestaña: la tira se oculta y el cuerpo sube.
            bool office = OfficeInstalled;
            if (TabsShown != office)
            {
                if (!office) Tabs.Selected = 0;
                ShowTabs(office);
            }
            int count = 0;
            if (App.AppList != null) foreach (AppxInfo a in App.AppList) if (!a.Locked) count++;
            Tabs.SetCounts(new[] { App.AppList == null ? null : count.ToString(), null });
            List<Row> rows = new List<Row>();
            if (Tabs.Selected == 1 && office) BuildOffice(rows); else BuildApps(rows);
            List.SetRows(rows);
            UpdateBar();
        }

        private static Row Intro(string text)
        {
            return Row.Block("intro", w => Math.Max(Tk.S(Tk.IntroH), Gfx.WrapH(text, Tk.FBody, w) + Tk.S(16)), (im, r) =>
            {
                int h = Gfx.WrapH(text, Tk.FBody, r.Width);
                Gfx.Wrap(im.G, text, Tk.FBody, Tk.T2, r.X, r.Y + (r.Height - h) / 2, r.Width, h + Tk.S(2));
            });
        }

        // ------------------------------------------------------------------ preinstaladas

        private void UpdateBar()
        {
            int n = Tabs.Selected == 0 || !OfficeInstalled ? chosen.Count : 0;
            if (n > 0)
            {
                Bar.SetText(Copy.N(n, "{0} app seleccionada", "{0} apps seleccionadas"), null);
                remove.Text = Copy.N(n, "Quitar {0} app", "Quitar {0} apps");
                Bar.PerformLayout();
            }
            ShowBar(n > 0);
        }

        private void BuildApps(List<Row> rows)
        {
            if (App.AppList == null)
            {
                rows.Add(Intro("Buscando apps instaladas…"));
                for (int i = 0; i < 5; i++) rows.Add(Row.Bone());
                return;
            }
            if (!string.IsNullOrEmpty(App.AppsError) && App.AppList.Count == 0)
            {
                rows.Add(Row.EmptyState(Tk.IcWarning, "No se pudo leer la lista de apps.", "Reintentar", true));
                return;
            }
            List<AppxInfo> suggested = new List<AppxInfo>(), optional = new List<AppxInfo>(), locked = new List<AppxInfo>();
            foreach (AppxInfo a in App.AppList)
            {
                if (a.Locked) locked.Add(a);
                else if (a.Recommended) suggested.Add(a);
                else optional.Add(a);
            }
            foreach (string name in new List<string>(chosen))
            {
                bool still = false;
                foreach (AppxInfo a in App.AppList) if (a.Name == name && !a.Locked) still = true;
                if (!still) chosen.Remove(name);
            }
            rows.Add(Intro("Quitar una app no se puede deshacer desde TweakLedger. Puedes instalarla de nuevo desde Microsoft Store."));
            if (suggested.Count + optional.Count == 0)
            {
                Row empty = Row.EmptyState(Tk.IcApps, "No quedan apps preinstaladas que convenga quitar.", null, false);
                empty.Height = 200;
                rows.Add(empty);
            }
            if (suggested.Count > 0)
            {
                Row head = Row.Section("Sugeridas para quitar", suggested.Count.ToString());
                head.Button = "Seleccionar sugeridas";
                head.ButtonKind = BtnKind.Secondary;
                head.Disabled = !App.CanChange;
                rows.Add(head);
                foreach (AppxInfo a in suggested) rows.Add(AppRow(a));
            }
            if (optional.Count > 0)
            {
                rows.Add(Row.Section("Opcionales", optional.Count.ToString()));
                foreach (AppxInfo a in optional) rows.Add(AppRow(a));
            }
            if (locked.Count > 0)
            {
                rows.Add(Row.Disclose("locked", Copy.N(locked.Count, "{0} app protegida que TweakLedger nunca quita: la necesitan Windows, tus juegos o tus drivers.",
                                                       "{0} apps protegidas que TweakLedger nunca quita: Tienda, Xbox y Gaming Services, drivers y tus juegos."), showLocked));
                if (showLocked)
                {
                    foreach (AppxInfo a in locked)
                    {
                        Row r = Row.Item(null, a.Title, a.Note);
                        r.Dim = true;
                        r.Static = true;
                        r.Trail = Trail.Lock;
                        r.Tip = Copy.LockTip;
                        rows.Add(r);
                    }
                }
            }
        }

        private Row AppRow(AppxInfo a)
        {
            Row r = Row.Item("appx-" + a.Name, a.Title, a.Note);
            r.Data = a;
            r.Lead = Lead.Check;
            r.Checked = chosen.Contains(a.Name);
            r.Expandable = true;
            r.Disabled = !App.CanChange;
            if (removingName == a.Name) r.Busy = true;
            string err;
            if (errors.TryGetValue(a.Name, out err)) r.Error = err;
            return r;
        }

        private void SelectSuggested()
        {
            if (App.AppList == null) return;
            foreach (AppxInfo a in App.AppList) if (a.Recommended && !a.Locked) chosen.Add(a.Name);
            Rebuild();
        }

        /// <summary>Quitar apps no se puede deshacer: siempre pasa por D4, que nombra cada app.</summary>
        private void RemoveSelected()
        {
            if (Ui.Static || App.Busy || App.AppList == null) return;
            List<AppxInfo> list = new List<AppxInfo>();
            foreach (AppxInfo a in App.AppList) if (!a.Locked && chosen.Contains(a.Name)) list.Add(a);
            if (list.Count == 0) return;
            int n = list.Count;
            DialogSpec d = new DialogSpec();
            d.Kind = DialogKind.Danger;
            d.Title = Copy.N(n, "Quitar {0} app", "Quitar {0} apps");
            d.Action = d.Title;
            d.Body = "Se quitarán de tu cuenta de Windows:";
            d.Items = NameRows(list, false);
            d.ExpandItems = () => NameRows(list, true);
            d.Note("TweakLedger no puede deshacer esta acción. Si más adelante quieres alguna, instálala de nuevo desde Microsoft Store.");
            if (!App.Ask(d).Confirmed) return;

            int ok = 0, failed = 0;
            List<string[]> lines = new List<string[]>();
            App.RunTask("Quitando apps…", ctx =>
            {
                for (int i = 0; i < n; i++)
                {
                    AppxInfo a = list[i];
                    string name = a.Name;
                    ctx.Report(Lang.F("Quitando {0} de {1} · {2}", i + 1, n, a.Title), i, n);
                    ctx.Post(() => { removingName = name; Rebuild(); });
                    string err = Debloat.Remove(a);
                    if (err == null) { ok++; lines.Add(new[] { "ok", a.Title, "Quitada" }); }
                    else { failed++; lines.Add(new[] { "error", a.Title, Copy.Reason(err) }); }
                    string rowErr = err == null ? null : Lang.F("No se pudo quitar: {0}", Copy.Reason(err));
                    ctx.Post(() =>
                    {
                        removingName = null;
                        if (rowErr == null)
                        {
                            chosen.Remove(name);
                            errors.Remove(name);
                            if (App.AppList != null) App.AppList.RemoveAll(x => x.Name == name);
                        }
                        else errors[name] = rowErr;
                        Rebuild();
                    });
                }
                Logger.Info("Apps quitadas: {0} de {1}", ok, n);
            }, ctx =>
            {
                removingName = null;
                App.Persist("didPermanent", "1");
                string title = failed == 0 && ctx.Error == null
                    ? Copy.N(ok, "{0} app quitada", "{0} apps quitadas")
                    : Lang.Text(Lang.F("{0} de {1} apps quitadas.", ok, n), Copy.N(failed + (ctx.Error != null ? 1 : 0), "{0} no se pudo quitar.", "{0} no se pudieron quitar."));
                App.SetDetails(title, lines);
                App.ShowResult(failed == 0 && ctx.Error == null ? Tone.Success : Tone.Warning, title, failed > 0, false);
                App.LoadApps(null);
            });
        }

        private static List<Row> NameRows(List<AppxInfo> list, bool full)
        {
            List<Row> rows = new List<Row>();
            int show = (full || list.Count <= 7) ? list.Count : 6;   // con "y {n} más" caben sin desplazar el cuadro
            for (int i = 0; i < show; i++)
            {
                Row r = Row.Item(list[i].Name, list[i].Title, null);
                r.Static = true;
                rows.Add(r);
            }
            if (show < list.Count)
            {
                Row more = Row.Item("more", Lang.F("y {0} más", list.Count - show), null);
                more.Clickable = true;
                rows.Add(more);
            }
            return rows;
        }

        // ------------------------------------------------------------------ Office

        private int Choice { get { return officeChoice < 0 ? App.OfficeLevel : officeChoice; } }

        private void BuildOffice(List<Row> rows)
        {
            OfficeInfo o = App.OfficeInfo;
            rows.Add(Intro(string.IsNullOrEmpty(o.Version) ? o.Product : Lang.F("{0} · versión {1}", o.Product, o.Version)));
            rows.Add(Row.Section("Estado de Office", null));
            for (int i = 0; i < 3; i++)
            {
                int level = i;
                Row card = Row.Block("level" + i, w => CardHeight(level, w), (im, r) => DrawCard(im, r, level), "level" + i);
                card.GapBefore = i == 0 ? 0 : 8;
                rows.Add(card);
            }
            Row apply = Row.Block("apply", w => Tk.S(Tk.BtnM), (im, r) =>
            {
                int bw = Kit.ButtonWidth("Aplicar cambio", BtnKind.Primary, Tk.BtnM);
                im.Button("apply", new Rectangle(r.Right - bw, r.Y, bw, r.Height), "Aplicar cambio", BtnKind.Primary,
                          Choice != App.OfficeLevel && !im.Locked && App.CanChange, false, im.Locked ? Copy.BusyTip : null);
            }, "apply");
            apply.GapBefore = 16;
            rows.Add(apply);
            Row divider = Row.Block("divider", w => 1, (im, r) => Gfx.HLine(im.G, Tk.BorderSubtle, r.X, r.Right, r.Y));
            divider.GapBefore = 24;
            rows.Add(divider);
            const string opens = "Abre el desinstalador oficial de Microsoft. TweakLedger no puede deshacerlo.";
            Func<int> button = () => Kit.ButtonWidth("Desinstalar Office", BtnKind.Danger, Tk.BtnM);
            Row uninstall = Row.Block("uninstall", w => Tk.S(Tk.InlineCardH) + Gfx.FitExtra(opens, Tk.FBody, w - button() - Tk.S(48)), (im, r) =>
            {
                Kit.Container(im.G, r);
                int bw = button(), bh = Tk.S(Tk.BtnM);
                im.Button("uninstall", new Rectangle(r.Right - Tk.S(16) - bw, r.Y + (r.Height - bh) / 2, bw, bh), "Desinstalar Office", BtnKind.Danger,
                          !im.Locked && App.CanChange, false, im.Locked ? Copy.BusyTip : null);
                int tw = r.Width - bw - Tk.S(48);
                Gfx.Left(im.G, "Desinstalar Office", Tk.FRow, Tk.T1, r.X + Tk.S(16), r.Y + Tk.S(Tk.RowTitleY), tw, Tk.S(Tk.RowTitleH));
                Gfx.LeftFit(im.G, opens, Tk.FBody, Tk.T2, r.X + Tk.S(16), r.Y + Tk.S(Tk.RowSubY), tw, Tk.S(Tk.RowSubH) + r.Height - Tk.S(Tk.InlineCardH));
            }, "uninstall");
            uninstall.GapBefore = 24;
            rows.Add(uninstall);
        }

        private static int CardHeight(int level, int w)
        {
            int lines = Math.Max(1, (Gfx.WrapH(OfficeLine[level], Tk.FBody, w - Tk.S(44) - Tk.S(16)) + Tk.S(4)) / Tk.S(16));
            return Tk.S(64) + (lines - 1) * Tk.S(16);
        }

        /// <summary>Tarjeta de opción (5.7): elegida = radio relleno y tinte; el nivel real solo lleva la etiqueta "Actual".</summary>
        private void DrawCard(Im im, Rectangle r, int level)
        {
            Graphics g = im.G;
            string id = "level" + level;
            bool selected = Choice == level, hot = im.Hot(id), enabled = !im.Locked && App.CanChange;
            int rad = Tk.S(Tk.R10);
            Gfx.FillRR(g, Tk.Surface, r, rad);
            if (selected) Gfx.FillRR(g, Tk.A(Tk.Accent, Tk.AccentTintA), r, rad);
            Gfx.StrokeRR(g, selected ? Tk.A(Tk.Accent, Tk.AccentBorderA) : (!enabled ? Tk.BorderSubtle : (hot ? Tk.BorderStrong : Tk.BorderDefault)), r, rad);
            if (im.Focus(id)) Kit.FocusRing(g, r, Tk.R10);
            Kit.Radio(g, r.X + Tk.S(16), r.Y + Tk.S(16), selected, hot && enabled, !enabled);
            int right = r.Right - Tk.S(16);
            int tagY = r.Y + Tk.S(13);
            if (level != 0)
            {
                int w = Kit.TagWidth("Reversible");
                Kit.Tag(g, "Reversible", Tone.Neutral, right - w, tagY);
                right -= w + Tk.S(6);
            }
            if (App.OfficeLevel == level)
            {
                int w = Kit.TagWidth("Actual");
                Kit.Tag(g, "Actual", Tone.Accent, right - w, tagY);
                right -= w + Tk.S(6);
            }
            int tx = r.X + Tk.S(44);
            Gfx.Left(g, OfficeLabel[level], Tk.FRow, enabled ? Tk.T1 : Tk.T3, tx, r.Y + Tk.S(14), right - tx, Tk.S(18));
            Gfx.Wrap(g, OfficeLine[level], Tk.FBody, enabled ? Tk.T2 : Tk.T3, tx, r.Y + Tk.S(36), r.Right - Tk.S(16) - tx, r.Height - Tk.S(40));
            im.Area(id, r, enabled, null);
        }

        private static string OpenOfficeApps()
        {
            List<string> open = new List<string>();
            string[] names = { "Word", "Excel", "PowerPoint", "Outlook", "OneNote", "Access", "Publisher" };
            for (int i = 0; i < OfficeApps.Length; i++)
            {
                try
                {
                    Process[] ps = Process.GetProcessesByName(OfficeApps[i]);
                    if (ps.Length > 0) open.Add(names[i]);
                    foreach (Process p in ps) p.Dispose();
                }
                catch { }
            }
            return Lang.Join(", ", open);
        }

        private void ApplyOffice()
        {
            if (Ui.Static || App.Busy) return;
            int level = Choice;
            if (level == App.OfficeLevel) return;
            if (level == 2)
            {
                // Desactivar interrumpe algo que puede estar en uso: se confirma (D5) y no deja seguir con Office abierto.
                DialogSpec d = new DialogSpec();
                d.Kind = DialogKind.Danger;
                d.Title = "Desactivar Office";
                d.Body = "Word, Excel, PowerPoint y el resto de Office no abrirán hasta que lo reactives. Tus documentos no se tocan.";
                d.Note("Puedes reactivarlo cuando quieras en Apps.");
                string open = OpenOfficeApps();
                if (open.Length > 0) d.Warn(Lang.F("Cierra {0} para continuar.", open));
                d.CanAct = () => OpenOfficeApps().Length == 0;
                d.Action = "Desactivar Office";
                if (!App.Ask(d).Confirmed) return;
            }
            RunResult res = null;
            List<Tweak> all = App.Tweaks;
            int now = App.OfficeLevel;
            App.RunTask("Cambiando el estado de Office…", ctx =>
            {
                res = Catalog.SetOfficeLevel(all, level);
                now = Catalog.OfficeLevel();
            }, ctx =>
            {
                App.OfficeLevel = now;
                officeChoice = -1;
                if (ctx.Error != null || res == null || !res.Ok || now != level)
                {
                    List<string[]> lines = new List<string[]>();
                    if (res != null) foreach (string m in res.Messages) lines.Add(new[] { "error", "Office", Copy.Reason(m) });
                    if (lines.Count == 0) lines.Add(new[] { "error", "Office", Copy.Reason(ctx.Error != null ? ctx.Error.Message : "") });
                    App.SetDetails("No se pudo cambiar el estado de Office.", lines);
                    App.ShowResult(Tone.Warning, "No se pudo cambiar el estado de Office.", true, false);
                }
                else
                {
                    App.HideActivity();
                    App.ToastMsg(level == 0 ? "Office volvió a su estado normal" : (level == 1 ? "Office está en reposo" : "Office está desactivado"));
                }
                App.RefreshStates(null);
            });
        }

        /// <summary>Acción de un solo sentido: abre el desinstalador de Microsoft, siempre tras D6.</summary>
        private void UninstallOffice()
        {
            if (Ui.Static || App.Busy || App.OfficeInfo == null) return;
            DialogSpec d = new DialogSpec();
            d.Kind = DialogKind.Danger;
            d.Title = "Desinstalar Office";
            d.Body = "Se abrirá el desinstalador oficial de Microsoft. TweakLedger no puede deshacer la desinstalación.";
            d.Note("Para volver a usar Office tendrás que instalarlo de nuevo con tu cuenta o tu licencia. Tus documentos no se borran.");
            d.Note("Si solo quieres que deje de trabajar de fondo, elige En reposo.");
            d.Action = "Abrir desinstalador";
            if (!App.Ask(d).Confirmed) return;
            string err = Office.LaunchUninstaller(App.OfficeInfo);
            if (err == null)
            {
                App.Persist("didPermanent", "1");
                App.ShowResult(Tone.Success, "Se abrió el desinstalador de Microsoft. Sigue sus pasos.", false, false);
            }
            else
            {
                Logger.Warn("Desinstalador de Office: {0}", err);
                App.ShowResult(Tone.Danger, err, false, false);
            }
        }
    }
}
