using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TweakLedger.Core;

namespace TweakLedger.Tweaks
{
    /// <summary>Formato del archivo de ajustes de un juego.</summary>
    public enum ConfigFormat
    {
        /// <summary>[Sección] y Clave=Valor (Unreal, Overwatch, Rainbow Six).</summary>
        Ini,
        /// <summary>"clave" "valor" entre llaves (Valve: Counter-Strike 2, Apex Legends).</summary>
        KeyValues,
        /// <summary>clave "valor", una orden por línea (Rust).</summary>
        Convars
    }

    /// <summary>
    /// Archivo de ajustes de un juego que se edita valor a valor. Solo cambia el texto del valor de una clave que YA existe:
    /// no añade claves, no reordena y conserva tal cual todo lo demás (codificación, saltos de línea, comentarios, espacios).
    /// Así, si una versión nueva del juego renombra una clave, TweakLedger no la encuentra y no escribe nada que el juego no espere.
    /// </summary>
    public sealed class ConfigDoc
    {
        private sealed class Line
        {
            public string Body, Eol;
        }

        public readonly ConfigFormat Format;
        private readonly Encoding encoding;
        private readonly byte[] preamble;
        private readonly List<Line> lines = new List<Line>();

        /// <summary>Hay cambios sin guardar.</summary>
        public bool Dirty { get; private set; }

        private ConfigDoc(ConfigFormat format, Encoding encoding, byte[] preamble)
        {
            Format = format;
            this.encoding = encoding;
            this.preamble = preamble;
        }

        public static ConfigDoc Load(string path, ConfigFormat format)
        {
            return Parse(UserRights.Read(path), format);
        }

