using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

// Build-time helper only. Windows supplies the matching decoder on the user's PC.
public static class VinePack
{
    const uint Lzms = 5, BlockSize = 1;
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("cabinet.dll", SetLastError = true)]
    static extern bool CreateCompressor(uint algorithm, IntPtr allocator, out IntPtr compressor);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("cabinet.dll", SetLastError = true)]
    static extern bool SetCompressorInformation(IntPtr compressor, uint type, ref uint value, UIntPtr length);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("cabinet.dll", SetLastError = true)]
    static extern bool Compress(IntPtr compressor, byte[] source, UIntPtr size, [Out] byte[] result,
        UIntPtr capacity, out UIntPtr written);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("cabinet.dll")]
    static extern bool CloseCompressor(IntPtr compressor);

    public static void Create(byte[] data, string output, string metadata)
    {
        if (data.Length == 0 || data.Length > 64 * 1024 * 1024)
            throw new InvalidDataException("Installer archive exceeds the decoder limit.");
        byte[] packed = new byte[data.Length + 65536];
        IntPtr handle;
        if (!CreateCompressor(Lzms, IntPtr.Zero, out handle)) throw new Win32Exception();
        int count;
        try
        {
            uint block = 32 * 1024 * 1024;
            if (!SetCompressorInformation(handle, BlockSize, ref block, (UIntPtr)4u))
                throw new Win32Exception();
            UIntPtr length;
            if (!Compress(handle, data, (UIntPtr)(uint)data.Length, packed, (UIntPtr)(uint)packed.Length, out length))
                throw new Win32Exception();
            count = checked((int)length.ToUInt64());
        }
        finally { CloseCompressor(handle); }

        using (var file = File.Create(output)) file.Write(packed, 0, count);
        using (var hash = SHA256.Create())
        using (var info = new BinaryWriter(File.Create(metadata)))
        {
            info.Write(data.Length);
            info.Write(hash.ComputeHash(packed, 0, count));
            info.Write(hash.ComputeHash(data));
        }
    }
}
