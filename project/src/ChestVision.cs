using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Diagnostics;

namespace QijieFarm {
    // Known chest body shapes complement name recognition at distances where
    // the game does not render a label. Gold is only a proposal, never proof.
    internal sealed class ChestVision {
        private sealed class Model {
            internal ScreenTemplate Shape;
            internal Point Anchor;
            internal List<Point> Metal=new List<Point>();
            internal double ScaleDistance;
        }
        private readonly List<Model> bodies=new List<Model>();
        private readonly List<ScreenTemplate> opening=new List<ScreenTemplate>();
        private sealed class Probe {internal int ModelIndex,X,Y;}
        private sealed class Detection {internal int ModelIndex;internal NamedWorldObject Object;}
        private readonly List<Probe> preferred=new List<Probe>();
        private long nextWork;
        private int previousWidth,previousHeight;
        internal bool SearchDeferred {get;private set;}
        internal double SearchMilliseconds {get;private set;}
        internal const double SearchBudgetMilliseconds=70;
        internal ChestVision():this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models")){}
        internal ChestVision(string directory) {
            foreach(string name in new[]{"chest-roof-body.png","chest-flat-body.png","chest-far-body.png","chest-roof-back-body-0517.png","chest-roof-side-body-0517.png","chest-flat-side-body-0517.png"}) {
                string path=Path.Combine(directory,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path)) {
                    // Dense pixel widths avoid the scale gaps that otherwise
                    // make a ribbed roof disappear as the player approaches.
                    var sizes=new SortedSet<int>();
                    for(int width=26;width<=Math.Min(180,(int)(source.Width*1.56));width+=2)sizes.Add(width);
                    sizes.Add((int)Math.Round(source.Width*.5));
                    foreach(int width in sizes) {
                        int height=(int)Math.Round(source.Height*width/(double)source.Width);
                        using(var small=new Bitmap(width,height)) {
                            using(var g=Graphics.FromImage(small))g.DrawImage(source,0,0,width,height);
                            var model=new Model{Shape=new ScreenTemplate(small),ScaleDistance=Math.Abs(Math.Log(width/(source.Width*.5)))};double best=-1;
                            for(int y=2;y<height-2;y++)for(int x=2;x<width-2;x++) {
                                Color c=small.GetPixel(x,y);if(!Metal(c.R,c.G,c.B))continue;
                                // An interior metal patch is more stable than the
                                // farthest particle or the background of the crop.
                                if(x<width*.20 || x>width*.80 || y<height*.25 || y>height*.90)continue;
                                double value=(c.R-c.B)*(1-Math.Abs(x-width*.5)/width);
                                if(value>best){best=value;model.Anchor=new Point(x,y);}
                            }
                            if(best<0)continue;
                            for(int band=0;band<4;band++) {
                                Point chosen=Point.Empty;double score=-1;
                                for(int y=2;y<height-2;y+=2)for(int x=Math.Max(2,width*band/4);x<Math.Min(width-2,width*(band+1)/4);x++) {
                                    Color c=small.GetPixel(x,y);if(Metal(c.R,c.G,c.B) && c.R-c.B>score){score=c.R-c.B;chosen=new Point(x,y);}
                                }
                                if(score>=0)model.Metal.Add(chosen);
                            }
                            if(model.Metal.Count>=3)bodies.Add(model);
                        }
                    }
                }
            }
            // Try each real camera angle near its observed size before spending
            // multiple slices on all sizes of only the first roof. The cursor
            // still covers every angle/size; this only improves discovery order.
            bodies.Sort((a,b)=>a.ScaleDistance.CompareTo(b.ScaleDistance));
            foreach(string name in new[]{"interaction-open-source.png","interaction-open2-source.png"}) {
                string path=Path.Combine(directory,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path))for(int width=(int)(source.Width*.36);width<=(int)(source.Width*.82);width++) {
                    int height=Math.Max(7,(int)Math.Round(source.Height*width/(double)source.Width));
                    using(var small=new Bitmap(width,height)){using(var g=Graphics.FromImage(small))g.DrawImage(source,0,0,width,height);opening.Add(new ScreenTemplate(small));}
                }
            }
        }
        private static bool Metal(int r,int g,int b){return r>=65 && g>=43 && r-g>=3 && g-b>=5 && r>=b*1.14;}
        private static bool InWorld(int x,int y,int w,int h,Pixels p) {
            if(x<p.Width*.06 || x+w>p.Width*.91 || y<p.Height*.17 || y+h>p.Height*.83)return false;
            if(x<p.Width*.18 && y<p.Height*.35 || x+w>p.Width*.80 && y<p.Height*.56)return false;
            return true;
        }
        private static bool Nearby(bool[] mask,int x,int y,int stride,int height) {
            for(int yy=Math.Max(0,y-1);yy<=Math.Min(height-1,y+1);yy++)for(int xx=Math.Max(0,x-1);xx<=Math.Min(stride-1,x+1);xx++)if(mask[yy*stride+xx])return true;
            return false;
        }
        internal List<NamedWorldObject> Read(Pixels p) {return Read(p,false);}
        internal List<NamedWorldObject> Read(Pixels p,bool bounded) {
            var timer=Stopwatch.StartNew();SearchDeferred=false;
            var result=new List<NamedWorldObject>();var detected=new List<Detection>();
            if(bodies.Count==0){SearchMilliseconds=timer.Elapsed.TotalMilliseconds;return result;}
            var puzzleRegions=GoldPuzzleVision.Read(p);
            if(previousWidth!=p.Width || previousHeight!=p.Height) {nextWork=0;preferred.Clear();previousWidth=p.Width;previousHeight=p.Height;}
            var mask=new bool[p.Width*p.Height];var seeds=new List<Point>();
            for(int y=(int)(p.Height*.17);y<p.Height*.83;y++)for(int x=(int)(p.Width*.06);x<p.Width*.91;x++) {
                int at=(y*p.Width+x)*4;mask[y*p.Width+x]=Metal(p.Data[at+2],p.Data[at+1],p.Data[at]);
            }
            // The box enclosed by a puzzle pavilion is not an available chest.
            // Remove its proposal pixels as well as final detections: repeated
            // golden columns otherwise consume the whole search slice.
            foreach(var region in puzzleRegions)for(int y=region.Top;y<region.Bottom;y++)for(int x=region.Left;x<region.Right;x++)mask[y*p.Width+x]=false;
            for(int y=(int)(p.Height*.17)+2;y<p.Height*.82;y+=2)for(int x=(int)(p.Width*.06)+2;x<p.Width*.90;x+=2) {
                if(mask[y*p.Width+x] && (mask[y*p.Width+x-1] || mask[y*p.Width+x+1]))seeds.Add(new Point(x,y));
            }
            // A screen-filling gold effect is not a useful chest observation.
            // Bound work rather than starving combat input with template search.
            if(seeds.Count==0 || seeds.Count>6000) {preferred.Clear();SearchMilliseconds=timer.Elapsed.TotalMilliseconds;return result;}
            if(bounded) {
                // Previous positions are only search hypotheses. Every proposed match
                // must pass the CURRENT frame's metal mask and all three shape scores.
                // Revalidate these first so a discovered chest can obtain two consecutive
                // observations even when the dense search spans several frames.
                foreach(var probe in preferred) {
                    if(timer.Elapsed.TotalMilliseconds>=SearchBudgetMilliseconds)break;
                    var model=bodies[probe.ModelIndex];int[] offsets={0,-2,2,-4,4};
                    foreach(int dy in offsets)foreach(int dx in offsets) {
                        if(timer.Elapsed.TotalMilliseconds>=SearchBudgetMilliseconds)break;
                        int x=probe.X+dx,y=probe.Y+dy;double score=ScoreCurrent(p,mask,model,x,y);
                        if(score>=.72)AddDetection(detected,probe.ModelIndex,model,x,y,score,p);
                    }
                }
            }
            long total=(long)bodies.Count*seeds.Count*9,work=bounded?nextWork%total:0,visited=0;
            while(visited<total) {
                if(bounded && (visited&15)==0 && timer.Elapsed.TotalMilliseconds>=SearchBudgetMilliseconds) {SearchDeferred=true;break;}
                int modelIndex=(int)(work/(seeds.Count*9L)),seedIndex=(int)(work/9%seeds.Count),offset=(int)(work%9);
                var model=bodies[modelIndex];var seed=seeds[seedIndex];
                int x=seed.X-model.Anchor.X+offset%3-1,y=seed.Y-model.Anchor.Y+offset/3-1;
                work++;if(work==total)work=0;visited++;
                double score=ScoreCurrent(p,mask,model,x,y);
                if(score>=.72)AddDetection(detected,modelIndex,model,x,y,score,p);
            }
            detected.RemoveAll(item=>GoldPuzzleVision.Overlaps(item.Object.LabelBox,puzzleRegions));
            if(bounded) {
                // The cursor contains no image pixels and no accepted detection. Seed
                // indices are interpreted against the newly captured frame on every call.
                nextWork=work;preferred.Clear();
                detected.Sort((a,b)=>b.Object.Confidence.CompareTo(a.Object.Confidence));
                foreach(var item in detected) {
                    if(preferred.Count==4)break;
                    preferred.Add(new Probe{ModelIndex=item.ModelIndex,X=item.Object.LabelBox.X,Y=item.Object.LabelBox.Y});
                }
            }
            foreach(var item in detected)result.Add(item.Object);
            SearchMilliseconds=timer.Elapsed.TotalMilliseconds;
            return result;
        }
        private static double ScoreCurrent(Pixels p,bool[] mask,Model model,int x,int y) {
            int w=model.Shape.Width,h=model.Shape.Height;if(!InWorld(x,y,w,h,p))return 0;
            int metal=0,remaining=model.Metal.Count;
            foreach(var point in model.Metal) {
                if(Nearby(mask,x+point.X,y+point.Y,p.Width,p.Height))metal++;
                remaining--;if(metal+remaining<3)return 0;
            }
            // Both roof/body dark structure and the placement of metallic edges must
            // correlate. Wood, floating gold particles and old coordinates are insufficient.
            double score=model.Shape.Score(p,x,y,Math.Max(3,Math.Min(w,h)/6));if(score<.60)return 0;
            score=model.Shape.Score(p,x,y,2);if(score<.64)return 0;
            return model.Shape.Score(p,x,y,1);
        }
        private static void AddDetection(List<Detection> result,int modelIndex,Model model,int x,int y,double score,Pixels p) {
            int w=model.Shape.Width,h=model.Shape.Height;
            var existing=result.Find(item=>Math.Abs(item.Object.LabelBox.Left+item.Object.LabelBox.Width*.5-(x+w*.5))<Math.Max(w,item.Object.LabelBox.Width)*.5 && Math.Abs(item.Object.LabelBox.Top+item.Object.LabelBox.Height*.5-(y+h*.5))<Math.Max(h,item.Object.LabelBox.Height)*.5);
            if(existing!=null && existing.Object.Confidence>=score)return;
            if(existing!=null)result.Remove(existing);
            result.Add(new Detection{ModelIndex=modelIndex,Object=new NamedWorldObject{Kind="Chest",Name="宝箱（外观）",LabelBox=new Rectangle(x,y,w,h),X=(x+w*.5)/p.Width,Y=(y+h*.65)/p.Height,Confidence=score}});
        }
        internal void ClassifyPrompt(Pixels p,InteractionObservation cue) {
            if(!cue.Visible || cue.Kind=="Capture" || cue.Kind=="Trade" || cue.Kind=="Offering" || cue.Kind=="Opening" || opening.Count==0)return;
            int keyX=(int)Math.Round(cue.X*p.Width),keyY=(int)Math.Round(cue.Y*p.Height);double best=0;
            foreach(var word in opening)for(int y=Math.Max(0,keyY-word.Height);y<=Math.Min(p.Height-word.Height,keyY+3);y++)
                for(int x=Math.Max(0,keyX+12);x<=Math.Min(p.Width-word.Width,keyX+70);x++) {
                    double score=word.Score(p,x,y,2);if(score>.84)best=Math.Max(best,word.Score(p,x,y,1));
                }
            // The same 开启 action belongs to both chests and soul cauldrons.
            // Object identity is resolved separately; the label alone is not a chest.
            if(best>=.86){cue.Kind="Opening";cue.Evidence+=";opening-word";}
        }
    }
}
