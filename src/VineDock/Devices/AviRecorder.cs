using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
    // Dependency-free screen recorder. It writes a Motion-JPEG AVI so recording
    // never invokes Game Bar (whose floating Capture Status widget cannot be
    // hidden reliably) and never needs an external ffmpeg.exe.
    sealed class AviRecorder
    {
        readonly string path;
        readonly int fps;
        readonly int width;
        readonly int height;
        readonly int screenWidth;
        readonly int screenHeight;
        Thread thread;
        volatile bool stopping;
        public volatile bool Running;
        public Exception Error;
        public bool StoppedCleanly;
        public event Action Completed;

        public string OutputPath { get { return path; } }

        public AviRecorder(string path, int fps)
        {
            this.path = path;
            this.fps = Math.Max(5, Math.Min(30, fps));
            Rectangle b = Screen.PrimaryScreen.Bounds;
            this.screenWidth = b.Width;
            this.screenHeight = b.Height;
            double scale = Math.Min(1.0, 1920.0 / Math.Max(1, b.Width));
            this.width = Math.Max(2, ((int)Math.Round(b.Width * scale)) & ~1);
            this.height = Math.Max(2, ((int)Math.Round(b.Height * scale)) & ~1);
        }

        public void Start()
        {
            thread = new Thread(Run);
            thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }

        public void WaitForClose() { if (thread != null) thread.Join(); }

        public void Stop()
        {
            stopping = true;
            if (thread != null)
            {
                try { StoppedCleanly = thread.Join(5000); } catch { StoppedCleanly = false; }
            }
            Running = false;
        }

        void Run()
        {
            AviWriter writer = null;
            Bitmap capture = null;
            Bitmap bmp = null;
            Graphics screen = null;
            Graphics g = null;
            try
            {
                capture = new Bitmap(screenWidth, screenHeight, PixelFormat.Format24bppRgb);
                screen = Graphics.FromImage(capture);
                bmp = new Bitmap(width, height, PixelFormat.Format24bppRgb);
                g = Graphics.FromImage(bmp);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighSpeed;
                g.CompositingMode = System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                writer = new AviWriter(path, width, height, fps);
                Running = true;
                int frames = 0;
                DateTime next = DateTime.UtcNow;
                while (!stopping)
                {
                    screen.CopyFromScreen(0, 0, 0, 0, new Size(screenWidth, screenHeight), CopyPixelOperation.SourceCopy);
                    if (width == screenWidth && height == screenHeight) g.DrawImageUnscaled(capture, 0, 0);
                    else g.DrawImage(capture, 0, 0, width, height);
                    using (var ms = new MemoryStream())
                    {
                        SaveJpeg(bmp, ms, 50L);
                        writer.WriteFrame(ms.ToArray());
                    }
                    frames++;
                    next = next.AddMilliseconds(1000.0 / fps);
                    int delay = (int)(next - DateTime.UtcNow).TotalMilliseconds;
                    if (delay > 0) Thread.Sleep(delay);
                    else if (delay < -400) next = DateTime.UtcNow;
                }
                writer.Finish(frames);
            }
            catch (Exception e)
            {
                Error = e;
                try { if (writer != null) writer.Finish(writer.FrameCount); } catch { }
            }
            finally
            {
                Running = false;
                if (g != null) g.Dispose();
                if (screen != null) screen.Dispose();
                if (bmp != null) bmp.Dispose();
                if (capture != null) capture.Dispose();
                try { if (writer != null) writer.Dispose(); }
                catch (Exception ex) { Error = ex; }
                var completed = Completed;
                if (completed != null) completed();
            }
        }

        static ImageCodecInfo jpegCodec;
        static ImageCodecInfo JpegCodec()
        {
            if (jpegCodec != null) return jpegCodec;
            foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders())
            {
                if (c.FormatID == ImageFormat.Jpeg.Guid) { jpegCodec = c; break; }
            }
            return jpegCodec;
        }

        static void SaveJpeg(Bitmap bmp, Stream output, long quality)
        {
            ImageCodecInfo codec = JpegCodec();
            if (codec == null) { bmp.Save(output, ImageFormat.Jpeg); return; }
            using (var ep = new EncoderParameters(1))
            {
                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                bmp.Save(output, codec, ep);
            }
        }
    }
}
