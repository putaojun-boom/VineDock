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
    }
}
