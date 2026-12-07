using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace QijieFarm {
    internal sealed class UnitCandidate {
        internal Rectangle Box;
        internal double X,Y,Confidence;
        internal double DarkDensity,Similarity;
        internal int StableFrames;
        internal string Evidence;
        // Appearance proposes a unit; independent, stationary-window motion must confirm it.
        internal bool MotionConfirmed;
        internal double MotionScore,MotionObservedSeconds;
        internal int MotionTrackId;
        internal string MotionEvidence;
    }
    internal sealed class UnitDetector {
        private const int Grid=480;
        private readonly List<double[]> samples=new List<double[]>();
        private sealed class ReviewedUnitSample {internal double[] Features;internal double Aspect;}
        private readonly List<ReviewedUnitSample> reviewedUnits=new List<ReviewedUnitSample>();
        private readonly ReviewedWorldVision reviewed=new ReviewedWorldVision();
        internal int ReviewedBackgroundRejects{get;private set;}
        internal static string SampleDirectory {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models");}}
        internal UnitDetector() {
            if(!Directory.Exists(SampleDirectory))return;
            foreach(string path in Directory.GetFiles(SampleDirectory,"monster-*.png")) {
                if(samples.Count>=32 && Path.GetFileName(path)!="monster-scorpion-reviewed-0520.png")continue;
                try{using(var image=new Bitmap(path)){var p=new Pixels(image);var signature=Signature(p,new Rectangle(0,0,p.Width,p.Height));
                    if(Path.GetFileName(path)=="monster-scorpion-reviewed-0520.png")reviewedUnits.Add(new ReviewedUnitSample{Features=signature,Aspect=image.Width/(double)image.Height});
                    else samples.Add(signature);}}catch(ArgumentException){}catch(IOException){}
            }
        }
        private double ReviewedSimilarity(Pixels p,Rectangle component,out Rectangle matched) {
            double best=0;matched=component;
            // A silhouette's symmetric padding changes its aspect ratio and can
            // erase a long tail. Refit only this reviewed model's framing around
            // an already detected component; do not scan every screen pixel.
            foreach(var model in reviewedUnits)foreach(double scale in new[]{.90,1.0,1.025,1.15}) {
                int h=(int)Math.Round(component.Height*scale),w=(int)Math.Round(h*model.Aspect);
                if(w<24 || h<18 || w>180 || h>125)continue;
                foreach(double sy in new[]{-.09,-.045,0,.045,.09})foreach(double sx in new[]{-.08,-.04,0,.04,.08}) {
                    var box=new Rectangle((int)Math.Round(component.X+(component.Width-w)*.5+sx*w),
                        (int)Math.Round(component.Y+(component.Height-h)*.5+sy*h),w,h);
                    if(box.Left<0 || box.Right>p.Width || box.Top<p.Height*.18 || box.Bottom>p.Height*.75)continue;
                    var features=Signature(p,box);double direct=0,flipped=0;
                    for(int y=0;y<12;y++)for(int x=0;x<16;x++){direct+=features[y*16+x]*model.Features[y*16+x];flipped+=features[y*16+x]*model.Features[y*16+15-x];}
                    double score=Math.Max(direct,flipped);if(score>best){best=score;matched=box;}
                }
            }
            return best;
        }
        internal static void AddSample(Bitmap image,Rectangle region) {
            region=Rectangle.Intersect(new Rectangle(0,0,image.Width,image.Height),region);
            if(region.Width<12 || region.Height<12)throw new InvalidOperationException("请框选完整怪物模型，区域至少 12 × 12 像素。");
            Directory.CreateDirectory(SampleDirectory);
            using(var patch=image.Clone(region,image.PixelFormat))patch.Save(Path.Combine(SampleDirectory,"monster-"+Guid.NewGuid().ToString("N")+".png"),ImageFormat.Png);
        }
        private static double Luma(Color c){return c.R*.299+c.G*.587+c.B*.114;}
        private static double[] Signature(Pixels p,Rectangle box) {
            const int w=16,h=12;var data=new double[w*h];double mean=0;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){double value=Luma(p.At(box.X+(int)((x+.5)*box.Width/w),box.Y+(int)((y+.5)*box.Height/h)));data[y*w+x]=value;mean+=value;}
            mean/=data.Length;double norm=0;for(int i=0;i<data.Length;i++){data[i]-=mean;norm+=data[i]*data[i];}
            norm=Math.Sqrt(norm);if(norm>1)for(int i=0;i<data.Length;i++)data[i]/=norm;
            return data;
        }
        private double Similarity(Pixels p,Rectangle box) {
            if(samples.Count==0)return 0;double best=0;
            // The component is the silhouette; include a narrow background margin like the exemplar.
            int pad=Math.Max(2,box.Height/5);box.Inflate(pad,pad);box=Rectangle.Intersect(new Rectangle(0,0,p.Width,p.Height),box);
            double[] features=Signature(p,box);
            foreach(var sample in samples) {
                double direct=0,flipped=0;
                for(int y=0;y<12;y++)for(int x=0;x<16;x++){direct+=features[y*16+x]*sample[y*16+x];flipped+=features[y*16+x]*sample[y*16+15-x];}
                best=Math.Max(best,Math.Max(direct,flipped));
            }
            return best;
        }
        private static bool NameMark(Pixels p,Rectangle box) {
            int light=0,red=0,total=0;
            int top=Math.Max(0,box.Top-18),left=Math.Max(0,box.Left-12),right=Math.Min(p.Width,box.Right+12);
            for(int y=top;y<box.Top-2;y++)for(int x=left;x<right;x++){var c=p.At(x,y);total++;if(Vision.White(c))light++;if(Vision.Red(c) && c.R>140)red++;}
            return total>0 && (red>=12 || light>=25 && light<total*.35);
        }
        internal List<UnitCandidate> Find(Pixels p) {
            ReviewedBackgroundRejects=0;
            int height=(int)Math.Round(p.Height*Grid/(double)p.Width),stride=Grid+1;
            var gray=new double[Grid*height];var integral=new double[stride*(height+1)];
            for(int y=0;y<height;y++){double row=0;for(int x=0;x<Grid;x++){double value=Luma(p.At(x*p.Width/Grid,y*p.Height/height));gray[y*Grid+x]=value;row+=value;integral[(y+1)*stride+x+1]=integral[y*stride+x+1]+row;}}
            var mask=new bool[gray.Length];int left=(int)(Grid*.06),right=(int)(Grid*.96),top=(int)(height*.18),bottom=(int)(height*.82);
            for(int y=top;y<bottom;y++)for(int x=left;x<right;x++) {
                if(x>Grid*.77 && y<height*.49 || x>Grid*.435 && x<Grid*.565 && y>height*.58)continue;
                int x0=Math.Max(0,x-10),x1=Math.Min(Grid,x+11),y0=Math.Max(0,y-10),y1=Math.Min(height,y+11);
                double mean=(integral[y1*stride+x1]-integral[y0*stride+x1]-integral[y1*stride+x0]+integral[y0*stride+x0])/((x1-x0)*(y1-y0));
                double value=gray[y*Grid+x];mask[y*Grid+x]=value<112 && value<mean*.73 && mean-value>19;
            }
            var joined=new bool[mask.Length];
            for(int y=top+1;y<bottom-1;y++)for(int x=left+1;x<right-1;x++) {
                int cell=y*Grid+x;if(!mask[cell])continue;
                for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)joined[cell+dy*Grid+dx]=true;
            }
            var found=new List<UnitCandidate>();var queue=new Queue<int>();
            for(int y=top;y<bottom;y++)for(int x=left;x<right;x++) {
                int cell=y*Grid+x;if(!joined[cell])continue;joined[cell]=false;queue.Enqueue(cell);
                int minX=x,maxX=x,minY=y,maxY=y,count=0,dark=0;
                while(queue.Count>0){int i=queue.Dequeue(),px=i%Grid,py=i/Grid;count++;if(mask[i])dark++;minX=Math.Min(minX,px);maxX=Math.Max(maxX,px);minY=Math.Min(minY,py);maxY=Math.Max(maxY,py);
                    foreach(int n in new[]{i-1,i+1,i-Grid,i+Grid}){int nx=n%Grid,ny=n/Grid;if(nx<left || nx>=right || ny<top || ny>=bottom)continue;if(joined[n]){joined[n]=false;queue.Enqueue(n);}}
                }
                int w=maxX-minX+1,h=maxY-minY+1;double aspect=w/(double)h,density=count/(double)(w*h);
                double darkDensity=dark/(double)(w*h);
                if(w<5 || h<5 || w>57 || h>58 || dark<9 || aspect<.32 || aspect>3.5 || density<.22 || density>.94 || darkDensity<.19)continue;
                var box=new Rectangle(minX*p.Width/Grid,minY*p.Height/height,w*p.Width/Grid,h*p.Height/height);
                double similarity=Similarity(p,box);bool name=NameMark(p,box);
                Rectangle reviewedBox;double reviewedScore=ReviewedSimilarity(p,box,out reviewedBox);
                bool reviewedAppearance=reviewedScore>=.84;
                // Expanded side bands are reserved for a high-confidence reviewed
                // appearance, never weak generic dark blobs or a name-colour cue.
                if((box.Left<p.Width*.14 || box.Right>p.Width*.83) && !reviewedAppearance)continue;
                double confidence=.49+Math.Min(.10,darkDensity*.18)+(aspect>.6 && aspect<2.8?.04:0)+(name?.045:0);
                if(similarity>.38)confidence=Math.Max(confidence,.62+Math.Min(.30,(similarity-.38)*.75));
                if(similarity<=.38 && !reviewedAppearance && (box.Bottom>p.Height*.59 || darkDensity<.30))continue;
                if(reviewed.IsReviewedBackground(p,box)){ReviewedBackgroundRejects++;continue;}
                if(reviewedAppearance){box=reviewedBox;similarity=Math.Max(similarity,reviewedScore);confidence=Math.Max(confidence,.82+Math.Min(.10,(reviewedScore-.84)*.60));}
                found.Add(new UnitCandidate{Box=box,X=(box.X+box.Width*.5)/p.Width,Y=box.Bottom/(double)p.Height,Confidence=Math.Min(.99,confidence),DarkDensity=darkDensity,Similarity=similarity,Evidence=reviewedAppearance?"人工标注异形候选，待独立确认":similarity>.38?"外观样本":"模型轮廓"});
            }
            found.Sort(delegate(UnitCandidate a,UnitCandidate b){return Rank(b).CompareTo(Rank(a));});
            if(found.Count>12)found.RemoveRange(12,found.Count-12);return found;
        }
        private static double Rank(UnitCandidate candidate){return candidate.Confidence+candidate.Y*.12-Math.Abs(candidate.X-.5)*.10;}
    }
}
