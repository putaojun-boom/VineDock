// Screen capture helpers. GetPixel on the screen DC costs about 7 ms per pixel (it round-trips through the display
// driver), so anything that inspects the screen must do ONE StretchBlt into a small DIB and read that buffer instead.
// Running that on the dock's UI thread stalls the global mouse hook: the cursor visibly stutters.

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace VineDock
{
    static class ScreenGrab
    {
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int mode);
        [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr ddc, int dx, int dy, int dw, int dh, IntPtr sdc, int sx, int sy, int sw, int sh, uint rop);
        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] static extern void CopyMemory(IntPtr dest, IntPtr src, uint len);

        [StructLayout(LayoutKind.Sequential)]
        struct BITMAPINFOHEADER
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }
        [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { public BITMAPINFOHEADER h; public int c0, c1, c2; }

        const int SRCCOPY = 0x00CC0020, COLORONCOLOR = 3;

        // StretchBlts a screen region into a small 32-bit DIB and returns true when the copy succeeded.
        static bool Blit(int sx, int sy, int sw, int sh, int dw, int dh, out IntPtr bits, out IntPtr hbmp, out IntPtr mem, out IntPtr screen)
        {
            bits = IntPtr.Zero; hbmp = IntPtr.Zero; mem = IntPtr.Zero;
            screen = GetDC(IntPtr.Zero);
            if (screen == IntPtr.Zero) return false;
            mem = CreateCompatibleDC(screen);
            if (mem == IntPtr.Zero) { ReleaseDC(IntPtr.Zero, screen); return false; }
            var bmi = new BITMAPINFO();
            bmi.h.biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER));
            bmi.h.biWidth = dw;
            bmi.h.biHeight = -dh; // top-down rows
            bmi.h.biPlanes = 1;
            bmi.h.biBitCount = 32;
            bmi.h.biCompression = 0;
            hbmp = CreateDIBSection(mem, ref bmi, 0, out bits, IntPtr.Zero, 0);
            if (hbmp == IntPtr.Zero || bits == IntPtr.Zero) { Cleanup(hbmp, mem, screen); return false; }
            IntPtr old = SelectObject(mem, hbmp);
            if (old == IntPtr.Zero || old == new IntPtr(-1)) { Cleanup(hbmp, mem, screen); return false; }
            SetStretchBltMode(mem, COLORONCOLOR);
            bool ok = StretchBlt(mem, 0, 0, dw, dh, screen, sx, sy, sw, sh, SRCCOPY);
            SelectObject(mem, old);
            if (!ok) { Cleanup(hbmp, mem, screen); return false; }
            return true;
        }

        static void Cleanup(IntPtr hbmp, IntPtr mem, IntPtr screen)
        {
            if (hbmp != IntPtr.Zero) DeleteObject(hbmp);
            if (mem != IntPtr.Zero) DeleteDC(mem);
            if (screen != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screen);
        }

        // A screen region scaled down to fit maxW x maxH (aspect kept), for dock thumbnails. Null when the copy failed.
        internal static Bitmap Grab(int sx, int sy, int sw, int sh, int maxW, int maxH)
        {
            if (sw < 8 || sh < 8) return null;
            int dw = maxW, dh = (int)Math.Round((double)sh * maxW / sw);
            if (dh > maxH) { dh = maxH; dw = (int)Math.Round((double)sw * maxH / sh); }
            if (dw < 8) dw = 8;
            if (dh < 8) dh = 8;
            IntPtr bits, hbmp, mem, screen;
            if (!Blit(sx, sy, sw, sh, dw, dh, out bits, out hbmp, out mem, out screen)) return null;
            try { return CopyThumbnail(bits, dw, dh); }
            finally { Cleanup(hbmp, mem, screen); }
        }

        internal static Bitmap CopyThumbnail(IntPtr bits, int dw, int dh)
        {
            Bitmap bmp = null;
            try
            {
                bmp = new Bitmap(dw, dh, PixelFormat.Format32bppRgb);
                BitmapData data = bmp.LockBits(new Rectangle(0, 0, dw, dh), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                try
                {
                    int rowBytes = checked(dw * 4);
                    if (data.Stride == rowBytes)
                        CopyMemory(data.Scan0, bits, checked((uint)(rowBytes * dh)));
                    else
                        for (int y = 0; y < dh; y++)
                            CopyMemory(data.Scan0 + y * data.Stride, bits + y * rowBytes, (uint)rowBytes);
                }
                finally { bmp.UnlockBits(data); }
                return bmp;
            }
            catch { if (bmp != null) bmp.Dispose(); return null; }
        }
    }
}
