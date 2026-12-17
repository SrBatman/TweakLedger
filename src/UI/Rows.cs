using System;
using System.Collections.Generic;
using System.Drawing;

namespace TweakLedger.UI
{
    internal enum RowKind { Item, Group, Disclosure, Note, Skeleton, Empty, Gap, Block }

    /// <summary>Elemento al principio de la fila.</summary>
    internal enum Lead { None, Check, Glyph }

    /// <summary>Lo que ocupa el hueco de control de la fila.</summary>
    internal enum Trail { None, Toggle, Segmented, Button, Size, Mark, Lock }

    internal sealed class RowTag
    {
        public string Text;
        public Tone Tone;
        public RowTag(string text, Tone tone) { Text = text; Tone = tone; }
    }

    internal enum DKind { Heading, Para, Facts, KeyValue, Well, Step }

    /// <summary>Un elemento del detalle que se despliega bajo una fila (visual-spec 5.11).</summary>
    internal sealed class Detail
    {
        public DKind Kind;
        public string A, B;
        public Tone Tone = Tone.Neutral;
        public List<KeyValuePair<string, Tone>> Parts;
        public List<string[]> Pairs;
        /// <summary>Párrafo que repite la segunda línea de la fila: la lista lo omite mientras esa línea quepa entera y lo pinta cuando sale recortada.</summary>
        public bool Echo;

        public static Detail Heading(string text) { Detail d = new Detail(); d.Kind = DKind.Heading; d.A = text; return d; }
        public static Detail Para(string text) { Detail d = new Detail(); d.Kind = DKind.Para; d.A = text; return d; }
        public static Detail Para(string text, Tone tone) { Detail d = Para(text); d.Tone = tone; return d; }
        public static Detail KeyValue(string key, string value) { Detail d = new Detail(); d.Kind = DKind.KeyValue; d.A = key; d.B = value; return d; }
        public static Detail Step(int n, string text) { Detail d = new Detail(); d.Kind = DKind.Step; d.A = n.ToString(); d.B = text; return d; }

        public static Detail Facts()
        {
            Detail d = new Detail();
            d.Kind = DKind.Facts;
            d.Parts = new List<KeyValuePair<string, Tone>>();
            return d;
        }

        public Detail Part(string text, Tone tone) { Parts.Add(new KeyValuePair<string, Tone>(text, tone)); return this; }

        public static Detail Well(List<string[]> pairs) { Detail d = new Detail(); d.Kind = DKind.Well; d.Pairs = pairs; return d; }
    }

    internal sealed class RowAction
    {
        public string Key, Text;
        public RowAction(string key, string text) { Key = key; Text = text; }
    }

    /// <summary>Una fila de la lista virtual. La página la rellena; la lista la mide, la pinta y avisa de los clics.</summary>
    internal sealed class Row
    {
        public RowKind Kind = RowKind.Item;
        public string Id;
        public object Data;

        public string Title, Sub;
        public string SubTail;                // continuación de la segunda línea en texto principal (p. ej. memoria desde 1 GB)
        public string Meta;                   // dato breve tras el título (filas de una línea)
        public string Fact;                   // dato a la derecha, antes del control
        public string Prefix;                 // palabra de gravedad antes del título
        public Tone PrefixTone = Tone.Warning;
        public bool Dim;                      // textos atenuados (protegido, no disponible)
        public bool Static;                   // solo lectura: sin resalte ni clic

        public Lead Lead = Lead.None;
        public bool Checked;
        public char Glyph;
        public Tone GlyphTone = Tone.Neutral;

        public Trail Trail = Trail.None;
        public bool On;                       // posición del interruptor (la de destino si está preparado)
        public bool Staged;                   // cambio preparado, aún sin aplicar
        public string[] Segs;
        public bool[] SegAction;
        public string[] SegTips;              // ayuda de cada segmento
        public int Seg;
        public string Button;
        public BtnKind ButtonKind = BtnKind.Ghost;
        public string Size;
        public bool Disabled;                 // el control no se puede accionar
        public bool Busy;                     // espera en el hueco de control
        public string Tip;

        public string Note;
        public Tone NoteTone = Tone.Neutral;
        public List<RowTag> Tags;

        public bool Expandable, Expanded;
        public List<Detail> Details;
        public List<RowAction> Links;
        public bool Clickable;                // toda la fila es un enlace (flecha a la derecha)

