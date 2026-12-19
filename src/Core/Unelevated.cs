using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace TweakLedger.Core
{
    /// <summary>
    /// Abre un programa o una dirección SIN los permisos de administrador con los que corre TweakLedger.
    ///
    /// Por qué hace falta: la orden de desinstalación de un juego se lee de una parte del registro (y a veces de una carpeta)
    /// que cualquier programa del usuario puede modificar. Si TweakLedger la ejecutara tal cual, lo que ahí hubiera escrito
    /// correría como administrador sin que nadie lo aprobara. Lo mismo vale para una carpeta o un panel de Windows: desde una
    /// ventana abierta con permisos de administrador se abre con ellos todo lo demás. Aquí el encargo se le pasa al Explorador de
    /// Windows, que corre con los permisos normales del usuario: el programa se abre igual que desde el menú Inicio y, si necesita
    /// ser administrador, es Windows quien lo pregunta.
    ///
    /// Cómo: se pide al escritorio del Explorador su objeto de automatización y se llama a su ShellExecute (la técnica que
    /// documenta Raymond Chen en The Old New Thing). Si el Explorador no responde no hay alternativa segura: se devuelve el
    /// motivo y NO se abre nada con permisos de administrador.
    ///
    /// Los objetos del Explorador se usan por su puntero, llamando a cada método por su posición en la tabla de la interfaz, y no
    /// con los envoltorios de .NET. El Explorador corre con menos permisos que TweakLedger y lo que devuelve no es de fiar: a un
    /// envoltorio, .NET le pregunta si detrás hay un objeto suyo y, si le dicen que sí, lo reconstruye a partir de los datos que le
    /// den, que es tanto como ejecutar lo que quiera quien los dio. Por lo mismo no se leen los detalles de un error, solo su código.
    /// </summary>
    internal static class Unelevated
    {
        private const int SWC_DESKTOP = 8;
        private const int SWFO_NEEDDISPATCH = 1;
        private const uint SVGIO_BACKGROUND = 0;
        private const uint CLSCTX_LOCAL_SERVER = 4;
        private const int LocaleUser = 0x400;
        private const ushort Method = 1, PropertyGet = 2;                   // DISPATCH_METHOD y DISPATCH_PROPERTYGET
        private const ushort VtInt = 3, VtText = 8, VtDispatch = 9;         // VT_I4, VT_BSTR y VT_DISPATCH
        // Posición de cada método en la tabla de su interfaz: tres de IUnknown y, delante del que se usa, los de las interfaces de
        // las que hereda (cuatro de IDispatch en IShellWindows, dos de IOleWindow en IShellBrowser e IShellView) y los suyos.
        private const int SlotQueryService = 3, SlotGetIDsOfNames = 5, SlotInvoke = 6, SlotFindWindowSW = 15, SlotQueryActiveShellView = 15, SlotGetItemObject = 15;

        private static readonly Guid ClsidShellWindows = new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
        private static readonly Guid IidShellWindows = new Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85");
        private static readonly Guid IidServiceProvider = new Guid("6D5140C1-7436-11CE-8034-00AA006009FA");
        private static readonly Guid IidShellBrowser = new Guid("000214E2-0000-0000-C000-000000000046");
        private static readonly Guid SidTopLevelBrowser = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
        private static readonly Guid IidDispatch = new Guid("00020400-0000-0000-C000-000000000046");

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, uint context, ref Guid iid, out IntPtr instance);

        [DllImport("oleaut32.dll")]
        private static extern int VariantClear(IntPtr variant);

        /// <summary>VARIANT: el tipo del dato y, tras seis bytes sin uso, el dato.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct Variant
        {
            public ushort Type;
            public ushort Unused1, Unused2, Unused3;
            public IntPtr Value;
            public IntPtr More;
        }

        /// <summary>DISPPARAMS: los argumentos de una llamada por nombre, del último al primero.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct DispParams
        {
            public IntPtr Args;
            public IntPtr NamedArgs;
            public int Count;
            public int NamedCount;
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int FindWindowSW(IntPtr self, ref Variant location, ref Variant root, int windowClass, out int hwnd, int options, out IntPtr dispatch);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryService(IntPtr self, ref Guid service, ref Guid iid, out IntPtr result);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int QueryActiveShellView(IntPtr self, out IntPtr view);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetItemObject(IntPtr self, uint item, ref Guid iid, out IntPtr result);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int GetIDsOfNames(IntPtr self, ref Guid iid, [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPWStr)] string[] names,
                                           int count, int locale, [Out] int[] ids);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int Invoke(IntPtr self, int member, ref Guid iid, int locale, ushort flags, ref DispParams args, IntPtr result, IntPtr exception, IntPtr badArgument);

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

        /// <summary>El método que ocupa esa posición en la tabla de la interfaz del objeto.</summary>
        private static T At<T>(IntPtr obj, int slot) where T : class
        {
            IntPtr table = Marshal.ReadIntPtr(obj);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table, slot * IntPtr.Size), typeof(T));
        }

        /// <summary>El texto de Windows para ese código de error, sin leer lo que el otro lado diga de él.</summary>
        private static string Why(int code)
        {
            Exception ex = Marshal.GetExceptionForHR(code, new IntPtr(-1));
            return ex != null ? ex.Message : "error 0x" + code.ToString("X8");
        }

        private static void Release(IntPtr obj)
        {
            if (obj != IntPtr.Zero) Marshal.Release(obj);
        }

        private static Variant Text(string value, List<IntPtr> texts)
        {
            Variant v = new Variant();
            v.Type = VtText;
            v.Value = Marshal.StringToBSTR(value);
            texts.Add(v.Value);
            return v;
        }

        private static Variant Number(int value)
        {
            Variant v = new Variant();
            v.Type = VtInt;
            v.Value = new IntPtr(value);
            return v;
        }

        /// <summary>
        /// Llama a un método, o lee una propiedad, por su nombre. Devuelve el código de Windows (negativo si falló). Si lo devuelto
        /// es otro objeto queda en result, y hay que soltarlo; cualquier otra cosa se descarta sin mirarla.
        /// </summary>
        private static int Call(IntPtr obj, string name, ushort flags, Variant[] args, out IntPtr result)
        {
            result = IntPtr.Zero;
            Guid none = Guid.Empty;
            int[] ids = new int[1];
            int code = At<GetIDsOfNames>(obj, SlotGetIDsOfNames)(obj, ref none, new[] { name }, 1, LocaleUser, ids);
            if (code < 0) return code;
            int size = Marshal.SizeOf(typeof(Variant));
            IntPtr list = IntPtr.Zero, back = IntPtr.Zero;
            try
            {
                back = Marshal.AllocCoTaskMem(size);
                Marshal.StructureToPtr(new Variant(), back, false);
                DispParams p = new DispParams();
                if (args.Length > 0)
                {
                    list = Marshal.AllocCoTaskMem(size * args.Length);
                    for (int i = 0; i < args.Length; i++) Marshal.StructureToPtr(args[args.Length - 1 - i], new IntPtr(list.ToInt64() + (long)i * size), false);
                    p.Args = list;
                    p.Count = args.Length;
                }
                code = At<Invoke>(obj, SlotInvoke)(obj, ids[0], ref none, LocaleUser, flags, ref p, back, IntPtr.Zero, IntPtr.Zero);
                Variant v = (Variant)Marshal.PtrToStructure(back, typeof(Variant));
                if (code >= 0 && v.Type == VtDispatch) result = v.Value;     // pasa a ser nuestro: no se vacía, se suelta después
                else VariantClear(back);
                return code;
            }
            finally
            {
                if (list != IntPtr.Zero) Marshal.FreeCoTaskMem(list);
                if (back != IntPtr.Zero) Marshal.FreeCoTaskMem(back);
            }
        }

        private static string StartCore(string file, string args, string dir, int show, Attempt attempt)
        {
            IntPtr windows = IntPtr.Zero, desktop = IntPtr.Zero, provider = IntPtr.Zero, browser = IntPtr.Zero, view = IntPtr.Zero, folder = IntPtr.Zero,
                   app = IntPtr.Zero, nothing;
            List<IntPtr> texts = new List<IntPtr>();
            try
            {
                Guid clsid = ClsidShellWindows, iid = IidShellWindows;
                int code = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_LOCAL_SERVER, ref iid, out windows);
                if (code < 0) return Why(code);
                Variant location = Number(0), root = new Variant();     // CSIDL_DESKTOP y un VARIANT vacío
                int hwnd;
                code = At<FindWindowSW>(windows, SlotFindWindowSW)(windows, ref location, ref root, SWC_DESKTOP, out hwnd, SWFO_NEEDDISPATCH, out desktop);
                if (code < 0) return Why(code);
                if (desktop == IntPtr.Zero) return "no se encontró el escritorio del Explorador de Windows (¿está cerrado?)";
                iid = IidServiceProvider;
                code = Marshal.QueryInterface(desktop, ref iid, out provider);
                if (code < 0) return Why(code);
                Guid service = SidTopLevelBrowser;
                iid = IidShellBrowser;
                code = At<QueryService>(provider, SlotQueryService)(provider, ref service, ref iid, out browser);
                if (code < 0) return Why(code);
                code = At<QueryActiveShellView>(browser, SlotQueryActiveShellView)(browser, out view);
                if (code < 0) return Why(code);
                iid = IidDispatch;
                code = At<GetItemObject>(view, SlotGetItemObject)(view, SVGIO_BACKGROUND, ref iid, out folder);
                if (code < 0) return Why(code);
                if (folder == IntPtr.Zero) return "el escritorio del Explorador de Windows no respondió";
                code = Call(folder, "Application", PropertyGet, new Variant[0], out app);
                if (code < 0) return Why(code);
                if (app == IntPtr.Zero) return "el escritorio del Explorador de Windows no respondió";
                Variant[] order = { Text(file, texts), Text(args, texts), Text(dir, texts), Text("", texts), Number(show) };
                // Último paso antes de abrir: si quien llamó ya dejó de esperar, no se abre nada.
                if (Interlocked.CompareExchange(ref attempt.State, Sent, Pending) != Pending) return "se anuló porque el Explorador de Windows tardó en responder";
                code = Call(app, "ShellExecute", Method, order, out nothing);
                Release(nothing);
                return code < 0 ? Why(code) : null;
            }
            catch (Exception ex) { return ex.Message; }
            finally
            {
                foreach (IntPtr text in texts) Marshal.FreeBSTR(text);
                Release(app);
                Release(folder);
                Release(view);
                Release(browser);
                Release(provider);
                Release(desktop);
                Release(windows);
            }
        }
    }
}
