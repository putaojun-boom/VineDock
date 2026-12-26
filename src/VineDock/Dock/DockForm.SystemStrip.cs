using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VineDock
{
    sealed partial class DockForm
    {

        // Freeze visibility on the item, so drawing and input always use the same layout
        // even if configuration changes while the pointer is down.
        internal const string DesktopTileKey = "dock-show-desktop";
        static readonly VineWidget.GlyphKind[] StripGlyphs = {
            VineWidget.GlyphKind.Camera, VineWidget.GlyphKind.Record,
            VineWidget.GlyphKind.Widgets, VineWidget.GlyphKind.Gamepad,
            VineWidget.GlyphKind.Desktop
        };
        internal static int TileCount(Item item) { return item.CompactStrip ? (item.HasDesktopTile ? 2 : 1) : StripGlyphs.Length - (item.HasDesktopTile ? 0 : 1); }
        internal static float StripUnits(bool desktop) { return desktop ? 4.93f : 4.35f; }

        internal static int ZoneFor(Item item,int slot)
        {
            return item.CompactStrip && slot==1 ? 6 : item.CompactStrip && slot==2 ? 5 : slot;
        }

        // Decide using the unscaled row and the whole screen, never the animated window width.
        void FitSystemTools()
        {
            if(items.Count==0 || items[0].Target!="@system")return;
            var strip=items[0];
            float full=StripUnits(strip.HasDesktopTile);
            float width=BasePx*full+2*PadX+4;
            for(int i=1;i<items.Count;i++)width+=BasePx*items[i].WidthUnits+Gap+(items[i].SepBefore?GroupGap:0);
            float room=DockScreen.Bounds.Width;
            bool compact=room<Px(940) || width>room || BasePx<Px(36);
            if(strip.CompactStrip!=compact)kbSlot=0;
            strip.CompactStrip=compact;
            strip.WidthUnits=compact?TileCount(strip)*Math.Max(.92f,Px(34)/(float)BasePx):full;
        }

        internal static RectangleF ToolBounds(Item it,int slot)
        {
            RectangleF ring,net,tiles;
            if(it.CompactStrip)tiles=ring=it.Rect;
            else SystemStripLayout(it.Rect,out ring,out net,out tiles);
            if(slot==0)return ring;
            float cell=tiles.Width/TileCount(it);
            return new RectangleF(tiles.X+(slot-1)*cell,it.Rect.Y,cell,it.Rect.Height);
        }

        internal void SetDesktopTile(bool on)
        {
            SetCfg.SetBool(DesktopTileKey, on);
            stripZone = -1;
            RebuildItems();
        }

        Item SystemDockItem()
        {
            bool desktop = SetCfg.GetBool(DesktopTileKey, true);
            return new Item
            {
                Kind = Kind.App,
                Target = "@system",
                Section = -1,
                Label = "系统",
                Icon = null, // painted by DrawSystemStrip, not from a bitmap
                Fixed = true,
                HasDesktopTile = desktop,
                WidthUnits = StripUnits(desktop)
            };
        }

        static void SystemStripLayout(RectangleF r, out RectangleF ring, out RectangleF net, out RectangleF tiles)
        {
            float h = r.Height;
            float d = Math.Max(8f, h - 4f);
            ring = new RectangleF(r.X + Px(2), r.Y + (h - d) / 2f, d, d);
            float netW = Math.Max(18f, h * 1.02f);
            net = new RectangleF(ring.Right + Px(4), r.Y, netW, h);
            float left = net.Right + Px(4);
            float top = r.Y + h * 0.11f;
            tiles = new RectangleF(left, top, Math.Max(8f, r.Right - left - Px(3)), h * 0.78f);
        }


        // 0 = memory, 1..N = quick tools, -1 = passive network readout or padding.
        internal static int StripZoneAt(Item it, float x, float y)
        {
            if (it == null || !it.Rect.Contains(x, y)) return -1;
            if(it.CompactStrip)return ZoneFor(it,Math.Min(TileCount(it),1+(int)((x-it.Rect.X)*TileCount(it)/it.Rect.Width)));
            RectangleF ring, net, tiles;
            SystemStripLayout(it.Rect, out ring, out net, out tiles);
            if (x <= ring.Right + Px(4)) return 0;
            if (x < tiles.Left || x >= tiles.Right) return -1;
            int count = TileCount(it);
            return 1 + Math.Min(count - 1, (int)((x - tiles.Left) * count / tiles.Width));
        }

        Font stripPercent, stripHundred, stripRate;
        static Font StripFont(ref Font slot, float pixels)
        {
            if (slot == null || Math.Abs(slot.Size - pixels) > .01f)
            {
                var replacement = new Font("Noto Sans SC", pixels, FontStyle.Regular, GraphicsUnit.Pixel);
                if (slot != null) slot.Dispose();
                slot = replacement;
            }
            return slot;
        }

        void ReleaseStripResources()
        {
            if (stripPercent != null) stripPercent.Dispose();
            if (stripHundred != null) stripHundred.Dispose();
            if (stripRate != null) stripRate.Dispose();
            stripPercent = stripHundred = stripRate = null;
            if (toastTimer != null) { toastTimer.Dispose(); toastTimer = null; }
        }

        void DrawSystemStrip(Graphics g, Item it, RectangleF r)
        {
            RectangleF ring, net, tiles;
            SystemStripLayout(r, out ring, out net, out tiles);

            bool darkInk=Theme.Current=="invisible"?SceneEditor.BrightBottom:Theme.Light;
            Color stripInk=darkInk?Color.FromArgb(23,41,58):Color.White;
            Color stripAccent=darkInk?Color.FromArgb(18,100,191):Color.FromArgb(118,205,255);
            if(it.CompactStrip)tiles=r;
            else {
            float w = Math.Max(2f, r.Height * 0.085f);
            float pct = Math.Max(0f, Math.Min(100f, VineWidget.Metrics.RamPercent));
            using (var track = new Pen(Color.FromArgb(62,stripInk), w)) g.DrawEllipse(track, ring);
            float sweep = Math.Max(6f, pct * 3.6f);
            using (var arc = new Pen(Color.FromArgb(238,stripAccent), w))
            {
                arc.StartCap = LineCap.Round;
                arc.EndCap = LineCap.Round;
                g.DrawArc(arc, ring, -90f, sweep);
            }
            Font percent = pct >= 99.5f
                ? StripFont(ref stripHundred, Math.Max(6.5f, r.Height * .188f))
                : StripFont(ref stripPercent, Math.Max(6.5f, r.Height * .225f));
            using (var b = new SolidBrush(Color.FromArgb(242,stripInk)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                sf.FormatFlags |= StringFormatFlags.NoWrap;
                g.DrawString(((int)Math.Round(pct)) + "%", percent, b, ring, sf);
            }

            if(Theme.Current!="invisible") using (var sep = new Pen(Color.FromArgb(52,stripInk), 1f))
                g.DrawLine(sep, net.X - Px(3), r.Y + r.Height * 0.24f, net.X - Px(3), r.Bottom - r.Height * 0.24f);

            float fs = Math.Max(6f, r.Height * 0.185f);
            Font f = StripFont(ref stripRate, fs);
            using (var b = new SolidBrush(Color.FromArgb(242,stripInk)))
            using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter })
            {
                sf.FormatFlags |= StringFormatFlags.NoWrap;
                var speed = DesktopMeter.Current.Speed;
                g.DrawString("↑" + VineWidget.Metrics.FormatRate(speed.Tx), f, b,
                    new RectangleF(net.X, net.Y + net.Height * 0.04f, net.Width + Px(2), net.Height * 0.46f), sf);
                g.DrawString("↓" + VineWidget.Metrics.FormatRate(speed.Rx), f, b,
                    new RectangleF(net.X, net.Y + net.Height * 0.5f, net.Width + Px(2), net.Height * 0.46f), sf);
            }

            }
            int count = TileCount(it);
            float cell = tiles.Width / count;
            float sz = Math.Min(cell * 0.66f, tiles.Height * 0.74f);
            Color accent = stripAccent;
            for (int i = 0; i < count; i++)
            {
                var box = new RectangleF(tiles.X + i * cell + (cell - sz) / 2f,
                    tiles.Y + (tiles.Height - sz) / 2f, sz, sz);
                int zone=ZoneFor(it,i+1);
                if(zone==6){
                    float dot=Math.Max(2,sz*.16f);
                    using(var brush=new SolidBrush(stripInk))
                        for(int n=-1;n<=1;n++)g.FillEllipse(brush,box.X+sz*.5f+n*dot*2-dot/2,box.Y+sz*.5f-dot/2,dot,dot);
                    continue;
                }
                bool lit = (i == 1 && ScreenCapture.Recording) || (i == 2 && DesktopIcons.Arranging) || (i == 3 && GameMode.On);
                Color ink = lit ? accent : Color.FromArgb(238,stripInk);
                VineWidget.Glyph.Draw(g, StripGlyphs[zone-1], box, ink, Math.Max(1.3f, sz * 0.088f));
            }
        }

        void ActivateSystemStrip(Item it, int px, int py)
        {
            ActivateTool(it,StripZoneAt(it, px, py));
        }

        void ShowToolMenu(Item it)
        {
            if(powerMenu!=null)powerMenu.Dispose();
            var menu=powerMenu=new ContextMenuStrip {ShowImageMargin=false,Font=Typography.Text(10f)};
            if(!SystemInformation.HighContrast){
                menu.BackColor=Color.FromArgb(32,38,48);
                menu.ForeColor=Color.FromArgb(238,242,248);
                menu.Renderer=new PowerMenuRenderer();
            }
            for(int i=0;i<=(it.HasDesktopTile?5:4);i++){
                int action=i;
                menu.Items.Add(ToolName(action),null,delegate { ActivateTool(it,action); });
            }
            var modes=new ToolStripMenuItem("选择整理方式");
            PopulateArrangeModes(menu,modes.DropDownItems,ShowArrangeResult,this);
            menu.Items.Add(modes);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("设置…",null,delegate {SettingsForm.ShowSettings();});
            menu.Items.Add("电源菜单…",null,delegate {BeginInvoke((Action)delegate {ShowPowerMenu(it);});});
            menu.Closed+=delegate {powerMenuClosedAt=DateTime.Now; StopPowerMenuWatch();};
            menu.Show(this,new Point((int)it.Rect.Left,(int)it.Rect.Top-Px(5)),ToolStripDropDownDirection.AboveRight);
            StartPowerMenuWatch();
        }

        void ActivateTool(Item it,int zone)
        {
            if(zone==6){ShowToolMenu(it);return;}
            if (zone == 0)
            {
                // Clean in the background and say so above the dock: a click that freed almost nothing
                // still visibly did something, and the result is obvious even with the menu bar covered.
                VineWidget.SystemActions.StartClean(delegate(string status)
                {
                    try { BeginInvoke((Action)delegate { ShowActionToast(status); }); } catch { }
                });
                return;
            }
            switch (zone - 1)
            {
                case 0: ScreenCapture.Screenshot(); break;
                case 1: ScreenCapture.ToggleRecord(); RebuildSoon(); break;
                case 2:
                    if (DesktopIcons.Arranging || DesktopIcons.Capturing) return;
                    DesktopIcons.Arrange(delegate(string status) { ShowArrangeResult(status); });
                    break;
                case 3: Fullscreen.ToggleGame(); RebuildSoon(); break;
                case 4: ToggleDesktop(); break;
            }
        }


        void ToggleDesktop()
        {
            if (IsDisposed || GameMode.On) return;
            try { DesktopCommand.Toggle(); }
            catch (Exception ex)
            {
                Program.Log("ToggleDesktop: " + ex.Message);
                ShowActionToast("无法显示桌面，可按 Win + D（Windows 系统快捷键）");
            }
        }
    }
}
