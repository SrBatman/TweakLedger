using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;

namespace TweakLedger.Core
{
    /// <summary>Un evento de traza de Windows reducido a lo que TweakLedger necesita.</summary>
    public struct EtwEvent
    {
        /// <summary>Índice del proveedor dentro de la lista con la que se abrió la sesión, o -1 si es otro.</summary>
        public int Provider;
        public ushort Id;
        public int ProcessId;
        /// <summary>Momento del evento en unidades de 100 nanosegundos.</summary>
        public long Time;
        /// <summary>Primer puntero de los datos del evento (en los eventos de presentación, la cadena de intercambio), o 0.</summary>
        public ulong FirstPointer;
    }

    /// <summary>
    /// Seguimiento de eventos de Windows (ETW) en tiempo real: lo mismo que usan PresentMon y CapFrameX para contar los
    /// fotogramas de un juego. Solo escucha lo que Windows ya publica; no inyecta nada ni toca el proceso del juego.
    /// Estructuras y constantes de evntrace.h y evntcons.h (Windows SDK), solo para procesos de 64 bits.
    /// </summary>
    public static class Etw
    {
        /// <summary>Microsoft-Windows-DXGI: presentaciones de Direct3D 10, 11 y 12.</summary>
        public static readonly Guid Dxgi = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
        /// <summary>Microsoft-Windows-D3D9: presentaciones de Direct3D 9.</summary>
        public static readonly Guid D3D9 = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9");
        public const ushort DxgiPresentStart = 42;
        public const ushort DxgiPresentOverlayStart = 55;
        public const ushort D3D9PresentStart = 1;

        // ---- EVENT_TRACE_PROPERTIES: 120 bytes y detrás el nombre de la sesión ----
        private const int PropsSize = 120;
        private const int NameBytes = 2 * 1024;
        private const int OffWnodeBufferSize = 0, OffWnodeClientContext = 40, OffWnodeFlags = 44;
        private const int OffBufferSize = 48, OffMinimumBuffers = 52, OffMaximumBuffers = 56, OffLogFileMode = 64, OffFlushTimer = 68;
        private const int OffLogFileNameOffset = 112, OffLoggerNameOffset = 116;
        private const uint WnodeFlagTracedGuid = 0x00020000;
        private const uint RealTimeMode = 0x00000100;
        private const uint ControlStop = 1;

        // ---- EVENT_TRACE_LOGFILEW (448 bytes en 64 bits) ----
        private const int LogfileSize = 448;
        private const int OffLogFileName = 0, OffLoggerName = 8, OffProcessTraceMode = 28, OffEventRecordCallback = 424;
        private const uint ModeRealTime = 0x00000100;
        private const uint ModeEventRecord = 0x10000000;

        // ---- EVENT_RECORD ----
        private const int OffFlags = 4, OffProcessId = 12, OffTimeStamp = 16, OffProviderId = 24, OffEventId = 40, OffUserDataLength = 86, OffUserData = 96;
        private const ushort Flag32BitHeader = 0x0020;

        private const int ErrorAccessDenied = 5, ErrorAlreadyExists = 183;

        [DllImport("advapi32.dll", EntryPoint = "StartTraceW", CharSet = CharSet.Unicode)]
        private static extern int StartTrace(out ulong session, string name, IntPtr properties);

        [DllImport("advapi32.dll", EntryPoint = "ControlTraceW", CharSet = CharSet.Unicode)]
        private static extern int ControlTrace(ulong session, string name, IntPtr properties, uint control);

        [DllImport("advapi32.dll")]
        private static extern int EnableTraceEx2(ulong session, ref Guid provider, uint controlCode, byte level, ulong matchAny, ulong matchAll, uint timeout, IntPtr parameters);

        [DllImport("advapi32.dll", EntryPoint = "OpenTraceW", SetLastError = true)]
        private static extern ulong OpenTrace(IntPtr logfile);

        [DllImport("advapi32.dll")]
        private static extern int ProcessTrace(ulong[] handles, uint count, IntPtr start, IntPtr end);

        [DllImport("advapi32.dll")]
        private static extern int CloseTrace(ulong handle);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate void RecordCallback(IntPtr record);

        private static IntPtr Zeroed(int size)
        {
            IntPtr p = Marshal.AllocHGlobal(size);
            Marshal.Copy(new byte[size], 0, p, size);
            return p;
        }

