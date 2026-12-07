using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.IO;

namespace QijieFarm {
    // All coordinates are client-relative and normalized; these classes never send input.
    internal sealed class InteractionObservation {
        internal bool Visible;
        internal double Confidence, X=-1, Y=-1;
        internal string Evidence="none";
        internal string Kind="Generic";
        internal bool CaptureCandidate;
        internal double CaptureKeyConfidence,CaptureTextConfidence;
        internal double CapturePromptStructureConfidence,CaptureKeyX=-1,CaptureKeyY=-1;
        internal string CapturePromptEvidence="none";
        internal string CaptureRejectReason="no-credible-F";
    }

    internal sealed class ScreenTemplate {
        internal readonly int Width,Height;
        internal readonly double[] Gray;
        internal readonly double Mean,Norm;
        internal ScreenTemplate(Bitmap bitmap) {
            Width=bitmap.Width;Height=bitmap.Height;Gray=new double[Width*Height];double mean=0,norm=0;
            for(int y=0;y<Height;y++)for(int x=0;x<Width;x++){Color c=bitmap.GetPixel(x,y);double value=c.R*.299+c.G*.587+c.B*.114;Gray[y*Width+x]=value;mean+=value;}
            Mean=mean/Gray.Length;foreach(double value in Gray)norm+=(value-Mean)*(value-Mean);Norm=Math.Sqrt(norm);
        }
        internal static ScreenTemplate Load(string directory,string file) {
            string path=Path.Combine(directory,file);if(!File.Exists(path))return null;
            try{using(var bitmap=new Bitmap(path))return new ScreenTemplate(bitmap);}catch(IOException){return null;}catch(ArgumentException){return null;}
        }
        internal double Score(Pixels p,int x,int y,int stride) {
            if(x<0 || y<0 || x+Width>p.Width || y+Height>p.Height)return 0;
            double actualSum=0,actualSquare=0,expectedSum=0,expectedSquare=0,dot=0;int count=0;
            for(int row=0;row<Height;row+=stride)for(int col=0;col<Width;col+=stride){
                int i=((y+row)*p.Width+x+col)*4;double actual=p.Data[i+2]*.299+p.Data[i+1]*.587+p.Data[i]*.114,expected=Gray[row*Width+col];
                actualSum+=actual;actualSquare+=actual*actual;expectedSum+=expected;expectedSquare+=expected*expected;dot+=actual*expected;count++;
            }
            double variance=(actualSquare-actualSum*actualSum/count)*(expectedSquare-expectedSum*expectedSum/count);
            return variance>1?(dot-actualSum*expectedSum/count)/Math.Sqrt(variance):0;
        }
        internal double FindLocal(Pixels p,int x,int y,int dx,int dy,out Point position) {
            double best=0;position=new Point(x,y);
            for(int yy=y-dy;yy<=y+dy;yy++)for(int xx=x-dx;xx<=x+dx;xx++){double score=Score(p,xx,yy,1);if(score>best){best=score;position=new Point(xx,yy);}}
            return best;
        }
    }

