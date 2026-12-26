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
    internal sealed partial class MissionControl
    {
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
    }
}
