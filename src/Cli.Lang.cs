using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using TweakLedger.Core;
using TweakLedger.Tweaks;
using TweakLedger.UI;

namespace TweakLedger
{
    /// <summary>
    /// Parte de la autoprueba dedicada a los idiomas: cómo se componen los textos (con tablas inventadas) y si las de verdad están
    /// completas. No cambia el idioma elegido por el usuario.
    /// </summary>
    internal static partial class Cli
    {
        private static void TestLang(TestLog T)
        {
            string choice = Lang.Choice;
            try
            {
                TestLangEngine(T);
                TestLangTables(T);
            }
            finally
            {
                Lang.Missing = null;
                Lang.Use(choice);
            }
        }

        private static Lang.Pack Table(string code, params string[] po)
        {
            Lang.Pack p = new Lang.Pack();
            p.Of = Lang.Find(code);
            using (StringReader r = new StringReader(string.Join("\n", po))) Lang.ReadPo(r, p);
            return p;
        }

        private static void TestLangEngine(TestLog T)
        {
            Lang.Pack en = Table("en",
                "# un comentario", "msgid \"\"", "msgstr \"Language: en\\n\"", "",
                "msgid \"Hola\"", "msgstr \"Hello\"", "",
                "#. partido en varias líneas", "msgid \"\"", "\"Una \"", "\"\\\"cita\\\" y\\nun salto\"", "msgstr \"A \\\"quote\\\" and\\n\"", "\"a break C:\\\\x\"", "",
                "msgid \"Sin hacer\"", "msgstr \"\"", "",
                "#, fuzzy", "msgid \"Dudoso\"", "msgstr \"Doubtful\"", "",
                "msgid \"{0} juego\"", "msgid_plural \"{0} juegos\"", "msgstr[0] \"{0} game\"", "msgstr[1] \"{0} games\"", "",
                "msgid \"Buscar {0}: {1}\"", "msgstr \"{1} for {0}\"", "",
                "msgid \"{0} y {1}\"", "msgstr \"{0} and {1}\"", "",
                "msgid \"Mal {0}\"", "msgstr \"Bad {3}\"", "",
                "msgid \"d MMM yyyy\"", "msgstr \"MMM d, yyyy\"");
            T.Check("Tabla: textos en varias líneas, comillas, saltos y barras",
                en.Texts["Una \"cita\" y\nun salto"] == "A \"quote\" and\na break C:\\x" && en.Plurals["{0} juego"].Length == 2 && !en.Texts.ContainsKey(""), null);
            T.Check("Tabla: lo que no está traducido, o está marcado como dudoso, no cuenta",
                !en.Texts.ContainsKey("Sin hacer") && !en.Texts.ContainsKey("Dudoso") && en.Texts.Count == 6, "textos=" + en.Texts.Count);
            int refused = 0;
            const string id = "msgid \"Hola\"", str = "msgstr \"Hello\"";
            foreach (string[] po in new[] { new[] { id, "mgstr Hello" }, new[] { id, str, "msgctxt \"menú\"" }, new[] { id, str, id, str } })
                try { Table("en", po); } catch (FormatException) { refused++; }
            T.Check("Tabla: se rechaza una línea que no se entiende y un texto repetido", refused == 3, null);

            // Lo compuesto es español hasta que sale, y sale en el idioma que haya puesto en ese momento.
            Lang.Use(Lang.Source);
            string search = Lang.F("Buscar {0}: {1}", Lang.N(3, "{0} juego", "{0} juegos"), "Hola");
            string list = Lang.And(new[] { "Hola", "Rust", Lang.N(1, "{0} juego", "{0} juegos") });
            string day = Lang.Date(new DateTime(2026, 11, 18), "d MMM yyyy");
            string wrong = Lang.F("Mal {0}", 1);
            string lines = Lang.Lines("Hola", null, "", "Hola");
            T.Check("En español, los textos no cambian", Lang.T(search) == "Buscar 3 juegos: Hola" && Lang.T(list) == "Hola, Rust y 1 juego" && Lang.T(day) == "18 nov 2026", Lang.T(list) + " | " + Lang.T(day));
            Lang.Put(en);
            T.Check("Traducir un texto compuesto, con sus datos", Lang.T(search) == "Hello for 3 games" && search == "Buscar 3 juegos: Hola", Lang.T(search));
            T.Check("Enumeraciones", Lang.T(list) == "Hello, Rust and 1 game", Lang.T(list));
            T.Check("Fechas en el orden de cada idioma", Lang.T(day) == "Nov 18, 2026", Lang.T(day));
            T.Check("Varias líneas", Lang.T(lines) == "Hello\nHello" && Lang.T(Lang.Split("Una \"cita\" y\nun salto")[1]) == "a break C:\\x", null);
            T.Check("Una plantilla mal traducida se queda en español, no falla", Lang.T(wrong) == "Mal 1", Lang.T(wrong));
            T.Check("Lo que no está en la tabla se queda como está", Lang.T("Fortnite") == "Fortnite" && Lang.T("") == "" && Lang.T(null) == null, null);
            T.Check("Mayúscula y minúscula del principio", Lang.T(Lang.Low("Hola")) == "hello" && Lang.T(Lang.Up(Lang.Low("Hola"))) == "Hello" && Lang.Low("VSync desactivado") == "VSync desactivado", Lang.T(Lang.Low("Hola")));

            Lang.Put(Table("de", "msgid \"Pantalla\"", "msgstr \"Bildschirm\""));
            T.Check("En alemán, los nombres conservan su mayúscula", Lang.T(Lang.Low("Pantalla")) == "Bildschirm", Lang.T(Lang.Low("Pantalla")));
            string[] games = { "msgid \"{0} juego\"", "msgid_plural \"{0} juegos\"", "msgstr[0] \"{0} jeu\"", "msgstr[1] \"{0} jeux\"" };
            string none = Lang.N(0, "{0} juego", "{0} juegos");
            Lang.Put(Table("fr", games));
            T.Check("Plurales: en francés el cero va en singular", Lang.T(none) == "0 jeu" && none == "0 juegos", Lang.T(none));
            Lang.Put(Table("ja", "msgid \"{0} juego\"", "msgid_plural \"{0} juegos\"", "msgstr[0] \"ゲーム {0} 本\"", "", "msgid \"Uno.\"", "msgstr \"一。\"", "", "msgid \", \"", "msgstr \"、\"",
                "", "msgid \"Sonido\"", "msgstr \"サウンド\"", "", "msgid \"Pantalla\"", "msgstr \"画面\"", "", "msgid \"Abrir {0} y {1}\"", "msgstr \"{0} と {1} を開く\"", "", "msgid \"{0} {1}\"", "msgstr \"{0} {1}\""));
            T.Check("Plurales: en japonés solo hay una forma", Lang.T(none) == "ゲーム 0 本" && Lang.T(Lang.N(1, "{0} juego", "{0} juegos")) == "ゲーム 1 本", Lang.T(none));
            T.Check("En japonés y en chino no se deja un espacio detrás del punto", Lang.T(Lang.Text("Uno.", "Uno.")) == "一。一。" && Lang.T(Lang.Join(", ", new[] { "Uno.", "Rust" })) == "一。、Rust", null);
            string open = Lang.T(Lang.F("Abrir {0} y {1}", "Pantalla", "Rust")), two = Lang.T(Lang.F("{0} {1}", "Sonido", "Sonido"));
            T.Check("En japonés y en chino, un dato lleva espacio al lado solo si va en letras latinas", open == "画面と Rust を開く" && two == "サウンド サウンド", open + " | " + two);
            string path = Lang.T(Lang.F("{0} {1}", "Uno.", Lang.F("Abrir {0} y {1}", "Pantalla", @"D:\游 戏\画 面")));
            T.Check("Los espacios de un dato (una ruta, un nombre) no se tocan", path == @"一。画面と D:\游 戏\画 面を開く", path);
            T.Check("Informes: las letras chinas y japonesas ocupan dos columnas", Fmt.Cells("一 a") == 4 && Fmt.Pad("一。", 8).Length == 6 && Fmt.Fit("一二三", 5) == 2, null);

            T.Check("Idioma de Windows: el que toca, y si no lo hay, inglés",
                Lang.Matching(new CultureInfo("es-MX")).Code == "es" && Lang.Matching(new CultureInfo("de-AT")).Code == "de" && Lang.Matching(new CultureInfo("fr-CA")).Code == "fr" &&
                Lang.Matching(new CultureInfo("ja-JP")).Code == "ja" && Lang.Matching(new CultureInfo("zh-CN")).Code == "zh" && Lang.Matching(new CultureInfo("zh-TW")).Code == "en" &&
                Lang.Matching(new CultureInfo("pt-BR")).Code == "en" && Lang.Matching(CultureInfo.InvariantCulture).Code == "en", null);
            Lang.Use("no-existe");
            T.Check("Un idioma desconocido en los ajustes = el de Windows", Lang.Choice == "" && Lang.Current == Lang.Matching(CultureInfo.CurrentUICulture), Lang.Current.Code);
        }

