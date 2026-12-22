using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace TweakLedger.Core
{
    /// <summary>
    /// Trabaja en las carpetas del usuario con los permisos normales del usuario, sin los de administrador con los que corre
    /// TweakLedger. Los ajustes de los juegos y los archivos temporales están donde cualquier programa del usuario puede poner un
    /// enlace que lleve a otro sitio: con estos permisos, seguirlo no consigue nada que ese programa no pudiera hacer por su cuenta.
    /// Solo cambia el hilo que hace el trabajo y solo mientras lo hace. Si Windows no lo permite se lanza una excepción: no se
    /// intenta con más permisos de los que tocan.
    /// </summary>
    internal static class UserRights
    {
        private const uint Duplicate = 0x2, Impersonate = 0x4, Query = 0x8, AdjustDefault = 0x80;
        private const uint WithoutAdmin = 0x4;                   // LUA_TOKEN: lo mismo que quita Windows a un programa sin elevar
        private const int Owner = 4, Integrity = 25;             // TOKEN_INFORMATION_CLASS

        [StructLayout(LayoutKind.Sequential)]
        private struct SidAndAttributes
        {
            public IntPtr Sid;
            public uint Attributes;
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool CreateRestrictedToken(IntPtr token, uint flags, uint disableCount, IntPtr disable, uint deleteCount, IntPtr delete,
                                                         uint restrictCount, IntPtr restrict, out IntPtr less);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool DuplicateTokenEx(IntPtr token, uint access, IntPtr attributes, int level, int type, out IntPtr copy);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool SetTokenInformation(SafeAccessTokenHandle token, int what, ref SidAndAttributes value, int length);

        private static readonly object Sync = new object();
        private static SafeAccessTokenHandle user;

        [ThreadStatic]
        private static bool limited;

        public static T Run<T>(Func<T> work)
        {
            return limited || !Elevation.IsAdmin() ? work() : Limited(work);
        }

        public static void Run(Action work)
        {
            Run<object>(() => { work(); return null; });
        }

        /// <summary>Como Run, pero también cuando TweakLedger corre sin permisos de administrador (para la autoprueba).</summary>
        internal static T Limited<T>(Func<T> work)
        {
            SafeAccessTokenHandle token = User();
            limited = true;
            try { return WindowsIdentity.RunImpersonated(token, work); }
            finally { limited = false; }
        }

        /// <summary>
        /// Vuelve un momento a los permisos del programa: el registro está en una carpeta donde el usuario no puede escribir. Se
        /// mira con qué permisos trabaja de verdad el hilo, y no solo la marca de arriba: a un hilo abierto mientras se trabajaba
        /// como el usuario, .NET le pasa esos permisos pero no la marca.
        /// </summary>
        public static void AsProgram(Action work)
        {
            bool was = limited, borrowed = Borrowed();
            if (!was && !borrowed) { work(); return; }
            limited = false;
            try { WindowsIdentity.RunImpersonated(SafeAccessTokenHandle.InvalidHandle, work); }
            finally
            {
                limited = was;
                // .NET devuelve después al hilo los permisos que tenía. Si Windows no le deja, lo que quedara por hacer se haría
                // con los del programa creyendo que son los de la cuenta, y quien llama desde el registro ni se enteraría del
                // error: ahí se para todo, que es lo que hace .NET cuando lo que no puede es quitárselos.
                if (borrowed && !Borrowed()) Environment.FailFast("TweakLedger no pudo volver a trabajar con los permisos normales de la cuenta.");
            }
        }

        /// <summary>¿Trabaja este hilo con unos permisos que no son los del programa?</summary>
        private static bool Borrowed()
        {
            using (WindowsIdentity thread = WindowsIdentity.GetCurrent(true)) return thread != null;
        }

        public static byte[] Read(string userFile) { return Run(() => File.ReadAllBytes(userFile)); }

        public static void Write(string userFile, byte[] content) { Run(() => File.WriteAllBytes(userFile, content)); }

        private static SafeAccessTokenHandle User()
        {
            lock (Sync) { return user ?? (user = Make()); }
        }

        private static SafeAccessTokenHandle Make()
        {
            IntPtr own = IntPtr.Zero, less = IntPtr.Zero, copy;
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), Duplicate | Query, out own)) throw Failure();
                if (!CreateRestrictedToken(own, WithoutAdmin, 0, IntPtr.Zero, 0, IntPtr.Zero, 0, IntPtr.Zero, out less)) throw Failure();
                if (!DuplicateTokenEx(less, Duplicate | Impersonate | Query | AdjustDefault, IntPtr.Zero, 2 /* suplantar */, 2 /* para un hilo */, out copy)) throw Failure();
            }
            finally
            {
                if (less != IntPtr.Zero) CloseHandle(less);
                if (own != IntPtr.Zero) CloseHandle(own);
            }
            SafeAccessTokenHandle token = new SafeAccessTokenHandle(copy);
            try
            {
                // Sin esto conservaría el nivel de integridad de administrador, y lo que creara sería del grupo de administradores.
                Set(token, Integrity, new SecurityIdentifier("S-1-16-8192"), 0x20);
                using (WindowsIdentity me = WindowsIdentity.GetCurrent()) Set(token, Owner, me.User, 0);
                return token;
            }
            catch
            {
                token.Dispose();
                throw;
            }
        }

        private static void Set(SafeAccessTokenHandle token, int what, SecurityIdentifier sid, uint attributes)
        {
            byte[] raw = new byte[sid.BinaryLength];
            sid.GetBinaryForm(raw, 0);
            GCHandle pin = GCHandle.Alloc(raw, GCHandleType.Pinned);
            try
            {
                SidAndAttributes value;
                value.Sid = pin.AddrOfPinnedObject();
                value.Attributes = attributes;
                if (!SetTokenInformation(token, what, ref value, Marshal.SizeOf(value))) throw Failure();
            }
            finally { pin.Free(); }
        }

        private static Exception Failure()
        {
            return new IOException(Lang.F("Windows no deja trabajar con los permisos normales de tu cuenta: {0}", new Win32Exception(Marshal.GetLastWin32Error()).Message));
        }
    }
}
