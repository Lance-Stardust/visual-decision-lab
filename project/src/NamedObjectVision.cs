using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal sealed class NamedWorldObject {
        internal string Kind,Name;
        internal double X,Y,Confidence;
        internal Rectangle LabelBox;
        internal int StableFrames=1,TrackId;
    }

    // These are named stationary interactables, deliberately separate from monster candidates.
    // Detection uses only the outlined text strokes, never a model silhouette or motion cue.
    internal sealed class NamedObjectVision {
        private sealed class GlyphPoint { internal int X,Y;internal bool Foreground;internal double Value,BrightValue; }
        private sealed class LabelModel {
            internal string Kind,Name;internal int Width,Height,Characters;internal Rectangle InkBox;
            internal readonly List<GlyphPoint> Points=new List<GlyphPoint>(),Anchors=new List<GlyphPoint>(),DarkAnchors=new List<GlyphPoint>();
            internal double Sum,Square,BrightSum,BrightSquare;
            internal LabelModel(Bitmap image,string kind,string name,int characters,Bitmap brightImage=null) {
                Kind=kind;Name=name;Characters=characters;Width=image.Width;Height=image.Height;
                var values=new double[Width*Height];var strokes=new bool[values.Length];
                for(int y=0;y<Height;y++)for(int x=0;x<Width;x++)values[y*Width+x]=Luma(image.GetPixel(x,y));
                for(int y=1;y<Height-1;y++)for(int x=1;x<Width-1;x++) {
                    int index=y*Width+x;Color color=image.GetPixel(x,y);double minimum=255;
                    for(int yy=-1;yy<=1;yy++)for(int xx=-1;xx<=1;xx++)minimum=Math.Min(minimum,values[(y+yy)*Width+x+xx]);
                    strokes[index]=TextColor(color.R,color.G,color.B) && values[index]-minimum>=19;
                }
                for(int y=1;y<Height-1;y++)for(int x=1;x<Width-1;x++) {
                    int index=y*Width+x;bool nearby=false;double brightest=0;
                    for(int yy=-1;yy<=1;yy++)for(int xx=-1;xx<=1;xx++)if(strokes[(y+yy)*Width+x+xx]){nearby=true;brightest=Math.Max(brightest,values[(y+yy)*Width+x+xx]);}
                    bool outline=nearby && values[index]<brightest-32 && values[index]<100;
                    if(!strokes[index] && !outline)continue;
                    var point=new GlyphPoint{X=x,Y=y,Foreground=strokes[index],Value=values[index],BrightValue=brightImage==null?values[index]:Luma(brightImage.GetPixel(x,y))};
                    Points.Add(point);Sum+=point.Value;Square+=point.Value*point.Value;BrightSum+=point.BrightValue;BrightSquare+=point.BrightValue*point.BrightValue;
                }
                int inkLeft=Width,inkTop=Height,inkRight=0,inkBottom=0;
                foreach(var point in Points)if(point.Foreground){inkLeft=Math.Min(inkLeft,point.X);inkTop=Math.Min(inkTop,point.Y);inkRight=Math.Max(inkRight,point.X+1);inkBottom=Math.Max(inkBottom,point.Y+1);}
                InkBox=Rectangle.FromLTRB(inkLeft,inkTop,inkRight,inkBottom);
                // One bright stroke per half-character is enough to reject most background
                // patches cheaply, before the complete word and every glyph are compared.
                for(int bin=0;bin<characters*2;bin++) {
                    GlyphPoint strongest=null,darkest=null;
                    foreach(var point in Points)if(point.Foreground && point.X*characters*2/Width==bin && (strongest==null || point.Value>strongest.Value))strongest=point;
                    // Pair an anchor with its own adjacent outline. The darkest pixel
                    // elsewhere in a half-character can instead be exposed terrain;
                    // bright ground then breaks a correct, complete small-font word.
                    if(strongest!=null)foreach(var point in Points)
                        if(!point.Foreground && Math.Abs(point.X-strongest.X)<=1 && Math.Abs(point.Y-strongest.Y)<=1 && (darkest==null || point.Value<darkest.Value))darkest=point;
                    if(strongest!=null){Anchors.Add(strongest);DarkAnchors.Add(darkest);}
                }
            }
        }
        private readonly List<LabelModel> models=new List<LabelModel>();
        internal NamedObjectVision():this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models")){}
        internal NamedObjectVision(string directory) {
            Load(directory,"named-object-lantern.png","Lantern","神秘妖啼灯",5);
            Load(directory,"named-object-cauldron.png","Cauldron","聚魂玄鼎",4);
            // Distant labels are rasterized at a smaller font size by the game. Resizing
            // a near label alone does not reproduce those strokes and their antialiasing.
            // Keep genuine far-label samples without relaxing full-word/glyph checks.
            Load(directory,"named-object-lantern-far.png","Lantern","神秘妖啼灯",5);
            Load(directory,"named-object-cauldron-far.png","Cauldron","聚魂玄鼎",4);
            // Original-resolution glyphs avoid resampling an already-downsampled label
            // a second time when a target grows while the character approaches it.
            Load(directory,"named-object-lantern-source.png","Lantern","神秘妖啼灯",5,.5);
            // This medium-distance raster has a different hinted stroke shape from
            // the old far label. Keep original client pixels so every distance is
            // resampled once; the complete five-character match remains mandatory.
            Load(directory,"named-object-lantern-source-0516.png","Lantern","神秘妖啼灯",5,.5);
            // This is a genuine 8 px game rasterization. Scaling a larger font does not
            // preserve its hinted strokes; retain it alongside the near/far references.
            Load(directory,"named-object-lantern-small-0511.png","Lantern","神秘妖啼灯",5);
            Load(directory,"named-object-lantern-dim-0511.png","Lantern","神秘妖啼灯",5);
            Load(directory,"named-object-cauldron-source.png","Cauldron","聚魂玄鼎",4,.5);
            Load(directory,"named-object-cauldron-near-0515.png","Cauldron","聚魂玄鼎",4);
            Load(directory,"named-object-cauldron-medium-0515.png","Cauldron","聚魂玄鼎",4);
            Load(directory,"named-object-chest-source.png","Chest","神秘宝箱",4,.5);
            Load(directory,"named-object-chest-source-0517.png","Chest","神秘宝箱",4,.5);
            Load(directory,"named-object-chest-side-source-0517.png","Chest","神秘宝箱",4,.5);
        }
        private void Load(string directory,string file,string kind,string name,int characters,double nativeScale=1) {
            string path=Path.Combine(directory,file);if(!File.Exists(path))return;
            using(var source=new Bitmap(path))using(var cutout=OutlineCutout(source,Math.Max(1,(int)Math.Round(1/nativeScale)))) {
                // Cover every integer width rather than a few scale factors. For each
                // width retain both possible rounded heights, including half-pixel cases.
                // The genuine small and large rasterizations remain separate font shapes.
                for(int width=(int)Math.Ceiling(source.Width*nativeScale*.68);width<=Math.Ceiling(source.Width*nativeScale*2.4);width++) {
                    // Include exact half-pixel scales: .75 of a 50x14 label is
                    // 38x10 after midpoint rounding, not 38x11. Excluding those
                    // boundaries dropped a valid distance even with its own font.
                    int firstHeight=(int)Math.Round((width-.5)*source.Height/source.Width);
                    int lastHeight=(int)Math.Round((width+.5)*source.Height/source.Width);
                    for(int height=Math.Max(8,firstHeight);height<=Math.Min(36,lastHeight);height++)using(var resized=new Bitmap(width,height))using(var bright=new Bitmap(width,height)) {
                        using(var g=Graphics.FromImage(resized))g.DrawImage(source,0,0,width,height);
                        using(var g=Graphics.FromImage(bright)){g.Clear(Color.FromArgb(205,211,224));g.DrawImage(cutout,0,0,width,height);}
                        var model=new LabelModel(resized,kind,name,characters,bright);if(model.Points.Count>=30 && model.Anchors.Count>=characters)models.Add(model);
                    }
                }
            }
        }
        private static Bitmap OutlineCutout(Bitmap source,int radius) {
            var result=new Bitmap(source.Width,source.Height);var strokes=new bool[source.Width*source.Height];
            for(int y=0;y<source.Height;y++)for(int x=0;x<source.Width;x++){Color c=source.GetPixel(x,y);strokes[y*source.Width+x]=TextColor(c.R,c.G,c.B);}
            for(int y=0;y<source.Height;y++)for(int x=0;x<source.Width;x++) {
                bool nearby=false;
                for(int yy=Math.Max(0,y-radius);yy<=Math.Min(source.Height-1,y+radius);yy++)for(int xx=Math.Max(0,x-radius);xx<=Math.Min(source.Width-1,x+radius);xx++)if(strokes[yy*source.Width+xx])nearby=true;
                result.SetPixel(x,y,nearby?source.GetPixel(x,y):Color.Transparent);
            }
            return result;
        }
        private static List<Rectangle> TextRegions(Pixels p,WorldTextPixels shared,List<Rectangle> merged=null,bool fragments=false) {
            var regions=new List<Rectangle>();var seen=new bool[shared.Gray.Length];var queue=new int[seen.Length];
            var left=new int[p.Height];var right=new int[p.Height];
            int top=(int)Math.Ceiling(p.Height*.17),bottom=(int)Math.Floor(p.Height*.81)-1;
            for(int y=top;y<=bottom;y++){left[y]=(int)Math.Ceiling(p.Width*(y<p.Height*.32?.27:.12));right[y]=(int)Math.Floor(p.Width*(y<p.Height*.54?.81:.88))-1;}
            // Join outlined strokes across ordinary inter-character gaps. Word-sized
            // regions provide a scale estimate, so hundreds of dense templates are only
            // compared around actual text instead of at every bright terrain pixel.
            foreach(var start in shared.ObjectStarts) {
                if(start.Y<top || start.Y>bottom || start.X<left[start.Y] || start.X>right[start.Y])continue;
                int seed=start.Y*p.Width+start.X;if(seen[seed])continue;
                int head=0,tail=1,l=start.X,r=l,t=start.Y,b=t;queue[0]=seed;seen[seed]=true;
                while(head<tail) {
                    int current=queue[head++],x=current%p.Width,y=current/p.Width;l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);
                    int rowFirst=Math.Max(top,y-2),rowLast=Math.Min(bottom,y+2);
                    for(int yy=rowFirst;yy<=rowLast;yy++) {
                        int reach=fragments?2:9;
                        int columnFirst=Math.Max(left[yy],x-reach),columnLast=Math.Min(right[yy],x+reach),offset=yy*p.Width;
                        for(int xx=columnFirst;xx<=columnLast;xx++) {
                            int index=offset+xx;if(seen[index] || !shared.ObjectText[index])continue;seen[index]=true;queue[tail++]=index;
                        }
                    }
                }
                int width=r-l+1,height=b-t+1;
                if(fragments) {
                    var fragment=new Rectangle(l,t,width,height);
                    if(width>=8 && width<=96 && height>=4 && height<=28 && merged.Exists(box=>box.Contains(fragment)))regions.Add(fragment);
                    continue;
                }
                if(merged!=null && width>=16 && width<=220 && height>34 && height<=180)merged.Add(new Rectangle(l,t,width,height));
                if(width>=16 && width<=176 && height>=4 && height<=34) {
                    regions.Add(new Rectangle(l,t,width,height));
                    // Beige or white ground next to a dark outline also passes the
                    // stroke-color mask and adds a thin outer halo to the component.
                    // Inner proposals recover the text bounds; every full glyph still
                    // has to pass Match, so the halo is never positive name evidence.
                    if(width>=24 && height>=8)regions.Add(new Rectangle(l+2,t+2,width-4,height-4));
                    if(width>=26 && height>=10)regions.Add(new Rectangle(l+3,t+3,width-6,height-6));
                }
            }
            return regions;
        }
        private static double Luma(Color c){return c.R*.299+c.G*.587+c.B*.114;}
        private static bool TextColor(int r,int g,int b){return r>=90 && g>=90 && r>=b-14 && g>=b-9 && Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b))<65;}
        private static bool InWorld(int x,int y,int width,int height,int screenWidth,int screenHeight) {
            if(x<screenWidth*.12 || x+width>screenWidth*.88 || y<screenHeight*.17 || y+height>screenHeight*.81)return false;
            // Left task tracking, right "nearby experts" / task list, bottom chat / skill HUD.
            // The two world labels in the supplied frame lie just below/left of these panels.
            // The former .355 cutoff hid a readable lantern just below the task list
            // (around y=.337) as it moved to the left. Keep the task text itself masked.
            if(x<screenWidth*.27 && y<screenHeight*.32)return false;
            if(x+width>screenWidth*.81 && y<screenHeight*.54)return false;
            return true;
        }
        private static double Match(LabelModel model,float[] gray,bool[] text,int stride,int x,int y) {
            int possible=0,required=Math.Max(model.Characters,(int)Math.Ceiling(model.Anchors.Count*.74)),remaining=model.Anchors.Count;
            for(int n=0;n<model.Anchors.Count;n++) {
                var anchor=model.Anchors[n];var dark=model.DarkAnchors[n];int at=(y+anchor.Y)*stride+x+anchor.X;
                if(text[at] && (dark==null || gray[at]-gray[(y+dark.Y)*stride+x+dark.X]>=12))possible++;
                remaining--;if(possible+remaining<required)return 0;
            }
            double sum=0,square=0,dot=0,brightDot=0,foreground=0,outline=0;int fg=0,bg=0,color=0;
            var glyphHit=new int[model.Characters];var glyphTotal=new int[model.Characters];
            foreach(var point in model.Points) {
                int index=(y+point.Y)*stride+x+point.X;double actual=gray[index];sum+=actual;square+=actual*actual;dot+=actual*point.Value;brightDot+=actual*point.BrightValue;
                if(point.Foreground){foreground+=actual;fg++;int glyph=Math.Min(model.Characters-1,point.X*model.Characters/model.Width);glyphTotal[glyph]++;if(text[index]){color++;glyphHit[glyph]++;}}
                else{outline+=actual;bg++;}
            }
            if(fg==0 || bg==0 || foreground/fg-outline/bg<24 || color<fg*.67)return 0;
            bool completeMask=true;
            for(int i=0;i<glyphTotal.Length;i++){if(glyphTotal[i]<3 || glyphHit[i]<glyphTotal[i]*.50)return 0;if(glyphHit[i]<glyphTotal[i]*.85)completeMask=false;}
            int count=model.Points.Count;double variance=(square-sum*sum/count)*(model.Square-model.Sum*model.Sum/count);
            double correlation=variance>1?(dot-sum*model.Sum/count)/Math.Sqrt(variance):0;
            // A tiny outlined glyph over bright ground has different antialias intensities
            // from the same glyph over dark ground. Compare both rendered references at
            // the same stroke positions, preserving the normal full-word threshold.
            double brightVariance=(square-sum*sum/count)*(model.BrightSquare-model.BrightSum*model.BrightSum/count);
            if(brightVariance>1)correlation=Math.Max(correlation,(brightDot-sum*model.BrightSum/count)/Math.Sqrt(brightVariance));
            // Downscaling outlined text over very bright terrain changes anti-aliased edge
            // intensities, while the complete stroke mask stays intact. Permit that case only
            // when virtually every stroke and every character still matches independently.
            if(correlation>=.66 && completeMask && color>=fg*.94 && foreground/fg-outline/bg>=35)
                correlation=Math.Max(correlation,.80+(color/(double)fg-.94)*.4);
            return correlation;
        }
        internal List<NamedWorldObject> Read(Pixels p) {
            var result=new List<NamedWorldObject>();if(models.Count==0)return result;
            var shared=WorldTextPixels.For(p);var gray=shared.Gray;var text=shared.ObjectText;
            var merged=new List<Rectangle>();var regions=TextRegions(p,shared,merged);
            // A world label can touch a bright building through a narrow chain of
            // outline pixels. Its large connected component is not a text-sized box.
            // A surviving half-word supplies a location only; Match below still
            // verifies all characters, including the half joined to the scenery.
            var fragments=merged.Count==0?new List<Rectangle>():TextRegions(p,shared,merged,true);
            foreach(var model in models) {
                var proposals=new List<Rectangle>();
                foreach(var region in regions)if(Math.Abs(region.Width-model.InkBox.Width)<=Math.Max(3,model.InkBox.Width*.12) && Math.Abs(region.Height-model.InkBox.Height)<=Math.Max(2,model.InkBox.Height*.20))proposals.Add(region);
                foreach(var fragment in fragments) {
                    // Fine fragments can preserve the complete word while gold
                    // chest particles join the coarse component to the body.
                    // Such a word is a stronger position proposal than a half word.
                    if(Math.Abs(fragment.Width-model.InkBox.Width)<=Math.Max(3,model.InkBox.Width*.12) && Math.Abs(fragment.Height-model.InkBox.Height)<=Math.Max(2,model.InkBox.Height*.20))proposals.Add(fragment);
                    // Gold trails can touch either end or a middle character of
                    // 神秘宝箱. A remaining short fragment only locates possible
                    // word origins; never accept it as partial-name evidence.
                    if(model.Kind=="Chest" && fragment.Width>=model.InkBox.Width*.20 && fragment.Width<=model.InkBox.Width && fragment.Height>=model.InkBox.Height*.60 && fragment.Height<=model.InkBox.Height*1.8) {
                        // The remaining glyph can itself have a short attached
                        // sparkle; allow four proposal pixels beyond its bounds.
                        for(int left=fragment.Right-model.InkBox.Width-4;left<=fragment.Left+4;left+=4)
                            for(int top=fragment.Top;top<=Math.Max(fragment.Top,fragment.Bottom-model.InkBox.Height);top+=3)
                                proposals.Add(new Rectangle(left,top,model.InkBox.Width,model.InkBox.Height));
                    }
                    if(fragment.Width<model.InkBox.Width*.36 || fragment.Width>model.InkBox.Width*.78 || Math.Abs(fragment.Height-model.InkBox.Height)>Math.Max(2,model.InkBox.Height*.20))continue;
                    proposals.Add(new Rectangle(fragment.X,fragment.Y,model.InkBox.Width,fragment.Height));
                    proposals.Add(new Rectangle(fragment.Right-model.InkBox.Width,fragment.Y,model.InkBox.Width,fragment.Height));
                }
                foreach(var region in proposals) {
                    int originX=region.X-model.InkBox.X,originY=region.Y-model.InkBox.Y;
                    for(int y=originY-2;y<=originY+2;y++)for(int x=originX-2;x<=originX+2;x++) {
                    if(!InWorld(x,y,model.Width,model.Height,p.Width,p.Height))continue;
                    double score=Match(model,gray,text,p.Width,x,y);if(score<.80)continue;
                    var box=new Rectangle(x,y,model.Width,model.Height);NamedWorldObject duplicate=result.Find(o=>o.Kind==model.Kind && Math.Abs(o.LabelBox.X-x)<model.Width*.5 && Math.Abs(o.LabelBox.Y-y)<model.Height);
                    if(duplicate!=null && duplicate.Confidence>=score)continue;
                    if(duplicate!=null)result.Remove(duplicate);
                    result.Add(new NamedWorldObject{Kind=model.Kind,Name=model.Name,LabelBox=box,X=(x+model.Width*.5)/p.Width,Y=(y+model.Height*.5)/p.Height,Confidence=score});
                    }
                }
            }
            return result;
        }
    }
}