        private static readonly Regex Slot = new Regex(@"\{\d+[^}]*\}");

        /// <summary>Los huecos para datos de un texto ("{0}", "{1}"), sin repetir y en orden.</summary>
        private static string Slots(string text)
        {
            SortedSet<string> found = new SortedSet<string>(StringComparer.Ordinal);
            foreach (Match m in Slot.Matches(text)) found.Add(m.Value);
            return string.Join(" ", found);
        }

        private static void TestLangTables(TestLog T)
        {
            Lang.Pack english = Lang.PackOf("en");
            foreach (Language l in Lang.All)
            {
                if (l.Code == Lang.Source) continue;
                Lang.Pack p = Lang.PackOf(l.Code);
                List<string> bad = new List<string>();
                foreach (string s in english.Texts.Keys) if (!p.Texts.ContainsKey(s)) bad.Add("falta: " + s);
                foreach (string s in english.Plurals.Keys) if (!p.Plurals.ContainsKey(s)) bad.Add("falta: " + s);
                foreach (KeyValuePair<string, string> x in p.Texts)
                {
                    string s = x.Key, t = x.Value;
                    if (!english.Texts.ContainsKey(s)) bad.Add("no está en inglés: " + s);
                    else if (Slots(s) != Slots(t)) bad.Add("huecos distintos: " + s);
                    else if (s.Split('\n').Length != t.Split('\n').Length) bad.Add("líneas distintas: " + s);
                    else if (Array.Exists(s.ToCharArray(), char.IsLetter) && (char.IsWhiteSpace(s[0]) != char.IsWhiteSpace(t[0]) || char.IsWhiteSpace(s[s.Length - 1]) != char.IsWhiteSpace(t[t.Length - 1])))
                        bad.Add("espacios de los extremos: " + s);
                }
                int forms = l.Code == "zh" || l.Code == "ja" ? 1 : 2;
                foreach (KeyValuePair<string, string[]> x in p.Plurals)
                {
                    string[] theirs;
                    if (!english.Plurals.TryGetValue(x.Key, out theirs)) bad.Add("no está en inglés: " + x.Key);
                    else if (x.Value.Length != forms) bad.Add("formas del plural: " + x.Key);
                    else if (Slots(x.Value[forms - 1]) != Slots(theirs[theirs.Length - 1])) bad.Add("huecos distintos: " + x.Key);
                }
                T.Check("Tabla completa y bien escrita: " + l.Name, bad.Count == 0, (p.Texts.Count + p.Plurals.Count) + " textos" + (bad.Count == 0 ? "" : ", " + bad.Count + " mal: " + string.Join(" | ", bad.ToArray(), 0, Math.Min(bad.Count, 8))));
            }

            // Los textos que viven en los catálogos: si se añade uno, o se cambia una coma, hay que llevarlo también a las tablas.
            Lang.Put(english);
            Lang.Missing = new HashSet<string>();
            foreach (string s in CatalogTexts()) Lang.T(s);
            List<string> left = new List<string>(Lang.Missing);
            Lang.Missing = null;
            left.RemoveAll(s => !LooksSpanish(s));
            T.Check("Ningún texto de los catálogos se queda en español", left.Count == 0, left.Count == 0 ? null : left.Count + ": " + string.Join(" | ", left.ToArray(), 0, Math.Min(left.Count, 8)));
        }

