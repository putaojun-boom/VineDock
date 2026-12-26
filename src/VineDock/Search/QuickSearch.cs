using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.IO;

namespace VineDock
{
    // GB2312 level-one characters are ordered phonetically. Literal name search remains first.
    internal static class QuickSearch
    {
        static readonly int[] Starts={-20319,-20284,-19776,-19219,-18711,-18527,-18240,-17923,-17418,-16475,-16213,-15641,-15166,-14923,-14915,-14631,-14150,-14091,-13319,-12839,-12557,-11848,-11056};
        const string Letters="abcdefghjklmnopqrstwxyz";
        static readonly Encoding Chinese=Encoding.GetEncoding(936);
        static readonly Dictionary<string,string> keys=new Dictionary<string,string>();
        internal static string Initials(string name)
        {
            if(string.IsNullOrEmpty(name))return "";
            lock(keys){
                string value;
                if(keys.TryGetValue(name,out value)) return value;
                var text=new StringBuilder();
                foreach(char ch in name) {
                    if(ch<128) { if(char.IsLetterOrDigit(ch)) text.Append(char.ToLowerInvariant(ch));continue; }
                    var pair=Chinese.GetBytes(ch.ToString());
                    if(pair.Length!=2 || pair[1]<161)continue;
                    int code=pair[0]*256+pair[1]-65536;
                    if(code>-10247)continue;
                    for(int i=Starts.Length-1;i>=0;i--)if(code>=Starts[i]){text.Append(Letters[i]);break;}
                }
                if(keys.Count>=4096)keys.Clear();
                return keys[name]=text.ToString();
            }
        }
        internal static int Rank(string name,string input)
        {
            if(string.IsNullOrEmpty(name))return 4;
            if(name.StartsWith(input,StringComparison.CurrentCultureIgnoreCase))return 0;
            if(name.IndexOf(" "+input,StringComparison.CurrentCultureIgnoreCase)>=0)return 1;
            if(name.IndexOf(input,StringComparison.CurrentCultureIgnoreCase)>=0)return 2;
            if(input.Length>=2 && input[0]<128 && Initials(name).IndexOf(input,StringComparison.OrdinalIgnoreCase)>=0)return 3;
            return 4;
        }
        internal static string Section(string query)
        {
            switch(query.Trim().ToLowerInvariant()){
                case "设置":case "sz":case "通用设置":return "general";
                case "外观":case "wg":case "主题":case "zt":return "appearance";
                case "程序坞":case "cxw":return "dock";
                case "灵动岛":case "ldd":return "island";
                case "小组件":case "xzj":return "widgets";
                case "菜单栏":case "cdl":return "menubar";
                case "控制中心":case "kzzx":return "controls";
                case "备份":case "性能监控":case "bf":return "backup";
                default:return null;
            }
        }
        static readonly Dictionary<string,decimal> rates=new Dictionary<string,decimal>(StringComparer.OrdinalIgnoreCase){
            {"mm",1},{"cm",10},{"m",1000},{"km",1000000},{"in",25.4m},{"ft",304.8m},
            {"g",1},{"kg",1000},{"t",1000000},{"b",1},{"kb",1024},{"mb",1048576},{"gb",1073741824},
            {"s",1},{"min",60},{"h",3600}
        };
        static int Family(string key){
            if(key=="g"||key=="kg"||key=="t")return 1;
            if(key.EndsWith("b"))return 2;
            if(key=="s"||key=="min"||key=="h")return 3;
            return 0;
        }
        internal static string Answer(string input)
        {
            if(string.IsNullOrWhiteSpace(input)||input.Length>80)return null;
            string expr=input.Trim().ToLowerInvariant().TrimStart('=').Replace('×','*').Replace('÷','/');
            try{
                var unit=Regex.Match(expr,@"^(\d+(?:\.\d+)?)\s*([a-z]+)\s*(?:转|到|to|=|→)\s*([a-z]+)$");
                if(unit.Success){
                    string a=unit.Groups[2].Value,b=unit.Groups[3].Value;
                    if(!rates.ContainsKey(a)||!rates.ContainsKey(b)||Family(a)!=Family(b))return null;
                    decimal result=decimal.Parse(unit.Groups[1].Value,CultureInfo.InvariantCulture)*rates[a]/rates[b];
                    return result.ToString("0.########",CultureInfo.InvariantCulture)+" "+(Family(b)==2?b.ToUpperInvariant():b);
                }
                if(!Regex.IsMatch(expr,@"^[0-9 .+*/()-]+$") || !Regex.IsMatch(expr,@"\d\s*[-+*/]"))return null;
                // Only arithmetic tokens are admitted. No names, code or user-defined functions.
                using(var table=new System.Data.DataTable()){
                    table.Locale=CultureInfo.InvariantCulture;
                    object value=table.Compute(expr,"");
                    return Convert.ToDecimal(value,CultureInfo.InvariantCulture).ToString("0.########",CultureInfo.InvariantCulture);
                }
            } catch(Exception){return null;}
        }
    }
}
