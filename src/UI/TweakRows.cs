using System;
using System.Collections.Generic;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// La fila de un ajuste y su detalle desplegado, compartidos por Optimizar y Juegos: el mismo interruptor que prepara
    /// el cambio, las mismas notas de estado y el mismo texto de "qué hace".
    /// </summary>
    internal static class TweakRows
    {
        /// <summary>"3 de 7 activos".</summary>
        public static string ActiveOf(int active, int total) { return Lang.N(total, "{0} de {1} activo", "{0} de {1} activos", active, total); }

        /// <summary>Lo que sigue a "5 cambios pendientes" en la barra de la página: cuántos se activarán y cuántos se revertirán.</summary>
        public static string StagedDetail(int on, int off)
        {
            List<string> parts = new List<string>();
            if (on > 0) parts.Add(Lang.F("{0} por activar", on));
            if (off > 0) parts.Add(Lang.F("{0} por revertir", off));
            return Lang.F(" · {0}", Lang.Join(" · ", parts));
        }

        /// <param name="title">Título de la fila; null usa el del ajuste.</param>
        public static Row Build(MainForm app, Tweak t, bool searching, string title)
        {
            string id = t.Id;
            TweakState s = app.StateOf(id);
            bool ours = app.Backed.Contains(id);
            Row r = Row.Item(id, title ?? Meta.Title(t), Meta.Benefit(t));
            r.Data = t;

            if (s == TweakState.NotAvailable)
            {
                r.Dim = true;
                r.Static = true;
                // El motivo de un ajuste de un juego suele ser del juego (su API gráfica, su anticheat), no del equipo.
                r.Sub = Lang.F(t.Game != null ? "No disponible: {0}." : "No disponible en este equipo: {0}.", t.UnavailableReason() ?? "no aplica");
                r.Note = "No disponible";
                return r;
            }
            r.Expandable = true;
            bool target;
            bool staged = app.Staged.TryGetValue(id, out target);
            if (app.BusyId == id)
            {
                r.Busy = true;
                r.Note = app.BusyReverting ? "Revirtiendo…" : "Aplicando…";
            }
            else if (s == TweakState.Applied && !ours)
            {
                r.Trail = Trail.Mark;
                r.Note = "Ya estaba así";
                r.Tip = Copy.NativeTip;
            }
            else
            {
                r.Trail = Trail.Toggle;
                r.On = staged ? target : s == TweakState.Applied;
                r.Staged = staged;
                r.Disabled = !app.CanChange;
                if (staged)
                {
                    r.Note = !target ? "Se revertirá" : (s == TweakState.Partial ? "Se completará" : "Se activará");
                    r.NoteTone = Tone.Accent;
                }
                else if (s == TweakState.NotApplied && ours) { r.Note = "Se desactivó"; r.NoteTone = Tone.Warning; }
                else if (s == TweakState.Partial) { r.Note = "Parcial"; r.NoteTone = Tone.Warning; }
                else if (s == TweakState.Unknown) r.Note = "Sin verificar";
            }
            // Como mucho dos notas o etiquetas por fila: nota de estado, riesgo, reinicio.
            int room = 2 - (r.Note != null ? 1 : 0);
            if (searching && room > 0) { r.Tag(Meta.LevelTag[Meta.Level(t)], Tone.Neutral); room--; }
            if (t.Risk != Risk.Seguro && room > 0) { r.Tag(Copy.Risk(t.Risk), Copy.RiskTone(t.Risk)); room--; }
            if (room > 0)
            {
                if (s == TweakState.Applied && app.RebootIds.Contains(id)) r.Tag("Se activa al reiniciar", Tone.Neutral);
                else if (t.NeedsReboot && s != TweakState.Applied) r.Tag("Requiere reinicio", Tone.Neutral);
            }
            string err;
            if (app.RowErrors.TryGetValue(id, out err))
            {
                r.Error = err;
                r.ErrorAction = "Reintentar";
            }
            return r;
        }

        public static void FillDetail(MainForm app, Row r)
        {
            Tweak t = r.Data as Tweak;
            if (t == null) return;
            TweakState s = app.StateOf(t.Id);
            bool ours = app.Backed.Contains(t.Id);
            List<Detail> d = new List<Detail>();
            d.Add(Detail.Heading("Qué hace"));
            d.Add(Detail.Para(t.Description));
            d.Add(Detail.Facts()
                .Part(Copy.Risk(t.Risk), Copy.RiskTone(t.Risk))
                .Part(Copy.Impact(t.Impact), Tone.Neutral)
                .Part(t.NeedsReboot ? "Requiere reinicio" : "No requiere reinicio", Tone.Neutral));

            // Qué cambiaría exactamente en este equipo (perfiles de juego): opción, valor de ahora y valor nuevo.
            if (t.Preview != null)
            {
                List<string[]> rows = null;
                try { rows = t.Preview(); }
                catch (Exception ex) { Ui.Warn("vista previa de " + t.Id, ex); }
                if (rows != null && rows.Count > 0)
                {
                    bool pending = false;
                    List<string[]> pairs = new List<string[]>();
                    foreach (string[] p in rows)
                    {
                        if (p[2] != null) pending = true;
                        pairs.Add(new[] { p[0], p[2] == null ? Lang.F("{0}  (ya está así)", p[1]) : Lang.F("{0}  →  {1}", p[1], p[2]) });
                    }
                    d.Add(Detail.Heading(pending ? "Qué cambiaría en este equipo" : "Cómo está ahora"));
                    d.Add(Detail.Well(pairs));
                }
            }

            string when = null;
            string stamp;
            DateTime at;
            if (app.AppliedAt.TryGetValue(t.Id, out stamp) && Copy.TryParseStamp(stamp, out at)) when = Copy.WhenPhrase(at);
            string state;
            if (s == TweakState.Applied) state = ours ? "Activo. Lo activó TweakLedger y se puede revertir." : "Tu Windows ya estaba configurado así. TweakLedger no cambió nada.";
            else if (s == TweakState.Partial) state = "Solo una parte está activa. Actívalo para completarlo.";
            else if (s == TweakState.Unknown) state = "No se pudo leer el estado actual. Puedes activarlo igual.";
            else if (ours) state = when == null ? "TweakLedger lo activó, pero ya no está activo. Actívalo de nuevo."
                                                : Lang.F("TweakLedger lo activó {0}, pero ya no está activo. Actívalo de nuevo.", when);
            else state = "Inactivo.";
            d.Add(Detail.Para(state));
            if (ours && s == TweakState.Applied)
            {
                int n = 0;
                try { n = Backup.EntriesFor(t.Id).Count; } catch { }
                d.Add(Detail.Para(Lang.Text(when == null ? "Activado por TweakLedger." : Lang.F("Activado por TweakLedger {0}.", when),
                                            Copy.N(n, "{0} valor original guardado.", "{0} valores originales guardados."))));
            }
            string open = MainForm.BlockerName(t);
            if (open != null) d.Add(Detail.Para(Lang.F("{0} está abierto: ciérralo antes de activar o revertir este ajuste.", open), Tone.Warning));
            r.Details = d;
        }
    }
}
