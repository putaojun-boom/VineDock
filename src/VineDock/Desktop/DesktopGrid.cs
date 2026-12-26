using System;
using System.Collections.Generic;
using System.Drawing;

namespace VineDock
{
    // All calculations use Explorer cells. Pixel coordinates are applied only at the end.
    internal static class DesktopGrid
    {
        static int Divide(int n,int d) { return (n+d-1)/d; }
        static int Mod(int n,int d) { return ((n%d)+d)%d; }

        static int Phase(Point[] prior,bool horizontal,int origin,int pitch,int fallback)
        {
            // Estimate the icon inset, never the pitch, from already aligned items.
            var histogram=new Dictionary<int,int>();
            foreach(Point p in prior){
                int offset=Mod((horizontal?p.X:p.Y)-origin,pitch);
                int n;
                histogram.TryGetValue(offset,out n);
                histogram[offset]=n+1;
                if(n+1>=3 && (n+1)*3>=prior.Length*2 && offset<pitch/2)
                    return offset;
            }
            return fallback;
        }

        internal static Point[] Layout(string mode,Point[] prior,int[] groups,Rectangle work,
            int left,int right,int dx,int dy)
        {
            int count=prior.Length;
            if(count==0)return new Point[0];
            if(dx<1 || dy<1 || work.Width<dx || work.Height<dy)return null;
            int insetX=Phase(prior,true,work.Left,dx,Math.Max(1,dx*2/9));
            int insetY=Phase(prior,false,work.Top,dy,Math.Max(1,dy/40));
            int first=Divide(Math.Max(0,left-work.Left),dx);
            int width=(Math.Min(right,work.Right)-work.Left)/dx-first;
            int height=work.Height/dy;
            if(width<=0 || height<=0 || (long)width*height<count)return null;
            // For an even number of cells, use the middle column closest to
            // the centre of the actual free space, including partial edge cells.
            int freeLeft=Math.Max(work.Left,left), freeRight=Math.Min(work.Right,right);
            int midpoint=2*(work.Left+first*dx)+width*dx;
            bool leanRight=freeLeft+freeRight>midpoint;
            var slots=Cells(mode,count,width,height,groups,leanRight);
            for(int i=0;i<count;i++){
                Point p=slots[i];
                slots[i]=new Point(work.Left+(p.X+first)*dx+insetX, work.Top+p.Y*dy+insetY);
            }
            return slots;
        }

        static Point[] Cells(string mode,int count,int width,int height,int[] groups,bool leanRight)
        {
            var slots=new Point[count];
            if(mode=="classic"){
                for(int i=0;i<count;i++)slots[i]=new Point(width-1-i/height,i%height);
                return slots;
            }
            if(mode=="center" && CenterBlocks(slots,width,height,leanRight))return slots;

            // An odd number of icons needs a real centre cell. Only sacrifice a
            // column when everything fits. On a full screen every cell matters.
            bool byType=mode=="type";
            bool reverse=mode=="recent";
            bool needAxis=byType || (count%2!=0);
            int span=width;
            if(needAxis && width%2==0 && (long)(width-1)*height>=count)span--;
            int x=(reverse || (mode!="name" && leanRight)) ? width-span : 0;
            if(byType && Blocks(slots,x,span,height,groups))return slots;

            int columns=span;
            if(mode=="center" || byType){
                int preferred=(int)Math.Ceiling(Math.Sqrt(count*1.5));
                columns=Math.Min(span,Math.Max(Divide(count,height),preferred));
                if(columns%2!=span%2 && columns<span)columns++;
            }else if(mode!="name" && !reverse)throw new ArgumentException("Custom uses saved coordinates");
            int rows=Divide(count,columns);
            int first=(mode=="center" || byType)?(height-rows)/2:0;
            for(int i=0;i<count;i+=columns){
                int row=i/columns;
                int y=reverse?height-1-row:first+row;
                int n=Math.Min(count-i,columns);
                if(rows==1 && (mode=="name" || reverse)){
                    for(int j=0;j<n;j++)slots[j]=new Point(reverse?width-1-j:j,y);
                }else{
                    Row(slots,i,n,x,span,y,reverse,0);
                }
            }
            return slots;
        }