        /// <summary>Una frase en español, y no un nombre propio o una clave: lleva acentos o alguna palabra de enlace.</summary>
        private static bool LooksSpanish(string text)
        {
            return Regex.IsMatch(text, "[áéíóúñ¿¡«]|(^|\\s)(de|del|la|el|los|las|un|una|y|o|en|con|sin|al|a|que|para|por|se|no|es|su|tu|lo|si)(\\s|$)", RegexOptions.IgnoreCase);
        }

        private static List<string> CatalogTexts()
        {
            List<string> all = new List<string>();
            foreach (Tweak t in Catalog.Build(CatalogEnv.Detect()))
                all.AddRange(new[] { t.Category, t.Name, t.Description, t.Short, t.Summary, Meta.Title(t), Meta.Benefit(t), Meta.Topic(t) });
            all.AddRange(Meta.Levels);
            all.AddRange(Meta.LevelTag);
            all.AddRange(Meta.LevelIntro);
            all.AddRange(Meta.CleanGroups);
            foreach (CleanTarget c in Cleaner.Targets()) all.AddRange(new[] { c.Name, c.Description, Meta.CleanName(c), Meta.CleanLine(c) });
            foreach (Preference p in Preferences.All) all.AddRange(new[] { p.Group, p.Title, p.Note, p.Effect });
            all.AddRange(Debloat.Groups);
            foreach (WindowsPanel w in WindowsPanels.Items) all.Add(w.Title);
            foreach (DnsProvider d in DnsTool.Providers) all.Add(d.Note);
            foreach (GameDef g in GameDefs.Build())
            {
                all.AddRange(new[] { g.ConfigWhyNot, g.ConfigNote, g.PriorityNote, g.FsoWhyNot, g.FsoNote, g.UninstallNote });
                all.AddRange(g.MenuGuide);
                foreach (GameSetting s in g.Settings)
                {
                    all.Add(s.Label);
                    foreach (string pair in s.Names.Split(';')) all.Add(pair.Substring(pair.IndexOf('=') + 1));
                }
            }
            foreach (string brand in BiosGuide.Ids)
                foreach (bool amd in new[] { true, false })
                    foreach (bool ddr5 in new[] { true, false })
                    {
                        BiosGuide b = BiosGuide.For(brand, amd, ddr5);
                        all.AddRange(new[] { b.Key, b.MemoryNote, b.RebarNote, BiosGuide.SaveStep });
                        all.AddRange(b.Memory);
                        all.AddRange(b.Rebar);
                    }
            return all;
        }
    }
}
