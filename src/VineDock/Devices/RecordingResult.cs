using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace VineDock
{
    // Only validate the local output produced by our recorder. Preserve uncertain files.
    internal static class RecordingResult
    {
        internal static int Check(string path, bool cleanExit, out string message)
        {
            message = "录制失败，未生成视频文件。";
            if (string.IsNullOrEmpty(path)) return 2;
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length == 0) return 2;
                string name = Path.GetFileName(path);
                message = "文件已保留，完整性未确认。 " + name;
                if (!cleanExit) return 1;
                bool ok = Path.GetExtension(path).Equals(".avi", StringComparison.OrdinalIgnoreCase)
                    ? HasMjpegFrame(path) : HasVideoSample(path);
                if (!ok) return 1;
                message = "录制已保存。 " + name;
                return 0;
            }
            catch (Exception)
            {
                message = "未能验证录制文件，请检查保存目录。";
                return 1;
            }
        }

        // The built-in writer emits one MJPEG stream followed by idx1, without audio.
        static bool HasMjpegFrame(string path)
        {
            using (var f = File.OpenRead(path))
            using (var r = new BinaryReader(f))
            {
                if (ReadTag(r) != "RIFF" || r.ReadUInt32() + 8L != f.Length || ReadTag(r) != "AVI ") return false;
                while (f.Position + 12 <= f.Length)
                {
                    string chunk = ReadTag(r);
                    uint size = r.ReadUInt32();
                    long end = f.Position + size;
                    if (end > f.Length || size < 4) return false;
                    if (chunk == "LIST" && ReadTag(r) == "movi")
                    {
                        if (end + 24 > f.Length || ReadTag(r) != "00dc") return false;
                        uint length = r.ReadUInt32();
                        if (length < 4 || length > 16*1024*1024 || f.Position + length > end) return false;
                        using (var b = new MemoryStream(r.ReadBytes((int)length)))
                        using (var image = Image.FromStream(b, false, true))
                        using (var decoded = new Bitmap(image))
                            if (decoded.Width < 1 || decoded.Height < 1) return false;
                        f.Position = end;
                        if (ReadTag(r) != "idx1") return false;
                        uint indexLength = r.ReadUInt32();
                        return indexLength >= 16 && indexLength % 16 == 0 && f.Position + indexLength == f.Length;
                    }
                    f.Position = end + (size & 1);
                }
                return false;
            }
        }

        static string ReadTag(BinaryReader reader) { return Encoding.ASCII.GetString(reader.ReadBytes(4)); }

        [DllImport("mfplat.dll")] static extern int MFStartup(int version, int flags);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int MFCreateSourceReaderFromURL(string path, IntPtr attributes, out ISourceReader reader);

        // Preserve vtable order up to ReadSample. We only request the first video stream.
        [ComImport, Guid("70AE66F2-C809-4E4F-8915-BDCB406B7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISourceReader
        {
            void GetStreamSelection(); void SetStreamSelection(); void GetNativeMediaType();
            void GetCurrentMediaType(); void SetCurrentMediaType(); void SetCurrentPosition();
            [PreserveSig] int ReadSample(uint stream, int control, out uint actualStream, out uint flags,
                out long time, out IntPtr sample);
        }

        static bool HasVideoSample(string path)
        {
            if (!Path.IsPathRooted(path) || MFStartup(0x20070, 0) < 0) return false;
            ISourceReader reader = null;
            try
            {
                if (MFCreateSourceReaderFromURL(path, IntPtr.Zero, out reader) < 0 || reader == null) return false;
                for (int i = 0; i < 8; i++)
                {
                    uint stream, flags;
                    long timestamp;
                    IntPtr sample;
                    int hr = reader.ReadSample(0xFFFFFFFC, 0, out stream, out flags, out timestamp, out sample);
                    try
                    {
                        if (hr < 0 || (flags & 1) != 0) return false;
                        if (sample != IntPtr.Zero) return true;
                        if ((flags & 2) != 0) return false;
                    }
                    finally { if (sample != IntPtr.Zero) Marshal.Release(sample); }
                }
                return false;
            }
            finally
            {
                if (reader != null) Marshal.ReleaseComObject(reader);
                MFShutdown();
            }
        }
    }
}
