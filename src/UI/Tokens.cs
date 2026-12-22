using System;
using System.Collections.Generic;
using System.Drawing;

namespace TweakLedger.UI
{
    /// <summary>
    /// Fuente única de verdad del diseño (visual-spec.md, secciones 2 a 6): colores, tipografías, medidas e
    /// iconos. Ningún otro archivo de la interfaz define un color, un tamaño o una fuente. Las medidas van
    /// en píxeles a 96 ppp y se escalan con Tk.S().
    /// </summary>
    internal static class Tk
    {
        // ------------------------------------------------------------------ escala
        public static float Scale = 1f;

        public static int S(int v) { return (int)Math.Round(v * Scale); }
        public static float Sf(float v) { return v * Scale; }

        // ------------------------------------------------------------------ 2.1 superficies y líneas
        public static readonly Color Base = Hex("#0B0B0D");       // barra lateral, pozo del registro
        public static readonly Color Canvas = Hex("#101013");     // área de contenido, pozos dentro de filas y diálogos
        public static readonly Color Surface = Hex("#16161A");    // contenedores, campos
        public static readonly Color Raised = Hex("#1D1D22");     // fila bajo el puntero, elemento activo, botón secundario, barras, diálogo
        public static readonly Color Hover = Hex("#25252B");      // hover de lo elevado, fila pulsada, tooltip, esqueletos
        public static readonly Color Pressed = Hex("#2D2D34");    // botón secundario pulsado, segmento neutro elegido
        public static readonly Color BorderSubtle = Hex("#27272E");
        public static readonly Color BorderDefault = Hex("#303038");
        public static readonly Color BorderStrong = Hex("#42424C");
        public static readonly Color BorderControl = Hex("#70707C");

        // ------------------------------------------------------------------ 2.2 texto
        public static readonly Color T1 = Hex("#EDEDF0");   // text.primary
        public static readonly Color T2 = Hex("#A8A8B3");   // text.secondary
        public static readonly Color T3 = Hex("#8E8E99");   // text.tertiary
        public static readonly Color T4 = Hex("#5A5A64");   // text.disabled
        public static readonly Color OnAccent = Hex("#FFFFFF");

        // ------------------------------------------------------------------ 2.3 acento (el único)
        public static readonly Color Accent = Hex("#5E5CE6");
        public static readonly Color AccentHover = Hex("#6664EA");
        public static readonly Color AccentPressed = Hex("#5250D2");
        public static readonly Color AccentText = Hex("#9896FF");
        public static readonly Color AccentDisabled = Hex("#33326C");
        public const int AccentTintA = 20;      // tarjeta activa, tarjeta de opción elegida
        public const int AccentSubtleA = 41;    // etiqueta de acento, contador de navegación
        public const int AccentThumbA = 61;     // segmento de acción elegido
        public const int AccentStagedA = 77;    // interruptor preparado para activarse
        public const int AccentBorderA = 128;   // contorno de la tarjeta activa

        // ------------------------------------------------------------------ 2.4 semánticos
        public static readonly Color Success = Hex("#3FCF8E");
        public static readonly Color Warning = Hex("#F2B544");
        public static readonly Color Danger = Hex("#FF6B6B");
        public static readonly Color Info = Hex("#5EB0EF");
        public static readonly Color DangerSolid = Hex("#CC3035");
        public static readonly Color DangerSolidHover = Hex("#D63A3F");
        public static readonly Color DangerSolidPressed = Hex("#B8272C");
        public const int SubtleA = 36;          // relleno tenue de un color semántico
        public const int BannerFillA = 26;
        public const int BannerBorderA = 77;
        public const int DangerBorderA = 102;
        public const int DangerPressA = 46;

        // ------------------------------------------------------------------ 2.5 capas y efectos
        public const int HoverOverlayA = 15;    // blanco: hover de fantasmas, navegación, menú, etiqueta neutra
        public const int PressOverlayA = 26;
        public const int ScrimA = 153;
        public static readonly int[] ShadowA = { 70, 36, 14 };
        public static readonly int[] ShadowDialogA = { 90, 50, 22 };
        public const int ScrollIdleA = 36, ScrollHoverA = 61, ScrollDragA = 87;

        // ------------------------------------------------------------------ 3 tipografía (7 papeles + marca)
        public const string FontUi = "Segoe UI";
        public const string FontUiSemibold = "Segoe UI Semibold";
        public const string FontMonoName = "Consolas";
        public const string FontIconName = "Segoe MDL2 Assets";

        // Dependen del idioma: las pone UseFonts.
        public static Font FTitle, FLabel, FRow, FBody, FCap, FHero;
        public static Font FBodyUnderline, FLabelUnderline;             // enlace bajo el puntero
        public static readonly Font FMono = new Font(FontMonoName, 9f);
        public static readonly Font FBrand = new Font(FontUiSemibold, 10.5f);

        static Tk() { UseFonts(null); }

