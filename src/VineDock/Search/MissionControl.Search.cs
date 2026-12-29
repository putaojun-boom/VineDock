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

        static readonly SemaphoreSlim fileWorkers=new SemaphoreSlim(2);
        private async Task SearchLatest(int seq,string q)
        {
            await System.Threading.Tasks.Task.Delay(115).ConfigureAwait(false);
            if(disposedFlag || seq!=Volatile.Read(ref fileSeq))return;
            await fileWorkers.WaitAsync().ConfigureAwait(false);
            try { BuildResults(seq,q); }
            catch(Exception ex){ Program.Log("File search: "+ex.GetType().Name); }
            finally { fileWorkers.Release(); }
        }
        private void RefreshSearch()
        {
            ReleaseSearchIcons(fileTiles);
			int seq = ++fileSeq;
			string q = search;
			if (q.Length > 0 && QuickSearch.Answer(q)==null)
			{
				var request=SearchLatest(seq,q);
                if(request.IsFaulted)Program.Log("Search failed");
			}
			ApplyFilter();
			scroll = new Spring(0.0);
			scrollGoal = 0.0;
			selected = ((tiles.Count <= 0) ? (-1) : 0);
			LayoutAll();
			dirty = true;
		}
        void BuildResults(int seq,string q)
        {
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
							Icon = bitmap == null ? null : PrepareTileIcon(DockForm.Tile(bitmap))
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
        }
    }
}
