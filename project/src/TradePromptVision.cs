using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;

namespace QijieFarm {
    // Only a validated F button's short, aligned action label is inspected.
    // Trade/Offering are exclusions; Opening deliberately carries no object identity.
    internal sealed class TradePromptVision {
        private sealed class Word {
            internal ScreenTemplate Shape;
            internal readonly List<Point> Light=new List<Point>(),Dark=new List<Point>();
            internal Word(Bitmap image) {
                Shape=new ScreenTemplate(image);
                for(int quarter=0;quarter<4;quarter++) {
                    double strongest=-1;Point light=Point.Empty,dark=Point.Empty;
                    for(int y=1;y<Shape.Height-1;y++)for(int x=Math.Max(1,Shape.Width*quarter/4);x<Math.Min(Shape.Width-1,Shape.Width*(quarter+1)/4);x++)
                    for(int yy=y-1;yy<=y+1;yy++)for(int xx=x-1;xx<=x+1;xx++) {
                        double contrast=Shape.Gray[y*Shape.Width+x]-Shape.Gray[yy*Shape.Width+xx];
                        if(contrast>strongest){strongest=contrast;light=new Point(x,y);dark=new Point(xx,yy);}
                    }
                    Light.Add(light);Dark.Add(dark);
                }
            }
        }
        private readonly List<Word> words=new List<Word>();
        private readonly string label,kind;
        internal TradePromptVision(string directory):this(directory,"交易","Trade","interaction-trade-word-0512.png"){}
        internal TradePromptVision(string directory,string label,string kind,string modelFile) {
            this.label=label;this.kind=kind;
            string path=Path.Combine(directory,modelFile);
            if(File.Exists(path))using(var source=new Bitmap(path)) {
                for(int width=(int)Math.Round(source.Width*.70);width<=(int)Math.Round(source.Width*1.65);width++) {
                    int height=Math.Max(7,(int)Math.Round(source.Height*width/(double)source.Width));
                    using(var resized=new Bitmap(width,height)){using(var g=Graphics.FromImage(resized))g.DrawImage(source,0,0,width,height);words.Add(new Word(resized));}
                }
            }
            foreach(string face in new[]{"楷体","宋体","Microsoft YaHei","黑体"})for(int size=9;size<=20;size++)foreach(int raster in new[]{1,2})foreach(int phase in raster==1?new[]{0}:new[]{0,1})foreach(bool typographic in new[]{true,false}) {
                using(var native=new Bitmap(70*raster,36*raster))using(var graphics=Graphics.FromImage(native))using(var font=new Font(face,size*raster,FontStyle.Regular,GraphicsUnit.Pixel)) {
                    graphics.Clear(Color.Black);graphics.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    graphics.DrawString(label,font,Brushes.White,4*raster+phase,4*raster+phase,typographic?StringFormat.GenericTypographic:StringFormat.GenericDefault);
                    using(var scaled=new Bitmap(70,36)) {
                        using(var g=Graphics.FromImage(scaled))g.DrawImage(native,0,0,70,36);
                        int l=70,r=-1,t=36,b=-1;
                        for(int y=0;y<36;y++)for(int x=0;x<70;x++)if(scaled.GetPixel(x,y).R>=65){l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);}
                        if(r<l)continue;l=Math.Max(0,l-1);r=Math.Min(69,r+1);t=Math.Max(0,t-1);b=Math.Min(35,b+1);
                        using(var cropped=scaled.Clone(Rectangle.FromLTRB(l,t,r+1,b+1),scaled.PixelFormat))words.Add(new Word(cropped));
                    }
                }
            }
        }
        internal void Classify(Pixels p,InteractionObservation cue) {
            if(!cue.Visible || cue.Kind=="Capture" || cue.Kind=="Trade" || cue.Kind=="Offering")return;
            int keyX=(int)Math.Round(cue.X*p.Width),keyY=(int)Math.Round(cue.Y*p.Height);double best=0;
            foreach(var model in words) {
                var word=model.Shape;
                if(word.Height<7 || word.Height>30 || word.Width>64)continue;
                for(int y=Math.Max(0,keyY-word.Height/2-5);y<=Math.Min(p.Height-word.Height,keyY-word.Height/2+5);y++)
                for(int x=Math.Max(0,keyX+14);x<=Math.Min(p.Width-word.Width,keyX+55);x++) {
                    double direction=0;bool anchors=true;
                    for(int i=0;i<4;i++) {
                        double contrast=Gray(p,x+model.Light[i].X,y+model.Light[i].Y)-Gray(p,x+model.Dark[i].X,y+model.Dark[i].Y);
                        if(i==0)direction=contrast>=0?1:-1;
                        if(contrast*direction<14){anchors=false;break;}
                    }
                    if(!anchors)continue;
                    double coarse=word.Score(p,x,y,2)*direction;if(coarse<.67)continue;
                    double score=word.Score(p,x,y,1),polarity=score>=0?1:-1;score=Math.Abs(score);
                    if(score<.79 || score<=best)continue;
                    // Both Chinese characters must independently agree. A shared stroke
                    // in 开启/打开/传送/捕捉 or nearby scene text cannot veto ordinary F.
                    if(PartScore(p,word,x,y,0,word.Width/2)*polarity<.68 || PartScore(p,word,x,y,word.Width/2,word.Width)*polarity<.68)continue;
                    best=score;
                    if(best>=.94){Mark(cue,best);return;}
                }
            }
            if(best>=.79)Mark(cue,best);
        }
        private void Mark(InteractionObservation cue,double score) {cue.Kind=kind;cue.Confidence=Math.Min(cue.Confidence,score);cue.Evidence+=";F+"+label+"字形"+(kind=="Trade" || kind=="Offering"?"（禁止交互）":"")+" text="+score.ToString("0.00");}
        private static double Gray(Pixels p,int x,int y) {int at=(y*p.Width+x)*4;return p.Data[at+2]*.299+p.Data[at+1]*.587+p.Data[at]*.114;}
        private static double PartScore(Pixels p,ScreenTemplate model,int x,int y,int left,int right) {
            double sumA=0,sumB=0,squareA=0,squareB=0,dot=0;int count=0;
            for(int row=0;row<model.Height;row++)for(int col=left;col<right;col++) {
                int index=((y+row)*p.Width+x+col)*4;double a=p.Data[index+2]*.299+p.Data[index+1]*.587+p.Data[index]*.114,b=model.Gray[row*model.Width+col];
                sumA+=a;sumB+=b;squareA+=a*a;squareB+=b*b;dot+=a*b;count++;
            }
            double variance=(squareA-sumA*sumA/count)*(squareB-sumB*sumB/count);
            return variance>1?(dot-sumA*sumB/count)/Math.Sqrt(variance):0;
        }
    }
}
