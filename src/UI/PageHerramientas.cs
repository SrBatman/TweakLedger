using System;
using System.Collections.Generic;
using TweakLedger.Core;
using TweakLedger.Tweaks;

namespace TweakLedger.UI
{
    /// <summary>
    /// Herramientas: lo que no es un ajuste con interruptor. El servidor DNS (se aplica al instante y queda en Historial),
    /// dos reparaciones estándar de Windows (siempre con confirmación) y accesos a los paneles clásicos.
    /// </summary>
    internal sealed class PageHerramientas : Page
    {
        private static readonly string[] DnsSegs = BuildSegs();
        private static readonly bool[] DnsAct = BuildAct();
        private static readonly string[] DnsTips = BuildTips();

        private DnsState dns;
        private bool dnsLoading, dnsFailed, dnsBusy;

        private static string[] BuildSegs()
        {
            string[] s = new string[DnsTool.Providers.Length + 1];
            s[0] = "Automático";
            for (int i = 0; i < DnsTool.Providers.Length; i++) s[i + 1] = DnsTool.Providers[i].Name;
            return s;
        }

        private static bool[] BuildAct()
        {
            bool[] a = new bool[DnsTool.Providers.Length + 1];
            for (int i = 1; i < a.Length; i++) a[i] = true;
            return a;
        }

        private static string[] BuildTips()
        {
            string[] t = new string[DnsTool.Providers.Length + 1];
            t[0] = "Usa el servidor que da tu router o tu proveedor de Internet.";
            for (int i = 0; i < DnsTool.Providers.Length; i++) t[i + 1] = Lang.F("{0} · {1}", DnsTool.Providers[i].V4[0], DnsTool.Providers[i].Note);
            return t;
        }

        public PageHerramientas(MainForm app)
            : base(app, "herramientas", "Herramientas", "Red, reparación de Windows y accesos a los paneles clásicos", Tk.IcTools)
        {
            List.SegChanged += OnSegChanged;
            List.ButtonClicked += OnButton;
            List.RowClicked += OnRowClicked;
            List.Expanding += FillDetail;
        }

        /// <summary>True cuando ya se leyó (o falló) la configuración de DNS: lo usan las capturas.</summary>
        public bool Loaded { get { return dns != null || dnsFailed; } }

        public override void Shown() { Rebuild(); LoadDns(); }
        public override void Reload() { LoadDns(); }
        public override void DataChanged() { if (Visible) Rebuild(); }

        public override void BusyChanged()
        {
            base.BusyChanged();
            if (Visible) Rebuild();
        }

        private void LoadDns()
        {
            if (dnsLoading) return;
            dnsLoading = true;
            DnsState st = null;
            App.RunRead("servidor DNS", () => { st = DnsTool.Read(); }, error =>
            {
                dnsLoading = false;
                dnsFailed = error != null || st == null;
                if (!dnsFailed) dns = st;
                Rebuild();
            });
        }

        // ------------------------------------------------------------------ filas

        private int DnsIndex()
        {
            if (dns == null || !dns.Found || dns.ProviderId == null) return dns != null && dns.Found ? 0 : -1;
            for (int i = 0; i < DnsTool.Providers.Length; i++) if (DnsTool.Providers[i].Id == dns.ProviderId) return i + 1;
            return -1;      // fijado a mano con otros servidores: ningún segmento marcado
        }

        private string DnsLine()
        {
            if (dnsFailed) return "No se pudo leer la configuración de red.";
            if (dns == null) return "Leyendo la configuración de red…";
            if (!dns.Found) return "No hay un adaptador de red activo.";
            if (dns.ProviderId == null) return "Automático: el servidor lo da tu router o tu proveedor de Internet.";
            DnsProvider p = DnsTool.Find(dns.ProviderId);
            if (p != null) return Lang.F("{0} ({1}). {2}", p.Name, p.V4[0], p.Note);
            return Lang.F("Fijado a mano: {0}.", Lang.Join(", ", dns.V4.Length > 0 ? dns.V4 : dns.V6));
        }

