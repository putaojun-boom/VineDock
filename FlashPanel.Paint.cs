using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using VineWidget;

namespace VineDock {
    internal sealed partial class FlashPanel {
        float scale;
        Color ink,sub,rule,accent,shade,highlight;
        bool light;
        readonly Dictionary<int,Font> fonts=new Dictionary<int,Font>();
        readonly List<KeyValuePair<Rectangle,int>> buttons=new List<KeyValuePair<Rectangle,int>>();
        [DllImport("shcore.dll")]static extern int GetDpiForMonitor(IntPtr h,int mode,out uint x,out uint y);
        [DllImport("user32.dll")]static extern IntPtr MonitorFromPoint(Point pt,int fallback);
        int U(float v){return (int)Math.Round(v*scale);}
        Color Blend(Color a,Color b,int t){
            return Color.FromArgb((a.R*(100-t)+b.R*t)/100,(a.G*(100-t)+b.G*t)/100,(a.B*(100-t)+b.B*t)/100);
        }
        void Configure(Rectangle area){
            var theme=Themes.Get(SetUi.ThemeSetting());
            light=theme.Light;
            ink=light?Color.FromArgb(25,36,53):Color.FromArgb(243,247,250);
            sub=light?Color.FromArgb(91,106,124):Color.FromArgb(161,176,192);
            BackColor=Blend(light?Color.White:Color.FromArgb(16,21,30),theme.Window,30);
            var hue=Appearance.Accent(theme.Accent);
            accent=Blend(hue,light?Color.Black:Color.White,light?33:30);
            shade=Blend(BackColor,ink,light?5:6);rule=Blend(BackColor,ink,12);
            highlight=Blend(BackColor,hue,light?14:18);
            float factor=1;
            try{uint x,y;if(GetDpiForMonitor(MonitorFromPoint(Cursor.Position,2),0,out x,out y)==0)factor=x/96f;}catch{}
            scale=Math.Min(factor,Math.Min((area.Width-32)/630f,(area.Height-48)/365f));
            scale=Math.Max(.65f,scale);
            capacity=Math.Min(6,Math.Max(3,(int)(((area.Height-54)/scale-181)/61)));
            int w=Math.Min(area.Width-28,U(728)),h=U(180+61*capacity);
            ClientSize=new Size(w,h);
            Location=new Point(area.Left+(area.Width-w)/2,area.Top+(int)((area.Height-h)*.36));
            maxRows=capacity;FitRows();
        }
        int maxRows;
        void FitRows(){
            capacity=Math.Min(maxRows,Math.Max(rows.Count,rows.Count==0?3:2));
            int height=U(180+61*capacity);
            if(Region!=null && Height==height)return;
            Height=height;
            using(var path=Ink.Round(new RectangleF(0,0,Width,height),U(20)))Region=new Region(path);
            Invalidate();
        }
        Font Face(int px,bool bold){
            int key=bold?-px:px;
            Font f;
            if(!fonts.TryGetValue(key,out f))fonts[key]=f=new Font("Microsoft YaHei UI",U(px),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            return f;
        }
        void LabelText(Graphics g,string text,Rectangle r,Color c,int px,bool bold=false,bool center=false,bool right=false){
            if(r.Width<=0 || string.IsNullOrEmpty(text))return;
            var flags=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|
                TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.PreserveGraphicsClipping;
            if(center)flags|=TextFormatFlags.HorizontalCenter;
            if(right)flags|=TextFormatFlags.Right;
            TextRenderer.DrawText(g,text,Face(px,bold),r,c,flags);
        }
        void Box(Graphics g,Rectangle r,int radius,Color c){
            using(var b=new SolidBrush(c))Ink.FillRound(g,b,r,U(radius));
        }
        void Line(Graphics g,int y){
            using(var p=new Pen(rule))g.DrawLine(p,U(21),y,Width-U(21),y);
        }
        void ButtonAt(Graphics g,Rectangle r,int cmd,string title,bool solid){
            buttons.Add(new KeyValuePair<Rectangle,int>(r,cmd));
            Box(g,r,7,solid?highlight:shade);
            LabelText(g,title,r,solid?accent:sub,12,true,true);
        }
        Rectangle Row(int number){return new Rectangle(U(12),U(119+number*61),Width-U(24),U(57));}
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            buttons.Clear();
            using(var border=Ink.Round(new RectangleF(1,1,Width-2,Height-2),U(20)))
            using(var p=new Pen(rule,Math.Max(1,U(1))))g.DrawPath(p,border);
            using(var p=new Pen(accent,2.3f*scale)){
                p.StartCap=p.EndCap=LineCap.Round;
                g.DrawEllipse(p,U(25),U(24),U(17),U(17));g.DrawLine(p,U(40),U(39),U(46),U(45));
            }
            ButtonAt(g,new Rectangle(Width-U(68),U(22),U(44),U(26)),10,"Esc",false);
            Line(g,U(68));
            if(partner!=null){
                ButtonAt(g,new Rectangle(U(17),U(78),U(78),U(30)),21,"取消配对",false);
                int ratioStart=Width-U(250);
                int labelW=Math.Max(U(80),ratioStart-U(104));
                string rightName=Selected!=null && Selected.Kind==1?Selected.Name:"选择窗口";
                LabelText(g,"左 "+partner.Name+"   →   右 "+rightName,new Rectangle(U(103),U(78),labelW,U(30)),accent,13,true);
                for(int k=0;k<3;k++){
                    int val=50+k*10;var r=new Rectangle(ratioStart+k*U(50),U(78),U(46),U(30));
                    if(split==val)Box(g,r,8,highlight);
                    LabelText(g,val==50?"50/50":val==60?"60/40":"70/30",r,split==val?accent:sub,11,true,true);
                    buttons.Add(new KeyValuePair<Rectangle,int>(r,31+k));
                }
                ButtonAt(g,new Rectangle(Width-U(92),U(78),U(74),U(30)),34,swapped?"已交换":"交换",swapped);
                int pw=Width-U(34),px=U(17),py=U(110),ph=U(4);
                Box(g,new Rectangle(px,py,pw,ph),2,shade);
                int lw=Math.Max(1,Math.Min(pw-1,(int)Math.Round(pw*split/100.0)));
                Box(g,new Rectangle(px,py,lw,ph),2,accent);
            }else for(int i=0;i<5;i++){
                var r=new Rectangle(U(15+i*67),U(78),U(60),U(30));
                if (category==i)Box(g,r,9,highlight);
                LabelText(g,FlashSearch.Names[i],r,i==category?accent:sub,14,i==category,true);
                buttons.Add(new KeyValuePair<Rectangle,int>(r,20+i));
            }
            string count=loading?"正在查找文件…":rows.Count==0?"":(selected+1)+"  /  "+rows.Count;
            if(category==3 && partner==null){
                int sx=U(344);
                int[] widths={U(54),U(78),U(70)};
                for(int k=0;k<3;k++){
                    var r=new Rectangle(sx,U(79),widths[k],U(28));
                    ButtonAt(g,r,40+k,FlashDocs.ScopeNames[k],docScope==k);
                    sx+=widths[k]+U(4);
                }
            } else
                LabelText(g,count,new Rectangle(Width-U(215),U(79),U(190),U(28)),sub,12,false,false,true);
            int n=Math.Min(capacity,rows.Count-first);
            for(int i=0;i<n;i++){
                var r=Row(i);int index=first+i;
                var it=rows[index];
                bool active=selected==index;
                if(active || hot==index)Box(g,r,11,active?highlight:shade);
                int y=r.Y;
                if(active)Box(g,new Rectangle(r.X+U(2),y+U(17),U(3),U(23)),2,accent);
                var dest=new Rectangle(U(28),y+U(11),U(35),U(35));
                Bitmap icon;
                if(it.Target!=null && icons.TryGetValue(it.Target,out icon))g.DrawImage(icon,dest);
                else {
                    Color c=it.Kind==1?accent:it.Kind==2?(light?Color.FromArgb(103,82,171):Color.FromArgb(183,162,250)):
                        it.Kind==3?(light?Color.FromArgb(151,91,11):Color.FromArgb(245,192,112)):accent;
                    Box(g,dest,10,Blend(active?highlight:BackColor,c,13));
                    Glyph.Draw(g,it.Symbol,Rectangle.Inflate(dest,-U(8),-U(8)),c,Math.Max(1.4f,1.6f*scale));
                }
                int x=U(78),w=Width-U(210);
                bool calc=it.Kind==4 && it.Target.StartsWith("=");
                LabelText(g,it.Name,new Rectangle(x,y+U(6),w,U(24)),ink,15,active);
                LabelText(g,calc?"按回车复制结果":it.Detail,new Rectangle(x,y+U(30),w,U(20)),sub,12);
                LabelText(g,it.Favorite?"已固定":calc?"计算":FlashSearch.Names[it.Kind],
                    new Rectangle(Width-U(124),y,U(89),r.Height),active?accent:sub,12,false,false,true);
            }
            if(rows.Count==0){
                int mid = U(115+capacity*30);
                LabelText(g,partner!=null?"没有其他匹配的窗口":loading?"正在查找…":category==3 && input.Text.Length==0?"输入文件名开始查找":"没有匹配的结果",new Rectangle(0,mid-U(36),Width,U(34)),ink,18,true,true);
                LabelText(g,category==3?"使用 Everything 或 Windows 文件索引":"试试拼音首字母，或按 Tab 切换分类",new Rectangle(0,mid,Width,U(28)),sub,13,false,true);
            }
            if(rows.Count>capacity){
                int lane=U(capacity*61-5),h=Math.Max(U(14),lane*capacity/rows.Count);
                Box(g,new Rectangle(Width-U(8),U(119)+(lane-h)*first/MaxFirst,Math.Max(2,U(3)),h),1,Blend(BackColor,sub,55));
            }
            int bottom=Height-U(54);
            Line(g,bottom);
            var pick=Selected;
            int right=Width-U(22);
            if(pick!=null){
                string main=partner!=null?"配对":pick.Kind==1?"切换":pick.Kind==4?(pick.Target.StartsWith("=")?"复制":"执行"):"打开";
                right-=U(92);ButtonAt(g,new Rectangle(right,bottom+U(11),U(92),U(31)),0,main+"  Enter",true);
                if(pick.Kind==1 && partner!=null){
                    right-=U(122);
                    ButtonAt(g,new Rectangle(right,bottom+U(11),U(114),U(31)),9,"保存组合  Ctrl S",false);
                }else if(pick.Kind==1 && partner==null){
                    right-=U(77);
                    ButtonAt(g,new Rectangle(right,bottom+U(11),U(69),U(31)),6,"配对",true);
                    for(int i=3;i>=1;i--){
                        right-=U(107);
                        ButtonAt(g,new Rectangle(right,bottom+U(11),U(99),U(31)),i,new[]{"","左半","右半","居中"}[i]+"  Ctrl "+i,false);
                    }
                }else if(pick.Kind==3){
                    right-=U(133);ButtonAt(g,new Rectangle(right,bottom+U(11),U(125),U(31)),5,"定位  Ctrl Enter",false);
                    right-=U(103);ButtonAt(g,new Rectangle(right,bottom+U(11),U(95),U(31)),4,"预览  Alt P",false);
                    right-=U(125);ButtonAt(g,new Rectangle(right,bottom+U(11),U(117),U(31)),8,"收纳  Ctrl D",false);
                }
            }
            int textX=U(26);
            if(status.Length==0 && !arranging && partner==null && FlashWindow.CanUndo){
                var undoRect=new Rectangle(textX,bottom+U(11),U(86),U(31));
                ButtonAt(g,undoRect,7,"撤销排列",false);
                textX=undoRect.Right+U(8);
            }
            string hint=status.Length>0?status:arranging?"正在排列…":
                partner!=null?"Enter 排列 · Ctrl S 保存组合 · 点击比例或交换":
                FlashWindow.CanUndo?(input.Text.Length==0?"Ctrl Z  撤销排列":"Ctrl Z  撤销文字"):"↑ ↓  选择     Tab  分类";
            LabelText(g,hint,new Rectangle(textX,bottom,Math.Max(U(20),right-textX-U(8)),U(53)),status.Length>0?accent:sub,12);
        }
        int HitRow(Point pt){
            for(int j=0;j<capacity && first+j<rows.Count;j++)if(Row(j).Contains(pt))return first+j;
            return -1;
        }
        protected override void OnMouseMove(MouseEventArgs e){
            int i=HitRow(e.Location);
            if(i!=hot){hot=i;Invalidate();}
            Cursor=i>=0 || buttons.Exists(p=>p.Key.Contains(e.Location))?Cursors.Hand:Cursors.Default;
        }
        protected override void OnMouseLeave(EventArgs e){hot=-1;Invalidate();}
        protected override void OnMouseWheel(MouseEventArgs e){
            if(e.Delta!=0)MoveSelection(selected-Math.Sign(e.Delta),true);
        }
        protected override void OnMouseClick(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            foreach(var action in buttons)if(action.Key.Contains(e.Location)){
                int cmd=action.Value;
                if(cmd>=31 && cmd<=34){
                    if(partner!=null){
                        if(cmd==34)swapped=!swapped;
                        else split=cmd==31?50:cmd==32?60:70;
                        status="";Invalidate();
                    }
                    return;
                }
                if(cmd==9){PromptSave();return;}
                if(cmd>=40 && cmd<=42){ChangeDocScope(cmd-40);return;}
                if(cmd>=20)ChangeCategory(cmd-20);
                else if(cmd==10)Close();
                else Execute(cmd);
                return;
            }
            int index=HitRow(e.Location);
            if(index>=0){MoveSelection(index,true);Execute(0);}
            else input.Focus();
        }
    }
}