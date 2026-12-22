using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace TweakLedger.Core
{
    /// <summary>Un idioma de la interfaz.</summary>
    public sealed class Language
    {
        /// <summary>Código de dos letras: el nombre de su archivo en src\Lang.</summary>
        public readonly string Code;
        /// <summary>Cómo se llama en su propia lengua, para que lo reconozca quien no entienda la que hay puesta.</summary>
        public readonly string Name;
        /// <summary>Fechas y decimales de este idioma.</summary>
        public readonly CultureInfo Culture;

        internal Language(string code, string name, string culture)
        {
            Code = code; Name = name; Culture = new CultureInfo(culture);
        }
    }

    /// <summary>
    /// Idioma de la interfaz. TweakLedger está escrito en español y por dentro siempre lo está: el diario, el registro técnico y todo
    /// lo que el programa compara son los textos en español, se elija el idioma que se elija. La traducción se hace al final, cuando
    /// el texto sale hacia el usuario (T), y nada del motor la ve: cambiar de idioma no puede cambiar lo que hace.
    ///
    /// Los textos fijos se buscan tal cual en la tabla del idioma (src\Lang\en.po...). Los que llevan datos se escriben con F, N, Text,
    /// Join o Made: devuelven el español de siempre y recuerdan cómo se compuso, para poder componerlo después en otro idioma. Si se
    /// montan con "+", o se recortan antes de enseñarlos, se pierde ese recuerdo y salen en español.
    /// </summary>
    public static class Lang
    {
        /// <summary>Idioma en el que está escrito el programa. No tiene tabla.</summary>
        public const string Source = "es";

        /// <summary>El que se usa si Windows está en uno que no tenemos.</summary>
        private const string Fallback = "en";

        /// <summary>En el orden en que se ofrecen. Añadir uno es ponerlo aquí y dejar su tabla en src\Lang.</summary>
        public static readonly Language[] All =
        {
            new Language("en", "English", "en-US"),
            new Language(Source, "Español", "es-ES"),
            new Language("fr", "Français", "fr-FR"),
            new Language("de", "Deutsch", "de-DE"),
            new Language("zh", "中文（简体）", "zh-CN"),
            new Language("ja", "日本語", "ja-JP")
        };

        /// <summary>Un idioma con sus textos. No cambia después de crearse, así que se puede leer desde cualquier hilo.</summary>
        internal sealed class Pack
        {
            public Language Of;
            /// <summary>Texto en español -> traducción. Null en español.</summary>
            public Dictionary<string, string> Texts;
            /// <summary>Singular en español -> formas del plural de este idioma.</summary>
            public Dictionary<string, string[]> Plurals;
        }

        /// <summary>Cómo se compone un texto con datos en el idioma que haya puesto. Lo compuesto se guarda hasta que cambie el idioma.</summary>
        private sealed class Recipe
        {
            private readonly Func<string> make;
            private volatile Tuple<Pack, string> made;

            public Recipe(Func<string> make) { this.make = make; }

            /// <summary>Null si la traducción no se puede componer (una plantilla mal escrita): se enseña el español.</summary>
            public string In(Pack p)
            {
                Tuple<Pack, string> last = made;
                if (last != null && last.Item1 == p) return last.Item2;
                string s;
                try { s = make(); }
                catch (FormatException) { s = null; }
                if (pack == p) made = Tuple.Create(p, s);       // si el idioma cambió mientras se componía, no se guarda la mezcla
                return s;
            }
        }

        /// <summary>
        /// Los espacios que sobran en chino y en japonés al componer: los que tocan un signo ancho, que ya trae el suyo, y el que la
        /// plantilla deja junto a un dato en ese idioma (con uno en letras latinas hace falta). Entre dos palabras en katakana sí se escribe.
        /// Solo se quitan los de la plantilla: los de dentro de un dato (una ruta, el nombre de un programa) son suyos.
        /// </summary>
        private static readonly Regex Loose = new Regex("(?<=[。、，：；！？（）]) |(?<=\\S) (?=[。、，：；！？（）])|(?<=[\u3040-\u9FFF]) (?=[\u3040-\u309F\u4E00-\u9FFF])|(?<=[\u3040-\u309F\u4E00-\u9FFF]) (?=[\u30A0-\u30FF])");

        /// <summary>Un espacio de dentro de un dato, no de los extremos.</summary>
        private static readonly Regex Inner = new Regex("(?<=\\S.*) (?=.*\\S)", RegexOptions.Singleline);

        /// <summary>Lo que ocupa el sitio de esos mientras se quitan los que sobran. No lo usa ningún idioma.</summary>
        private const char Kept = '\uE000';

        private static volatile Pack pack = PackOf(Source);

        /// <summary>Texto en español -> cómo se compuso. Va con cada texto en concreto y desaparece con él, así que no crece.</summary>
        private static readonly ConditionalWeakTable<string, Recipe> recipes = new ConditionalWeakTable<string, Recipe>();

        /// <summary>Idioma puesto ahora.</summary>
        public static Language Current { get { return pack.Of; } }

        /// <summary>Lo que eligió el usuario: el código de un idioma, o vacío para seguir el de Windows.</summary>
        public static string Choice { get; private set; }

        /// <summary>Los textos que se han pedido sin tener traducción. Solo se apuntan mientras alguien los pida (las capturas).</summary>
        internal static HashSet<string> Missing;

        // ------------------------------------------------------------------ elegir

        public static Language Find(string code)
        {
            foreach (Language l in All) if (string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase)) return l;
            return null;
        }

        /// <summary>El idioma que corresponde a uno de Windows. El chino es el simplificado: a quien usa el tradicional se le ofrece el inglés.</summary>
        internal static Language Matching(CultureInfo windows)
        {
            for (CultureInfo c = windows; c.Name.Length > 0; c = c.Parent)
                if (c.Name.EndsWith("Hant", StringComparison.OrdinalIgnoreCase) || c.Name.EndsWith("CHT", StringComparison.OrdinalIgnoreCase)) return Find(Fallback);
            return Find(windows.TwoLetterISOLanguageName) ?? Find(Fallback);
        }

        /// <summary>Pone un idioma por su código. Vacío, null o uno desconocido = el de Windows.</summary>
        public static void Use(string code)
        {
            Language l = Find(code);
            Choice = l == null ? "" : l.Code;
            if (l == null) l = Matching(CultureInfo.CurrentUICulture);
            try { Put(PackOf(l.Code)); }
            catch (Exception ex)
            {
                Logger.Error("No se pudieron leer los textos en {0}: {1}", l.Name, ex.Message);
                Put(PackOf(Source));
            }
        }

        /// <summary>Pone unos textos ya leídos. La autoprueba trae los suyos.</summary>
        internal static void Put(Pack p) { pack = p; }

        internal static Pack PackOf(string code)
        {
            Pack p = new Pack();
            p.Of = Find(code);
            if (code == Source) return p;
            using (Stream s = typeof(Lang).Assembly.GetManifestResourceStream("Lang." + code + ".po"))
            {
                if (s == null) throw new FileNotFoundException("falta su tabla en el programa");
                using (StreamReader r = new StreamReader(s, Encoding.UTF8)) ReadPo(r, p);
            }
            return p;
        }

        // ------------------------------------------------------------------ componer (devuelven español)

        /// <summary>Un texto con datos: "La gráfica está a {0} °C". Los datos que sean a su vez textos de TweakLedger también se traducen.</summary>
        public static string F(string template, params object[] args)
        {
            return Made(string.Format(CultureInfo.CurrentCulture, template, args), () => Format(T(template), args));
        }

        /// <summary>Singular o plural según n, nunca "(s)". {0} es n, salvo que se den otros datos.</summary>
        public static string N(long n, string one, string many, params object[] args)
        {
            object[] data = args.Length > 0 ? args : new object[] { n };
            return Made(string.Format(CultureInfo.CurrentCulture, n == 1 ? one : many, data), () => Format(Plural(n, one, many), data));
        }

        /// <summary>Varios textos seguidos. El separador también se traduce: en chino y japonés las listas no llevan ", ".</summary>
        public static string Join(string separator, IEnumerable<string> parts)
        {
            string[] all = new List<string>(parts).ToArray();
            if (all.Length == 1) return all[0];
            return Made(string.Join(separator, all), () => Tight(string.Join(T(separator), Array.ConvertAll<string, string>(all, Piece))));
        }

        /// <summary>Varias frases seguidas. Las que no vienen al caso se dan como null y no salen.</summary>
        public static string Text(params string[] sentences) { return Join(" ", Array.FindAll(sentences, s => !string.IsNullOrEmpty(s))); }

        /// <summary>Lo mismo que Text, pero cada una en su línea.</summary>
        public static string Lines(params string[] lines) { return Join("\n", Array.FindAll(lines, s => !string.IsNullOrEmpty(s))); }

        /// <summary>Una enumeración: "A", "A y B" o "A, B y C".</summary>
        public static string And(IList<string> parts)
        {
            if (parts.Count < 2) return parts.Count == 0 ? "" : parts[0];
            List<string> head = new List<string>(parts);
            head.RemoveAt(head.Count - 1);
            return F("{0} y {1}", Join(", ", head), parts[parts.Count - 1]);
        }

        /// <summary>Las líneas de un texto, cada una con su traducción.</summary>
        public static string[] Split(string text)
        {
            string[] lines = text.Split('\n');
            if (lines.Length == 1) return new[] { text };
            for (int i = 0; i < lines.Length; i++)
            {
                int n = i;
                Made(lines[n], () =>
                {
                    string[] theirs = T(text).Split('\n');
                    return n < theirs.Length ? theirs[n] : "";
                });
            }
            return lines;
        }

        /// <summary>Un texto con su primera letra en minúscula, para ponerlo a mitad de una frase.</summary>
        public static string Low(string text)
        {
            string low = Lowered(text);
            // En alemán los nombres llevan mayúscula en cualquier sitio: se dejan como vienen en su tabla.
            return low == text ? text : Made(low, () => Current.Code == "de" ? T(text) : Lowered(T(text)));
        }

        /// <summary>Un texto con su primera letra en mayúscula, para que sea una línea por sí solo.</summary>
        public static string Up(string text)
        {
            string up = Raised(text);
            return up == text ? text : Made(up, () => Raised(T(text)));
        }

        private static string Raised(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0], CultureInfo.CurrentCulture) + s.Substring(1); }

        private static string Lowered(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            int end = s.IndexOf(' ');
            if (end < 0) end = s.Length;
            for (int i = 1; i < end; i++) if (char.IsUpper(s[i])) return s;   // siglas y marcas: NVIDIA, VSync, FidelityFX
            return char.ToLowerInvariant(s[0]) + s.Substring(1);
        }

        /// <summary>Una fecha: "18 nov 2026". El formato también se traduce, porque cada idioma tiene su orden.</summary>
        public static string Date(DateTime t, string format)
        {
            // En español, los meses abreviados de Windows llevan punto ("nov."), que en mitad de una frase parece el final.
            return Made(t.ToString(format, Find(Source).Culture).Replace(".", ""), () => t.ToString(T(format), Current.Culture));
        }

        /// <summary>
        /// Para lo que no es una plantilla ni una lista: el texto en español y cómo se hace en el idioma que haya puesto.
        /// Dentro de translated, cada texto se pide con T.
        /// </summary>
        public static string Made(string spanish, Func<string> translated)
        {
            Recipe known;
            if (!string.IsNullOrEmpty(spanish) && !recipes.TryGetValue(spanish, out known)) recipes.Add(spanish, new Recipe(translated));
            return spanish;
        }

        // ------------------------------------------------------------------ traducir (al salir hacia el usuario)

        /// <summary>El texto en el idioma puesto. Si no tiene traducción (el nombre de un programa, una ruta) se queda como está.</summary>
        public static string T(string text)
        {
            Pack p = pack;
            if (p.Texts == null || string.IsNullOrEmpty(text)) return text;
            string t;
            if (p.Texts.TryGetValue(text, out t)) return t;
            Recipe r;
            if (recipes.TryGetValue(text, out r)) return r.In(p) ?? text;
            HashSet<string> missing = Missing;
            if (missing != null && Array.Exists(text.ToCharArray(), char.IsLetter)) lock (missing) missing.Add(text);
            return text;
        }

        /// <summary>Una plantilla con sus datos, ya en el idioma puesto: para lo que se escribe en un archivo o se copia al momento.</summary>
        public static string Say(string template, params object[] args) { return T(F(template, args)); }

        private static string Plural(long n, string one, string many)
        {
            Pack p = pack;
            string[] forms;
            if (p.Plurals == null || !p.Plurals.TryGetValue(one, out forms)) return T(n == 1 ? one : many);
            // En francés el cero va en singular. En chino y japonés solo hay una forma.
            bool single = p.Of.Code == "fr" ? n < 2 : n == 1;
            return single ? forms[0] : forms[forms.Length - 1];
        }

        private static string Format(string template, object[] args)
        {
            return Tight(string.Format(CultureInfo.CurrentCulture, template, Array.ConvertAll<object, object>(args, a => a is string ? Piece((string)a) : a)));
        }

        /// <summary>Un dato en el idioma puesto, con sus espacios a salvo de Tight.</summary>
        private static string Piece(string s) { return Inner.Replace(T(s) ?? "", Kept.ToString()); }

        /// <summary>Lo ya compuesto, sin los espacios que sobran en chino y en japonés.</summary>
        private static string Tight(string s)
        {
            string code = Current.Code;
            if (code == "zh" || code == "ja") s = Loose.Replace(s, "");
            return s.Replace(Kept, ' ');
        }

        // ------------------------------------------------------------------ tablas

        /// <summary>
        /// Lee una tabla en formato PO (el de gettext: lo abre cualquier editor de traducciones, como Poedit). Solo lo que se usa:
        /// msgid, msgid_plural, msgstr y msgstr[n], con sus textos partidos en varias líneas. Lo vacío no cuenta como traducido, ni lo
        /// que el editor marca como dudoso ("#, fuzzy"). Lo demás que no sea un comentario se rechaza: mejor eso que leerlo mal.
        /// </summary>
        internal static void ReadPo(TextReader r, Pack p)
        {
            p.Texts = new Dictionary<string, string>(StringComparer.Ordinal);
            p.Plurals = new Dictionary<string, string[]>(StringComparer.Ordinal);
            string id = null;
            List<string> forms = new List<string>();
            StringBuilder text = new StringBuilder();
            int field = 0;          // 0 nada, 1 msgid, 2 msgid_plural, 3 msgstr o msgstr[n]
            bool plural = false, doubtful = false, mark = false;     // la marca va delante del texto al que se refiere
            Action close = () =>
            {
                if (field == 1) id = text.ToString();
                else if (field == 3) forms.Add(text.ToString());
                text.Length = 0;
            };
            Action store = () =>
            {
                close();
                if (!string.IsNullOrEmpty(id) && !doubtful && forms.Count > 0 && forms.TrueForAll(f => f.Length > 0))
                {
                    if (p.Texts.ContainsKey(id) || p.Plurals.ContainsKey(id)) throw new FormatException("texto repetido: " + id);
                    if (plural) p.Plurals[id] = forms.ToArray(); else p.Texts[id] = forms[0];
                }
                id = null;
                forms.Clear();
                field = 0;
                plural = false;
                doubtful = mark;
                mark = false;
            };
            string line;
            while ((line = r.ReadLine()) != null)
            {
                line = line.Trim();
                if (line.StartsWith("#,", StringComparison.Ordinal) && line.Contains("fuzzy")) mark = true;
                if (line.Length == 0 || line[0] == '#') continue;
                if (line.StartsWith("msgid_plural", StringComparison.Ordinal)) { close(); field = 2; plural = true; }
                else if (line.StartsWith("msgid", StringComparison.Ordinal)) { store(); field = 1; }
                else if (line.StartsWith("msgstr", StringComparison.Ordinal)) { close(); field = 3; }
                else if (line[0] != '"') throw new FormatException("línea que no se entiende: " + line);
                int from = line.IndexOf('"'), to = line.LastIndexOf('"');
                if (from < 0 || to <= from) throw new FormatException("línea que no se entiende: " + line);
                Unescape(line, from + 1, to, text);
            }
            store();
        }

        private static void Unescape(string s, int from, int to, StringBuilder into)
        {
            for (int i = from; i < to; i++)
            {
                if (s[i] != '\\' || i + 1 == to) { into.Append(s[i]); continue; }
                char c = s[++i];
                into.Append(c == 'n' ? '\n' : (c == 't' ? '\t' : (c == 'r' ? '\r' : c)));
            }
        }
    }
}