        /// <summary>
        /// Pone la letra que corresponde a un idioma (su código). Segoe UI no tiene caracteres chinos ni japoneses: Windows los sacaría
        /// de otra letra, y los que comparten las dos escrituras podrían salir con la forma de la que no toca.
        /// </summary>
        public static void UseFonts(string language)
        {
            string plain = FontUi, strong = FontUiSemibold;
            FontStyle weight = FontStyle.Regular;
            float small = 8.25f;
            if (language == "zh" && Installed("Microsoft YaHei UI"))
            {
                plain = strong = "Microsoft YaHei UI";
                weight = FontStyle.Bold;                                // no tiene seminegrita
                small = 9f;                                             // por debajo de 12 px los trazos se emborronan
            }
            else if (language == "ja" && Installed("Yu Gothic UI"))
            {
                plain = "Yu Gothic UI";
                strong = "Yu Gothic UI Semibold";
                small = 9f;
            }
            FTitle = new Font(strong, 15f, weight);
            FLabel = new Font(strong, 9f, weight);
            FRow = new Font(plain, 9.75f);
            FBody = new Font(plain, 9f);
            FCap = new Font(plain, small);
            FHero = new Font(strong, 24f, weight);
            FBodyUnderline = new Font(plain, 9f, FontStyle.Underline);
            FLabelUnderline = new Font(strong, 9f, weight | FontStyle.Underline);
        }

        private static bool Installed(string family)
        {
            try { using (new FontFamily(family)) return true; }
            catch (ArgumentException) { return false; }
        }

        private static readonly Dictionary<int, Font> IconFonts = new Dictionary<int, Font>();

        /// <summary>Fuente de iconos al tamaño pedido (píxeles a 96 ppp).</summary>
        public static Font Icon(int px)
        {
            int key = S(px);
            Font f;
            if (!IconFonts.TryGetValue(key, out f))
            {
                f = new Font(FontIconName, key, FontStyle.Regular, GraphicsUnit.Pixel);
                IconFonts[key] = f;
            }
            return f;
        }

        // ------------------------------------------------------------------ 4.1 escalas
        public const int R4 = 4;        // casilla, etiqueta, segmento, esqueleto
        public const int R6 = 6;        // botones, campos, elemento de navegación, pozos
        public const int R10 = 10;      // contenedores, tarjetas, barras, toast, menú
        public const int R12 = 12;      // diálogo

        public const int RowH = 56, RowOneH = 40, DisclosureH = 36, SectionH = 32, DialogItemH = 28, LogLineH = 22;
        public const int BtnS = 28, BtnM = 32, BtnL = 40;
        public const int BtnPadS = 10, BtnPadM = 14, BtnPadL = 20, BtnMinW = 64, BtnMinDialogW = 88;
        public const int FieldH = 32, FieldW = 240, FieldMinW = 200;
        public const int SegH = 26, SegPad = 24, SegMinW = 56, SegThumbH = 22;
        public const int ToggleW = 36, ToggleH = 20, KnobOn = 14, KnobOff = 12;
        public const int Check = 16, TagH = 20, TagPadX = 7;
        public const int IconS = 12, IconM = 16, IconL = 24;
        public const int HitMin = 32;
        public const int FocusGap = 2, FocusW = 2;

        // ------------------------------------------------------------------ 4.2 ventana
        public const int WindowW = 1220, WindowH = 800, WindowMinW = 1020, WindowMinH = 660;
        public const int SidebarW = 208;
        public const int PagePad = 32, PagePadNarrow = 24, NarrowBelow = 900;
        public const int ColumnMax = 1040;
        public const int HeaderH = 96, TitleY = 24, TitleH = 28, SubtitleY = 54, SubtitleH = 18, HeaderSlotY = 32;
        public const int TabsY = 88, TabsH = 36, BodyWithTabsY = 136;
        public const int BodyPadBottom = 20;
        public const int BlockGap = 20;
        public const int IntroH = 32;
        public const int PageBarRegionH = 76, PageBarH = 52;
        public const int ActivityH = 44;
        public const int BannerMinH = 44, BannerGap = 12;
        public const int ToastH = 40, ToastMinW = 200, ToastMaxW = 520;
        public const int DialogW = 520, DialogPad = 24, DialogListMaxH = 232;
        public const int MenuMinW = 220, MenuItemH = 32, MenuPad = 4;

        // barra lateral (5.2)
        public const int NavX = 8, NavW = 192, NavH = 34, NavFirstY = 60, NavPitch = 36, NavIconX = 20, NavTextX = 46;
        public const int NavDividerGap = 15;    // aire extra antes de Historial (su línea queda centrada)
        public const int BrandX = 16, BrandY = 18, BrandSize = 20;

        // filas (5.11)
        public const int RowPadX = 16, RowTitleY = 10, RowTitleH = 18, RowSubY = 30, RowSubH = 16;
        public const int RowLeadGap = 12, ChevronGap = 12, ControlGap = 16, TagGap = 6, SizeSlotW = 96;
        public const int DetailTop = 2, DetailMaxW = 640, DetailBottom = 16, DetailGap = 8, DetailKeyW = 72;

