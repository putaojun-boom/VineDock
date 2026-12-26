// Default output device's master volume and mute (used by the menu bar and audio panel).
using System;
using System.Runtime.InteropServices;
using Enumerator = VineDock.Audio.MMDeviceEnumeratorCom;
using IEnum = VineDock.Audio.IMMDeviceEnumerator;
using IDev = VineDock.Audio.IMMDevice;

namespace VineDock
{
    static class MasterVol
    {
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEndpointVol
        {
            [PreserveSig] int RegisterControlChangeNotify(IntPtr p);
            [PreserveSig] int UnregisterControlChangeNotify(IntPtr p);
            [PreserveSig] int GetChannelCount(out uint n);
            [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid ctx);
            [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
            [PreserveSig] int GetMasterVolumeLevel(out float db);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
            [PreserveSig] int SetChannelVolumeLevel(uint ch, float db, ref Guid ctx);
            [PreserveSig] int SetChannelVolumeLevelScalar(uint ch, float level, ref Guid ctx);
            [PreserveSig] int GetChannelVolumeLevel(uint ch, out float db);
            [PreserveSig] int GetChannelVolumeLevelScalar(uint ch, out float level);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
            [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMeter { [PreserveSig] int GetPeakValue(out float peak); }
        static IMeter meter;
        static DateTime refreshMeter;
        public static float OutputPeak()
        {
            try {
                if(DateTime.UtcNow>=refreshMeter){
                    refreshMeter=DateTime.UtcNow.AddSeconds(10);
                    meter=null;
                    IDev dev;
                    var en=(IEnum)new Enumerator();
                    if(en.GetDefaultAudioEndpoint(0,0,out dev)!=0||dev==null)return -1;
                    Guid iid=typeof(IMeter).GUID;
                    object obj;
                    if(dev.Activate(ref iid,23,IntPtr.Zero,out obj)==0)meter=(IMeter)obj;
                }
                float value;
                if(meter!=null&&meter.GetPeakValue(out value)==0)return Math.Min(1f,Math.Max(0f,value));
            }catch{meter=null;}
            return -1;
        }
        static IEndpointVol ep;
        static DateTime fetched = DateTime.MinValue;

        public static bool Read(out float level, out bool muted)
        {
            level = 0; muted = false;
            try
            {
                if (ep == null || (DateTime.Now - fetched).TotalSeconds > 10)
                {
                    ep = null;
                    var en = (IEnum)new Enumerator();
                    IDev dev;
                    // eConsole is the role the Windows volume flyout and Sound settings use.
                    if (en.GetDefaultAudioEndpoint(0, 0, out dev) != 0 || dev == null) return false;
                    Guid iid = typeof(IEndpointVol).GUID;
                    object o;
                    if (dev.Activate(ref iid, 23, IntPtr.Zero, out o) != 0) return false;
                    ep = (IEndpointVol)o;
                    fetched = DateTime.Now;
                }
                if (ep.GetMasterVolumeLevelScalar(out level) != 0) { ep = null; return false; }
                ep.GetMute(out muted);
                return true;
            }
            catch { ep = null; return false; }
        }

        // Follow a newly selected default output endpoint.
        public static void Reset()
        {
            ep = null;
            refreshMeter=DateTime.MinValue;
            fetched = DateTime.MinValue;
        }

        public static bool SetLevel(float level)
        {
            try
            {
                float old; bool muted;
                if (!Read(out old, out muted) || ep == null) return false;
                Guid ctx = Guid.Empty;
                if (muted) ep.SetMute(false, ref ctx);
                int hr = ep.SetMasterVolumeLevelScalar(Math.Max(0f, Math.Min(1f, level)), ref ctx);
                refreshMeter=DateTime.MinValue;
            fetched = DateTime.MinValue;
                return hr == 0;
            }
            catch { ep = null; return false; }
        }
    }
}
