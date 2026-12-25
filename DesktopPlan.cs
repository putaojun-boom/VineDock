using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Text.RegularExpressions;
using System.Globalization;
namespace VineDock
{
    internal static class DesktopPlan
    {
        const string Header="# VineDock layout 1";
        static readonly string[] Keys={"clock-24h","clock-seconds","clock-date","clock-flip-only","visible","order","corner","scale","opacity","card-radius","free-layout"};
        internal static bool Allowed(string key,string val)
        {
            if(val==null || val.Length>1024 || val.Any(char.IsControl))return false;
            if(key=="visible" || key=="order")return Regex.IsMatch(val,@"^[a-zA-Z0-9_,-]*$");
            if(key=="corner")return new[]{"tl","tr","bl","br"}.Contains(val);
            if(key=="scale" || key=="opacity" || key=="card-radius"){
                double n;
                if(!double.TryParse(val,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n))return false;
                return key=="scale"?n>=.5 && n<=3:key=="opacity"?n>=.15 && n<=1:n>=0 && n<=100;
            }
            if(Keys.Contains(key))return val=="0" || val=="1";
            if(!Regex.IsMatch(key,@"^card-(pos|size)-[a-zA-Z0-9_-]{1,64}$")) return false;
            string[] pair=val.Split((char)44);
            if(pair.Length!=2)return false;
            foreach(string token in pair){
                double n;
                if(!double.TryParse(token,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n)
                    || double.IsNaN(n) || Math.Abs(n)>32768 || (key.StartsWith("card-size-") && (n<12 || n>8192)))return false;
            }
            return true;
        }
        internal static Dictionary<string,string> Read(string[] lines,bool strict)
        {
            var result=new Dictionary<string,string>();
            foreach(string line in lines){
                int i=line.IndexOf((char)61);
                if(i<1 || !Allowed(line.Substring(0,i),line.Substring(i+1))) {
                    if(strict)throw new InvalidDataException("含有不支持的布局字段。");
                    continue;
                }
                result.Add(line.Substring(0,i),line.Substring(i+1));
            }
            if(result.Count==0)throw new InvalidDataException("没有可用的布局。");
            return result;
        }
        internal static void Transfer(Form owner,bool import)
        {
            try {
                using(FileDialog dialog=import?(FileDialog)new OpenFileDialog():new SaveFileDialog()){
                    dialog.Filter="VineDock 组件布局|*.vinedock";
                    if(!import) dialog.FileName="桌面布局.vinedock";
                    if(dialog.ShowDialog(owner)!=DialogResult.OK)return;
                    string file=VineWidget.Config.FilePath;
                    var original=File.ReadAllLines(file);
                    if(!import){
                        var plan=Read(original,false);
                        File.WriteAllLines(dialog.FileName,new[]{Header}.Concat(plan.Select(p=>p.Key+"="+p.Value)).ToArray(),Encoding.UTF8);
                        return;
                    }
                    if(new FileInfo(dialog.FileName).Length>65536)throw new InvalidDataException();
                    var lines=File.ReadAllLines(dialog.FileName,new UTF8Encoding(false,true));
                    if(lines.FirstOrDefault()!=Header)throw new InvalidDataException();
                    var values=Read(lines.Skip(1).ToArray(),true);
                    if(MessageBox.Show(owner,"将替换 "+values.Count+" 项组件选项并重启。当前布局将备份为 widgets.txt.bak。","导入布局",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
                    var merged=original.Where(line=>!values.ContainsKey(line.Split((char)61)[0])).Concat(values.Select(p=>p.Key+"="+p.Value));
                    VineWidget.Config.WriteAtomic(file,string.Join(Environment.NewLine,merged.ToArray())+Environment.NewLine);
                    VineWidget.Config.Load();
                    SetUi.RestartApp();
                }
            } catch(Exception ex){MessageBox.Show(owner,ex.Message,"布局读写失败");}
        }
    }
}