        private void Rebuild()
        {
            List<Row> rows = new List<Row>();
            bool can = App.CanChange;

            rows.Add(Row.Section("Red", null));
            Row d = Row.Item("dns", "Servidor DNS", DnsLine());
            d.Expandable = true;
            if (dnsBusy) d.Busy = true;
            else
            {
                d.Trail = Trail.Segmented;
                d.Segs = DnsSegs;
                d.SegAction = DnsAct;
                d.SegTips = DnsTips;
                d.Seg = DnsIndex();
                d.Disabled = !can || dns == null || !dns.Found;
            }
            rows.Add(d);

            Row n = Row.Item("netreset", "Restablecer la red", "Para cuando Internet falla sin motivo aparente. Requiere reiniciar Windows.");
            n.Expandable = true;
            n.Trail = Trail.Button;
            n.Button = "Restablecer";
            n.ButtonKind = BtnKind.Secondary;
            n.Disabled = !can;
            rows.Add(n);

            rows.Add(Row.Section("Reparación de Windows", null));
            Row s = Row.Item("sfc", "Comprobar y reparar archivos de Windows", "Usa DISM y SFC, las herramientas de Microsoft. Tarda de 10 a 30 minutos.");
            s.Expandable = true;
            s.Trail = Trail.Button;
            s.Button = "Comprobar";
            s.ButtonKind = BtnKind.Secondary;
            s.Disabled = !can;
            rows.Add(s);

            rows.Add(Row.Section("Paneles clásicos de Windows", null));
            for (int i = 0; i < WindowsPanels.Items.Length; i++)
            {
                Row p = Row.Item("panel-" + i, WindowsPanels.Items[i].Title, null);
                p.Data = WindowsPanels.Items[i];
                p.Clickable = true;
                rows.Add(p);
            }
            rows.Add(Row.Foot("Las reparaciones no son ajustes: no se guardan en Historial y no se pueden deshacer desde TweakLedger."));
            List.SetRows(rows);
        }

        private void FillDetail(Row r)
        {
            List<Detail> d = new List<Detail>();
            if (r.Id == "dns")
            {
                d.Add(Detail.Heading("Qué cambia"));
                d.Add(Detail.Para("El DNS traduce nombres como epicgames.com a direcciones. Cambiarlo no baja el ping dentro de la partida: afecta a lo que tarda en " +
                                  "empezar una conexión. Puede acelerar la carga de webs y lanzadores y evita los fallos del DNS de algunos proveedores."));
                foreach (DnsProvider p in DnsTool.Providers) d.Add(Detail.KeyValue(p.Name, Lang.F("{0} · {1}", Lang.Join(", ", p.V4), p.Note)));
                d.Add(Detail.Para(Lang.Text(dns != null && dns.Found ? Lang.F("Se aplica al adaptador activo ({0}), en IPv4 e IPv6.", dns.Alias) : "Se aplica al adaptador activo, en IPv4 e IPv6.",
                                            "Una VPN conectada usa su propio DNS. Lo que tenías antes queda guardado: vuelve a Automático aquí o revierte el cambio en Historial.")));
            }
            else if (r.Id == "netreset")
            {
                d.Add(Detail.Heading("Qué hace"));
                d.Add(Detail.Para("Ejecuta netsh winsock reset, netsh int ip reset e ipconfig /flushdns: Windows vuelve a crear su configuración de red desde cero."));
                d.Add(Detail.Para("Se pierden las IP fijas y los DNS puestos a mano, y alguna VPN puede pedir que la repares. No se puede deshacer desde TweakLedger."));
            }
            else if (r.Id == "sfc")
            {
                d.Add(Detail.Heading("Qué hace"));
                d.Add(Detail.Para("Ejecuta DISM /Online /Cleanup-Image /RestoreHealth y después sfc /scannow. Buscan archivos de Windows dañados y los sustituyen por copias buenas."));
                d.Add(Detail.Para("No toca tus archivos, tus juegos ni tus ajustes. Puedes seguir usando el PC mientras trabaja."));
            }
            r.Details = d;
        }

        // ------------------------------------------------------------------ acciones

        private void OnSegChanged(Row r)
        {
            if (r.Id != "dns") return;
            string id = r.Seg <= 0 ? null : DnsTool.Providers[r.Seg - 1].Id;
            ApplyDns(id, true);
        }

        /// <summary>Cambia el DNS al instante. Es reversible, así que no pregunta: avisa y ofrece deshacer.</summary>
        private void ApplyDns(string providerId, bool offerUndo)
        {
            if (Ui.Static || App.Busy || dns == null || !dns.Found) { Rebuild(); return; }
            string before = dns.ProviderId;
            if (before == providerId) { Rebuild(); return; }
            string error = null;
            DnsState after = null;
            dnsBusy = true;
            bool started = App.RunTask("Cambiando el servidor DNS…", ctx =>
            {
                error = DnsTool.Set(providerId);
                after = DnsTool.Read();
            }, ctx =>
            {
                dnsBusy = false;
                if (after != null) dns = after;
                if (ctx.Error != null || error != null)
                {
                    List<string[]> lines = new List<string[]>();
                    lines.Add(new[] { "error", "Servidor DNS", Copy.Reason(ctx.Error != null ? ctx.Error.Message : error) });
                    App.SetDetails("No se pudo cambiar el servidor DNS.", lines);
                    App.ShowResult(Tone.Warning, "No se pudo cambiar el servidor DNS.", true, false);
                }
                else
                {
                    DnsProvider p = providerId == null ? null : DnsTool.Find(providerId);
                    string text = p == null ? "DNS en automático" : Lang.F("DNS: {0}", p.Name);
                    App.HideActivity();
                    if (offerUndo && before != DnsTool.Custom) App.ToastMsg(text, "Deshacer", () => ApplyDns(before, false));
                    else App.ToastMsg(text);
                }
                Rebuild();
            });
            if (!started) dnsBusy = false;
            Rebuild();
        }