        public string Error;                  // sustituye a la segunda línea
        public string ErrorAction;

        // cabecera de sección
        public string Count;                  // contador junto al título
        public string Right;                  // texto alineado a la derecha
        public string Link;                   // enlace a la derecha
        public char Icon;                     // botón de icono a la derecha
        public string IconTip;

        public bool Open;                     // línea desplegable abierta
        public int Height;                    // alto de una fila Gap; alto mínimo de un estado vacío
        public int GapBefore = -1;            // separación con la fila anterior (-1 = la de la especificación)
        public bool IsError;                  // estado vacío con aspecto de error

        // bloque libre
        public Func<int, int> Measure;        // ancho de columna -> alto
        public Action<Im, Rectangle> Draw;
        public string[] Stops;                // zonas del bloque que reciben el foco del teclado, en orden
        public int StopCols;                  // bloque en cuadrícula: zonas por línea (las flechas arriba y abajo saltan una línea entera)

        // estado interno de la lista
        internal int Y, H, MainH;
        internal bool First, Last;
        internal ToggleLook AnimFrom;
        internal long AnimStart = -1;

        public Row() { }
        public Row(RowKind kind, string title) { Kind = kind; Title = title; }

        public Row Tag(string text, Tone tone)
        {
            if (Tags == null) Tags = new List<RowTag>();
            Tags.Add(new RowTag(text, tone));
            return this;
        }

        public static Row Item(string id, string title, string sub)
        {
            Row r = new Row(RowKind.Item, title);
            r.Id = id;
            r.Sub = sub;
            return r;
        }

        public static Row Section(string title, string count) { Row r = new Row(RowKind.Group, title); r.Count = count; return r; }
        public static Row Foot(string text) { return new Row(RowKind.Note, text); }
        public static Row Disclose(string id, string text, bool open) { Row r = new Row(RowKind.Disclosure, text); r.Id = id; r.Open = open; return r; }
        public static Row Space(int height) { Row r = new Row(RowKind.Gap, null); r.Height = height; return r; }
        public static Row Bone() { return new Row(RowKind.Skeleton, null); }

        public static Row Block(string id, Func<int, int> measure, Action<Im, Rectangle> draw, params string[] stops)
        {
            Row r = new Row(RowKind.Block, null);
            r.Id = id;
            r.Measure = measure;
            r.Draw = draw;
            r.Stops = stops;
            return r;
        }

        public static Row EmptyState(char glyph, string sentence, string button, bool error)
        {
            Row r = new Row(RowKind.Empty, sentence);
            r.Glyph = glyph;
            r.Button = button;
            r.IsError = error;
            return r;
        }
    }

    internal enum ZKind { None, Row, Toggle, Check, Seg, Button, Link, Custom, Thumb, Lane }

    /// <summary>Zona sensible registrada al pintar; el puntero se resuelve contra el último fotograma.</summary>
    internal struct Zone
    {
        public int Row;
        public ZKind Kind;
        public string Id;
        public int Index;
        public Rectangle Rect;
        public bool Enabled;
        public string Tip;

        public bool Same(Zone o) { return Row == o.Row && Kind == o.Kind && Id == o.Id && Index == o.Index; }
    }

    /// <summary>
    /// Contexto de pintado de un bloque libre: dibuja botones, enlaces y casillas en su estado correcto y
    /// registra sus zonas, de modo que la página solo describe qué hay y la lista se ocupa del puntero y del teclado.
    /// </summary>
    internal sealed class Im
    {
        private readonly VList list;
        public Graphics G;
        internal int RowIndex;

        internal Im(VList list) { this.list = list; }

        public bool Locked { get { return list.Locked; } }

        public bool Hot(string id) { return list.IsHot(RowIndex, ZKind.Custom, id, 0); }
        public bool Down(string id) { return list.IsDown(RowIndex, ZKind.Custom, id, 0); }
        public bool Focus(string id) { return list.IsFocus(RowIndex, id); }

        private BtnState State(string id, bool enabled)
        {
            if (!enabled) return BtnState.Disabled;
            if (Down(id) && Hot(id)) return BtnState.Pressed;
            return Hot(id) ? BtnState.Hover : BtnState.Normal;
        }

