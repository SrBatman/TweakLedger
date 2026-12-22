using System;
using System.IO;
using System.Reflection;

namespace TweakLedger.Core
{
    /// <summary>
    /// La copia de TweakLedger que Windows abre al iniciar sesión. Se abre como administrador y sin preguntar, así que no puede ser el
    /// archivo que descargó el usuario: quien lo cambiara por otro tendría permisos de administrador en el siguiente inicio de sesión.
    /// Está en Archivos de programa, junto a la carpeta de datos y en una propia en la que solo escribe un administrador (ver
    /// ProtectedFolder).
    /// </summary>
    internal sealed class InstalledCopy
    {
        public static readonly InstalledCopy Real = new InstalledCopy(Path.Combine(AppInfo.ProgramDir, "Inicio"), ProtectedFolder.ForAdmins);

        public readonly string Folder, Exe;
        private readonly ProtectedFolder rules;

        /// <summary>La autoprueba usa otra carpeta y otras reglas.</summary>
        internal InstalledCopy(string folder, ProtectedFolder rules)
        {
            Folder = folder;
            Exe = Path.Combine(folder, AppInfo.Name + ".exe");
            this.rules = rules;
        }

        /// <summary>Este programa se abrió desde la copia.</summary>
        public bool Running
        {
            get
            {
                if (!File.Exists(Exe)) return false;
                using (SafeFile f = SafeFile.Look(Exe)) return f != null && string.Equals(OwnExe.Location, f.RealPath, StringComparison.OrdinalIgnoreCase);
            }
        }

        /// <summary>Está, y solo un administrador ha podido escribir en ella.</summary>
        public bool Trusted { get { return File.Exists(Exe) && WhyNot() == null; } }

        private string WhyNot() { return rules.WhyNotParent(Folder) ?? rules.WhyNot(Folder); }

        /// <summary>
        /// Hay que cambiarla por este programa: falta, está dañada, o es de una versión anterior o de otra compilación de esta.
        /// Una más nueva se queda: abrir una versión antigua no debe hacer retroceder la que arranca con Windows.
        /// </summary>
        public bool Outdated
        {
            get
            {
                if (!File.Exists(Exe)) return true;
                if (Running) return false;
                Version theirs, mine = Assembly.GetExecutingAssembly().GetName().Version;
                try { theirs = AssemblyName.GetAssemblyName(Exe).Version; }
                catch (BadImageFormatException) { return true; }
                return theirs == mine ? !OwnExe.SameAs(Exe) : theirs < mine;
            }
        }

        /// <summary>La pone, o la cambia por este programa si hace falta. Devuelve false si ya estaba bien.</summary>
        public bool Update()
        {
            rules.Create(Folder);
            string why = WhyNot();
            if (why != null) throw new IOException(Lang.F("ya hay una carpeta {0} y no es segura ({1}). Cámbiale el nombre y vuelve a intentarlo", Folder, why));
            if (!Outdated) return false;
            string fresh = Exe + ".nuevo";
            OwnExe.CopyTo(fresh);
            if (File.Exists(Exe)) File.Replace(fresh, Exe, null, true);
            else File.Move(fresh, Exe);
            return true;
        }

        /// <summary>La borra, y su carpeta si queda vacía. Si es el programa que está abierto se queda, y devuelve false.</summary>
        public bool Remove()
        {
            if (Running) return false;
            if (!Directory.Exists(Folder)) return true;
            File.Delete(Exe + ".nuevo");
            File.Delete(Exe);
            if (Directory.GetFileSystemEntries(Folder).Length == 0) Directory.Delete(Folder);
            return true;
        }
    }
}
