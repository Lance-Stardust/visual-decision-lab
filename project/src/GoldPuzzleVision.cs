using System;
using System.Collections.Generic;
using System.Drawing;

namespace QijieFarm {
    // Recognize the pavilion's connected gold roof and several long hanging
    // columns, not gold colour alone. Coordinates use the normalized frame.
    internal static class GoldPuzzleVision {
        private static bool Gold(Color c) {return c.R>=105 && c.G>=70 && c.R>c.G*1.04 && c.R<c.G*1.8 && c.G>c.B*1.18;}
        internal static List<Rectangle> Read(Pixels p) {
            const int step=3;
            int w=(p.Width+step-1)/step,h=(p.Height+step-1)/step;
            var gold=new bool[p.Width*p.Height];var coarse=new bool[w*h];
            int top=(int)(p.Height*.16),bottom=(int)(p.Height*.82),left=(int)(p.Width*.055),right=(int)(p.Width*.92);
            for(int y=top;y<bottom;y++)for(int x=left;x<right;x++)if(Gold(p.At(x,y))){gold[y*p.Width+x]=true;coarse[(y/step)*w+x/step]=true;}
            // Join antialiasing holes within a few pixels, then verify original
            // pixels below so particles cannot turn into architectural columns.
            var joined=(bool[])coarse.Clone();
            for(int y=1;y<h-1;y++)for(int x=1;x<w-1;x++)if(coarse[y*w+x])
                for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)joined[(y+dy)*w+x+dx]=true;
            var result=new List<Rectangle>();var queue=new Queue<int>();
            for(int i=0;i<joined.Length;i++)if(joined[i]) {
                joined[i]=false;queue.Enqueue(i);int minX=i%w,maxX=minX,minY=i/w,maxY=minY;
                while(queue.Count>0) {
                    int cell=queue.Dequeue(),x=cell%w,y=cell/w;
                    minX=Math.Min(minX,x);maxX=Math.Max(maxX,x);minY=Math.Min(minY,y);maxY=Math.Max(maxY,y);
                    foreach(int n in new[]{cell-1,cell+1,cell-w,cell+w}) {
                        if(n<0 || n>=joined.Length || Math.Abs(n%w-x)>1 || !joined[n])continue;
                        joined[n]=false;queue.Enqueue(n);
                    }
                }
                var box=Rectangle.Intersect(new Rectangle(0,0,p.Width,p.Height),Rectangle.FromLTRB(minX*step,minY*step,(maxX+1)*step,(maxY+1)*step));
                if(box.Width<42 || box.Height<52 || box.Height<box.Width*.62 || box.Width>p.Width*.62)continue;
                int columns=0,first=-1,last=-1,lastColumn=-100;
                int required=Math.Max(24,(int)(box.Height*.46));
                for(int x=box.Left+3;x<box.Right-3;x++) {
                    int run=0,best=0,gap=0,hits=0,bestHits=0;
                    for(int y=box.Top+box.Height/4;y<box.Bottom;y++) {
                        bool found=false;
                        for(int dx=-1;dx<=1;dx++)if(gold[y*p.Width+x+dx]){found=true;break;}
                        if(found){run++;hits++;gap=0;}
                        else if(++gap<=3)run++;
                        else {run=hits=0;}
                        if(run>best){best=run;bestHits=hits;}
                    }
                    if(best>=required && bestHits>=best*.60 && x-lastColumn>=Math.Max(6,box.Width/13)) {
                        columns++;lastColumn=x;if(first<0)first=x;last=x;
                    }
                }
                if(columns<3 || last-first<Math.Max(24,box.Width*.16))continue;
                // A roof must connect across the upper/middle region; a few
                // isolated tall loot beams do not provide this wide gold band.
                int roof=0;
                for(int y=box.Top+box.Height/6;y<box.Top+box.Height*3/5;y++) {
                    int count=0;
                    for(int x=box.Left;x<box.Right;x++)if(gold[y*p.Width+x])count++;
                    roof=Math.Max(roof,count);
                }
                if(roof<box.Width*.27)continue;
                // Hanging columns leave gaps between them. A filled yellow
                // ground attack can otherwise supply arbitrarily many vertical
                // runs, and bright gold/white interrupt lettering can resemble
                // a tiny column array. Neither is a transparent pavilion.
                int lowerGold=0,paleInk=0,area=box.Width*box.Height;
                for(int y=box.Top;y<box.Bottom;y++)for(int x=box.Left;x<box.Right;x++) {
                    if(y>box.Top+box.Height/2 && gold[y*p.Width+x])lowerGold++;
                    var color=p.At(x,y);
                    if(color.R>220 && color.G>215 && color.B>140 && color.B<color.G*.95)paleInk++;
                }
                if(lowerGold*2.0/area>.38 || paleInk/(double)area>.08)continue;
                box.Inflate(4,5);result.Add(Rectangle.Intersect(new Rectangle(0,0,p.Width,p.Height),box));
            }
            return result;
        }
        internal static bool Overlaps(Rectangle box,List<Rectangle> regions) {
            foreach(var region in regions) {
                var overlap=Rectangle.Intersect(box,region);
                if(region.Contains(box.Left+box.Width/2,box.Top+box.Height/2) || overlap.Width*overlap.Height>=box.Width*box.Height*.35)return true;
            }
            return false;
        }
    }
}
