// Audio endpoints for the island's output switcher and the sound panel.
// Enumeration is delegated to Audio (Devices.cs): the process may only host ONE set of Core Audio
// COM interfaces with a given IID. Declaring a second IMMDeviceEnumerator here made the casts fail
// inside the running app (0 devices) even though a fresh CLI process saw all of them.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace VineDock
{
    static class AudioOut
    {
        public sealed class Device
        {
            public string Id;
            public string Name;
            public string Raw;
            public override string ToString() { return Name; }
        }

        // The private Windows interface behind the "Set as default device" button.
        [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr fmt);
            [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, bool def, IntPtr fmt);
            [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id);
            [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr end, IntPtr mix);
            [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string id, bool def, IntPtr a, IntPtr b);
            [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr p);
            [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr m);
            [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr m);
            [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr key, IntPtr v);
            [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr key, IntPtr v);
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
            [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, int visible);
        }

        [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyConfigClient { }

        static List<Device> winrtRender, winrtCapture;

        public static List<Device> Devices(bool refresh = false)
        {
            List<Device> list = Audio.Endpoints(0, refresh);
            if (list.Count == 0)
            {
                if (winrtRender == null || refresh) winrtRender = DeviceFeed.AudioEndpointIds(false);
                list = winrtRender;
            }
            return list;
        }

        public static List<Device> InputDevices(bool refresh = false)
        {
            List<Device> list = Audio.Endpoints(1, refresh);
            if (list.Count == 0)
            {
                if (winrtCapture == null || refresh) winrtCapture = DeviceFeed.AudioEndpointIds(true);
                list = winrtCapture;
            }
            return list;
        }

        public static string DefaultId()
        {
            string id = Audio.DefaultDeviceId(0);
            if (id == null)
            {
                try
                {
                    string def;
                    DeviceFeed.AudioOutputs(out def);
                    if (!string.IsNullOrEmpty(def))
                        foreach (Device d in Devices(true)) if (d.Name == def) return d.Id;
                }
                catch { }
            }
            return id;
        }
        public static string DefaultInputId() { return Audio.DefaultDeviceId(1); }

        public static string DefaultId(int flow)
        {
            return Audio.DefaultDeviceId(flow);
        }

        public static string DefaultName(bool refresh = false)
        {
            string id = DefaultId();
            if (id == null) return "";
            foreach (Device d in Devices(refresh)) if (d.Id == id) return d.Name;
            return "";
        }


        public static bool SetDefault(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            try
            {
                var pc = (IPolicyConfig)new PolicyConfigClient();
                bool ok = false;
                for (int role = 0; role <= 2; role++) // console, multimedia, communications
                    ok |= pc.SetDefaultEndpoint(id, role) == 0;
                Marshal.ReleaseComObject(pc);
                Audio.ResetDevices();
                try { MasterVol.Reset(); } catch { }
                return ok;
            }
            catch { return false; }
        }

        public static bool SetDefaultInput(string id) { return SetDefault(id); }

        public static float Peak()
        {
            return Audio.Peak();
        }

        // Short label for the chip: cut the driver noise ("Speakers (Realtek(R) Audio)" -> "Speakers").
        public static string Short(string name)
        {
            if (string.IsNullOrEmpty(name)) return "未找到输出设备";
            int p = name.IndexOf('(');
            string s = p > 0 ? name.Substring(0, p).Trim() : name.Trim();
            return string.IsNullOrEmpty(s) ? name : s;
        }

        // The chip must name the actual system default, not just "扬声器", because machines often expose two
        // different speakers with that short name. Keep the model/driver suffix so it is unambiguous.
        public static string Chip(string name)
        {
            if (string.IsNullOrEmpty(name)) return "未找到输出设备";
            int p = name.IndexOf('(');
            if (p <= 0) return name.Trim();
            string b = name.Substring(0, p).Trim();
            string detail = name.Substring(p).Trim('(', ')', ' ');
            return string.IsNullOrEmpty(b) ? detail : b + " · " + detail;
        }

        // Diagnostic for --audio-set: report whether Windows really accepted the new default.
        public static string ReportSet(string id)
        {
            bool ok = SetDefault(id);
            string now = DefaultId();
            string name = DefaultName(true);
            return "ok=" + ok + "\r\nrequested=" + (id ?? "<null>") + "\r\ndefault=" + (now ?? "<null>")
                + "\r\nname=" + name;
        }

        // "scratch\\audio.txt" diagnostics: what the COM layer actually sees.
        public static string Dump()
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                sb.AppendLine("default=" + (DefaultId() ?? "<null>"));
                var list = Devices(true);
                sb.AppendLine("count=" + list.Count);
                foreach (Device d in list) sb.AppendLine(d.Id + " | " + d.Name);
                sb.AppendLine("input-default=" + (DefaultInputId() ?? "<null>"));
                var ins = InputDevices(true);
                sb.AppendLine("input-count=" + ins.Count);
                foreach (Device d in ins) sb.AppendLine(d.Id + " | " + d.Name);
                sb.AppendLine("winrt-count=" + (winrtRender == null ? -1 : winrtRender.Count));
                if (winrtRender != null) foreach (Device d in winrtRender)
                    sb.AppendLine("winrt | " + (d.Id ?? "<noid>") + " | " + d.Name + " | " + d.Raw);
            }
            catch (Exception ex) { sb.AppendLine("ERR " + ex); }
            return sb.ToString();
        }
    }
}