        // Center arrange: every 16 icons form one 4x4 group. Groups are separated by one empty
        // icon cell both horizontally and vertically, and the whole group grid is centred in the
        // available cells. A partial last group still keeps its 4x4 footprint so groups stay aligned.
        static bool CenterBlocks(Point[] slots,int width,int height,bool leanRight)
        {
            const int blockCols=4, blockRows=4, gap=1, stride=5, capacity=16;
            int count=slots.Length;
            int groups=Divide(count,capacity);
            int maxCols=width>=blockCols?(width+gap)/stride:0;
            int maxRows=height>=blockRows?(height+gap)/stride:0;
            if(maxCols<1 || maxRows<1)return false;
            int bestCols=0, bestRows=0, bestScore=int.MaxValue;
            for(int cols=1;cols<=maxCols;cols++){
                int rows=Divide(groups,cols);
                if(rows>maxRows)continue;
                // Landscape desktops prefer a grid at least as wide as it is tall; otherwise stay near square.
                int score=Math.Abs(cols-rows)*100+(cols*rows-groups)*2+(cols<rows?1:0);
                if(score<bestScore){bestScore=score;bestCols=cols;bestRows=rows;}
            }
            if(bestCols==0)return false;
            int totalW=bestCols*blockCols+(bestCols-1)*gap;
            int totalH=bestRows*blockRows+(bestRows-1)*gap;
            if(totalW>width || totalH>height)return false;
            int marginX=width-totalW;
            int left=leanRight?Divide(marginX,2):marginX/2;
            int top=(height-totalH)/2;
            for(int i=0;i<count;i++){
                int group=i/capacity;
                int local=i%capacity;
                int groupCol=group%bestCols;
                int groupRow=group/bestCols;
                int localCol=local%blockCols;
                int localRow=local/blockCols;
                slots[i]=new Point(left+groupCol*stride+localCol,top+groupRow*stride+localRow);
            }
            return true;
        }

        // Mirror pairs at the same distance from a shared axis. For an odd row,
        // put the unpaired item on the axis. Keep the input sort order intact.
        static void Row(Point[] slots,int offset,int n,int x,int span,int y,bool reverse,int gutter)
        {
            int axis=x+span/2;
            for(int j=0;j<n;j++){
                int k=reverse?n-1-j:j;
                int column;
                if(span%2==0){
                    column=x+(span-n+(reverse?1:0))/2+k;
                }else{
                    int delta=k-n/2;
                    if(n%2==0 && delta>=0)delta++;
                    column=axis+delta+Math.Sign(delta)*gutter;
                }
                slots[offset+j]=new Point(column,y);
            }
        }

        static bool Blocks(Point[] slots,int x,int span,int height,int[] groups)
        {
            var sizes=new List<int>();
            for(int i=0;i<slots.Length;i++){
                if(i==0 || groups[i]!=groups[i-1])sizes.Add(1);
                else sizes[sizes.Count-1]++;
            }
            int largest=0;
            foreach(int size in sizes)largest=Math.Max(largest,size);
            int ideal=Math.Max(2,(int)Math.Ceiling(Math.Sqrt(largest*1.8)));
            if(ideal%2!=0)ideal++;
            // Bands are separated by a blank row. First widen the bands, then
            // remove gaps on crowded displays. Never fragment a category early.
            for(int gap=1;gap>=0;gap--){
                for(int cols=Math.Min(span,ideal);cols<=span;cols++){
                    int used=gap*(sizes.Count-1);
                    foreach(int n in sizes)used+=Divide(n,cols);
                    if(used>height)continue;
                    int offset=0,y=(height-used)/2;
                    int gutter=span%2==1 && span>=cols+3 && sizes.Count>1?1:0;
                    foreach(int size in sizes){
                        for(int i=0;i<size;i+=cols){
                            int n=Math.Min(size-i,cols);
                            Row(slots,offset,n,x,span,y++,false,gutter);
                            offset+=n;
                        }
                        y+=gap;
                    }
                    return true;
                }
            }
            return false;
        }
    }
}