        /// <summary>Botón de texto; su altura (28, 32 o 40) decide el tamaño.</summary>
        public void Button(string id, Rectangle r, string text, BtnKind kind, bool enabled, bool busy, string tip)
        {
            Kit.Button(G, r, text, kind, busy ? BtnState.Disabled : State(id, enabled), Focus(id), busy, busy ? list.Spin() : 0f);
            Rectangle hit = r;
            if (hit.Height < Tk.S(Tk.HitMin)) hit.Inflate(0, (Tk.S(Tk.HitMin) - hit.Height) / 2);
            list.AddZone(RowIndex, ZKind.Custom, id, 0, hit, enabled && !busy, tip);
        }

        /// <summary>Enlace de texto. Devuelve su ancho.</summary>
        public int Link(string id, int x, int y, int h, string text, bool enabled)
        {
            int w = Kit.ButtonWidth(text, BtnKind.Link, 0);
            Rectangle r = new Rectangle(x, y, w, h);
            Kit.Button(G, r, text, BtnKind.Link, State(id, enabled), Focus(id), false, 0f);
            Rectangle hit = r;
            if (hit.Height < Tk.S(Tk.HitMin)) hit.Inflate(0, (Tk.S(Tk.HitMin) - hit.Height) / 2);
            list.AddZone(RowIndex, ZKind.Custom, id, 0, hit, enabled, null);
            return w;
        }

        public void IconButton(string id, Rectangle r, char glyph, int px, bool enabled, string tip)
        {
            Kit.IconButton(G, r, glyph, px, State(id, enabled), Focus(id));
            list.AddZone(RowIndex, ZKind.Custom, id, 0, r, enabled, tip);
        }

        /// <summary>Casilla con etiqueta y ayuda. Devuelve el tamaño ocupado.</summary>
        public Size Check(string id, int x, int y, string label, string helper, bool on, bool enabled)
        {
            return Check(id, x, y, label, helper, on, enabled, null);
        }

        public Size Check(string id, int x, int y, string label, string helper, bool on, bool enabled, string tip)
        {
            int s = Tk.S(Tk.Check), lineH = Tk.S(20);
            int w = s + Tk.S(8) + Math.Max(Gfx.W(label, Tk.FRow), Gfx.W(helper, Tk.FCap)) + Tk.S(4);
            int h = string.IsNullOrEmpty(helper) ? lineH : lineH + Tk.S(18);
            int cy = y + (lineH - s) / 2;
            Kit.Check(G, x, cy, on, Hot(id) && enabled, Down(id) && Hot(id), !enabled);
            if (Focus(id)) Kit.FocusRing(G, new Rectangle(x, cy, s, s), Tk.R4);
            Gfx.Left(G, label, Tk.FRow, enabled ? Tk.T1 : Tk.T4, x + s + Tk.S(8), y, w, lineH);
            if (!string.IsNullOrEmpty(helper)) Gfx.Left(G, helper, Tk.FCap, enabled ? Tk.T3 : Tk.T4, x + s + Tk.S(8), y + lineH, w, Tk.S(18));
            Rectangle hit = new Rectangle(x - Tk.S(4), y - Tk.S(6), w + Tk.S(8), Math.Max(h, Tk.S(Tk.HitMin)));
            list.AddZone(RowIndex, ZKind.Custom, id, 0, hit, enabled, tip);
            return new Size(w, h);
        }

        /// <summary>Zona sensible sin dibujo propio (tarjeta de opción, fila enlazada).</summary>
        public void Area(string id, Rectangle r, bool enabled, string tip)
        {
            list.AddZone(RowIndex, ZKind.Custom, id, 0, r, enabled, tip);
        }

        /// <summary>Fase de la animación de espera; pedirla mantiene la lista animada.</summary>
        public float Spin() { return list.Spin(); }
    }

    /// <summary>Columna de contenido (visual-spec 4.2): márgenes de 32 px (24 si el área es estrecha) y máximo de 1040 px, centrada.</summary>
    internal static class Column
    {
        public static void Of(int areaWidth, out int x, out int w)
        {
            int pad = Tk.S(areaWidth < Tk.S(Tk.NarrowBelow) ? Tk.PagePadNarrow : Tk.PagePad);
            w = Math.Max(Tk.S(200), Math.Min(areaWidth - 2 * pad, Tk.S(Tk.ColumnMax)));
            x = Math.Max(pad, (areaWidth - w) / 2);
        }
    }
}