        // desplazamiento (5.29)
        public const int ScrollW = 6, ScrollEdge = 3, ScrollMinThumb = 32, ScrollLaneW = 12, WheelStep = 112;

        // tarjetas (5.16 - 5.19)
        public const int CardPad = 24, HeroMinH = 184, StateCardH = 104, StripH = 104, InlineCardH = 56, KvCellH = 52;

        // tarjetas de juego (5.31): carátula vertical 3:4, título con el botón de más opciones y una línea de estado
        public const int CoverMinW = 160, CoverGap = 20, CoverRowGap = 24, CoverTitleGap = 8, CoverTitleH = 28, CoverCaptionH = 18;
        public const float CoverRatio = 4f / 3f;
        public const int CoverSourceW = 480, CoverSourceH = 640;    // tamaño al que se guarda la imagen leída del disco
        public const int CoverGlyph = 40;                           // símbolo de un juego sin imagen
        public const float CoverIconPart = 0.5f;                    // lado del icono respecto al de la tarjeta
        public const float CoverTintTop = 0.42f, CoverTintBottom = 0.12f;   // cuánto tiñe el color del icono el fondo de su tarjeta
        // blanco sobre la carátula con el puntero encima y al pulsar: en una imagen clara, el velo de los botones fantasma no se nota
        public const int CoverHoverA = 30, CoverPressA = 14;
        public const int GameHeadCoverW = 72, GameHeadCoverH = 96, GameHeadPad = 16;
        public const int TableHeadH = 32, TableRowH = 32, TablePadX = 16;

        // animación (ms)
        public const int MotionMs = 120, SpinnerTurnMs = 900, IndeterminateMs = 1100, TimerMs = 15;
        public const int ToastMs = 4000, ToastActionMs = 6000, ResultHideMs = 6000;

        // ------------------------------------------------------------------ 6 iconos (Segoe MDL2 Assets)
        public const char IcHome = '';
        public const char IcBoost = '';
        public const char IcTune = '';
        public const char IcClean = '';
        public const char IcPower = '';
        public const char IcApps = '';
        public const char IcHistory = '';
        public const char IcMore = '';
        public const char IcRefresh = '';
        public const char IcSearch = '';
        public const char IcClose = '';
        public const char IcChevronDown = '';
        public const char IcChevronUp = '';
        public const char IcChevronRight = '';
        public const char IcCheck = '';
        public const char IcLock = '';
        public const char IcSuccess = '';
        public const char IcWarning = '';
        public const char IcError = '';
        public const char IcInfo = '';
        public const char IcRestart = '';
        public const char IcShield = '';
        public const char IcTerminal = '';
        public const char IcChevronLeft = '\uE76B';
        public const char IcTools = '\uE90F';
        public const char IcPrefs = '\uE713';
        public const char IcMeasure = '\uE9D9';
        public const char IcGames = '\uE8F1';
        public const char IcDevice = '\uE950';
        public const char IcGlobe = '\uE774';
        // solo para la réplica de la barra de título en las capturas (DrawToBitmap no captura la de DWM)
        public const char IcCaptionMin = '';
        public const char IcCaptionMax = '';
        public const char IcCaptionClose = '';

        // ------------------------------------------------------------------ utilidades de color
        public static Color Hex(string h)
        {
            h = h.TrimStart('#');
            return Color.FromArgb(255, Convert.ToInt32(h.Substring(0, 2), 16), Convert.ToInt32(h.Substring(2, 2), 16), Convert.ToInt32(h.Substring(4, 2), 16));
        }

        /// <summary>Color con opacidad (rellenos GDI+).</summary>
        public static Color A(Color c, int alpha) { return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), c.R, c.G, c.B); }

        public static Color White(int alpha) { return Color.FromArgb(alpha, 255, 255, 255); }
        public static Color Black(int alpha) { return Color.FromArgb(alpha, 0, 0, 0); }

        /// <summary>Mezcla opaca de fg sobre bg (el texto GDI no admite opacidad).</summary>
        public static Color Over(Color fg, int alpha, Color bg) { return Mix(bg, fg, Math.Max(0, Math.Min(255, alpha)) / 255f); }

        public static Color Mix(Color a, Color b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return Color.FromArgb(255,
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        /// <summary>Mezcla con opacidad incluida (para animar contornos y rellenos).</summary>
        public static Color MixA(Color a, Color b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * t),
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        /// <summary>Color de texto de una nota o etiqueta según su papel.</summary>
        public static Color ToneColor(Tone t)
        {
            switch (t)
            {
                case Tone.Accent: return AccentText;
                case Tone.Success: return Success;
                case Tone.Warning: return Warning;
                case Tone.Danger: return Danger;
                case Tone.Info: return Info;
                default: return T3;
            }
        }
    }

    /// <summary>Papel semántico de una etiqueta, nota o mensaje.</summary>
    internal enum Tone { Neutral, Accent, Success, Warning, Danger, Info }
}