        public static ConfigDoc Parse(byte[] bytes, ConfigFormat format)
        {
            Encoding enc;
            int skip = 0;
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) { enc = new UnicodeEncoding(false, false); skip = 2; }
            else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF) { enc = new UnicodeEncoding(true, false); skip = 2; }
            else if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) { enc = new UTF8Encoding(false); skip = 3; }
            else if (bytes.Length >= 4 && bytes[0] != 0 && bytes[1] == 0 && bytes[2] != 0 && bytes[3] == 0) enc = new UnicodeEncoding(false, false);   // UTF-16 sin marca
            else enc = Encoding.GetEncoding(28591);   // sin marca: Latin-1 devuelve cada byte tal como estaba
            byte[] pre = new byte[skip];
            Buffer.BlockCopy(bytes, 0, pre, 0, skip);
            ConfigDoc d = new ConfigDoc(format, enc, pre);

            string text = enc.GetString(bytes, skip, bytes.Length - skip);
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != '\n') continue;
                int end = i;
                string eol = "\n";
                if (end > start && text[end - 1] == '\r') { end--; eol = "\r\n"; }
                d.Add(text.Substring(start, end - start), eol);
                start = i + 1;
            }
            if (start < text.Length) d.Add(text.Substring(start), "");
            return d;
        }

        private void Add(string body, string eol)
        {
            Line l = new Line();
            l.Body = body;
            l.Eol = eol;
            lines.Add(l);
        }

        public byte[] ToBytes()
        {
            StringBuilder sb = new StringBuilder();
            foreach (Line l in lines) sb.Append(l.Body).Append(l.Eol);
            byte[] body = encoding.GetBytes(sb.ToString());
            byte[] all = new byte[preamble.Length + body.Length];
            Buffer.BlockCopy(preamble, 0, all, 0, preamble.Length);
            Buffer.BlockCopy(body, 0, all, preamble.Length, body.Length);
            return all;
        }

        /// <summary>Motivo por el que el archivo no se puede guardar (está marcado como solo lectura), o null si se puede.</summary>
        public static string WhyNotWritable(string path)
        {
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReadOnly) == 0) return null;
                return Path.GetFileName(path) + " está marcado como solo lectura: quita esa marca en las propiedades del archivo y vuelve a intentarlo.";
            }
            catch (Exception ex) { return "no se pudo abrir " + Path.GetFileName(path) + ": " + ex.Message; }
        }

        /// <summary>Guarda el archivo. Si está marcado como solo lectura no lo toca y lo dice.</summary>
        public void Save(string path)
        {
            string locked = WhyNotWritable(path);
            if (locked != null) throw new InvalidOperationException(locked);
            string tmp = path + ".tweakledger-tmp";
            UserRights.Run(() =>
            {
                File.WriteAllBytes(tmp, ToBytes());
                try { File.Copy(tmp, path, true); }
                finally { try { File.Delete(tmp); } catch { } }
            });
            Dirty = false;
        }

        // ------------------------------------------------------------------ comparar valores

        /// <summary>Dos valores son el mismo si coinciden como texto (sin distinguir mayúsculas) o como número ("0" y "0.000000").</summary>
        public static bool Same(string a, string b)
        {
            if (a == null || b == null) return false;
            a = a.Trim();
            b = b.Trim();
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
            double x, y;
            return double.TryParse(a, NumberStyles.Float, CultureInfo.InvariantCulture, out x) &&
                   double.TryParse(b, NumberStyles.Float, CultureInfo.InvariantCulture, out y) && Math.Abs(x - y) < 0.000001;
        }

        // ------------------------------------------------------------------ localizar

        private static bool IsBlank(char c) { return c == ' ' || c == '\t'; }

        /// <summary>Nombre de la sección si la línea es una cabecera [Sección]; si no, null.</summary>
        private static string SectionOf(string body)
        {
            string t = body.Trim();
            return (t.Length >= 2 && t[0] == '[' && t[t.Length - 1] == ']') ? t.Substring(1, t.Length - 2).Trim() : null;
        }

        /// <summary>La sección pedida casa con la actual. Un patrón terminado en * casa por el principio ("Render.*" con "Render.13").</summary>
        private static bool SectionMatches(string wanted, string current)
        {
            if (string.IsNullOrEmpty(wanted)) return true;
            if (current == null) return false;
            if (wanted.EndsWith("*", StringComparison.Ordinal))
                return current.StartsWith(wanted.Substring(0, wanted.Length - 1), StringComparison.OrdinalIgnoreCase);
            return string.Equals(wanted, current, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Si la línea define esa clave, devuelve dónde está su valor dentro de la línea.</summary>
        private bool Locate(string body, string key, out int valueStart, out int valueLength)
        {
            valueStart = 0;
            valueLength = 0;
            int i = 0;
            while (i < body.Length && char.IsWhiteSpace(body[i])) i++;
            if (i >= body.Length) return false;

            if (Format == ConfigFormat.KeyValues)
            {
                if (body[i] != '"') return false;
                int q2 = body.IndexOf('"', i + 1);
                if (q2 < 0 || !string.Equals(body.Substring(i + 1, q2 - i - 1), key, StringComparison.OrdinalIgnoreCase)) return false;
                int q3 = q2 + 1;
                while (q3 < body.Length && char.IsWhiteSpace(body[q3])) q3++;
                if (q3 >= body.Length || body[q3] != '"') return false;
                int q4 = body.IndexOf('"', q3 + 1);
                if (q4 < 0) return false;
                valueStart = q3 + 1;
                valueLength = q4 - q3 - 1;
                return true;
            }

            if (Format == ConfigFormat.Convars)
            {
                int e = i;
                while (e < body.Length && !char.IsWhiteSpace(body[e])) e++;
                if (!string.Equals(body.Substring(i, e - i), key, StringComparison.OrdinalIgnoreCase)) return false;
                int a = e;
                while (a < body.Length && IsBlank(body[a])) a++;
                if (a >= body.Length) return false;
                if (body[a] == '"')
                {
                    int q = body.LastIndexOf('"');
                    if (q <= a) return false;
                    valueStart = a + 1;
                    valueLength = q - a - 1;
                    return true;
                }
                int b = body.Length;
                while (b > a && char.IsWhiteSpace(body[b - 1])) b--;
                valueStart = a;
                valueLength = b - a;
                return true;
            }

            // INI
            char c = body[i];
            if (c == ';' || c == '#' || c == '[' || (c == '/' && i + 1 < body.Length && body[i + 1] == '/')) return false;
            int eq = body.IndexOf('=', i);
            if (eq < 0 || !string.Equals(body.Substring(i, eq - i).Trim(), key, StringComparison.OrdinalIgnoreCase)) return false;
            int vs = eq + 1;
            while (vs < body.Length && IsBlank(body[vs])) vs++;
            int ve = body.Length;
            while (ve > vs && char.IsWhiteSpace(body[ve - 1])) ve--;
            if (ve - vs >= 2 && body[vs] == '"' && body[ve - 1] == '"') { vs++; ve--; }
            valueStart = vs;
            valueLength = ve - vs;
            return true;
        }

        private int Find(string section, string key, out int valueStart, out int valueLength)
        {
            valueStart = 0;
            valueLength = 0;
            string current = null;
            for (int n = 0; n < lines.Count; n++)
            {
                if (Format == ConfigFormat.Ini)
                {
                    string s = SectionOf(lines[n].Body);
                    if (s != null) { current = s; continue; }
                    if (!SectionMatches(section, current)) continue;
                }
                if (Locate(lines[n].Body, key, out valueStart, out valueLength)) return n;
            }
            return -1;
        }

        // ------------------------------------------------------------------ leer y cambiar

        /// <summary>Valor de la clave, o null si el archivo no la tiene.</summary>
        public string Get(string section, string key)
        {
            int vs, vl;
            int n = Find(section, key, out vs, out vl);
            return n < 0 ? null : lines[n].Body.Substring(vs, vl);
        }

        /// <summary>Nombre real de la primera sección que casa con el patrón (para mostrarlo), o null.</summary>
        public string SectionName(string wanted)
        {
            foreach (Line l in lines)
            {
                string s = SectionOf(l.Body);
                if (s != null && SectionMatches(wanted, s)) return s;
            }
            return null;
        }

        /// <summary>Cambia el valor de una clave que ya existe. Devuelve false, sin tocar nada, si la clave no está.</summary>
        public bool Set(string section, string key, string value)
        {
            if (value == null || value.IndexOf('\n') >= 0 || value.IndexOf('\r') >= 0 || value.IndexOf('"') >= 0)
                throw new ArgumentException("Valor no válido para un archivo de ajustes.");
            int vs, vl;
            int n = Find(section, key, out vs, out vl);
            if (n < 0) return false;
            string body = lines[n].Body;
            if (body.Substring(vs, vl) == value) return true;
            lines[n].Body = body.Substring(0, vs) + value + body.Substring(vs + vl);
            Dirty = true;
            return true;
        }
    }
}
