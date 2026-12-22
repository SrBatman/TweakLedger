using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using TweakLedger.Core;

namespace TweakLedger.UI
{
    /// <summary>
    /// Elegir el idioma de la interfaz. Se cambia al momento y sin cerrar nada: lo de dentro (lo preparado, lo que esté corriendo,
    /// el diario) no depende del idioma, así que basta con volver a medir y a pintar la ventana.
    /// </summary>
    public sealed partial class MainForm
    {
        /// <summary>Clave de los ajustes con el idioma elegido. Sin ella se sigue el de Windows.</summary>
        internal const string LanguageKey = "language";

        /// <summary>El mismo menú en Preferencias y en el globo de la barra lateral. Cada idioma sale con su propio nombre.</summary>
        internal void OpenLanguageMenu(Rectangle screenRect)
        {
            List<string> names = new List<string>();
            List<Action> choose = new List<Action>();
            names.Add("Automático (idioma de Windows)");
            choose.Add(() => ShowLanguage(null));
            int mark = 0;
            foreach (Language l in Lang.All)
            {
                string code = l.Code;
                if (code == Lang.Choice) mark = names.Count;
                names.Add(l.Name);
                choose.Add(() => ShowLanguage(code));
            }
            OpenMenuAt(screenRect, names.ToArray(), choose.ToArray(), mark: mark);
        }

        /// <summary>Pone un idioma por su código (null = el de Windows), lo recuerda y rehace la ventana con él.</summary>
        internal void ShowLanguage(string code)
        {
            Persist(LanguageKey, code);
            Lang.Use(code);
            Tk.UseFonts(Lang.Current.Code);
            Gfx.ForgetSizes();
            Font = Tk.FBody;                    // la heredan los campos de texto
            Ui.TranslateTips();
            LayoutShell();                      // cierra también el menú y el aviso que hubiera
            foreach (Page p in pages) p.Remeasure();
            LayoutAll(this);
            UpdateBanners();
            NotifyData();
            Invalidate(true);
        }

        /// <summary>Vuelve a colocar lo que se mide por su texto (botones de las barras y de los avisos), a cualquier profundidad.</summary>
        private static void LayoutAll(Control c)
        {
            foreach (Control child in c.Controls) LayoutAll(child);
            c.PerformLayout();
        }
    }
}
