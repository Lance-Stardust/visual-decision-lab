using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal sealed class NamedEnemy {
        internal double X,Y,Confidence;
        internal Rectangle Box;
        internal string Kind,Evidence;
        internal int StableFrames=1;
    }

    // Recognizes the literal two-character monster prefixes. Motion and health bars
    // are deliberately absent from this classifier: standing monsters still have names.
    internal sealed class MonsterNameVision {
        private sealed class GlyphPoint {internal int X,Y;internal bool Foreground;internal double Value;}
        private sealed class NameModel {
            internal string Kind;internal int Width,Height;internal bool Reviewed0520;
            internal double Sum,Square;
            internal float[] Signature;
            internal readonly List<GlyphPoint> Points=new List<GlyphPoint>(),Anchors=new List<GlyphPoint>(),DarkAnchors=new List<GlyphPoint>();
            internal NameModel(Bitmap image,string kind) {
                Kind=kind;Width=image.Width;Height=image.Height;
                var gray=new double[Width*Height];var strokes=new bool[gray.Length];
                for(int y=0;y<Height;y++)for(int x=0;x<Width;x++)gray[y*Width+x]=Luma(image.GetPixel(x,y));
                for(int y=1;y<Height-1;y++)for(int x=1;x<Width-1;x++) {
                    Color c=image.GetPixel(x,y);double minimum=255;
                    for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)minimum=Math.Min(minimum,gray[(y+dy)*Width+x+dx]);
                    strokes[y*Width+x]=TextColor(c.R,c.G,c.B) && gray[y*Width+x]-minimum>=17;
                }
                for(int y=1;y<Height-1;y++)for(int x=1;x<Width-1;x++) {
                    int index=y*Width+x;double brightest=0;
                    for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)if(strokes[(y+dy)*Width+x+dx])brightest=Math.Max(brightest,gray[(y+dy)*Width+x+dx]);
                    bool outline=brightest-gray[index]>=25 && gray[index]<125;
                    if(!strokes[index] && !outline)continue;
                    var point=new GlyphPoint{X=x,Y=y,Foreground=strokes[index],Value=gray[index]};Points.Add(point);Sum+=point.Value;Square+=point.Value*point.Value;
                }
                for(int bin=0;bin<4;bin++) {
                    GlyphPoint anchor=null,dark=null;
                    foreach(var point in Points)if(point.Foreground && point.X*4/Width==bin && (anchor==null || point.Value>anchor.Value))anchor=point;
                    foreach(var point in Points)if(!point.Foreground && point.X*4/Width==bin && (dark==null || point.Value<dark.Value))dark=point;
                    if(anchor!=null)Anchors.Add(anchor);
                    if(dark!=null)DarkAnchors.Add(dark);
                }
                Signature=NameSignature(strokes,Width,0,0,Width,Height);
            }
        }
        // Normalize each character's own ink bounds, rather than scaling the whole
        // screenshot crop. This removes the padding, size and subpixel phase that
        // made a six-pixel character fail fixed light/dark anchors after capture.
        private static float[] NameSignature(bool[] text,int stride,int x,int y,int width,int height) {
            var result=new float[128];
            for(int half=0;half<2;half++) {
                int left=x+width*half/2,right=x+width*(half+1)/2,minX=right,maxX=left,minY=y+height,maxY=y,count=0;
                for(int yy=y;yy<y+height;yy++)for(int xx=left;xx<right;xx++)if(text[yy*stride+xx]){minX=Math.Min(minX,xx);maxX=Math.Max(maxX,xx);minY=Math.Min(minY,yy);maxY=Math.Max(maxY,yy);count++;}
                if(count<4 || maxX-minX<2 || maxY-minY<3)return null;
                for(int gy=0;gy<8;gy++)for(int gx=0;gx<8;gx++) {
                    double px=minX+(gx+.5)*(maxX-minX+1)/8.0-.5,py=minY+(gy+.5)*(maxY-minY+1)/8.0-.5;
                    int ix=(int)Math.Floor(px),iy=(int)Math.Floor(py);double fx=px-ix,fy=py-iy,value=0;
                    for(int dy=0;dy<=1;dy++)for(int dx=0;dx<=1;dx++){int xx=ix+dx,yy=iy+dy;if(xx>=minX && xx<=maxX && yy>=minY && yy<=maxY && text[yy*stride+xx])value+=(dx==0?1-fx:fx)*(dy==0?1-fy:fy);}
                    result[half*64+gy*8+gx]=(float)value;
                }
            }
            return result;
        }
        private static double SignatureMatch(float[] a,float[] b) {
            if(a==null || b==null)return 0;double minimum=1;
            for(int half=0;half<2;half++) {
                double sumA=0,sumB=0,dot=0,aa=0,bb=0;for(int k=half*64;k<(half+1)*64;k++){sumA+=a[k];sumB+=b[k];dot+=a[k]*b[k];aa+=a[k]*a[k];bb+=b[k]*b[k];}
                double denominator=(aa-sumA*sumA/64)*(bb-sumB*sumB/64);
                // Both characters must resemble the literal prefix; a good first
                // character cannot hide an unrelated second character/player name.
                double score=denominator>0?(dot-sumA*sumB/64)/Math.Sqrt(denominator):0;minimum=Math.Min(minimum,score);
            }
            return minimum;
        }
        private readonly List<NameModel> models=new List<NameModel>();
        private readonly List<NameModel> realmModels=new List<NameModel>();
        private readonly List<NameModel> neutralRealmModels=new List<NameModel>();
        internal MonsterNameVision():this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models")){}
        internal MonsterNameVision(string directory) {
            for(int i=1;i<=3;i++)Load(directory,"enemy-name-xiaoyao-"+i+".png","小妖");
            Load(directory,"enemy-name-toumu-1.png","头目");
            Load(directory,"enemy-name-xiaoyao-side-1.png","小妖");
            Load(directory,"enemy-name-xiaoyao-side-2.png","小妖");
            Load(directory,"enemy-name-toumu-side-1.png","头目");
            Load(directory,"enemy-name-toumu-gold-1.png","头目");
            Load(directory,"enemy-name-xiaoyao-gray-0519.png","小妖");
            if(Directory.Exists(directory))foreach(string path in Directory.GetFiles(directory,"enemy-name-*-0520.png"))Load(directory,Path.GetFileName(path),Path.GetFileName(path).Contains("toumu")?"头目":"小妖");
            if(Directory.Exists(directory))foreach(string path in Directory.GetFiles(directory,"enemy-realm-gray-*.png"))LoadNeutralRealm(path);
        }
        private void LoadNeutralRealm(string path) {
            using(var source=new Bitmap(path)) {
                var sizes=new HashSet<string>();
                foreach(double scale in path.Contains("0520")?new[]{.80,.90,1.0,1.10,1.20}:new[]{.80,.85,.90,.95,1.0,1.05,1.10,1.15,1.20}) {
                    int width=(int)Math.Round(source.Width*scale),height=(int)Math.Round(source.Height*scale);
                    if(!sizes.Add(width+"x"+height))continue;
                    using(var resized=new Bitmap(width,height)) {
                        using(var graphics=Graphics.FromImage(resized))graphics.DrawImage(source,0,0,width,height);
                        var model=new NameModel(resized,"灰白境界"){Reviewed0520=path.Contains("0520")};
                        if(model.Points.Count>=36 && model.Anchors.Count==4 && model.DarkAnchors.Count==4)neutralRealmModels.Add(model);
                    }
                }
            }
        }
        private void ReadNeutralRealmLabels(Pixels p,WorldTextPixels shared,List<Rectangle> realms) {
            // Gray labels need the complete calibrated realm lettering, including
            // both brackets. Gray scenery is not an independent enemy cue. Only
            // after this row is recognized may the separate name glyphs confirm it.
            foreach(var model in neutralRealmModels)foreach(var stroke in shared.RealmPairStarts) {
                var origin=model.Anchors[0];int x=stroke.X-origin.X,y=stroke.Y-origin.Y;
                if(x<0 || y<0 || x+model.Width>p.Width || y+model.Height>p.Height)continue;
                int index=y*p.Width+x;int missing=0;
                for(int k=0;k<4;k++) {
                    var light=model.Anchors[k];var dark=model.DarkAnchors[k];int a=index+light.Y*p.Width+light.X,d=index+dark.Y*p.Width+dark.X;
                    if(!shared.MonsterText[a] || shared.Gray[a]-shared.Gray[d]<12)missing++;
                }
                if(missing>1)continue;
                if(!WorldNameRegion.AllowsRealmPair(x,y,model.Width,model.Height,p.Width,p.Height))continue;
                var candidate=new Rectangle(x+1,y+1,model.Width-2,model.Height-2);
                if(!NeutralRealmBrackets(shared.MonsterText,p.Width,candidate))continue;
                bool coverage;double score=Match(model,shared.Gray,shared.MonsterText,p.Width,x,y,out coverage);
                if(!coverage || score<.80)continue;
                if(!realms.Exists(r=>Math.Abs(r.X-candidate.X)<8 && Math.Abs(r.Y-candidate.Y)<4))realms.Add(candidate);
            }
        }
        private static bool NeutralRealmBrackets(bool[] ink,int stride,Rectangle box) {
            double previous=0;
            for(int side=0;side<2;side++) {
                int minY=box.Height,maxY=-1,count=0,sumY=0;
                for(int y=box.Top;y<box.Bottom;y++)for(int x=side==0?box.Left:box.Right-3;x<(side==0?box.Left+3:box.Right);x++)if(ink[y*stride+x]) {
                    int row=y-box.Top;minY=Math.Min(minY,row);maxY=Math.Max(maxY,row);count++;sumY+=row;
                }
                if(count<3 || maxY-minY<1 || maxY-minY+1>box.Height*.75)return false;
                double center=sumY/(double)count;
                if(center<box.Height*.20 || center>box.Height*.80 || side==1 && Math.Abs(center-previous)>box.Height*.30)return false;
                previous=center;
            }
            return true;
        }
        private void Load(string directory,string file,string kind) {
            string path=Path.Combine(directory,file);if(!File.Exists(path))return;
            // The live capture is reduced to 960px; distant names can be only six
            // pixels tall. These models are searched only beneath a realm label.
            using(var source=new Bitmap(path)) {
                var sizes=new HashSet<string>();
                foreach(double scale in new[]{.60,.65,.70,.75,.80,.90,1.0,1.10}) {
                    int width=(int)Math.Round(source.Width*scale),height=(int)Math.Round(source.Height*scale);
                    if(!sizes.Add(width+"x"+height))continue;
                    using(var resized=new Bitmap(width,height)) {
                        using(var g=Graphics.FromImage(resized))g.DrawImage(source,0,0,width,height);
                        var model=new NameModel(resized,kind){Reviewed0520=file.Contains("0520")};if(model.Points.Count>=20 && model.Signature!=null)realmModels.Add(model);
                    }
                }
            }
            using(var source=new Bitmap(path))foreach(double scale in new[]{.80,.90,1.0,1.10})using(var resized=new Bitmap((int)Math.Round(source.Width*scale),(int)Math.Round(source.Height*scale))) {
                using(var g=Graphics.FromImage(resized))g.DrawImage(source,0,0,resized.Width,resized.Height);
                var model=new NameModel(resized,kind){Reviewed0520=file.Contains("0520")};if(model.Points.Count>=24 && model.Anchors.Count==4 && model.DarkAnchors.Count==4)models.Add(model);
            }
        }
        private static double Luma(Color c){return c.R*.299+c.G*.587+c.B*.114;}
        private static bool TextColor(int r,int g,int b) {
            return r>=85 && g>=75 && r>=b-14 && g>=b-12 && (Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b))<85 || r>g && g>b*1.12 && g>r*.56);
        }
        private static double Match(NameModel model,float[] gray,bool[] text,int stride,int x,int y,out bool strictCoverage) {
            strictCoverage=false;
            double sum=0,square=0,dot=0,foreground=0,outline=0;int fg=0,bg=0,hit0=0,hit1=0,total0=0,total1=0;
            foreach(var point in model.Points) {
                int index=(y+point.Y)*stride+x+point.X;double value=gray[index];sum+=value;square+=value*value;dot+=value*point.Value;
                if(point.Foreground){foreground+=value;fg++;if(point.X<model.Width*.5){total0++;if(text[index])hit0++;}else{total1++;if(text[index])hit1++;}}
                else{outline+=value;bg++;}
            }
            if(fg==0 || bg==0 || foreground/fg-outline/bg<22 || total0<4 || total1<4 || hit0<total0*.55 || hit1<total1*.55)return 0;
            strictCoverage=hit0>=total0*.68 && hit1>=total1*.68;
            int count=model.Points.Count;double variance=(square-sum*sum/count)*(model.Square-model.Sum*model.Sum/count);
            return variance>1?(dot-sum*model.Sum/count)/Math.Sqrt(variance):0;
        }
        private static bool IsRealmRed(int r,int g,int b) {
            // Distance/fog composites the realm lettering with blue-gray scenery.
            // Keep a red chroma difference, then require both realm brackets and
            // two independent name glyphs; absolute red saturation alone misses it.
            return r>=80 && (r>=g*1.65 && r>=b*1.35 && r-g>=30 || r-g>=26 && r-b>=14 && r>=g*1.30);
        }
        private static List<Rectangle> RealmLabels(Pixels p) {
            var result=new List<Rectangle>();var ink=new byte[p.Width*p.Height];var visited=new bool[ink.Length];
            Rectangle region=WorldNameRegion.SamplingBounds(p.Width,p.Height);
            for(int y=region.Top;y<region.Bottom;y++)for(int x=region.Left;x<region.Right;x++) {
                int q=(y*p.Width+x)*4,r=p.Data[q+2],g=p.Data[q+1],b=p.Data[q];
                byte color=0;
                if(IsRealmRed(r,g,b))color=1;
                else if(r>=90 && g>=60 && r>=g*1.12 && g>=b*1.25 && r-b>=35)color=2;
                if(color!=0 && WorldNameRegion.Allows(x,y,1,1,p.Width,p.Height))ink[y*p.Width+x]=color;
            }
            var queue=new Queue<int>();
            for(int y=region.Top;y<region.Bottom;y++)for(int x=region.Left;x<region.Right;x++) {
                int index=y*p.Width+x;if(ink[index]==0 || visited[index])continue;
                // Keep red and gold rows separate: expanding the red connection
                // radius can join a genuine label to nearby combat effects.
                byte color=ink[index];int spacing=color==2?4:3;
                visited[index]=true;queue.Enqueue(index);int minX=x,maxX=x,minY=y,maxY=y,count=0;var rows=new Dictionary<int,int>();
                while(queue.Count>0) {
                    int current=queue.Dequeue(),cx=current%p.Width,cy=current/p.Width;count++;
                    minX=Math.Min(minX,cx);maxX=Math.Max(maxX,cx);minY=Math.Min(minY,cy);maxY=Math.Max(maxY,cy);
                    if(!rows.ContainsKey(cy))rows[cy]=0;rows[cy]++;
                    for(int yy=Math.Max(region.Top,cy-1);yy<=Math.Min(region.Bottom-1,cy+1);yy++)for(int xx=Math.Max(region.Left,cx-spacing);xx<=Math.Min(region.Right-1,cx+spacing);xx++) {
                        int next=yy*p.Width+xx;if(ink[next]==color && !visited[next]){visited[next]=true;queue.Enqueue(next);}
                    }
                }
                int width=maxX-minX+1,height=maxY-minY+1,peak=0;foreach(int value in rows.Values)peak=Math.Max(peak,value);
                var box=new Rectangle(minX,minY,width,height);
                if(width>=30 && width<=62 && height>=3 && height<=9 && count>=18 && rows.Count>=3 && peak<width*.85 && count<width*height*.70 && RealmBrackets(ink,p.Width,box,color))result.Add(box);
            }
            return result;
        }
        // Realm text is enclosed by two small angle brackets at the same height.
        // A diagonal red slash can have the same width/density as a realm label;
        // its edges cannot replace these independent bracket strokes.
        private static bool RealmBrackets(byte[] ink,int stride,Rectangle box,byte color) {
            double previous=0;
            for(int side=0;side<2;side++) {
                int minY=box.Height,maxY=-1,count=0,sumY=0;
                for(int y=box.Top;y<box.Bottom;y++)for(int x=side==0?box.Left:box.Right-3;x<(side==0?box.Left+3:box.Right);x++)if(ink[y*stride+x]==color) {
                    int row=y-box.Top;minY=Math.Min(minY,row);maxY=Math.Max(maxY,row);count++;sumY+=row;
                }
                if(count<3 || maxY-minY<1 || maxY-minY+1>box.Height*.75)return false;
                double center=sumY/(double)count;
                if(center<box.Height*.20 || center>box.Height*.80 || side==1 && Math.Abs(center-previous)>box.Height*.30)return false;
                previous=center;
            }
            return true;
        }
        private void ReadRealmNames(Pixels p,WorldTextPixels shared,List<Rectangle> realms,List<NamedEnemy> result) {
            foreach(var realm in realms) {
                if(result.Exists(e=>e.Box.X>=realm.Left-20 && e.Box.X<realm.Right && e.Box.Y>=realm.Bottom-2 && e.Box.Y<realm.Bottom+12))continue;
                NameModel bestModel=null;double best=0;int bx=0,by=0;
                // Different calibrated glyphs share many sizes. Their observed
                // descriptor is identical at the same rectangle in this frame.
                // Cache only inside this realm search; never reuse a previous frame.
                var signatures=new Dictionary<long,float[]>();
                bool grayRealm=RealmColor(p,realm)=="灰白色";
                foreach(var model in realmModels) {
                    if(model.Reviewed0520 && !grayRealm)continue;
                    if(model.Height>realm.Height*1.6+3)continue;
                    // The prefix begins at/before the centered realm row, not
                    // midway through a longer name after a guild/player icon.
                    for(int y=realm.Bottom-1;y<=realm.Bottom+6;y++)for(int x=realm.X-16;x<=realm.X;x++) {
                        if(!WorldNameRegion.AllowsRealmPair(x,y,model.Width,model.Height,p.Width,p.Height))continue;
                        long key=((long)y*p.Width+x)*65536L+model.Width*256+model.Height;float[] observed;
                        if(!signatures.TryGetValue(key,out observed)){observed=NameSignature(shared.MonsterText,p.Width,x,y,model.Width,model.Height);signatures.Add(key,observed);}
                        double score=SignatureMatch(model.Signature,observed);
                        if(score>best){best=score;bx=x;by=y;bestModel=model;}
                    }
                }
                if(bestModel==null || best<.53)continue;
                // The quest-overlap corridor has more unrelated UI letters than
                // open world space. Both independently normalized characters must
                // clear a stronger score there; a realm row plus a player's name
                // is not enough to turn the HUD exception into an enemy.
                if(!WorldNameRegion.Allows(bx,by,bestModel.Width,bestModel.Height,p.Width,p.Height) && best<.65)continue;
                var duplicate=result.Find(e=>Math.Abs(e.Box.X-bx)<28 && Math.Abs(e.Box.Y-by)<13);
                if(duplicate!=null)continue;
                result.Add(new NamedEnemy{Box=new Rectangle(bx,by,bestModel.Width,bestModel.Height),Kind=bestModel.Kind,Confidence=best,
                    Evidence=bestModel.Kind+"小字号字形+独立"+RealmColor(p,realm)+"境界行",X=Math.Min(.95,(realm.X+realm.Width*.5)/p.Width),Y=(by+bestModel.Height*.5)/p.Height});
            }
        }
        private static Rectangle RealmAbove(List<Rectangle> realms,int x,int y,int width) {
            // The two-character prefix is at the start of the name. Matching a
            // similar pair halfway through the same row must not add another enemy.
            return realms.Find(r=>r.Bottom<=y+1 && r.Bottom>=y-18 && r.Left<=x+width*.5 && r.Right>=x+width+8 && r.Left>=x-2);
        }
        private static string RealmColor(Pixels p,Rectangle realm) {
            int red=0,gold=0;
            for(int y=realm.Top;y<realm.Bottom;y++)for(int x=realm.Left;x<realm.Right;x++) {
                int q=(y*p.Width+x)*4,r=p.Data[q+2],g=p.Data[q+1],b=p.Data[q];
                if(IsRealmRed(r,g,b))red++;
                else if(r>=90 && g>=60 && r>=g*1.12 && g>=b*1.25 && r-b>=35)gold++;
            }
            return gold+red==0?"灰白色":gold>red?"金橙色":"红色";
        }
        internal List<NamedEnemy> Read(Pixels p) {
            var result=new List<NamedEnemy>();if(models.Count==0)return result;
            var shared=WorldTextPixels.For(p);var gray=shared.Gray;var text=shared.MonsterText;var realms=RealmLabels(p);
            ReadNeutralRealmLabels(p,shared,realms);
            foreach(var model in models) {
                int a0=model.Anchors[0].Y*p.Width+model.Anchors[0].X,a1=model.Anchors[1].Y*p.Width+model.Anchors[1].X;
                int a2=model.Anchors[2].Y*p.Width+model.Anchors[2].X,a3=model.Anchors[3].Y*p.Width+model.Anchors[3].X;
                int d0=model.DarkAnchors[0].Y*p.Width+model.DarkAnchors[0].X,d1=model.DarkAnchors[1].Y*p.Width+model.DarkAnchors[1].X;
                int d2=model.DarkAnchors[2].Y*p.Width+model.DarkAnchors[2].X,d3=model.DarkAnchors[3].Y*p.Width+model.DarkAnchors[3].X;
                foreach(var stroke in shared.MonsterStarts) {
                    var origin=model.Anchors[0];
                    int x=stroke.X-origin.X,y=stroke.Y-origin.Y;
                    // Most bright starts fail the four-anchor test. Keep only the
                    // array bounds check ahead of it; identical HUD/world bounds
                    // are checked after that cheap rejection, once per survivor.
                    if(x<0 || y<0 || x+model.Width>p.Width || y+model.Height>p.Height)continue;int index=y*p.Width+x;
                    // Keep independent light strokes and dark outlines in both glyphs;
                    // new raster/size variants do not relax grass-rejection thresholds.
                    if(!text[index+a0] || !text[index+a1] || !text[index+a2] || !text[index+a3])continue;
                    int missing=0;if(gray[index+a0]-gray[index+d0]<12)missing++;if(gray[index+a1]-gray[index+d1]<12)missing++;if(gray[index+a2]-gray[index+d2]<12)missing++;if(gray[index+a3]-gray[index+d3]<12)missing++;
                    if(missing>0)continue;
                    if(!WorldNameRegion.Allows(x,y,model.Width,model.Height,p.Width,p.Height))continue;
                    bool strictCoverage;double score=Match(model,gray,text,p.Width,x,y,out strictCoverage);
                    bool strict=strictCoverage && score>=(model.Reviewed0520?.92:.88);
                    Rectangle realm=Rectangle.Empty;
                    if(!strict && (score<.615 || (realm=RealmAbove(realms,x,y,model.Width)).IsEmpty))continue;
                    if(!strict && model.Reviewed0520 && RealmColor(p,realm)!="灰白色")continue;
                    var box=new Rectangle(x,y,model.Width,model.Height);NamedEnemy duplicate=result.Find(e=>Math.Abs(e.Box.X-x)<model.Width*.8 && Math.Abs(e.Box.Y-y)<model.Height);
                    if(duplicate!=null && model.Reviewed0520 && !strict)continue;
                    if(duplicate!=null && duplicate.Confidence>=score)continue;
                    if(duplicate!=null)result.Remove(duplicate);
                    // The prefix is on the left of a full floating label. Its own center
                    // would steer to the left of the monster; approximate the full label center.
                    result.Add(new NamedEnemy{Box=box,Kind=model.Kind,Evidence=strict?"头顶名称含"+model.Kind:model.Kind+"字形+上方"+RealmColor(p,realm)+"境界文字",Confidence=score,X=Math.Min(.95,(x+model.Width*.5+25)/p.Width),Y=(y+model.Height*.5)/p.Height});
                }
            }
            ReadRealmNames(p,shared,realms,result);
            return result;
        }
    }
}
