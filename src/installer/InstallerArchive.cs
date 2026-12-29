using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

// Only the installer opens this archive. Installed programs remain ordinary files.
internal sealed class InstallerArchive : IDisposable
{
    const uint Lzms = 5;
    const int MaxBytes = 64 * 1024 * 1024;
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("cabinet.dll", SetLastError = true)]
    static extern bool CreateDecompressor(uint algorithm, IntPtr allocator, out IntPtr handle);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("cabinet.dll", SetLastError = true)]
    static extern bool Decompress(IntPtr handle, byte[] source, UIntPtr length, [Out] byte[] output,
        UIntPtr capacity, out UIntPtr written);
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("cabinet.dll")]
    static extern bool CloseDecompressor(IntPtr handle);

    static byte[] Resource(string name, int limit)
    {
        using (var stream = typeof(InstallerArchive).Assembly.GetManifestResourceStream(name))
        {
            if (stream == null || stream.Length == 0 || stream.Length > limit)
                throw new InvalidDataException("安装包资源缺失或长度异常。");
            using (var reader = new BinaryReader(stream))
                return reader.ReadBytes((int)stream.Length);
        }
    }

    internal static InstallerArchive Open()
    {
        return Decode(Resource("Payload.lzms", MaxBytes + 65536), Resource("Payload.info", 68));
    }

    static void CheckHash(byte[] data, byte[] info, int offset)
    {
        using (var sha = SHA256.Create())
        {
            byte[] actual = sha.ComputeHash(data);
            for (int i = 0; i < actual.Length; i++)
                if (info[offset+i] != actual[i])
                    throw new InvalidDataException("安装包校验失败，请重新下载安装包。");
        }
    }

    internal static InstallerArchive Decode(byte[] packed, byte[] info)
    {
        if (info.Length != 68) throw new InvalidDataException("安装包校验信息缺失。");
        int size = BitConverter.ToInt32(info, 0);
        if (size <= 0 || size > MaxBytes) throw new InvalidDataException("安装包展开大小异常。");
        CheckHash(packed, info, 4);
        var data = new byte[size];
        IntPtr handle;
        if (!CreateDecompressor(Lzms, IntPtr.Zero, out handle)) throw new Win32Exception();
        try
        {
            UIntPtr written;
            if (!Decompress(handle, packed, (UIntPtr)(uint)packed.Length, data, (UIntPtr)(uint)size, out written))
                throw new Win32Exception();
            if (written.ToUInt64() != (ulong)size) throw new InvalidDataException("安装包内容不完整。");
        }
        finally { CloseDecompressor(handle); }
        CheckHash(data, info, 36);
        return new InstallerArchive(data);
    }

    readonly ZipArchive zip;
    internal readonly Dictionary<string,ZipArchiveEntry> Icons = new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
    internal readonly Dictionary<string,ZipArchiveEntry> Mirror = new Dictionary<string,ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);

    InstallerArchive(byte[] data)
    {
        zip = new ZipArchive(new MemoryStream(data,false), ZipArchiveMode.Read);
        try
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in zip.Entries)
            {
                string[] parts = entry.FullName.Split('/');
                foreach (string part in parts)
                    if (part.Length == 0 || part == "." || part == ".." || part.EndsWith(".") ||
                        part.EndsWith(" ") || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                        throw new InvalidDataException("安装包内的文件名异常。");
                if (!names.Add(entry.FullName)) throw new InvalidDataException("安装包内有重复文件。");
                if (parts.Length == 1) continue;
                string path = String.Join("\\", parts);
                if (parts.Length == 2 && (parts[0] == "icons" || parts[0] == "icons-dark") &&
                    parts[1].EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    Icons.Add(path, entry);
                else if (parts[0] == "MirrorDock" && (parts.Length == 2 ||
                    (parts.Length == 3 && parts[1] == "licenses")))
                    Mirror.Add(Path.Combine("tools",path), entry);
                else throw new InvalidDataException("安装包内的目录异常。");
            }
            foreach (string required in new[] {
                "VineDockPayload.exe", "VineIslandPayload.exe", "RecoveryPayload.exe", "UninstallPayload.exe",
                "BrandIcon.ico", "SettingsIcon.ico", "MirrorIcon.ico", "AppsIcon.ico", "DefaultDock.txt",
                "DefaultWidgets.txt", "DefaultIconMap.txt", "DefaultAvatar.png", "DefaultLaunchpadSort.txt",
                "DefaultLaunchpadUsage.txt", "MirrorDock/install_apple_usb_support.cmd" })
                Entry(required);
            if (Icons.Count == 0 || Entry("MirrorDock/mirror_dock.exe").Length < 10000000)
                throw new InvalidDataException("内置图标或手机镜像引擎不完整。");
        }
        catch { zip.Dispose(); throw; }
    }

    internal ZipArchiveEntry Entry(string name)
    {
        var entry = zip.GetEntry(name);
        if (entry == null) throw new InvalidDataException("安装包内缺少文件 " + name);
        return entry;
    }

    public void Dispose() { zip.Dispose(); }
}
