using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace VineDock
{
	internal sealed class MissionControl : Form
	{
		private sealed class Tile
		{
			public string Name;

			public string Target;

			public Bitmap Icon;

			public Rectangle Rect;

			public Rectangle IconRect;



			public bool IsFile;
            public Action QuickAction;


			public string Shown
			{
				get
				{
					return ItemNames.Display(Target, Name);
				}
			}
		}

		private enum DropKind
		{
			None,
			Before,
			After,
			Remove,
			ToMine,
			ToSystem
		}

		private const int BarClearance = 40;

		private const int DockClearance = 150;

		private const int SideMargin = 64;

		private const int TileH = 160;

		private const int TileIcon = 96;

		private const int PanelBaseW = 1480;

		private const int PanelBaseH = 960;

		private const string DrawerFolder = "不常用";

		private const int DrawerH = 60;

		private const int DrawerGap = 10;

		private const double OpenSecs = 0.16;

		private const double CloseSecs = 0.1;

		private const int PillH = 60;

		private const bool PerfLog = false;

		private const int CornerSize = 96;

	
		private static MissionControl current;

		private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();

		private readonly FrameClock clock = new FrameClock();

		private VsyncDriver vsync;

		private readonly Backdrop backdrop = new Backdrop(Blur.Tint(120, 8, 10, 18));

		private readonly Font titleFont = Typography.Text(10.5f, Weight.Medium);

		private readonly Font tileNameFont = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Regular, GraphicsUnit.Point);

		private readonly Font smallFont = Typography.Caption();


		private readonly Font searchFont = Typography.Text(12f);

		private readonly Font pillFont = Typography.Text(16f);

		private readonly System.Windows.Forms.Timer caretTimer = new System.Windows.Forms.Timer();

		private IntPtr previousForeground;

		private bool hold;

		private long spareBorn;

		private static MissionControl spare;



		private readonly List<Tile> allTiles = new List<Tile>();

		private List<Tile> tiles = new List<Tile>();

		private static readonly Dictionary<string, Bitmap> tileIconCache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

		private static readonly HashSet<string> iconsFailed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		private static readonly HashSet<string> iconsLoading = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		private readonly Dictionary<string, Bitmap> exeIcons = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);


		// 我的软件 / 系统自带 tabs are optional now: the "..." menu and Settings toggle this on demand.
		private static bool SplitEnabled()
		{
			return string.Equals(SetCfg.Get("launchpad-split"), "on", StringComparison.OrdinalIgnoreCase);
		}

		private static bool TwoColumnDefaultEnabled()
		{
			return !string.Equals(SetCfg.Get("launchpad-two-column"), "off", StringComparison.OrdinalIgnoreCase);
		}

		private bool DualColumnActive
		{
			get
			{
				return TwoColumnDefaultEnabled() && openFolder == null && search.Length == 0;
			}
		}

		private void ToggleTwoColumn()
		{
			SetCfg.Set("launchpad-two-column", TwoColumnDefaultEnabled() ? "off" : null, false);
			selected = -1;
			hover = -1;
			frequentHover = -1;
			scroll = new Spring(0.0);
			scrollGoal = 0.0;
			lastStaticKey = int.MinValue;
			ApplyFilter();
			LayoutAll();
			dirty = true;
			Kick();
		}

		private Surface surface;

		private string search = "";

		private List<Tile> fileTiles = new List<Tile>();

		private int fileSeq;

		private double prog;

		private double fadeGoal = 1.0;

		private long tTrig;

		private long tShot;

		private long tBuilt;

		private long tTiles;

		private long tLay;

		private long tRend;

		private bool firstLogged;

		private int riseMax = -1;

		private readonly double[] animDt = new double[128];

		private int animN;

		private Spring scroll = new Spring(0.0);

		private double scrollGoal;

		private double maxScroll;

		private string openFolder;

		private bool renaming;

		private string renameBuffer = "";

		private bool closing;

		private bool dirty = true;

		private bool suppressRestore;

		private volatile bool disposedFlag;

		private int hover = -1;

		private Rectangle hoverDirty;

		private bool hoverAction;

		private int selected = -1;

		private List<Tile> frequentTiles = new List<Tile>();

		private int frequentHover = -1;

		private readonly Font paneFont = Typography.Text(11.5f, Weight.Semibold);

		private const int FrequentMax = 10;

		private const int PaneHeaderH = 36;

		private int columns = 1;

		private Tile dragTile;

		private Point dragStart;


		private Tile dragSource;

		private Tile dropTile;

		private DropKind dropKind;

		private Point dragPoint;

		private readonly ImageAttributes ghostAttr = MakeGhostAttributes();

		private bool prewarmCtor;

		private Thread pendingLoader;

		private static readonly string[] SystemNames = new string[35]
		{
			"设置", "文件资源管理器", "任务管理器", "控制面板", "命令提示符", "运行", "windows 工具", "windows powershell", "远程桌面连接", "microsoft edge",
			"计算器", "画图", "记事本", "截图工具", "时钟", "相机", "照片", "媒体播放器", "录音机", "地图",
			"天气", "邮件", "日历", "人脉", "手机连接", "game bar", "windows terminal", "xbox", "microsoft store", "获取帮助",
			"入门", "反馈中心", "便笺", "纸牌", "新闻"
		};

		private static readonly string[] SystemPackagePrefixes = new string[17]
		{
			"microsoft.windows", "microsoft.bing", "microsoft.zune", "microsoft.gethelp", "microsoft.getstarted", "microsoft.people", "microsoft.windowscommunicationsapps", "microsoft.xbox", "microsoft.gamingapp", "microsoft.yourphone",
			"microsoft.screensketch", "microsoft.paint", "microsoft.windowsstore", "microsoft.storepurchaseapp", "microsoft.mediaplayer", "microsoft.powershell", "microsoft.desktopappinstaller"
		};

		private static readonly string[] PurposeCats = new string[8] { "游戏", "社交", "影音", "设计创作", "办公学习", "浏览阅读", "工具", "其他" };

		private string[] cats = new string[0];

		private string category = "其他";

		private int chipScroll;

		private int chipHover = -1;

		private int chipTotal;

		private readonly List<Rectangle> chipRects = new List<Rectangle>();

		
		private long pBg;

		private long pBlit;

		private long pPresent;

		private long pMask;

		private long pTiles;

		private int perfSmall;

		private int perfFull;

		private long perfArea;

		private long pEnsure;

		private long pHover;

		private long tHoverQ;

		private double latSum;

		private double latMax;

		private int latN;

		private int perfLatN;

		private Rectangle caretRect;

		private Rectangle caretBox;

		private float caretCx;

		private Bitmap caretPatch;

		private int lastTrimTick;

		private string stepLog = "";

		private int nRender;

		private long tFirstPres;

		private string rdbg;

		private Bitmap glassComp;

		private Bitmap deskBlur;

		private static readonly Color PanelTint = Color.FromArgb(96, 36, 38, 48);

		private Bitmap pendingShot;

		// Full-screen picture taken before this overlay appears. Window tiles are cropped out of it instead of asking each
		// app to draw itself through PrintWindow, which is what used to leave Chromium/CEF/Qt windows white or black.
		private Bitmap cardShot;

		private Bitmap glassPre;

		private Task<Bitmap> blurTask;

		private static Bitmap sGrid;

		private static int sGridStamp;

		private static HashSet<string> sGridIcons;

		private int lastStaticKey = int.MinValue;

		private Bitmap gridCache;

		private int gridStamp;

		private readonly HashSet<Tile> gridHasIcon = new HashSet<Tile>();

	
		private static readonly Color GridBackground = Color.FromArgb(0, 0, 0, 0);

		private readonly Dictionary<string, Bitmap> sizedIcons = new Dictionary<string, Bitmap>();

		private MenuPopup tileMenu;

		private double Eased
		{
			get
			{
				if (!closing)
				{
					return Quart(prog);
				}
				return 1.0 - Tokens.EaseIn(1.0 - prog);
			}
		}

		private double FadeEased
		{
			get
			{
				double num = Math.Min(1.0, prog * (closing ? 1.0 : 2.2));
				if (!closing)
				{
					return Quart(num);
				}
				return 1.0 - Tokens.EaseIn(1.0 - num);
			}
		}

		public static bool IsOpen
		{
			get
			{
				if (current != null && !current.IsDisposed)
				{
					return !current.closing;
				}
				return false;
			}
		}

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams createParams = base.CreateParams;
				createParams.ExStyle |= 524416;
				return createParams;
			}
		}

		private Rectangle ContentArea
		{
			get
			{
				Rectangle panelRect = PanelRect;
				int num = SplitEnabled() ? ChipRow.Bottom + 8 : PillRect.Bottom + 12;
				int num2 = panelRect.Bottom - 14;
				return new Rectangle(panelRect.Left + 24, num, panelRect.Width - 48, Math.Max(80, num2 - num));
			}
		}

		private Rectangle FolderNameRect
		{
			get
			{
				Rectangle panelRect = PanelRect;
				return new Rectangle(panelRect.Left + (panelRect.Width - 380) / 2, panelRect.Top + 18, 380, 38);
			}
		}

		private Rectangle PillRect
		{
			get
			{
				Rectangle panelRect = PanelRect;
				int num = Math.Max(360, Math.Min(780, (int)((double)panelRect.Width * 0.37)));
				return new Rectangle(panelRect.Left + 26, panelRect.Top + 16, num, 60);
			}
		}

		private Rectangle PanelRect
		{
			get
			{
				return PanelRectFor(base.Width, base.Height);
			}
		}

		// One canonical Launchpad frame for every row/column setting and both single/dual modes.
		// Only a viewport smaller than the baseline shrinks it, so it can never overflow the screen.
		private static Rectangle PanelRectFor(int viewportWidth, int viewportHeight)
		{
			int maxW = Math.Max(960, viewportWidth - 96);
			int maxH = Math.Max(640, viewportHeight - 160);
			int num = Math.Min(PanelBaseW, maxW);
			int num2 = Math.Min(PanelBaseH, maxH);
			int num3 = (viewportWidth - num) / 2;
			int num4 = Math.Max(24, (viewportHeight - num2) / 2);
			return new Rectangle(num3, num4, num, num2);
		}

		private Rectangle ChipRow
		{
			get
			{
				Rectangle panelRect = PanelRect;
				return new Rectangle(panelRect.Left + 24, PillRect.Bottom + 14, panelRect.Width - 48, 38);
			}
		}

		private Rectangle SortRect
		{
			get
			{
				Rectangle panelRect = PanelRect;
				return new Rectangle(panelRect.Right - 26 - 46, panelRect.Top + 16 + 7, 46, 46);
			}
		}

		private Rectangle DualRect
		{
			get
			{
				Rectangle sortRect = SortRect;
				return new Rectangle(sortRect.Left - 12 - 88, sortRect.Top + 4, 88, 38);
			}
		}

		private Rectangle PanelClip
		{
			get
			{
				Rectangle panelRect = PanelRect;
				Rectangle contentArea = ContentArea;
				return new Rectangle(panelRect.Left, contentArea.Top - 10, panelRect.Width, panelRect.Bottom - 12 - (contentArea.Top - 10));
			}
		}

		private Rectangle FolderBackRect
		{
			get
			{
				Rectangle panelRect = PanelRect;
				return new Rectangle(panelRect.Left + 24, panelRect.Top + 18, 128, 38);
			}
		}

		private static string PinKey(Tile t)
		{
			return t.Target;
		}

		[DllImport("user32.dll")]
		private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

		[DllImport("user32.dll")]
		private static extern bool GetWindowRect(IntPtr hwnd, out Win32.RECT rect);

		private static double Quart(double t)
		{
			t = 1.0 - Math.Max(0.0, Math.Min(1.0, t));
			return 1.0 - t * t * t * t;
		}

		private static ImageAttributes MakeGhostAttributes()
		{
			ImageAttributes imageAttributes = new ImageAttributes();
			imageAttributes.SetColorMatrix(new ColorMatrix
			{
				Matrix33 = 0.85f
			});
			return imageAttributes;
		}

		public static void Toggle(bool apps)
		{
			if (current != null && !current.IsDisposed)
			{
				if (!current.closing)
				{
					current.BeginClose();
				}
				return;
			}
			long timestamp = Stopwatch.GetTimestamp();
			MissionControl missionControl = spare;
			spare = null;
			if (missionControl != null && (missionControl.IsDisposed || Environment.TickCount - missionControl.spareBorn > 300000 || missionControl.Bounds != DockForm.DockScreen.Bounds))
			{
				try
				{
					missionControl.Close();
				}
				catch
				{
				}
				missionControl = null;
			}
			if (missionControl != null)
			{
				current = missionControl;
				missionControl.WakeFromSpare(timestamp);
			}
			else
			{
				current = new MissionControl();
			}
			current.tTrig = timestamp;
			current.Show();
			long timestamp2 = Stopwatch.GetTimestamp();
			WinUtil.Focus(current.Handle);
			long timestamp3 = Stopwatch.GetTimestamp();
			current.Activate();
			long timestamp4 = Stopwatch.GetTimestamp();
			RaiseChrome();
			long timestamp5 = Stopwatch.GetTimestamp();
			double num = (double)Stopwatch.Frequency / 1000.0;
			current.stepLog = string.Format(" T[show {0:0} focus {1:0} activate {2:0} chrome {3:0}]", (double)(timestamp2 - timestamp) / num, (double)(timestamp3 - timestamp2) / num, (double)(timestamp4 - timestamp3) / num, (double)(timestamp5 - timestamp4) / num);
		}

		private static void RaiseChrome()
		{
			foreach (Form item in Application.OpenForms.Cast<Form>().ToList())
			{
				if (item is TopBar)
				{
					DockForm.KeepOnTop(item);
				}
			}
			if (DockForm.Instance != null)
			{
				DockForm.Instance.Reassert();
			}
		}

		protected override void OnDeactivate(EventArgs e)
		{
			base.OnDeactivate(e);
			if (closing || disposedFlag)
			{
				return;
			}
			BeginInvoke((Action)delegate
			{
				if (!closing && !disposedFlag)
				{
					IntPtr foregroundWindow = Win32.GetForegroundWindow();
					if (!(foregroundWindow == IntPtr.Zero) && !(foregroundWindow == base.Handle))
					{
						uint pid;
						GetWindowThreadProcessId(foregroundWindow, out pid);
						if (pid != (uint)Process.GetCurrentProcess().Id)
						{
							suppressRestore = true;
							BeginClose();
						}
					}
				}
			});
		}

		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

		protected override void OnActivated(EventArgs e)
		{
			base.OnActivated(e);
			if (!closing)
			{
				BeginInvoke(new Action(RaiseChrome));
			}
		}

		public static void Dismiss()
		{
			if (current != null && !current.IsDisposed)
			{
				current.BeginClose();
			}
		}

		public static void DismissForLaunch()
		{
			if (current != null && !current.IsDisposed && !current.closing)
			{
				current.suppressRestore = true;
				current.BeginClose();
			}
		}

		public static void ShowApps()
		{
			Toggle(true);
		}

		// Settings just changed the Launchpad grid: relayout the open panel in place.
		public static void RefreshLaunchpadGrid()
		{
			if (current == null || current.IsDisposed) return;
			try
			{
				current.BeginInvoke((Action)delegate
				{
					if (current == null || current.IsDisposed || current.closing) return;
					current.lastStaticKey = int.MinValue;
					current.ApplyFilter();
					current.LayoutAll();
					current.dirty = true;
					current.Invalidate();
				});
			}
			catch { }
		}

		private MissionControl(bool prewarm = false)
		{
			hold = prewarm;
			prewarmCtor = prewarm;
			previousForeground = (prewarm ? IntPtr.Zero : Win32.GetForegroundWindow());
			backdrop.AlwaysOnTop = true;
			base.TopMost = true;
			ZOrder.Assign(this, ZOrder.LayerOverlay);
			base.FormBorderStyle = FormBorderStyle.None;
			base.ShowInTaskbar = false;
			base.StartPosition = FormStartPosition.Manual;
			base.Bounds = DockForm.DockScreen.Bounds;
			blurTask = null;
			if (!prewarm)
			{
				try
				{
					Bitmap image = new Bitmap(base.Width, base.Height, PixelFormat.Format32bppPArgb);
					using (Graphics graphics = Graphics.FromImage(image))
					{
						graphics.CopyFromScreen(base.Bounds.Location, Point.Empty, base.Bounds.Size);
					}
					pendingShot = image;
					try { cardShot = new Bitmap(image); } catch { cardShot = null; }
				}
				catch
				{
					blurTask = null;
				}
			}
			tShot = Stopwatch.GetTimestamp();
			Stopwatch stopwatch = Stopwatch.StartNew();
			BuildTiles();
			Program.Slow("MC BuildTiles", stopwatch);
			tTiles = Stopwatch.GetTimestamp();
			stopwatch.Restart();
			LayoutAll();
			Program.Slow("MC LayoutAll", stopwatch);
			tLay = Stopwatch.GetTimestamp();
			deskBlur = null;
			if (glassComp != null)
			{
				glassComp.Dispose();
				glassComp = null;
			}
			tBuilt = Stopwatch.GetTimestamp();
			caretTimer.Interval = 55;
			caretTimer.Tick += delegate
			{
				PulseCaret();
			};
			if (!prewarm)
			{
				caretTimer.Start();
			}
			AllowDrop = true;
			vsync = new VsyncDriver(this, Step);
			timer.Interval = 8;
			timer.Tick += delegate
			{
				if (!hold)
				{
					Step();
				}
			};
			clock.Reset();
			if (prewarm)
			{
				spareBorn = Environment.TickCount;
				stopwatch.Restart();
				IntPtr handle = base.Handle;
				Program.Slow("MC Handle", stopwatch);
				dirty = false;
				prewarmCtor = false;
				if (pendingLoader != null)
				{
					pendingLoader.Start();
					pendingLoader = null;
				}
			}
			else
			{
				timer.Start();
			}
		}

		public static void Prewarm()
		{
			if (spare != null || current != null)
			{
				return;
			}
			Stopwatch sw = Stopwatch.StartNew();
			try
			{
				spare = new MissionControl(true);
			}
			catch
			{
				spare = null;
				return;
			}
			Program.Slow("MC prewarm ctor", sw);
			System.Windows.Forms.Timer rt = new System.Windows.Forms.Timer
			{
				Interval = 2500
			};
			rt.Tick += delegate
			{
				rt.Stop();
				rt.Dispose();
				MissionControl missionControl = spare;
				if (missionControl != null && !missionControl.IsDisposed && !missionControl.disposedFlag && current == null)
				{
					Stopwatch sw2 = Stopwatch.StartNew();
					Beat.Set("mc.prewarm2");
					try
					{
						missionControl.lastStaticKey = int.MinValue;
						missionControl.Render();
					}
					catch
					{
					}
					Program.Slow("MC prewarm render", sw2);
					MemTrim.Soon(500);
				}
			};
			rt.Start();
		}


		private void WakeFromSpare(long tt)
		{
			previousForeground = Win32.GetForegroundWindow();
			try
			{
				Bitmap image = new Bitmap(base.Width, base.Height, PixelFormat.Format32bppPArgb);
				using (Graphics graphics = Graphics.FromImage(image))
				{
					graphics.CopyFromScreen(base.Bounds.Location, Point.Empty, base.Bounds.Size);
				}
				pendingShot = image;
				try { cardShot = new Bitmap(image); } catch { cardShot = null; }
			}
			catch
			{
			}
			tShot = (tTiles = (tLay = (tBuilt = Stopwatch.GetTimestamp())));
			hold = false;
			closing = false;
			suppressRestore = false;
			prog = 0.0;
			fadeGoal = 1.0;
			tTrig = tt;
			clock.Reset();
			caretTimer.Start();
			timer.Start();
		}

		protected override void OnHandleCreated(EventArgs e)
		{
			base.OnHandleCreated(e);
			Render();
		}

		private void BeginClose()
		{
			if (!closing && !hold)
			{
				closing = true;
				fadeGoal = 0.0;
				clock.Reset();
				Kick();
			}
		}

		private void Kick()
		{
			if (!vsync.Active)
			{
				timer.Stop();
				vsync.Wake();
			}
		}

		// Wheel input is painted on the UI thread before the message returns. Waiting for the next
		// vsync tick added a visible frame of delay; the dock's own panels paint immediately, so the
		// Launchpad grid should follow the wheel with the same zero-frame feel.
		private void PaintScrollNow()
		{
			if (!base.IsHandleCreated || disposedFlag || closing)
			{
				dirty = true;
				Kick();
				return;
			}
			dirty = false;
			try { Render(); }
			catch (Exception ex)
			{
				// Never let one wheel paint take the whole Launchpad down; fall back to the frame loop.
				dirty = true;
				Program.Log("MC wheel paint: " + ex.Message);
				Kick();
			}
		}

		protected override void OnFormClosed(FormClosedEventArgs e)
		{
			disposedFlag = true;
            ReleaseSearchIcons(fileTiles);
			timer.Stop();
			caretTimer.Stop();
			vsync.Dispose();
			base.OnFormClosed(e);
			if (cardShot != null)
			{
				lock (cardShot) { cardShot.Dispose(); cardShot = null; }
			}
			foreach (Bitmap value in exeIcons.Values)
			{
				if(value!=null)value.Dispose();
			}
			if (surface != null)
			{
				surface.Dispose();
			}
			if (gridCache != null)
			{
				if (sGrid != null)
				{
					sGrid.Dispose();
				}
				sGrid = gridCache;
				sGridStamp = gridStamp;
				sGridIcons = new HashSet<string>();
				foreach (Tile item in gridHasIcon)
				{
					if (item.Target != null)
					{
						sGridIcons.Add(item.Target);
					}
				}
				gridCache = null;
			}
			backdrop.Dispose();
			if (current == this)
			{
				current = null;
			}
			MemTrim.Soon(2500);
			MemTrim.TrimWorkingSet();
			if (!suppressRestore)
			{
				WinUtil.Focus(previousForeground);
			}
		}



		private void BuildTiles()
		{
			List<KeyValuePair<string, string>> list;
			lock (AppDirectory.Names)
			{
				list = AppDirectory.Apps.ToList();
			}
			if (list.Count == 0)
			{
				ThreadPool.QueueUserWorkItem(delegate
				{
					AppDirectory.Build();
					for (int i = 0; i < 200; i++)
					{
						if (base.IsHandleCreated)
						{
							break;
						}
						if (disposedFlag)
						{
							break;
						}
						Thread.Sleep(50);
					}
					try
					{
						BeginInvoke((Action)delegate
						{
							allTiles.Clear();
							BuildTiles();
							LayoutAll();
							dirty = true;
						});
					}
					catch
					{
					}
				});
				return;
			}
			ThreadPool.QueueUserWorkItem(delegate
			{
				if (!AppDirectory.Refresh())
				{
					return;
				}
				try
				{
					BeginInvoke((Action)delegate
					{
						if (!disposedFlag)
						{
							allTiles.Clear();
							BuildTiles();
							LayoutAll();
							dirty = true;
							Kick();
						}
					});
				}
				catch
				{
				}
			});
			HashSet<string> hashSet = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
			foreach (KeyValuePair<string, string> item in list.OrderBy((KeyValuePair<string, string> a) => a.Key, StringComparer.CurrentCultureIgnoreCase))
			{
				if (item.Key.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0 || item.Key.IndexOf("卸载", StringComparison.OrdinalIgnoreCase) >= 0 || item.Key.IndexOf("卸載", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					continue;
				}
				string text = ItemNames.Display("shell:AppsFolder\\" + item.Value, item.Key);
				if (!IsLaunchpadHelper(item.Key + " | " + text + " | " + item.Value) && hashSet.Add(text))
				{
					Tile tile = new Tile();
					tile.Name = item.Key;
					tile.Target = "shell:AppsFolder\\" + item.Value;
					Tile tile2 = tile;
					lock (tileIconCache)
					{
						tileIconCache.TryGetValue(tile2.Target, out tile2.Icon);
					}
					allTiles.Add(tile2);
				}
			}
			// Programs the user added by dropping a file into the Launchpad. Their icons are filled in by
			// the same background loader that handles Start Menu tiles below.
			foreach (string[] extra in LaunchpadExtra.Items())
			{
				string path = extra[1];
				string key = Path.GetFileNameWithoutExtension(path);
				if (hashSet.Add(key))
				{
					Tile tile3 = new Tile();
					tile3.Name = key;
					tile3.Target = path;
					tile3.IsFile = true;
					Tile tile4 = tile3;
					lock (tileIconCache)
					{
						tileIconCache.TryGetValue(tile4.Target, out tile4.Icon);
					}
					allTiles.Add(tile4);
				}
			}
			SortAllTiles();
			ApplyFilter();
			List<Tile> work;
			lock (tileIconCache)
			{
				work = allTiles.Where((Tile t) => t.Icon == null && !iconsFailed.Contains(t.Target) && iconsLoading.Add(t.Target)).ToList();
			}
			if (work.Count == 0)
			{
				return;
			}
			Thread thread = new Thread((ThreadStart)delegate
			{
				foreach (Tile item2 in work)
				{
					Bitmap bitmap = IconChoice.Custom(item2.Target, item2.Name);
					if (bitmap != null)
					{
						Bitmap value = DockForm.Tile(bitmap);
						lock (tileIconCache)
						{
							tileIconCache[item2.Target] = value;
						}
						item2.Icon = value;
						dirty = true;
					}
					else
					{
						bool flag = Pwa.IsWebAppId(Pwa.IdOfTarget(item2.Target));
						Bitmap bitmap2 = (flag ? null : DockForm.LaunchpadSettingsArtwork(item2.Name));
						if (bitmap2 == null && !flag)
						{
							bitmap2 = IconPack.ForName(item2.Name);
						}
						if (bitmap2 != null)
						{
							lock (tileIconCache)
							{
								tileIconCache[item2.Target] = bitmap2;
							}
							item2.Icon = bitmap2;
							dirty = true;
						}
						else
						{
							Bitmap bitmap3 = (flag ? Pwa.IconForId(Pwa.IdOfTarget(item2.Target), item2.Name) : null);
							// UWP entries have no .lnk icon and shell:AppsFolder can return the blue
							// placeholder on a fresh PC. Read the package manifest logo first.
							if (bitmap3 == null) bitmap3 = UwpIcons.Load(item2.Target, 96);
							// The AppsFolder entry points at the target exe, so a shortcut's own icon
							// (VineDock 镜像 -> mirror.ico) is lost. Prefer the Start-menu icon file.
							if (bitmap3 == null)
							{
								string shortcutIcon = AppDirectory.ShortcutIcon(item2.Name);
								if (!string.IsNullOrEmpty(shortcutIcon)) bitmap3 = ShellIcons.Load(shortcutIcon, 96);
							}
							if (bitmap3 == null) bitmap3 = ShellIcons.Load(item2.Target, 96);
							if (bitmap3 == null)
							{
								bitmap3 = ShellIcons.Generic(item2.Name, 96);
							}
							if (bitmap3 == null)
							{
								lock (tileIconCache)
								{
									iconsFailed.Add(item2.Target);
								}
							}
							else
							{
								Bitmap value2 = DockForm.AppTileFor(item2.Target, bitmap3);
								lock (tileIconCache)
								{
									tileIconCache[item2.Target] = value2;
								}
								item2.Icon = value2;
								dirty = true;
							}
						}
					}
				}
			});
			thread.IsBackground = true;
			thread.Name = "MissionControl icons";
			Thread thread2 = thread;
			thread2.SetApartmentState(ApartmentState.STA);
			thread2.Priority = ThreadPriority.BelowNormal;
			if (prewarmCtor)
			{
				pendingLoader = thread2;
			}
			else
			{
				thread2.Start();
			}
		}

		internal static bool IsLaunchpadHelper(string name)
		{
			string text = Regex.Replace((name ?? "").Normalize(NormalizationForm.FormKC).ToLowerInvariant(), "[^0-9a-z\\u4e00-\\u9fff]+", " ");
			// VineDock's own Start-menu helpers (safe mode, restore taskbar, settings, mirror) reuse the
			// VineDock icon; Launchpad keeps only the main VineDock app so the grid does not fill up
			// with look-alike utility entries. The main entry has none of these helper names.
			if (text.Contains("恢复 windows 任务栏")) return true;
			if (text.Contains("vinedock") && (text.Contains("安全模式") || text.Contains("设置") || text.Contains("镜像"))) return true;
			if (!text.Contains("intel graphics") && !text.Contains("realtek audio") && !text.Contains("nvidia control panel") && !text.Contains("windows 安全中心") && !text.Contains("windows security") && !text.Contains("toolknit") && !text.Contains("toolknit desktop") && !text.Contains("tookit"))
			{
				return text.Contains("toolkit desktop");
			}
			return true;
		}


		public static void ResetIcons()
		{
			Preload();
		}

		public static void IconsChanged()
		{
			lock (tileIconCache)
			{
				tileIconCache.Clear();
				iconsFailed.Clear();
				iconsLoading.Clear();
			}
			MissionControl[] array = new MissionControl[2] { current, spare };
			foreach (MissionControl missionControl in array)
			{
				if (missionControl != null && !missionControl.IsDisposed && !missionControl.disposedFlag)
				{
					try
					{
						missionControl.allTiles.Clear();
						missionControl.BuildTiles();
						missionControl.LayoutAll();
						missionControl.dirty = true;
						missionControl.lastStaticKey = int.MinValue;
					}
					catch
					{
					}
				}
			}
			Preload();
		}

		public static void Preload()
		{
			Thread thread = new Thread((ThreadStart)delegate
			{
				List<KeyValuePair<string, string>> list;
				lock (AppDirectory.Names)
				{
					list = AppDirectory.Apps.ToList();
				}
				foreach (KeyValuePair<string, string> item in list)
				{
					string text;
					if (item.Key.IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) < 0 && item.Key.IndexOf("卸载", StringComparison.OrdinalIgnoreCase) < 0 && item.Key.IndexOf("卸載", StringComparison.OrdinalIgnoreCase) < 0)
					{
						text = "shell:AppsFolder\\" + item.Value;
						lock (tileIconCache)
						{
							if (!tileIconCache.ContainsKey(text) && !iconsFailed.Contains(text) && iconsLoading.Add(text))
							{
								goto IL_00e4;
							}
						}
					}
					continue;
					IL_00e4:
					bool flag = Pwa.IsWebAppId(item.Value);
					Bitmap bitmap = IconChoice.Custom(text, item.Key);
					if (bitmap != null)
					{
						lock (tileIconCache)
						{
							tileIconCache[text] = DockForm.Tile(bitmap);
						}
					}
					else
					{
						Bitmap bitmap2 = (flag ? null : DockForm.LaunchpadSettingsArtwork(item.Key));
						if (bitmap2 == null && !flag)
						{
							bitmap2 = IconPack.ForName(item.Key);
						}
						if (bitmap2 == null)
						{
							Bitmap bitmap3 = (flag ? Pwa.IconForId(item.Value, item.Key) : null);
							if (bitmap3 == null) bitmap3 = UwpIcons.Load(text, 96);
							if (bitmap3 == null) bitmap3 = ShellIcons.Load(text, 96);
							if (bitmap3 == null)
							{
								bitmap3 = ShellIcons.Generic(item.Key, 96);
							}
							if (bitmap3 != null)
							{
								bitmap2 = DockForm.AppTileFor(text, bitmap3);
							}
						}
						lock (tileIconCache)
						{
							if (bitmap2 != null)
							{
								tileIconCache[text] = bitmap2;
							}
							else
							{
								iconsFailed.Add(text);
							}
						}
					}
				}
			});
			thread.IsBackground = true;
			thread.Name = "Icon preload";
			Thread thread2 = thread;
			thread2.SetApartmentState(ApartmentState.STA);
			thread2.Start();
		}


		private void SortAllTiles()
		{
			List<Tile> collection;
			if (!(LaunchpadOrder.Mode == "custom"))
			{
				collection = ((!(LaunchpadOrder.Mode == "date-new") && !(LaunchpadOrder.Mode == "date-old")) ? allTiles.OrderBy((Tile t) => t.Shown, StringComparer.CurrentCultureIgnoreCase).ToList() : SortTiles(allTiles.ToList()));
			}
			else
			{
				Dictionary<string, int> index = LaunchpadOrder.IndexMap();
				int value;
				collection = allTiles.OrderBy((Tile t) => (t.Target == null || !index.TryGetValue(t.Target, out value)) ? int.MaxValue : value).ThenBy((Tile t) => t.Shown, StringComparer.CurrentCultureIgnoreCase).ToList();
			}
			allTiles.Clear();
			allTiles.AddRange(collection);
		}

		private static List<Tile> SortTiles(List<Tile> list)
		{
			switch (LaunchpadOrder.Mode)
			{
			case "name-asc":
				return list.OrderBy((Tile t) => t.Shown, StringComparer.CurrentCultureIgnoreCase).ToList();
			case "name-desc":
				return list.OrderByDescending((Tile t) => t.Shown, StringComparer.CurrentCultureIgnoreCase).ToList();
			case "date-new":
				return list.OrderByDescending((Tile t) => TileDate(t)).ThenBy((Tile t) => t.Shown, StringComparer.CurrentCultureIgnoreCase).ToList();
			case "date-old":
				return list.OrderBy((Tile t) => (!(TileDate(t) == DateTime.MinValue)) ? TileDate(t) : DateTime.MaxValue).ThenBy((Tile t) => t.Shown, StringComparer.CurrentCultureIgnoreCase).ToList();
			default:
				return list;
			}
		}

		private static DateTime TileDate(Tile t)
		{
			return InstallDates.For(t.Name, t.Target);
		}




		private List<Tile> MainTiles()
		{
			if (openFolder != null)
			{
				openFolder = null;
			}
			List<Tile> list = new List<Tile>();
			bool split = SplitEnabled();
			foreach (Tile allTile in allTiles)
			{
				// 我的软件 / 系统自带 split is optional: with it off, every app shares one flat grid.
				if (!IsLaunchpadHelper(allTile.Name + " | " + allTile.Shown + " | " + allTile.Target) && (!split || InLaunchpadGroup(allTile)))
				{
					list.Add(allTile);
				}
			}
			return SortTiles(list);
		}


		private void ApplyFilter()
		{
			cats = ComputeCats();
			if (cats.Length > 0 && Array.IndexOf(cats, category) < 0)
			{
				category = cats[0];
			}
			if (search.Length == 0)
			{
				tiles = MainTiles();
				return;
			}
			bool split = SplitEnabled();
			tiles = (from t in allTiles
				let rank = QuickSearch.Rank(t.Shown,search)
				where rank < 4 && (!split || InLaunchpadGroup(t))
				orderby rank, t.Shown.Length
				select t).ToList();
			tiles.AddRange(fileTiles.Take(Math.Max(0, 28 - tiles.Count)));
            string page=QuickSearch.Section(search),answer=QuickSearch.Answer(search);
            if(page!=null) tiles.Insert(0,new Tile { Name="设置 · "+search,Target="@page-"+page,IsFile=true,
                Icon=ExeIcon(Path.Combine(Environment.SystemDirectory,"control.exe")),QuickAction=delegate{SettingsForm.ShowSettings(page);} });
            if(answer!=null) tiles.Insert(0,new Tile { Name=answer+" · 复制",Target="@calculation",IsFile=true,
                Icon=ExeIcon(Path.Combine(Environment.SystemDirectory,"calc.exe")),QuickAction=delegate{
                    try{Clipboard.SetText(answer);}catch(Exception ex){MessageBox.Show(ex.Message,"复制结果");}
                } });
		}

		private Bitmap ExeIcon(string exe)
		{
			if (exe == null)
			{
				return null;
			}
			Bitmap value;
			if (!exeIcons.TryGetValue(exe, out value))
			{
				value = DockForm.LoadShellIcon(exe, 0u, 0u);
				exeIcons[exe] = value;
			}
			return value;
		}

		// Purpose-based grouping: the Launchpad "分类" mode sorts apps by what they are used for.
		// Anything we cannot recognise lands in 其他 instead of being guessed into 工具.
		private static string CategoryOf(Tile t)
		{
			string kind = Categorize(t.Shown + " " + t.Name + " " + t.Target);
			switch (kind)
			{
			case "Games":
				return "游戏";
			case "Social":
				return "社交";
			case "Entertainment":
				return "影音";
			case "Creativity":
				return "设计创作";
			case "Productivity":
				return "办公学习";
			case "Information":
				return "浏览阅读";
			case "Tools":
				return "工具";
			default:
				return "其他";
			}
		}

		private static string Categorize(string name)
		{
			string i = (name ?? "").ToLowerInvariant();
			Func<string[], bool> func = (string[] ks) => ks.Any((string k) => i.Contains(k));
			if (func(new string[28]
			{
				"game", "steam", "epic", "xbox", "minecraft", "valorant", "riot", "battle.net", "ubisoft", "gog",
				"roblox", "fortnite", "league of", "genshin", "origin", "ea app", "solitaire", "游戏", "英雄联盟",
				"原神", "王者", "穿越火线", "地下城", "梦幻西游", "我的世界", "魔兽", "红警", "steam"
			}))
			{
				return "Games";
			}
			if (func(new string[30]
			{
				"discord", "whatsapp", "telegram", "slack", "teams", "zoom", "skype", "messenger", "signal", "instagram",
				"facebook", "twitter", "reddit", "linkedin", "snapchat", "wechat", "viber", "tiktok", "threads", "微信",
				"qq", "钉钉", "飞书", "企业微信", "腾讯会议", "微博", "小红书", "知乎", "陌陌", "yy"
			}))
			{
				return "Social";
			}
			if (func(new string[30]
			{
				"spotify", "netflix", "vlc", "youtube", "music", "media", "player", "prime video", "disney", "twitch",
				"movies", "tv", "kodi", "itunes", "groove", "podcast", "plex", "网易云", "qq音乐", "酷狗", "酷我",
				"哔哩", "bilibili", "爱奇艺", "优酷", "腾讯视频", "抖音", "快手", "芒果", "播放器"
			}))
			{
				return "Entertainment";
			}
			if (func(new string[30]
			{
				"photoshop", "illustrator", "premiere", "after effects", "lightroom", "figma", "blender", "canva", "davinci", "obs",
				"audacity", "gimp", "inkscape", "krita", "paint", "photos", "camera", "clipchamp", "capcut", "adobe",
				"indesign", "sketch", "studio one", "fl studio", "ableton", "design", "draw", "剪映", "美图", "绘声绘影"
			}))
			{
				return "Creativity";
			}
			if (func(new string[48]
			{
				"word", "excel", "powerpoint", "outlook", "onenote", "office", "notion", "obsidian", "todo", "to do",
				"calendar", "mail", "sticky", "code", "visual studio", "pycharm", "intellij", "docs", "sheets", "bank",
				"finance", "wallet", "money", "tax", "trello", "asana", "evernote", "onedrive", "dropbox", "drive",
				"pdf", "acrobat", "github", "git", "access", "publisher", "project", "planner", "claude", "chatgpt",
				"copilot", "wps", "记事本", "备忘录", "便签", "日历", "邮件", "笔记"
			}))
			{
				return "Productivity";
			}
			if (func(new string[24]
			{
				"edge", "chrome", "firefox", "brave", "opera", "browser", "news", "reader", "kindle", "books",
				"weather", "maps", "wikipedia", "pocket", "calibre", "dictionary", "tips", "get help", "feedback",
				"浏览器", "资讯", "新闻", "阅读", "词典"
			}))
			{
				return "Information";
			}
			if (func(new string[40]
			{
				"设置", "控制面板", "计算器", "任务管理器", "命令", "终端", "powershell", "cmd", "驱动", "显卡",
				"nvidia", "amd", "intel", "鲁大师", "360", "火绒", "杀毒", "安全", "defender", "压缩", "解压",
				"zip", "rar", "7-zip", "截图", "远程", "向日葵", "todesk", "vpn", "下载", "迅雷", "idm", "磁盘",
				"分区", "备份", "清理", "优化", "管家", "商店", "store"
			}))
			{
				return "Tools";
			}
			return "";
		}

		// Only categories that actually contain an app get a tab, so the row stays short.
		private string[] ComputeCats()
		{
			if (!SplitEnabled())
			{
				return new string[0];
			}
			HashSet<string> present = new HashSet<string>(StringComparer.Ordinal);
			foreach (Tile allTile in allTiles)
			{
				if (!IsLaunchpadHelper(allTile.Name + " | " + allTile.Shown + " | " + allTile.Target))
				{
					present.Add(CategoryOf(allTile));
				}
			}
			List<string> list = new List<string>();
			foreach (string cat in PurposeCats)
			{
				if (present.Contains(cat))
				{
					list.Add(cat);
				}
			}
			return list.ToArray();
		}

		private void LayoutChips()
		{
			chipRects.Clear();
			int num = 0;
			using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero))
			{
				string[] categories = cats;
				foreach (string text in categories)
				{
					int num2 = (int)Math.Ceiling(graphics.MeasureString(text, titleFont, 600, StringFormat.GenericTypographic).Width) + 28;
					chipRects.Add(new Rectangle(num, 0, num2, 34));
					num += num2 + 8;
				}
			}
			chipTotal = num - 10;
			int val = Math.Max(0, chipTotal - ChipRow.Width);
			chipScroll = Math.Max(0, Math.Min(val, chipScroll));
		}

		private Rectangle ChipScreen(int i)
		{
			Rectangle rectangle = chipRects[i];
			Rectangle chipRow = ChipRow;
			return new Rectangle(chipRow.Left + rectangle.Left - chipScroll, chipRow.Top + 2, rectangle.Width, rectangle.Height);
		}

		private int ChipAt(Point p)
		{
			if (!SplitEnabled() || openFolder != null || !ChipRow.Contains(p))
			{
				return -1;
			}
			for (int i = 0; i < chipRects.Count; i++)
			{
				if (ChipScreen(i).Contains(p))
				{
					return i;
				}
			}
			return -1;
		}

		private void BuildFrequentTiles()
		{
			frequentTiles.Clear();
			frequentHover = -1;
			List<Tile> list = new List<Tile>();
			foreach (Tile allTile in allTiles)
			{
				if (string.IsNullOrEmpty(allTile.Target) || IsLaunchpadHelper(allTile.Name + " | " + allTile.Shown + " | " + allTile.Target))
				{
					continue;
				}
				if (string.Equals(LaunchpadFolders.Of(allTile.Target), LaunchpadFolders.DrawerName, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				list.Add(allTile);
			}
			// Left pane is "recently used": most recent launch first (VineDock Touch or Windows UserAssist),
			// with usage score only as a tie-breaker and to fill unused slots.
			List<Tile> source = list.OrderByDescending(delegate(Tile t)
			{
				return LaunchpadUsage.RecentTicks(t.Target, t.Shown);
			}).ThenByDescending(delegate(Tile t)
			{
				long num = LaunchpadUsage.Score(t.Target, t.Shown);
				if (IsPinned(t))
				{
					num += 1000L;
				}
				return num;
			}).ThenBy(delegate(Tile t)
			{
				return t.Shown;
			}, StringComparer.CurrentCultureIgnoreCase).Take(FrequentMax).ToList();
			foreach (Tile item in source)
			{
				Bitmap icon = item.Icon;
				if (icon == null)
				{
					lock (tileIconCache)
					{
						tileIconCache.TryGetValue(item.Target, out icon);
					}
				}
				frequentTiles.Add(new Tile
				{
					Name = item.Name,
					Target = item.Target,
					Icon = icon,
					IsFile = item.IsFile,
					QuickAction = item.QuickAction
				});
			}
		}

		private static int DualLeftPaneWidth(int contentWidth)
		{
			return Math.Max(250, Math.Min(310, contentWidth * 24 / 100));
		}

		private static int DualRightColumns(int rightWidth)
		{
			// Default auto layout only: 8 columns on the canonical 1480px frame (1100px right pane).
			// Narrow screens cap columns instead of shrinking the fixed 96px icons.
			int fit = Math.Max(3, rightWidth / 104);
			int auto = Math.Max(3, Math.Min(8, rightWidth / 135));
			return Math.Max(1, Math.Min(auto, fit));
		}

		private static int SingleColumns(int contentWidth)
		{
			int fit = Math.Max(3, contentWidth / 104);
			int auto = Math.Max(3, Math.Min(8, contentWidth / 135));
			return Math.Max(1, Math.Min(auto, fit));
		}

		private static int DualIconSize(int leftWidth, int leftCols, int rightWidth, int rightCols)
		{
			// Icons stay one size in single/dual panes and for every row/column setting.
			return TileIcon;
		}

		private static int LeftCellHeight(int contentHeight)
		{
			// Keep all 10 recent apps (2 columns x 5 rows) inside the fixed frame on shorter displays.
			return Math.Max(140, Math.Min(TileH, (contentHeight - PaneHeaderH) / 5));
		}

		private static void LayoutGridTiles(List<Tile> list, Rectangle area, int cols, int cellHeight, int iconSize, int top)
		{
			int cellW = area.Width / cols;
			int startX = area.Left + (area.Width - cols * cellW) / 2;
			for (int k = 0; k < list.Count; k++)
			{
				Tile tile = list[k];
				tile.Rect = new Rectangle(startX + k % cols * cellW, top + k / cols * cellHeight, cellW, cellHeight);
				tile.IconRect = new Rectangle(tile.Rect.Left + (cellW - iconSize) / 2, tile.Rect.Top + 6, iconSize, iconSize);
			}
		}

		private void LayoutAll()
		{
			LayoutChips();
			LayoutTiles();
		}

		private void LayoutTiles()
		{
			Rectangle contentArea = ContentArea;
			frequentTiles.Clear();
			frequentHover = -1;
			if (DualColumnActive)
			{
				BuildFrequentTiles();
				int gap = 22;
				int leftWidth = DualLeftPaneWidth(contentArea.Width);
				Rectangle leftArea = new Rectangle(contentArea.Left, contentArea.Top, leftWidth, contentArea.Height);
				Rectangle rightArea = new Rectangle(contentArea.Left + leftWidth + gap, contentArea.Top, Math.Max(80, contentArea.Width - leftWidth - gap), contentArea.Height);
				int leftCols = 2;
				columns = DualRightColumns(rightArea.Width);
				int iconSize = DualIconSize(leftArea.Width, leftCols, rightArea.Width, columns);
				int leftTop = contentArea.Top + PaneHeaderH;
				LayoutGridTiles(frequentTiles, leftArea, leftCols, LeftCellHeight(contentArea.Height), iconSize, leftTop);
				int rightTop = contentArea.Top + PaneHeaderH;
				LayoutGridTiles(tiles, rightArea, columns, TileH, iconSize, rightTop);
				int rightRows = (int)Math.Ceiling((double)tiles.Count / (double)columns);
				// The fixed recent pane must never add scroll range; only the right app list scrolls.
				maxScroll = Math.Max(0, rightTop + rightRows * TileH - contentArea.Bottom + 12);
				scrollGoal = Math.Max(0.0, Math.Min(maxScroll, scrollGoal));
				scroll.Snap(scrollGoal);
				return;
			}
			columns = SingleColumns(contentArea.Width);
			int cellW = contentArea.Width / columns;
			int startX = contentArea.Left + (contentArea.Width - columns * cellW) / 2;
			for (int j = 0; j < tiles.Count; j++)
			{
				Tile tile = tiles[j];
				tile.Rect = new Rectangle(startX + j % columns * cellW, contentArea.Top + j / columns * TileH, cellW, TileH);
				tile.IconRect = new Rectangle(tile.Rect.Left + (cellW - TileIcon) / 2, tile.Rect.Top + 6, TileIcon, TileIcon);
			}
			int rightRowsSingle = (int)Math.Ceiling((double)tiles.Count / (double)columns);
			maxScroll = Math.Max(0, rightRowsSingle * TileH - contentArea.Height + 10);
			scrollGoal = Math.Max(0.0, Math.Min(maxScroll, scrollGoal));
			scroll.Snap(scrollGoal);
		}

		private void FlushAnimLog()
		{
			animN = 0;
		}

		private void Step()
		{
			if (disposedFlag)
			{
				return;
			}
			long timestamp = Stopwatch.GetTimestamp();
			double num = vsync.Frame(clock.Next());
			if (stepLog.Length < 200 && tTrig != 0)
			{
				stepLog += string.Format(" S@{0:0}+{1:0}", (double)(timestamp - tTrig) / ((double)Stopwatch.Frequency / 1000.0), (double)(Stopwatch.GetTimestamp() - timestamp) / ((double)Stopwatch.Frequency / 1000.0));
			}
			double num2 = Tokens.Duration(closing ? 0.1 : 0.16);
			if (num2 <= 0.0001)
			{
				prog = fadeGoal;
			}
			else if (prog < fadeGoal)
			{
				if (closing || (pendingShot == null && blurTask == null) || prog > 0.0)
				{
					prog = Math.Min(fadeGoal, prog + Math.Min(num, 0.017) / num2);
				}
			}
			else if (prog > fadeGoal)
			{
				prog = Math.Max(fadeGoal, prog - Math.Min(num, 0.017) / num2);
			}
			bool flag = prog != fadeGoal;
			// The wheel moves the grid directly; there is no spring, inertia or bounce to catch up with.
			if (Math.Abs(scroll.Value - scrollGoal) > 0.01)
			{
				scroll.Snap(scrollGoal);
				dirty = true;
			}
			if (closing && prog <= 0.001)
			{
				FlushAnimLog();
				Close();
				return;
			}
			if (pendingShot != null && !closing)
			{
				Bitmap shot2 = pendingShot;
				pendingShot = null;
				Rectangle? rgn = null;
				Rectangle panelRect = PanelRect;
				rgn = Rectangle.Union(Rectangle.Inflate(panelRect, 24, 24), new Rectangle(panelRect.Left, Math.Max(0, panelRect.Top - 220), panelRect.Width, 230));
				blurTask = Task.Run(delegate
				{
					try
					{
						Bitmap bitmap = GlassPanel.BlurBitmap(shot2, 20, rgn);
						glassPre = ComposeGlass(bitmap, rgn);
						return bitmap;
					}
					finally
					{
						shot2.Dispose();
					}
				});
			}
			if (blurTask != null && blurTask.IsCompleted && !closing)
			{
				try
				{
					deskBlur = blurTask.Result;
					glassComp = glassPre;
					glassPre = null;
				}
				catch
				{
					deskBlur = null;
				}
				blurTask = null;
				backdrop.HideBackdrop();
				lastStaticKey = int.MinValue;
				dirty = true;
			}
			if (dirty)
			{
				dirty = false;
				Render();
			}
			else if (flag)
			{
				if (surface == null)
				{
					Render();
				}
				else
				{
					PresentFrame(Rectangle.Empty);
				}
			}
			if (!flag && !closing && Environment.TickCount - lastTrimTick > 700)
			{
				lastTrimTick = Environment.TickCount;
				MemTrim.Now(false);
			}
			if (flag && animN < animDt.Length)
			{
				animDt[animN++] = num;
			}
			if (!flag && animN > 0)
			{
				FlushAnimLog();
			}
			if (flag)
			{
				Kick();
				return;
			}
			if (vsync.Active)
			{
				vsync.Sleep();
			}
			timer.Interval = 50;
			if (!timer.Enabled)
			{
				timer.Start();
			}
		}

		private void Render()
		{
			if (!base.IsHandleCreated || disposedFlag)
			{
				return;
			}
			Beat.Set("mc.render");
			if (tRend == 0)
			{
				tRend = Stopwatch.GetTimestamp();
			}
			nRender++;
			Stopwatch sw = Stopwatch.StartNew();
			if (surface == null)
			{
				surface = new Surface(base.Width, base.Height);
			}
			Program.Slow("MC Surface", sw);
			Rectangle rectangle = PanelClip;
			int num = ((search != null) ? search.GetHashCode() : 0);
			num = num * 31 + base.Width * 7 + base.Height + ((openFolder != null) ? openFolder.GetHashCode() : 0) + ((tiles.Count == 0) ? 1 : 0) + (int)dropKind * 101 + LaunchpadOrder.Mode.GetHashCode() + category.GetHashCode() * 13 + chipHover * 7 + chipScroll * 3;
			num = num * 31 + frequentTiles.Count;
			foreach (Tile frequent in frequentTiles)
			{
				num = num * 31 + ((frequent.Shown != null) ? frequent.Shown.GetHashCode() : 0);
			}
			bool flag = openFolder == null && tiles.Count > 0 && !closing && num == lastStaticKey;
			lastStaticKey = num;
			if (flag)
			{
				Rectangle a = hoverDirty;
				hoverDirty = Rectangle.Empty;
				if (tHoverQ != 0)
				{
					double num2 = (double)(Stopwatch.GetTimestamp() - tHoverQ) * 1000.0 / (double)Stopwatch.Frequency;
					tHoverQ = 0L;
					if (perfLatN < 200)
					{
						latSum += num2;
						if (num2 > latMax)
						{
							latMax = num2;
						}
						latN++;
						perfLatN++;
					}
				}
				if (!a.IsEmpty)
				{
					rectangle = Rectangle.Intersect(a, PanelClip);
					if (rectangle.Width <= 0 || rectangle.Height <= 0)
					{
						return;
					}
					perfSmall++;
					perfArea += (long)rectangle.Width * (long)rectangle.Height;
				}
				else
				{
					perfFull++;
				}
				using (Graphics graphics = surface.BeginRegion(rectangle))
				{
					graphics.SmoothingMode = SmoothingMode.AntiAlias;
					graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
					Typography.Prepare(graphics);
					graphics.SetClip(rectangle);
					long timestamp = Stopwatch.GetTimestamp();
					DrawTiles(graphics);
					pTiles += Stopwatch.GetTimestamp() - timestamp;
				}
				long timestamp2 = Stopwatch.GetTimestamp();
				PresentFrame(rectangle);
				pPresent += Stopwatch.GetTimestamp() - timestamp2;
				return;
			}
			hoverDirty = Rectangle.Empty;
			using (Graphics graphics2 = surface.Begin())
			{
				graphics2.SmoothingMode = SmoothingMode.AntiAlias;
				graphics2.InterpolationMode = InterpolationMode.HighQualityBilinear;
				Typography.Prepare(graphics2);
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(2, 0, 0, 0)))
				{
					graphics2.CompositingMode = CompositingMode.SourceCopy;
					graphics2.FillRectangle(brush, 0, 0, base.Width, base.Height);
					graphics2.CompositingMode = CompositingMode.SourceOver;
				}
				long timestamp3 = Stopwatch.GetTimestamp();
				DrawHeader(graphics2);
				long timestamp4 = Stopwatch.GetTimestamp();
				Beat.Set("mc.tiles");
				DrawTiles(graphics2);
				if (rdbg == null)
				{
					double num3 = (double)Stopwatch.Frequency / 1000.0;
					rdbg = string.Format(" pre {0:0.0} header {1:0.0} tiles {2:0.0}", (double)(timestamp3 - tRend) / num3, (double)(timestamp4 - timestamp3) / num3, (double)(Stopwatch.GetTimestamp() - timestamp4) / num3);
					Program.Log("MC first render:" + rdbg);
				}
			}
			Stopwatch sw2 = Stopwatch.StartNew();
			Beat.Set("mc.present");
			PresentFrame(Rectangle.Empty);
			Program.Slow("MC PresentFrame", sw2);
			if (!hold && deskBlur == null && pendingShot == null && blurTask == null)
			{
				Rectangle panelRect = PanelRect;
				backdrop.Place(new Rectangle(base.Left + panelRect.Left, base.Top + panelRect.Top, panelRect.Width, panelRect.Height), 28f, base.Handle);
			}
			Beat.Set("idle");
		}

		private static float CaretPulse()
		{
			double num = (double)((Environment.TickCount & 0x7FFFFFFF) % 900) / 900.0;
			return (float)(0.22 + 0.78 * (0.5 - 0.5 * Math.Cos(Math.PI * 2.0 * num)));
		}

		private static void DrawCaretMark(Graphics g, Rectangle box, float cx)
		{
			SmoothingMode smoothingMode = g.SmoothingMode;
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (Pen pen = new Pen(Color.FromArgb((int)(235f * CaretPulse()), 255, 255, 255), 1.8f))
			{
				g.DrawLine(pen, cx, (float)box.Top + (float)box.Height * 0.3f, cx, (float)box.Bottom - (float)box.Height * 0.3f);
			}
			g.SmoothingMode = smoothingMode;
		}

		private void PulseCaret()
		{
			if (hold || dirty || closing || prog < 1.0 || openFolder != null || surface == null || caretPatch == null || caretRect.IsEmpty)
			{
				return;
			}
			try
			{
				using (Graphics graphics = Graphics.FromImage(surface.Bitmap))
				{
					graphics.SetClip(caretRect);
					graphics.CompositingMode = CompositingMode.SourceCopy;
					graphics.DrawImageUnscaled(caretPatch, caretRect.Location);
					graphics.CompositingMode = CompositingMode.SourceOver;
					DrawCaretMark(graphics, caretBox, caretCx);
				}
				PresentFrame(caretRect);
			}
			catch
			{
			}
		}

		private void PresentFrame(Rectangle band)
		{
			if (tFirstPres == 0)
			{
				tFirstPres = Stopwatch.GetTimestamp();
			}
			if (!firstLogged && tTrig != 0 && !closing && prog > 0.0)
			{
				firstLogged = true;
				double num = (double)Stopwatch.Frequency / 1000.0;
				Stopwatch.GetTimestamp();
			}
			double eased = Eased;
			byte opacity = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(FadeEased * 255.0)));
			if (prog >= 1.0 || Motion.Reduced)
			{
				if (band.IsEmpty)
				{
					surface.Present(base.Handle, base.Left, base.Top, opacity);
				}
				else
				{
					surface.Present(base.Handle, base.Left, base.Top, opacity, band);
				}
				return;
			}
			if (riseMax < 0)
			{
				riseMax = 0;
			}
			surface.Present(base.Handle, base.Left, base.Top + (int)Math.Round((1.0 - eased) * (double)riseMax), opacity);
		}

		private static Bitmap ComposeGlass(Bitmap blur, Rectangle? region = null)
		{
			Bitmap bitmap = new Bitmap(blur.Width, blur.Height, PixelFormat.Format32bppPArgb);
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				if (region.HasValue)
				{
					graphics.SetClip(region.Value);
				}
				graphics.CompositingMode = CompositingMode.SourceCopy;
				graphics.DrawImage(blur, 0, 0, blur.Width, blur.Height);
				graphics.CompositingMode = CompositingMode.SourceOver;
				using (SolidBrush brush = new SolidBrush(PanelTint))
				{
					graphics.FillRectangle(brush, 0, 0, bitmap.Width, bitmap.Height);
					return bitmap;
				}
			}
		}

		private void EnsureGlassComp()
		{
			if (glassComp != null && glassComp.Width == deskBlur.Width && glassComp.Height == deskBlur.Height)
			{
				return;
			}
			if (glassComp != null)
			{
				glassComp.Dispose();
			}
			glassComp = new Bitmap(deskBlur.Width, deskBlur.Height, PixelFormat.Format32bppPArgb);
			using (Graphics graphics = Graphics.FromImage(glassComp))
			{
				graphics.CompositingMode = CompositingMode.SourceCopy;
				graphics.DrawImage(deskBlur, 0, 0, deskBlur.Width, deskBlur.Height);
				graphics.CompositingMode = CompositingMode.SourceOver;
				using (SolidBrush brush = new SolidBrush(PanelTint))
				{
					graphics.FillRectangle(brush, 0, 0, glassComp.Width, glassComp.Height);
				}
			}
		}

		private unsafe static void BlendGrid(Bitmap dst, Rectangle dstRect, Bitmap cache, int cacheY, Bitmap glass)
		{
			Rectangle rect = new Rectangle(dstRect.Left, dstRect.Top, dstRect.Width, dstRect.Height);
			Rectangle rect2 = new Rectangle(dstRect.Left, cacheY, dstRect.Width, dstRect.Height);
			BitmapData bitmapData = dst.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
			BitmapData bitmapData2 = cache.LockBits(rect2, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
			BitmapData bitmapData3 = glass.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
			try
			{
				byte* ptr = (byte*)(void*)bitmapData.Scan0;
				byte* ptr2 = (byte*)(void*)bitmapData2.Scan0;
				byte* ptr3 = (byte*)(void*)bitmapData3.Scan0;
				int ds = bitmapData.Stride;
				int cs = bitmapData2.Stride;
				int gs = bitmapData3.Stride;
				int w = dstRect.Width;
				int h = dstRect.Height;
				IntPtr pd = (IntPtr)ptr;
				IntPtr pc = (IntPtr)ptr2;
				IntPtr pg = (IntPtr)ptr3;
				int chunks = Math.Max(1, Math.Min(Environment.ProcessorCount, 8));
				Parallel.For(0, chunks, delegate(int k)
				{
					int num = h * k / chunks;
					int num2 = h * (k + 1) / chunks;
					for (int i = num; i < num2; i++)
					{
						uint* ptr4 = (uint*)((byte*)(void*)pd + (long)i * (long)ds);
						uint* ptr5 = (uint*)((byte*)(void*)pc + (long)i * (long)cs);
						uint* ptr6 = (uint*)((byte*)(void*)pg + (long)i * (long)gs);
						for (int j = 0; j < w; j++)
						{
							uint num3 = ptr5[j];
							uint num4 = num3 >> 24;
							if (num4 == 255)
							{
								ptr4[j] = num3;
							}
							else
							{
								uint num5 = ptr6[j];
								if (num4 == 0)
								{
									ptr4[j] = num5;
								}
								else
								{
									uint num6 = 255 - num4;
									uint num7 = (num5 & 0xFF00FF) * num6 + 8388736;
									num7 = (num7 + ((num7 >> 8) & 0xFF00FF) >> 8) & 0xFF00FFu;
									uint num8 = ((num5 >> 8) & 0xFF00FF) * num6 + 8388736;
									num8 = (num8 + ((num8 >> 8) & 0xFF00FF)) & 0xFF00FF00u;
									ptr4[j] = num3 + (num7 | num8);
								}
							}
						}
					}
				});
			}
			finally
			{
				dst.UnlockBits(bitmapData);
				cache.UnlockBits(bitmapData2);
				glass.UnlockBits(bitmapData3);
			}
		}

		private void DrawPanelBg(Graphics g, Rectangle r)
		{
			r.Intersect(new Rectangle(0, 0, base.Width, base.Height));
			if (r.Width <= 0 || r.Height <= 0)
			{
				return;
			}
			GraphicsState gstate = g.Save();
			g.SmoothingMode = SmoothingMode.None;
			g.InterpolationMode = InterpolationMode.NearestNeighbor;
			g.PixelOffsetMode = PixelOffsetMode.None;
			g.CompositingMode = CompositingMode.SourceCopy;
			if (deskBlur != null)
			{
				EnsureGlassComp();
				g.DrawImage(glassComp, r, r.X, r.Y, r.Width, r.Height, GraphicsUnit.Pixel);
			}
			else
			{
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(235, 30, 32, 40)))
				{
					g.FillRectangle(brush, r);
				}
			}
			g.CompositingMode = CompositingMode.SourceOver;
			g.Restore(gstate);
		}

		private void MaskPanelCorners(Graphics g)
		{
			Rectangle panelRect = PanelRect;
			using (GraphicsPath graphicsPath = new GraphicsPath(FillMode.Alternate))
			{
				graphicsPath.AddRectangle(panelRect);
				graphicsPath.AddPath(Layered.RoundedRect(panelRect, 28f), false);
				GraphicsState gstate = g.Save();
				g.CompositingMode = CompositingMode.SourceCopy;
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (Region region = new Region(new Rectangle(panelRect.Left - 1, panelRect.Bottom - 30, 32, 31)))
				{
					region.Union(new Rectangle(panelRect.Right - 31, panelRect.Bottom - 30, 32, 31));
					g.IntersectClip(region);
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(2, 0, 0, 0)))
					{
						g.FillPath(brush, graphicsPath);
					}
				}
				g.Restore(gstate);
			}
			using (GraphicsPath path = Layered.RoundedRect(panelRect, 28f))
			{
				using (Pen pen = new Pen(Color.FromArgb(46, 255, 255, 255)))
				{
					g.DrawPath(pen, path);
				}
			}
		}

		private void DrawHeader(Graphics g)
		{
			Stopwatch stopwatch = Stopwatch.StartNew();
			Rectangle panelRect = PanelRect;
			for (int num = 6; num >= 1; num--)
			{
				Rectangle rectangle = Rectangle.Inflate(panelRect, num * 3, num * 3);
				rectangle.Offset(0, num * 3);
				using (GraphicsPath path = Layered.RoundedRect(rectangle, 28 + num * 3))
				{
					using (SolidBrush brush = new SolidBrush(Color.FromArgb(9, 0, 0, 0)))
					{
						g.FillPath(brush, path);
					}
				}
			}
			Program.Slow("MC shadow", stopwatch);
			stopwatch.Restart();
			GlassPanel.DrawLaunchpadGlass(g, panelRect, 28f, deskBlur, Point.Empty);
			Program.Slow("MC glass", stopwatch);
			stopwatch.Restart();
			if (openFolder != null)
			{
				return;
			}
			bool split = SplitEnabled();
			if (split)
			{
			GraphicsState gstate = g.Save();
			g.SetClip(ChipRow);
			for (int i = 0; i < chipRects.Count; i++)
			{
				Rectangle rectangle2 = ChipScreen(i);
				bool flag = cats[i] == category;
				using (GraphicsPath path2 = Layered.RoundedRect(rectangle2, 17f))
				{
					using (SolidBrush brush2 = new SolidBrush(flag ? Color.FromArgb(235, 255, 255, 255) : Color.FromArgb((i == chipHover) ? 58 : 34, 255, 255, 255)))
					{
						using (Pen pen = new Pen(Color.FromArgb((!flag) ? 40 : 0, 255, 255, 255)))
						{
							using (SolidBrush b = new SolidBrush(flag ? Color.FromArgb(255, 20, 22, 30) : Color.FromArgb(235, 255, 255, 255)))
							{
								g.FillPath(brush2, path2);
								if (!flag)
								{
									g.DrawPath(pen, path2);
								}
								Gfx.DrawString(g, cats[i], titleFont, b, rectangle2, Typography.Format(StringAlignment.Center));
							}
						}
					}
				}
			}
			g.Restore(gstate);
			Program.Slow("MC chips", stopwatch);
			stopwatch.Restart();
			}
			Rectangle pillRect = PillRect;
			using (GraphicsPath path3 = Layered.RoundedRect(Rectangle.Inflate(pillRect, 3, 6), Rectangle.Inflate(pillRect, 3, 6).Height / 2))
			{
				using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(46, 0, 0, 0)))
				{
					g.FillPath(brush3, path3);
				}
			}
			using (GraphicsPath path4 = Layered.RoundedRect(pillRect, pillRect.Height / 2))
			{
				if (deskBlur != null)
				{
					using (TextureBrush brush4 = new TextureBrush(deskBlur, WrapMode.Clamp))
					{
						g.FillPath(brush4, path4);
					}
				}
				int alpha = ((deskBlur != null) ? 168 : 235);
				using (LinearGradientBrush brush5 = new LinearGradientBrush(pillRect, Color.FromArgb(alpha, 34, 34, 40), Color.FromArgb(alpha, 4, 4, 8), LinearGradientMode.Vertical))
				{
					g.FillPath(brush5, path4);
				}
				using (LinearGradientBrush brush6 = new LinearGradientBrush(pillRect, Color.FromArgb(34, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), LinearGradientMode.Vertical))
				{
					g.FillPath(brush6, path4);
				}
				RectangleF r = new RectangleF((float)pillRect.Left + 0.5f, (float)pillRect.Top + 0.5f, (float)pillRect.Width - 1f, (float)pillRect.Height - 1f);
				SmoothingMode smoothingMode = g.SmoothingMode;
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (GraphicsPath path5 = Layered.RoundedRect(r, r.Height / 2f))
				{
					using (Pen pen2 = new Pen(Color.FromArgb(95, 255, 255, 255), 1f))
					{
						g.DrawPath(pen2, path5);
					}
				}
				g.SmoothingMode = smoothingMode;
			}
			float num2 = (float)pillRect.Height * 0.34f / 440f;
			float num3 = (float)pillRect.Left + (float)pillRect.Height * 0.66f;
			float num4 = (float)pillRect.Top + (float)pillRect.Height / 2f;
			Pen pen3 = new Pen(Color.FromArgb(120, 255, 255, 255), 72f * num2);
			pen3.StartCap = LineCap.Round;
			pen3.EndCap = LineCap.Round;
			using (Pen pen4 = pen3)
			{
				g.DrawLine(pen4, num3 - 207f * num2, num4 + 220f * num2, num3 + 48f * num2, num4 - 220f * num2);
				g.DrawLine(pen4, num3 + 213f * num2, num4 + 220f * num2, num3 - 52f * num2, num4 - 220f * num2);
				g.DrawLine(pen4, num3 - 262f * num2, num4 + 105f * num2, num3 + 263f * num2, num4 + 105f * num2);
			}
			bool flag2 = search.Length == 0;
			int num5 = pillRect.Left + (int)((float)pillRect.Height * 1.33f);
			Rectangle rectangle3 = new Rectangle(num5, pillRect.Top, pillRect.Right - 24 - num5, pillRect.Height);
			using (SolidBrush b2 = new SolidBrush(flag2 ? Color.FromArgb(190, 255, 255, 255) : Color.White))
			{
				Gfx.DrawString(g, flag2 ? "应用" : search, pillFont, b2, rectangle3, Typography.Format());
			}
			float num6 = (float)num5 + (flag2 ? 0f : (g.MeasureString(search, pillFont, 900, StringFormat.GenericTypographic).Width + 2f));
			float num7 = (float)pillRect.Height * 0.4f;
			caretBox = pillRect;
			caretCx = num6;
			caretRect = Rectangle.Intersect(new Rectangle((int)num6 - 6, (int)((float)pillRect.Top + ((float)pillRect.Height - num7) / 2f) - 4, 12, (int)num7 + 8), new Rectangle(0, 0, surface.Width, surface.Height));
			try
			{
				if (caretPatch != null)
				{
					caretPatch.Dispose();
				}
				caretPatch = ((caretRect.Width > 0 && caretRect.Height > 0) ? surface.Bitmap.Clone(caretRect, PixelFormat.Format32bppPArgb) : null);
			}
			catch
			{
				caretPatch = null;
			}
			DrawCaretMark(g, caretBox, caretCx);
			Rectangle sortRect = SortRect;
			using (SolidBrush brush7 = new SolidBrush(Color.FromArgb(sortRect.Contains(PointToClient(Cursor.Position)) ? 92 : ((LaunchpadOrder.Mode == "custom") ? 58 : 34), 255, 255, 255)))
			{
				using (SolidBrush brush8 = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
				{
					SmoothingMode smoothingMode2 = g.SmoothingMode;
					g.SmoothingMode = SmoothingMode.AntiAlias;
					using (GraphicsPath path6 = Layered.RoundedRect(sortRect, sortRect.Height / 2))
					{
						g.FillPath(brush7, path6);
					}
					float num8 = (float)sortRect.Left + (float)sortRect.Width / 2f;
					float num9 = (float)sortRect.Top + (float)sortRect.Height / 2f;
					float num10 = 2.6f;
					g.FillEllipse(brush8, num8 - 9f - num10, num9 - num10, num10 * 2f, num10 * 2f);
					g.FillEllipse(brush8, num8 - num10, num9 - num10, num10 * 2f, num10 * 2f);
					g.FillEllipse(brush8, num8 + 9f - num10, num9 - num10, num10 * 2f, num10 * 2f);
					g.SmoothingMode = smoothingMode2;
				}
			}
			Rectangle dualRect = DualRect;
			bool dualOn = TwoColumnDefaultEnabled();
			bool dualHot = openFolder == null && dualRect.Contains(PointToClient(Cursor.Position));
			using (SolidBrush dualBrush = new SolidBrush(dualOn ? Color.FromArgb(230, 44, 130, 255) : Color.FromArgb(dualHot ? 78 : 34, 255, 255, 255)))
			{
				SmoothingMode smooth = g.SmoothingMode;
				g.SmoothingMode = SmoothingMode.AntiAlias;
				using (GraphicsPath dualPath = Layered.RoundedRect(dualRect, dualRect.Height / 2))
				{
					g.FillPath(dualBrush, dualPath);
				}
				g.SmoothingMode = smooth;
			}
			using (SolidBrush dualText = new SolidBrush(Color.White))
			{
				using (StringFormat dualFmt = new StringFormat())
				{
					dualFmt.Alignment = StringAlignment.Center;
					dualFmt.LineAlignment = StringAlignment.Center;
					g.DrawString(dualOn ? "双栏开" : "双栏关", titleFont, dualText, dualRect, dualFmt);
				}
			}
		}

		private void DrawTiles(Graphics g)
		{
			Rectangle contentArea = ContentArea;
			if (openFolder != null)
			{
				DrawFolderPanel(g);
			}
			g.IntersectClip(PanelClip);
			int num = (int)Math.Round(scroll.Value);
			long timestamp = Stopwatch.GetTimestamp();
			EnsureGridCache(contentArea);
			pEnsure += Stopwatch.GetTimestamp() - timestamp;
			bool dual = DualColumnActive;
			int gridTop = contentArea.Top + (dual ? PaneHeaderH : 0);
			Rectangle topBand = Rectangle.Intersect(PanelClip, new Rectangle(PanelClip.Left, PanelClip.Top, PanelClip.Width, gridTop - PanelClip.Top));
			if (topBand.Width > 0 && topBand.Height > 0)
			{
				DrawPanelBg(g, topBand);
			}
			InterpolationMode interpolationMode;
			PixelOffsetMode pixelOffsetMode;
			CompositingQuality compositingQuality;
			if (gridCache != null)
			{
				interpolationMode = g.InterpolationMode;
				pixelOffsetMode = g.PixelOffsetMode;
				compositingQuality = g.CompositingQuality;
				long timestamp2 = Stopwatch.GetTimestamp();
				int num2 = Math.Max(0, num - 10);
				int num3 = Math.Min(gridCache.Height - num2, contentArea.Height + 20 - (num2 - (num - 10)));
				Rectangle r = Rectangle.Round(g.VisibleClipBounds);
				r.Intersect(PanelClip);
				r.Intersect(new Rectangle(0, 0, base.Width, base.Height));
				if (dual)
				{
					int top = Math.Max(r.Top, gridTop);
					r = top < r.Bottom ? new Rectangle(r.Left, top, r.Width, r.Bottom - top) : Rectangle.Empty;
				}
				int num4 = Math.Max(contentArea.Top - num + num2, r.Top);
				int num5 = Math.Min(contentArea.Top - num + num2 + num3, r.Bottom);
				if (deskBlur != null && surface != null && num3 > 0 && num5 > num4 && r.Width > 0 && gridCache.Width >= r.Right)
				{
					EnsureGlassComp();
					if (glassComp.Width >= r.Right && glassComp.Height >= num5)
					{
						if (num4 > r.Top)
						{
							DrawPanelBg(g, new Rectangle(r.Left, r.Top, r.Width, num4 - r.Top));
						}
						if (num5 < r.Bottom)
						{
							DrawPanelBg(g, new Rectangle(r.Left, num5, r.Width, r.Bottom - num5));
						}
						BlendGrid(surface.Bitmap, new Rectangle(r.Left, num4, r.Width, num5 - num4), gridCache, num4 - (contentArea.Top - num + num2) + num2, glassComp);
						pBlit += Stopwatch.GetTimestamp() - timestamp2;
						goto IL_0335;
					}
				}
				if (r.IsEmpty)
				{
					goto IL_0335;
				}
				DrawPanelBg(g, r);
				pBg += Stopwatch.GetTimestamp() - timestamp2;
				timestamp2 = Stopwatch.GetTimestamp();
				g.CompositingMode = CompositingMode.SourceOver;
				g.InterpolationMode = InterpolationMode.NearestNeighbor;
				g.PixelOffsetMode = PixelOffsetMode.None;
				g.CompositingQuality = CompositingQuality.HighSpeed;
				int num6 = Math.Max(0, num - 10);
				int num7 = Math.Min(gridCache.Height - num6, contentArea.Height + 20 - (num6 - (num - 10)));
				if (num7 > 0)
				{
					GraphicsState blitState = g.Save();
					if (dual)
					{
						g.IntersectClip(new Rectangle(0, gridTop, base.Width, Math.Max(0, base.Height - gridTop)));
					}
					Rectangle panelClip = PanelClip;
					g.DrawImage(gridCache, new Rectangle(panelClip.Left, contentArea.Top - num + num6, panelClip.Width, num7), panelClip.Left, num6, panelClip.Width, num7, GraphicsUnit.Pixel);
					g.Restore(blitState);
				}
				pBlit += Stopwatch.GetTimestamp() - timestamp2;
				goto IL_0335;
			}
			goto IL_0353;
			IL_0335:
			g.CompositingMode = CompositingMode.SourceOver;
			g.InterpolationMode = interpolationMode;
			g.PixelOffsetMode = pixelOffsetMode;
			g.CompositingQuality = compositingQuality;
			goto IL_0353;
			IL_0353:
			if (dual)
			{
				PaintFrequentPane(g, contentArea);
				PaintPaneChrome(g, 0);
			}
			long timestamp3 = Stopwatch.GetTimestamp();
			for (int i = 0; i < tiles.Count; i++)
			{
				if (i != hover && i != selected)
				{
					continue;
				}
				Tile tile = tiles[i];
				Rectangle rect = tile.Rect;
				Rectangle iconRect = tile.IconRect;
				rect.Offset(0, -num);
				iconRect.Offset(0, -num);
				if (rect.Bottom < contentArea.Top - 20 || rect.Top > contentArea.Bottom + 20)
				{
					continue;
				}
				DrawLiftedTile(g, tile, rect, iconRect);
			}
			if (frequentHover >= 0 && frequentHover < frequentTiles.Count)
			{
				Tile tile4 = frequentTiles[frequentHover];
				Rectangle rect4 = tile4.Rect;
				Rectangle iconRect4 = tile4.IconRect;
				if (rect4.Bottom >= contentArea.Top - 20 && rect4.Top <= contentArea.Bottom + 20)
				{
					DrawLiftedTile(g, tile4, rect4, iconRect4);
				}
			}
			DrawDragOverlay(g, num);
			pHover += Stopwatch.GetTimestamp() - timestamp3;
			g.IntersectClip(PanelClip);
			long timestamp4 = Stopwatch.GetTimestamp();
			MaskPanelCorners(g);
			pMask += Stopwatch.GetTimestamp() - timestamp4;
			g.ResetClip();
			if (tiles.Count == 0)
			{
				string text = ((openFolder == "不常用") ? "抽屉还是空的，把不常用的应用拖进来" : ((allTiles.Count == 0) ? "Loading apps..." : ((search.Length == 0) ? (category + "里没有应用") : ("No apps match \"" + search + "\" in " + category))));
				using (Font font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Regular, GraphicsUnit.Point))
				{
					TextRenderer.DrawText(g, text, font, new Rectangle(0, contentArea.Top + 40, base.Width, 30), Color.FromArgb(170, 255, 255, 255), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
				}
			}
		}

		private void DrawLiftedTile(Graphics g, Tile tile, Rectangle rect, Rectangle iconRect)
		{
			GraphicsState gstate = g.Save();
			g.IntersectClip(rect);
			DrawPanelBg(g, rect);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			using (GraphicsPath path = Layered.RoundedRect(Rectangle.Inflate(rect, -6, -2), 16f))
			{
				using (SolidBrush brush = new SolidBrush(Color.FromArgb(30, 255, 255, 255)))
				{
					g.FillPath(brush, path);
				}
			}
			using (StringFormat stringFormat = Typography.Format(StringAlignment.Center))
			{
				using (SolidBrush white = new SolidBrush(Color.White))
				{
					using (SolidBrush placeholder = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
					{
						stringFormat.LineAlignment = StringAlignment.Near;
						PaintTile(g, tile, rect, iconRect, stringFormat, white, placeholder, 0);
					}
				}
			}
			g.Restore(gstate);
		}

		private void EnsureGridCache(Rectangle area)
		{
			List<Tile> paintTiles = tiles;
			int num = paintTiles.Count * 31 + base.Width;
			num = num * 31 + (DualColumnActive ? 1 : 0);
			foreach (Tile tile7 in paintTiles)
			{
				num = num * 31 + ((tile7.Shown != null) ? tile7.Shown.GetHashCode() : 0);
				num = num * 31 + tile7.Rect.X * 7 + tile7.Rect.Y;
			}
			if (gridCache == null && sGrid != null && num == sGridStamp && sGrid.Width == base.Width)
			{
				gridCache = sGrid;
				sGrid = null;
				gridStamp = num;
				gridHasIcon.Clear();
				foreach (Tile tile8 in paintTiles)
				{
					if (tile8.Target == null || sGridIcons == null || !sGridIcons.Contains(tile8.Target))
					{
						continue;
					}
					if (tile8.Icon == null)
					{
						lock (tileIconCache)
						{
							tileIconCache.TryGetValue(tile8.Target, out tile8.Icon);
						}
					}
					if (tile8.Icon != null)
					{
						gridHasIcon.Add(tile8);
					}
				}
			}
			if (gridCache == null || num != gridStamp)
			{
				gridStamp = num;
				int num3 = area.Top;
				foreach (Tile tile9 in paintTiles)
				{
					num3 = Math.Max(num3, tile9.Rect.Bottom);
				}
				int minHeight = DualColumnActive ? area.Height : 0;
				int num4 = Math.Max(1, Math.Min(16000, Math.Max(num3 - area.Top, minHeight) + 24));
				if (gridCache != null)
				{
					gridCache.Dispose();
				}
				gridCache = new Bitmap(base.Width, num4, PixelFormat.Format32bppPArgb);
				using (Graphics graphics = Graphics.FromImage(gridCache))
				{
					graphics.Clear(GridBackground);
				}
				gridHasIcon.Clear();
				PaintIntoCache(paintTiles, area, false);
				return;
			}
			List<Tile> list = null;
			foreach (Tile tile10 in paintTiles)
			{
				if (tile10.Icon == null)
				{
					lock (tileIconCache)
					{
						tileIconCache.TryGetValue(tile10.Target, out tile10.Icon);
					}
				}
				if (tile10.Icon == null || gridHasIcon.Contains(tile10))
				{
					continue;
				}
				if (list == null)
				{
					list = new List<Tile>();
				}
				list.Add(tile10);
				if (list.Count < 16)
				{
					continue;
				}
				dirty = true;
				break;
			}
			if (list != null)
			{
				PaintIntoCache(list, area, true);
			}
		}

		private void PaintFrequentPane(Graphics g, Rectangle contentArea)
		{
			if (!DualColumnActive || frequentTiles.Count == 0)
			{
				return;
			}
			int leftWidth = DualLeftPaneWidth(contentArea.Width);
			Rectangle leftClip = new Rectangle(contentArea.Left, contentArea.Top + PaneHeaderH, leftWidth, Math.Max(0, contentArea.Height - PaneHeaderH));
			if (leftClip.Width <= 0 || leftClip.Height <= 0)
			{
				return;
			}
			if (!Rectangle.Round(g.VisibleClipBounds).IntersectsWith(leftClip))
			{
				return;
			}
			GraphicsState gstate = g.Save();
			g.IntersectClip(leftClip);
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.InterpolationMode = InterpolationMode.HighQualityBilinear;
			Typography.Prepare(g);
			using (StringFormat stringFormat = Typography.Format(StringAlignment.Center))
			{
				using (SolidBrush white = new SolidBrush(Color.White))
				{
					using (SolidBrush placeholder = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
					{
						stringFormat.LineAlignment = StringAlignment.Near;
						foreach (Tile tile in frequentTiles)
						{
							if (tile.Icon == null && tile.Target != null)
							{
								Bitmap icon = null;
								lock (tileIconCache)
								{
									tileIconCache.TryGetValue(tile.Target, out icon);
								}
								tile.Icon = icon;
							}
							PaintTile(g, tile, tile.Rect, tile.IconRect, stringFormat, white, placeholder, 0);
						}
					}
				}
			}
			g.Restore(gstate);
		}

		private void PaintPaneChrome(Graphics g, int cacheTop)
		{
			if (!DualColumnActive)
			{
				return;
			}
			Rectangle contentArea = ContentArea;
			int leftWidth = DualLeftPaneWidth(contentArea.Width);
			int gap = 22;
			int leftX = contentArea.Left;
			int rightX = contentArea.Left + leftWidth + gap;
			GraphicsState gstate = g.Save();
			g.ResetTransform();
			int textY = contentArea.Top + 4 - cacheTop;
			TextRenderer.DrawText(g, "最近使用", paneFont, new Rectangle(leftX + 6, textY, leftWidth - 12, 26), Color.FromArgb(215, 255, 255, 255), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
			TextRenderer.DrawText(g, "全部应用 (" + tiles.Count + ")", paneFont, new Rectangle(rightX + 6, textY, contentArea.Right - rightX - 12, 26), Color.FromArgb(215, 255, 255, 255), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
			using (Pen pen = new Pen(Color.FromArgb(38, 255, 255, 255)))
			{
				int x = rightX - gap / 2;
				g.DrawLine(pen, x, contentArea.Top + 6 - cacheTop, x, contentArea.Bottom - 4 - cacheTop);
			}
			g.Restore(gstate);
		}

		private void PaintIntoCache(IEnumerable<Tile> list, Rectangle area, bool clearCell)
		{
			using (Graphics graphics = Graphics.FromImage(gridCache))
			{
				using (StringFormat stringFormat = Typography.Format(StringAlignment.Center))
				{
					using (SolidBrush white = new SolidBrush(Color.White))
					{
						using (SolidBrush placeholder = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
						{
							using (SolidBrush brush = new SolidBrush(GridBackground))
							{
								graphics.SmoothingMode = SmoothingMode.AntiAlias;
								graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
								Typography.Prepare(graphics);
								graphics.TranslateTransform(0f, -area.Top);
								stringFormat.LineAlignment = StringAlignment.Near;
								foreach (Tile item in list)
								{
									if (clearCell)
									{
										graphics.CompositingMode = CompositingMode.SourceCopy;
										graphics.SmoothingMode = SmoothingMode.None;
										graphics.FillRectangle(brush, item.Rect);
										graphics.SmoothingMode = SmoothingMode.AntiAlias;
										graphics.CompositingMode = CompositingMode.SourceOver;
									}
									PaintTile(graphics, item, item.Rect, item.IconRect, stringFormat, white, placeholder, area.Top);
									if (item.Icon != null)
									{
										gridHasIcon.Add(item);
									}
								}
							}
						}
					}
				}
			}
		}

		private static bool HasCjk(string s)
		{
			if (string.IsNullOrEmpty(s))
			{
				return false;
			}
			foreach (char c in s)
			{
				if ((c >= '⺀' && c <= '\u9fff') || (c >= '豈' && c <= '\ufaff') || (c >= '\uff00' && c <= '\uffef'))
				{
					return true;
				}
			}
			return false;
		}

		private void PaintTile(Graphics g, Tile t, Rectangle cell, Rectangle icon, StringFormat nameFormat, Brush white, Brush placeholder, int cacheTop)
		{
			if (t.Icon != null)
			{
				long timestamp = Stopwatch.GetTimestamp();
				g.DrawImage(Sized(t.Icon, t.Target ?? t.Shown, icon.Width, icon.Height), icon);
				double num = (double)(Stopwatch.GetTimestamp() - timestamp) * 1000.0 / (double)Stopwatch.Frequency;
				if (num > 80.0)
				{
					Program.Log("SLOW tile icon " + num.ToString("0") + " ms: " + t.Shown);
				}
			}
			else
			{
				using (GraphicsPath path = Layered.RoundedRect(icon, 20f))
				{
					g.FillPath(placeholder, path);
				}
			}
			string s = Typography.Safe(t.Shown);
			Font font = (HasCjk(s) ? tileNameFont : Typography.FontFor(titleFont, s));
			Rectangle bounds = new Rectangle(cell.Left + 6, icon.Bottom + 10 - cacheTop, cell.Width - 12, 34);
			TextRenderer.DrawText(g, s, font, bounds, Color.White, TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		}



		private Bitmap Sized(Image src, string key, int w, int h)
		{
			key = key + "|" + w + "x" + h;
			Bitmap value;
			if (sizedIcons.TryGetValue(key, out value))
			{
				return value;
			}
			if (sizedIcons.Count > 400)
			{
				foreach (Bitmap value2 in sizedIcons.Values)
				{
					value2.Dispose();
				}
				sizedIcons.Clear();
			}
			value = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
			using (Graphics graphics = Graphics.FromImage(value))
			{
				graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
				graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
				graphics.CompositingQuality = CompositingQuality.HighQuality;
				graphics.DrawImage(src, new Rectangle(0, 0, w, h));
			}
			sizedIcons[key] = value;
			return value;
		}

		private static bool IsPinned(Tile t)
		{
			if (t.Target == null)
			{
				return false;
			}
			if (DockForm.Instance != null)
			{
				return DockForm.Instance.IsPinned(t.Target);
			}
			return false;
		}

		private static void DrawRoundButton(Graphics g, Rectangle r, Color fill, string glyph, bool hot)
		{
			Rectangle rect = (hot ? Rectangle.Inflate(r, 2, 2) : r);
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(60, 0, 0, 0)))
			{
				g.FillEllipse(brush, rect.Left, rect.Top + 2, rect.Width, rect.Height);
			}
			using (SolidBrush brush2 = new SolidBrush(fill))
			{
				g.FillEllipse(brush2, rect);
			}
			Pen pen = new Pen(Color.White, 2f);
			pen.StartCap = LineCap.Round;
			pen.EndCap = LineCap.Round;
			pen.LineJoin = LineJoin.Round;
			using (Pen pen2 = pen)
			{
				float num = (float)rect.Left + (float)rect.Width / 2f;
				float num2 = (float)rect.Top + (float)rect.Height / 2f;
				float num3 = (float)rect.Width * 0.2f;
				switch (glyph)
				{
				case "+":
					g.DrawLine(pen2, num - num3, num2, num + num3, num2);
					g.DrawLine(pen2, num, num2 - num3, num, num2 + num3);
					break;
				case "x":
					g.DrawLine(pen2, num - num3, num2 - num3, num + num3, num2 + num3);
					g.DrawLine(pen2, num + num3, num2 - num3, num - num3, num2 + num3);
					break;
				default:
					g.DrawLines(pen2, new PointF[3]
					{
						new PointF(num - num3 * 1.1f, num2),
						new PointF(num - num3 * 0.2f, num2 + num3 * 0.9f),
						new PointF(num + num3 * 1.2f, num2 - num3 * 0.8f)
					});
					break;
				}
			}
		}

		private void HitTest(Point p, out int index, out bool onButton)
		{
			index = -1;
			onButton = false;
			int num = (int)Math.Round(scroll.Value);
			if (!PanelClip.Contains(p))
			{
				return;
			}
			if (DualColumnActive)
			{
				Rectangle contentArea = ContentArea;
				int leftWidth = DualLeftPaneWidth(contentArea.Width);
				if (p.X < contentArea.Left + leftWidth + 22 || p.Y < contentArea.Top + PaneHeaderH)
				{
					return;
				}
			}
			for (int j = 0; j < tiles.Count; j++)
			{
				Rectangle rect = tiles[j].Rect;
				rect.Offset(0, -num);
				if (rect.Contains(p))
				{
					index = j;
					break;
				}
			}
		}

		private int FrequentAt(Point p)
		{
			if (!DualColumnActive || frequentTiles.Count == 0 || !PanelClip.Contains(p))
			{
				return -1;
			}
			Rectangle contentArea = ContentArea;
			int leftWidth = DualLeftPaneWidth(contentArea.Width);
			Rectangle leftPane = new Rectangle(contentArea.Left, contentArea.Top + PaneHeaderH, leftWidth, Math.Max(0, contentArea.Height - PaneHeaderH));
			if (!leftPane.Contains(p))
			{
				return -1;
			}
			for (int j = 0; j < frequentTiles.Count; j++)
			{
				// The recent pane is fixed; it must never follow the right-hand scroll offset.
				if (frequentTiles[j].Rect.Contains(p))
				{
					return j;
				}
			}
			return -1;
		}

		private Rectangle LiveCell(int i)
		{
			if (i < 0 || i >= tiles.Count)
			{
				return Rectangle.Empty;
			}
			Tile tile = tiles[i];
			int num = (int)Math.Round(scroll.Value);
			Rectangle rectangle = tile.Rect;
			rectangle.Offset(0, -num);
			rectangle.Inflate(12, 16);
			return rectangle;
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			if (dragTile != null && (e.Button & MouseButtons.Left) != 0)
			{
				if (Math.Abs(e.X - dragStart.X) + Math.Abs(e.Y - dragStart.Y) <= 10)
				{
					return;
				}
				Tile tile = dragTile;
				dragTile = null;
				// Search results are transient files and stay put; programs the user added by hand are
				// real launchpad entries and can be dragged between the two tabs like everything else.
				if (!tile.IsFile || LaunchpadExtra.Has(tile.Target))
				{
					DataObject dataObject = new DataObject();
					dataObject.SetData(Brand.Slug + "App", tile.Name + "\n" + tile.Target);
					dragSource = tile;
					dragPoint = e.Location;
					dirty = true;
					Kick();
					DoDragDrop(dataObject, DragDropEffects.Copy | DragDropEffects.Move);
					dragSource = null;
					dropTile = null;
					dropKind = DropKind.None;
					dirty = true;
					Kick();
				}
				return;
			}
			int index;
			bool onButton;
			HitTest(e.Location, out index, out onButton);
			int num2 = ChipAt(e.Location);
			int freqNow = FrequentAt(e.Location);
			if (freqNow >= 0)
			{
				index = -1;
				onButton = false;
			}
			if (index != hover || onButton != hoverAction || num2 != chipHover || freqNow != frequentHover)
			{
				int i2 = hover;
				bool flag2 = openFolder == null && dragTile == null && num2 == chipHover && scroll.IsSettled(scrollGoal, 0.3) && freqNow == frequentHover;
				chipHover = num2;
				hover = index;
				hoverAction = onButton;
				frequentHover = freqNow;
				hoverDirty = (flag2 && freqNow < 0 ? Rectangle.Union(LiveCell(i2), LiveCell(index)) : Rectangle.Empty);
				dirty = true;
				Kick();
				if (perfLatN < 200)
				{
					tHoverQ = Stopwatch.GetTimestamp();
				}
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Left)
			{
				int index;
				bool onButton;
				HitTest(e.Location, out index, out onButton);
				if (index >= 0 && !onButton && FrequentAt(e.Location) < 0)
				{
					dragTile = tiles[index];
					dragStart = e.Location;
				}
			}
		}

		protected override void OnDragEnter(DragEventArgs e)
		{
			base.OnDragEnter(e);
			string fmts = "";
			try { fmts = string.Join(",", e.Data.GetFormats()); } catch { }
			Program.Log("DROP enter fmts=" + fmts);
			e.Effect = ((dragSource != null) ? DragDropEffects.Move : (e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None));
		}

		protected override void OnDragOver(DragEventArgs e)
		{
			base.OnDragOver(e);
			if (dragSource == null)
			{
				e.Effect = (e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None);
				return;
			}
			dragPoint = PointToClient(new Point(e.X, e.Y));
			ComputeDrop(dragPoint);
			e.Effect = ((dropKind != 0) ? DragDropEffects.Move : DragDropEffects.None);
			Rectangle contentArea = ContentArea;
			if (dragPoint.Y < contentArea.Top + 36)
			{
				scrollGoal = Math.Max(0.0, scrollGoal - 14.0);
			}
			else if (dragPoint.Y > contentArea.Bottom - 36)
			{
				scrollGoal = Math.Min(maxScroll, scrollGoal + 14.0);
			}
			dirty = true;
			Kick();
		}

		protected override void OnDragLeave(EventArgs e)
		{
			base.OnDragLeave(e);
			dropKind = DropKind.None;
			dropTile = null;
			dirty = true;
		}

		protected override void OnDragDrop(DragEventArgs e)
		{
			base.OnDragDrop(e);
			if (dragSource == null)
			{
				// Files dragged in from Explorer become tiles in the tab you are looking at.
				if (e.Data.GetDataPresent(DataFormats.FileDrop))
				{
					string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
					int added = 0, seen = 0;
					if (files != null)
					{
						foreach (string path in files)
						{
							if (LaunchpadExtra.Add(category, path)) added++;
							else seen++;
						}
						AddExtraTiles();
					}
					Program.Log("DROP files=" + (files == null ? 0 : files.Length) + " added=" + added + " existing=" + seen + " tab=" + category);
					try
					{
						if (added > 0) ScreenCapture.Toast("已添加 " + added + " 个程序到「" + category + "」");
						else if (files != null && files.Length > 0) ScreenCapture.Toast("这些程序已经在启动台里了");
					}
					catch { }
				}
				else Program.Log("DROP ignored: no FileDrop");
				return;
			}
			Point p = PointToClient(new Point(e.X, e.Y));
			ComputeDrop(p);
			Tile tile = dragSource;
			Tile tile2 = dropTile;
			DropKind dropKind = this.dropKind;
			this.dropKind = DropKind.None;
			dropTile = null;
			switch (dropKind)
			{
			default:
				return;
			case DropKind.Remove:
				LaunchpadFolders.Set(tile.Target, null);
				break;
			case DropKind.Before:
			case DropKind.After:
				ReorderTiles(tile, tile2, dropKind == DropKind.After);
				break;
			case DropKind.ToMine:
			case DropKind.ToSystem:
				if (tile.Target != null)
				{
					string group = category;
					LaunchpadGroups.Set(tile.Target, group);
					category = group;
					search = "";
				}
				break;
			}
			selected = -1;
			hover = -1;
			SortAllTiles();
			ApplyFilter();
			LayoutAll();
			dirty = true;
			Kick();
		}

		private void ComputeDrop(Point p)
		{
			dropKind = DropKind.None;
			dropTile = null;
			Tile tile = dragSource;
			if (tile == null || search.Length > 0)
			{
				return;
			}
			int index;
			bool onButton;
			HitTest(p, out index, out onButton);
			if (openFolder != null && string.Equals(LaunchpadFolders.Of(tile.Target), openFolder, StringComparison.OrdinalIgnoreCase) && (FolderBackRect.Contains(p) || (index < 0 && !FolderNameRect.Contains(p))))
			{
				dropKind = DropKind.Remove;
				return;
			}
			int num = (int)Math.Round(scroll.Value);
			if (index < 0 || tiles[index] == tile)
			{
				return;
			}
			Tile tile3 = tiles[index];
			Rectangle rect2 = tile3.Rect;
			rect2.Offset(0, -num);
			double num2 = (double)(p.X - rect2.Left) / (double)rect2.Width;
			bool flag = num2 >= 0.28 && num2 <= 0.72;
			if (flag && openFolder != null)
			{
				dropKind = DropKind.Remove;
			}
			else
			{
				dropKind = ((num2 < 0.5) ? DropKind.Before : DropKind.After);
				dropTile = tile3;
			}
		}

		private void ReorderTiles(Tile src, Tile dst, bool after)
		{
			List<string> order = (from t in allTiles
				select t.Target into x
				where x != null
				select x).ToList();
			List<string> moving = new List<string> { src.Target };
			order.RemoveAll((string x) => moving.Contains(x));
			string item = dst.Target;
			int num = order.IndexOf(item);
			if (num < 0)
			{
				num = order.Count;
			}
			else if (after)
			{
				num++;
			}
			order.InsertRange(num, moving);
			LaunchpadOrder.SetOrder(order);
			LaunchpadOrder.Mode = "custom";
		}

		private void DrawDragOverlay(Graphics g, int offset)
		{
			if (dragSource == null)
			{
				return;
			}
			if (dropTile != null)
			{
				Rectangle rect = dropTile.Rect;
				Rectangle iconRect = dropTile.IconRect;
				rect.Offset(0, -offset);
				iconRect.Offset(0, -offset);
				if (dropKind == DropKind.Before || dropKind == DropKind.After)
				{
					int num = ((dropKind == DropKind.Before) ? (rect.Left + 3) : (rect.Right - 7));
					using (GraphicsPath path2 = Layered.RoundedRect(new Rectangle(num, iconRect.Top - 4, 4, iconRect.Height + 8), 2f))
					{
						using (SolidBrush brush2 = new SolidBrush(Color.White))
						{
							g.FillPath(brush2, path2);
						}
					}
				}
			}
			Rectangle destRect = new Rectangle(dragPoint.X - 50, dragPoint.Y - 50, 100, 100);
			if (dragSource.Icon != null)
			{
				g.DrawImage(dragSource.Icon, destRect, 0, 0, dragSource.Icon.Width, dragSource.Icon.Height, GraphicsUnit.Pixel, ghostAttr);
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			dragTile = null;
			int num = ((e.Button == MouseButtons.Left) ? ChipAt(e.Location) : (-1));
			if (num >= 0)
			{
				category = cats[num];
				search = "";
				selected = -1;
				hover = -1;
				scroll = new Spring(0.0);
				scrollGoal = 0.0;
				ApplyFilter();
				LayoutAll();
				dirty = true;
				Kick();
				return;
			}
			if (e.Button == MouseButtons.Left && openFolder == null && SortRect.Contains(e.Location))
			{
				ShowSortMenu();
				return;
			}
			if (e.Button == MouseButtons.Left && openFolder == null && DualRect.Contains(e.Location))
			{
				ToggleTwoColumn();
				return;
			}
			int index;
			bool onButton;
			HitTest(e.Location, out index, out onButton);
			int freqIndex = FrequentAt(e.Location);
			if (e.Button == MouseButtons.Right)
			{
				if (openFolder == null)
				{
					if (freqIndex >= 0 && (!frequentTiles[freqIndex].IsFile || LaunchpadExtra.Has(frequentTiles[freqIndex].Target)))
					{
						ShowTileMenu(frequentTiles[freqIndex], e.Location);
					}
					else if (index >= 0 && (!tiles[index].IsFile || LaunchpadExtra.Has(tiles[index].Target)))
					{
						ShowTileMenu(tiles[index], e.Location);
					}
					else if (index < 0 && freqIndex < 0 && ContentArea.Contains(e.Location) && !SortRect.Contains(e.Location) && !DualRect.Contains(e.Location))
					{
						ShowAddMenu(e.Location);
					}
				}
			}
			else
			{
				if (e.Button != MouseButtons.Left)
				{
					return;
				}
				if (renaming && !FolderNameRect.Contains(e.Location))
				{
					CommitRename();
				}
				if (freqIndex >= 0)
				{
					ActivateTile(frequentTiles[freqIndex]);
					return;
				}
				if (index < 0)
				{
					if (openFolder == null && !PanelRect.Contains(e.Location) && !PillRect.Contains(e.Location))
					{
						BeginClose();
					}
					else if (e.Y >= base.Height - 96 && (e.X < 96 || e.X >= base.Width - 96))
					{
						BeginClose();
					}
					else
					{
						if (openFolder == null)
						{
							return;
						}
						if (FolderNameRect.Contains(e.Location))
						{
							if (openFolder != "不常用")
							{
								renaming = true;
								renameBuffer = openFolder;
								dirty = true;
							}
						}
						else
						{
							ShowFolder(null);
						}
					}
				}
				else
				{
					Tile t = tiles[index];
					ActivateTile(t);
				}
			}
		}

		private static bool InFolder(Tile t, string folder)
		{
			return string.Equals(LaunchpadFolders.Of(t.Target), folder, StringComparison.OrdinalIgnoreCase);
		}

		private static string GroupOf(Tile t)
		{
			// Explicit choices win over the heuristic: a tile dragged onto the other tab, or a program
			// the user added by hand, carries its own group.
			string over = LaunchpadGroups.Of(t.Target);
			if (over != null)
			{
				return over;
			}
			string extra = LaunchpadExtra.GroupOf(t.Target);
			if (extra != null)
			{
				return extra;
			}
			return "其他";
		}

		private bool InLaunchpadGroup(Tile t)
		{
			// 分类 mode is purpose-based, not 我的软件 / 系统自带 any more.
			return string.Equals(CategoryOf(t), category, StringComparison.Ordinal);
		}

		private void ShowFolder(string name)
		{
			openFolder = name;
			renaming = false;
			selected = -1;
			hover = -1;
			frequentHover = -1;
			scroll = new Spring(0.0);
			scrollGoal = 0.0;
			ApplyFilter();
			LayoutAll();
			dirty = true;
		}

		private void DrawFolderPanel(Graphics g)
		{
			Rectangle folderBackRect = FolderBackRect;
			using (GraphicsPath path = Layered.RoundedRect(folderBackRect, 19f))
			{
				using (SolidBrush brush = new SolidBrush(Color.FromArgb((dropKind == DropKind.Remove) ? 90 : 40, 255, 255, 255)))
				{
					using (Pen pen = new Pen(Color.FromArgb(46, 255, 255, 255)))
					{
						using (SolidBrush b = new SolidBrush(Color.White))
						{
							g.FillPath(brush, path);
							g.DrawPath(pen, path);
							if (openFolder == "不常用")
							{
								using (Font font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Regular, GraphicsUnit.Point))
								{
									TextRenderer.DrawText(g, "‹  启动台", font, folderBackRect, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
								}
							}
							else
							{
								Gfx.DrawString(g, "‹  All Apps", titleFont, b, folderBackRect, Typography.Format(StringAlignment.Center));
							}
						}
					}
				}
			}
			Rectangle folderNameRect = FolderNameRect;
			if (renaming)
			{
				using (GraphicsPath path2 = Layered.RoundedRect(folderNameRect, 10f))
				{
					using (SolidBrush brush2 = new SolidBrush(Color.FromArgb(50, 255, 255, 255)))
					{
						g.FillPath(brush2, path2);
					}
				}
			}
			using (SolidBrush b2 = new SolidBrush(Color.White))
			{
				if (openFolder == "不常用")
				{
					using (Font font2 = new Font("Microsoft YaHei UI", 15f, FontStyle.Regular, GraphicsUnit.Point))
					{
						TextRenderer.DrawText(g, renaming ? (renameBuffer + "|") : "不常用抽屉", font2, folderNameRect, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
						return;
					}
				}
				Gfx.DrawString(g, renaming ? (renameBuffer + "|") : openFolder, searchFont, b2, folderNameRect, Typography.Format(StringAlignment.Center));
			}
		}

		private void CommitRename()
		{
			renaming = false;
			if (!(openFolder == "不常用"))
			{
				string text = renameBuffer.Trim().Replace('\t', ' ');
				if (text.Length > 0 && openFolder != null && text != openFolder)
				{
					LaunchpadFolders.Rename(openFolder, text);
					LaunchpadPins.Rename("folder:" + openFolder, "folder:" + text);
					openFolder = text;
				}
				ApplyFilter();
				LayoutAll();
				dirty = true;
			}
		}

		private void ActivateTile(Tile t)
		{
			LaunchTile(t);
		}






		protected override void OnMouseWheel(MouseEventArgs e)
		{
			base.OnMouseWheel(e);
			// The recent pane is fixed; wheel over it must not move the right-hand app list.
			if (DualColumnActive && openFolder == null)
			{
				Rectangle contentArea = ContentArea;
				if (e.X < contentArea.Left + DualLeftPaneWidth(contentArea.Width))
				{
					return;
				}
			}
			// Vertical wheel belongs to the app grid everywhere, including over the category strip.
			// The strip only scrolls horizontally with Shift, so the pointer never feels "stuck" at the top.
			if (openFolder == null && (ModifierKeys & Keys.Shift) == Keys.Shift && ChipRow.Contains(e.Location))
			{
				chipScroll = Math.Max(0, Math.Min(Math.Max(0, chipTotal - ChipRow.Width), chipScroll - e.Delta / 2));
				dirty = true;
				Kick();
			}
			else
			{
				double wheel = -(double)e.Delta;
				scrollGoal = Math.Max(0.0, Math.Min(maxScroll, scrollGoal + wheel * 0.5));
				scroll.Snap(scrollGoal); // exactly as far as the wheel turned, in the same message
				hoverDirty = Rectangle.Empty;
				PaintScrollNow();
			}
		}

		protected override void OnKeyPress(KeyPressEventArgs e)
		{
			base.OnKeyPress(e);
			if (renaming)
			{
				if (e.KeyChar == '\b')
				{
					if (renameBuffer.Length > 0)
					{
						renameBuffer = renameBuffer.Substring(0, renameBuffer.Length - 1);
					}
				}
				else if (!char.IsControl(e.KeyChar) && renameBuffer.Length < 40)
				{
					renameBuffer += e.KeyChar;
				}
				dirty = true;
			}
			else if (e.KeyChar == '\b')
			{
				if (search.Length > 0)
				{
					search = search.Substring(0, search.Length - 1);
					RefreshSearch();
				}
			}
			else if (!char.IsControl(e.KeyChar))
			{
				openFolder = null;
				search += e.KeyChar;
				RefreshSearch();
			}
		}

		private static void ReleaseSearchIcons(List<Tile> results)
        {
            // Search tiles own their bitmaps. App and quick-action icons belong to other caches.
            foreach(var item in results){
                if(item.Icon!=null){item.Icon.Dispose();item.Icon=null;}
            }
            results.Clear();
        }

        private void RefreshSearch()
        {
            ReleaseSearchIcons(fileTiles);
			int seq = ++fileSeq;
			string q = search;
			if (q.Length > 0 && QuickSearch.Answer(q)==null)
			{
				ThreadPool.QueueUserWorkItem(delegate
				{
					Thread.Sleep(115);
                    if(disposedFlag || seq!=System.Threading.Volatile.Read(ref fileSeq))return;
                    List<Spotlight.Result> source = Spotlight.SearchFiles(q);
					List<Tile> made = new List<Tile>();
					foreach (Spotlight.Result item in source.Take(24))
					{
                        if(disposedFlag || seq!=System.Threading.Volatile.Read(ref fileSeq)){ReleaseSearchIcons(made);return;}
						Bitmap bitmap = DockForm.LoadShellIcon(item.Path, 0u, 0u);
						made.Add(new Tile
						{
							Name = item.Name,
							Target = item.Path,
							IsFile = true,
							Icon = ((bitmap == null) ? null : DockForm.Tile(bitmap))
						});
					}
					try
					{
						BeginInvoke((Action)delegate
						{
							if(disposedFlag || seq!=fileSeq || search!=q){ ReleaseSearchIcons(made);return; }
							fileTiles = made;
							ApplyFilter();
							if (selected >= tiles.Count)
							{
								selected = ((tiles.Count <= 0) ? (-1) : 0);
							}
							LayoutAll();
							dirty = true;
							Kick();
						});
					}
					catch
					{
                        ReleaseSearchIcons(made);
                    }
				});
			}
			ApplyFilter();
			scroll = new Spring(0.0);
			scrollGoal = 0.0;
			selected = ((tiles.Count <= 0) ? (-1) : 0);
			LayoutAll();
			dirty = true;
		}

		protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
		{
			switch (keyData)
			{
			case Keys.Escape:
				if (tileMenu != null)
				{
					return true;
				}
				if (renaming)
				{
					renaming = false;
					dirty = true;
				}
				else if (search.Length > 0)
				{
					search = "";
					RefreshSearch();
				}
				else if (openFolder != null)
				{
					ShowFolder(null);
				}
				else
				{
					BeginClose();
				}
				return true;
			case Keys.Tab:
				return true;
			case Keys.Left:
				MoveSelection(-1, 0);
				return true;
			case Keys.Right:
				MoveSelection(1, 0);
				return true;
			case Keys.Up:
				MoveSelection(0, -1);
				return true;
			case Keys.Down:
				MoveSelection(0, 1);
				return true;
			case Keys.Return:
				if (renaming)
				{
					CommitRename();
				}
				else if (selected >= 0 && selected < tiles.Count)
				{
					ActivateTile(tiles[selected]);
				}
				return true;
			default:
				return base.ProcessCmdKey(ref msg, keyData);
			}
		}

		private void MoveSelection(int dx, int dy)
		{
			int num = tiles.Count;
			if (num == 0)
			{
				return;
			}
			if (selected < 0)
			{
				selected = 0;
			}
			else
			{
				selected = Math.Max(0, Math.Min(num - 1, selected + dx + dy * columns));
			}
			Rectangle contentArea = ContentArea;
			int num2 = tiles[selected].Rect.Top - contentArea.Top;
			int num3 = num2 + 160;
			if ((double)num2 < scrollGoal)
			{
				scrollGoal = num2;
			}
			else if ((double)num3 > scrollGoal + (double)contentArea.Height)
			{
				scrollGoal = num3 - contentArea.Height;
			}
			scrollGoal = Math.Max(0.0, Math.Min(maxScroll, scrollGoal));
			hover = -1;
			dirty = true;
			Kick();
		}


		private void LaunchTile(Tile t)
		{
            if(t.QuickAction!=null){suppressRestore=true;BeginClose();t.QuickAction();return;}
			suppressRestore = true;
			BeginClose();
			if (t.IsFile)
			{
				try
				{
					ProcessStartInfo processStartInfo = new ProcessStartInfo(t.Target);
					processStartInfo.UseShellExecute = true;
					Process.Start(processStartInfo);
					return;
				}
				catch
				{
					return;
				}
			}
			LaunchpadUsage.Touch(t.Target);
			Pwa.Launch(t.Target);
		}

		private void TogglePin(Tile t)
		{
			DockForm instance = DockForm.Instance;
			if (instance != null)
			{
				if (instance.IsPinned(t.Target))
				{
					instance.RemoveApp(t.Target);
				}
				else
				{
					instance.AddApp(t.Name, t.Target);
				}
				dirty = true;
			}
		}

		private void ShowTileMenu(Tile t, Point at)
		{
            if(t.QuickAction!=null)return;
			if (tileMenu != null)
			{
				tileMenu.Close();
			}
			List<MenuEntry> list = new List<MenuEntry>();
			bool flag = IsPinned(t);
			// The old hover "+" badge is gone. Put the Dock action first in the right-click menu.
			list.Add(MenuEntry.Item(flag ? "Remove from Dock" : "Add to Dock", null, delegate
			{
				TogglePin(t);
			}));
			list.Add(MenuEntry.Sep());
			list.Add(MenuEntry.Item("Open", null, delegate
			{
				LaunchTile(t);
			}));
			string family = StoreFamily(t.Target);
			bool extra = LaunchpadExtra.Has(t.Target);
			if (!extra)
			{
				list.Add(MenuEntry.Sep());
				list.Add(MenuEntry.Item(Zh.T("Uninstall"), null, delegate
				{
					UninstallTile(t, family);
				}));
			}
			if (extra)
			{
				list.Add(MenuEntry.Sep());
				list.Add(MenuEntry.Item("从启动台移除", null, delegate
				{
					LaunchpadExtra.Remove(t.Target);
					LaunchpadGroups.Set(t.Target, null);
					AddExtraTiles();
				}));
			}
			MenuPopup menu = null;
			int bottomLimit = int.MaxValue;
			try
			{
				DockForm instance = DockForm.Instance;
				if (instance != null && instance.Visible && instance.Bounds.Top > Screen.FromPoint(PointToScreen(at)).Bounds.Top)
				{
					bottomLimit = instance.Bounds.Top - 6;
				}
			}
			catch
			{
			}
			menu = new MenuPopup(list, PointToScreen(at), 0, delegate
			{
				if (tileMenu == menu)
				{
					tileMenu = null;
				}
				try
				{
					BeginInvoke((Action)delegate
					{
						if (!closing && !base.IsDisposed && tileMenu == null)
						{
							WinUtil.Focus(base.Handle);
							Activate();
						}
					});
				}
				catch
				{
				}
			}, 20, bottomLimit);
			tileMenu = menu;
			menu.Show();
		}

		private void AddExtraTiles()
		{
			allTiles.Clear();
			BuildTiles();
			ApplyFilter();
			LayoutAll();
			selected = -1;
			hover = -1;
			dirty = true;
			Kick();
		}

		// Right-click on empty space in the Launchpad: add a program by hand.
		private void ShowAddMenu(Point at)
		{
			if (tileMenu != null)
			{
				tileMenu.Close();
			}
			List<MenuEntry> list = new List<MenuEntry>();
			list.Add(MenuEntry.Item("添加程序…", null, delegate
			{
				using (OpenFileDialog dialog = new OpenFileDialog())
				{
					dialog.Title = "添加到启动台";
					dialog.Filter = "程序 (*.exe;*.lnk;*.bat;*.cmd)|*.exe;*.lnk;*.bat;*.cmd|所有文件 (*.*)|*.*";
					dialog.Multiselect = true;
					if (dialog.ShowDialog(this) != DialogResult.OK)
					{
						return;
					}
					foreach (string path in dialog.FileNames)
					{
						LaunchpadExtra.Add(category, path);
					}
					AddExtraTiles();
				}
			}));
			MenuPopup menu = null;
			menu = new MenuPopup(list, PointToScreen(at), 0, delegate
			{
				if (tileMenu == menu)
				{
					tileMenu = null;
				}
			}, 20);
			tileMenu = menu;
			menu.Show();
		}

		private void ShowSortMenu()
		{
			if (tileMenu != null)
			{
				tileMenu.Close();
			}
			string mode = LaunchpadOrder.Mode;
			List<MenuEntry> list = new List<MenuEntry>();
			bool splitNow = SplitEnabled();
			bool dualNow = TwoColumnDefaultEnabled();
			list.Add(new MenuEntry
			{
				Text = "双栏显示最近使用",
				Action = delegate
				{
					ToggleTwoColumn();
				},
				Checked = dualNow
			});
			list.Add(MenuEntry.Sep());
			list.Add(new MenuEntry
			{
				Text = "按用途分类显示",
				Action = delegate
				{
					SetCfg.Set("launchpad-split", splitNow ? null : "on", false);
					category = "其他";
					selected = -1;
					hover = -1;
					ApplyFilter();
					lastStaticKey = int.MinValue;
					LayoutAll();
					dirty = true;
					Kick();
				},
				Checked = splitNow
			});
			list.Add(MenuEntry.Sep());
			list.Add(new MenuEntry
			{
				Text = "Name A–Z",
				Action = delegate
				{
					SetSort("name-asc");
				},
				Checked = (mode == "name-asc")
			});
			list.Add(new MenuEntry
			{
				Text = "Name Z–A",
				Action = delegate
				{
					SetSort("name-desc");
				},
				Checked = (mode == "name-desc")
			});
			list.Add(new MenuEntry
			{
				Text = "Newest installed first",
				Action = delegate
				{
					SetSort("date-new");
				},
				Checked = (mode == "date-new")
			});
			list.Add(new MenuEntry
			{
				Text = "Oldest installed first",
				Action = delegate
				{
					SetSort("date-old");
				},
				Checked = (mode == "date-old")
			});
			list.Add(new MenuEntry
			{
				Text = "Custom order",
				Action = delegate
				{
					SetSort("custom");
				},
				Checked = (mode == "custom")
			});

			List<MenuEntry> entries = list;
			Rectangle sortRect = SortRect;
			MenuPopup menu = null;
			menu = new MenuPopup(entries, PointToScreen(new Point(sortRect.Left, sortRect.Bottom + 6)), 0, delegate
			{
				if (tileMenu == menu)
				{
					tileMenu = null;
				}
				try
				{
					BeginInvoke((Action)delegate
					{
						if (!closing && !base.IsDisposed && tileMenu == null)
						{
							WinUtil.Focus(base.Handle);
							Activate();
						}
					});
				}
				catch
				{
				}
			});
			tileMenu = menu;
			menu.Show();
		}

		private void SetSort(string mode)
		{
			if (mode == "custom" && LaunchpadOrder.IndexMap().Count == 0)
			{
				LaunchpadOrder.SetOrder((from t in allTiles
					select t.Target into x
					where x != null
					select x).ToList());
			}
			LaunchpadOrder.Mode = mode;
			selected = -1;
			hover = -1;
			SortAllTiles();
			ApplyFilter();
			LayoutAll();
			dirty = true;
			Kick();
		}

		private static string StoreFamily(string target)
		{
			string text = target.Substring("shell:AppsFolder\\".Length);
			int num = text.IndexOf('!');
			if (num <= 0)
			{
				return null;
			}
			string text2 = text.Substring(0, num);
			if (!Regex.IsMatch(text2, "^[A-Za-z0-9._-]+$"))
			{
				return null;
			}
			return text2;
		}

		private static string FindUninstallCommand(string name)
		{
			List<string> targets = AppDirectory.TargetsFor(name);
			Func<RegistryKey, bool> func = delegate(RegistryKey app)
			{
				string[] array3 = new string[2] { "InstallLocation", "DisplayIcon" };
				foreach (string text5 in array3)
				{
					string text6 = ((app.GetValue(text5) as string) ?? "").Trim('"');
					int num = text6.LastIndexOf(',');
					if (text5 == "DisplayIcon" && num > 0)
					{
						text6 = text6.Substring(0, num).Trim('"');
					}
					if (text6.Length >= 6)
					{
						foreach (string item in targets)
						{
							if (string.Equals(item, text6, StringComparison.OrdinalIgnoreCase) || item.StartsWith(text6.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
							{
								return true;
							}
						}
					}
				}
				return false;
			};
			string text = null;
			KeyValuePair<RegistryKey, string>[] array = new KeyValuePair<RegistryKey, string>[3]
			{
				new KeyValuePair<RegistryKey, string>(Registry.LocalMachine, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall"),
				new KeyValuePair<RegistryKey, string>(Registry.LocalMachine, "SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Uninstall"),
				new KeyValuePair<RegistryKey, string>(Registry.CurrentUser, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Uninstall")
			};
			string text2 = null;
			KeyValuePair<RegistryKey, string>[] array2 = array;
			for (int i = 0; i < array2.Length; i++)
			{
				KeyValuePair<RegistryKey, string> keyValuePair = array2[i];
				try
				{
					using (RegistryKey registryKey = keyValuePair.Key.OpenSubKey(keyValuePair.Value))
					{
						if (registryKey == null)
						{
							continue;
						}
						string[] subKeyNames = registryKey.GetSubKeyNames();
						foreach (string name2 in subKeyNames)
						{
							using (RegistryKey registryKey2 = registryKey.OpenSubKey(name2))
							{
								string text3 = ((registryKey2 == null) ? null : (registryKey2.GetValue("DisplayName") as string));
								if (string.IsNullOrEmpty(text3) || (registryKey2.GetValue("SystemComponent") is int && (int)registryKey2.GetValue("SystemComponent") == 1))
								{
									continue;
								}
								string text4 = (registryKey2.GetValue("QuietUninstallString") ?? registryKey2.GetValue("UninstallString")) as string;
								if (!string.IsNullOrWhiteSpace(text4) && UninstallerExists(text4))
								{
									if (string.Equals(text3, name, StringComparison.OrdinalIgnoreCase))
									{
										return FixMsi(text4);
									}
									if (text == null && func(registryKey2))
									{
										text = FixMsi(text4);
									}
									if (text2 == null && Math.Min(text3.Length, name.Length) >= 4 && (text3.StartsWith(name, StringComparison.OrdinalIgnoreCase) || name.StartsWith(text3, StringComparison.OrdinalIgnoreCase)))
									{
										text2 = FixMsi(text4);
									}
								}
							}
						}
					}
				}
				catch
				{
				}
			}
			return text ?? text2 ?? FolderUninstaller(targets);
		}

		private static string FolderUninstaller(List<string> targets)
		{
			string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
			foreach (string target in targets)
			{
				try
				{
					string directoryName = Path.GetDirectoryName(target);
					if (string.IsNullOrEmpty(directoryName) || directoryName.Length < 8 || directoryName.StartsWith(folderPath, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(directoryName))
					{
						continue;
					}
					string[] array = new string[3] { "unins???.exe", "Uninstall*.exe", "uninst*.exe" };
					foreach (string searchPattern in array)
					{
						string[] files = Directory.GetFiles(directoryName, searchPattern);
						int num = 0;
						if (num < files.Length)
						{
							string text = files[num];
							return "\"" + text + "\"";
						}
					}
				}
				catch
				{
				}
			}
			return null;
		}

		private static bool UninstallerExists(string cmd)
		{
			string text = cmd.Trim();
			string text2 = null;
			if (text.StartsWith("\""))
			{
				int num = text.IndexOf('"', 1);
				if (num > 0)
				{
					text2 = text.Substring(1, num - 1);
				}
			}
			else
			{
				int num2 = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
				if (num2 > 0)
				{
					text2 = text.Substring(0, num2 + 4);
				}
			}
			if (text2 == null || text2.Length < 3 || text2[1] != ':')
			{
				return true;
			}
			return File.Exists(Environment.ExpandEnvironmentVariables(text2));
		}

		private static string FixMsi(string cmd)
		{
			if (cmd.IndexOf("msiexec", StringComparison.OrdinalIgnoreCase) < 0)
			{
				return cmd;
			}
			cmd = Regex.Replace(cmd, "/I(?=\\s*\\{)", "/X", RegexOptions.IgnoreCase);
			return cmd + " /passive /norestart";
		}

		private void UninstallTile(Tile t, string family)
		{
			string win32Cmd = ((family == null) ? FindUninstallCommand(t.Name) : null);
			if (family == null && win32Cmd == null)
			{
				MessageBox.Show(this, Zh.F("No working uninstaller found for {0} (its uninstall entry is missing or points at a deleted file). Nothing was changed.", t.Name), Zh.T("Uninstall"), MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
			}
			else
			{
				if (MessageBox.Show(this, Zh.F("Uninstall {0}?", t.Name), Zh.T("Uninstall"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
				{
					return;
				}
				if (Environment.GetEnvironmentVariable("VINEDOCK_UNINSTALL_DRYRUN") == "1")
				{
					MessageBox.Show(this, "Dry run. Would run:\n" + ((family != null) ? ("Remove-AppxPackage (family " + family + ")") : win32Cmd), Zh.T("Uninstall"), MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
					return;
				}
				ThreadPool.QueueUserWorkItem(delegate
				{
					bool ok = false;
					string error = null;
					try
					{
						ProcessStartInfo processStartInfo;
						if (family != null)
						{
							processStartInfo = new ProcessStartInfo("powershell.exe", "-NoProfile -Command \"$p = Get-AppxPackage | ? { $_.PackageFamilyName -eq '" + family + "' -and -not $_.NonRemovable }; if (-not $p) { exit 2 }; $p | Remove-AppxPackage -ErrorAction Stop\"")
							{
								UseShellExecute = false,
								CreateNoWindow = true
							};
						}
						else
						{
							string text = null;
							string arguments = "";
							string text2 = win32Cmd.Trim();
							if (text2.StartsWith("\""))
							{
								int num = text2.IndexOf('"', 1);
								if (num > 0)
								{
									text = text2.Substring(1, num - 1);
									arguments = text2.Substring(num + 1).Trim();
								}
							}
							else
							{
								int num2 = text2.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
								if (num2 > 0)
								{
									text = text2.Substring(0, num2 + 4);
									arguments = text2.Substring(num2 + 4).Trim();
								}
							}
							processStartInfo = ((text != null) ? new ProcessStartInfo(text, arguments)
							{
								UseShellExecute = true
							} : new ProcessStartInfo("cmd.exe", "/c \"" + win32Cmd + "\"")
							{
								UseShellExecute = true
							});
						}
						Process process;
						try
						{
							process = Process.Start(processStartInfo);
						}
						catch (Win32Exception ex)
						{
							if (ex.NativeErrorCode != 740 || !processStartInfo.UseShellExecute)
							{
								throw;
							}
							processStartInfo.Verb = "runas";
							process = Process.Start(processStartInfo);
						}
						using (Process process2 = process)
						{
							process2.WaitForExit();
							ok = process2.ExitCode == 0 || process2.ExitCode == 3010;
							if (!ok)
							{
								error = ((process2.ExitCode == 2 && family != null) ? Zh.T("Windows does not allow removing this app.") : Zh.F("The uninstaller exited with code {0}.", process2.ExitCode));
							}
						}
					}
					catch (Exception ex2)
					{
						error = ex2.Message;
					}
					try
					{
						BeginInvoke((Action)delegate
						{
							if (!ok)
							{
								MessageBox.Show(this, Zh.F("Could not uninstall {0}. {1}", t.Name, error), Zh.T("Uninstall"), MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
							}
							else
							{
								allTiles.Remove(t);
								LaunchpadFolders.Set(t.Target, null);
								ApplyFilter();
								lock (AppDirectory.Names)
								{
									AppDirectory.Apps.RemoveAll((KeyValuePair<string, string> a) => "shell:AppsFolder\\" + a.Value == t.Target);
									AppDirectory.Names.Remove(t.Target.Substring("shell:AppsFolder\\".Length));
								}
								lock (tileIconCache)
								{
									tileIconCache.Remove(t.Target);
								}
								LayoutAll();
								dirty = true;
							}
						});
					}
					catch
					{
					}
				});
			}
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				timer.Dispose();
				caretTimer.Dispose();
				if (caretPatch != null)
				{
					caretPatch.Dispose();
					caretPatch = null;
				}
				if (deskBlur != null)
				{
					deskBlur.Dispose();
				}
			}
			base.Dispose(disposing);
		}
	}
}

