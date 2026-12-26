using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace VineDock
{
	internal static class WindowTheme
	{
		private delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

		private delegate bool EnumProc(IntPtr hwnd, IntPtr param);

		public struct WRect
		{
			public int Left;

			public int Top;

			public int Right;

			public int Bottom;
		}

		private enum CaptionKind
		{
			None,
			Styled,
			Standard
		}

		private const uint EVENT_SYSTEM_FOREGROUND = 3u;

		private const uint EVENT_SYSTEM_MOVESIZEEND = 11u;

		private const uint EVENT_SYSTEM_MINIMIZESTART = 22u;

		private const uint EVENT_SYSTEM_MINIMIZEEND = 23u;

		private const uint EVENT_OBJECT_CREATE = 32768u;

		private const uint EVENT_OBJECT_DESTROY = 32769u;

		private const uint EVENT_OBJECT_SHOW = 32770u;

		private const uint EVENT_OBJECT_HIDE = 32771u;

		private const uint EVENT_OBJECT_LOCATIONCHANGE = 32779u;

		private const uint EVENT_OBJECT_NAMECHANGE = 32780u;

		private const uint EVENT_OBJECT_CLOAKED = 32791u;

		private const uint EVENT_OBJECT_UNCLOAKED = 32792u;

		private const uint WINEVENT_OUTOFCONTEXT = 0u;

		private const uint WINEVENT_SKIPOWNPROCESS = 2u;

		private const int WS_CAPTION = 12582912;

		private const int WS_CHILD = 1073741824;

		private const int WS_MINIMIZEBOX = 131072;

		private const int WS_MAXIMIZEBOX = 65536;

		private const int WS_EX_TOOLWINDOW = 128;

		private const int WS_EX_NOACTIVATE = 134217728;

		private const int WS_EX_APPWINDOW = 262144;

		private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

		private const int DWMWA_CORNER = 33;

		private const int DWMWA_BORDER_COLOR = 34;

		private const int DWMWA_CAPTION_COLOR = 35;

		private const int DWMWA_TEXT_COLOR = 36;

		private const int DWMWA_CAPTION_BUTTON_BOUNDS = 5;

		private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

		private const int DWMWA_CLOAKED = 14;

		public const int MaxOverlays = 32;

		private static IntPtr hookSystem;

		private static IntPtr hookObject;

		private static WinEventProc proc;

		private static readonly Dictionary<IntPtr, CaptionOverlay> overlays = new Dictionary<IntPtr, CaptionOverlay>();

		private static readonly Dictionary<IntPtr, bool> styled = new Dictionary<IntPtr, bool>();

		private static readonly Dictionary<uint, string> exeCache = new Dictionary<uint, string>();

		private static readonly HashSet<string> excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		private static readonly uint self = (uint)Process.GetCurrentProcess().Id;

		private static bool enabled;

		private static bool installed;

		private static readonly string[] CustomChrome = new string[18]
		{
			"Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "ApplicationFrameWindow", "Windows.UI.Core.CoreWindow", "CabinetWClass", "Chrome_WidgetWin", "MozillaWindowClass", "WinUIDesktopWin32WindowClass",
			"Microsoft.UI.Content", "XLMAIN", "OpusApp", "ConsoleWindowClass", "CASCADIA_HOSTING_WINDOW_CLASS", "Qt6QWindowIcon", "SDL_app", "GLFW"
		};

		public static readonly Color Red = Color.FromArgb(255, 95, 87);

		public static readonly Color Yellow = Color.FromArgb(254, 188, 46);

		public static readonly Color Green = Color.FromArgb(40, 200, 64);

		private static string lastDiag = "";

		public static bool IsInstalled
		{
			get
			{
				return installed;
			}
		}

		public static int OverlayCount
		{
			get
			{
				return overlays.Count;
			}
		}

		[DllImport("user32.dll")]
		private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint tid, uint flags);

		[DllImport("user32.dll")]
		private static extern bool UnhookWinEvent(IntPtr hook);

		[DllImport("user32.dll")]
		private static extern bool IsWindow(IntPtr hwnd);

		[DllImport("user32.dll")]
		private static extern bool IsWindowVisible(IntPtr hwnd);

		[DllImport("user32.dll")]
		private static extern bool IsIconic(IntPtr hwnd);

		[DllImport("user32.dll")]
		private static extern bool IsZoomed(IntPtr hwnd);

		[DllImport("user32.dll")]
		private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);

		[DllImport("user32.dll")]
		private static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);

		[DllImport("user32.dll")]
		private static extern int GetWindowLong(IntPtr hwnd, int index);

		[DllImport("user32.dll")]
		private static extern bool GetWindowRect(IntPtr hwnd, out WRect rect);

		[DllImport("user32.dll")]
		private static extern IntPtr GetForegroundWindow();

		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int count);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int count);

		[DllImport("user32.dll")]
		private static extern bool EnumWindows(EnumProc proc, IntPtr param);

		[DllImport("user32.dll")]
		private static extern uint GetDpiForWindow(IntPtr hwnd);

		[DllImport("dwmapi.dll")]
		private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out WRect value, int size);

		[DllImport("dwmapi.dll")]
		private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attr, out int value, int size);

		[DllImport("dwmapi.dll")]
		private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

		[DllImport("kernel32.dll")]
		private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);

		[DllImport("kernel32.dll")]
		private static extern bool CloseHandle(IntPtr h);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
		private static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder name, ref int size);

		public static CaptionOverlay Find(IntPtr hwnd)
		{
			CaptionOverlay value;
			if (!overlays.TryGetValue(hwnd, out value))
			{
				return null;
			}
			return value;
		}

		public static void Install()
		{
			if (installed)
			{
				return;
			}
			ReadConfig();
			Diag("Install enabled=" + enabled);
			if (enabled)
			{
				installed = true;
				proc = OnEvent;
				hookSystem = SetWinEventHook(3u, 23u, IntPtr.Zero, proc, 0u, 0u, 2u);
				hookObject = SetWinEventHook(32768u, 32792u, IntPtr.Zero, proc, 0u, 0u, 2u);
				Diag("hooks " + hookSystem + " " + hookObject);
				EnumWindows(delegate(IntPtr h, IntPtr p)
				{
					Update(h);
					return true;
				}, IntPtr.Zero);
				Diag("initial overlays=" + overlays.Count);
			}
		}

		public static void Diag(string s)
		{
			try
			{
				if (!(s == lastDiag))
				{
					lastDiag = s;
					File.AppendAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Brand.Slug, "dock.log"), string.Concat(DateTime.Now, " TL: ", s, "\r\n"));
				}
			}
			catch
			{
			}
		}

		public static void Uninstall()
		{
			if (!installed)
			{
				return;
			}
			installed = false;
			if (hookSystem != IntPtr.Zero)
			{
				UnhookWinEvent(hookSystem);
			}
			if (hookObject != IntPtr.Zero)
			{
				UnhookWinEvent(hookObject);
			}
			hookSystem = (hookObject = IntPtr.Zero);
			foreach (CaptionOverlay item in overlays.Values.ToList())
			{
				try
				{
					item.Dispose();
				}
				catch
				{
				}
			}
			overlays.Clear();
			RestoreStyles();
		}

		public static void ThemeChanged()
		{
			if (installed)
			{
				styled.Clear();
				RefreshAll();
			}
		}

		private static void ReadConfig()
		{
			enabled = false;
			excluded.Clear();
			try
			{
				if (!File.Exists(AppPaths.Config))
				{
					return;
				}
				string[] array = File.ReadAllLines(AppPaths.Config);
				foreach (string text in array)
				{
					string text2 = text.Trim();
					if (text2.ToLowerInvariant().StartsWith("@windowtheme"))
					{
						string text3 = text2.Substring("@windowtheme".Length).Trim().TrimStart('=')
							.Trim();
						if (!text3.Equals("off", StringComparison.OrdinalIgnoreCase) && text3.ToLowerInvariant().StartsWith("exclude "))
						{
							excluded.Add(text3.Substring(8).Trim());
						}
					}
				}
			}
			catch
			{
			}
		}

		private static void OnEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
		{
			try
			{
				if (hwnd == IntPtr.Zero || (ev >= 32768 && (idObject != 0 || idChild != 0)))
				{
					return;
				}
				switch (ev)
				{
				case 3u:
					RefreshAll();
					break;
				case 32769u:
				case 32771u:
				case 32791u:
					Remove(hwnd);
					break;
				case 22u:
					Remove(hwnd);
					break;
				case 32779u:
				case 32780u:
					if (overlays.ContainsKey(hwnd))
					{
						Update(hwnd);
					}
					else if (ev == 32779 && GetAncestor(hwnd, 2u) == hwnd && IsWindowVisible(hwnd))
					{
						Update(hwnd);
					}
					break;
				default:
					if (GetAncestor(hwnd, 2u) == hwnd)
					{
						Update(hwnd);
					}
					break;
				}
			}
			catch (Exception ex)
			{
				VineDockLog.Write(ex);
			}
		}

		private static void RefreshAll()
		{
			IntPtr[] array = overlays.Keys.ToArray();
			IntPtr[] array2 = array;
			foreach (IntPtr hwnd in array2)
			{
				Update(hwnd);
			}
			IntPtr foregroundWindow = GetForegroundWindow();
			if (foregroundWindow != IntPtr.Zero && !overlays.ContainsKey(foregroundWindow))
			{
				Update(foregroundWindow);
			}
		}

		private static void Remove(IntPtr hwnd)
		{
			CaptionOverlay value;
			if (overlays.TryGetValue(hwnd, out value))
			{
				overlays.Remove(hwnd);
				try
				{
					value.Dispose();
				}
				catch
				{
				}
			}
		}

		public static void Update(IntPtr hwnd)
		{
			if (!installed)
			{
				return;
			}
			CaptionKind captionKind = Classify(hwnd);
			if (captionKind == CaptionKind.None)
			{
				Remove(hwnd);
				return;
			}
			Style(hwnd);
			if (captionKind != CaptionKind.Standard)
			{
				Remove(hwnd);
				return;
			}
			CaptionInfo info;
			if (!Measure(hwnd, out info))
			{
				Diag("measure failed " + ClassOf(hwnd));
				Remove(hwnd);
				return;
			}
			CaptionOverlay value;
			if (!overlays.TryGetValue(hwnd, out value))
			{
				if (overlays.Count >= 32)
				{
					return;
				}
				value = new CaptionOverlay(hwnd);
				overlays[hwnd] = value;
			}
			value.Apply(info);
		}

		private static string ClassOf(IntPtr hwnd)
		{
			StringBuilder stringBuilder = new StringBuilder(128);
			GetClassName(hwnd, stringBuilder, stringBuilder.Capacity);
			return stringBuilder.ToString();
		}

		private static string ExeOf(uint pid)
		{
			string value;
			if (exeCache.TryGetValue(pid, out value))
			{
				return value;
			}
			value = "";
			IntPtr intPtr = OpenProcess(4096u, false, pid);
			if (intPtr != IntPtr.Zero)
			{
				StringBuilder stringBuilder = new StringBuilder(520);
				int size = stringBuilder.Capacity;
				if (QueryFullProcessImageName(intPtr, 0, stringBuilder, ref size))
				{
					value = Path.GetFileName(stringBuilder.ToString());
				}
				CloseHandle(intPtr);
			}
			if (exeCache.Count > 512)
			{
				exeCache.Clear();
			}
			exeCache[pid] = value;
			return value;
		}

		private static CaptionKind Classify(IntPtr hwnd)
		{
			if (!IsWindow(hwnd) || !IsWindowVisible(hwnd) || IsIconic(hwnd))
			{
				return CaptionKind.None;
			}
			if (GetAncestor(hwnd, 2u) != hwnd || GetWindow(hwnd, 4u) != IntPtr.Zero)
			{
				return CaptionKind.None;
			}
			int windowLong = GetWindowLong(hwnd, -16);
			int windowLong2 = GetWindowLong(hwnd, -20);
			if ((windowLong & 0xC00000) != 12582912 || ((uint)windowLong & 0x40000000u) != 0)
			{
				return CaptionKind.None;
			}
			if (((uint)windowLong2 & 0x8000080u) != 0 && (windowLong2 & 0x40000) == 0)
			{
				return CaptionKind.None;
			}
			uint pid;
			GetWindowThreadProcessId(hwnd, out pid);
			if (pid == self)
			{
				return CaptionKind.None;
			}
			int value;
			if (DwmGetWindowAttribute(hwnd, 14, out value, 4) == 0 && value != 0)
			{
				return CaptionKind.None;
			}
			string text = ExeOf(pid);
			if (text.Length > 0 && excluded.Contains(text))
			{
				return CaptionKind.None;
			}
			WRect rect;
			if (!GetWindowRect(hwnd, out rect) || rect.Right - rect.Left < 140 || rect.Bottom - rect.Top < 60)
			{
				return CaptionKind.None;
			}
			string text2 = ClassOf(hwnd);
			string[] customChrome = CustomChrome;
			foreach (string value2 in customChrome)
			{
				if (text2.StartsWith(value2, StringComparison.Ordinal))
				{
					return CaptionKind.Styled;
				}
			}
			return CaptionKind.Standard;
		}

		private static bool Measure(IntPtr hwnd, out CaptionInfo info)
		{
			info = default(CaptionInfo);
			WRect rect;
			if (!GetWindowRect(hwnd, out rect))
			{
				return false;
			}
			WRect value;
			if (DwmGetWindowAttribute(hwnd, 9, out value, 16) != 0)
			{
				value = rect;
			}
			WRect value2;
			if (DwmGetWindowAttribute(hwnd, 5, out value2, 16) != 0 || value2.Bottom <= 0)
			{
				return false;
			}
			bool flag = IsZoomed(hwnd);
			int num = 96;
			try
			{
				num = (int)GetDpiForWindow(hwnd);
			}
			catch
			{
			}
			if (num < 48)
			{
				num = 96;
			}
			int num2 = ((!flag) ? 1 : 0);
			int num3 = rect.Top + value2.Bottom;
			int num4 = value.Left + num2;
			int num5 = value.Top + num2;
			int num6 = value.Right - value.Left - num2 * 2;
			int num7 = num3 - num5;
			if (num6 < 100 || num7 < 16 || num7 > 120)
			{
				return false;
			}
			int windowLong = GetWindowLong(hwnd, -16);
			StringBuilder stringBuilder = new StringBuilder(256);
			GetWindowText(hwnd, stringBuilder, stringBuilder.Capacity);
			info.X = num4;
			info.Y = num5;
			info.W = num6;
			info.H = num7;
			info.DeadFrom = Math.Max(60, rect.Left + value2.Left - num4);
			info.Dpi = num;
			info.Active = GetForegroundWindow() == hwnd;
			info.Maximized = flag;
			info.CanMin = (windowLong & 0x20000) != 0;
			info.CanMax = (windowLong & 0x10000) != 0;
			info.Dark = !Theme.Light;
			info.Square = flag;
			info.Title = stringBuilder.ToString();
			return true;
		}

		public static Color Surface(bool dark, bool active)
		{
			if (dark)
			{
				if (!active)
				{
					return Palette.SurfaceDark;
				}
				return Palette.SurfaceDarkRaised;
			}
			if (!active)
			{
				return Palette.SurfaceLight;
			}
			return Palette.SurfaceLightRaised;
		}

		public static Color TitleText(bool dark, bool active)
		{
			if (dark)
			{
				if (!active)
				{
					return Palette.TextSecondaryDark;
				}
				return Palette.TextPrimaryDark;
			}
			if (!active)
			{
				return Palette.TextSecondary;
			}
			return Palette.TextPrimary;
		}

		private static int Rgb(Color c)
		{
			return c.R | (c.G << 8) | (c.B << 16);
		}

		private static void Style(IntPtr hwnd)
		{
			bool flag = !Theme.Light;
			bool value;
			if (!styled.TryGetValue(hwnd, out value) || value != flag)
			{
				if (styled.Count > 2048)
				{
					styled.Clear();
				}
				styled[hwnd] = flag;
				int value2 = (flag ? 1 : 0);
				DwmSetWindowAttribute(hwnd, 20, ref value2, 4);
				value2 = 2;
				DwmSetWindowAttribute(hwnd, 33, ref value2, 4);
				value2 = Rgb(flag ? Color.FromArgb(74, 74, 78) : Color.FromArgb(210, 210, 214));
				DwmSetWindowAttribute(hwnd, 34, ref value2, 4);
				value2 = Rgb(Surface(flag, true));
				DwmSetWindowAttribute(hwnd, 35, ref value2, 4);
				value2 = Rgb(TitleText(flag, true));
				DwmSetWindowAttribute(hwnd, 36, ref value2, 4);
			}
		}

		private static void RestoreStyles()
		{
			foreach (IntPtr item in styled.Keys.ToList())
			{
				if (IsWindow(item))
				{
					int value = -1;
					DwmSetWindowAttribute(item, 34, ref value, 4);
					DwmSetWindowAttribute(item, 35, ref value, 4);
					DwmSetWindowAttribute(item, 36, ref value, 4);
					int value2 = 0;
					DwmSetWindowAttribute(item, 33, ref value2, 4);
				}
			}
			styled.Clear();
		}

		public static void Perform(IntPtr hwnd, int button)
		{
			// 1.0.0: the yellow titlebar button must use the same safe minimize path as the dock.
			// Posting SC_MINIMIZE directly lets Windows activate a fullscreen game behind the window.
			if (button == 1) { DockForm.MinimizeSafely(hwnd); return; }
			int num;
			switch (button)
			{
			default:
				num = (IsZoomed(hwnd) ? 61728 : 61488);
				break;
			case 0:
				num = 61536;
				break;
			}
			int num2 = num;
			PostMessage(hwnd, 274u, (IntPtr)num2, IntPtr.Zero);
		}

		[DllImport("user32.dll")]
		private static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr w, IntPtr l);
	}
}
