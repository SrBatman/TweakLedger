using System;
using System.Globalization;
using Microsoft.Win32;

namespace TweakLedger.Core
{
    /// <summary>Acceso al registro siempre en vista de 64 bits.</summary>
    public static class Reg
    {
        public static RegistryKey OpenRoot(string hive)
        {
            switch (hive)
            {
                case "HKLM": return RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                case "HKCU": return RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
                default: throw new ArgumentException("Hive no soportado: " + hive);
            }
        }

        public static bool KeyExists(string hive, string path)
        {
            try
            {
                using (RegistryKey root = OpenRoot(hive))
                using (RegistryKey k = root.OpenSubKey(path, false))
                {
                    return k != null;
                }
            }
            catch { return false; }
        }

        /// <summary>true = existe, false = seguro que NO existe, null = no se pudo comprobar (permisos).</summary>
        public static bool? KeyState(string hive, string path)
        {
            try
            {
                using (RegistryKey root = OpenRoot(hive))
                using (RegistryKey k = root.OpenSubKey(path, false))
                {
                    return k != null;
                }
            }
            catch { return null; }
        }

        public static string[] SubKeys(string hive, string path)
        {
            try
            {
                using (RegistryKey root = OpenRoot(hive))
                using (RegistryKey k = root.OpenSubKey(path, false))
                {
                    return k == null ? new string[0] : k.GetSubKeyNames();
                }
            }
            catch { return new string[0]; }
        }

        public static string[] ValueNames(string hive, string path)
        {
            try
            {
                using (RegistryKey root = OpenRoot(hive))
                using (RegistryKey k = root.OpenSubKey(path, false))
                {
                    return k == null ? new string[0] : k.GetValueNames();
                }
            }
            catch { return new string[0]; }
        }

        /// <summary>Lee un valor y su tipo. Devuelve null si no existe.</summary>
        public static object Get(string hive, string path, string name, out RegistryValueKind kind)
        {
            kind = RegistryValueKind.Unknown;
            try
            {
                using (RegistryKey root = OpenRoot(hive))
                using (RegistryKey k = root.OpenSubKey(path, false))
                {
                    if (k == null) return null;
                    object v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (v == null) return null;
                    kind = k.GetValueKind(name);
                    return v;
                }
            }
            catch { return null; }
        }

        public static object Get(string hive, string path, string name)
        {
            RegistryValueKind k;
            return Get(hive, path, name, out k);
        }

        /// <summary>Lee un DWORD (o un texto numerico) como uint.</summary>
        public static uint? GetDword(string hive, string path, string name)
        {
            object v = Get(hive, path, name);
            if (v == null) return null;
            if (v is int) return unchecked((uint)(int)v);
            if (v is long) return unchecked((uint)(long)v);
            string s = v as string;
            if (s != null)
            {
                uint u;
                s = s.Trim();
                if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                {
                    if (uint.TryParse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out u)) return u;
                }
                else if (uint.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out u)) return u;
            }
            return null;
        }

        public static string GetString(string hive, string path, string name)
        {
            object v = Get(hive, path, name);
            if (v == null) return null;
            if (v is string[]) return string.Join(";", (string[])v);
            if (v is byte[]) return BitConverter.ToString((byte[])v);
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        public static void Set(string hive, string path, string name, object value, RegistryValueKind kind)
        {
            using (RegistryKey root = OpenRoot(hive))
            using (RegistryKey k = root.CreateSubKey(path, RegistryKeyPermissionCheck.ReadWriteSubTree))
            {
                if (k == null) throw new InvalidOperationException("No se pudo abrir/crear " + hive + "\\" + path);
                k.SetValue(name, value, kind);
            }
        }

        public static void SetDword(string hive, string path, string name, uint value)
        {
            Set(hive, path, name, unchecked((int)value), RegistryValueKind.DWord);
        }

        public static void DeleteValue(string hive, string path, string name)
        {
            using (RegistryKey root = OpenRoot(hive))
            using (RegistryKey k = root.OpenSubKey(path, true))
            {
                if (k != null) k.DeleteValue(name, false);
            }
        }

        /// <summary>Convierte un valor del registro a texto para el respaldo.</summary>
        public static string Serialize(object v, RegistryValueKind kind)
        {
            if (v == null) return null;
            switch (kind)
            {
                case RegistryValueKind.DWord:
                    if (v is int) return unchecked((uint)(int)v).ToString(CultureInfo.InvariantCulture);
                    return Convert.ToString(v, CultureInfo.InvariantCulture);
                case RegistryValueKind.QWord:
                    if (v is long) return unchecked((ulong)(long)v).ToString(CultureInfo.InvariantCulture);
                    return Convert.ToString(v, CultureInfo.InvariantCulture);
                case RegistryValueKind.Binary:
                    return Convert.ToBase64String((byte[])v);
                case RegistryValueKind.MultiString:
                    return string.Join("\u0001", (string[])v);
                default:
                    return Convert.ToString(v, CultureInfo.InvariantCulture);
            }
        }

        /// <summary>Operacion inversa de Serialize.</summary>
        public static object Deserialize(string s, RegistryValueKind kind)
        {
            switch (kind)
            {
                case RegistryValueKind.DWord:
                    return unchecked((int)uint.Parse(s, CultureInfo.InvariantCulture));
                case RegistryValueKind.QWord:
                    return unchecked((long)ulong.Parse(s, CultureInfo.InvariantCulture));
                case RegistryValueKind.Binary:
                    return Convert.FromBase64String(s ?? "");
                case RegistryValueKind.MultiString:
                    return string.IsNullOrEmpty(s) ? new string[0] : s.Split('\u0001');
                default:
                    return s ?? "";
            }
        }

        /// <summary>Compara el valor actual con el deseado (DWORD numerico o texto sin mayusculas).</summary>
        public static bool Matches(string hive, string path, string name, object desired, RegistryValueKind kind)
        {
            if (desired == null) return Get(hive, path, name) == null;
            if (kind == RegistryValueKind.DWord)
            {
                uint? cur = GetDword(hive, path, name);
                uint want = desired is int ? unchecked((uint)(int)desired) : Convert.ToUInt32(desired, CultureInfo.InvariantCulture);
                return cur.HasValue && cur.Value == want;
            }
            if (kind == RegistryValueKind.Binary)
            {
                byte[] cur = Get(hive, path, name) as byte[];
                byte[] want = desired as byte[];
                if (cur == null || want == null || cur.Length != want.Length) return false;
                for (int i = 0; i < cur.Length; i++) if (cur[i] != want[i]) return false;
                return true;
            }
            string s = GetString(hive, path, name);
            return s != null && string.Equals(s, Convert.ToString(desired, CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);
        }
    }
}