        private static IntPtr NewProperties()
        {
            int size = PropsSize + NameBytes + NameBytes;
            IntPtr p = Zeroed(size);
            Marshal.WriteInt32(p, OffWnodeBufferSize, size);
            Marshal.WriteInt32(p, OffWnodeClientContext, 1);                      // reloj de alta resolución
            Marshal.WriteInt32(p, OffWnodeFlags, unchecked((int)WnodeFlagTracedGuid));
            Marshal.WriteInt32(p, OffBufferSize, 64);                             // KB por búfer
            Marshal.WriteInt32(p, OffMinimumBuffers, 16);
            Marshal.WriteInt32(p, OffMaximumBuffers, 64);
            Marshal.WriteInt32(p, OffLogFileMode, unchecked((int)RealTimeMode));
            Marshal.WriteInt32(p, OffFlushTimer, 1);                              // entrega cada segundo como mucho
            Marshal.WriteInt32(p, OffLogFileNameOffset, 0);
            Marshal.WriteInt32(p, OffLoggerNameOffset, PropsSize);
            return p;
        }

        /// <summary>Divide un identificador de proveedor en las dos mitades con las que aparece en el registro del evento.</summary>
        private static void Halves(Guid g, out long a, out long b)
        {
            byte[] raw = g.ToByteArray();
            a = BitConverter.ToInt64(raw, 0);
            b = BitConverter.ToInt64(raw, 8);
        }

        private static EtwEvent Parse(IntPtr rec, long[] halves)
        {
            EtwEvent e = new EtwEvent();
            e.Provider = -1;
            long a = Marshal.ReadInt64(rec, OffProviderId), b = Marshal.ReadInt64(rec, OffProviderId + 8);
            if (halves != null)
                for (int i = 0; i + 1 < halves.Length; i += 2)
                    if (halves[i] == a && halves[i + 1] == b) { e.Provider = i / 2; break; }
            e.Id = unchecked((ushort)Marshal.ReadInt16(rec, OffEventId));
            e.ProcessId = Marshal.ReadInt32(rec, OffProcessId);
            e.Time = Marshal.ReadInt64(rec, OffTimeStamp);
            int length = unchecked((ushort)Marshal.ReadInt16(rec, OffUserDataLength));
            IntPtr data = Marshal.ReadIntPtr(rec, OffUserData);
            if (data != IntPtr.Zero)
            {
                bool narrow = (unchecked((ushort)Marshal.ReadInt16(rec, OffFlags)) & Flag32BitHeader) != 0;   // el evento viene de un proceso de 32 bits
                if (narrow && length >= 4) e.FirstPointer = unchecked((uint)Marshal.ReadInt32(data));
                else if (!narrow && length >= 8) e.FirstPointer = unchecked((ulong)Marshal.ReadInt64(data));
            }
            return e;
        }

        /// <summary>
        /// Lee todos los eventos de un archivo de traza (.etl). Se usa en la autoprueba para comprobar, sin permisos de
        /// administrador, que el lector entiende los registros de Windows. Devuelve null o el motivo del fallo.
        /// </summary>
        public static string ReadFile(string path, Action<EtwEvent> onEvent)
        {
            if (IntPtr.Size != 8) return "solo está preparado para 64 bits";
            IntPtr logfile = Zeroed(LogfileSize), name = Marshal.StringToHGlobalUni(path);
            RecordCallback callback = rec => { try { onEvent(Parse(rec, null)); } catch { } };
            try
            {
                Marshal.WriteIntPtr(logfile, OffLogFileName, name);
                Marshal.WriteInt32(logfile, OffProcessTraceMode, unchecked((int)ModeEventRecord));
                Marshal.WriteIntPtr(logfile, OffEventRecordCallback, Marshal.GetFunctionPointerForDelegate(callback));
                ulong trace = OpenTrace(logfile);
                if (trace == ulong.MaxValue) return "no se pudo abrir (error " + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture) + ")";
                try
                {
                    int rc = ProcessTrace(new[] { trace }, 1, IntPtr.Zero, IntPtr.Zero);
                    return rc == 0 ? null : "no se pudo leer (error " + rc.ToString(CultureInfo.InvariantCulture) + ")";
                }
                finally { CloseTrace(trace); }
            }
            finally
            {
                GC.KeepAlive(callback);
                Marshal.FreeHGlobal(logfile);
                Marshal.FreeHGlobal(name);
            }
        }

