using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal sealed class ReviewedWorldReading {
        internal readonly List<NamedWorldObject> Collectibles=new List<NamedWorldObject>();
        internal readonly List<Rectangle> TransparentRegions=new List<Rectangle>();
        internal double Milliseconds;
    }
    // Human review supplies class meaning, not an instruction to attack every similar color.
    // These results are appearance-only: independent enemy bars/names remain authoritative.
    internal sealed class ReviewedWorldVision {
        private sealed class Patch {
            internal string Name;internal int Width,Height;internal double[] Gray,Color;internal readonly List<Point> Anchors=new List<Point>();
            internal Patch(Bitmap bitmap,string name) {
                Name=name;Width=bitmap.Width;Height=bitmap.Height;Gray=new double[96];Color=new double[96];
                for(int y=0;y<12;y++)for(int x=0;x<8;x++) {
                    var c=bitmap.GetPixel(Math.Min(Width-1,(int)((x+.5)*Width/8)),Math.Min(Height-1,(int)((y+.5)*Height/12)));
                    Gray[y*8+x]=Luma(c);Color[y*8+x]=c.G-c.R;
                }
                for(int part=0;part<4;part++) {int best=-1;double strength=0;for(int i=part*24;i<(part+1)*24;i++)if(Color[i]>6 && Gray[i]+Color[i]*2>strength){best=i;strength=Gray[i]+Color[i]*2;}if(best>=0)Anchors.Add(new Point(best%8,best/8));}
            }
        }
        private readonly List<Patch> collectibles=new List<Patch>(),backgrounds=new List<Patch>();
        internal ReviewedWorldVision():this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models")){}
        internal ReviewedWorldVision(string directory) {
            Load(collectibles,directory,"collectible-teal-0518.png","青绿采集物");
            Load(collectibles,directory,"collectible-teal-close-0518.png","青绿采集物");
            Load(collectibles,directory,"collectible-umbrella-0518.png","伞状采集物");
            foreach(string name in new[]{"rocks","wood","stone","statue"})Load(backgrounds,directory,"background-"+name+"-0518.png",name);
        }
        private static void Load(List<Patch> list,string directory,string file,string name) {
            string path=Path.Combine(directory,file);if(!File.Exists(path))return;
            using(var image=new Bitmap(path))list.Add(new Patch(image,name));
        }
        private static double Luma(Color c){return c.R*.299+c.G*.587+c.B*.114;}
        private static bool Cyan(Color c){return c.G>=83 && c.B>=82 && c.G-c.R>=15 && c.B-c.R>=13 && Math.Abs(c.G-c.B)<72;}
        private static bool PaleCyan(Color c){return c.G>=126 && c.B>=130 && c.G-c.R>=6 && c.B-c.R>=10 && c.B-c.G<47;}
        private static double Similarity(Pixels p,Rectangle box,Patch model,bool requireColor) {
            double sumA=0,sumB=0,aa=0,bb=0,ab=0,colorError=0;
            for(int y=0;y<12;y++)for(int x=0;x<8;x++) {
                var c=p.At(box.X+(int)((x+.5)*box.Width/8),box.Y+(int)((y+.5)*box.Height/12));
                int i=y*8+x;double a=Luma(c),b=model.Gray[i];sumA+=a;sumB+=b;aa+=a*a;bb+=b*b;ab+=a*b;colorError+=Math.Abs((c.G-c.R)-model.Color[i]);
            }
            double varianceA=aa-sumA*sumA/96,varianceB=bb-sumB*sumB/96;
            if(varianceA<96*16 || varianceB<96*16)return 0;
            if(requireColor && colorError/96>18)return 0;
            return (ab-sumA*sumB/96)/Math.Sqrt(varianceA*varianceB);
        }
        private static bool AnchorsMatch(Pixels p,Rectangle box,Patch model) {
            foreach(var anchor in model.Anchors) {var c=p.At(box.X+(int)((anchor.X+.5)*box.Width/8),box.Y+(int)((anchor.Y+.5)*box.Height/12));int i=anchor.Y*8+anchor.X;if(Math.Abs((c.G-c.R)-model.Color[i])>28 || Math.Abs(Luma(c)-model.Gray[i])>58)return false;}
            return true;
        }
        internal bool IsReviewedBackground(Pixels p,Rectangle candidate) {
            // Match only clean interior patches. Old yellow/blue diagnostic boxes and labels
            // are excluded from every reference; generic grey/wood/stone colors do not suffice.
            foreach(var model in backgrounds)foreach(double scale in new[]{.8,1.0,1.2,1.5,1.8}) {
                int w=(int)Math.Round(model.Width*scale),h=(int)Math.Round(model.Height*scale);
                if(w<8 || h<8 || w>candidate.Width+10 || h>candidate.Height+10)continue;
                int step=Math.Max(1,Math.Min(w,h)/6);
                for(int y=candidate.Top-3;y<=candidate.Bottom-h+3;y+=step)for(int x=candidate.Left-3;x<=candidate.Right-w+3;x+=step)
                    if(Similarity(p,new Rectangle(x,y,w,h),model,true)>.963)return true;
            }
            return false;
        }
        internal ReviewedWorldReading Read(Pixels p) {
            var watch=Stopwatch.StartNew();var reading=new ReviewedWorldReading();
            ReadCollectibles(p,reading.Collectibles);
            ReadTransparent(p,reading.TransparentRegions);
            reading.Milliseconds=watch.Elapsed.TotalMilliseconds;return reading;
        }
        private void ReadCollectibles(Pixels p,List<NamedWorldObject> found) {
            int w=p.Width,h=p.Height;var mask=new bool[w*h];
            int left=(int)(w*.12),right=(int)(w*.82),top=(int)(h*.17),bottom=(int)(h*.80);
            for(int y=top;y<bottom;y++)for(int x=left;x<right;x++) {
                var c=p.At(x,y);if(Cyan(c)||PaleCyan(c))mask[y*w+x]=true;
            }
            var queue=new Queue<int>();var seeds=new List<Rectangle>();
            for(int y=top;y<bottom;y++)for(int x=left;x<right;x++) {
                int cell=y*w+x;if(!mask[cell])continue;mask[cell]=false;queue.Enqueue(cell);
                int minX=x,maxX=x,minY=y,maxY=y,count=0;
                while(queue.Count>0) {int i=queue.Dequeue(),px=i%w,py=i/w;count++;minX=Math.Min(minX,px);maxX=Math.Max(maxX,px);minY=Math.Min(minY,py);maxY=Math.Max(maxY,py);
                    foreach(int n in new[]{i-1,i+1,i-w,i+w}){int nx=n%w,ny=n/w;if(nx<left||nx>=right||ny<top||ny>=bottom)continue;if(mask[n]){mask[n]=false;queue.Enqueue(n);}}
                }
                int cw=maxX-minX+1,ch=maxY-minY+1;if(count<5 || cw<3 || ch<2 || cw>80 || ch>80)continue;
                seeds.Add(new Rectangle(minX,minY,cw,ch));
            }
            // Most color components are particles. Search only a bounded number of compact
            // seeds, then require the complete body/outline appearance across scales.
            seeds.Sort((a,b)=>(b.Width*b.Height).CompareTo(a.Width*a.Height));
            int processed=0;
            foreach(var seed in seeds) {
                if(processed++>=48)break;
                foreach(var model in collectibles)foreach(double scale in new[]{.65,.8,1.0,1.2,1.5,1.8,2.2,2.7,3.2}) {
                    int bw=(int)Math.Round(model.Width*scale),bh=(int)Math.Round(model.Height*scale);
                    if(seed.Width>bw*1.25 || seed.Height>bh*1.15 || seed.Width<bw*.15)continue;
                    int step=Math.Max(1,bw/12);double best=0;Rectangle bestBox=Rectangle.Empty;
                    for(int yy=seed.Top-bh;yy<=seed.Top+seed.Height;yy+=step)for(int xx=seed.Left-bw;xx<=seed.Right;xx+=step) {
                        var box=new Rectangle(xx,yy,bw,bh);if(box.Left<left||box.Right>right||box.Top<top||box.Bottom>bottom)continue;
                        if(Rectangle.Intersect(box,seed).Width*Rectangle.Intersect(box,seed).Height<seed.Width*seed.Height*.65)continue;
                        if(!AnchorsMatch(p,box,model))continue;
                        double score=Similarity(p,box,model,true);if(score>best){best=score;bestBox=box;}
                    }
                    if(best<.835)continue;
                    bool overlaps=false;foreach(var old in found)if(Rectangle.Intersect(old.LabelBox,bestBox).Width>0 && Rectangle.Intersect(old.LabelBox,bestBox).Height>0){overlaps=true;if(best>old.Confidence){old.Confidence=best;old.LabelBox=bestBox;old.X=(bestBox.Left+bestBox.Width*.5)/w;old.Y=bestBox.Bottom/(double)h;}break;}
                    if(!overlaps)found.Add(new NamedWorldObject{Kind="Collectible",Name=model.Name,LabelBox=bestBox,X=(bestBox.Left+bestBox.Width*.5)/w,Y=bestBox.Bottom/(double)h,Confidence=best});
                }
            }
        }
        private static bool BlueMesh(Color c){return c.B>=66 && c.G-c.R>=8 && c.B-c.R>=27 && c.B-c.G>=11 && c.R<155 && c.B-c.R<115;}
        private static void ReadTransparent(Pixels p,List<Rectangle> regions) {
            // The reviewed summon has a large, connected, finely stippled blue mesh. Use
            // mesh density and local micro-contrast, not one fixed creature outline.
            const int step=3;int w=p.Width/step,h=p.Height/step;var mask=new bool[w*h];
            for(int y=(int)(h*.27);y<(int)(h*.84);y++)for(int x=(int)(w*.12);x<(int)(w*.86);x++)if(BlueMesh(p.At(x*step,y*step)))mask[y*w+x]=true;
            var queue=new Queue<int>();
            for(int cell=0;cell<mask.Length;cell++) {
                if(!mask[cell])continue;mask[cell]=false;queue.Enqueue(cell);int minX=cell%w,maxX=minX,minY=cell/w,maxY=minY,count=0,speckle=0,fine=0,rough=0;double red=0,green=0,blue=0;
                while(queue.Count>0){int i=queue.Dequeue(),x=i%w,y=i/w;count++;minX=Math.Min(minX,x);maxX=Math.Max(maxX,x);minY=Math.Min(minY,y);maxY=Math.Max(maxY,y);
                    var color=p.At(x*step,y*step);red+=color.R;green+=color.G;blue+=color.B;
                    int highFrequency=Math.Abs(color.B-p.At(x*step+1,y*step).B)+Math.Abs(color.B-p.At(x*step,y*step+1).B);if(highFrequency>=12)fine++;if(highFrequency>=30)rough++;
                    double v=Luma(color);int contrast=0;
                    foreach(Point delta in new[]{new Point(1,0),new Point(-1,0),new Point(0,1),new Point(0,-1)})if(Math.Abs(v-Luma(p.At(x*step+delta.X,y*step+delta.Y)))>=5)contrast++;
                    if(contrast>=2)speckle++;
                    foreach(int n in new[]{i-1,i+1,i-w,i+w})if(n>=0&&n<mask.Length&&Math.Abs(n%w-x)<=1&&mask[n]){mask[n]=false;queue.Enqueue(n);}
                }
                int bw=(maxX-minX+1)*step,bh=(maxY-minY+1)*step;
                if(bw<88 || bh<57 || count<430 || count/(double)((maxX-minX+1)*(maxY-minY+1))<.34 || speckle/(double)count<.085)continue;
                // Blue snow/grass is broad but its green channel rises with blue and its
                // texture is coarser. Require the darker, strongly blue micro-mesh rendering;
                // color alone or the outline of one summon never authorizes rejection.
                if(red/count>=95 || blue-green<(green-red)*1.85 || fine/(double)count<.68 || rough/(double)count<.28)continue;
                regions.Add(new Rectangle(Math.Max(0,minX*step-6),Math.Max(0,minY*step-6),bw+12,bh+12));
            }
        }
    }
}
