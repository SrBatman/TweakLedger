using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace TweakLedger.Core
{
    /// <summary>
    /// Abre un programa o una dirección SIN los permisos de administrador con los que corre TweakLedger.
    ///
    /// Por qué hace falta: la orden de desinstalación de un juego se lee de una parte del registro (y a veces de una carpeta)
    /// que cualquier programa del usuario puede modificar. Si TweakLedger la ejecutara tal cual, lo que ahí hubiera escrito
    /// correría como administrador sin que nadie lo aprobara. Aquí el encargo se le pasa al Explorador de Windows, que corre
    /// con los permisos normales del usuario: el programa se abre igual que desde "Aplicaciones instaladas" y, si necesita ser
    /// administrador, es Windows quien lo pregunta.
    ///
    /// Cómo: se pide al escritorio del Explorador su objeto de automatización y se llama a su ShellExecute (la técnica que
    /// documenta Raymond Chen en The Old New Thing). Si el Explorador no responde no hay alternativa segura: se devuelve el
    /// motivo y NO se abre nada con permisos de administrador.
    /// </summary>
    internal static class Unelevated
    {
        private const int SWC_DESKTOP = 8;
        private const int SWFO_NEEDDISPATCH = 1;
        private const uint SVGIO_BACKGROUND = 0;
        private static readonly Guid ClsidShellWindows = new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
        private static readonly Guid SidTopLevelBrowser = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
        private static readonly Guid IidDispatch = new Guid("00020400-0000-0000-C000-000000000046");

        [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
        private interface IShellWindows
        {
            [return: MarshalAs(UnmanagedType.IDispatch)]
            object FindWindowSW([MarshalAs(UnmanagedType.Struct)] ref object location, [MarshalAs(UnmanagedType.Struct)] ref object locationRoot,
                                int windowClass, out int hwnd, int options);
        }

        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IComServiceProvider
        {
            [return: MarshalAs(UnmanagedType.Interface)]
            object QueryService(ref Guid service, ref Guid riid);
        }

        // De IShellBrowser e IShellView solo se usa un método de cada una; los anteriores se declaran para que ocupen su
        // sitio en la tabla de la interfaz (dos de IOleWindow y diez propios en cada una) y nunca se llaman.
        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellBrowser
        {
            void GetWindow();
            void ContextSensitiveHelp();
            void InsertMenusSB();
            void SetMenuSB();
            void RemoveMenusSB();
            void SetStatusTextSB();
            void EnableModelessSB();
            void TranslateAcceleratorSB();
            void BrowseObject();
            void GetViewStateStream();
            void GetControlWindow();
            void SendControlMsg();
            [return: MarshalAs(UnmanagedType.Interface)]
            object QueryActiveShellView();
        }

        [ComImport, Guid("000214E3-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellView
        {
            void GetWindow();
            void ContextSensitiveHelp();
            void TranslateAccelerator();
            void EnableModeless();
            void UIActivate();
            void Refresh();
            void CreateViewWindow();
            void DestroyViewWindow();
            void GetCurrentInfo();
            void AddPropertySheetPages();
            void SaveViewState();
            void SelectItem();
            [return: MarshalAs(UnmanagedType.IDispatch)]
            object GetItemObject(uint item, ref Guid riid);
        }

        /// <summary>Abre el programa o la dirección con su ventana normal. Devuelve null si se pidió bien; si no, el motivo.</summary>
        public static string Start(string file, string args, string dir)
        {
            return Start(file, args, dir, 1);
        }

        /// <param name="show">Cómo se muestra la ventana (1 = normal, 0 = oculta).</param>
        public static string Start(string file, string args, string dir, int show)
        {
            if (string.IsNullOrEmpty(file)) return "no hay nada que abrir";
            Attempt a = new Attempt();
            // Hilo propio: si el Explorador está colgado, la espera se corta sin bloquear a quien llama.
            Thread th = new Thread(() =>
            {
                a.Error = StartCore(file, args ?? "", dir ?? "", show, a);
                a.Finished = true;
            });
            th.IsBackground = true;
            th.SetApartmentState(ApartmentState.STA);
            th.Start();
            if (th.Join(15000) && a.Finished) return a.Error;
            // Se acabó la espera. Si el encargo aún no había salido, se anula: nada se abrirá más tarde, cuando quien llamó
            // ya dio el intento por fallido (y quizá lo repitió).
            if (Interlocked.CompareExchange(ref a.State, Dropped, Pending) == Pending) return "el Explorador de Windows no respondió";
            // El encargo ya estaba en manos del Explorador y no se puede retirar: se le da un poco más y se cuenta como hecho.
            if (th.Join(5000) && a.Finished) return a.Error;
            return null;
        }

        private const int Pending = 0, Sent = 1, Dropped = 2;

        /// <summary>Un intento de abrir algo: su estado decide, sin carreras, si el encargo llega a salir o se anula antes.</summary>
        private sealed class Attempt
        {
            public int State;           // Pending, Sent o Dropped
            public volatile bool Finished;
            public volatile string Error;
        }

        private static void Release(object o)
        {
            try { if (o != null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o); } catch { }
        }

        private static string StartCore(string file, string args, string dir, int show, Attempt attempt)
        {
            object windows = null, desktop = null, browser = null, view = null, folder = null, app = null;
            try
            {
                windows = Activator.CreateInstance(Type.GetTypeFromCLSID(ClsidShellWindows, true));
                object location = 0, root = null;   // CSIDL_DESKTOP y un VARIANT vacío
                int hwnd;
                desktop = ((IShellWindows)windows).FindWindowSW(ref location, ref root, SWC_DESKTOP, out hwnd, SWFO_NEEDDISPATCH);
                if (desktop == null) return "no se encontró el escritorio del Explorador de Windows (¿está cerrado?)";
                Guid service = SidTopLevelBrowser, browserId = typeof(IShellBrowser).GUID, dispatch = IidDispatch;
                browser = ((IComServiceProvider)desktop).QueryService(ref service, ref browserId);
                view = ((IShellBrowser)browser).QueryActiveShellView();
                folder = ((IShellView)view).GetItemObject(SVGIO_BACKGROUND, ref dispatch);
                if (folder == null) return "el escritorio del Explorador de Windows no respondió";
                app = folder.GetType().InvokeMember("Application", BindingFlags.GetProperty, null, folder, null);
                // Último paso antes de abrir: si quien llamó ya dejó de esperar, no se abre nada.
                if (Interlocked.CompareExchange(ref attempt.State, Sent, Pending) != Pending) return "se anuló porque el Explorador de Windows tardó en responder";
                app.GetType().InvokeMember("ShellExecute", BindingFlags.InvokeMethod, null, app, new object[] { file, args, dir, "", show });
                return null;
            }
            catch (TargetInvocationException ex) { return (ex.InnerException ?? ex).Message; }
            catch (Exception ex) { return ex.Message; }
            finally
            {
                Release(app);
                Release(folder);
                Release(view);
                Release(browser);
                Release(desktop);
                Release(windows);
            }
        }
    }
}