        private void OnButton(Row r)
        {
            if (r.Id == "netreset") ResetNetwork();
            else if (r.Id == "sfc") RepairFiles();
        }

        private void OnRowClicked(Row r)
        {
            WindowsPanel p = r.Data as WindowsPanel;
            if (p == null || Ui.Static) return;
            string err = null;
            App.RunRead("abrir " + p.Title, () => { err = WindowsPanels.Open(p); }, ex =>
            {
                if (ex != null) err = ex.Message;
                if (err == null) return;
                Logger.Warn("No se pudo abrir {0}: {1}", p.Title, err);
                App.ShowResult(Tone.Warning, Lang.F("No se pudo abrir {0}.", p.Title), false, false);
            });
        }

        private void ResetNetwork()
        {
            if (Ui.Static || App.Busy) return;
            DialogSpec d = new DialogSpec();
            d.Kind = DialogKind.Danger;
            d.Title = "Restablecer la red";
            d.Body = "Windows volverá a crear su configuración de red desde cero. Úsalo solo si Internet falla sin motivo aparente.";
            d.Note("Se pierden las IP fijas y los DNS puestos a mano.");
            d.Note("Alguna VPN puede pedir que la repares o la reinstales.");
            d.Warn("Hay que reiniciar Windows para completarlo. TweakLedger no puede deshacerlo.");
            d.Action = "Restablecer la red";
            if (!App.Ask(d).Confirmed) return;

            bool ok = false;
            List<string> done = new List<string>();
            App.RunTask("Restableciendo la red…", ctx => { ok = RepairTools.ResetNetwork(done); }, ctx =>
            {
                List<string[]> lines = new List<string[]>();
                foreach (string l in done) lines.Add(new[] { "info", l, "" });
                App.Persist("didPermanent", "1");
                if (ctx.Error != null || !ok)
                {
                    if (ctx.Error != null) lines.Add(new[] { "error", "Red", Copy.Reason(ctx.Error.Message) });
                    App.SetDetails("No se pudo restablecer la red.", lines);
                    App.ShowResult(Tone.Warning, "No se pudo restablecer la red.", true, false);
                    return;
                }
                App.SetDetails("Red restablecida", lines);
                App.MarkRestartNeeded(new[] { "net-reset" });
                App.ShowResult(Tone.Success, "Red restablecida. Se completa al reiniciar Windows.", false, true);
                LoadDns();
            });
        }

        private void RepairFiles()
        {
            if (Ui.Static || App.Busy) return;
            DialogSpec d = new DialogSpec();
            d.Title = "Comprobar y reparar archivos de Windows";
            d.Body = "Se ejecutan DISM y SFC, las herramientas de Microsoft que buscan archivos de sistema dañados y los reparan.";
            d.Note("Tarda de 10 a 30 minutos. Puedes seguir usando el PC; si necesitas cerrar TweakLedger, pulsa antes Detener.");
            d.Note("No toca tus archivos, tus juegos ni tus ajustes.");
            d.Action = "Comprobar";
            if (!App.Ask(d).Confirmed) return;

            bool ok = false;
            List<string> done = new List<string>();
            App.RunTask("Comprobando la imagen de Windows (DISM)…", ctx =>
            {
                ctx.Stoppable = true;
                ok = RepairTools.SystemFiles(text => ctx.Report(text, 0, 0), done, () => ctx.StopRequested);
            }, ctx =>
            {
                if (ctx.StopRequested)
                {
                    App.ShowResult(Tone.Warning, "Comprobación detenida. Puedes repetirla cuando quieras.", false, false);
                    return;
                }
                List<string[]> lines = new List<string[]>();
                foreach (string l in done) lines.Add(new[] { ok ? "ok" : "info", l, "" });
                if (ctx.Error != null) lines.Add(new[] { "error", "Reparación", Copy.Reason(ctx.Error.Message) });
                if (ctx.Error != null || !ok)
                {
                    App.SetDetails("La comprobación terminó con avisos.", lines);
                    App.ShowResult(Tone.Warning, "La comprobación terminó con avisos.", true, false);
                }
                else
                {
                    App.SetDetails("Archivos de Windows comprobados", lines);
                    App.ShowResult(Tone.Success, "Archivos de Windows comprobados: sin errores pendientes.", false, false);
                }
            });
        }
    }
}
