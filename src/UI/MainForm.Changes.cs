using System;
using System.Collections.Generic;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>Cambios de ajustes: preparar, revisar (D1), aplicar por lotes y revertir (ux-spec 2.8, 7.1, 8).</summary>
    public sealed partial class MainForm
    {
        // ------------------------------------------------------------------ preparar

        /// <summary>El interruptor de una fila: prepara el cambio o lo retira. Nada toca el sistema todavía.</summary>
        internal void ToggleStage(Tweak t)
        {
            if (Staged.ContainsKey(t.Id)) Staged.Remove(t.Id);
            else
            {
                TweakState s = StateOf(t.Id);
                if (s == TweakState.NotAvailable || IsNative(t.Id)) return;
                Staged[t.Id] = !(s == TweakState.Applied);
                RowErrors.Remove(t.Id);
                Persist("firstRunDone", "1");
            }
            NotifyData();
        }

        internal void DiscardStaged()
        {
            if (Staged.Count == 0) return;
            Dictionary<string, bool> copy = new Dictionary<string, bool>(Staged);
            Staged.Clear();
            NotifyData();
            ToastMsg("Cambios descartados", "Deshacer", () =>
            {
                foreach (KeyValuePair<string, bool> kv in copy) Staged[kv.Key] = kv.Value;
                NotifyData();
            });
        }

        /// <summary>Único ajuste de conjunto: prepara cada recomendado disponible que no esté activo y abre la revisión.</summary>
        internal void ApplyRecommended()
        {
            if (Analyzing || Busy || Tweaks.Count == 0) return;
            foreach (Tweak t in PendingRecommended()) Staged[t.Id] = true;
            NotifyData();
            if (Staged.Count > 0) ReviewStaged();
        }

        /// <summary>Prepara de nuevo cada ajuste que TweakLedger activó y que Windows deshizo, y abre la revisión.</summary>
        internal void ReapplyDrifted()
        {
            if (Analyzing || Busy || Tweaks.Count == 0) return;
            foreach (Tweak t in Drifted()) Staged[t.Id] = true;
            NotifyData();
            if (Staged.Count > 0) ReviewStaged();
        }

        private void SplitStaged(out List<Tweak> applies, out List<Tweak> reverts)
        {
            applies = new List<Tweak>();
            reverts = new List<Tweak>();
            foreach (Tweak t in Tweaks)
            {
                bool on;
                if (!Staged.TryGetValue(t.Id, out on)) continue;
                if (on) applies.Add(t); else reverts.Add(t);
            }
        }

        private static void AddReviewItems(List<Row> rows, List<Tweak> list, bool full, string moreId)
        {
            int show = (full || list.Count <= 7) ? list.Count : 6;
            for (int i = 0; i < show; i++)
            {
                Row r = Row.Item(list[i].Id, Meta.Title(list[i]), null);
                r.Static = true;
                if (list[i].Risk != Risk.Seguro) r.Tag(Copy.Risk(list[i].Risk), Copy.RiskTone(list[i].Risk));
                rows.Add(r);
            }
            if (show < list.Count)
            {
                Row more = Row.Item(moreId, Lang.F("y {0} más", list.Count - show), null);
                more.Clickable = true;
                rows.Add(more);
            }
        }

        private static List<Row> ReviewRows(List<Tweak> applies, List<Tweak> reverts, bool full)
        {
            List<Row> rows = new List<Row>();
            if (applies.Count > 0)
            {
                rows.Add(Row.Section(Lang.F("Se activará ({0})", applies.Count), null));
                AddReviewItems(rows, applies, full, "more-on");
            }
            if (reverts.Count > 0)
            {
                rows.Add(Row.Section(Lang.F("Se revertirá ({0})", reverts.Count), null));
                AddReviewItems(rows, reverts, full, "more-off");
            }
            return rows;
        }

        /// <summary>Diálogo de revisión (D1) con lo preparado. Es el único punto donde se confirman ajustes del sistema.</summary>
        internal DialogSpec BuildReview(out List<Tweak> applies, out List<Tweak> reverts)
        {
            SplitStaged(out applies, out reverts);
            List<Tweak> a = applies, r = reverts;
            int n = a.Count + r.Count;
            bool revertOnly = a.Count == 0;
            DialogSpec d = new DialogSpec();
            d.Title = revertOnly ? Copy.N(n, "Revertir {0} cambio", "Revertir {0} cambios") : Copy.N(n, "Aplicar {0} cambio", "Aplicar {0} cambios");
            d.Action = d.Title;
            d.Body = "TweakLedger guarda el valor original de cada ajuste antes de cambiarlo.";
            d.Items = ReviewRows(a, r, false);
            d.ExpandItems = () => ReviewRows(a, r, true);

            bool net = false, flicker = false, risky = false;
            int reboot = 0, experimental = 0;
            List<string> open = new List<string>();   // juegos abiertos cuyos ajustes no se pueden tocar hasta cerrarlos
            foreach (Tweak t in a)
            {
                if (Meta.CutsNetwork(t.Id)) net = true;
                if (Meta.FlickersDisplay(t.Id)) flicker = true;
                string game = BlockerName(t);
                if (game != null && !open.Contains(game)) open.Add(game);
                if (t.NeedsReboot) reboot++;
                if (t.Risk != Risk.Seguro) risky = true;
                if (Meta.Level(t) == 2) experimental++;
            }
            foreach (Tweak t in r)
            {
                if (Meta.CutsNetwork(t.Id)) net = true;
                if (Meta.FlickersDisplay(t.Id)) flicker = true;
                string game = BlockerName(t);
                if (game != null && !open.Contains(game)) open.Add(game);
                if (t.NeedsReboot) reboot++;
            }
            if (net) d.Note("La conexión de red se cortará unos segundos.");
            if (flicker) d.Note("La pantalla parpadeará un momento al cambiar de frecuencia.");
            foreach (string game in open) d.Warn(Lang.F("{0} está abierto. Ciérralo antes de continuar o sus ajustes se omitirán.", game));
            if (reboot > 0) d.Note(Copy.N(reboot, "{0} cambio se activará cuando reinicies Windows.", "{0} cambios se activarán cuando reinicies Windows."));
            if (experimental > 0) d.Note(Copy.N(experimental, "Incluye {0} ajuste experimental. Activa uno a la vez para saber cuál funciona.", "Incluye {0} ajustes experimentales. Activa uno a la vez para saber cuál funciona."));

            if (!revertOnly)
            {
                bool recent = false;
                DateTime last;
                if (Copy.TryParseStamp(Recall("lastRestorePoint", ""), out last)) recent = (DateTime.Now - last).TotalHours < 24;
                d.CheckText = "Crear un punto de restauración de Windows antes";
                d.CheckHelper = recent ? "Ya hay un punto de restauración de hoy." : "Recomendado para cambios grandes. Tarda de 1 a 2 minutos.";
                d.CheckValue = !recent && (n >= 5 || risky || reboot > 0);
            }
            return d;
        }

        internal void ReviewStaged()
        {
            if (Busy || Staged.Count == 0) return;
            List<Tweak> applies, reverts;
            DialogSpec d = BuildReview(out applies, out reverts);
            DialogAnswer ans = Ask(d);
            if (!ans.Confirmed) return;     // al cancelar, lo preparado se conserva para ajustarlo fila a fila
            RunBatch(applies, reverts, ans.Checked);
        }

        // ------------------------------------------------------------------ aplicar por lotes

        private sealed class Step
        {
            public Tweak Tweak;
            public string Id, Title;
            public bool Revert;
            public Action AfterRevert;
        }

        /// <summary>Revierte primero, aplica después en el orden del catálogo y deja para el final lo que corta la red.</summary>
        internal void RunBatch(List<Tweak> applies, List<Tweak> reverts, bool restorePoint)
        {
            List<Step> steps = new List<Step>();
            foreach (Tweak t in reverts) steps.Add(MakeStep(t, true));
            foreach (Tweak t in applies) if (!Meta.CutsNetwork(t.Id)) steps.Add(MakeStep(t, false));
            foreach (Tweak t in applies) if (Meta.CutsNetwork(t.Id)) steps.Add(MakeStep(t, false));
            RunSteps(steps, restorePoint, applies.Count == 0);
        }

        /// <summary>Office y los servicios de Arranque guardan su estado en el modelo: tras revertirlos hay que leerlo de nuevo.</summary>
        private static bool TouchesShared(string id)
        {
            return id == Catalog.OfficeIdleId || id == Catalog.OfficeOffId || id == StartupManager.UserServicesTweakId;
        }

        /// <summary>Lo que hay que refrescar tras revertir: lo que diga el ajuste o, si es una preferencia, el aviso a Windows.</summary>
        private static Action AfterRevertFor(string id, Tweak t)
        {
            if (t != null) return t.AfterRevert;
            Preference p = Preferences.Find(id);
            if (p == null) return null;
            return () => Preferences.RefreshShell(p);
        }

        private static Step MakeStep(Tweak t, bool revert)
        {
            Step s = new Step();
            s.Tweak = t;
            s.Id = t.Id;
            s.Title = Meta.Title(t);
            s.Revert = revert;
            s.AfterRevert = t.AfterRevert;
            return s;
        }

        private void RunSteps(List<Step> steps, bool restorePoint, bool revertOnly)
        {
            RunSteps(steps, restorePoint, revertOnly, null);
        }

        /// <param name="then">Se llama al terminar, con el resultado ya en la barra de actividad: true si todos los pasos salieron bien.</param>
        private void RunSteps(List<Step> steps, bool restorePoint, bool revertOnly, Action<bool> then)
        {
            int total = steps.Count, ok = 0, failed = 0, skipped = 0;
            bool rpFailed = false, stopped = false;
            List<string[]> lines = new List<string[]>();
            List<string> rebootIds = new List<string>();
            Dictionary<string, TweakState> finalStates = null;
            HashSet<string> finalBacked = null;
            Dictionary<string, string> finalApplied = null;
            List<Tweak> all = Tweaks;

            bool started = RunTask(revertOnly ? "Revirtiendo…" : "Aplicando…", ctx =>
            {
                if (restorePoint)
                {
                    ctx.Report("Creando punto de restauración de Windows… Tarda de 1 a 2 minutos.", 0, 0);
                    string msg;
                    bool made = RestorePoint.Create(Lang.T("TweakLedger - antes de aplicar ajustes"), out msg);
                    Logger.Info(msg);
                    if (made) Persist("lastRestorePoint", Copy.Stamp(DateTime.Now));
                    else
                    {
                        rpFailed = true;
                        lines.Add(new[] { "error", "Punto de restauración", "Windows no pudo crearlo. Puede que Protección del sistema esté desactivada en C:." });
                        lines.Add(new[] { "info", "Qué puedes hacer", "Aplica de nuevo sin marcar la casilla. Cada cambio se puede revertir igual desde Historial." });
                        return;
                    }
                }
                ctx.Stoppable = total >= 4;
                for (int i = 0; i < total; i++)
                {
                    if (ctx.StopRequested) { stopped = true; break; }
                    Step s = steps[i];
                    ctx.Report(Lang.F(s.Revert ? "Revirtiendo {0} de {1} · {2}" : "Aplicando {0} de {1} · {2}", i + 1, total, s.Title), i, total);
                    string id = s.Id, stepTitle = s.Title;
                    bool rev = s.Revert;
                    int stepNo = i + 1;
                    ctx.Post(() => { BusyId = id; BusyReverting = rev; BatchStep = stepNo; BatchTotal = total; BatchTitle = stepTitle; NotifyData(); });

                    string error = null;
                    bool skip = false;
                    RunResult r = null;
                    string blocker = BlockerName(s.Tweak);
                    if (blocker != null)
                    {
                        // El juego vuelve a escribir sus ajustes al salir: lo que se cambie con él abierto se perdería.
                        skip = true;
                        error = Lang.F("{0} estaba abierto. Ciérralo y vuelve a intentarlo.", blocker);
                    }
                    else
                    {
                        r = s.Revert ? Restorer.Revert(s.Id, s.AfterRevert) : TweakRunner.Apply(s.Tweak);
                        if (!r.Ok) error = Copy.Reason(string.Join(" ", r.Messages.ToArray()));
                    }
                    if (skip) { skipped++; lines.Add(new[] { "info", s.Title, Lang.F("Omitido. {0}", error) }); }
                    else if (error != null) { failed++; lines.Add(new[] { "error", s.Title, error }); }
                    else
                    {
                        ok++;
                        if (r.Reboot || (s.Tweak != null && s.Tweak.NeedsReboot)) rebootIds.Add(s.Id);
                    }

                    TweakState now = s.Tweak != null ? s.Tweak.SafeCheck() : TweakState.Unknown;
                    bool backed = Backup.HasEntries(s.Id);
                    string rowError = error == null ? null : Lang.F(s.Revert ? "No se pudo revertir: {0}" : "No se pudo aplicar: {0}", error);
                    ctx.Post(() =>
                    {
                        States[id] = now;
                        if (rev && rowError == null) ForgetSettled(id);
                        if (backed) Backed.Add(id); else Backed.Remove(id);
                        Staged.Remove(id);
                        if (rowError != null) RowErrors[id] = rowError; else RowErrors.Remove(id);
                        BusyId = null;
                        NotifyData();
                    });
                }
                ctx.Stoppable = false;
                ctx.Report("Comprobando el resultado…", total, total);
                finalStates = CheckAll(all);
                finalBacked = BackedOf(all);
                finalApplied = Backup.AppliedTweaks();
            }, ctx =>
            {
                if (finalStates != null && all == Tweaks)
                {
                    States = finalStates;
                    Backed = finalBacked;
                    AppliedAt = finalApplied;
                    UnstageSettled();
                }
                BatchTotal = 0;
                if (rpFailed)
                {
                    // El usuario pidió una red de seguridad y no se pudo crear: no se aplica nada y lo preparado se conserva.
                    string noPoint = "No se pudo crear el punto de restauración. No se aplicó ningún cambio.";
                    SetDetails(noPoint, lines);
                    ShowResult(Tone.Warning, noPoint, true, false);
                    if (then != null) then(false);
                    return;
                }
                foreach (Step s in steps)
                    if (s.Revert && TouchesShared(s.Id)) { LoadStartup(null); break; }
                if (ok > 0) Persist("firstApplyDone", "1");
                string done = revertOnly ? Copy.N(ok, "{0} cambio revertido", "{0} cambios revertidos") : Copy.N(ok, "{0} cambio aplicado", "{0} cambios aplicados");
                string title;
                Tone tone = Tone.Success;
                if (ctx.Error != null)
                {
                    title = "No se pudo completar la tarea.";
                    tone = Tone.Danger;
                    lines.Add(new[] { "error", "Error inesperado", Copy.Reason(ctx.Error.Message) });
                }
                else if (stopped)
                {
                    title = Lang.F(revertOnly ? "Detenido. {0} de {1} cambios revertidos." : "Detenido. {0} de {1} cambios aplicados.", ok, total);
                    tone = Tone.Warning;
                }
                else if (failed > 0 || skipped > 0)
                {
                    int bad = failed + skipped;
                    title = Lang.Text(Lang.F(revertOnly ? "{0} de {1} cambios revertidos." : "{0} de {1} cambios aplicados.", ok, total),
                        revertOnly ? Copy.N(bad, "{0} no se pudo revertir.", "{0} no se pudieron revertir.") : Copy.N(bad, "{0} no se pudo aplicar.", "{0} no se pudieron aplicar."));
                    tone = Tone.Warning;
                }
                else title = done;

                bool restart = rebootIds.Count > 0;
                if (restart)
                {
                    MarkRestartNeeded(rebootIds);
                    if (tone == Tone.Success)
                        title = Lang.Text(Lang.F("{0}.", done), Copy.N(rebootIds.Count, "{0} se activa al reiniciar Windows.", "{0} se activan al reiniciar Windows."));
                }
                SetDetails(title, lines);
                ShowResult(tone, title, tone != Tone.Success && lines.Count > 0, restart && tone == Tone.Success);
                if (then != null) then(tone == Tone.Success);
            });
            // La tarea no arrancó (había otra en curso): quien espera el resultado tiene que saberlo.
            if (!started && then != null) then(false);
        }

        // ------------------------------------------------------------------ revertir desde Historial

        /// <summary>Revierte un cambio. Solo pregunta (D2a) si va a cortar la red; el resto es inmediato.</summary>
        internal void RevertOne(string id, string title)
        {
            if (Busy) return;
            if (Meta.CutsNetwork(id))
            {
                DialogSpec d = new DialogSpec();
                d.Kind = DialogKind.Danger;
                d.Title = "Revertir este ajuste";
                d.Body = Lang.F("“{0}” volverá al valor que tenía tu PC. La conexión de red se cortará unos segundos.", title);
                d.Action = "Revertir";
                if (!Ask(d).Confirmed) return;
            }
            Tweak t = Find(id);
            bool ok = false;
            string reason = null;
            Dictionary<string, TweakState> st = null;
            HashSet<string> backed = null;
            Dictionary<string, string> applied = null;
            List<Tweak> all = Tweaks;
            RunTask(Lang.F("Revirtiendo 1 de 1 · {0}", title), ctx =>
            {
                ctx.Post(() => { BusyId = id; BusyReverting = true; NotifyData(); });
                // Un id que ya no está en el catálogo se revierte igual: el diario guarda todo lo necesario.
                RunResult r = Restorer.Revert(id, AfterRevertFor(id, t));
                ok = r.Ok;
                if (!ok) reason = Copy.Reason(string.Join(" ", r.Messages.ToArray()));
                st = CheckAll(all);
                backed = BackedOf(all);
                applied = Backup.AppliedTweaks();
            }, ctx =>
            {
                if (st != null && all == Tweaks) { States = st; Backed = backed; AppliedAt = applied; UnstageSettled(); }
                if (TouchesShared(id)) LoadStartup(null);
                if (ctx.Error != null || !ok)
                {
                    string why = reason ?? "Windows rechazó el cambio. Revisa los detalles en el registro.";
                    RowErrors[id] = Lang.F("No se pudo revertir: {0}", why);
                    List<string[]> lines = new List<string[]>();
                    lines.Add(new[] { "error", title, why });
                    SetDetails(Lang.F("No se pudo revertir: {0}", title), lines);
                    ShowResult(Tone.Warning, Lang.F("No se pudo revertir: {0}", title), true, false);
                    return;
                }
                RowErrors.Remove(id);
                ForgetSettled(id);
                if (t != null && t.NeedsReboot)
                {
                    MarkRestartNeeded(new[] { id });
                    ShowResult(Tone.Success, "1 cambio revertido. Se completa al reiniciar Windows.", false, true);
                }
                else
                {
                    HideActivity();
                    ToastMsg(Lang.F("Revertido: {0}", title));
                }
            });
        }

        /// <summary>Revertir todo (D2b): cada cambio que TweakLedger todavía puede deshacer, incluidos los que ya no están en el catálogo.</summary>
        internal void RevertAll(List<string> ids, Dictionary<string, string> titles)
        {
            if (Busy || ids.Count == 0) return;
            bool net = false;
            int reboot = 0;
            foreach (string id in ids)
            {
                if (Meta.CutsNetwork(id)) net = true;
                Tweak t = Find(id);
                if (t != null && t.NeedsReboot) reboot++;
            }
            DialogSpec d = new DialogSpec();
            d.Title = "Revertir todos los cambios";
            d.Body = Lang.Text(Copy.N(ids.Count, "Se restaurará el valor original de {0} ajuste.", "Se restaurarán los valores originales de {0} ajustes."),
                "Cada uno vuelve a como estaba antes de que TweakLedger lo cambiara.");
            d.Note("Los programas que activaste o desactivaste en Arranque no cambian: se gestionan allí.");
            if (net) d.Note("La conexión de red se cortará unos segundos.");
            if (reboot > 0) d.Note(Copy.N(reboot, "{0} cambio se completará cuando reinicies Windows.", "{0} cambios se completarán cuando reinicies Windows."));
            if (Recall("didPermanent", null) != null) d.Note("La limpieza y las apps que quitaste no se pueden deshacer.");
            d.Action = "Revertir todo";
            if (!Ask(d).Confirmed) return;

            List<Step> steps = new List<Step>();
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (string id in ids)
                {
                    if (Meta.CutsNetwork(id) != (pass == 1)) continue;
                    Tweak t = Find(id);
                    Step s = new Step();
                    s.Tweak = t;
                    s.Id = id;
                    s.Title = titles.ContainsKey(id) ? titles[id] : id;
                    s.Revert = true;
                    s.AfterRevert = AfterRevertFor(id, t);
                    steps.Add(s);
                }
            }
            Staged.Clear();
            RunSteps(steps, false, true);
        }
    }
}
