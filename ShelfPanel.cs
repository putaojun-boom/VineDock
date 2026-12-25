using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
	internal sealed class ShelfPanel : Form
	{
		private struct RECT
		{
			public int Left;

			public int Top;

			public int Right;

			public int Bottom;
		}

		private class Row
		{
			public string Text;

			public Action Act;

			public bool Sep;

			public Rectangle Box;

			private static readonly Row sep = new Row(null, null)
			{
				Sep = true
			};

			public static Row Separator
			{
				get
				{
					Row row = new Row(null, null);
					row.Sep = true;
					return row;
				}
			}

			public Row(string t, Action a)
			{
				Text = t;
				Act = a;
			}
		}

		private const float HH = 46f;

		private const float GAP = 15f;

		private const float MINW = 240f;

		private const float MINH = 150f;

		private const float CW = 330f;

		private const float CH = 250f;

		// The folder boxes share the widget rule: at most six columns and six rows
		// of file slots, so the resize grip cannot grow them without a limit.
		private const int MAX_COLS = 6;

		private const int MAX_ROWS = 6;

		private const string DragFormat = Brand.Slug + "ShelfItem";

		private static readonly Color Ink = Palette.TextPrimary;

		private static readonly Color Sub = Palette.TextSecondary;

		private static readonly Color CardBg = Palette.CardLight;

		private static readonly Color Accent = Palette.Accent;

		private static readonly string[] Titles = new string[2] { "工作收纳框", "常用文档" };

		private static readonly Color[] Tints = new Color[2]
		{
			Color.FromArgb(110, 75, 158),
			Color.FromArgb(245, 158, 11)
		};

		private static readonly string Store = Path.Combine(AppPaths.DataDir, "shelf.txt");

		private static readonly List<string>[] Items = new List<string>[2]
		{
			new List<string>(),
			new List<string>()
		};

		private static bool loaded, loadFailed;
        sealed class ShelfChange {
            public string[][] Before,After;
            public int From,To;
            public string Label;
        }
        static readonly List<ShelfChange> changes=new List<ShelfChange>();
        static string[][] SnapshotItems(){return Items.Select(x=>x.ToArray()).ToArray();}
        static bool SameItems(string[][] other){return Items[0].SequenceEqual(other[0]) && Items[1].SequenceEqual(other[1]);}
        static void RestoreItems(string[][] snapshot){
            for(int i=0;i<2;i++){Items[i].Clear();Items[i].AddRange(snapshot[i]);}
        }
        static void CommitShelf(string[][] before,int from,int to,string label){
            if(SameItems(before))return;
            if(!Save()){RestoreItems(before);ShelfFinder.NotifyChange("保存失败，已还原");return;}
            changes.Add(new ShelfChange{Before=before,After=SnapshotItems(),From=from,To=to,Label=label});
            if(changes.Count>20)changes.RemoveAt(0);
            ShelfFinder.NotifyChange(null);
        }
        internal static string UndoLabel(int box){
            if(changes.Count==0)return null;
            var top=changes[changes.Count-1];
            return (top.From==box || top.To==box) && SameItems(top.After)?top.Label:null;
        }
        internal static bool UndoShelf(int box){
            if(UndoLabel(box)==null)return false;
            var top=changes[changes.Count-1];
            RestoreItems(top.Before);
            if(!Save()){RestoreItems(top.After);ShelfFinder.NotifyChange("保存失败，未撤销");return false;}
            changes.RemoveAt(changes.Count-1);
            ShelfFinder.NotifyChange(null);
            return true;
        }

		private static ShelfPanel[] cards;

		// 1.3.116: the two shelf windows are hosted in the widget grid instead of
		// floating at a free right-side position. widgetMode keeps them on the desktop
		// layer and lets the board position them; placing suppresses the sync write when
		// the board itself is moving them.
		private static bool widgetMode;

		private bool placing;

		private static DateTime busyUntil = DateTime.MinValue;

		private static readonly object iconLock = new object();

		private static readonly Dictionary<string, Bitmap> icons = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

		private static readonly Queue<string> iconQueue = new Queue<string>();

		private static Thread iconThread;

		private readonly int index;

		private float s;

		private float widgetZoom = 1f;

		private float widgetDpi = 1f;

		private readonly Dictionary<string, Rectangle> hits = new Dictionary<string, Rectangle>();

		private bool collapsed;

		private bool Hiding;

		private string hover = "";

		private int selected = -1;

		private int scroll;

		private Rectangle rHead;

		private Rectangle rChev;

		private Rectangle rMenu;

		private Rectangle rPlus;

		private Rectangle rGrip;

		private Font fTitle;

		private Font fSub;

		private Font fName;

		private string press = "";

		private string resizeEdge = "br";

		private int cellIndex = -1;

		private int lastX;

		private int lastY;

		private bool started;

		private Point pressAt;

		private Point dragStart;

		private Rectangle dragRect;

		private int expandedH;

		private List<Row> menuRows;

		private bool menuOpen;

		private int menuHover = -1;

		private Font fMenu;

		public static bool Active
		{
			get
			{
				if (cards != null && cards[0] != null)
				{
					return !cards[0].IsDisposed;
				}
				return false;
			}
		}

		public static bool Busy
		{
			get
			{
				return DateTime.UtcNow < busyUntil;
			}
		}

		protected override bool ShowWithoutActivation
		{
			get
			{
				return true;
			}
		}

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams createParams = base.CreateParams;
				createParams.ExStyle |= 128;
				return createParams;
			}
		}

		private int CellW
		{
			get
			{
				return V(78f);
			}
		}

		private int CellH
		{
			get
			{
				return V(86f);
			}
		}

		private int Pad
		{
			get
			{
				return V(10f);
			}
		}

		private ShelfPanel Sibling
		{
			get
			{
				if (cards != null)
				{
					return cards[1 - index];
				}
				return null;
			}
		}

		private int MenuW
		{
			get
			{
				return Math.Min(base.Width - V(12f), V(206f));
			}
		}

		[DllImport("user32.dll")]
		private static extern IntPtr GetDesktopWindow();

		[DllImport("user32.dll", CharSet = CharSet.Auto)]
		private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);

		[DllImport("user32.dll")]
		private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

		private static void Hold(int ms)
		{
			DateTime dateTime = DateTime.UtcNow.AddMilliseconds(ms);
			if (dateTime > busyUntil)
			{
				busyUntil = dateTime;
			}
		}

		private static void WantIcon(string path)
		{
			if (string.IsNullOrEmpty(path))
			{
				return;
			}
			lock (iconLock)
			{
				if (!icons.ContainsKey(path) && !iconQueue.Contains(path))
				{
					iconQueue.Enqueue(path);
					if (iconThread == null)
					{
						Thread thread = new Thread(IconLoop);
						thread.IsBackground = true;
						thread.Name = "VineDock shelf icons";
						iconThread = thread;
						iconThread.SetApartmentState(ApartmentState.STA);
						iconThread.Start();
					}
					Monitor.Pulse(iconLock);
				}
			}
		}

		private static void IconLoop()
		{
			while (true)
			{
				string text;
				lock (iconLock)
				{
					while (iconQueue.Count == 0)
					{
						Monitor.Wait(iconLock);
					}
					text = iconQueue.Dequeue();
				}
				Bitmap bitmap = null;
				try
				{
					bitmap = ShellIcons.Load(text, 64) ?? (Directory.Exists(text) ? ShellIcons.Load(text, 64) : null);
				}
				catch
				{
				}
				if (bitmap == null)
				{
					try
					{
						bitmap = ShellIcons.Generic(Path.GetFileName(text), 64);
					}
					catch
					{
					}
				}
				if (bitmap != null)
				{
					lock (iconLock)
					{
						icons[text] = bitmap;
					}
				}
				try
				{
					if (cards == null)
					{
						continue;
					}
					ShelfPanel[] array = cards;
					foreach (ShelfPanel shelfPanel in array)
					{
						if (shelfPanel != null && !shelfPanel.IsDisposed && shelfPanel.IsHandleCreated)
						{
							shelfPanel.BeginInvoke(new Action(shelfPanel.Invalidate));
						}
					}
				}
				catch
				{
				}
			}
		}

		private new static Bitmap Icon(string path)
		{
			lock (iconLock)
			{
				Bitmap value;
				return icons.TryGetValue(path, out value) ? value : null;
			}
		}

		public static void PlaceWidget(int index, Rectangle bounds, float zoom = 1f)
		{
			widgetMode = true;
			if (cards == null)
			{
				Load();
				cards = new ShelfPanel[2];
				for (int i = 0; i < 2; i++) cards[i] = new ShelfPanel(i);
			}
			ShelfPanel panel = cards[Math.Max(0, Math.Min(1, index))];
			if (panel == null || panel.IsDisposed) return;
			panel.placing = true;
			try
			{
				panel.SetWidgetZoom(zoom);
				panel.SetWidgetBounds(bounds);
				if (!panel.Visible) panel.Show();
				panel.Sink();
				panel.Invalidate();
			}
			finally
			{
				panel.placing = false;
			}
		}

		public static void HideWidget(int index)
		{
			if (cards == null) return;
			ShelfPanel panel = cards[Math.Max(0, Math.Min(1, index))];
			if (panel != null && !panel.IsDisposed) panel.Hide();
		}

		public static void HideWidgets()
		{
			HideWidget(0);
			HideWidget(1);
		}


		public static void Open()
		{
			if (Active)
			{
				ShelfPanel[] array = cards;
				foreach (ShelfPanel shelfPanel in array)
				{
					try
					{
						shelfPanel.Invalidate();
					}
					catch
					{
					}
				}
				return;
			}
			Load();
			cards = new ShelfPanel[2];
			for (int j = 0; j < 2; j++)
			{
				cards[j] = new ShelfPanel(j);
			}
			ShelfPanel[] array2 = cards;
			foreach (ShelfPanel shelfPanel2 in array2)
			{
				shelfPanel2.Show();
			}
			try
			{
				ShelfPanel shelfPanel3 = cards[0];
				ShelfPanel shelfPanel4 = cards[1];
				if (shelfPanel3.Bounds.IntersectsWith(shelfPanel4.Bounds))
				{
					Rectangle workingArea = Screen.FromHandle(shelfPanel3.Handle).WorkingArea;
					int num = shelfPanel3.Top + shelfPanel3.Height + shelfPanel3.V(15f);
					if (num + shelfPanel4.Height > workingArea.Bottom)
					{
						num = Math.Max(workingArea.Top, shelfPanel3.Top - shelfPanel4.Height - shelfPanel3.V(15f));
					}
					shelfPanel4.Location = new Point(shelfPanel3.Left, num);
					shelfPanel4.SaveRect();
				}
			}
			catch
			{
			}
			try
			{
				SetCfg.Set("shelf-on", "1", false);
			}
			catch
			{
			}
			Program.Log("SHELF open");
		}

		public static void ClosePanel()
		{
			if (!Active)
			{
				return;
			}
			for (int i = 0; i < cards.Length; i++)
			{
				try
				{
					cards[i].Hiding = true;
					cards[i].SaveRect();
					cards[i].Close();
				}
				catch
				{
				}
				try
				{
					cards[i].Dispose();
				}
				catch
				{
				}
				cards[i] = null;
			}
			cards = null;
			// Do not write "shelf-on 0" here: this method also runs when the whole app exits.
			// Only an explicit user toggle records the closed preference (see Toggle).
			Program.Log("SHELF close");
		}

		public static void Toggle()
		{
			if (Active)
			{
				try { SetCfg.Set("shelf-on", "0", false); } catch { }
				ClosePanel();
			}
			else
			{
				Open();
			}
		}

		public static void ShowMenuForTest()
		{
			try
			{
				if (cards != null && cards[0] != null)
				{
					cards[0].ShowMenu();
				}
			}
			catch (Exception ex)
			{
				Program.Log("SHELF menu test: " + ex.Message);
			}
		}

		public static void SetPresetForTest(int i)
		{
			try
			{
				if (cards != null && cards[0] != null)
				{
					int[,] array = new int[3, 2]
					{
						{ 5, 2 },
						{ 5, 3 },
						{ 5, 4 }
					};
					i = Math.Max(0, Math.Min(2, i));
					cards[0].ApplyPreset(array[i, 0], array[i, 1]);
					Program.Log("SHELF preset " + i + " -> " + cards[0].Width + "x" + cards[0].Height);
				}
			}
			catch (Exception ex)
			{
				Program.Log("SHELF preset test: " + ex.Message);
			}
		}

		public static void Watchdog()
		{
			try
			{
				if (SetCfg.Get("shelf-on") == "0")
				{
					return;
				}
				Load();
				if (Active)
				{
					return;
				}
				if (cards != null)
				{
					ShelfPanel[] array = cards;
					foreach (ShelfPanel shelfPanel in array)
					{
						try
						{
							if (shelfPanel != null)
							{
								shelfPanel.Hiding = true;
								shelfPanel.Dispose();
							}
						}
						catch
						{
						}
					}
					cards = null;
				}
				Open();
			}
			catch
			{
			}
		}

		private new static void Load()
		{
			if (loaded)
			{
				return;
			}
			loaded = true;
			try
			{
				if (!File.Exists(Store))
				{
					return;
				}
				string[] array = File.ReadAllLines(Store);
				foreach (string text in array)
				{
					int num = text.IndexOf('|');
					if (num == 1)
					{
						int num2 = text[0] - 48;
						string path = text.Substring(num + 1);
						if (num2 >= 0 && num2 < 2 && !string.IsNullOrEmpty(path) && !Items[num2].Any((string x) => string.Equals(x, path, StringComparison.OrdinalIgnoreCase)))
						{
							Items[num2].Add(path);
						}
					}
				}
			}
			catch
			{
                loadFailed=true;
			}
		}

		// The two shelves now paint as ordinary WidgetBoard cards. These small
		// APIs let the board read and update the existing shelf.txt store without
		// creating a single extra Form window.
		public static List<string> WidgetItems(int index)
		{
			Load();
			return Items[Math.Max(0, Math.Min(1, index))];
		}

		public static int WidgetCount(int index)
		{
			return WidgetItems(index).Count;
		}

		public static void AddWidgetPaths(int index, IEnumerable<string> paths)
		{
			if (paths == null) return;
			Load();
			int box = Math.Max(0, Math.Min(1, index));
            var before=SnapshotItems();
            foreach (string path in paths)
            {
                if (string.IsNullOrEmpty(path)) continue;
				if (!Items[box].Any((string x) => string.Equals(x, path, StringComparison.OrdinalIgnoreCase)))
					Items[box].Add(path);
			}
            CommitShelf(before,box,box,"添加");
        }

        public static void OpenWidgetItem(int index, int itemIndex)
		{
			Load();
			int box = Math.Max(0, Math.Min(1, index));
			if (itemIndex < 0 || itemIndex >= Items[box].Count) return;
			try
			{
				// 2.1.8: 统一走 ShellOpen。外壳被强制关闭后，旧 ShellExecute 会静默失败，
				// 用户点「常用文档」里的文件看起来就是“打不开文档页面”。
				if (!ShellOpen.Open(Items[box][itemIndex]))
					VineWidget.Config.Log("Shelf open failed: " + Items[box][itemIndex]);
			}
			catch (Exception ex)
			{
				try { VineWidget.Config.Log("Shelf open exception: " + ex.Message); } catch { }
			}
		}

		public static void RemoveWidgetItem(int index, int itemIndex)
		{
			Load();
			int box = Math.Max(0, Math.Min(1, index));
			if (itemIndex < 0 || itemIndex >= Items[box].Count) return;
            var before=SnapshotItems();
            Items[box].RemoveAt(itemIndex);
            CommitShelf(before,box,box,"移除");
		}

		public static void MoveWidgetItem(int fromIndex, int itemIndex, int toIndex, int toItemIndex)
		{
			Load();
			int fromBox = Math.Max(0, Math.Min(1, fromIndex));
			int toBox = Math.Max(0, Math.Min(1, toIndex));
			if (itemIndex < 0 || itemIndex >= Items[fromBox].Count) return;
            var before=SnapshotItems();
            string path = Items[fromBox][itemIndex];
            if(fromBox!=toBox && Items[toBox].Any(x=>string.Equals(x,path,StringComparison.OrdinalIgnoreCase)))return;
			Items[fromBox].RemoveAt(itemIndex);
			if (toItemIndex < 0) toItemIndex = 0;
			if (toItemIndex > Items[toBox].Count) toItemIndex = Items[toBox].Count;
            Items[toBox].Insert(toItemIndex, path);
            CommitShelf(before,fromBox,toBox,fromBox==toBox?"排序":"移动");
        }

        private static bool Save(){
            if(loadFailed)return false;
            string temp=Store+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                var lines=Items.SelectMany((list,i)=>list.Select(path=>i+"|"+path));
                File.WriteAllLines(temp,lines);
                if(File.Exists(Store))File.Replace(temp,Store,null);
                else File.Move(temp,Store);
                return true;
            }catch(Exception ex){
                Program.Log(ex);return false;
            }finally{
                try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }

        private ShelfPanel(int idx)
		{
			index = idx;
			base.FormBorderStyle = FormBorderStyle.None;
			base.ShowInTaskbar = false;
			base.TopMost = false;
			base.StartPosition = FormStartPosition.Manual;
			BackColor = CardBg;
			DoubleBuffered = true;
			AllowDrop = true;
			widgetDpi = Math.Max(1f, Dpi.Of(Screen.PrimaryScreen));
			s = widgetDpi;
			fTitle = Typography.Text(12.2f, Weight.Semibold);
			fSub = Typography.Text(9f);
			fName = Typography.Text(7.6f);
			Rectangle rectangle = LoadRect();
			base.Size = new Size(rectangle.Width, rectangle.Height);
			base.Location = rectangle.Location;
			collapsed = SetCfg.Get("shelf" + index + "-collapsed") == "1";
			if (collapsed)
			{
				base.Height = V(46f);
			}
			else
			{
				int[,] array = new int[3, 2]
				{
					{ 5, 2 },
					{ 5, 3 },
					{ 5, 4 }
				};
				int num = base.Width;
				int num2 = base.Height;
				int num3 = int.MaxValue;
				for (int i = 0; i < array.GetLength(0); i++)
				{
					int num4 = PresetW(array[i, 0]);
					int num5 = PresetH(array[i, 1]);
					int num6 = Math.Abs(num4 - base.Width) + Math.Abs(num5 - base.Height);
					if (num6 < num3)
					{
						num3 = num6;
						num = num4;
						num2 = num5;
					}
				}
				base.Size = new Size(num, num2);
			}
			try
			{
				Rectangle workingArea = Screen.FromPoint(base.Location).WorkingArea;
				int val = Math.Max(workingArea.Left, workingArea.Right - base.Width - V(12f));
				int val2 = Math.Max(workingArea.Top, workingArea.Bottom - base.Height - V(12f));
				int num7 = Math.Min(Math.Max(workingArea.Left + V(6f), base.Location.X), val);
				int num8 = Math.Min(Math.Max(workingArea.Top + V(6f), base.Location.Y), val2);
				base.Location = new Point(num7, num8);
			}
			catch
			{
			}
			base.DragEnter += delegate(object a, DragEventArgs e)
			{
				CloseMenu();
				if (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(Brand.Slug + "ShelfItem"))
				{
					e.Effect = DragDropEffects.Move;
					hover = "body";
					Invalidate();
				}
			};
			base.DragLeave += delegate
			{
				hover = "";
				Invalidate();
			};
			base.DragOver += delegate(object a, DragEventArgs e)
			{
				if (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(Brand.Slug + "ShelfItem"))
				{
					e.Effect = DragDropEffects.Move;
				}
			};
			base.DragDrop += delegate(object a, DragEventArgs e)
			{
				Drop(e);
			};
		}

		protected override void OnShown(EventArgs e)
		{
			base.OnShown(e);
			ApplyShape(true);
			Sink();
			try
			{
				ShelfPanel sibling = Sibling;
				if (!widgetMode && index == 1 && sibling != null && base.Bounds.IntersectsWith(sibling.Bounds))
				{
					Rectangle workingArea = Screen.FromHandle(base.Handle).WorkingArea;
					int num = sibling.Bottom + V(15f);
					if (num + base.Height > workingArea.Bottom)
					{
						num = Math.Max(workingArea.Top, sibling.Top - base.Height - V(15f));
					}
					base.Location = new Point(sibling.Left, num);
					SaveRect();
				}
			}
			catch
			{
			}
		}

		protected override void OnActivated(EventArgs e)
		{
			base.OnActivated(e);
			Sink();
			try
			{
				BeginInvoke(new Action(Sink));
			}
			catch
			{
			}
			System.Windows.Forms.Timer settle = new System.Windows.Forms.Timer
			{
				Interval = 160
			};
			settle.Tick += delegate
			{
				settle.Stop();
				settle.Dispose();
				Sink();
			};
			settle.Start();
		}

		private void Sink()
		{
			try
			{
				if (widgetMode)
				{
					// The board lives one layer above the desktop icons. Using the same
					// desktop-owned, bottom-of-z-order window keeps the shelf visible next
					// to the widgets without floating above normal apps.
					VineWidget.Native.SetOwnerDesktop(base.Handle);
					VineWidget.Native.LowerToBottom(base.Handle);
					return;
				}
				SetWindowPos(base.Handle, (IntPtr)1, 0, 0, 0, 0, 19u);
			}
			catch
			{
			}
		}

		[DllImport("user32.dll")]
		private static extern int GetWindowLong(IntPtr hWnd, int index);

		[DllImport("user32.dll")]
		private static extern int SetWindowLong(IntPtr hWnd, int index, int value);

		private void AllowActivate(bool on)
		{
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			try
			{
				SetWindowLongPtr(base.Handle, -8, GetDesktopWindow());
			}
			catch
			{
			}
			ApplyShape(false);
			Rebuild();
		}

		// PMv2: the shelf follows the monitor DPI. Its visible card is also shrunk by
		// widgetZoom, so the internal unit is dpi * widgetZoom; no resolution is involved.
		protected override void OnDpiChanged(DpiChangedEventArgs e)
		{
			base.OnDpiChanged(e);
			try
			{
				widgetDpi = Math.Max(1f, e.DeviceDpiNew / 96f);
				s = Math.Max(0.55f, widgetDpi * widgetZoom);
				fTitle = Typography.Text(12.2f * widgetZoom, Weight.Semibold);
				fSub = Typography.Text(9f * widgetZoom);
				fName = Typography.Text(7.6f * widgetZoom);
				scroll = 0;
				Rebuild();
				Invalidate();
			}
			catch (Exception ex) { Program.Log("SHELF dpi-change: " + ex.Message); }
		}

		private int V(float px)
		{
			return (int)Math.Round(px * s);
		}

		private Rectangle R(float x, float y, float w, float h)
		{
			return new Rectangle(V(x), V(y), V(w), V(h));
		}

		private Rectangle LoadRect()
		{
			Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
			int num = V(330f);
			int num2 = V(250f);
			int num3 = workingArea.Right - num - V(26f);
			int num4 = workingArea.Top + V(56f) + index * (num2 + V(15f));
			try
			{
				string text = SetCfg.Get("shelf" + index + "-rect");
				if (!string.IsNullOrEmpty(text))
				{
					string[] array = text.Split(',');
					if (array.Length == 4)
					{
						int num5 = int.Parse(array[0]);
						int num6 = int.Parse(array[1]);
						int num7 = int.Parse(array[2]);
						int num8 = int.Parse(array[3]);
						if (num7 >= V(240f) && num8 >= V(150f))
						{
							Rectangle b = new Rectangle(num5, num6, num7, num8);
							if (Screen.AllScreens.Any((Screen sc) => sc.WorkingArea.IntersectsWith(b)))
							{
								return b;
							}
						}
					}
				}
			}
			catch
			{
			}
			return new Rectangle(num3, num4, num, num2);
		}

		internal void SetWidgetZoom(float zoom)
		{
			zoom = Math.Max(0.55f, Math.Min(1.25f, zoom));
			if (Math.Abs(widgetZoom - zoom) < 0.01f) return;
			widgetZoom = zoom;
			// The shelf is a live window, so its internal padding, cell size and fonts
			// must shrink with the same card fraction the painted widgets use.
			s = Math.Max(0.55f, widgetDpi * widgetZoom);
			fTitle = Typography.Text(12.2f * widgetZoom, Weight.Semibold);
			fSub = Typography.Text(9f * widgetZoom);
			fName = Typography.Text(7.6f * widgetZoom);
			scroll = 0;
			if (IsHandleCreated) Rebuild();
		}

		internal void SetWidgetBounds(Rectangle r)
		{
			placing = true;
			try
			{
				collapsed = false;
				if (base.Bounds != r) base.Bounds = r;
				ApplyShape(false);
				Rebuild();
			}
			finally
			{
				placing = false;
			}
		}

		internal void SaveRect()
		{
			try
			{
				Rectangle bounds = base.Bounds;
				SetCfg.Set("shelf" + index + "-rect", bounds.X + "," + bounds.Y + "," + bounds.Width + "," + bounds.Height, false);
				SetCfg.Set("shelf" + index + "-collapsed", collapsed ? "1" : null, false);
				if (widgetMode && !placing && !Hiding && VineWidget.Program.Board != null)
					VineWidget.Program.Board.SyncShelfBounds(index, bounds);
			}
			catch
			{
			}
		}

		protected override void OnResize(EventArgs e)
		{
			base.OnResize(e);
			ApplyShape(false);
			Rebuild();
		}

		private void ApplyShape(bool redraw)
		{
			if (!base.IsHandleCreated)
			{
				return;
			}
			try
			{
				int num = Math.Max(2, V(34f));
				IntPtr intPtr = CreateRoundRectRgn(0, 0, base.Width + 1, base.Height + 1, num, num);
				if (intPtr == IntPtr.Zero)
				{
					Program.Log("SHELF shape: CreateRoundRectRgn failed");
				}
				else if (SetWindowRgn(base.Handle, intPtr, redraw) == 0)
				{
					Program.Log("SHELF shape: SetWindowRgn refused");
				}
			}
			catch
			{
			}
		}

		private void ApplyBounds(Rectangle r)
		{
			SetWindowPos(base.Handle, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, 276u);
		}

		private void PaintNow()
		{
			try
			{
				Invalidate();
				Update();
			}
			catch
			{
			}
		}

		private void RepairGhost(Rectangle before, Rectangle after)
		{
			try
			{
				Rectangle rectangle = Rectangle.Union(before, after);
				rectangle.Inflate(V(3f), V(3f));
				RECT rECT = default(RECT);
				rECT.Left = rectangle.Left;
				rECT.Top = rectangle.Top;
				rECT.Right = rectangle.Right;
				rECT.Bottom = rectangle.Bottom;
				RECT rc = rECT;
				RedrawWindow(GetDesktopWindow(), ref rc, IntPtr.Zero, 321u);
			}
			catch
			{
			}
			try
			{
				Invalidate();
				Update();
			}
			catch
			{
			}
		}

		[DllImport("gdi32.dll")]
		private static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);

		[DllImport("user32.dll")]
		private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);

		[DllImport("user32.dll")]
		private static extern bool RedrawWindow(IntPtr hWnd, ref RECT rc, IntPtr hrgn, uint flags);

		private void Rebuild()
		{
			hits.Clear();
			rHead = new Rectangle(0, 0, base.Width, V(46f));
			rChev = R((float)base.Width / s - 74f, 11f, 46f, 24f);
			rMenu = R((float)base.Width / s - 104f, 13f, 24f, 20f);
			rPlus = R((float)base.Width / s - 136f, 13f, 24f, 20f);
			rGrip = new Rectangle(base.Width - V(26f), base.Height - V(26f), V(26f), V(26f));
			hits["move"] = rChev;
			hits["menu"] = rMenu;
			hits["plus"] = rPlus;
			hits["head"] = rHead;
			hits["grip"] = rGrip;
			if (!collapsed)
			{
				int num = Math.Max(1, Math.Min(MAX_COLS, (base.Width - 2 * Pad) / CellW));
				for (int i = 0; i < Items[index].Count; i++)
				{
					int num2 = Pad + i % num * CellW;
					int num3 = V(46f) + Pad + i / num * CellH - scroll;
					hits["cell:" + i] = new Rectangle(num2, num3, CellW, CellH);
				}
			}
		}

		private int MaxScroll()
		{
			int num = Math.Max(1, Math.Min(MAX_COLS, (base.Width - 2 * Pad) / CellW));
			int num2 = (Items[index].Count + num - 1) / num;
			int num3 = num2 * CellH + 2 * Pad;
			int num4 = base.Height - V(46f);
			return Math.Max(0, num3 - num4);
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			try
			{
				PaintCard(e.Graphics);
			}
			catch (Exception ex)
			{
				try
				{
					Program.Log("SHELF paint: " + ex.Message);
				}
				catch
				{
				}
			}
			try
			{
				DrawMenu(e.Graphics);
			}
			catch (Exception ex2)
			{
				try
				{
					Program.Log("SHELF menu paint: " + ex2.Message);
				}
				catch
				{
				}
			}
		}

		private void PaintCard(Graphics g)
		{
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
			Rebuild();
			if (!collapsed)
			{
				scroll = Math.Min(scroll, MaxScroll());
			}
			using (GraphicsPath path = SetUi.Round(new RectangleF(0.5f, 0.5f, base.Width - 1, base.Height - 1), Tokens.RadiusWindow))
			{
				using (SolidBrush brush = new SolidBrush(CardBg))
				{
					g.FillPath(brush, path);
				}
				using (Pen pen = new Pen(Palette.Alpha(Color.Black, 120), 1f))
				{
					g.DrawPath(pen, path);
				}
			}
			Folder(g, R(16f, 12f, 22f, 22f), Tints[index]);
			string text = Titles[index] + " (" + Items[index].Count + ")";
			TextRenderer.DrawText(g, text, fTitle, new Rectangle(V(46f), V(4f), base.Width - V(46f) - V(176f), V(38f)), Ink, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
			Glyph(g, "plus", rPlus);
			Glyph(g, "menu", rMenu);
			MoveTag(g);
			if (collapsed)
			{
				return;
			}
			using (Pen pen2 = new Pen(Color.FromArgb(26, 0, 0, 0), 1f))
			{
				g.DrawLine(pen2, 0, V(46f), base.Width, V(46f));
			}
			if (Items[index].Count == 0)
			{
				return;
			}
			Region clip = g.Clip;
			try
			{
				g.SetClip(new Rectangle(0, V(46f) + 1, base.Width, base.Height - V(46f) - 1));
				int num = Math.Max(1, Math.Min(MAX_COLS, (base.Width - 2 * Pad) / CellW));
				for (int i = 0; i < Items[index].Count; i++)
				{
					int num2 = Pad + i % num * CellW;
					int num3 = V(46f) + Pad + i / num * CellH - scroll;
					if (num3 > base.Height || num3 + CellH < V(46f))
					{
						continue;
					}
					Rectangle rectangle = new Rectangle(num2, num3, CellW, CellH);
					if (i == selected)
					{
						using (GraphicsPath path2 = SetUi.Round(new RectangleF(rectangle.X + 2, rectangle.Y + 2, rectangle.Width - 4, rectangle.Height - 4), V(10f)))
						{
							using (SolidBrush brush2 = new SolidBrush(Palette.Alpha(Palette.Accent, 38)))
							{
								g.FillPath(brush2, path2);
							}
						}
					}
					else if (hover == "cell:" + i)
					{
						using (GraphicsPath path3 = SetUi.Round(new RectangleF(rectangle.X + 2, rectangle.Y + 2, rectangle.Width - 4, rectangle.Height - 4), V(10f)))
						{
							using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(18, 0, 0, 0)))
							{
								g.FillPath(brush3, path3);
							}
						}
					}
					string text2 = Items[index][i];
					Bitmap bitmap = Icon(text2);
					int num4 = V(42f);
					int num5 = rectangle.X + (rectangle.Width - num4) / 2;
					int num6 = rectangle.Y + V(6f);
					if (bitmap != null)
					{
						g.InterpolationMode = InterpolationMode.HighQualityBicubic;
						g.DrawImage(bitmap, num5, num6, num4, num4);
					}
					else
					{
						using (Pen pen3 = new Pen(Color.FromArgb(70, 90, 92, 100), Math.Max(1.2f, V(1.2f))))
						{
							g.DrawRectangle(pen3, num5 + num4 / 4, num6 + num4 / 4, num4 / 2, num4 / 2);
						}
						WantIcon(text2);
					}
					string value = Path.GetFileName(text2.TrimEnd('\\'));
					if (string.IsNullOrEmpty(value))
					{
						value = text2;
					}
					DrawName(g, new Rectangle(rectangle.X + V(2f), num6 + num4 + V(4f), rectangle.Width - V(4f), CellH - num4 - V(6f)), value);
				}
			}
			finally
			{
				g.Clip = clip;
			}
			if (MaxScroll() <= 0)
			{
				return;
			}
			int num7 = base.Height - V(46f) - V(12f);
			int num8 = Math.Max(V(24f), num7 * (base.Height - V(46f)) / (base.Height - V(46f) + MaxScroll()));
			int num9 = V(46f) + V(6f) + (num7 - num8) * scroll / Math.Max(1, MaxScroll());
			using (SolidBrush brush4 = new SolidBrush(Color.FromArgb(70, 90, 92, 100)))
			{
				g.FillRectangle(brush4, base.Width - V(6f), num9, V(3f), num8);
			}
		}

		private void DrawName(Graphics g, Rectangle box, string text)
		{
			int num = Math.Max(V(24f), box.Width - V(10f));
			int num2 = TextRenderer.MeasureText(g, "国Ag", fName, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
			List<string> list = new List<string>();
			string text2 = "";
			bool flag = false;
			for (int i = 0; i < text.Length; i++)
			{
				char c = text[i];
				string text3 = text2 + c;
				if (text2.Length > 0 && TextRenderer.MeasureText(g, text3, fName, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width > num)
				{
					list.Add(text2);
					text2 = c.ToString();
					if (list.Count == 2)
					{
						flag = true;
						break;
					}
				}
				else
				{
					text2 = text3;
				}
			}
			if (!flag && text2.Length > 0)
			{
				list.Add(text2);
			}
			if (list.Count == 0)
			{
				return;
			}
			if (flag)
			{
				string text4 = list[list.Count - 1];
				while (text4.Length > 0 && TextRenderer.MeasureText(g, text4 + "…", fName, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width > num)
				{
					text4 = text4.Substring(0, text4.Length - 1);
				}
				list[list.Count - 1] = text4 + "…";
			}
			for (int j = 0; j < list.Count && j < 2; j++)
			{
				TextRenderer.DrawText(g, list[j], fName, new Rectangle(box.X, box.Y + j * num2, box.Width, num2), Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
			}
		}


		private static void Folder(Graphics g, Rectangle r, Color c)
		{
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(70, c)))
			{
				using (GraphicsPath path = SetUi.Round(new RectangleF(r.X, (float)r.Y + (float)r.Height * 0.16f, (float)r.Width * 0.5f, (float)r.Height * 0.3f), (float)r.Height * 0.1f))
				{
					g.FillPath(brush, path);
				}
			}
			using (SolidBrush brush2 = new SolidBrush(c))
			{
				using (GraphicsPath path2 = SetUi.Round(new RectangleF(r.X, (float)r.Y + (float)r.Height * 0.3f, r.Width, (float)r.Height * 0.62f), (float)r.Height * 0.14f))
				{
					g.FillPath(brush2, path2);
				}
			}
		}

		private void Glyph(Graphics g, string id, Rectangle rc)
		{
			Color color = ((hover == id) ? Ink : Color.FromArgb(150, 88, 90, 98));
			float num = Math.Max(1.6f, V(1.7f));
			Pen pen = new Pen(color, num);
			pen.StartCap = LineCap.Round;
			pen.EndCap = LineCap.Round;
			pen.LineJoin = LineJoin.Round;
			using (Pen pen2 = pen)
			{
				int num2 = rc.X + rc.Width / 2;
				int num3 = rc.Y + rc.Height / 2;
				switch (id)
				{
				case "up":
					g.DrawLine(pen2, num2 - V(5f), num3 + V(3f), num2, num3 - V(2f));
					g.DrawLine(pen2, num2, num3 - V(2f), num2 + V(5f), num3 + V(3f));
					break;
				case "down":
					g.DrawLine(pen2, num2 - V(5f), num3 - V(2f), num2, num3 + V(3f));
					g.DrawLine(pen2, num2, num3 + V(3f), num2 + V(5f), num3 - V(2f));
					break;
				case "menu":
				{
					for (int i = -1; i <= 1; i++)
					{
						float num4 = num2 + i * V(5f);
						g.DrawLine(pen2, num4, num3, num4, num3 + V(0.6f));
					}
					break;
				}
				case "plus":
					g.DrawLine(pen2, num2 - V(5f), num3, num2 + V(5f), num3);
					g.DrawLine(pen2, num2, num3 - V(5f), num2, num3 + V(5f));
					break;
				case "move":
					g.DrawLine(pen2, num2 - V(5f), num3, num2 + V(5f), num3);
					g.DrawLine(pen2, num2, num3 - V(5f), num2, num3 + V(5f));
					g.DrawLine(pen2, num2 - V(5f), num3, num2 - V(3f), num3 - V(2f));
					g.DrawLine(pen2, num2 - V(5f), num3, num2 - V(3f), num3 + V(2f));
					g.DrawLine(pen2, num2 + V(5f), num3, num2 + V(3f), num3 - V(2f));
					g.DrawLine(pen2, num2 + V(5f), num3, num2 + V(3f), num3 + V(2f));
					g.DrawLine(pen2, num2, num3 - V(5f), num2 - V(2f), num3 - V(3f));
					g.DrawLine(pen2, num2, num3 - V(5f), num2 + V(2f), num3 - V(3f));
					g.DrawLine(pen2, num2, num3 + V(5f), num2 - V(2f), num3 + V(3f));
					g.DrawLine(pen2, num2, num3 + V(5f), num2 + V(2f), num3 + V(3f));
					break;
				}
			}
		}

		private void MoveTag(Graphics g)
		{
			bool flag = hover == "move" || press == "move";
			using (GraphicsPath path = SetUi.Round(new RectangleF(rChev.X, rChev.Y, rChev.Width, rChev.Height), V(9f)))
			{
				Color color = (flag ? Accent : Palette.AccentSoftLight);
				Color color2 = (flag ? Accent : Palette.Alpha(Palette.Accent, 110));
				using (SolidBrush brush = new SolidBrush(color))
				{
					g.FillPath(brush, path);
				}
				using (Pen pen = new Pen(color2, 1f))
				{
					g.DrawPath(pen, path);
				}
				using (Font font = Typography.Text(9f, Weight.Semibold))
				{
					TextRenderer.DrawText(g, "移动", font, new Rectangle(rChev.X, rChev.Y, rChev.Width, rChev.Height), flag ? Color.White : Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
				}
			}
		}

		private string HitAt(Point p)
		{
			// The grip must win over the last file cell underneath it, otherwise the
			// 6×6 resize handle is visible but cannot be grabbed.
			if (rGrip.Contains(p))
			{
				return "grip";
			}
			foreach (KeyValuePair<string, Rectangle> hit in hits)
			{
				if (hit.Value.Contains(p))
				{
					return hit.Key;
				}
			}
			return "";
		}

		private int PresetW(int cols)
		{
			return 2 * Pad + cols * CellW + V(8f);
		}

		private int PresetH(int rows)
		{
			return V(46f) + 2 * Pad + rows * CellH;
		}

		private void ApplyPreset(int cols, int rows)
		{
			base.Size = new Size(Math.Min(PresetW(cols), PresetW(MAX_COLS)),
				Math.Min(PresetH(rows), PresetH(MAX_ROWS)));
			Rectangle workingArea = Screen.FromHandle(base.Handle).WorkingArea;
			int x = Math.Max(workingArea.Left + V(6f),
				Math.Min(base.Left, workingArea.Right - base.Width - V(6f)));
			int y = Math.Max(workingArea.Top + V(6f),
				Math.Min(base.Top, workingArea.Bottom - base.Height - V(6f)));
			base.Location = new Point(x, y);
			scroll = 0;
			Rebuild();
			SaveRect();
			Invalidate();
			ApplyShape(true);
		}

		private string PresetName()
		{
			int num = Math.Max(1, Math.Min(MAX_COLS, (base.Width - 2 * Pad) / CellW));
			int num2 = Math.Max(1, Math.Min(MAX_ROWS, (base.Height - V(46f) - 2 * Pad) / CellH));
			return num + "×" + num2;
		}

		private void StartItemDrag(int i)
		{
			DataObject dataObject = new DataObject();
			dataObject.SetData(Brand.Slug + "ShelfItem", index + "\u0001" + Items[index][i]);
			try
			{
				DoDragDrop(dataObject, DragDropEffects.Move);
			}
			catch
			{
			}
			Invalidate();
		}

		private int TargetIndex(Point p)
		{
			int num = Math.Max(1, Math.Min(MAX_COLS, (base.Width - 2 * Pad) / CellW));
			int num2 = (p.X - Pad) / CellW;
			int num3 = (p.Y - V(46f) - Pad + scroll) / CellH;
			if (num2 < 0)
			{
				num2 = 0;
			}
			if (num2 >= num)
			{
				num2 = num - 1;
			}
			if (num3 < 0)
			{
				num3 = 0;
			}
			return Math.Max(0, Math.Min(Items[index].Count, num3 * num + num2));
		}

		private void MoveInto(int fromBox, string path, int at)
		{
			if (fromBox < 0 || fromBox > 1)
			{
				return;
			}
			int num = Items[fromBox].FindIndex((string x) => string.Equals(x, path, StringComparison.OrdinalIgnoreCase));
			if (num >= 0 && (fromBox != index || (at != num && at != num + 1)))
			{
				Items[fromBox].RemoveAt(num);
				if (fromBox == index && at > num)
				{
					at--;
				}
				at = Math.Max(0, Math.Min(Items[index].Count, at));
				Items[index].Insert(at, path);
				Save();
				if (fromBox != index)
				{
					selected = -1;
				}
				Rebuild();
				Invalidate();
				ShelfPanel sibling = Sibling;
				if (sibling != null && !sibling.IsDisposed)
				{
					sibling.Rebuild();
					sibling.Invalidate();
				}
			}
		}

		private void SnapMove(ref int x, ref int y, int w, int h)
		{
			int num = V(14f);
			int num2 = V(15f);
			ShelfPanel sibling = Sibling;
			if (sibling != null && !sibling.IsDisposed && sibling.Visible)
			{
				Rectangle bounds = sibling.Bounds;
				if (Math.Abs(x - bounds.Left) <= num)
				{
					x = bounds.Left;
				}
				else if (Math.Abs(x + w - bounds.Right) <= num)
				{
					x = bounds.Right - w;
				}
				if (Math.Abs(y - (bounds.Bottom + num2)) <= num)
				{
					y = bounds.Bottom + num2;
				}
				else if (Math.Abs(y + h + num2 - bounds.Top) <= num)
				{
					y = bounds.Top - num2 - h;
				}
				else if (Math.Abs(y - bounds.Top) <= num)
				{
					y = bounds.Top;
				}
				else if (Math.Abs(y + h - bounds.Bottom) <= num)
				{
					y = bounds.Bottom - h;
				}
			}
			Rectangle workingArea = Screen.FromPoint(new Point(x, y)).WorkingArea;
			x = Math.Max(workingArea.Left, Math.Min(workingArea.Right - w, x));
			y = Math.Max(workingArea.Top, Math.Min(workingArea.Bottom - h, y));
		}

		private void SnapSize(ref int w, ref int h)
		{
			int num = V(10f);
			ShelfPanel sibling = Sibling;
			if (sibling != null && !sibling.IsDisposed)
			{
				if (Math.Abs(w - sibling.Width) <= num)
				{
					w = sibling.Width;
				}
				if (Math.Abs(h - sibling.Height) <= num)
				{
					h = sibling.Height;
				}
			}
		}

		private void AlignToSibling()
		{
			ShelfPanel sibling = Sibling;
			if (sibling != null)
			{
				int left = sibling.Left;
				int num = base.Top;
				if (Math.Abs(num - sibling.Top) < V(20f))
				{
					num = sibling.Bottom + V(15f);
				}
				base.Location = new Point(left, num);
				SaveRect();
			}
		}

		private void MatchSibling()
		{
			ShelfPanel sibling = Sibling;
			if (sibling != null)
			{
				base.Size = new Size(sibling.Width, collapsed ? V(46f) : Math.Max(V(150f), sibling.Height));
				SaveRect();
			}
		}

		private void ResetPosition()
		{
			Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
			int num = base.Width;
			int num2 = base.Height;
			int num3 = workingArea.Right - num - V(26f);
			int num4 = workingArea.Top + V(56f) + index * (num2 + V(15f));
			if (num4 + num2 > workingArea.Bottom)
			{
				num4 = Math.Max(workingArea.Top, workingArea.Bottom - num2 - V(20f));
			}
			base.Location = new Point(num3, num4);
			SaveRect();
			ApplyShape(true);
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (menuOpen)
			{
				int num = MenuHit(e.Location);
				int num2 = ((num >= 0 && menuRows != null && num < menuRows.Count && !menuRows[num].Sep) ? num : (-1));
				Cursor = ((num2 >= 0) ? Cursors.Hand : Cursors.Default);
				if (num2 != menuHover)
				{
					menuHover = num2;
					Invalidate();
				}
				return;
			}
			if (press == "move" || press == "resize")
			{
				Hold(700);
				Point position = Cursor.Position;
				if (!started)
				{
					if (Math.Abs(position.X - dragStart.X) < V(4f) && Math.Abs(position.Y - dragStart.Y) < V(4f))
					{
						return;
					}
					started = true;
					Cursor = ((press == "resize") ? Cursors.SizeNWSE : Cursors.SizeAll);
				}
				if (press == "move")
				{
					int num3 = dragRect.X + position.X - dragStart.X;
					int num4 = dragRect.Y + position.Y - dragStart.Y;
					SnapMove(ref num3, ref num4, dragRect.Width, dragRect.Height);
					lastX = num3;
					lastY = num4;
					ApplyBounds(new Rectangle(num3, num4, base.Width, base.Height));
					PaintNow();
					return;
				}
				int num5 = position.X - dragStart.X;
				int num6 = position.Y - dragStart.Y;
				int num7 = V(240f);
				int num8 = V(150f);
				int num9 = dragRect.X;
				int num10 = dragRect.Y;
				int w = dragRect.Width;
				int num11 = dragRect.Height;
				if (resizeEdge.IndexOf('l') >= 0)
				{
					w = dragRect.Width - num5;
					num9 = dragRect.X + num5;
					if (w < num7)
					{
						w = num7;
						num9 = dragRect.Right - num7;
					}
				}
				if (resizeEdge.IndexOf('r') >= 0)
				{
					w = Math.Max(num7, dragRect.Width + num5);
				}
				if (resizeEdge.IndexOf('t') >= 0)
				{
					num11 = dragRect.Height - num6;
					num10 = dragRect.Y + num6;
					if (num11 < num8)
					{
						num11 = num8;
						num10 = dragRect.Bottom - num8;
					}
				}
				if (resizeEdge.IndexOf('b') >= 0)
				{
					num11 = Math.Max(num8, dragRect.Height + num6);
				}
				num11 = (collapsed ? V(46f) : num11);
				SnapSize(ref w, ref num11);

				// Same hard cap as the widget cards: six columns by six rows. Presets
				// are already inside this box; free resizing must not exceed it.
				int maxW = PresetW(MAX_COLS);
				int maxH = PresetH(MAX_ROWS);
				if (w > maxW)
				{
					w = maxW;
					if (resizeEdge.IndexOf('l') >= 0) num9 = dragRect.Right - maxW;
				}
				if (num11 > maxH)
				{
					num11 = maxH;
					if (resizeEdge.IndexOf('t') >= 0) num10 = dragRect.Bottom - maxH;
				}
				if (collapsed)
				{
					num11 = V(46f);
				}
				Rectangle workingArea = Screen.FromHandle(base.Handle).WorkingArea;
				if (num9 < workingArea.Left)
				{
					num9 = workingArea.Left;
				}
				if (num10 < workingArea.Top)
				{
					num10 = workingArea.Top;
				}
				if (num9 + w > workingArea.Right)
				{
					w = workingArea.Right - num9;
				}
				if (num10 + num11 > workingArea.Bottom)
				{
					num11 = workingArea.Bottom - num10;
				}
				ApplyBounds(new Rectangle(num9, num10, w, num11));
				PaintNow();
				return;
			}
			if (press == "cell")
			{
				Point position2 = Cursor.Position;
				if (Math.Abs(position2.X - dragStart.X) >= V(6f) || Math.Abs(position2.Y - dragStart.Y) >= V(6f))
				{
					int num12 = cellIndex;
					press = "";
					started = false;
					base.Capture = false;
					if (num12 >= 0 && num12 < Items[index].Count)
					{
						StartItemDrag(num12);
					}
				}
				return;
			}
			string text = HitAt(e.Location);
			string text2 = (text.StartsWith("cell:") ? "cell:sel" : text);
			if (text2 != hover)
			{
				hover = text2;
				Invalidate();
			}
			Cursor cursor;
			if (!text.StartsWith("resize:"))
			{
				switch (text)
				{
				default:
					if (!text.StartsWith("cell:"))
					{
						cursor = Cursors.Default;
						break;
					}
					goto case "menu";
				case "menu":
				case "plus":
					cursor = Cursors.Hand;
					break;
				case "move":
				case "head":
					cursor = Cursors.SizeAll;
					break;
				case "grip":
					cursor = Cursors.SizeNWSE;
					break;
				}
			}
			else
			{
				switch (text)
				{
				default:
					cursor = Cursors.SizeNESW;
					break;
				case "resize:tl":
				case "resize:br":
					cursor = Cursors.SizeNWSE;
					break;
				case "resize:t":
				case "resize:b":
					cursor = Cursors.SizeNS;
					break;
				case "resize:l":
				case "resize:r":
					cursor = Cursors.SizeWE;
					break;
				}
			}
			Cursor = cursor;
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if (hover != "")
			{
				hover = "";
				Invalidate();
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Right)
			{
				if (menuOpen)
				{
					CloseMenu();
					return;
				}
				string text = HitAt(e.Location);
				if (text.StartsWith("cell:"))
				{
					ShowItemMenu(int.Parse(text.Substring(5)), e.Location);
				}
				else
				{
					ShowMenu();
				}
			}
			else
			{
				if (e.Button != MouseButtons.Left)
				{
					return;
				}
				if (menuOpen)
				{
					List<Row> list = menuRows;
					int num = MenuHit(e.Location);
					CloseMenu();
					if (list != null && num >= 0 && num < list.Count && !list[num].Sep)
					{
						Action act = list[num].Act;
						if (act != null)
						{
							act();
						}
					}
					return;
				}
				string text2 = HitAt(e.Location);
				press = ((text2 == "grip" || text2.StartsWith("resize:")) ? "resize" : (text2.StartsWith("cell:") ? "cell" : ((text2 == "move" || text2 == "head") ? "move" : "")));
				resizeEdge = ((text2 == "grip") ? "br" : (text2.StartsWith("resize:") ? text2.Substring(7) : "br"));
				cellIndex = (text2.StartsWith("cell:") ? int.Parse(text2.Substring(5)) : (-1));
				pressAt = e.Location;
				dragStart = Cursor.Position;
				dragRect = base.Bounds;
				started = false;
				if (press != "")
				{
					base.Capture = true;
					Hold(1200);
				}
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			base.Capture = false;
			Hold(400);
			bool flag = started;
			bool flag2 = press == "move";
			press = "";
			started = false;
			if (flag)
			{
				if (flag2)
				{
					int num = lastX;
					int num2 = lastY;
					SnapMove(ref num, ref num2, base.Width, base.Height);
					base.Location = new Point(num, num2);
				}
				RepairGhost(dragRect, base.Bounds);
				SaveRect();
				ApplyShape(true);
			}
			else
			{
				if (e.Button != MouseButtons.Left)
				{
					return;
				}
				string text = HitAt(e.Location);
				if (text == "plus")
				{
					AddFiles();
				}
				else if (text == "menu")
				{
					ShowMenu();
				}
				else if (text.StartsWith("cell:"))
				{
					int num3 = int.Parse(text.Substring(5));
					if (selected == num3)
					{
						OpenItem(num3);
						return;
					}
					selected = num3;
					Invalidate();
				}
				else
				{
					selected = -1;
				}
			}
		}

		protected override void OnDoubleClick(EventArgs e)
		{
			base.OnDoubleClick(e);
			Point point = PointToClient(Cursor.Position);
			if (rHead.Contains(point))
			{
				SetCollapsed(!collapsed);
				return;
			}
			string text = HitAt(point);
			if (text.StartsWith("cell:"))
			{
				OpenItem(int.Parse(text.Substring(5)));
			}
		}

		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			if (menuOpen)
			{
				CloseMenu();
			}
			else if (!collapsed)
			{
				int num = MaxScroll();
				if (num > 0)
				{
					scroll = Math.Max(0, Math.Min(num, scroll - Math.Sign(e.Delta) * V(30f)));
					Invalidate();
				}
			}
		}

		private void SetCollapsed(bool value)
		{
			if (value)
			{
				expandedH = base.Height;
			}
			collapsed = value;
			base.Height = (value ? V(46f) : Math.Max(V(46f) + 2 * Pad + 3 * CellH, expandedH));
			SaveRect();
			Rebuild();
			Invalidate();
			ApplyShape(true);
		}

		private void OpenItem(int i)
		{
			if (i < 0 || i >= Items[index].Count)
			{
				return;
			}
			try
			{
				ProcessStartInfo processStartInfo = new ProcessStartInfo(Items[index][i]);
				processStartInfo.UseShellExecute = true;
				Process.Start(processStartInfo);
			}
			catch
			{
			}
		}

		private void Drop(DragEventArgs e)
		{
			hover = "";
			if (e.Data.GetDataPresent(Brand.Slug + "ShelfItem"))
			{
				string text = (string)e.Data.GetData(Brand.Slug + "ShelfItem");
				int num = text.IndexOf('\u0001');
				if (num > 0)
				{
					int fromBox = int.Parse(text.Substring(0, num));
					string path2 = text.Substring(num + 1);
					MoveInto(fromBox, path2, TargetIndex(PointToClient(new Point(e.X, e.Y))));
					e.Effect = DragDropEffects.Move;
					return;
				}
			}
			if (!e.Data.GetDataPresent(DataFormats.FileDrop))
			{
				return;
			}
			string[] array = (string[])e.Data.GetData(DataFormats.FileDrop);
			foreach (string path in array)
			{
				if (!string.IsNullOrEmpty(path) && !Items[index].Any((string x) => string.Equals(x, path, StringComparison.OrdinalIgnoreCase)))
				{
					Items[index].Add(path);
				}
			}
			Save();
			if (collapsed)
			{
				SetCollapsed(false);
			}
			Rebuild();
			Invalidate();
		}

		private void AddFiles()
		{
			OpenFileDialog openFileDialog = new OpenFileDialog();
			openFileDialog.Multiselect = true;
			openFileDialog.Title = "放进「" + Titles[index] + "」";
			using (OpenFileDialog openFileDialog2 = openFileDialog)
			{
				AllowActivate(true);
				DialogResult dialogResult;
				try
				{
					dialogResult = openFileDialog2.ShowDialog(this);
				}
				finally
				{
					AllowActivate(false);
					Sink();
				}
				if (dialogResult != DialogResult.OK)
				{
					return;
				}
				string[] fileNames = openFileDialog2.FileNames;
				foreach (string p in fileNames)
				{
					if (!Items[index].Any((string x) => string.Equals(x, p, StringComparison.OrdinalIgnoreCase)))
					{
						Items[index].Add(p);
					}
				}
				Save();
				if (collapsed)
				{
					SetCollapsed(false);
				}
				Rebuild();
				Invalidate();
			}
		}

		private void AddFolder()
		{
			FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog();
			folderBrowserDialog.Description = "选择要放进「" + Titles[index] + "」的文件夹";
			using (FolderBrowserDialog folderBrowserDialog2 = folderBrowserDialog)
			{
				AllowActivate(true);
				DialogResult dialogResult;
				try
				{
					dialogResult = folderBrowserDialog2.ShowDialog(this);
				}
				finally
				{
					AllowActivate(false);
					Sink();
				}
				if (dialogResult == DialogResult.OK)
				{
					string p = folderBrowserDialog2.SelectedPath;
					if (!string.IsNullOrEmpty(p) && !Items[index].Any((string x) => string.Equals(x, p, StringComparison.OrdinalIgnoreCase)))
					{
						Items[index].Add(p);
					}
					Save();
					if (collapsed)
					{
						SetCollapsed(false);
					}
					Rebuild();
					Invalidate();
				}
			}
		}

		private void ShowMenu()
		{
			List<Row> list = new List<Row>();
			list.Add(new Row("添加文件…", AddFiles));
			list.Add(new Row("添加文件夹…", AddFolder));
			list.Add(Row.Separator);
			list.Add(new Row(DesktopIcons.Hidden ? "显示桌面图标" : "隐藏桌面图标", delegate
			{
				DesktopIcons.SetHidden(!DesktopIcons.Hidden);
			}));
			list.Add(Row.Separator);
			list.Add(new Row("和另一个框左边缘对齐", AlignToSibling));
			list.Add(new Row("跟另一个框一样大", MatchSibling));
			list.Add(Row.Separator);
			list.Add(new Row("小号 · 2行×5列（10）", delegate
			{
				ApplyPreset(5, 2);
			}));
			list.Add(new Row("中号 · 3行×5列（15）", delegate
			{
				ApplyPreset(5, 3);
			}));
			list.Add(new Row("大号 · 4行×5列（20）", delegate
			{
				ApplyPreset(5, 4);
			}));
			list.Add(new Row("最大 · 6行×6列（36）", delegate
			{
				ApplyPreset(MAX_COLS, MAX_ROWS);
			}));
			list.Add(Row.Separator);
			list.Add(new Row(collapsed ? "展开这个框" : "折叠成一条", delegate
			{
				SetCollapsed(!collapsed);
			}));
			list.Add(new Row("回到右上角默认位置", ResetPosition));
			list.Add(Row.Separator);
			list.Add(new Row("清空这个框", delegate
			{
				if (Ask("清空「" + Titles[index] + "」里的全部条目？文件本身不会被删除。") == DialogResult.OK)
				{
					Items[index].Clear();
					Save();
					scroll = 0;
					Rebuild();
					Invalidate();
				}
			}));
			list.Add(new Row("关闭桌面收纳", ClosePanel));
			OpenMenu(list, PointToClient(Cursor.Position));
		}

		private void ShowItemMenu(int i, Point at)
		{
			if (i < 0 || i >= Items[index].Count)
			{
				return;
			}
			List<Row> list = new List<Row>();
			list.Add(new Row("打开", delegate
			{
				OpenItem(i);
			}));
			list.Add(Row.Separator);
			list.Add(new Row("往前挪一位", delegate
			{
				if (i > 0)
				{
					string item2 = Items[index][i];
					Items[index].RemoveAt(i);
					Items[index].Insert(i - 1, item2);
					selected = i - 1;
					Save();
					Rebuild();
					Invalidate();
				}
			}));
			list.Add(new Row("往后挪一位", delegate
			{
				if (i < Items[index].Count - 1)
				{
					string item = Items[index][i];
					Items[index].RemoveAt(i);
					Items[index].Insert(i + 1, item);
					selected = i + 1;
					Save();
					Rebuild();
					Invalidate();
				}
			}));
			list.Add(new Row("移到「" + Titles[1 - index] + "」", delegate
			{
				MoveToOther(i);
			}));
			list.Add(Row.Separator);
			list.Add(new Row("从框里移除", delegate
			{
				if (i < Items[index].Count)
				{
					Items[index].RemoveAt(i);
				}
				selected = -1;
				Save();
				Rebuild();
				Invalidate();
			}));
			OpenMenu(list, at);
		}

		private void OpenMenu(List<Row> rows, Point at)
		{
			if (fMenu == null)
			{
				fMenu = Typography.Text(9.6f);
			}
			menuRows = rows;
			menuOpen = true;
			menuHover = -1;
			LayoutMenu(at);
			Invalidate();
		}

		private void CloseMenu()
		{
			if (menuOpen)
			{
				menuOpen = false;
				menuRows = null;
				menuHover = -1;
				Invalidate();
			}
		}

		private void LayoutMenu(Point at)
		{
			if (menuRows == null)
			{
				return;
			}
			int menuW = MenuW;
			int num = 0;
			int num2 = 0;
			foreach (Row menuRow in menuRows)
			{
				if (menuRow.Sep)
				{
					num++;
				}
				else
				{
					num2++;
				}
			}
			int num3 = Math.Max(V(60f), base.Height - V(12f));
			int num4 = V(7f);
			int num5 = Math.Min(V(28f), Math.Max(V(13f), (num3 - num * num4) / Math.Max(1, num2)));
			fMenu = Typography.Text((num5 < V(22f)) ? 8.4f : 9.6f);
			int num6 = 0;
			foreach (Row menuRow2 in menuRows)
			{
				int num7 = (menuRow2.Sep ? num4 : num5);
				num6 += num7;
				menuRow2.Box = new Rectangle(0, num6 - num7, menuW, num7);
			}
			int num8 = at.X;
			if (num8 + menuW > base.Width - V(6f))
			{
				num8 = base.Width - V(6f) - menuW;
			}
			if (num8 < V(6f))
			{
				num8 = V(6f);
			}
			int num9 = at.Y;
			if (num9 + num6 > base.Height - V(6f))
			{
				num9 = base.Height - V(6f) - num6;
			}
			if (num9 < V(6f))
			{
				num9 = V(6f);
			}
			foreach (Row menuRow3 in menuRows)
			{
				menuRow3.Box.Offset(num8, num9);
			}
		}

		private void DrawMenu(Graphics g)
		{
			if (!menuOpen || menuRows == null)
			{
				return;
			}
			int num = int.MaxValue;
			int num2 = int.MaxValue;
			int num3 = 0;
			int num4 = 0;
			foreach (Row menuRow in menuRows)
			{
				num = Math.Min(num, menuRow.Box.Left);
				num2 = Math.Min(num2, menuRow.Box.Top);
				num3 = Math.Max(num3, menuRow.Box.Right);
				num4 = Math.Max(num4, menuRow.Box.Bottom);
			}
			Rectangle rectangle = Rectangle.FromLTRB(num, num2, num3, num4);
			for (int num5 = 3; num5 >= 1; num5--)
			{
				Rectangle rectangle2 = rectangle;
				rectangle2.Inflate(num5 * 2, num5 * 2);
				rectangle2.Offset(0, num5);
				using (GraphicsPath path = SetUi.Round(new RectangleF(rectangle2.X, rectangle2.Y, rectangle2.Width, rectangle2.Height), V(11f)))
				{
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(12, 0, 0, 0)))
					{
						g.FillPath(brush, path);
					}
				}
			}
			using (GraphicsPath path2 = SetUi.Round(new RectangleF(rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height), V(11f)))
			{
				using (SolidBrush brush2 = new SolidBrush(Palette.CardLight))
				{
					g.FillPath(brush2, path2);
				}
				using (Pen pen = new Pen(Color.FromArgb(34, 0, 0, 0), 1f))
				{
					g.DrawPath(pen, path2);
				}
			}
			TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
			for (int i = 0; i < menuRows.Count; i++)
			{
				Row row = menuRows[i];
				if (row.Sep)
				{
					using (Pen pen2 = new Pen(Color.FromArgb(24, 0, 0, 0), 1f))
					{
						g.DrawLine(pen2, row.Box.Left + V(10f), row.Box.Top + row.Box.Height / 2, row.Box.Right - V(10f), row.Box.Top + row.Box.Height / 2);
					}
					continue;
				}
				if (i == menuHover)
				{
					using (GraphicsPath path3 = SetUi.Round(new RectangleF(row.Box.X + V(4f), row.Box.Y + 1, row.Box.Width - V(8f), row.Box.Height - 2), V(7f)))
					{
						using (SolidBrush brush3 = new SolidBrush(Palette.Accent))
						{
							g.FillPath(brush3, path3);
						}
					}
				}
				Color foreColor = ((i == menuHover) ? Color.White : Palette.TextPrimary);
				TextRenderer.DrawText(g, row.Text, fMenu, new Rectangle(row.Box.X + V(12f), row.Box.Y, row.Box.Width - V(20f), row.Box.Height), foreColor, flags);
			}
		}

		private int MenuHit(Point p)
		{
			if (!menuOpen || menuRows == null)
			{
				return -2;
			}
			for (int i = 0; i < menuRows.Count; i++)
			{
				if (menuRows[i].Box.Contains(p))
				{
					return i;
				}
			}
			return -2;
		}

		private DialogResult Ask(string text)
		{
			try
			{
				Activate();
				SetForegroundWindow(base.Handle);
			}
			catch
			{
			}
			try
			{
				return MessageBox.Show(this, text, "桌面收纳", MessageBoxButtons.OKCancel, MessageBoxIcon.Question);
			}
			finally
			{
				Sink();
			}
		}

		[DllImport("user32.dll")]
		private static extern bool SetForegroundWindow(IntPtr hWnd);

		private void MoveToOther(int i)
		{
			if (i < 0 || i >= Items[index].Count)
			{
				return;
			}
			ShelfPanel sibling = Sibling;
			if (sibling != null && !sibling.IsDisposed)
			{
				string path = Items[index][i];
				Items[index].RemoveAt(i);
				if (!Items[1 - index].Any((string x) => string.Equals(x, path, StringComparison.OrdinalIgnoreCase)))
				{
					Items[1 - index].Add(path);
				}
				selected = -1;
				Save();
				Rebuild();
				Invalidate();
				sibling.Rebuild();
				sibling.Invalidate();
			}
		}

		protected override void OnFormClosing(FormClosingEventArgs e)
		{
			if (!Hiding && cards != null && cards.Contains(this))
			{
				e.Cancel = true;
				ClosePanel();
			}
			else
			{
				base.OnFormClosing(e);
			}
		}

		public static int Shot(string path)
		{
			try
			{
				Application.EnableVisualStyles();
				Load();
				ShelfPanel shelfPanel = new ShelfPanel(0);
				ShelfPanel shelfPanel2 = new ShelfPanel(1);
				shelfPanel.Show();
				shelfPanel2.Show();
				Stopwatch stopwatch = Stopwatch.StartNew();
				while (stopwatch.ElapsedMilliseconds < 2500)
				{
					Application.DoEvents();
					bool flag = true;
					for (int i = 0; i < Items[0].Count; i++)
					{
						if (Icon(Items[0][i]) == null)
						{
							flag = false;
						}
					}
					for (int j = 0; j < Items[1].Count; j++)
					{
						if (Icon(Items[1][j]) == null)
						{
							flag = false;
						}
					}
					if (flag && stopwatch.ElapsedMilliseconds > 300)
					{
						break;
					}
					Thread.Sleep(60);
				}
				shelfPanel.Invalidate();
				shelfPanel2.Invalidate();
				Application.DoEvents();
				int num = (int)Math.Round(15f * shelfPanel.s);
				int num2 = shelfPanel.Width;
				int num3 = shelfPanel.Height + num + shelfPanel2.Height;
				using (Bitmap bitmap = new Bitmap(num2, num3))
				{
					using (Graphics graphics = Graphics.FromImage(bitmap))
					{
						graphics.Clear(Color.FromArgb(22, 26, 38));
						using (Bitmap bitmap2 = new Bitmap(shelfPanel.Width, shelfPanel.Height))
						{
							shelfPanel.DrawToBitmap(bitmap2, new Rectangle(0, 0, shelfPanel.Width, shelfPanel.Height));
							graphics.DrawImage(bitmap2, 0, 0);
						}
						using (Bitmap bitmap3 = new Bitmap(shelfPanel2.Width, shelfPanel2.Height))
						{
							shelfPanel2.DrawToBitmap(bitmap3, new Rectangle(0, 0, shelfPanel2.Width, shelfPanel2.Height));
							graphics.DrawImage(bitmap3, 0, shelfPanel.Height + num);
						}
					}
					bitmap.Save(path, ImageFormat.Png);
				}
				shelfPanel.Hiding = true;
				shelfPanel.Close();
				shelfPanel2.Hiding = true;
				shelfPanel2.Close();
				return 0;
			}
			catch (Exception ex)
			{
				Program.Log("SHELF shot: " + ex);
				return 1;
			}
		}
	}
}
