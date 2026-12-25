using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace VineDock
{
	internal static class MirrorApp
	{
		[DllImport("user32.dll")]
		private static extern bool SetProcessDPIAware();

		[DllImport("user32.dll")]
		private static extern bool DisableProcessWindowsGhosting();

		[STAThread]
		private static void Main(string[] args)
		{
			try
			{
				Run(args);
			}
			catch (Exception ex)
			{
				Program.Log(ex);
			}
		}

		private static void Run(string[] args)
		{
			bool createdNew;
			using (new Mutex(true, Brand.Slug + "MirrorApp", out createdNew))
			{
				if (!createdNew)
				{
					try
					{
						IntPtr intPtr = FindWindow(null, Brand.Name + " 镜像");
						if (intPtr != IntPtr.Zero)
						{
							ShowWindow(intPtr, 9);
							SetForegroundWindow(intPtr);
						}
						return;
					}
					catch
					{
						return;
					}
				}
				try
				{
					SetProcessDPIAware();
				}
				catch
				{
				}
				try
				{
					DisableProcessWindowsGhosting();
				}
				catch
				{
				}
				Application.EnableVisualStyles();
				Application.SetCompatibleTextRenderingDefault(false);
				Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
				Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
				{
					Program.Log(e.Exception);
				};
				try
				{
					Theme.Refresh();
				}
				catch
				{
				}
				try
				{
					Motion.Refresh();
				}
				catch
				{
				}
				try
				{
					Typography.Configure(AppPaths.Config);
				}
				catch
				{
				}
				Program.Log("MIRROR-APP start pid=" + Process.GetCurrentProcess().Id);
				AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
				{
					Program.Log("MIRROR-APP unhandled " + e.ExceptionObject);
				};
				try
				{
					Mirror.Start();
				}
				catch (Exception ex)
				{
					Program.Log(ex);
				}
				MirrorForm.Open();
				Form form = Application.OpenForms.Cast<Form>().FirstOrDefault((Form f) => f is MirrorForm);
				if (form != null)
				{
					form.Text = Brand.Name + " 镜像";
					form.ShowInTaskbar = true;
					form.TopMost = true;
					form.FormClosed += delegate
					{
						try
						{
							Mirror.Stop();
						}
						catch
						{
						}
						Application.ExitThread();
					};
					form.Activate();
					form.BringToFront();
				}
				Application.Run();
			}
		}

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern IntPtr FindWindow(string cls, string title);

		[DllImport("user32.dll")]
		private static extern bool ShowWindow(IntPtr h, int cmd);

		[DllImport("user32.dll")]
		private static extern bool SetForegroundWindow(IntPtr h);
	}
}
