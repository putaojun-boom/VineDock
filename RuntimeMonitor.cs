using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineDock
{
    internal static class RuntimeStats
    {
        internal sealed class Samples {
            readonly double[] values=new double[120];
            public int Count,Slow;
            public double Glass,Paint,Submit;
            public void Push(double glass,double paint,double submit) {
                double total=glass+paint+submit;
                if(total>=24) Slow++;
                values[Count++%values.Length]=total;
                Glass=glass;Paint=paint;Submit=submit;
            }
            public double P95 {
                get {
                    int n=Math.Min(Count,values.Length);
                    return n==0?0:values.Take(n).OrderBy(v=>v).ElementAt((int)Math.Ceiling(n*.95)-1);
                }
            }
        }
        static readonly Dictionary<string,Samples> cards=new Dictionary<string,Samples>();
        static int requests;
        internal static void Network(){System.Threading.Interlocked.Increment(ref requests);}
        internal static void Record(string id,double glass,double paint,double submit){
            lock(cards){
                Samples data;
                if(!cards.TryGetValue(id,out data))cards[id]=data=new Samples();
                data.Push(glass,paint,submit);
            }
        }
        public static string[] Lines(){
            var lines=new List<string>();
            lock(cards)foreach(var pair in cards.OrderBy(x=>x.Key)){
                var def=VineWidget.Catalog.ById(pair.Key);
                var d=pair.Value;
                lines.Add(string.Format("{0}   P95  {1:F2} ms    慢帧 {2}/{3}\r\n    背景 {4:F2}     绘制 {5:F2}     提交 {6:F2} ms",def==null?pair.Key:def.Name,d.P95,d.Slow,d.Count,d.Glass,d.Paint,d.Submit));
            }
            lines.Add("热榜请求 "+requests+" 次    ·    游戏模式 "+(GameMode.On?"运行中":"待机"));
            return lines.ToArray();
        }
    }

    sealed class RuntimeMonitor:Form
    {
        [DllImport("user32.dll")]static extern int GetGuiResources(IntPtr p,int kind);
        readonly Timer timer=new Timer{Interval=2000};
        readonly Dictionary<int,double> cpu=new Dictionary<int,double>();
        readonly Stopwatch span=Stopwatch.StartNew();
        readonly TextBox report=new TextBox();
        public RuntimeMonitor(){
            Text="VineDock  ·  性能监控";StartPosition=FormStartPosition.CenterParent;
            bool light=VineWidget.Themes.Get(SetUi.ThemeSetting()).Light;
            BackColor=light?Color.FromArgb(245,248,251):Color.FromArgb(19,25,35);
            ForeColor=light?Color.FromArgb(22,36,52):Color.WhiteSmoke;
            Font=Typography.Text(10f);
            ClientSize=new Size(Math.Min(780,Font.Height*32),Math.Min(Screen.FromPoint(Cursor.Position).WorkingArea.Height-120,Font.Height*30));
            Padding=new Padding(20);
            var head=new Label{Text="实时资源    /    每 2 秒采样",Dock=DockStyle.Top,Height=Font.Height*2,Font=Typography.Text(13f)};
            var footer=new Panel{Dock=DockStyle.Bottom,Height=Font.Height*2+10};
            var export=new Button{Text="导出当前报告",Dock=DockStyle.Right,Width=Font.Height*8,FlatStyle=FlatStyle.Flat};
            export.Click+=delegate{
                using(var file=new SaveFileDialog{FileName="VineDock-performance.txt",Filter="文本文件|*.txt"}){
                    if(file.ShowDialog(this)==DialogResult.OK)try{System.IO.File.WriteAllText(file.FileName,Application.ProductVersion+"   "+DateTime.Now+"\r\n"+report.Text);}
                    catch(Exception ex){MessageBox.Show(this,ex.Message,Text);}
                }
            };
            footer.Controls.Add(export);
            report.ReadOnly=true;report.Multiline=true;report.ScrollBars=ScrollBars.Vertical;
            report.BorderStyle=BorderStyle.None;report.Dock=DockStyle.Fill;report.ForeColor=ForeColor;report.BackColor=BackColor;report.Font=Font;
            Controls.Add(report);Controls.Add(head);Controls.Add(footer);
            timer.Tick+=delegate{RefreshReport();};
            Shown+=delegate{RefreshReport();timer.Start();};
            FormClosed+=delegate{timer.Dispose();};
        }
        void RefreshReport(){
            double dt=span.Elapsed.TotalSeconds;span.Restart();
            var entries=new List<string>();
            foreach(string name in new[]{"VineDock","VineIsland","VineDockRecovery"})
                foreach(var p in Process.GetProcessesByName(name))using(p)try{
                    if(!string.Equals(System.IO.Path.GetDirectoryName(p.MainModule.FileName),AppPaths.ExeDir.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))continue;
                    double now=p.TotalProcessorTime.TotalSeconds,prev;
                    string load=cpu.TryGetValue(p.Id,out prev)&&dt>0?Math.Max(0,(now-prev)*100/dt/Environment.ProcessorCount).ToString("F2")+"%":"采样中";
                    cpu[p.Id]=now;
                    entries.Add(string.Format("{0}     CPU {1}    私有内存 {2:F1} MB    GDI {3}",name,load,p.PrivateMemorySize64/1048576d,GetGuiResources(p.Handle,0)));
                }catch(Exception){entries.Add(name+"   暂无采样");}
            entries.Add("\r\n组件耗时    /    最近 120 帧的 P95 和最新一帧分项");
            entries.Add("慢帧按本次运行中 ≥ 24 ms 的次数统计\r\n");
            entries.AddRange(RuntimeStats.Lines());
            string current=string.Join("\r\n",entries);
            if(report.SelectionLength==0 && current!=report.Text) report.Text=current;
        }
    }
}