        /// <summary>Una sesión de traza en tiempo real con su hilo lector. Necesita permisos de administrador.</summary>
        public sealed class Session
        {
            private string name;
            private ulong session, trace = ulong.MaxValue;
            private IntPtr logfile, loggerName;
            private RecordCallback callback;      // se guarda para que el recolector no lo libere mientras Windows lo usa
            private Thread reader;
            private bool stopped;

            private Session() { }

            private static void StopByName(string name)
            {
                IntPtr p = NewProperties();
                try { ControlTrace(0, name, p, ControlStop); }
                finally { Marshal.FreeHGlobal(p); }
            }

            /// <summary>Abre la sesión, activa los proveedores y empieza a entregar eventos. Devuelve null y el motivo si no se pudo.</summary>
            public static Session Start(string name, Guid[] providers, Action<EtwEvent> onEvent, out string error)
            {
                error = null;
                if (IntPtr.Size != 8) { error = "La medición solo está preparada para Windows de 64 bits."; return null; }
                Session s = new Session();
                s.name = name;
                IntPtr props = NewProperties();
                try
                {
                    int rc = StartTrace(out s.session, name, props);
                    if (rc == ErrorAlreadyExists)
                    {
                        // quedó abierta de una ejecución anterior que no terminó bien: se cierra y se vuelve a abrir
                        StopByName(name);
                        Marshal.FreeHGlobal(props);
                        props = NewProperties();
                        rc = StartTrace(out s.session, name, props);
                    }
                    if (rc == ErrorAccessDenied) { error = "Hacen falta permisos de administrador para medir."; return null; }
                    if (rc != 0) { error = Lang.F("Windows no pudo iniciar la medición (error {0}).", rc.ToString(CultureInfo.InvariantCulture)); return null; }
                }
                finally { Marshal.FreeHGlobal(props); }

                long[] halves = new long[providers.Length * 2];
                for (int i = 0; i < providers.Length; i++)
                {
                    Halves(providers[i], out halves[2 * i], out halves[2 * i + 1]);
                    Guid g = providers[i];
                    int rc = EnableTraceEx2(s.session, ref g, 1, 4, 0, 0, 0, IntPtr.Zero);
                    if (rc != 0)
                    {
                        StopByName(name);
                        error = Lang.F("Windows no pudo activar el seguimiento de fotogramas (error {0}).", rc.ToString(CultureInfo.InvariantCulture));
                        return null;
                    }
                }

                s.callback = rec => { try { onEvent(Parse(rec, halves)); } catch { } };    // una excepción nunca debe salir hacia Windows
                s.logfile = Zeroed(LogfileSize);
                s.loggerName = Marshal.StringToHGlobalUni(name);
                Marshal.WriteIntPtr(s.logfile, OffLoggerName, s.loggerName);
                Marshal.WriteInt32(s.logfile, OffProcessTraceMode, unchecked((int)(ModeRealTime | ModeEventRecord)));
                Marshal.WriteIntPtr(s.logfile, OffEventRecordCallback, Marshal.GetFunctionPointerForDelegate(s.callback));
                s.trace = OpenTrace(s.logfile);
                if (s.trace == ulong.MaxValue)
                {
                    int win = Marshal.GetLastWin32Error();
                    StopByName(name);
                    s.Free();
                    error = Lang.F("Windows no pudo abrir la medición (error {0}).", win.ToString(CultureInfo.InvariantCulture));
                    return null;
                }
                ulong handle = s.trace;
                s.reader = new Thread(() => ProcessTrace(new[] { handle }, 1, IntPtr.Zero, IntPtr.Zero));
                s.reader.IsBackground = true;
                s.reader.Name = "TweakLedger ETW";
                s.reader.Start();
                return s;
            }

            private void Free()
            {
                if (logfile != IntPtr.Zero) { Marshal.FreeHGlobal(logfile); logfile = IntPtr.Zero; }
                if (loggerName != IntPtr.Zero) { Marshal.FreeHGlobal(loggerName); loggerName = IntPtr.Zero; }
            }

            /// <summary>Cierra la sesión y espera a que el lector entregue lo que quedaba.</summary>
            public void Stop()
            {
                if (stopped) return;
                stopped = true;
                StopByName(name);
                bool finished = reader == null || reader.Join(5000);
                if (trace != ulong.MaxValue) CloseTrace(trace);
                if (!finished && reader != null) reader.Join(2000);
                Free();
                GC.KeepAlive(callback);
            }
        }
    }
}
