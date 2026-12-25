using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

// Both install and uninstall own only the binaries in the selected directory.
// A process name by itself is not enough to identify an installed component.
internal static class InstallationProcesses
{
    static readonly string[] Components = { "VineDockRecovery", "VineDock", "VineIsland", "mirror_dock" };

    static string ComponentPath(string directory, string name)
    {
        if (String.Equals(name, "mirror_dock", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(directory, "tools", "MirrorDock", "mirror_dock.exe");
        return Path.Combine(directory, name + ".exe");
    }

    internal static bool IsTarget(string directory, string image, int session, int currentSession)
    {
        if (session != currentSession || String.IsNullOrEmpty(image) || !Path.IsPathRooted(image))
            return false;
        string full = Path.GetFullPath(directory);
        foreach (string name in Components)
            if (String.Equals(ComponentPath(full, name), Path.GetFullPath(image), StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    internal static void Stop(string directory)
    {
        directory = Path.GetFullPath(directory);
        int session;
        using (Process self = Process.GetCurrentProcess()) session = self.SessionId;
        foreach (string name in Components)
        {
            Process[] candidates = Process.GetProcessesByName(name);
            try
            {
                foreach (Process p in candidates)
                {
                    try
                    {
                        if (p.SessionId != session || p.HasExited ||
                            !IsTarget(directory, p.MainModule.FileName, p.SessionId, session))
                            continue;
                    }
                    catch (InvalidOperationException) { continue; } // Already gone.
                    catch (Win32Exception) { continue; } // Cannot verify ownership.
                    try
                    {
                        if (!p.HasExited) p.Kill();
                        if (!p.WaitForExit(3000))
                            throw new IOException(name + " 仍在运行，请退出后重试。");
                    }
                    catch (InvalidOperationException) { if (!p.HasExited) throw; }
                    catch (Win32Exception) { if (!p.HasExited) throw; }
                }
            }
            finally { foreach (Process p in candidates) p.Dispose(); }
        }
    }
}
