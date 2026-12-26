using System;
using System.Collections.Generic;
using System.IO;

namespace VineDock
{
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
            fs = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read, 1 << 20);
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
            long offset = chunkPos - (moviDataPos - 4);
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

            // idx1 is a sibling of LIST movi, not part of its payload.
            Seek(moviSizePos); WriteUInt((uint)(idxPos - moviListPos - 8));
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
