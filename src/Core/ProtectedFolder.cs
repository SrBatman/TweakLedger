using System;
using System.Globalization;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace TweakLedger.Core
{
    /// <summary>
    /// Carpetas en las que solo escriben los administradores y el propio Windows; los demás pueden leerlas. Lo que TweakLedger
    /// guarda en ellas lo usa después con permisos de administrador: el diario dice qué devolver al registro, y la copia del
    /// programa se abre sola al iniciar sesión.
    ///
    /// Están en Archivos de programa, donde una cuenta normal no puede crear ni mover nada. En ProgramData no valdría: allí
    /// cualquiera puede colocar una carpeta que preparó en otro sitio, con el dueño y los permisos que aquí se dan por buenos. Aun
    /// así se comprueba que la que está es de fiar, y la de encima, por si alguien les cambió los permisos. La que no lo es se
    /// aparta entera. Arreglarle los permisos no serviría: quien pudo escribir puede tener algo abierto dentro, y lo que ya
    /// contiene lo escribió él.
    /// </summary>
    internal sealed class ProtectedFolder
    {
        private static readonly SecurityIdentifier Administrators = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        private static readonly SecurityIdentifier LocalSystem = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        private static readonly SecurityIdentifier TrustedInstaller = new SecurityIdentifier("S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464");
        private static readonly SecurityIdentifier CreatorOwner = new SecurityIdentifier(WellKnownSidType.CreatorOwnerSid, null);
        private static readonly SecurityIdentifier OwnerRights = new SecurityIdentifier("S-1-3-4");

        /// <summary>
        /// Crear, cambiar o borrar, y cambiar los atributos, los permisos o el dueño. Los atributos cuentan: con ellos basta para
        /// convertir una carpeta vacía en un enlace a otro sitio.
        /// </summary>
        private const int Write = 0x2 | 0x4 | 0x10 | 0x40 | 0x100 | 0x10000 | 0x40000 | 0x80000 | 0x10000000 | 0x40000000;

        /// <summary>Lo que sigue al nombre de una carpeta apartada, antes de la fecha.</summary>
        public const string AsideMark = "-anterior-";

        /// <summary>Las reglas de verdad: la carpeta es de los administradores, así que solo pudo crearla un programa con sus permisos.</summary>
        public static readonly ProtectedFolder ForAdmins = new ProtectedFolder(Administrators);

        private readonly SecurityIdentifier owner;

        /// <summary>La autoprueba puede correr sin permisos de administrador, y entonces la dueña es la cuenta que la abrió.</summary>
        internal ProtectedFolder(SecurityIdentifier owner) { this.owner = owner; }

        private bool Trusted(SecurityIdentifier who)
        {
            return who == owner || who == Administrators || who == LocalSystem || who == TrustedInstaller;
        }

        /// <summary>
        /// La crea con sus permisos puestos desde el primer momento. Si ya existe no la toca; lo que vale es preguntar después WhyNot.
        /// El permiso de "derechos de propietario" deja sin efecto los que Windows da al dueño de un archivo por serlo: así da igual
        /// con qué dueño se creen los de dentro, que según la configuración del equipo son del grupo o de la cuenta.
        /// </summary>
        public void Create(string path)
        {
            DirectorySecurity s = new DirectorySecurity();
            s.SetSecurityDescriptorSddlForm(string.Format(CultureInfo.InvariantCulture,
                "O:{0}G:{0}D:P(A;OICI;FA;;;SY)(A;OICI;FA;;;{0})(A;OICI;0x1200a9;;;BU)(A;OICI;0x1200a9;;;{1})", owner.Value, OwnerRights.Value));
            Directory.CreateDirectory(path, s);
        }

        /// <summary>
        /// null si es una carpeta de verdad y solo han podido escribir en ella, en lo que contiene y en esas subcarpetas quienes
        /// deben. Si no, el motivo.
        /// </summary>
        public string WhyNot(string path, params string[] subfolders)
        {
            string why = Check(path, true) ?? CheckInside(path);
            foreach (string sub in subfolders)
            {
                string dir = Path.Combine(path, sub);
                if (why == null && Directory.Exists(dir)) why = CheckInside(dir);
            }
            return why;
        }

        /// <summary>
        /// Lo mismo de la carpeta en la que está esa, sin mirar qué más contiene: quien pudiera escribir en ella no necesitaría
        /// permiso en la nuestra, porque le cambiaría el nombre y pondría otra en su sitio.
        /// </summary>
        public string WhyNotParent(string path) { return Check(Path.GetDirectoryName(path), true); }

        private string CheckInside(string dir)
        {
            string[] entries;
            try { entries = Directory.GetFileSystemEntries(dir); }
            catch (UnauthorizedAccessException) { return Lang.F("no se puede ver lo que hay en {0}", dir); }
            foreach (string entry in entries)
            {
                string why = Check(entry, false);
                if (why != null) return why;
            }
            return null;
        }

        private string Check(string path, bool root)
        {
            SafeFile f;
            try { f = SafeFile.Look(path); }
            catch (UnauthorizedAccessException) { return Lang.F("no se pueden ver los permisos de {0}", path); }
            if (f == null) return root ? Lang.F("no existe {0}", path) : null;     // algo de dentro que se acaba de borrar
            using (f)
            {
                if (f.IsLink) return Lang.F("{0} es un enlace a otro sitio", path);
                if (root && !f.IsFolder) return Lang.F("{0} no es una carpeta", path);
                RawSecurityDescriptor d = f.Permissions();
                bool ownerLimited;
                string writer = Writer(d, out ownerLimited);
                if (writer != null) return Lang.F("{0} puede escribir en {1}", writer, path);
                // En la carpeta el dueño dice quién la creó, y tiene que ser un administrador. Lo de dentro solo pudo crearlo alguien
                // con permiso en ella: ahí basta con que su dueño no pueda cambiarlo por serlo.
                if (d.Owner != null && (Trusted(d.Owner) || (!root && ownerLimited))) return null;
                return Lang.F("{0} es de {1}", path, d.Owner == null ? "nadie" : Name(d.Owner));
            }
        }

        /// <summary>Alguien ajeno que puede escribir según esos permisos, aunque sea solo en lo que se cree dentro; null si no hay nadie.</summary>
        private string Writer(RawSecurityDescriptor d, out bool ownerLimited)
        {
            ownerLimited = false;
            if (d.DiscretionaryAcl == null) return "cualquiera";
            foreach (GenericAce g in d.DiscretionaryAcl)
            {
                QualifiedAce a = g as QualifiedAce;
                if (a == null) return "alguien (hay un permiso que TweakLedger no conoce)";
                if (a.AceQualifier != AceQualifier.AccessAllowed) continue;     // una prohibición no da nada a nadie
                if (a.SecurityIdentifier == CreatorOwner) continue;             // será quien lo cree, que ya necesita permiso para eso
                bool writes = (a.AccessMask & Write) != 0;
                if (a.SecurityIdentifier == OwnerRights)
                {
                    if (!writes && (a.AceFlags & AceFlags.InheritOnly) == 0) ownerLimited = true;
                    continue;
                }
                if (writes && !Trusted(a.SecurityIdentifier)) return Name(a.SecurityIdentifier);
            }
            return null;
        }

        private static string Name(SecurityIdentifier who)
        {
            try { return who.Translate(typeof(NTAccount)).Value; }
            catch (SystemException) { return who.Value; }       // una cuenta borrada, o de un dominio que no contesta
        }

        /// <summary>
        /// Cambia el nombre de lo que haya en esa ruta, sea una carpeta, un archivo o un enlace. No borra, no entra y no sigue
        /// enlaces. Devuelve la ruta nueva.
        /// </summary>
        public static string SetAside(string path)
        {
            string name = path + AsideMark + DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture), free = name;
            for (int i = 2; File.Exists(free) || Directory.Exists(free); i++) free = name + "-" + i.ToString(CultureInfo.InvariantCulture);
            Directory.Move(path, free);
            return free;
        }
    }
}
