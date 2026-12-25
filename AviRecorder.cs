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

        public void Stop()
        {
            stopping = true;
            if (thread != null)
            {
                try { thread.Join(5000); } catch { }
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
                if (writer != null) writer.Dispose();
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

    sealed class AviWriter : IDisposable
    {
        readonly FileStream fs;
        readonly BinaryWriter bw;
        readonly int width;
        readonly int height;
        readonly int fps;
        readonly long riffSizePos;
        readonly long hdrlSizePos;
        readonly long strlSizePos;
        readonly long avihData;
        readonly long strhData;
        readonly long moviListPos;
        readonly long moviSizePos;
        readonly long moviDataPos;
        readonly List<uint> frameOffsets = new List<uint>();
        readonly List<uint> frameSizes = new List<uint>();
        int maxFrame;
        bool finished;

        public int FrameCount { get { return frameOffsets.Count; } }

        public AviWriter(string path, int width, int height, int fps)
        {
            this.width = width;
            this.height = height;
            this.fps = fps;
            fs = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.Read, 1 << 20);
            bw = new BinaryWriter(fs);

            WriteFourCC("RIFF");
            riffSizePos = fs.Position;
            WriteUInt(0);
            WriteFourCC("AVI ");

            long hdrlPos = fs.Position;
            WriteFourCC("LIST");
            hdrlSizePos = fs.Position;
            WriteUInt(0);
            WriteFourCC("hdrl");

            WriteFourCC("avih");
            WriteUInt(56);
            avihData = fs.Position;
            WriteUInt((uint)(1000000 / fps)); // microseconds per frame
            WriteUInt(0);                    // max bytes per second (patched)
            WriteUInt(0);                    // padding granularity
            WriteUInt(0x10);                 // AVIF_HASINDEX
            WriteUInt(0);                    // total frames (patched)
            WriteUInt(0);                    // initial frames
            WriteUInt(1);                    // streams
            WriteUInt(0);                    // suggested buffer size (patched)
            WriteUInt((uint)width);
            WriteUInt((uint)height);
            for (int i = 0; i < 4; i++) WriteUInt(0);

            long strlPos = fs.Position;
            WriteFourCC("LIST");
            strlSizePos = fs.Position;
            WriteUInt(0);
            WriteFourCC("strl");

            WriteFourCC("strh");
            WriteUInt(56);
            strhData = fs.Position;
            WriteFourCC("vids");
            WriteFourCC("MJPG");
            WriteUInt(0);                    // flags
            WriteUShort(0);                  // priority
            WriteUShort(0);                  // language
            WriteUInt(0);                    // initial frames
            WriteUInt(1);                    // scale
            WriteUInt((uint)fps);            // rate
            WriteUInt(0);                    // start
            WriteUInt(0);                    // length (patched)
            WriteUInt(0);                    // suggested buffer size (patched)
            WriteUInt(0xFFFFFFFF);           // quality
            WriteUInt(0);                    // sample size
            WriteUShort(0); WriteUShort(0); WriteUShort((ushort)width); WriteUShort((ushort)height);

            WriteFourCC("strf");
            WriteUInt(40);
            WriteUInt(40);                   // BITMAPINFOHEADER size
            WriteUInt((uint)width);
            WriteUInt((uint)height);
            WriteUShort(1);                  // planes
            WriteUShort(24);                 // bit count
            WriteFourCC("MJPG");
            WriteUInt(0);                    // image size
            WriteUInt(0); WriteUInt(0);      // x/y pixels per meter
            WriteUInt(0); WriteUInt(0);      // colors used/important

            PatchListSize(strlPos, strlSizePos);
            PatchListSize(hdrlPos, hdrlSizePos);

            moviListPos = fs.Position;
            WriteFourCC("LIST");
            moviSizePos = fs.Position;
            WriteUInt(0);
            WriteFourCC("movi");
            moviDataPos = fs.Position;
        }

        public void WriteFrame(byte[] jpeg)
        {
            if (finished) return;
            long chunkPos = fs.Position;
            long offset = chunkPos - moviListPos;
            if (offset > uint.MaxValue || fs.Position > uint.MaxValue - jpeg.Length) throw new IOException("AVI exceeds 4 GB");
            WriteFourCC("00dc");
            WriteUInt((uint)jpeg.Length);
            bw.Write(jpeg);
            if ((jpeg.Length & 1) != 0) bw.Write((byte)0);
            frameOffsets.Add((uint)offset);
            frameSizes.Add((uint)jpeg.Length);
            if (jpeg.Length > maxFrame) maxFrame = jpeg.Length;
        }

        public void Finish(int frames)
        {
            if (finished) return;
            finished = true;
            long idxPos = fs.Position;
            WriteFourCC("idx1");
            WriteUInt((uint)(frameOffsets.Count * 16));
            for (int i = 0; i < frameOffsets.Count; i++)
            {
                WriteFourCC("00dc");
                WriteUInt(0x10);
                WriteUInt(frameOffsets[i]);
                WriteUInt(frameSizes[i]);
            }
            long end = fs.Position;

            PatchListSize(moviListPos, moviSizePos);
            Seek(avihData + 4); WriteUInt((uint)((long)maxFrame * fps)); // max bytes/sec
            Seek(avihData + 16); WriteUInt((uint)frames);               // total frames
            Seek(avihData + 28); WriteUInt((uint)maxFrame);             // suggested buffer
            Seek(strhData + 8); WriteUInt(0);                           // flags
            Seek(strhData + 24); WriteUInt((uint)fps);                  // rate
            Seek(strhData + 28); WriteUInt(0);                          // start
            Seek(strhData + 32); WriteUInt((uint)frames);               // length
            Seek(strhData + 36); WriteUInt((uint)maxFrame);             // suggested
            Seek(riffSizePos); WriteUInt((uint)(end - 8));
            fs.Flush();
        }

        void PatchListSize(long listPos, long sizePos)
        {
            long end = fs.Position;
            Seek(sizePos);
            WriteUInt((uint)(end - (listPos + 8)));
            Seek(end);
        }

        void Seek(long p)
        {
            fs.Position = p;
        }

        void WriteFourCC(string s)
        {
            for (int i = 0; i < 4; i++) bw.Write((byte)s[i]);
        }

        void WriteUInt(uint v) { bw.Write(v); }
        void WriteUShort(ushort v) { bw.Write(v); }

        public void Dispose()
        {
            try { bw.Dispose(); } catch { }
            try { fs.Dispose(); } catch { }
        }
    }
}
