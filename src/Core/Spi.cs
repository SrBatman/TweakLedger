using System;
using System.Runtime.InteropServices;

namespace TweakLedger.Core
{
    /// <summary>
    /// Efectos visuales de Windows a traves de SystemParametersInfo: se aplican al instante,
    /// se guardan en el perfil del usuario y avisan a las ventanas abiertas (igual que el dialogo
    /// "Opciones de rendimiento > Efectos visuales").
    /// </summary>
    public sealed class SpiEffect
    {
        public readonly string Label;
        public readonly uint Get;
        public readonly uint Set;

        public SpiEffect(string label, uint get, uint set)
        {
            Label = label; Get = get; Set = set;
        }
    }

    public static class Spi
    {
        // Pares GET / SET (winuser.h). GET escribe un BOOL en pvParam; SET recibe el BOOL en pvParam.
        public static readonly SpiEffect ClientAreaAnimation = new SpiEffect("Animar controles y elementos dentro de las ventanas", 0x1042, 0x1043);
        public static readonly SpiEffect MenuAnimation = new SpiEffect("Atenuar o deslizar los menús", 0x1002, 0x1003);
        public static readonly SpiEffect ComboBoxAnimation = new SpiEffect("Deslizar los cuadros combinados al abrirlos", 0x1004, 0x1005);
        public static readonly SpiEffect ListBoxSmoothScrolling = new SpiEffect("Desplazamiento suave de los cuadros de lista", 0x1006, 0x1007);
        public static readonly SpiEffect SelectionFade = new SpiEffect("Atenuar los elementos de menú tras hacer clic", 0x1014, 0x1015);
        public static readonly SpiEffect TooltipAnimation = new SpiEffect("Atenuar o deslizar la información sobre herramientas", 0x1016, 0x1017);
        public static readonly SpiEffect CursorShadow = new SpiEffect("Sombra bajo el puntero del mouse", 0x101A, 0x101B);
        public static readonly SpiEffect DropShadow = new SpiEffect("Sombras bajo las ventanas", 0x1024, 0x1025);

        /// <summary>Animaciones puras: quitarlas no cambia el aspecto, solo elimina esperas.</summary>
        public static readonly SpiEffect[] Animations =
        {
            ClientAreaAnimation, MenuAnimation, ComboBoxAnimation, ListBoxSmoothScrolling, SelectionFade, TooltipAnimation
        };

        public static readonly SpiEffect[] Shadows = { CursorShadow, DropShadow };

        private const uint Persist = Native.SPIF_UPDATEINIFILE | Native.SPIF_SENDCHANGE;

        /// <summary>null si Windows no pudo leer el valor.</summary>
        public static bool? Get(SpiEffect e) { return Get(e.Get); }

        public static bool? Get(uint getAction)
        {
            int v = 0;
            if (!Native.SystemParametersInfo(getAction, 0, ref v, 0)) return null;
            return v != 0;
        }

        public static bool Set(uint setAction, bool value)
        {
            return Native.SystemParametersInfo(setAction, 0, (IntPtr)(value ? 1 : 0), Persist);
        }

        /// <summary>Animacion de minimizar / maximizar ventanas (ANIMATIONINFO.iMinAnimate).</summary>
        public static bool? GetMinAnimate()
        {
            Native.ANIMATIONINFO ai = new Native.ANIMATIONINFO();
            ai.cbSize = (uint)Marshal.SizeOf(typeof(Native.ANIMATIONINFO));
            if (!Native.SystemParametersInfo(Native.SPI_GETANIMATION, ai.cbSize, ref ai, 0)) return null;
            return ai.iMinAnimate != 0;
        }

        public static bool SetMinAnimate(bool value)
        {
            Native.ANIMATIONINFO ai = new Native.ANIMATIONINFO();
            ai.cbSize = (uint)Marshal.SizeOf(typeof(Native.ANIMATIONINFO));
            ai.iMinAnimate = value ? 1 : 0;
            return Native.SystemParametersInfo(Native.SPI_SETANIMATION, ai.cbSize, ref ai, Persist);
        }
    }
}
