// The signed-in Windows user's account picture, for the top bar's profile icon.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32;

namespace VineDock
{
    sealed class AccountPic : IDisposable
    {
        readonly object gate = new object();
        static readonly string CacheFile = Path.Combine(AppPaths.DataDir, "avatar.png");
        Bitmap source, thumbnail;
        bool disposed;

        internal void Start(Action ready)
        {
            ThreadPool.QueueUserWorkItem(delegate {
                try
                {
                    using (Bitmap cached = Load(CacheFile))
                        if (cached != null && Replace(cached)) ready();
                    using (Bitmap fresh = FindSystemPicture())
                    {
                        if (fresh == null || !Replace(fresh)) return;
                        ready();
                        Directory.CreateDirectory(AppPaths.DataDir);
                        using (var copy = new Bitmap(fresh))
                            copy.Save(CacheFile, System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                catch (Exception ex) { Program.Log(ex); }
            });
        }

        // Retain only a small square for re-scaling. 18 logical pixels at 200% DPI
        // and 200% bar scale need at most 72 physical pixels.
        internal bool Replace(Bitmap picture)
        {
            int size = picture.Width;
            while (size / 2 >= 72) size /= 2;
            Bitmap reduced = Resize(picture, size, false);
            lock (gate)
            {
                if (disposed) { reduced.Dispose(); return false; }
                ReleaseImages();
                source = reduced;
                return true;
            }
        }

        // The worker can swap pictures during a paint. Never return a bitmap
        // to a caller that could still be drawing it after we release the lock.
        internal bool Draw(Graphics g, RectangleF bounds, int pixels)
        {
            lock (gate)
            {
                if (source == null) return false;
                if (thumbnail == null || thumbnail.Width != pixels)
                {
                    Bitmap next = Resize(source, pixels, true);
                    if (thumbnail != null) thumbnail.Dispose();
                    thumbnail = next;
                }
                InterpolationMode previous = g.InterpolationMode;
                try
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(thumbnail, bounds);
                }
                finally { g.InterpolationMode = previous; }
                return true;
            }
        }

        void ReleaseImages()
        {
            if (thumbnail != null) thumbnail.Dispose();
            if (source != null) source.Dispose();
            thumbnail = source = null;
        }

        public void Dispose()
        {
            lock (gate) { disposed = true; ReleaseImages(); }
        }

        static Bitmap Resize(Bitmap picture, int pixels, bool circle)
        {
            var result = new Bitmap(pixels, pixels, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try
            {
                using (var g = Graphics.FromImage(result))
                using (var attr = new System.Drawing.Imaging.ImageAttributes())
                {
                    attr.SetWrapMode(WrapMode.TileFlipXY);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    if (circle)
                    {
                        using (var path = new GraphicsPath())
                        {
                            path.AddEllipse(0, 0, pixels, pixels);
                            g.SetClip(path);
                        }
                    }
                    g.DrawImage(picture, new Rectangle(0, 0, pixels, pixels), 0, 0,
                        picture.Width, picture.Height, GraphicsUnit.Pixel, attr);
                }
                return result;
            }
            catch { result.Dispose(); throw; }
        }

        // Loads a file into a centered-square bitmap.
        static Bitmap Load(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                byte[] data = File.ReadAllBytes(path);
                using (var ms = new MemoryStream(data))
                using (var img = new Bitmap(ms))
                {
                    int s = Math.Min(img.Width, img.Height);
                    if (s < 8) return null;
                    var o = new Bitmap(s, s, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                    using (var g = Graphics.FromImage(o))
                        g.DrawImage(img, new Rectangle(0, 0, s, s), (img.Width - s) / 2, (img.Height - s) / 2, s, s, GraphicsUnit.Pixel);
                    return o;
                }
            }
            catch { return null; }
        }

        static Bitmap FindSystemPicture()
        {
            var paths = new List<string>();
            try
            {
                string sid;
                using (var identity = WindowsIdentity.GetCurrent()) sid = identity.User.Value;
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\" + sid))
                    if (k != null)
                        foreach (string n in k.GetValueNames().Where(x => x.StartsWith("Image")).OrderByDescending(x => x.Length).ThenByDescending(x => x))
                        { var v = k.GetValue(n) as string; if (!string.IsNullOrEmpty(v)) paths.Add(v); }
                string pub = Path.Combine(Environment.GetEnvironmentVariable("PUBLIC") ?? @"C:\Users\Public", "AccountPictures", sid);
                if (Directory.Exists(pub))
                    paths.AddRange(Directory.GetFiles(pub).OrderByDescending(f => new FileInfo(f).Length));
            }
            catch { }
            foreach (string p in paths)
            {
                var b = Load(p);
                if (b != null) return b;
            }
            return null;
        }
    }
}
