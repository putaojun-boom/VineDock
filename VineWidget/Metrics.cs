using System;
using VineDock;
using System.Globalization;

using System.Runtime.InteropServices;

namespace VineWidget
{
    // Only what the dock's system strip actually paints: the memory ring and the
    // two transfer rates. CPU and disk counters were dropped with the data cards.
    static class Metrics
    {
        [StructLayout(LayoutKind.Sequential)]
        struct MEMORYSTATUSEX
        {
            public uint Length;
            public uint MemoryLoad;
            public ulong TotalPhys;
            public ulong AvailPhys;
            public ulong TotalPageFile;
            public ulong AvailPageFile;
            public ulong TotalVirtual;
            public ulong AvailVirtual;
            public ulong AvailExtendedVirtual;
        }

        [DllImport("kernel32.dll")]
        static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);

        public static float RamPercent;
        public static void Sample()
        {
            SampleMemory();
            DesktopMeter.Request(DesktopMeter.Rates);
        }
        static void SampleMemory()
        {
            MEMORYSTATUSEX status = new MEMORYSTATUSEX();
            status.Length = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            if (GlobalMemoryStatusEx(ref status)) RamPercent = status.MemoryLoad;
        }

        public static string FormatRate(double bytesPerSecond)
        {
            if (bytesPerSecond >= 1024.0 * 1024.0 * 1024.0)
                return (bytesPerSecond / (1024.0 * 1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " GB/s";
            if (bytesPerSecond >= 1024.0 * 1024.0)
                return (bytesPerSecond / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " MB/s";
            if (bytesPerSecond >= 1024.0)
                return (bytesPerSecond / 1024.0).ToString("0", CultureInfo.InvariantCulture) + " KB/s";
            return bytesPerSecond.ToString("0", CultureInfo.InvariantCulture) + " B/s";
        }
    }
}
