using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VineDock
{
	internal sealed class CaptionOverlay : Form
	{
		private const uint SWP_NOSIZE = 1u;

		private const uint SWP_NOMOVE = 2u;

		private const uint SWP_NOACTIVATE = 16u;

		private const uint SWP_SHOWWINDOW = 64u;

		private static readonly IntPtr HWND_TOP = IntPtr.Zero;

		private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

		public readonly IntPtr Target;

		private CaptionInfo info;

		private bool have;

		private Surface surface;

		private int pressed = -1;

		private bool groupHover;

		private float symbol;

		private VsyncDriver driver;

		private bool shown;

		protected override CreateParams CreateParams
		{
			get
			{
				CreateParams createParams = base.CreateParams;
				createParams.ExStyle |= 134742144;
				return createParams;
			}
		}

		protected override bool ShowWithoutActivation
		{
			get
			{
				return true;
			}
		}

		private new float Scale
		{
			get
			{
				return (float)info.Dpi / 96f;
			}
		}

		public CaptionInfo Info
		{
			get
			{
				return info;
			}
		}

		[DllImport("user32.dll")]
		private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

		[DllImport("user32.dll")]
		private static extern bool ShowWindow(IntPtr hwnd, int cmd);

		[DllImport("user32.dll")]
		private static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);

		[DllImport("user32.dll")]
		private static extern int GetWindowLong(IntPtr hwnd, int index);

		public CaptionOverlay(IntPtr target)
		{
			Target = target;
			base.FormBorderStyle = FormBorderStyle.None;
			base.ShowInTaskbar = false;
			base.StartPosition = FormStartPosition.Manual;
			SetStyle(ControlStyles.Selectable, false);
			driver = new VsyncDriver(this, Step);
			IntPtr handle = base.Handle;
		}

		protected override void WndProc(ref Message m)
		{
			if (m.Msg == 132)
			{
				int num = (short)((long)m.LParam & 0xFFFF);
				int num2 = (short)(((long)m.LParam >> 16) & 0xFFFF);
				int num3 = num - info.X;
				int num4 = num2 - info.Y;
				if (HitButton(num3, num4) >= 0 || InLightsBox(num3, num4) || (num3 >= info.DeadFrom && num3 < info.W && num4 >= 0 && num4 < info.H))
				{
					m.Result = (IntPtr)1;
				}
				else
				{
					m.Result = (IntPtr)(-1);
				}
			}
			else if (m.Msg == 33)
			{
				m.Result = (IntPtr)3;
			}
			else
			{
				base.WndProc(ref m);
			}
		}

		private bool InLightsBox(int lx, int ly)
		{
			float scale = Scale;
			float num = 12f * scale;
			float num2 = 8f * scale;
			float num3 = 13f * scale - 2f * scale;
			float num4 = 13f * scale + 3f * num + 2f * num2 + 2f * scale;
			if ((float)lx >= num3 && (float)lx <= num4)
			{
				return Math.Abs((float)ly - (float)info.H / 2f) <= num;
			}
			return false;
		}

		private Rectangle Circle(int i)
		{
			float scale = Scale;
			float num = 12f * scale;
			float num2 = 8f * scale;
			float num3 = 13f * scale + (float)i * (num + num2);
			float num4 = ((float)info.H - num) / 2f;
			return new Rectangle((int)Math.Round(num3), (int)Math.Round(num4), (int)Math.Round(num), (int)Math.Round(num));
		}

		private int HitButton(int lx, int ly)
		{
			for (int i = 0; i < 3; i++)
			{
				Rectangle rectangle = Circle(i);
				rectangle.Inflate((int)Math.Round(3f * Scale), (int)Math.Round(3f * Scale));
				if (rectangle.Contains(lx, ly))
				{
					return i;
				}
			}
			return -1;
		}

		private bool BtnEnabled(int i)
		{
			switch (i)
			{
			default:
				return info.CanMax;
			case 1:
				return info.CanMin;
			case 0:
				return true;
			}
		}

		public void Apply(CaptionInfo next)
		{
			bool flag = have && info.X == next.X && info.Y == next.Y && info.W == next.W && info.H == next.H;
			bool flag2 = have && info.SameAs(next);
			info = next;
			have = true;
			if (!flag2 || !shown)
			{
				if (surface == null || surface.Width != info.W || surface.Height != info.H)
				{
					if (surface != null)
					{
						surface.Dispose();
					}
					surface = new Surface(info.W, info.H);
				}
				Render();
			}
			if (!shown || !flag || !flag2)
			{
				Place();
			}
		}

		private void Place()
		{
			IntPtr intPtr = ((((uint)GetWindowLong(Target, -20) & 8u) != 0) ? HWND_TOPMOST : GetWindow(Target, 3u));
			if (intPtr == IntPtr.Zero)
			{
				intPtr = HWND_TOP;
			}
			if (intPtr == base.Handle)
			{
				intPtr = HWND_TOP;
			}
			SetWindowPos(base.Handle, intPtr, 0, 0, 0, 0, 83u);
			shown = true;
		}

		private void Render()
		{
			if (surface == null)
			{
				return;
			}
			bool dark = info.Dark;
			using (Graphics graphics = surface.Begin())
			{
				graphics.SmoothingMode = SmoothingMode.AntiAlias;
				graphics.PixelOffsetMode = PixelOffsetMode.Half;
				Typography.Prepare(graphics);
				float scale = Scale;
				Color color = WindowTheme.Surface(dark, info.Active);
				float num = (info.Square ? 0f : (8f * scale));
				using (GraphicsPath graphicsPath = new GraphicsPath())
				{
					RectangleF rect = new RectangleF(0f, 0f, info.W, info.H);
					if (num <= 0f)
					{
						graphicsPath.AddRectangle(rect);
					}
					else
					{
						graphicsPath.AddArc(0f, 0f, 2f * num, 2f * num, 180f, 90f);
						graphicsPath.AddArc((float)info.W - 2f * num, 0f, 2f * num, 2f * num, 270f, 90f);
						graphicsPath.AddLine(info.W, num, info.W, info.H);
						graphicsPath.AddLine(info.W, info.H, 0, info.H);
					}
					graphicsPath.CloseFigure();
					using (SolidBrush brush = new SolidBrush(color))
					{
						graphics.FillPath(brush, graphicsPath);
					}
				}
				using (Pen pen = new Pen(Color.FromArgb(dark ? 70 : 48, dark ? 0 : 0, 0, 0), 1f))
				{
					graphics.DrawLine(pen, 0f, (float)info.H - 0.5f, info.W, (float)info.H - 0.5f);
				}
				float num2 = (float)Circle(2).Right + 14f * scale;
				float num3 = (float)info.DeadFrom - 8f * scale;
				if (!string.IsNullOrEmpty(info.Title) && num3 - num2 > 40f)
				{
					Font f = Typography.Text(9.5f * scale, Weight.Semibold);
					using (SolidBrush b = new SolidBrush(WindowTheme.TitleText(dark, info.Active)))
					{
						using (StringFormat sf = Typography.Format(StringAlignment.Center))
						{
							float num4 = Math.Min((float)info.W / 2f - num2, num3 - (float)info.W / 2f);
							if (num4 < 20f)
							{
								num4 = 20f;
							}
							Gfx.DrawString(graphics, info.Title, f, b, new RectangleF((float)info.W / 2f - num4, 0f, num4 * 2f, info.H), sf);
						}
					}
				}
				for (int i = 0; i < 3; i++)
				{
					DrawLight(graphics, i);
				}
			}
			surface.Present(base.Handle, info.X, info.Y);
		}

		private void DrawLight(Graphics g, int i)
		{
			Rectangle rect = Circle(i);
			bool flag = info.Active || groupHover;
			bool flag2 = BtnEnabled(i);
			Color color;
			switch (i)
			{
			default:
				color = WindowTheme.Green;
				break;
			case 1:
				color = WindowTheme.Yellow;
				break;
			case 0:
				color = WindowTheme.Red;
				break;
			}
			Color color2 = color;
			Color color3;
			Color baseColor;
			if (!flag2 || !flag)
			{
				color3 = (info.Dark ? Color.FromArgb(87, 87, 91) : Color.FromArgb(207, 207, 211));
				baseColor = (info.Dark ? Color.FromArgb(106, 106, 110) : Color.FromArgb(185, 185, 189));
			}
			else
			{
				color3 = color2;
				baseColor = Color.FromArgb(70, 0, 0, 0);
				if (pressed == i)
				{
					color3 = Mix(color2, Color.Black, 0.22f);
				}
			}
			using (SolidBrush brush = new SolidBrush(color3))
			{
				g.FillEllipse(brush, rect);
			}
			using (Pen pen = new Pen(Color.FromArgb((!flag2 || !flag) ? 255 : 90, baseColor), Math.Max(1f, Scale * 0.75f)))
			{
				RectangleF rect2 = new RectangleF((float)rect.X + 0.4f, (float)rect.Y + 0.4f, (float)rect.Width - 0.8f, (float)rect.Height - 0.8f);
				g.DrawEllipse(pen, rect2);
			}
			if (!(symbol > 0.02f) || !flag2 || !flag)
			{
				return;
			}
			int alpha = (int)Math.Round(symbol * 190f);
			Pen pen2 = new Pen(Color.FromArgb(alpha, 40, 14, 12), Math.Max(1.2f, Scale * 1.15f));
			pen2.StartCap = LineCap.Round;
			pen2.EndCap = LineCap.Round;
			pen2.LineJoin = LineJoin.Round;
			using (Pen pen3 = pen2)
			{
				float num = (float)rect.X + (float)rect.Width / 2f;
				float num2 = (float)rect.Y + (float)rect.Height / 2f;
				float num3 = (float)rect.Width * 0.19f;
				switch (i)
				{
				case 0:
					g.DrawLine(pen3, num - num3, num2 - num3, num + num3, num2 + num3);
					g.DrawLine(pen3, num - num3, num2 + num3, num + num3, num2 - num3);
					return;
				case 1:
					g.DrawLine(pen3, num - num3 * 1.25f, num2, num + num3 * 1.25f, num2);
					return;
				}
				if (info.Maximized)
				{
					g.DrawLine(pen3, num - num3 * 1.1f, num2 + num3 * 1.1f, num - num3 * 1.1f + num3 * 1.2f, num2 + num3 * 1.1f - num3 * 1.2f);
					g.DrawLine(pen3, num + num3 * 1.1f, num2 - num3 * 1.1f, num + num3 * 1.1f - num3 * 1.2f, num2 - num3 * 1.1f + num3 * 1.2f);
					FillArrow(g, pen3.Color, num - num3 * 0.1f, num2 + num3 * 0.1f, -1, num3);
					FillArrow(g, pen3.Color, num + num3 * 0.1f, num2 - num3 * 0.1f, 1, num3);
				}
				else
				{
					FillArrow(g, pen3.Color, num + num3 * 1.35f, num2 - num3 * 1.35f, 1, num3);
					FillArrow(g, pen3.Color, num - num3 * 1.35f, num2 + num3 * 1.35f, -1, num3);
					g.DrawLine(pen3, num - num3 * 0.8f, num2 + num3 * 0.8f, num + num3 * 0.8f, num2 - num3 * 0.8f);
				}
			}
		}

		private static void FillArrow(Graphics g, Color color, float x, float y, int dir, float u)
		{
			float num = u * 1.15f;
			PointF[] points = ((dir > 0) ? new PointF[3]
			{
				new PointF(x + num * 0.3f, y - num * 0.3f),
				new PointF(x - num * 0.9f, y - num * 0.3f),
				new PointF(x + num * 0.3f, y + num * 0.9f)
			} : new PointF[3]
			{
				new PointF(x - num * 0.3f, y + num * 0.3f),
				new PointF(x + num * 0.9f, y + num * 0.3f),
				new PointF(x - num * 0.3f, y - num * 0.9f)
			});
			using (SolidBrush brush = new SolidBrush(color))
			{
				g.FillPolygon(brush, points);
			}
		}

		private static Color Mix(Color a, Color b, float t)
		{
			return Color.FromArgb((int)((float)(int)a.R + (float)(b.R - a.R) * t), (int)((float)(int)a.G + (float)(b.G - a.G) * t), (int)((float)(int)a.B + (float)(b.B - a.B) * t));
		}

		public void SetHoverForTest(bool hover)
		{
			groupHover = hover;
			symbol = (hover ? 1f : 0f);
			Render();
		}

		public Rectangle CircleForTest(int i)
		{
			return Circle(i);
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			base.OnMouseMove(e);
			bool flag = InLightsBox(e.X, e.Y);
			if (flag != groupHover)
			{
				groupHover = flag;
				driver.Wake();
				Render();
			}
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			base.OnMouseLeave(e);
			if (groupHover || pressed >= 0)
			{
				groupHover = false;
				pressed = -1;
				driver.Wake();
				Render();
			}
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			base.OnMouseDown(e);
			if (e.Button == MouseButtons.Left)
			{
				int num = HitButton(e.X, e.Y);
				if (num >= 0 && BtnEnabled(num))
				{
					pressed = num;
					Render();
				}
			}
		}

		protected override void OnMouseUp(MouseEventArgs e)
		{
			base.OnMouseUp(e);
			int num = pressed;
			pressed = -1;
			if (e.Button == MouseButtons.Left && num >= 0 && HitButton(e.X, e.Y) == num)
			{
				WindowTheme.Perform(Target, num);
			}
			Render();
		}

		private void Step()
		{
			float num = (groupHover ? 1f : 0f);
			float val = (float)Math.Min(1.0, driver.Dt / 0.08);
			symbol += (num - symbol) * Math.Max(val, 0.2f);
			if (Math.Abs(num - symbol) < 0.02f)
			{
				symbol = num;
				driver.Sleep();
			}
			Render();
		}

		protected override void Dispose(bool disposing)
		{
			if (disposing)
			{
				if (driver != null)
				{
					try
					{
						driver.Dispose();
					}
					catch
					{
					}
					driver = null;
				}
				if (surface != null)
				{
					surface.Dispose();
					surface = null;
				}
			}
			base.Dispose(disposing);
		}
	}
}
