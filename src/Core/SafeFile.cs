using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace TweakLedger.Core
{
    /// <summary>
    /// Un archivo o una carpeta abiertos una sola vez. TweakLedger corre como administrador y trabaja en carpetas donde escribe
    /// cualquiera: entre mirar una ruta y usarla, otro programa puede cambiar una de sus carpetas por un enlace que lleve a otro
    /// sitio. Por eso aquí se comprueba lo que ya está abierto y se lee o se borra eso mismo, sin volver a pasar por la ruta.
    /// Si lo último de la ruta es un enlace, se abre el propio enlace y no aquello a lo que apunta.
    /// </summary>
    internal sealed class SafeFile : IDisposable
    {
        private const uint ReadData = 0x1, ReadAttributes = 0x80, DeleteAccess = 0x10000, ReadControl = 0x20000, ReadAll = 0x80000000;
        private const uint ShareRead = 1, ShareWrite = 2, ShareDelete = 4, ShareAll = ShareRead | ShareWrite | ShareDelete;
        private const uint OpenExisting = 3, OpenReparsePoint = 0x00200000, BackupSemantics = 0x02000000;

        [StructLayout(LayoutKind.Sequential)]
        private struct Information
        {
            public uint Attributes, CreatedLow, CreatedHigh, AccessedLow, AccessedHigh, WrittenLow, WrittenHigh;
            public uint Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetFileInformationByHandle(SafeFileHandle file, out Information info);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandleW(SafeFileHandle file, StringBuilder path, uint size, uint flags);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetFileInformationByHandle(SafeFileHandle file, int infoClass, ref int info, uint size);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetFileInformationByHandle(SafeFileHandle file, int infoClass, ref byte info, uint size);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetKernelObjectSecurity(SafeFileHandle handle, int what, byte[] descriptor, int length, out int needed);

        private readonly SafeFileHandle handle;
        private readonly string path;
        private string finalPath;

        public readonly bool IsFolder, IsLink;
        public readonly int Links;
        public readonly long Length;
        public readonly DateTime CreatedUtc, WrittenUtc;

        private SafeFile(SafeFileHandle handle, string path)
        {
            this.handle = handle;
            this.path = path;
            Information i;
            if (!GetFileInformationByHandle(handle, out i))
            {
                int code = Marshal.GetLastWin32Error();
                handle.Dispose();
                throw Failure(code, path);
            }
            IsFolder = (i.Attributes & (uint)FileAttributes.Directory) != 0;
            IsLink = (i.Attributes & (uint)FileAttributes.ReparsePoint) != 0;
            Links = (int)i.Links;
            Length = ((long)i.SizeHigh << 32) | i.SizeLow;
            CreatedUtc = Time(i.CreatedHigh, i.CreatedLow);
            WrittenUtc = Time(i.WrittenHigh, i.WrittenLow);
        }

        /// <summary>Una fecha imposible cuenta como futura: quien borra por antigüedad no debe tomarla por antigua.</summary>
        private static DateTime Time(uint high, uint low)
        {
            try { return DateTime.FromFileTimeUtc(((long)high << 32) | low); }
            catch (ArgumentOutOfRangeException) { return DateTime.MaxValue; }
        }

        private static Exception Failure(int code, string path)
        {
            string text = new Win32Exception(code).Message + " (" + path + ")";
            if (code == 5) return new UnauthorizedAccessException(text);
            return new IOException(text, unchecked((int)0x80070000) | code);
        }

        /// <summary>null si no existe. Si existe pero no se puede abrir, lanza la excepción que daría .NET.</summary>
        private static SafeFile Open(string path, uint access, uint share)
        {
            SafeFileHandle h = CreateFileW(path, access, share, IntPtr.Zero, OpenExisting, OpenReparsePoint | BackupSemantics, IntPtr.Zero);
            if (!h.IsInvalid) return new SafeFile(h, path);
            int code = Marshal.GetLastWin32Error();
            h.Dispose();
            if (code == 2 || code == 3) return null;
            throw Failure(code, path);
        }

        /// <summary>Solo para mirar qué es y qué permisos tiene.</summary>
        public static SafeFile Look(string path) { return Open(path, ReadAttributes | ReadControl, ShareAll); }

        /// <summary>Para borrarlo con Delete.</summary>
        public static SafeFile ForDeleting(string path) { return Open(path, ReadAttributes | DeleteAccess, ShareAll); }

        /// <summary>Una carpeta que, mientras siga abierta aquí, nadie puede renombrar ni cambiar por otra.</summary>
        public static SafeFile Hold(string folder) { return Open(folder, ReadAttributes | ReadData, ShareRead | ShareWrite); }

        /// <summary>
        /// Un archivo abierto para leerlo que, mientras siga abierto aquí, nadie puede cambiar, borrar ni renombrar, ni tampoco
        /// las carpetas en las que está. null si no existe o no es un archivo de verdad (una carpeta o un enlace). Admite los
        /// nombres de dispositivo de Windows (\\?\GLOBALROOT\Device\...), que .NET no abre.
        /// </summary>
        public static FileStream ReadLocked(string path)
        {
            SafeFile f = Open(path, ReadAll, ShareRead);
            if (f == null) return null;
            if (!f.IsFolder && !f.IsLink) return new FileStream(f.handle, FileAccess.Read);
            f.Dispose();
            return null;
        }

        /// <summary>Dónde está de verdad, con todos los enlaces del camino resueltos. null si Windows no lo sabe decir.</summary>
        public string FinalPath { get { return finalPath ?? (finalPath = Final(handle)); } }

        /// <summary>Lo mismo, como se escribe normalmente: C:\... o \\equipo\... null si no tiene una ruta así.</summary>
        public string RealPath { get { return Plain(FinalPath); } }

        /// <summary>Dónde está de verdad un archivo ya abierto.</summary>
        public static string PathOf(SafeFileHandle file) { return Plain(Final(file)); }

        private static string Final(SafeFileHandle file)
        {
            // Algunas unidades (los discos en memoria, por ejemplo) no saben decirlo con su letra, pero sí con el nombre del dispositivo.
            return Final(file, 0) ?? Final(file, 2);
        }

        private static string Final(SafeFileHandle file, uint form)
        {
            StringBuilder sb = new StringBuilder(600);
            uint n = GetFinalPathNameByHandleW(file, sb, (uint)sb.Capacity, form);
            if (n >= sb.Capacity)
            {
                sb = new StringBuilder((int)n + 1);
                n = GetFinalPathNameByHandleW(file, sb, (uint)sb.Capacity, form);
            }
            return n > 0 && n < sb.Capacity ? sb.ToString() : null;
        }

        private static string Plain(string final)
        {
            const string local = @"\\?\", network = @"\\?\UNC\";
            if (final == null || !final.StartsWith(local, StringComparison.Ordinal)) return null;
            return final.StartsWith(network, StringComparison.OrdinalIgnoreCase) ? @"\\" + final.Substring(network.Length) : final.Substring(local.Length);
        }

        /// <summary>Está de verdad dentro de esa carpeta, y no en otro sitio al que lleve un enlace del camino.</summary>
        public bool IsInside(SafeFile folder)
        {
            string outer = folder.FinalPath, mine = FinalPath;
            return outer != null && mine != null && mine.Length > outer.Length + 1 && mine[outer.Length] == '\\' &&
                   mine.StartsWith(outer, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Dueño y permisos.</summary>
        public RawSecurityDescriptor Permissions()
        {
            const int ownerAndAccess = 0x1 | 0x4;
            int needed;
            GetKernelObjectSecurity(handle, ownerAndAccess, null, 0, out needed);
            byte[] raw = new byte[Math.Max(needed, 1)];
            if (!GetKernelObjectSecurity(handle, ownerAndAccess, raw, raw.Length, out needed)) throw Failure(Marshal.GetLastWin32Error(), path);
            return new RawSecurityDescriptor(raw, 0);
        }

        /// <summary>
        /// Lo marca para borrar; desaparece al cerrarlo. Una carpeta solo se borra si está vacía. No cambia ningún atributo antes:
        /// el mismo archivo puede tener otro nombre en otra carpeta, y ese no es asunto de quien borra este.
        /// </summary>
        public bool Delete()
        {
            int flags = 0x1 | 0x10;      // borrar, aunque sea de solo lectura (Windows 10 1809 o posterior)
            if (SetFileInformationByHandle(handle, 21 /* FileDispositionInfoEx */, ref flags, 4)) return true;
            byte yes = 1;
            return SetFileInformationByHandle(handle, 4 /* FileDispositionInfo */, ref yes, 1);
        }

        /// <summary>
        /// Contenido de un archivo de una carpeta donde escribe cualquiera, o null si no existe. Solo lee archivos normales que estén
        /// de verdad en esa carpeta: a través de un enlace, TweakLedger leería con sus permisos lo que quien lo puso no puede leer.
        /// Con cualquier otra cosa lanza InvalidDataException; con un error de lectura, la excepción de siempre.
        /// </summary>
        public static byte[] Read(string folder, string relative, long maxBytes)
        {
            using (SafeFile dir = Look(folder))
            {
                if (dir == null) return null;
                if (!dir.IsFolder || dir.IsLink) throw new InvalidDataException(folder + " no es una carpeta normal");
                string name = Path.Combine(folder, relative);
                using (SafeFile f = Open(name, ReadAttributes | ReadData, ShareAll))
                {
                    if (f == null) return null;
                    if (f.IsFolder || f.IsLink || f.Links != 1) throw new InvalidDataException(name + " no es un archivo normal");
                    if (!f.IsInside(dir) || !string.Equals(f.FinalPath.Substring(dir.FinalPath.Length + 1), relative, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException(name + " lleva a otro sitio");
                    if (f.Length > maxBytes) throw new InvalidDataException(name + " es demasiado grande");
                    byte[] all = new byte[f.Length];
                    using (FileStream s = new FileStream(f.handle, FileAccess.Read))
                    {
                        int done = 0;
                        while (done < all.Length)
                        {
                            int n = s.Read(all, done, all.Length - done);
                            if (n <= 0) break;      // lo acortaron mientras se leía: queda lo leído
                            done += n;
                        }
                        if (done < all.Length) Array.Resize(ref all, done);
                    }
                    return all;
                }
            }
        }

        public void Dispose() { handle.Dispose(); }
    }
}
