using System;
using System.Diagnostics;
using System.Collections.Generic;

namespace VineDock {
    // Count the processes owning the windows in this row. A matching process name
    // alone does not establish ownership (in particular, browser helpers).
    internal sealed class AppUsage {
        internal long Bytes;
        internal double Percent;
        internal int Owners;
        internal bool Ready,WindowsChanged;
        sealed class Tick { internal long Born,Cpu,At; }
        readonly Dictionary<int,Tick> ticks=new Dictionary<int,Tick>();
        internal static double Fraction(long cpu,long elapsed,int cores){
            if(elapsed<=0 || cpu<0)return 0;
            return Math.Min(100,100.0*cpu/TimeSpan.TicksPerSecond*Stopwatch.Frequency/elapsed/Math.Max(1,cores));
        }
        internal static AppUsage Read(DockForm.AppRun row,AppUsage prior){
            var now=new AppUsage();
            var ids=new HashSet<uint>();
            foreach(var pair in row.Resident?row.ResidentSamples:row.Owners){
                uint actual;
                if(NativeMethods.GetWindowThreadProcessId(pair.Key,out actual)!=0 && actual==pair.Value){
                    ids.Add(actual);
                    if(NativeMethods.IsWindowVisible(pair.Key)==row.Resident)now.WindowsChanged=true;
                }else now.WindowsChanged=true;
            }
            if(row.Remaining!=null)ids.Add((uint)row.Remaining.Id);
            foreach(var pid in ids){
                try{
                    using(var proc=Process.GetProcessById((int)pid)){
                        long born=proc.StartTime.ToUniversalTime().Ticks;
                        if(row.Remaining!=null && born!=row.Remaining.Started)continue;
                        if(!string.Equals(Proc.Path(pid),row.Target,StringComparison.OrdinalIgnoreCase))continue;
                        var sample=new Tick{Born=born,Cpu=proc.TotalProcessorTime.Ticks,At=Stopwatch.GetTimestamp()};
                        long mem=proc.WorkingSet64;
                        if(proc.HasExited)continue;
                        now.Bytes+=mem;now.Owners++;
                        now.ticks[proc.Id]=sample;
                        Tick old;
                        if(prior!=null && prior.ticks.TryGetValue(proc.Id,out old) && old.Born==born){
                            now.Percent+=Fraction(sample.Cpu-old.Cpu,sample.At-old.At,Environment.ProcessorCount);
                        }
                    }
                }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            }
            now.Ready=now.Owners>0 && prior!=null && now.Owners==prior.Owners;
            if(now.Ready)foreach(var pair in now.ticks){
                Tick old;
                if(!prior.ticks.TryGetValue(pair.Key,out old)||old.Born!=pair.Value.Born)now.Ready=false;
            }
            if(row.Remaining!=null && now.Owners==0 && DockForm.IsSameInstance(row.Remaining)==false)
                now.WindowsChanged=true;
            return now;
        }
        internal static double Rank(AppUsage data,bool cpu){
            if(data==null || data.Owners==0 || (cpu && !data.Ready))return -1;
            return cpu?Math.Min(100,data.Percent):data.Bytes;
        }

        internal string OwnerLabel(){
            if(ticks.Count==0)return "尚无可核实的进程";
            var ids=new List<int>(ticks.Keys);
            ids.Sort();
            var visible=ids.GetRange(0,Math.Min(4,ids.Count));
            return "PID  "+string.Join("、",visible)+(ids.Count>4?"  等 "+ids.Count+" 个进程":"");
        }
        internal string Label(){
            if(Owners==0)return "暂无进程数据";
            double mb=Bytes/1048576d;
            return "CPU "+(Ready?Math.Min(100,Percent).ToString("0.0")+"%":"…")+"    ·    "+(mb>=1024?(mb/1024).ToString("0.00")+" GiB":mb.ToString("0")+" MiB");
        }
    }
}
