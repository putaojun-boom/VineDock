// Display resolution and scaling helpers for Settings > Display & Sound.
// Resolution uses EnumDisplaySettings/ChangeDisplaySettings; scaling uses the CCD DPI-scale device info.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace VineDock
{
    static class DisplayModes
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        struct DEVMODE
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

        [StructLayout(LayoutKind.Sequential)] struct LUID { public uint LowPart; public int HighPart; }
        [StructLayout(LayoutKind.Sequential)]
        struct DEVICE_HEADER { public int type; public uint size; public LUID adapterId; public uint id; }
        [StructLayout(LayoutKind.Sequential)]
        struct DPI_GET { public DEVICE_HEADER header; public int min; public int current; public int max; }
        [StructLayout(LayoutKind.Sequential)]
        struct DPI_SET { public DEVICE_HEADER header; public int relativeScale; }
        [StructLayout(LayoutKind.Sequential)]
        struct SOURCE_INFO { public LUID adapterId; public uint id; public uint modeInfoIdx; public uint statusFlags; }
        [StructLayout(LayoutKind.Sequential)]
        struct TARGET_INFO
        {
            public LUID adapterId; public uint id; public uint modeInfoIdx; public int outputTechnology;
            public int rotation; public int scaling; public uint refreshNum; public uint refreshDen;
            public int scanLineOrdering; public int targetAvailable; public uint statusFlags;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct PATH_INFO { public SOURCE_INFO sourceInfo; public TARGET_INFO targetInfo; public uint flags; }
        [StructLayout(LayoutKind.Sequential, Size = 64)]
        struct MODE_INFO { public int infoType; public uint id; public LUID adapterId; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct SOURCE_NAME
        {
            public DEVICE_HEADER header;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string gdiName;
        }

        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);
        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        static extern int ChangeDisplaySettings(ref DEVMODE devMode, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr hdc, int index);
        [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32.dll")]
        static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] PATH_INFO[] pathArray,
            ref uint modes, [Out] MODE_INFO[] modeArray, IntPtr topologyId);
        [DllImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
        static extern int GetDpiInfo(ref DPI_GET info);
        [DllImport("user32.dll", EntryPoint = "DisplayConfigGetDeviceInfo")]
        static extern int GetSourceName(ref SOURCE_NAME info);
        [DllImport("user32.dll", EntryPoint = "DisplayConfigSetDeviceInfo")]
        static extern int SetDpiInfo(ref DPI_SET info);

        const int ENUM_CURRENT_SETTINGS = -1;
        const int LOGPIXELSX = 88;
        const uint QDC_ONLY_ACTIVE_PATHS = 2;
        const int GET_DPI_SCALE = -3, SET_DPI_SCALE = -4;
        const int DM_PELSWIDTH = 0x00080000, DM_PELSHEIGHT = 0x00100000,
                  DM_DISPLAYFREQUENCY = 0x00400000, DM_BITSPERPEL = 0x00040000;
        static readonly int[] ScaleValues = { 100, 125, 150, 175, 200, 225, 250, 300, 350, 400, 450, 500 };

        public struct Mode
        {
            public int Width, Height, Hz;
            public string Label { get { return Width + " × " + Height; } }
        }

        static DEVMODE CurrentDev()
        {
            var dm = new DEVMODE();
            dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm);
            return dm;
        }

        public static Mode Current()
        {
            DEVMODE dm = CurrentDev();
            return new Mode { Width = dm.dmPelsWidth, Height = dm.dmPelsHeight, Hz = dm.dmDisplayFrequency };
        }

        public static List<Mode> List()
        {
            var list = new List<Mode>();
            var at = new Dictionary<string, int>();
            var dm = new DEVMODE();
            dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            for (int i = 0; i < 400; i++)
            {
                if (!EnumDisplaySettings(null, i, ref dm)) break;
                if (dm.dmPelsWidth < 800 || dm.dmPelsHeight < 600 || dm.dmBitsPerPel < 32) continue;
                string key = dm.dmPelsWidth + "x" + dm.dmPelsHeight;
                if (at.ContainsKey(key))
                {
                    int k = at[key];
                    if (dm.dmDisplayFrequency > list[k].Hz)
                        list[k] = new Mode { Width = dm.dmPelsWidth, Height = dm.dmPelsHeight, Hz = dm.dmDisplayFrequency };
                    continue;
                }
                at[key] = list.Count;
                list.Add(new Mode { Width = dm.dmPelsWidth, Height = dm.dmPelsHeight, Hz = dm.dmDisplayFrequency });
            }
            list.Sort((a, b) =>
            {
                int c = b.Width.CompareTo(a.Width);
                if (c != 0) return c;
                c = b.Height.CompareTo(a.Height);
                if (c != 0) return c;
                return b.Hz.CompareTo(a.Hz);
            });
            Mode cur = Current();
            int curAt = list.FindIndex(m => m.Width == cur.Width && m.Height == cur.Height);
            if (curAt > 0)
            {
                Mode m = list[curAt];
                list.RemoveAt(curAt);
                m.Hz = cur.Hz;
                list.Insert(0, m);
            }
            else if (curAt == 0) list[0] = new Mode { Width = cur.Width, Height = cur.Height, Hz = cur.Hz };
            return list;
        }

        // Refresh rates this display actually offers at one resolution. List() keeps only the fastest rate per
        // size because it feeds a resolution picker; the display sheet needs the whole ladder for one size.
        public static List<int> Rates(int width, int height)
        {
            var list = new List<int>();
            var dm = new DEVMODE();
            dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            for (int i = 0; i < 400; i++)
            {
                if (!EnumDisplaySettings(null, i, ref dm)) break;
                if (dm.dmPelsWidth != width || dm.dmPelsHeight != height || dm.dmBitsPerPel < 32) continue;
                int hz = dm.dmDisplayFrequency;
                if (hz < 30 || hz > 500) continue;
                if (!list.Contains(hz)) list.Add(hz);
            }
            list.Sort();
            return list;
        }

        static int switching;
        public static bool Apply(Mode mode)
        {
            if (System.Threading.Interlocked.Exchange(ref switching, 1) != 0) return false;
            DEVMODE old = CurrentDev();
            bool preview = false, saved = false;
            try
            {
                if (old.dmPelsWidth < 1 || old.dmPelsHeight < 1) return false;
                DEVMODE candidate = BuildMode(mode);
                if (ChangeDisplaySettings(ref candidate, 2) != 0 || ChangeDisplaySettings(ref candidate, 0) != 0) return false;
                preview = true;
                using (var dialog = new System.Windows.Forms.Form())
                using (var timer = new System.Windows.Forms.Timer())
                {
                    dialog.Text = "VineDock · 显示设置";
                    dialog.TopMost = true;
                    dialog.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
                    dialog.FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
                    dialog.MaximizeBox = dialog.MinimizeBox = false;
                    dialog.ClientSize = new System.Drawing.Size(380,130);
                    var label = new System.Windows.Forms.Label { Left=18,Top=18,Width=350,Height=50 };
                    var keep = new System.Windows.Forms.Button { Left=140,Top=80,Width=104,Height=32,Text="保留更改",DialogResult=System.Windows.Forms.DialogResult.OK };
                    var undo = new System.Windows.Forms.Button { Left=254,Top=80,Width=104,Height=32,Text="还原",DialogResult=System.Windows.Forms.DialogResult.Cancel };
                    dialog.Controls.AddRange(new System.Windows.Forms.Control[]{label,undo,keep});
                    dialog.CancelButton = undo; dialog.AcceptButton = undo;
                    int left = 15;
                    Action update = delegate { label.Text = "保留 " + mode.Label + " 的显示设置？"+Environment.NewLine+left+" 秒后自动还原"; };
                    update(); timer.Interval=1000;
                    timer.Tick += delegate { if (--left <= 0) dialog.Close(); else update(); };
                    timer.Start();
                    if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        saved = ChangeDisplaySettings(ref candidate, 1) == 0;
                    return saved;
                }
            }
            finally
            {
                if (preview && !saved) ChangeDisplaySettings(ref old, 0);
                System.Threading.Interlocked.Exchange(ref switching,0);
            }
        }

        static DEVMODE BuildMode(Mode mode)
        {
            DEVMODE dm = CurrentDev();
            dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            dm.dmPelsWidth = mode.Width;
            dm.dmPelsHeight = mode.Height;
            dm.dmBitsPerPel = 32;
            dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_BITSPERPEL;
            if (mode.Hz > 0) { dm.dmDisplayFrequency = mode.Hz; dm.dmFields |= DM_DISPLAYFREQUENCY; }
            return dm;
        }

        public static int Scale()
        {
            PATH_INFO path;
            if (PrimaryPath(out path))
            {
                var info = new DPI_GET();
                info.header.type = GET_DPI_SCALE;
                info.header.size = (uint)Marshal.SizeOf(typeof(DPI_GET));
                info.header.adapterId = path.sourceInfo.adapterId;
                info.header.id = path.sourceInfo.id;
                if (GetDpiInfo(ref info) == 0)
                {
                    int at = info.current - info.min;
                    if (at >= 0 && at < ScaleValues.Length) return ScaleValues[at];
                }
            }
            IntPtr dc = GetDC(IntPtr.Zero);
            try
            {
                int dpi = dc == IntPtr.Zero ? 96 : GetDeviceCaps(dc, LOGPIXELSX);
                return (int)Math.Round(dpi * 100.0 / 96.0);
            }
            finally { if (dc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, dc); }
        }

        static bool PrimaryPath(out PATH_INFO path)
        {
            path = new PATH_INFO();
            uint np, nm;
            if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out np, out nm) != 0 || np == 0) return false;
            var paths = new PATH_INFO[np];
            var modes = new MODE_INFO[nm];
            if (QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref np, paths, ref nm, modes, IntPtr.Zero) != 0 || np == 0)
                return false;
            string primary = null;
            try { primary = System.Windows.Forms.Screen.PrimaryScreen.DeviceName; } catch { }
            for (int i = 0; i < np; i++)
            {
                if (primary == null) { path = paths[i]; return true; }
                var name = new SOURCE_NAME();
                name.header.type = 1; // DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME
                name.header.size = (uint)Marshal.SizeOf(typeof(SOURCE_NAME));
                name.header.adapterId = paths[i].sourceInfo.adapterId;
                name.header.id = paths[i].sourceInfo.id;
                if (GetSourceName(ref name) == 0 && name.gdiName == primary) { path = paths[i]; return true; }
            }
            path = paths[0];
            return true;
        }

        public static bool SetScale(int percent)
        {
            int at = Array.IndexOf(ScaleValues, percent);
            if (at < 0) return false;
            PATH_INFO path;
            if (!PrimaryPath(out path)) return false;
            var info = new DPI_GET();
            info.header.type = GET_DPI_SCALE;
            info.header.size = (uint)Marshal.SizeOf(typeof(DPI_GET));
            info.header.adapterId = path.sourceInfo.adapterId;
            info.header.id = path.sourceInfo.id;
            if (GetDpiInfo(ref info) != 0) return false;
            int rel = at + info.min;
            if (rel < info.min || rel > info.max) return false;
            if (rel == info.current) return true;
            var set = new DPI_SET();
            set.header.type = SET_DPI_SCALE;
            set.header.size = (uint)Marshal.SizeOf(typeof(DPI_SET));
            set.header.adapterId = path.sourceInfo.adapterId;
            set.header.id = path.sourceInfo.id;
            set.relativeScale = rel;
            return SetDpiInfo(ref set) == 0;
        }
    }
}
