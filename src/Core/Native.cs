using System;
using System.Runtime.InteropServices;

namespace TweakLedger.Core
{
    /// <summary>Declaraciones Win32 / NT usadas por la aplicacion.</summary>
    internal static class Native
    {
        // ---------------- Memoria (purga de lista standby) ----------------
        internal const int SystemMemoryListInformation = 0x50;
        internal const int MemoryPurgeStandbyList = 4;
        internal const int MemoryPurgeLowPriorityStandbyList = 5;

        [DllImport("ntdll.dll")]
        internal static extern int NtSetSystemInformation(int infoClass, ref int info, int length);

        [StructLayout(LayoutKind.Sequential)]
        internal struct LUID { public uint LowPart; public int HighPart; }

        [StructLayout(LayoutKind.Sequential)]
        internal struct TOKEN_PRIVILEGES
        {
            public uint PrivilegeCount;
            public LUID Luid;
            public uint Attributes;
        }

        internal const uint TOKEN_ADJUST_PRIVILEGES = 0x20;
        internal const uint TOKEN_QUERY = 0x8;
        internal const uint SE_PRIVILEGE_ENABLED = 0x2;

        [DllImport("advapi32.dll", SetLastError = true)]
        internal static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        internal static extern bool LookupPrivilegeValue(string system, string name, out LUID luid);

        [DllImport("advapi32.dll", SetLastError = true)]
        internal static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TOKEN_PRIVILEGES newState, int bufferLength, IntPtr previous, IntPtr returnLength);

        [DllImport("kernel32.dll")]
        internal static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern bool CloseHandle(IntPtr handle);

        internal static bool EnablePrivilege(string name)
        {
            IntPtr token;
            if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out token)) return false;
            try
            {
                LUID luid;
                if (!LookupPrivilegeValue(null, name, out luid)) return false;
                TOKEN_PRIVILEGES tp = new TOKEN_PRIVILEGES();
                tp.PrivilegeCount = 1;
                tp.Luid = luid;
                tp.Attributes = SE_PRIVILEGE_ENABLED;
                if (!AdjustTokenPrivileges(token, false, ref tp, Marshal.SizeOf(tp), IntPtr.Zero, IntPtr.Zero)) return false;
                return Marshal.GetLastWin32Error() == 0;
            }
            finally { CloseHandle(token); }
        }

        // ---------------- Pantalla ----------------
        internal const int ENUM_CURRENT_SETTINGS = -1;
        internal const uint CDS_UPDATEREGISTRY = 0x1;
        internal const uint CDS_TEST = 0x2;
        internal const int DISP_CHANGE_SUCCESSFUL = 0;
        internal const int DM_DISPLAYFREQUENCY = 0x400000;
        internal const int DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x1;
        internal const int DISPLAY_DEVICE_PRIMARY_DEVICE = 0x4;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion;
            public short dmDriverVersion;
            public short dmSize;
            public short dmDriverExtra;
            public int dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public int dmDisplayOrientation;
            public int dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel;
            public int dmPelsWidth;
            public int dmPelsHeight;
            public int dmDisplayFlags;
            public int dmDisplayFrequency;
            public int dmICMMethod;
            public int dmICMIntent;
            public int dmMediaType;
            public int dmDitherType;
            public int dmReserved1;
            public int dmReserved2;
            public int dmPanningWidth;
            public int dmPanningHeight;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern bool EnumDisplayDevices(string device, uint devNum, ref DISPLAY_DEVICE dd, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern bool EnumDisplaySettings(string device, int modeNum, ref DEVMODE dm);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        internal static extern int ChangeDisplaySettingsEx(string deviceName, ref DEVMODE dm, IntPtr hwnd, uint flags, IntPtr lParam);

        // ---------------- Mouse / teclado ----------------
        internal const uint SPI_SETMOUSE = 0x0004;
        internal const uint SPI_SETKEYBOARDSPEED = 0x000B;
        internal const uint SPI_SETKEYBOARDDELAY = 0x0017;
        internal const uint SPIF_SENDCHANGE = 0x02;

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool SystemParametersInfo(uint action, uint param, int[] pv, uint winIni);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool SystemParametersInfo(uint action, uint param, IntPtr pv, uint winIni);

        // ---------------- Papelera ----------------
        internal const uint SHERB_NOCONFIRMATION = 0x1;
        internal const uint SHERB_NOPROGRESSUI = 0x2;
        internal const uint SHERB_NOSOUND = 0x4;

        [StructLayout(LayoutKind.Sequential)]
        internal struct SHQUERYRBINFO
        {
            public int cbSize;
            public long i64Size;
            public long i64NumItems;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        internal static extern int SHEmptyRecycleBin(IntPtr hwnd, string rootPath, uint flags);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        internal static extern int SHQueryRecycleBin(string rootPath, ref SHQUERYRBINFO info);

        // ---------------- Efectos visuales (SystemParametersInfo) ----------------
        internal const uint SPIF_UPDATEINIFILE = 0x01;
        internal const uint SPI_GETANIMATION = 0x0048;
        internal const uint SPI_SETANIMATION = 0x0049;

        [StructLayout(LayoutKind.Sequential)]
        internal struct ANIMATIONINFO
        {
            public uint cbSize;
            public int iMinAnimate;
        }

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool SystemParametersInfo(uint action, uint param, ref int pv, uint winIni);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool SystemParametersInfo(uint action, uint param, ref ANIMATIONINFO pv, uint winIni);

        // ---------------- Tiempo desde el último arranque ----------------
        [DllImport("kernel32.dll")]
        internal static extern ulong GetTickCount64();

        // ---------------- Procesos (Game Boost) ----------------
        [DllImport("psapi.dll", SetLastError = true)]
        internal static extern bool EmptyWorkingSet(IntPtr process);

        // ---------------- Apariencia de ventanas (tema oscuro) ----------------
        internal const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19;
        internal const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

        [DllImport("dwmapi.dll")]
        internal static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        internal static extern int SetWindowTheme(IntPtr hwnd, string subAppName, string subIdList);

        // ---------------- Consola (modo linea de comandos) ----------------
        [DllImport("kernel32.dll")]
        internal static extern bool AttachConsole(int processId);

        // ---------------- Aviso de cambios de configuración (preferencias de Windows) ----------------
        internal const int SHCNE_ASSOCCHANGED = 0x08000000;
        internal const uint SHCNF_IDLIST = 0x0000;

        [DllImport("shell32.dll")]
        internal static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr wParam, string lParam, uint flags, uint timeoutMs, out IntPtr result);

        /// <summary>WM_SETTINGCHANGE a todas las ventanas, sin esperar a las que no responden.</summary>
        internal static void BroadcastSettingChange(string area)
        {
            IntPtr result;
            SendMessageTimeout(new IntPtr(0xFFFF), 0x001A, IntPtr.Zero, area, 0x0002, 300, out result);
        }
    }
}
