using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Limpieza (ux-spec 5A, visual-spec 7.4): se analiza sola, marca solo lo seguro, muestra un total y un botón.
    /// Borrar es permanente, así que limpiar siempre pide una confirmación.
    /// </summary>
    internal sealed class PageLimpieza : Page
    {
        private const string HibernateId = "hibernate-off";
        private readonly FIconButton refresh;
        private readonly FButton action;
        private readonly HashSet<string> chosen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, CleanReport> results = new Dictionary<string, CleanReport>(StringComparer.OrdinalIgnoreCase);
        private bool defaultsSet, cleaning, spinning;
        private string cleaningId;
        private long lastFreed = -1, hiberSize = -1;
        private int lastSkipped;
        private Rectangle strip;

        public PageLimpieza(MainForm app)
            : base(app, "limpieza", "Limpieza", "Libera espacio sin tocar tus partidas, configuraciones ni archivos", Tk.IcClean)
        {
            refresh = new FIconButton(Tk.IcRefresh, Tk.IconM, "Analizar de nuevo");
            refresh.Click += (s, e) => Rescan();
            UseSlot(refresh, Tk.BtnM);
            action = new FButton("Limpiar", BtnKind.Primary);
            action.BackColor = Tk.Surface;
            action.Click += (s, e) => OnStripButton();
            Controls.Add(action);
            List.PadTop = Tk.S(Tk.BlockGap);
            List.CheckChanged += r =>
            {
                CleanTarget t = r.Data as CleanTarget;
                if (t == null) return;
                if (r.Checked) chosen.Add(t.Id); else chosen.Remove(t.Id);
                lastFreed = -1;
                UpdateStrip();
            };
            List.Expanding += r =>
            {
                CleanTarget t = r.Data as CleanTarget;
                if (t == null) return;
                r.Details = new List<Detail>();
                r.Details.Add(Detail.Heading("Qué incluye"));
                r.Details.Add(Detail.Para(t.Description));
            };
            List.Action += (r, id) => { if (id == "see") { App.Navigate(App.Optimizar.Key); App.Optimizar.Reveal(HibernateId); } };
        }

        public override void Shown()
        {
            if (!App.CleanScanned && !App.CleanScanning && App.SharedLoaded) App.ScanCleaner(null);
            if (hiberSize < 0)
            {
                long size = 0;
                App.RunRead("hibernación", () =>
                {
                    try { FileInfo f = new FileInfo(Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), "hiberfil.sys")); if (f.Exists) size = f.Length; }
                    catch { size = 0; }
                }, error => { hiberSize = size; Rebuild(); });
            }
            Rebuild();
        }

        public override void Reload() { Rescan(); }
        public override void DataChanged() { Rebuild(); }

        public override void BusyChanged()
        {
            base.BusyChanged();
            refresh.Enabled = !App.Busy;
            UpdateStrip();
        }

        private void Rescan()
        {
            if (App.Busy || App.CleanScanning) return;
            results.Clear();
            lastFreed = -1;
            App.ScanCleaner(null);
        }

        // ------------------------------------------------------------------ franja de resumen fija (5.18)

        protected override int ArrangeBody(int y)
        {
            strip = new Rectangle(ColX, y, ColW, Tk.S(Tk.StripH));
            int bw = action.WidthFor(Tk.BtnL), bh = Tk.S(Tk.BtnL);
            action.Place(strip.Right - Tk.S(Tk.CardPad) - bw, strip.Y + (strip.Height - bh) / 2, bw, bh);
            return strip.Bottom;
        }

        private long SizeOf(CleanTarget t)
        {
            long v;
            return App.CleanSizes.TryGetValue(t.Id, out v) ? v : -1;
        }

        private static bool Maintenance(CleanTarget t) { return Meta.CleanGroup(t) == 2; }

        private void Selection(out long bytes, out int files, out int maintenance)
        {
            bytes = 0;
            files = 0;
            maintenance = 0;
            if (App.CleanTargets == null) return;
            foreach (CleanTarget t in App.CleanTargets)
            {
                if (!chosen.Contains(t.Id)) continue;
                if (Maintenance(t)) { maintenance++; continue; }
                long v = SizeOf(t);
                if (v <= 0) continue;
                files++;
                bytes += v;
            }
        }

        private string big, bigSuffix, caption;
        private bool bigSpinner;

        private void UpdateStrip()
        {
            long bytes;
            int files, maint;
            Selection(out bytes, out files, out maint);
            big = null;
            bigSuffix = null;
            caption = null;
            bigSpinner = false;
            string label = "Limpiar";
            BtnKind kind = BtnKind.Primary;
            bool enabled = !App.Busy && App.CanChange;
            long everything = 0;
            if (App.CleanTargets != null) foreach (CleanTarget t in App.CleanTargets) if (!Maintenance(t) && SizeOf(t) > 0) everything += SizeOf(t);

            if (cleaning) { big = "Limpiando…"; bigSpinner = true; enabled = false; }
            else if (App.CleanScanning || (!App.CleanScanned && !App.CleanFailed)) { big = "Calculando espacio…"; bigSpinner = true; enabled = false; }
            else if (App.CleanFailed) { big = "No se pudo calcular el espacio."; label = "Reintentar"; kind = BtnKind.Secondary; enabled = !App.Busy; }
            else if (lastFreed >= 0)
            {
                big = Copy.Size(lastFreed);
                bigSuffix = "liberados";
                if (lastSkipped > 0) caption = Copy.N(lastSkipped, "Se omitió {0} archivo en uso", "Se omitieron {0} archivos en uso");
                label = "Analizar de nuevo";
                kind = BtnKind.Secondary;
                enabled = !App.Busy;
            }
            else if (everything < 100L * 1024 * 1024 && maint == 0)
            {
                big = "Tu disco ya está limpio";
                caption = "No hay nada que valga la pena borrar.";
                label = "Analizar de nuevo";
                kind = BtnKind.Secondary;
                enabled = !App.Busy;
            }
            else if (files > 0)
            {
                big = Copy.Size(bytes);
                bigSuffix = "para liberar";
                caption = Copy.N(files + maint, "{0} categoría seleccionada", "{0} categorías seleccionadas");
                label = Lang.F("Limpiar {0}", Copy.Size(bytes));
            }
            else if (maint > 0) { big = "Sin archivos que borrar"; caption = "Solo tareas de mantenimiento"; label = "Ejecutar mantenimiento"; }
            else { big = "Nada seleccionado"; enabled = false; }

            action.Text = label;
            action.Kind = kind;
            action.Enabled = enabled;
            action.Tip = App.Busy ? Copy.BusyTip : null;
            Arrange();
            if (bigSpinner && !spinning && !Ui.Static)
            {
                spinning = true;
                Anim.Run(() =>
                {
                    if (IsDisposed || !bigSpinner) { spinning = false; return false; }
                    if (Visible) Invalidate(strip);
                    return true;
                });
            }
        }

        protected override void Render(Graphics g)
        {
            base.Render(g);
            if (big == null) return;
            Kit.Container(g, strip);
            int x = strip.X + Tk.S(Tk.CardPad);
            int limit = action.Left - Tk.S(24);
            if (bigSuffix != null)
            {
                // Cifra en la fuente grande y su sufijo en la de título, sobre la misma línea base.
                int top = strip.Y + (caption != null ? Tk.S(18) : (strip.Height - Tk.S(44)) / 2);
                int w = Gfx.Big(g, big, Tk.FHero, Tk.T1, x, top);
                float baseline = top + Gfx.Ascent(g, Tk.FHero);
                int sy = (int)Math.Round(baseline - Gfx.Ascent(g, Tk.FTitle));
                Gfx.Left(g, bigSuffix, Tk.FTitle, Tk.T3, x + w + Tk.S(6), sy, limit - x - w, Tk.FTitle.Height);
            }
            else
            {
                int top = strip.Y + (caption != null ? Tk.S(26) : (strip.Height - Tk.S(Tk.TitleH)) / 2);
                int tx = x;
                if (bigSpinner)
                {
                    int s = Tk.S(Tk.IconM);
                    Kit.Spinner(g, new Rectangle(x, top + (Tk.S(Tk.TitleH) - s) / 2, s, s), 2f, Kit.SpinPhase());
                    tx += s + Tk.S(8);
                }
                Gfx.Left(g, big, Tk.FTitle, Tk.T1, tx, top, limit - tx, Tk.S(Tk.TitleH));
            }
            if (caption != null) Gfx.Left(g, caption, Tk.FBody, Tk.T2, x, strip.Y + Tk.S(64), limit - x, Tk.S(18));
        }

        private void OnStripButton()
        {
            if (App.CleanFailed || lastFreed >= 0 || action.Text == "Analizar de nuevo") { Rescan(); return; }
            Clean();
        }

        // ------------------------------------------------------------------ filas

        private void Rebuild()
        {
            List<Row> rows = new List<Row>();
            List<CleanTarget> targets = App.CleanTargets;
            if (targets != null && !defaultsSet)
            {
                defaultsSet = true;
                foreach (CleanTarget t in targets) if (Meta.CleanDefault(t)) chosen.Add(t.Id);
            }
            if (targets == null)
            {
                if (App.CleanFailed) rows.Add(Row.EmptyState(Tk.IcWarning, "No se pudo calcular el espacio.", null, true));
                else
                {
                    rows.Add(Row.Section(Meta.CleanGroups[0], null));
                    for (int i = 0; i < 5; i++) rows.Add(Row.Bone());
                }
            }
            else
            {
                for (int group = 0; group < 3; group++)
                {
                    List<CleanTarget> inGroup = new List<CleanTarget>();
                    foreach (CleanTarget t in targets) if (Meta.CleanGroup(t) == group) inGroup.Add(t);
                    if (inGroup.Count == 0) continue;
                    // Por tamaño, de mayor a menor; lo vacío, al final de su grupo.
                    List<CleanTarget> order = new List<CleanTarget>(inGroup);
                    inGroup.Sort((a, b) =>
                    {
                        int c = SizeOf(b).CompareTo(SizeOf(a));
                        return c != 0 ? c : order.IndexOf(a).CompareTo(order.IndexOf(b));
                    });
                    rows.Add(Row.Section(Meta.CleanGroups[group], null));
                    foreach (CleanTarget t in inGroup) rows.Add(TargetRow(t, group == 2));
                }
                Tweak hib = App.Find(HibernateId);
                if (hib != null && App.StateOf(HibernateId) == TweakState.NotApplied)
                {
                    string text = hiberSize > 0 ? Lang.F("¿Necesitas más espacio? Quitar la hibernación libera unos {0}.", Copy.Size(hiberSize))
                                                : "¿Necesitas más espacio? Quitar la hibernación libera el espacio de su archivo en el disco de Windows.";
                    rows.Add(Row.Block("hibernate", w => Tk.S(Tk.InlineCardH), (im, r) =>
                    {
                        Kit.Container(im.G, r);
                        int bw = Kit.ButtonWidth("Ver en Optimizar", BtnKind.Secondary, Tk.BtnS), bh = Tk.S(Tk.BtnS);
                        im.Button("see", new Rectangle(r.Right - Tk.S(16) - bw, r.Y + (r.Height - bh) / 2, bw, bh), "Ver en Optimizar", BtnKind.Secondary, true, false, null);
                        Gfx.LeftFit(im.G, text, Tk.FBody, Tk.T2, r.X + Tk.S(16), r.Y, r.Width - bw - Tk.S(48), r.Height);
                    }, "see"));
                }
            }
            rows.Add(Row.Foot("Prefetch no se limpia: borrarlo empeora los tiempos de carga."));
            List.SetRows(rows);
            UpdateStrip();
        }

        private Row TargetRow(CleanTarget t, bool maintenance)
        {
            Row r = Row.Item(t.Id, Meta.CleanName(t), Meta.CleanLine(t));
            r.Data = t;
            r.Lead = Lead.Check;
            r.Trail = Trail.Size;
            r.Expandable = true;
            r.Disabled = !App.CanChange;
            long v = SizeOf(t);
            bool idle = false;
            CleanReport rep;
            if (cleaningId == t.Id) { r.Busy = true; }
            else if (results.TryGetValue(t.Id, out rep))
            {
                if (maintenance) r.Note = string.IsNullOrEmpty(rep.Note) ? "Hecho" : "Omitido";
                else if (rep.Freed > 0 || rep.Deleted > 0) { r.Note = Lang.F("Liberado {0}", Copy.Size(rep.Freed)); r.NoteTone = Tone.Success; }
                else r.Note = "Omitido";
            }
            else if (!maintenance)
            {
                if (App.CleanScanning && v < 0) r.Note = "Calculando…";
                else if (v <= 0)
                {
                    // Nada que limpiar ahora, o no se pudo medir: fila sin marcar y sin acción. La selección se conserva,
                    // así que la categoría vuelve marcada cuando tenga contenido.
                    r.Note = v < 0 ? "Sin medir" : "Vacío";
                    r.Dim = true;
                    r.Disabled = true;
                    idle = true;
                }
                else r.Size = Copy.Size(v);
            }
            r.Checked = !idle && chosen.Contains(t.Id);
            return r;
        }

        // ------------------------------------------------------------------ limpiar (D3)

        private void Clean()
        {
            if (Ui.Static || App.Busy || App.CleanTargets == null) return;
            long bytes;
            int files, maint;
            Selection(out bytes, out files, out maint);
            List<CleanTarget> run = new List<CleanTarget>();
            bool recycle = false, shaders = false, dism = false;
            foreach (CleanTarget t in App.CleanTargets)
            {
                if (!chosen.Contains(t.Id)) continue;
                if (!Maintenance(t) && SizeOf(t) <= 0) continue;
                run.Add(t);
                if (t.Id == "recycle") recycle = true;
                if (t.Id == "nv-shaders" || t.Id == "dx-shaders") shaders = true;
                if (t.Id == "dism") dism = true;
            }
            if (run.Count == 0) return;
            if (files > 0 || dism)
            {
                // Borrar no se puede deshacer: siempre se confirma, nombrando lo que se pierde.
                DialogSpec d = new DialogSpec();
                d.Kind = DialogKind.Danger;
                if (files > 0)
                {
                    d.Title = Lang.F("Limpiar {0}", Copy.Size(bytes));
                    d.Action = d.Title;
                    d.Body = Lang.Text(Copy.N(files, "Se borrarán de forma permanente los archivos de {0} categoría.", "Se borrarán de forma permanente los archivos de {0} categorías."),
                                       "Los archivos en uso se omiten.");
                    d.Items = new List<Row>();
                    foreach (CleanTarget t in run)
                    {
                        if (Maintenance(t)) continue;
                        Row it = Row.Item(t.Id, Lang.F("{0} · {1}", Meta.CleanName(t), Copy.Size(SizeOf(t))), null);
                        it.Static = true;
                        d.Items.Add(it);
                    }
                    if (recycle)
                    {
                        long rb;
                        App.CleanSizes.TryGetValue("recycle", out rb);
                        d.Warn(Lang.F("Incluye la Papelera de reciclaje ({0}). No podrás recuperar esos archivos.", Copy.Size(rb)));
                    }
                    if (shaders) d.Warn("Incluye la caché de sombreadores. Habrá tirones en las primeras partidas mientras se regenera.");
                }
                else
                {
                    d.Title = "Ejecutar mantenimiento";
                    d.Action = d.Title;
                    d.Body = "Se ejecutará la limpieza de componentes de Windows.";
                }
                if (dism) d.Warn("La limpieza de componentes tarda de 5 a 15 minutos. Después no podrás desinstalar actualizaciones antiguas.");
                if (!App.Ask(d).Confirmed) return;
            }

            long freed = 0;
            int skipped = 0, total = run.Count;
            results.Clear();
            cleaning = true;
            bool started = App.RunTask("Limpiando…", ctx =>
            {
                for (int i = 0; i < total; i++)
                {
                    CleanTarget t = run[i];
                    string id = t.Id;
                    if (id == "dism") ctx.Report("Limpiando componentes de Windows… Puede tardar de 5 a 15 minutos.", 0, 0);
                    else ctx.Report(Lang.F("Limpiando {0} de {1} · {2}", i + 1, total, Meta.CleanName(t)), i, total);
                    ctx.Post(() => { cleaningId = id; Rebuild(); });
                    CleanReport rep;
                    try { rep = t.Clean(); }
                    catch (Exception ex)
                    {
                        Logger.Error("Limpieza {0}: {1}", id, ex.Message);
                        rep = new CleanReport();
                        rep.Note = ex.Message;
                    }
                    freed += rep.Freed;
                    skipped += rep.Skipped;
                    CleanReport done = rep;
                    ctx.Post(() => { results[id] = done; cleaningId = null; Rebuild(); });
                }
                Logger.Info("Limpieza terminada: {0} liberados, {1} archivos omitidos", Fmt.Bytes(freed), skipped);
            }, ctx =>
            {
                cleaning = false;
                cleaningId = null;
                lastFreed = freed;
                lastSkipped = skipped;
                App.Persist("didPermanent", "1");
                if (ctx.Error != null) App.ShowResult(Tone.Danger, "No se pudo completar la tarea.", false, false);
                else if (files == 0) App.ShowResult(Tone.Success, "Mantenimiento terminado", false, false);
                else App.ShowResult(Tone.Success, skipped == 0 ? Lang.F("{0} liberados", Copy.Size(freed))
                    : Lang.Text(Lang.F("{0} liberados.", Copy.Size(freed)), Copy.N(skipped, "Se omitió {0} archivo en uso.", "Se omitieron {0} archivos en uso.")), false, false);
                Rebuild();
                // Nuevo análisis automático; las notas "Liberado" se quedan hasta que el usuario cambie algo.
                App.ScanCleaner(null);
            });
            if (!started) cleaning = false;
            Rebuild();
        }
    }
}
