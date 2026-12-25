// Windows radios (Wi-Fi, Bluetooth), connected Bluetooth devices, audio outputs and the master volume.
// Everything here is a real Windows API; nothing is simulated. Calls can block, so use a worker thread
// for DeviceFeed (Wi-Fi is in Wifi.cs). Audio is quick and can run on the UI thread.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace VineDock
{
    static class DeviceFeed
    {
        // Radio kind is "WiFi" or "Bluetooth". Returns null if Windows exposes no such radio.
        public static bool? RadioOn(string kind)
        {
            try
            {
                object radio = FindRadio(kind);
                return radio == null ? (bool?)null : Rt.Get(radio, "State").ToString() == "On";
            }
            catch { return null; }
        }

        public static bool SetRadio(string kind, bool on)
        {
            try
            {
                Type radioType = Rt.Winrt("Windows.Devices.Radios.Radio");
                if (Rt.CallStaticAsync(radioType, "RequestAccessAsync").ToString() != "Allowed") return false;

                object radio = FindRadio(kind);
                if (radio == null) return false;

                Type stateType = Rt.Winrt("Windows.Devices.Radios.RadioState");
                object state = Enum.ToObject(stateType, on ? 1 : 2);
                return Rt.CallAsync(radio, "SetStateAsync", state).ToString() == "Allowed";
            }
            catch { return false; }
        }

        static object FindRadio(string kind)
        {
            Type radioType = Rt.Winrt("Windows.Devices.Radios.Radio");
            object list = Rt.CallStaticAsync(radioType, "GetRadiosAsync");
            foreach (object radio in (IEnumerable)list)
                if (Rt.Get(radio, "Kind").ToString() == kind) return radio;
            return null;
        }

        public static List<string> ConnectedBluetooth()
        {
            var names = new List<string>();
            try
            {
                Type status = Rt.Winrt("Windows.Devices.Bluetooth.BluetoothConnectionStatus");
                object connected = Enum.ToObject(status, 1);
                foreach (string typeName in new[] { "Windows.Devices.Bluetooth.BluetoothDevice", "Windows.Devices.Bluetooth.BluetoothLEDevice" })
                {
                    string selector = (string)Rt.CallStatic(Rt.Winrt(typeName), "GetDeviceSelectorFromConnectionStatus", connected);
                    foreach (string n in DeviceNames(selector))
                        if (!names.Contains(n)) names.Add(n);
                }
            }
            catch { }
            return names;
        }

        // Output devices; "defaultName" is the one Windows is using now.
        public static List<string> AudioOutputs(out string defaultName)
        {
            defaultName = null;
            var names = new List<string>();
            try
            {
                Type media = Rt.Winrt("Windows.Media.Devices.MediaDevice");
                string selector = (string)Rt.CallStatic(media, "GetAudioRenderSelector");
                Type role = Rt.Winrt("Windows.Media.Devices.AudioDeviceRole");
                string defaultId = (string)Rt.CallStatic(media, "GetDefaultAudioRenderId", Enum.ToObject(role, 0));

                Type info = Rt.Winrt("Windows.Devices.Enumeration.DeviceInformation");
                foreach (object d in (IEnumerable)Rt.CallStaticAsync(info, "FindAllAsync", selector))
                {
                    string name = (string)Rt.Get(d, "Name");
                    names.Add(name);
                    if ((string)Rt.Get(d, "Id") == defaultId) defaultName = name;
                }
            }
            catch { }
            return names;
        }

        // Endpoints via WinRT DeviceInformation. The COM enumerator is unreliable inside the running
        // app on some machines, while the WinRT path is what the old panel used and always worked.
        public static List<AudioOut.Device> AudioEndpointIds(bool capture)
        {
            var list = new List<AudioOut.Device>();
            try
            {
                Type media = Rt.Winrt("Windows.Media.Devices.MediaDevice");
                string selector = (string)Rt.CallStatic(media, capture ? "GetAudioCaptureSelector" : "GetAudioRenderSelector");
                Type info = Rt.Winrt("Windows.Devices.Enumeration.DeviceInformation");
                foreach (object d in (IEnumerable)Rt.CallStaticAsync(info, "FindAllAsync", selector))
                {
                    string name = (string)Rt.Get(d, "Name");
                    string raw = (string)Rt.Get(d, "Id");
                    string id = EndpointId(raw);
                    list.Add(new AudioOut.Device { Id = id, Name = string.IsNullOrWhiteSpace(name) ? raw : name, Raw = raw });
                }
            }
            catch { }
            return list;
        }

        public static string EndpointId(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            Match m = Regex.Match(raw, @"\{0\.0\.[01]\.00000000\}\.\{[0-9a-fA-F\-]+\}");
            return m.Success ? m.Value : null;
        }

        static List<string> DeviceNames(string selector)
        {
            var names = new List<string>();
            Type info = Rt.Winrt("Windows.Devices.Enumeration.DeviceInformation");
            foreach (object d in (IEnumerable)Rt.CallStaticAsync(info, "FindAllAsync", selector))
            {
                string name = (string)Rt.Get(d, "Name");
                if (!string.IsNullOrWhiteSpace(name)) names.Add(name);
            }
            return names;
        }
    }

    sealed class BtDevice
    {
        public string Name;
        public ulong Address;
        public bool Connected;
    }

    // Paired Bluetooth devices with connect / disconnect, through the Win32 Bluetooth APIs (bthprops.cpl):
    // a device is connected by enabling its audio / headset / HID services and disconnected by disabling them.
    static class BtClassic
    {
        [StructLayout(LayoutKind.Sequential)]
        struct SYSTEMTIME { public ushort a, b, c, d, e, f, g, h; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVICE_INFO
        {
            public uint dwSize;
            public ulong Address;
            public uint ulClassofDevice;
            public int fConnected, fRemembered, fAuthenticated;
            public SYSTEMTIME stLastSeen, stLastUsed;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string szName;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SEARCH_PARAMS
        {
            public uint dwSize;
            public int fReturnAuthenticated, fReturnRemembered, fReturnUnknown, fReturnConnected, fIssueInquiry;
            public byte cTimeoutMultiplier;
            public IntPtr hRadio;
        }

        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)] static extern IntPtr BluetoothFindFirstDevice(ref SEARCH_PARAMS p, ref DEVICE_INFO d);
        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)] static extern bool BluetoothFindNextDevice(IntPtr h, ref DEVICE_INFO d);
        [DllImport("bthprops.cpl")] static extern bool BluetoothFindDeviceClose(IntPtr h);
        [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)] static extern uint BluetoothSetServiceState(IntPtr radio, ref DEVICE_INFO d, ref Guid service, uint flags);

        static readonly string[] Services = { "0000110b", "0000110e", "0000111e", "00001108", "00001124" }; // A2DP sink, AVRCP, Handsfree, Headset, HID

        static List<DEVICE_INFO> Enumerate()
        {
            var list = new List<DEVICE_INFO>();
            var sp = new SEARCH_PARAMS { fReturnAuthenticated = 1, fReturnRemembered = 1, fReturnConnected = 1 };
            sp.dwSize = (uint)Marshal.SizeOf(typeof(SEARCH_PARAMS));
            var di = new DEVICE_INFO();
            di.dwSize = (uint)Marshal.SizeOf(typeof(DEVICE_INFO));
            IntPtr h = BluetoothFindFirstDevice(ref sp, ref di);
            if (h == IntPtr.Zero) return list;
            try
            {
                do { list.Add(di); di.dwSize = (uint)Marshal.SizeOf(typeof(DEVICE_INFO)); }
                while (BluetoothFindNextDevice(h, ref di));
            }
            finally { BluetoothFindDeviceClose(h); }
            return list;
        }

        public static List<BtDevice> Paired()
        {
            var r = new List<BtDevice>();
            try
            {
                foreach (DEVICE_INFO d in Enumerate())
                    if (!string.IsNullOrWhiteSpace(d.szName) && (d.fAuthenticated != 0 || d.fConnected != 0))
                        r.Add(new BtDevice { Name = d.szName, Address = d.Address, Connected = d.fConnected != 0 });
            }
            catch { }
            return r.OrderByDescending(x => x.Connected).ThenBy(x => x.Name).ToList();
        }

        public static bool SetConnected(ulong address, bool connect)
        {
            try
            {
                foreach (DEVICE_INFO dev in Enumerate())
                {
                    if (dev.Address != address) continue;
                    DEVICE_INFO d = dev;
                    foreach (string sv in Services)
                    {
                        Guid g = new Guid(sv + "-0000-1000-8000-00805f9b34fb");
                        BluetoothSetServiceState(IntPtr.Zero, ref d, ref g, 0);
                        if (connect) BluetoothSetServiceState(IntPtr.Zero, ref d, ref g, 1);
                    }
                    return true;
                }
            }
            catch { }
            return false;
        }
    }
    // Master volume of the default output device (Core Audio).
    static class Audio
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        internal class MMDeviceEnumeratorCom { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
            [PreserveSig] int OpenPropertyStore(int access, out IPropertyStore store);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetState(out uint state);
        }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IMMDeviceCollection
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int Item(uint index, out IMMDevice device);
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        internal interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetAt(uint index, out PROPERTYKEY key);
            [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
            [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
            [PreserveSig] int Commit();
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct PROPERTYKEY { public Guid fmtid; public int pid; }

        [StructLayout(LayoutKind.Sequential)]
        internal struct PROPVARIANT { public ushort vt; public ushort r1; public ushort r2; public ushort r3; public IntPtr p; public IntPtr p2; }

        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT pv);

        static readonly PROPERTYKEY PKEY_FriendlyName = new PROPERTYKEY
        { fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), pid = 14 };

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr notify);
            [PreserveSig] int GetChannelCount(out uint count);
            [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid context);
            [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
            [PreserveSig] int GetMasterVolumeLevel(out float db);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
            [PreserveSig] int SetChannelVolumeLevel(uint channel, float db, ref Guid context);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
            [PreserveSig] int GetChannelVolumeLevel(uint channel, out float db);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint channel, out float level);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        static IAudioEndpointVolume endpoint;
        static string endpointId;
        static int endpointAt;
        static readonly object endpointGate = new object();

        static IAudioEndpointVolume Endpoint()
        {
            lock (endpointGate)
            {
                try
                {
                    // Follow the current default output. Keeping a stale endpoint after the user
                    // switches to headphones/USB made the slider appear to work but change a device
                    // nobody was listening to.
                    if (endpoint != null && unchecked(Environment.TickCount - endpointAt) < 1500)
                        return endpoint;
                    var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                    IMMDevice device = null;
                    // eConsole is the role Windows itself uses for the master volume flyout and
                    // the default output shown in Settings. Try it first; some Realtek/USB drivers
                    // expose the endpoint only through eMultimedia, so keep the fallbacks.
                    foreach (int role in new[] { 0, 1, 2 })
                    {
                        if (enumerator.GetDefaultAudioEndpoint(0, role, out device) == 0 && device != null) break;
                    }
                    if (device == null)
                    {
                        endpoint = null;
                        return null;
                    }
                    string id = null;
                    device.GetId(out id);
                    if (endpoint != null && string.Equals(id, endpointId, StringComparison.OrdinalIgnoreCase))
                    {
                        endpointAt = Environment.TickCount;
                        return endpoint;
                    }
                    Guid iid = typeof(IAudioEndpointVolume).GUID;
                    object o;
                    if (device.Activate(ref iid, 23, IntPtr.Zero, out o) != 0 || o == null)
                    {
                        endpoint = null;
                        return null;
                    }
                    endpoint = (IAudioEndpointVolume)o;
                    endpointId = id;
                    endpointAt = Environment.TickCount;
                    return endpoint;
                }
                catch { endpoint = null; endpointId = null; return null; }
            }
        }

        // A drag calls this once per pointer move. The verified path below re-opens the endpoint
        // and can retry three times; on a Bluetooth or USB sink those round trips stack up behind
        // the cursor, the sound trails the slider and the level looks like it is jumping on its
        // own. Quick writes only push the scalar, and the release settles with SetVolume.
        public static bool SetVolumeQuick(float value)
        {
            float want = Math.Max(0f, Math.Min(1f, value));
            try
            {
                IAudioEndpointVolume e = Endpoint();
                if (e == null) return false;
                Guid none = Guid.Empty;
                return e.SetMasterVolumeLevelScalar(want, ref none) == 0;
            }
            catch { endpoint = null; return false; }
        }

        // Returns true only after the endpoint confirms the new level. The old setter ignored the
        // HRESULT, so a failed COM call still moved the on-screen slider and looked "connected".
        public static bool SetVolume(float value)
        {
            float want = Math.Max(0f, Math.Min(1f, value));
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    IAudioEndpointVolume e = Endpoint();
                    if (e == null) { ResetDevices(); continue; }
                    Guid none = Guid.Empty;
                    // A muted endpoint makes a 100% slider silent; unmute as part of an explicit
                    // volume change so the control always has an audible effect.
                    bool mute;
                    if (e.GetMute(out mute) == 0 && mute) e.SetMute(false, ref none);
                    int hr = e.SetMasterVolumeLevelScalar(want, ref none);
                    float got;
                    int read = e.GetMasterVolumeLevelScalar(out got);
                    if (hr == 0 && read == 0 && Math.Abs(got - want) <= 0.03f) return true;
                    Program.Log("VOLUME set hr=" + hr + " read=" + read + " want=" + want.ToString("0.00") + " got=" + got.ToString("0.00"));
                }
                catch (Exception ex) { Program.Log("VOLUME " + ex.Message); }
                ResetDevices();
            }
            // Some USB/Bluetooth endpoints accept the scalar but keep the hardware mixer on a
            // different value. The independent MasterVol path re-opens the endpoint and is the
            // last line of defence before the UI is allowed to report success.
            try
            {
                if (MasterVol.SetLevel(want))
                {
                    float got;
                    bool muted;
                    if (MasterVol.Read(out got, out muted) && Math.Abs(got - want) <= 0.03f) return true;
                }
            }
            catch { }
            return false;
        }


        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioMeterInformation
        {
            [PreserveSig] int GetPeakValue(out float peak);
            [PreserveSig] int GetMeteringChannelCount(out int count);
            [PreserveSig] int GetChannelsPeakValues(int count, [Out] float[] peaks);
            [PreserveSig] int QueryHardwareSupport(out int mask);
        }

        static List<AudioOut.Device> outs, ins;
        static DateTime outsAt = DateTime.MinValue, insAt = DateTime.MinValue;
        static IAudioMeterInformation meter;
        static int meterAt;

        // All render (flow 0) / capture (flow 1) endpoints. Active + disabled + unplugged, so the sound
        // panel never shows fewer devices than Windows itself.
        public static List<AudioOut.Device> Endpoints(int flow, bool refresh = false)
        {
            List<AudioOut.Device> cached = flow == 0 ? outs : ins;
            DateTime at = flow == 0 ? outsAt : insAt;
            if (!refresh && cached != null && (DateTime.Now - at).TotalSeconds < 4) return cached;
            var list = new List<AudioOut.Device>();
            try
            {
                var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IMMDeviceCollection col;
                if (en.EnumAudioEndpoints(flow, 1, out col) == 0)
                {
                    if (col != null)
                    {
                        uint n;
                        if (col.GetCount(out n) == 0)
                            for (uint i = 0; i < n; i++)
                            {
                                IMMDevice dev;
                                if (col.Item(i, out dev) != 0 || dev == null) continue;
                                string id, name = null;
                                if (dev.GetId(out id) != 0) continue;
                                IPropertyStore ps;
                                if (dev.OpenPropertyStore(0, out ps) == 0 && ps != null)
                                {
                                    var key = PKEY_FriendlyName;
                                    PROPVARIANT pv;
                                    if (ps.GetValue(ref key, out pv) == 0)
                                    {
                                        try { if (pv.vt == 31 && pv.p != IntPtr.Zero) name = Marshal.PtrToStringUni(pv.p); }
                                        finally { PropVariantClear(ref pv); }
                                    }
                                    Marshal.ReleaseComObject(ps);
                                }
                                if (string.IsNullOrWhiteSpace(name)) name = id;
                                list.Add(new AudioOut.Device { Id = id, Name = name });
                            }
                    }
                    if (col != null) Marshal.ReleaseComObject(col);
                }
                Marshal.ReleaseComObject(en);
            }
            catch { }
            if (flow == 0) { outs = list; outsAt = DateTime.Now; }
            else { ins = list; insAt = DateTime.Now; }
            return list;
        }

        public static string DefaultDeviceId(int flow)
        {
            try
            {
                var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IMMDevice dev;
                string id = null;
                if (en.GetDefaultAudioEndpoint(flow, 0, out dev) == 0 && dev != null) dev.GetId(out id);
                Marshal.ReleaseComObject(en);
                return id;
            }
            catch { return null; }
        }

        // Peak level of the default output, 0..1 (island bars).
        public static float Peak()
        {
            try
            {
                if (meter != null && unchecked(Environment.TickCount - meterAt) < 2000)
                {
                    float cachedPeak;
                    return meter.GetPeakValue(out cachedPeak) == 0 ? Math.Max(0f, Math.Min(1f, cachedPeak)) : 0f;
                }
                meter = null;
                var en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCom();
                IMMDevice dev;
                if (en.GetDefaultAudioEndpoint(0, 0, out dev) == 0 && dev != null)
                {
                    Guid iid = typeof(IAudioMeterInformation).GUID;
                    object o;
                    if (dev.Activate(ref iid, 1, IntPtr.Zero, out o) == 0 && o != null)
                    {
                        meter = o as IAudioMeterInformation;
                        meterAt = Environment.TickCount;
                    }
                }
                Marshal.ReleaseComObject(en);
                if (meter == null) return 0f;
                float peak;
                return meter.GetPeakValue(out peak) == 0 ? Math.Max(0f, Math.Min(1f, peak)) : 0f;
            }
            catch { return 0f; }
        }

        public static void ResetDevices()
        {
            endpoint = null;
            endpointId = null;
            endpointAt = 0;
            meter = null;
            outs = null; ins = null;
            outsAt = DateTime.MinValue; insAt = DateTime.MinValue;
        }

        // 0..1, or -1 if there is no output device.
        public static float Volume
        {
            get
            {
                try
                {
                    IAudioEndpointVolume e = Endpoint();
                    float level;
                    if (e != null && e.GetMasterVolumeLevelScalar(out level) == 0) return level;
                }
                catch { endpoint = null; }
                // Keep the slider honest when the endpoint object is stale but the Windows
                // master-volume path can still read the device.
                try
                {
                    float fallback;
                    bool muted;
                    if (MasterVol.Read(out fallback, out muted)) return fallback;
                }
                catch { }
                return -1;
            }
            set
            {
                SetVolume(value);
            }
        }

        public static bool Muted
        {
            get
            {
                try
                {
                    IAudioEndpointVolume e = Endpoint();
                    bool m;
                    if (e != null && e.GetMute(out m) == 0) return m;
                }
                catch { endpoint = null; }
                return false;
            }
            set
            {
                try
                {
                    IAudioEndpointVolume e = Endpoint();
                    Guid none = Guid.Empty;
                    if (e != null) e.SetMute(value, ref none);
                }
                catch { endpoint = null; }
            }
        }
    }
}