    internal sealed class InteractionVision {
        private readonly List<ScreenTemplate> templates=new List<ScreenTemplate>();
        private readonly TradePromptVision trade;
        private readonly TradePromptVision offering,opening,openingAlternate;
        private readonly List<double[]> calibratedFShapes=new List<double[]>();
        private readonly List<CaptureTextModel> captureTextModels=new List<CaptureTextModel>();
        private sealed class KeyCandidate {internal Rectangle Box;internal double Confidence;}
        private sealed class CaptureTextModel {
            internal ScreenTemplate Template;
            internal readonly List<Point> Light=new List<Point>(),Dark=new List<Point>();
            internal CaptureTextModel(Bitmap bitmap) {
                Template=new ScreenTemplate(bitmap);
                // Independent ink/outline anchors in both characters keep arbitrary
                // gold or purple effects from qualifying as the word "捕捉".
                for(int part=0;part<4;part++) {
                    Point light=Point.Empty,dark=Point.Empty;double contrast=-1;
                    for(int y=0;y<bitmap.Height;y++)for(int x=bitmap.Width*part/4;x<bitmap.Width*(part+1)/4;x++) {
                        for(int yy=Math.Max(0,y-2);yy<=Math.Min(bitmap.Height-1,y+2);yy++)for(int xx=Math.Max(0,x-2);xx<=Math.Min(bitmap.Width-1,x+2);xx++) {
                            double value=Template.Gray[y*bitmap.Width+x]-Template.Gray[yy*bitmap.Width+xx];
                            if(value>contrast){contrast=value;light=new Point(x,y);dark=new Point(xx,yy);}
                        }
                    }
                    Light.Add(light);Dark.Add(dark);
                }
            }
        }
        private static readonly Dictionary<char,List<double[]>> keyShapes=BuildKeyShapes();
        private static readonly List<CaptureTextModel> captureText=BuildCaptureText();
        internal InteractionVision():this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models")){}
        internal InteractionVision(string directory) {
            trade=new TradePromptVision(directory);
            offering=new TradePromptVision(directory,"供奉","Offering","interaction-offering-word-0515.png");
            opening=new TradePromptVision(directory,"开启","Opening","interaction-opening-word-0515.png");
            openingAlternate=new TradePromptVision(directory,"打开","Opening","interaction-open2-source.png");
            // Calibrated from the user's actual white F + orange-on-white capture
            // prompt. Keep the letter independent of the action word and its hue.
            foreach(string path in Directory.Exists(directory)?Directory.GetFiles(directory,"interaction-*-f-glyph-*.png"):new string[0])using(var bitmap=new Bitmap(path)) {
                var ink=new bool[bitmap.Width*bitmap.Height];for(int y=0;y<bitmap.Height;y++)for(int x=0;x<bitmap.Width;x++)ink[y*bitmap.Width+x]=bitmap.GetPixel(x,y).R>=128;
                calibratedFShapes.Add(Shape(ink,bitmap.Width,new Rectangle(0,0,bitmap.Width,bitmap.Height)));
            }
            string captureWord=Path.Combine(directory,"interaction-capture-word-0514.png");
            if(File.Exists(captureWord))using(var source=new Bitmap(captureWord))for(int width=20;width<=52;width++)using(var image=new Bitmap(width,Math.Max(8,(int)Math.Round(source.Height*width/(double)source.Width)))) {
                using(var g=Graphics.FromImage(image))g.DrawImage(source,0,0,image.Width,image.Height);
                captureTextModels.Add(new CaptureTextModel(image));
            }
            captureTextModels.AddRange(captureText);
            foreach(string file in new[]{"interaction-f-lantern.png","interaction-f-chest.png"}) {
                string path=Path.Combine(directory,file);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path))foreach(int diameter in new[]{16,18,19,20,22,24,26})using(var resized=new Bitmap(diameter,diameter)) {
                    using(var graphics=Graphics.FromImage(resized))graphics.DrawImage(source,0,0,diameter,diameter);
                    templates.Add(new ScreenTemplate(resized));
                }
            }
        }
        private static bool Cyan(Pixels p,int x,int y) {
            int i=(y*p.Width+x)*4;int r=p.Data[i+2],g=p.Data[i+1],b=p.Data[i];
            return g>=160 && b>=140 && g-r>=10 && g-r<=85 && Math.Abs(g-b)<50;
        }
        private static bool CyanCircle(Pixels p,int cx,int cy,int diameter) {
            double radius=diameter*.32;int cyan=0;
            for(int n=0;n<12;n++){double angle=n*Math.PI/6;int x=cx+(int)Math.Round(Math.Cos(angle)*radius),y=cy+(int)Math.Round(Math.Sin(angle)*radius);if(Cyan(p,x,y))cyan++;}
            if(cyan<9)return false;
            // Banner text and pale ground can have matching colors. The separate round F
            // button has a short cyan radius; most samples just outside it are background.
            radius=diameter*.66;int outside=0;
            for(int n=0;n<16;n++){double angle=n*Math.PI/8;int x=cx+(int)Math.Round(Math.Cos(angle)*radius),y=cy+(int)Math.Round(Math.Sin(angle)*radius);if(!Cyan(p,x,y))outside++;}
            return outside>=9;
        }
        private InteractionObservation ReadGeneric(Pixels p) {
            var result=new InteractionObservation();if(templates.Count==0){result.Evidence="missing-f-model";return result;}
            // The prompt follows the nearby object, rather than a fixed HUD position. Exclude
            // the skill bar and top UI; the glyph match rejects E/G and the colored banner.
            for(int y=(int)(p.Height*.16);y<(int)(p.Height*.87);y+=3)for(int x=(int)(p.Width*.12);x<(int)(p.Width*.89);x+=3) {
                if(!Cyan(p,x-6,y) || !Cyan(p,x+6,y) || !Cyan(p,x,y-6) || !Cyan(p,x,y+6))continue;
                foreach(var template in templates) {
                    int diameter=template.Width;if(!CyanCircle(p,x,y,diameter))continue;
                    int left=x-diameter/2,top=y-diameter/2;
                    if(template.Score(p,left,top,2)<.60)continue;
                    Point found;double score=template.FindLocal(p,left,top,2,2,out found);
                    if(score>result.Confidence){result.Confidence=score;result.X=(found.X+diameter*.5)/p.Width;result.Y=(found.Y+diameter*.5)/p.Height;}
                }
            }
            result.Visible=result.Confidence>=.83;
            result.Evidence=result.Visible?"cyan-circle-F":"no-matching-F";
            if(!result.Visible){result.X=-1;result.Y=-1;}
            return result;
        }
        private static double Gray(Pixels p,int x,int y) {int q=(y*p.Width+x)*4;return p.Data[q+2]*.299+p.Data[q+1]*.587+p.Data[q]*.114;}
        private static bool PromptArea(Rectangle box,int width,int height) {
            if(box.Left<width*.10 || box.Right>width*.90 || box.Top<height*.16 || box.Bottom>height*.85)return false;
            double l=box.Left/(double)width,r=box.Right/(double)width,t=box.Top/(double)height,b=box.Bottom/(double)height;
            // Quest text, party/chat, rank panels and key-help are not world prompts.
            if(l<.29 && t<.33 || r>.80 && t<.49 || l<.21 && b>.61 || r>.88 && b>.60)return false;
            return true;
        }
        private static double[] Shape(bool[] mask,int stride,Rectangle box) {
            var result=new double[12*16];
            for(int y=0;y<16;y++)for(int x=0;x<12;x++) {
                double sum=0;for(int yy=0;yy<2;yy++)for(int xx=0;xx<2;xx++) {
                    int px=box.Left+(int)((x+(xx+.5)*.5)*box.Width/12),py=box.Top+(int)((y+(yy+.5)*.5)*box.Height/16);
                    if(mask[py*stride+px])sum++;
                }
                result[y*12+x]=sum*.25;
            }
            return result;
        }
        private static double LetterMatch(double[] shape,char letter) {
            double best=0;foreach(var model in keyShapes[letter]) {
                double error=0;for(int i=0;i<model.Length;i++)error+=Math.Abs(shape[i]-model[i]);best=Math.Max(best,1-error/model.Length);
            }
            return best;
        }
        private static Dictionary<char,List<double[]>> BuildKeyShapes() {
            var all=new Dictionary<char,List<double[]>>();
            foreach(char letter in new[]{'F','E','G','P','R','B','I','L','T','H'}) {
                var shapes=new List<double[]>();all.Add(letter,shapes);
                foreach(string face in new[]{"Arial","Segoe UI","Times New Roman"})foreach(int size in new[]{10,12,15,18})foreach(int raster in new[]{1,2})foreach(int phase in raster==1?new[]{0}:new[]{0,1})using(var image=RenderGlyphs(face,size,letter.ToString(),40,40,raster,phase)) {
                  for(int maskMode=0;maskMode<2;maskMode++) {
                    var ink=new bool[1600];int x0=40,y0=40,x1=-1,y1=-1;
                    for(int y=1;y<39;y++)for(int x=1;x<39;x++) {
                        int value=image.GetPixel(x,y).R,low=value;
                        if(maskMode==1)for(int yy=-1;yy<=1;yy++)for(int xx=-1;xx<=1;xx++)low=Math.Min(low,image.GetPixel(x+xx,y+yy).R);
                        bool marked=maskMode==0?value>=100:value>=46 && value-low>=46;
                        if(marked){ink[y*40+x]=true;x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);}
                    }
                    if(x1>=x0)shapes.Add(Shape(ink,40,new Rectangle(x0,y0,x1-x0+1,y1-y0+1)));
                  }
                }
            }
            return all;
        }
        private static List<CaptureTextModel> BuildCaptureText() {
            var result=new List<CaptureTextModel>();
            // These fallback glyphs are not calibrated from a game capture. They
            // cover ordinary Chinese UI fonts and sizes without a hue requirement.
            foreach(string face in new[]{"楷体","宋体","Microsoft YaHei","黑体"})for(int size=9;size<=19;size++)foreach(int raster in new[]{1,2})foreach(int phase in raster==1?new[]{0}:new[]{0,1})foreach(bool typographic in raster==1?new[]{true,false}:new[]{true})using(var image=RenderGlyphs(face,size,"捕捉",64,32,raster,phase,typographic)) {
                int x0=64,y0=32,x1=-1,y1=-1;
                for(int y=0;y<32;y++)for(int x=0;x<64;x++)if(image.GetPixel(x,y).R>=75){x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);}
                if(x1<x0)continue;x0=Math.Max(0,x0-1);y0=Math.Max(0,y0-1);x1=Math.Min(63,x1+1);y1=Math.Min(31,y1+1);
                using(var crop=image.Clone(new Rectangle(x0,y0,x1-x0+1,y1-y0+1),image.PixelFormat))result.Add(new CaptureTextModel(crop));
            }
            return result;
        }
        private static Bitmap RenderGlyphs(string face,int size,string text,int width,int height,int raster,int phase,bool typographic=true) {
            // The game is normally captured at 1920px then reduced to 960px.
            // Hinting before reduction is not equivalent to drawing a half-sized
            // font directly; cover both rasterizations without lowering scores.
            using(var native=new Bitmap(width*raster,height*raster))using(var g=Graphics.FromImage(native))using(var font=new Font(face,size*raster,FontStyle.Regular,GraphicsUnit.Pixel)) {
                g.Clear(Color.Black);g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.DrawString(text,font,Brushes.White,3*raster+phase,3*raster+phase,typographic?StringFormat.GenericTypographic:StringFormat.GenericDefault);
                var image=new Bitmap(width,height);using(var scaled=Graphics.FromImage(image))scaled.DrawImage(native,0,0,width,height);return image;
            }
        }
        private List<KeyCandidate> FindKeys(Pixels p) {
            var result=new List<KeyCandidate>();int width=p.Width,height=p.Height;var gray=new float[width*height];
            int left=(int)(width*.10),right=(int)(width*.90),top=(int)(height*.16),bottom=(int)(height*.85);
            for(int y=top-1;y<=bottom;y++)for(int x=left-1;x<=right;x++)gray[y*width+x]=(float)Gray(p,x,y);
            var lightMask=new bool[gray.Length];var darkMask=new bool[gray.Length];
            for(int y=top;y<bottom;y++)for(int x=left;x<right;x++) {
                int index=y*width+x;float value=gray[index],low=value,high=value;
                for(int yy=-1;yy<=1;yy++)for(int xx=-1;xx<=1;xx++){float neighbor=gray[index+yy*width+xx];low=Math.Min(low,neighbor);high=Math.Max(high,neighbor);}
                lightMask[index]=value>=68 && value-low>=22;darkMask[index]=value<=185 && high-value>=27;
            }
            for(int polarity=0;polarity<2;polarity++) {
                var mask=polarity==0?lightMask:darkMask;
                var visited=new bool[mask.Length];var queue=new Queue<int>();
                for(int y=top;y<bottom;y++)for(int x=left;x<right;x++) {
                    int index=y*width+x;if(!mask[index] || visited[index])continue;
                    int x0=x,x1=x,y0=y,y1=y,count=0;visited[index]=true;queue.Enqueue(index);
                    while(queue.Count>0) {
                        int current=queue.Dequeue(),cx=current%width,cy=current/width;count++;
                        x0=Math.Min(x0,cx);x1=Math.Max(x1,cx);y0=Math.Min(y0,cy);y1=Math.Max(y1,cy);
                        for(int yy=Math.Max(top,cy-1);yy<=Math.Min(bottom-1,cy+1);yy++)for(int xx=Math.Max(left,cx-1);xx<=Math.Min(right-1,cx+1);xx++) {
                            int next=yy*width+xx;if(mask[next] && !visited[next]){visited[next]=true;queue.Enqueue(next);}
                        }
                    }
                    int w=x1-x0+1,h=y1-y0+1;var box=new Rectangle(x0,y0,w,h);
                    if(w<3 || w>17 || h<6 || h>23 || w<h*.30 || w>h*1.05 || count<w*h*.18 || count>w*h*.78 || !PromptArea(box,width,height))continue;
                    double[] shape=Shape(mask,width,box);double f=LetterMatch(shape,'F');
                    foreach(var model in calibratedFShapes){double error=0;for(int k=0;k<model.Length;k++)error+=Math.Abs(shape[k]-model[k]);f=Math.Max(f,1-error/model.Length);}
                    if(f<.84)continue;
                    double rival=0;foreach(char other in new[]{'E','G','P','R','B','I','L','T','H'})rival=Math.Max(rival,LetterMatch(shape,other));
                    if(f<rival+.028)continue;
                    if(result.Exists(k=>Math.Abs(k.Box.X-box.X)<4 && Math.Abs(k.Box.Y-box.Y)<4))continue;
                    result.Add(new KeyCandidate{Box=box,Confidence=f});
                }
            }
            result.Sort((a,b)=>b.Confidence.CompareTo(a.Confidence));
            // A single frame must not stall the controller on a texture-heavy scene.
            if(result.Count>20)result.RemoveRange(20,result.Count-20);
            return result;
        }
        private double TextScore(Pixels p,KeyCandidate key) {
            double best=0;int centerY=key.Box.Y+key.Box.Height/2;
            // "立即捕捉" / "开始捕捉妖灵" are the same action: the word need not
            // start the label. Stay on the F button's row and within one prompt's
            // bounded width; a nearby task line must not authorize this key.
            int labelReach=Math.Min(120,Math.Max(64,key.Box.Height*14));
            foreach(var model in captureTextModels) {
                var template=model.Template;
                if(template.Height<key.Box.Height*.65 || template.Height>key.Box.Height*2.1+3)continue;
                for(int y=centerY-template.Height/2-5;y<=centerY-template.Height/2+5;y++)for(int x=key.Box.Right+3;x<=key.Box.Right+labelReach;x++) {
                    if(!PromptArea(new Rectangle(x,y,template.Width,template.Height),p.Width,p.Height))continue;
                    bool anchored=true;double direction=0;
                    for(int k=0;k<4;k++) {
                        double contrast=Gray(p,x+model.Light[k].X,y+model.Light[k].Y)-Gray(p,x+model.Dark[k].X,y+model.Dark[k].Y);
                        if(k==0)direction=contrast>=0?1:-1;
                        if(contrast*direction<14){anchored=false;break;}
                    }
                    // The coarse score is only a speed filter. Preserve plausible
                    // near misses for evidence even when the final .68 gate rejects.
                    if(!anchored || template.Score(p,x,y,2)*direction<.45)continue;
                    // Capture text can be orange/purple on a white banner: its
                    // luminance polarity is opposite to light text on dark ground.
                    double score=template.Score(p,x,y,1)*direction;
                    if(score>=.68 && (CaptureHalfScore(p,template,x,y,0,template.Width/2)*direction<.60 || CaptureHalfScore(p,template,x,y,template.Width/2,template.Width)*direction<.60))continue;
                    if(score>best)best=score;
                    if(best>=.94)return best;
                }
            }
            return best;
        }
        private static double CaptureHalfScore(Pixels p,ScreenTemplate model,int x,int y,int left,int right) {
            double sumA=0,sumB=0,squareA=0,squareB=0,dot=0;int count=0;
            for(int row=0;row<model.Height;row++)for(int col=left;col<right;col++) {
                double a=Gray(p,x+col,y+row),b=model.Gray[row*model.Width+col];
                sumA+=a;sumB+=b;squareA+=a*a;squareB+=b*b;dot+=a*b;count++;
            }
            double variance=(squareA-sumA*sumA/count)*(squareB-sumB*sumB/count);
            return variance>1?(dot-sumA*sumB/count)/Math.Sqrt(variance):0;
        }
        // This is evidence collection only: an independent F with a compact orange/
        // purple line on its right is worth preserving even if our fallback font
        // differs from the game. Color and layout never authorize Capture on their own.
        private static double ColoredPromptStructure(Pixels p,KeyCandidate key,out string evidence) {
            evidence="none";int centerY=key.Box.Y+key.Box.Height/2;
            int left=key.Box.Right+3,right=Math.Min(p.Width-1,left+120),top=Math.Max(0,centerY-13),bottom=Math.Min(p.Height-1,centerY+13);
            if(left>=right)return 0;int width=right-left+1,height=bottom-top+1;
            var mask=new bool[width*height];int orange=0,purple=0;
            for(int y=0;y<height;y++)for(int x=0;x<width;x++) {
                int at=((top+y)*p.Width+left+x)*4,r=p.Data[at+2],g=p.Data[at+1],b=p.Data[at];
                bool a=r>=125 && g>=65 && r-g>=18 && g-b>=12;
                bool v=r>=95 && b>=130 && r-g>=20 && b-g>=28;
                if(a || v){mask[y*width+x]=true;if(a)orange++;if(v)purple++;}
            }
            if(orange+purple<18)return 0;
            var queue=new Queue<int>();int pixels=0,parts=0,x0=width,x1=-1,y0=height,y1=-1;
            for(int i=0;i<mask.Length;i++) {
                if(!mask[i])continue;mask[i]=false;queue.Enqueue(i);int count=0,l=width,r=-1,t=height,b=-1;
                while(queue.Count>0){int at=queue.Dequeue(),x=at%width,y=at/width;count++;l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=Math.Max(b,y);
                    for(int yy=Math.Max(0,y-1);yy<=Math.Min(height-1,y+1);yy++)for(int xx=Math.Max(0,x-1);xx<=Math.Min(width-1,x+1);xx++){int next=yy*width+xx;if(mask[next]){mask[next]=false;queue.Enqueue(next);}}
                }
                int w=r-l+1,h=b-t+1;
                if(count<3 || w>29 || h>23 || h<2 || count>w*h*.95 || w>h*4)continue;
                pixels+=count;parts++;x0=Math.Min(x0,l);x1=Math.Max(x1,r);y0=Math.Min(y0,t);y1=Math.Max(y1,b);
            }
            int span=x1-x0+1,rows=y1-y0+1;
            if(parts<2 || pixels<18 || span<14 || rows<5 || rows>24 || Math.Abs(top+(y0+y1)*.5-centerY)>7 || pixels>span*rows*.68)return 0;
            evidence="F-right-same-row-"+(purple>orange?"purple":"orange")+"-text-like;parts="+parts+";ink="+pixels;
            return Math.Min(.93,.64+Math.Min(parts,6)*.025+Math.Min(pixels,90)*.001);
        }
        private static bool WhiteButton(Pixels p,KeyCandidate key,out Point center) {
            center=Point.Empty;int guessX=key.Box.X+key.Box.Width/2,guessY=key.Box.Y+key.Box.Height/2;
            // The F glyph alone is not enough: verify its separate filled round key.
            // Cardinal edges and dark corners reject rectangular keycaps and streaks.
            for(int radius=6;radius<=16;radius++)for(int dy=-3;dy<=3;dy++)for(int dx=-3;dx<=3;dx++) {
                int cx=guessX+dx,cy=guessY+dy;if(cx-radius*2<0 || cy-radius*2<0 || cx+radius*2>=p.Width || cy+radius*2>=p.Height)continue;
                int lit=0,cardinal=0,outside=0,corners=0;double mean=0;
                for(int n=0;n<16;n++) {
                    double a=n*Math.PI/8;int x=cx+(int)Math.Round(Math.Cos(a)*radius*.80),y=cy+(int)Math.Round(Math.Sin(a)*radius*.80),at=(y*p.Width+x)*4;
                    int r=p.Data[at+2],g=p.Data[at+1],b=p.Data[at];double value=r*.299+g*.587+b*.114;
                    if(value>=160 && Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b))<=75){lit++;mean+=value;}
                }
                if(lit<13)continue;mean/=lit;
                for(int n=0;n<4;n++) {
                    double a=n*Math.PI/2;int x=cx+(int)Math.Round(Math.Cos(a)*radius*.94),y=cy+(int)Math.Round(Math.Sin(a)*radius*.94);
                    if(Gray(p,x,y)>=mean-35)cardinal++;
                    x=cx+(n<2?-1:1)*(int)Math.Round(radius*.87);y=cy+(n%2==0?-1:1)*(int)Math.Round(radius*.87);
                    if(Gray(p,x,y)<mean-35)corners++;
                }
                if(cardinal<3 || corners<3)continue;
                for(int n=0;n<16;n++){double a=n*Math.PI/8;int x=cx+(int)Math.Round(Math.Cos(a)*radius*1.25),y=cy+(int)Math.Round(Math.Sin(a)*radius*1.25);if(Gray(p,x,y)<mean-35)outside++;}
                if(outside<11)continue;center=new Point(cx,cy);return true;
            }
            return false;
        }
        internal InteractionObservation Read(Pixels p) {
            var generic=ReadGeneric(p);ClassifyLabel(p,generic);if(generic.Kind=="Trade" || generic.Kind=="Offering" || generic.Kind=="Opening")return generic;
            var keys=FindKeys(p);
            // The existing cyan circle is already a validated F. It also permits a
            // dark F whose anti-aliasing was connected to its border in the new path.
            if(generic.Visible)keys.Insert(0,new KeyCandidate{Box=new Rectangle((int)(generic.X*p.Width)-4,(int)(generic.Y*p.Height)-6,8,12),Confidence=generic.Confidence});
            InteractionObservation coloredFallback=null;
            foreach(var key in keys) {
                Point buttonCenter;
                bool button=WhiteButton(p,key,out buttonCenter);
                if(button) {
                    var labeled=new InteractionObservation{Visible=true,Confidence=key.Confidence,X=buttonCenter.X/(double)p.Width,Y=buttonCenter.Y/(double)p.Height,Evidence="white-circle-F"};
                    ClassifyLabel(p,labeled);
                    if(labeled.Kind=="Trade" || labeled.Kind=="Offering" || labeled.Kind=="Opening")return labeled;
                }
                double word=TextScore(p,key);
                string structureEvidence;double structure=ColoredPromptStructure(p,key,out structureEvidence);
                bool select=generic.CaptureKeyConfidence==0 || structure>0 && (generic.CapturePromptStructureConfidence==0 || word>generic.CaptureTextConfidence || structure>generic.CapturePromptStructureConfidence) || generic.CapturePromptStructureConfidence==0 && word>generic.CaptureTextConfidence;
                if(select) {
                    generic.CaptureKeyConfidence=key.Confidence;generic.CaptureTextConfidence=word;
                    generic.CaptureKeyX=(key.Box.X+key.Box.Width*.5)/p.Width;generic.CaptureKeyY=(key.Box.Y+key.Box.Height*.5)/p.Height;
                    generic.CapturePromptStructureConfidence=structure;generic.CapturePromptEvidence=structureEvidence;
                    generic.CaptureCandidate=word>=.45 || structure>0;
                    generic.CaptureRejectReason=structure>0?"F-with-orange-purple-right-label-capture-word-unconfirmed":word>=.45?"F-found-capture-word-below-threshold":"F-found-no-capture-word-on-right-row";
                }
                if(structure>0 && button) {
                    var unclassified=new InteractionObservation{Visible=true,Kind="UnclassifiedColoredF",Confidence=Math.Min(structure,key.Confidence),X=buttonCenter.X/(double)p.Width,Y=buttonCenter.Y/(double)p.Height,
                        CaptureCandidate=true,CaptureKeyConfidence=key.Confidence,CaptureTextConfidence=word,CapturePromptStructureConfidence=structure,CapturePromptEvidence=structureEvidence,
                        CaptureKeyX=buttonCenter.X/(double)p.Width,CaptureKeyY=buttonCenter.Y/(double)p.Height,CaptureRejectReason="white-circle-F-with-colored-label-capture-word-unconfirmed",
                        Evidence="white-circle-F+adjacent-colored-label;action-unclassified"};
                    ClassifyLabel(p,unclassified);if(unclassified.Kind=="Trade" || unclassified.Kind=="Offering" || unclassified.Kind=="Opening")return unclassified;
                    if(coloredFallback==null || unclassified.Confidence>coloredFallback.Confidence)coloredFallback=unclassified;
                }
                if(word<.68)continue;
                var accepted=new InteractionObservation{Visible=true,Confidence=Math.Min(key.Confidence,word),X=(key.Box.X+key.Box.Width*.5)/p.Width,Y=(key.Box.Y+key.Box.Height*.5)/p.Height};
                ClassifyLabel(p,accepted);if(accepted.Kind=="Trade" || accepted.Kind=="Offering" || accepted.Kind=="Opening")return accepted;
                return new InteractionObservation{Visible=true,Kind="Capture",Confidence=accepted.Confidence,X=accepted.X,Y=accepted.Y,
                    CaptureCandidate=true,CaptureKeyConfidence=key.Confidence,CaptureTextConfidence=word,CaptureRejectReason="accepted",
                    CaptureKeyX=accepted.X,CaptureKeyY=accepted.Y,CapturePromptStructureConfidence=structure,CapturePromptEvidence=structureEvidence,
                    Evidence="F+捕捉字形（不限制金/紫颜色） F="+key.Confidence.ToString("0.00")+" text="+word.ToString("0.00")};
            }
            if(coloredFallback!=null)return coloredFallback;
            ClassifyLabel(p,generic);
            return generic;
        }
        private void ClassifyLabel(Pixels p,InteractionObservation cue) {
            trade.Classify(p,cue);offering.Classify(p,cue);
            if(cue.Kind=="Trade" || cue.Kind=="Offering")return;
            opening.Classify(p,cue);if(cue.Kind!="Opening")openingAlternate.Classify(p,cue);
        }
    }
}
