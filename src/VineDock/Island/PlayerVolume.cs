// Player scope, grouping and volume gestures follow Daozai's music_volume.rs.
// Copyright (c) 2026 小唐的Token and Daozai contributors. MIT, see LICENSE-Daozai.txt.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Enumerator = VineDock.Audio.MMDeviceEnumeratorCom;
using IEnum = VineDock.Audio.IMMDeviceEnumerator;
using IDev = VineDock.Audio.IMMDevice;
using System.Text;
using System.Threading.Tasks;

namespace VineDock
{
    static partial class AppVolume
    {
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr process);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int GetApplicationUserModelId(IntPtr process, ref uint length, StringBuilder value);

        internal static string PlayerName(string source)
        {
            if (string.IsNullOrWhiteSpace(source) || source.IndexOfAny(new[]{'/','\\','!'}) >= 0) return null;
            string key=source.ToLowerInvariant();
            switch (key)
            {
                case "tencent.qqmusic": case "qqmusic": return "qqmusic";
                case "网易云音乐": case "cloudmusic": return "cloudmusic";
                case "汽水音乐": return "sodamusic";
                case "kugou": case "kwmusic": case "spotify": case "foobar2000": case "aimp": return key;
                default: return key.Length>4 && key.EndsWith(".exe",StringComparison.Ordinal) ? key.Substring(0,key.Length-4) : null;
            }
        }

        static bool Matches(string source,string exe,uint pid)
        {
            if (pid==0) return false;
            if (exe!=null) return string.Equals(Proc.WindowName(pid),exe,StringComparison.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(source) || !source.Contains("!")) return false;
            IntPtr process=OpenProcess(0x1000,false,pid);
            if (process==IntPtr.Zero) return false;
            try
            {
                uint size=512;
                var name=new StringBuilder((int)size);
                return GetApplicationUserModelId(process,ref size,name)==0 &&
                    string.Equals(name.ToString(),source,StringComparison.OrdinalIgnoreCase);
            }
            finally { CloseHandle(process); }
        }

        // Keep COM access on a worker. A session may be inactive while the song is paused.
        static List<ISimpleAudioVolumeCom> PlayerSessions(string source)
        {
            var result=new List<ISimpleAudioVolumeCom>();
            string exe=PlayerName(source);
            if (string.IsNullOrEmpty(source) || (exe==null && !source.Contains("!"))) return result;
            var en=(IEnum)new Enumerator();
            Audio.IMMDeviceCollection devices;
            uint count;
            if (en.EnumAudioEndpoints(0,1,out devices)!=0 || devices.GetCount(out count)!=0) return result;
            Guid iid=typeof(IMgr2).GUID;
            for (uint d=0;d<count;d++)
            {
                IDev device; object manager; ISessEnum sessions; int total;
                if (devices.Item(d,out device)!=0 || device.Activate(ref iid,23,IntPtr.Zero,out manager)!=0 ||
                    ((IMgr2)manager).GetSessionEnumerator(out sessions)!=0 || sessions.GetCount(out total)!=0) continue;
                for (int i=0;i<total;i++)
                {
                    ISessCtl2 control; int state; uint pid;
                    if (sessions.GetSession(i,out control)!=0 || control.GetState(out state)!=0 || state==2 ||
                        control.IsSystemSoundsSession()==0 || control.GetProcessId(out pid)!=0 || !Matches(source,exe,pid)) continue;
                    var v=control as ISimpleAudioVolumeCom;
                    if (v!=null) result.Add(v);
                }
            }
            return result;
        }

        internal sealed class MusicLevel
        {
            public float Level;
            public bool Muted;
        }
        internal static MusicLevel PlayerLevel(string source,float? level,bool? mute,Func<bool> valid)
        {
            var controls=PlayerSessions(source);
            MusicLevel result=null;
            foreach (var volume in controls)
            {
                if (!valid()) return null;
                Guid context=Guid.Empty;
                if (level.HasValue)
                {
                    if (volume.SetMasterVolume(Math.Max(0,Math.Min(1,level.Value)),ref context)!=0) continue;
                    if (!mute.HasValue) mute=false;
                }
                if (mute.HasValue && valid()) volume.SetMute(mute.Value,ref context);
                float actual; bool quiet;
                if (volume.GetMasterVolume(out actual)!=0 || volume.GetMute(out quiet)!=0) continue;
                if (result==null) result=new MusicLevel { Muted=true };
                result.Level=Math.Max(result.Level,actual);
                result.Muted&=quiet;
            }
            return result;
        }
    }

    sealed partial class IslandForm
    {
        bool volumeReady, volumeBusy, volumeDirty;
        volatile int volumeGeneration;
        int? volumeReadTick;
        float? pendingLevel;
        bool? pendingMute;

        void ResetPlayerVolume()
        {
            ++volumeGeneration;
            if (volumeDrag && Capture) Capture=false;
            volumeReady=volumeOpen=volumeDrag=volumeDirty=mutedNow=false;
            volumeReadTick=null;
            pendingLevel=null;pendingMute=null;
        }

        void PollPlayerVolume()
        {
            if (volumeBusy || !HasMedia || GamePaused || !IsHandleCreated || IsDisposed) return;
            int now=Environment.TickCount;
            if (!volumeDirty && (!expanded || toolPage!=0 || DeskMode || volumeDrag ||
                !TimerDue(now,volumeReadTick,volumeOpen?500:1050))) return;
            volumeBusy=true; volumeReadTick=now;
            string source=media.Source;
            int generation=volumeGeneration;
            float? next=pendingLevel;
            bool? mute=pendingMute;
            pendingLevel=null;pendingMute=null;
            volumeDirty=false;
            Task.Run(delegate
            {
                AppVolume.MusicLevel snapshot=null;
                try
                {
                    snapshot=AppVolume.PlayerLevel(source,next,mute,
                        ()=>generation==volumeGeneration && unchecked((uint)(Environment.TickCount-now))<850);
                }
                catch (COMException) { }
                catch (Exception ex) { Program.Log(ex); }
                try
                {
                    if (IsDisposed || !IsHandleCreated) return;
                    BeginInvoke((Action)delegate
                    {
                        volumeBusy=false;
                        if (IsDisposed || generation!=volumeGeneration || media==null || source!=media.Source) return;
                        if (volumeDirty) { PollPlayerVolume(); return; }
                        bool ready=snapshot!=null;
                        bool changed=ready!=volumeReady || (ready && (mutedNow!=snapshot.Muted || Math.Abs(volumeLevel-snapshot.Level)>.001f));
                        volumeReady=ready;
                        if (!ready) volumeOpen=volumeDrag=mutedNow=false;
                        else { volumeLevel=snapshot.Level; mutedNow=snapshot.Muted; }
                        if (changed && expanded && !GamePaused) Redraw();
                    });
                }
                catch (InvalidOperationException) { }
            });
        }

        void ChangePlayerVolume(float value)
        {
            if (!volumeReady || !HasMedia) return;
            float next=Math.Max(0,Math.Min(1,value));
            if (!mutedNow && Math.Abs(next-volumeLevel)<.001f) return;
            volumeLevel=next; mutedNow=false;
            pendingLevel=next; pendingMute=false;
            volumeDirty=true;
            PollPlayerVolume(); Redraw();
        }

        void ToggleMute()
        {
            if (!volumeReady || !HasMedia) return;
            pendingMute=mutedNow=!mutedNow;
            volumeDirty=true;
            PollPlayerVolume(); Redraw();
        }
    }
}

