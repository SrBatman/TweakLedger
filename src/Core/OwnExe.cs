using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace TweakLedger.Core
{
    /// <summary>
    /// El archivo del propio programa. TweakLedger lo vuelve a usar como administrador (al hablar con el driver de AMD y al guardar la
    /// copia que se abre con Windows), y suele estar en una carpeta donde escribe cualquier programa, como Descargas. Por eso lo
    /// mantiene abierto mientras corre: así nadie puede cambiarlo por otro ni renombrarlo, ni a él ni a sus carpetas.
    ///
    /// Entre que el usuario lo abre y ese momento sí pudieron: un programa en marcha se deja renombrar, y en su ruta de siempre
    /// habría entonces otro archivo. Por eso no se busca por esa ruta, sino por el nombre que tiene ahora el archivo cargado en
    /// memoria, y lo que se abre solo vale si Windows confirma que es ese mismo archivo. Si no, no se sujeta nada y lo que
    /// dependa de ello falla: es preferible a volver a abrir, como administrador, un programa que no se sabe cuál es.
    /// </summary>
    internal static class OwnExe
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetDefaultDllDirectories(uint flags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandleW(string name);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", EntryPoint = "K32GetMappedFileNameW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetMappedFileName(IntPtr process, IntPtr address, StringBuilder name, uint size);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileMappingW(SafeFileHandle file, IntPtr security, uint protection, uint sizeHigh, uint sizeLow, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr MapViewOfFile(IntPtr mapping, uint access, uint offsetHigh, uint offsetLow, UIntPtr bytes);

        [DllImport("kernel32.dll")]
        private static extern bool UnmapViewOfFile(IntPtr view);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetEnvironmentStringsW();

        [DllImport("kernel32.dll")]
        private static extern bool FreeEnvironmentStringsW(IntPtr block);

        /// <summary>La lista entera: cada variable acabada en un carácter nulo, y otro más al final.</summary>
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SetEnvironmentStringsW(char[] block);

        /// <summary>0 si las dos direcciones de memoria corresponden al mismo archivo; la primera tiene que ser la de un programa cargado.</summary>
        [DllImport("ntdll.dll")]
        private static extern int NtAreMappedFilesTheSame(IntPtr image, IntPtr file);

        private static readonly object Sync = new object();
        private static FileStream held;
        private static string real;

        /// <summary>Lo primero que hace el programa al arrancar.</summary>
        public static void Protect()
        {
            FixVariables();
            // Las librerías, solo de la carpeta de Windows: una que dejaran junto al programa correría como administrador.
            try { SetDefaultDllDirectories(0x800); }
            catch (EntryPointNotFoundException) { }      // un Windows más antiguo de los que admite TweakLedger, que se lo dirá después
            try
            {
                string name = ImageName();
                held = name == null ? null : Hold(@"\\?\GLOBALROOT" + name);
                if (held != null) real = SafeFile.PathOf(held.SafeFileHandle);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (EntryPointNotFoundException) { }
        }

        /// <summary>Nombre que tiene ahora, para Windows (\Device\...), el archivo del que se cargó el programa. Sigue a un cambio de nombre.</summary>
        private static string ImageName()
        {
            StringBuilder sb = new StringBuilder(2048);
            uint n = GetMappedFileName(GetCurrentProcess(), GetModuleHandleW(null), sb, (uint)sb.Capacity);
            return n > 0 && n < sb.Capacity - 1 ? sb.ToString() : null;
        }

        /// <summary>
        /// Abre ese archivo de modo que nadie pueda cambiarlo ni renombrarlo, y lo devuelve solo si es el mismo del que Windows
        /// cargó este programa: el mismo archivo, no uno con el mismo nombre ni con el mismo contenido. null si no lo es.
        /// </summary>
        internal static FileStream Hold(string path)
        {
            FileStream file = SafeFile.ReadLocked(path);
            if (file == null) return null;
            bool same = false;
            try { same = IsThisProgram(file.SafeFileHandle); }
            finally { if (!same) file.Dispose(); }
            return same ? file : null;
        }

        private static bool IsThisProgram(SafeFileHandle file)
        {
            IntPtr map = CreateFileMappingW(file, IntPtr.Zero, 0x02 /* solo lectura */, 0, 0, null);
            if (map == IntPtr.Zero) return false;
            try
            {
                IntPtr view = MapViewOfFile(map, 0x4 /* para leer */, 0, 0, UIntPtr.Zero);
                if (view == IntPtr.Zero) return false;
                try { return NtAreMappedFilesTheSame(GetModuleHandleW(null), view) == 0; }
                finally { UnmapViewOfFile(view); }
            }
            finally { CloseHandle(map); }
        }

        /// <summary>
        /// Windows busca ProgramData con la variable SystemDrive, y una del usuario con ese nombre taparía la de verdad: los datos
        /// de las versiones anteriores, y lo que se limpia ahí, se buscarían donde ella dijera. SystemDirectory no sale de ninguna variable.
        ///
        /// Quien abre el programa puede además pasarle la misma variable dos veces (lo hacen algunas consolas, con otras
        /// mayúsculas). Windows usa entonces la primera y .NET la última, y al preparar el entorno de cualquier programa .NET falla.
        /// Por eso no se corrigen una a una, que con repetidas sería acertar con cuál cambia o quita Windows: se escribe la lista
        /// entera de una vez, con una sola de cada nombre y esas tres con su valor de verdad.
        /// </summary>
        internal static void FixVariables()
        {
            string windows = Path.GetDirectoryName(Environment.SystemDirectory);
            List<string> all = Variables();
            if (all != null && SetVariables(Clean(all, windows))) return;
            // Windows no dio la lista o no dejó cambiarla: al menos esas tres, en la que él usa.
            Environment.SetEnvironmentVariable("SystemDrive", windows.Substring(0, 2));
            Environment.SetEnvironmentVariable("SystemRoot", windows);
            Environment.SetEnvironmentVariable("windir", windows);
        }

        /// <summary>
        /// Esa lista sin repeticiones: de cada nombre queda la primera, que es la que Windows ya estaba usando, y las tres que
        /// dicen dónde está Windows quedan con ese valor, las pasaran como las pasaran. En el orden en que Windows las guarda: por
        /// nombre y sin distinguir mayúsculas.
        /// </summary>
        internal static List<string> Clean(IEnumerable<string> variables, string windows)
        {
            List<string> clean = new List<string>();
            HashSet<string> seen = new HashSet<string>(new[] { "SystemDrive", "SystemRoot", "windir" }, StringComparer.OrdinalIgnoreCase);
            foreach (string variable in variables)
            {
                string name = NameOf(variable);
                if (name != null && seen.Add(name)) clean.Add(variable);
            }
            clean.Add("SystemDrive=" + windows.Substring(0, 2));
            clean.Add("SystemRoot=" + windows);
            clean.Add("windir=" + windows);
            clean.Sort((a, b) => string.Compare(NameOf(a), NameOf(b), StringComparison.OrdinalIgnoreCase));
            return clean;
        }

        /// <summary>
        /// El nombre de una variable de esa lista (nombre=valor); null si eso no es una variable. Las que usa Windows para recordar
        /// la carpeta actual de cada disco empiezan por un signo igual, que es parte de su nombre.
        /// </summary>
        internal static string NameOf(string variable)
        {
            int equals = variable.Length < 2 ? -1 : variable.IndexOf('=', 1);
            return equals < 0 ? null : variable.Substring(0, equals);
        }

        /// <summary>Las variables de entorno de este programa tal como las tiene Windows (nombre=valor), repetidas incluidas. null si no las da.</summary>
        internal static List<string> Variables()
        {
            IntPtr block = GetEnvironmentStringsW();
            if (block == IntPtr.Zero) return null;
            try
            {
                List<string> all = new List<string>();
                for (IntPtr at = block; ; )
                {
                    string variable = Marshal.PtrToStringUni(at);
                    if (variable.Length == 0) return all;
                    all.Add(variable);
                    at = IntPtr.Add(at, (variable.Length + 1) * 2);
                }
            }
            finally { FreeEnvironmentStringsW(block); }
        }

        /// <summary>Cambia de una vez todas las variables de entorno de este programa por esa lista. false si Windows no lo hace.</summary>
        internal static bool SetVariables(List<string> variables)
        {
            StringBuilder block = new StringBuilder();
            foreach (string variable in variables) block.Append(variable).Append('\0');
            block.Append('\0');
            try { return SetEnvironmentStringsW(block.ToString().ToCharArray()); }
            catch (EntryPointNotFoundException) { return false; }       // un Windows que no la tiene
        }

        /// <summary>Dónde está, para mostrarlo o compararlo. Para volver a abrirlo, ToRun.</summary>
        public static string Location { get { return real ?? Assembly.GetExecutingAssembly().Location; } }

        /// <summary>
        /// La ruta para volver a abrirlo, con los enlaces del camino ya resueltos. Solo la hay si se pudo sujetar al arrancar: sin
        /// eso, en la ruta de siempre puede haber ya otro programa, y abrirlo sería darle los permisos de administrador.
        /// </summary>
        public static string ToRun
        {
            get
            {
                if (held == null || real == null) throw new IOException("no se pudo comprobar el archivo del programa; ciérralo y vuelve a abrirlo");
                return real;
            }
        }

        private static T Read<T>(Func<Stream, T> work)
        {
            if (held == null) throw new IOException("no se pudo leer el archivo del programa; ciérralo y vuelve a abrirlo");
            lock (Sync)
            {
                held.Position = 0;
                return work(held);
            }
        }

        /// <summary>Guarda en esa ruta una copia del programa que está corriendo.</summary>
        public static void CopyTo(string path)
        {
            Read<object>(own =>
            {
                using (FileStream copy = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None)) own.CopyTo(copy);
                return null;
            });
        }

        /// <summary>Ese archivo es exactamente este programa.</summary>
        public static bool SameAs(string path)
        {
            return Read(own =>
            {
                byte[] other = File.ReadAllBytes(path), mine = new byte[own.Length];
                if (other.Length != mine.Length) return false;
                int done = 0, n;
                while (done < mine.Length && (n = own.Read(mine, done, mine.Length - done)) > 0) done += n;
                for (int i = 0; i < mine.Length; i++) if (mine[i] != other[i]) return false;
                return done == mine.Length;
            });
        }
    }
}
