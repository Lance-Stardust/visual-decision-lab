using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;

namespace QijieFarm {
    internal sealed class HudObservation {
        internal bool DeathVisible, ReviveReady, InterruptE, FollowupG, TransformReady;
        internal double ReviveX=-1, ReviveY=-1;
        internal double DeathConfidence, ReviveConfidence, TransformConfidence;
        internal int ReviveExtraLight;
        internal string TransformReason="not-read",TransformModel;
        internal double TransformLightRatio,TransformX=-1,TransformY=-1,TransformRawConfidence;
        internal int TransformExtraLight;
        internal bool TransformCooldownVisible;
        internal bool BattleVisible,BattleEnded;
        internal double BattleConfidence;
        internal string BattleEvidence="none";
        internal double FollowupGConfidence,FollowupGX=-1,FollowupGY=-1;
        internal string FollowupGEvidence="no-white-circle-G";
        internal double InterruptConfidence,InterruptX=-1,InterruptY=-1;
        internal string InterruptEvidence="no-interrupt-cue";
    }

    // Visual checks only. A controller must debounce cues and wait after death before clicking.
    internal sealed class HudVision {
        private sealed class Template {
            internal int Width,Height;
            internal double[] Gray;
            internal double Mean,Norm;
            internal bool[] Light;
            internal string Name;
            internal double[] Blurred;
            internal double BlurMean,BlurNorm;
            internal Template(Bitmap bitmap) {
                Width=bitmap.Width;Height=bitmap.Height;Gray=new double[Width*Height];Light=new bool[Gray.Length];
                for(int y=0;y<Height;y++)for(int x=0;x<Width;x++){int i=y*Width+x;Gray[i]=Luma(bitmap.GetPixel(x,y));Mean+=Gray[i];Light[i]=Gray[i]>95;}
                Mean/=Gray.Length;foreach(double v in Gray)Norm+=(v-Mean)*(v-Mean);Norm=Math.Sqrt(Norm);
                Blurred=new double[Gray.Length];
                for(int y=0;y<Height;y++)for(int x=0;x<Width;x++) {
                    double sum=0;for(int yy=-1;yy<=1;yy++)for(int xx=-1;xx<=1;xx++)sum+=Gray[Math.Max(0,Math.Min(Height-1,y+yy))*Width+Math.Max(0,Math.Min(Width-1,x+xx))];
                    Blurred[y*Width+x]=sum/9;BlurMean+=sum/9;
                }
                BlurMean/=Gray.Length;foreach(double v in Blurred)BlurNorm+=(v-BlurMean)*(v-BlurMean);BlurNorm=Math.Sqrt(BlurNorm);
            }
        }
        private sealed class Match {
            internal int X,Y;
            internal double Score,LightRatio,RawScore;
        }
        private readonly Template deathTitle,reviveLabel,battleEnter,battleExit,transformControl;
        private readonly List<Template> reviveTemplates=new List<Template>(),transformTemplates=new List<Template>();
        private readonly List<Template> transformKeys=new List<Template>();
        private readonly List<double[]> actualFollowupLetters=new List<double[]>();
        private static readonly Dictionary<char,List<double[]>> letters=BuildLetters();
        private static readonly Dictionary<char,List<double[]>> followupLetters=BuildFollowupLetters();
        private static readonly Dictionary<char,List<double[]>> interruptTextLetters=BuildInterruptTextLetters();
        private static readonly List<Template> interruptWords=BuildInterruptWords();
        private sealed class DuanShape {internal Template Image;internal Rectangle Core;}
        private sealed class DuanPart {internal Rectangle Box;internal int Count;}
        private readonly List<DuanShape> duanShapes=new List<DuanShape>();
        private sealed class DigitShape {internal double[] Signature,Core;internal double Aspect;internal int Width,Height;}
        private static readonly List<DigitShape> digits=BuildDigits();
        private static readonly List<DigitShape> controlDigits=BuildDigits(true);
        private static readonly List<DigitShape> brightControlDigits=BuildDigits(true,225);

        internal HudVision():this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models")){}
        internal HudVision(string modelDirectory):this(modelDirectory,true){}
        internal HudVision(string modelDirectory,bool includePortraitTemplates) {
            deathTitle=Load(modelDirectory,"hud-death-title.png");reviveLabel=Load(modelDirectory,"hud-death-label.png");
            battleEnter=Load(modelDirectory,"hud-battle-enter.png");battleExit=Load(modelDirectory,"hud-battle-exit.png");
            LoadMany(modelDirectory,"hud-transform-key*.png",transformKeys);
            using(var control=new Bitmap(21,24))transformControl=new Template(control);
            LoadMany(modelDirectory,"hud-revive-ready*.png",reviveTemplates);
            LoadDuanShapes(modelDirectory);
            if(includePortraitTemplates)LoadMany(modelDirectory,"hud-transform-ready*.png",transformTemplates);
            string followupPath=Path.Combine(modelDirectory,"hud-followup-g.png");
            if(File.Exists(followupPath))try {
                using(var source=new Bitmap(followupPath))using(var canvas=new Bitmap(960,48))using(var graphics=Graphics.FromImage(canvas)) {
                    graphics.Clear(Color.White);graphics.DrawImageUnscaled(source,8,8);var pixels=new Pixels(canvas);
                    var box=FollowupGlyph(pixels,new Rectangle(6,6,Math.Min(50,source.Width+4),Math.Min(40,source.Height+4)),180);
                    if(!box.IsEmpty)actualFollowupLetters.Add(FollowupSignature(pixels,box,190));
                }
            }catch(IOException){}catch(ArgumentException){}
        }
        private static void LoadMany(string directory,string pattern,List<Template> target) {
            if(!Directory.Exists(directory))return;
            foreach(string path in Directory.GetFiles(directory,pattern)) {var template=Load(directory,Path.GetFileName(path));if(template!=null)target.Add(template);}
        }
        private static Template Load(string directory,string name) {
            string path=Path.Combine(directory,name);if(!File.Exists(path))return null;
            try{using(var bitmap=new Bitmap(path))return new Template(bitmap){Name=name};}catch(IOException){return null;}catch(ArgumentException){return null;}
        }
        private static double Luma(Color c){return c.R*.299+c.G*.587+c.B*.114;}
        private static double Gray(Pixels p,int x,int y){int i=(y*p.Width+x)*4;return p.Data[i+2]*.299+p.Data[i+1]*.587+p.Data[i]*.114;}
        private static Match At(Pixels p,Template t,int x,int y) {
            var result=new Match{X=x,Y=y};if(t==null || x<0 || y<0 || x+t.Width>p.Width || y+t.Height>p.Height)return result;
            double sum=0,square=0,dot=0,actualLight=0,expectedLight=0;
            for(int row=0;row<t.Height;row++)for(int col=0;col<t.Width;col++){
                int i=row*t.Width+col;double v=Gray(p,x+col,y+row);sum+=v;square+=v*v;dot+=v*(t.Gray[i]-t.Mean);
                if(t.Light[i]){actualLight+=v;expectedLight+=t.Gray[i];}
            }
            double variance=square-sum*sum/t.Gray.Length;
            result.Score=variance>1 && t.Norm>1?dot/(Math.Sqrt(variance)*t.Norm):0;
            result.LightRatio=expectedLight>1?actualLight/expectedLight:0;return result;
        }
        private static Match Find(Pixels p,Template t,int x,int y,int dx,int dy) {
            var best=new Match();if(t==null)return best;
            for(int row=y-dy;row<=y+dy;row++)for(int col=x-dx;col<=x+dx;col++){
                var candidate=At(p,t,col,row);if(candidate.Score>best.Score)best=candidate;
            }
            return best;
        }
        private static double BlurScore(Pixels p,Template t,int x,int y) {
            if(x<1 || y<1 || x+t.Width>=p.Width || y+t.Height>=p.Height)return 0;
            double sum=0,square=0,dot=0;
            for(int row=0;row<t.Height;row++)for(int col=0;col<t.Width;col++) {
                double value=0;for(int yy=-1;yy<=1;yy++)for(int xx=-1;xx<=1;xx++)value+=Gray(p,x+Math.Max(0,Math.Min(t.Width-1,col+xx)),y+Math.Max(0,Math.Min(t.Height-1,row+yy)));
                value/=9;sum+=value;square+=value*value;dot+=value*(t.Blurred[row*t.Width+col]-t.BlurMean);
            }
            double variance=square-sum*sum/t.Gray.Length;return variance>1 && t.BlurNorm>1?dot/(Math.Sqrt(variance)*t.BlurNorm):0;
        }
        private static Match FindTransform(Pixels p,Template t) {
            var anchor=Find(p,t,273,(int)Math.Round(p.Height*464/540.0),3,10);var best=new Match();
            // Full-window exemplars and client captures can land on different half pixels when
            // reduced to 960 px. Mix coarse portrait structure with the original sharp match.
            for(int y=anchor.Y-1;y<=anchor.Y+1;y++)for(int x=anchor.X-1;x<=anchor.X+1;x++) {
                var current=At(p,t,x,y);current.RawScore=current.Score;current.Score=current.RawScore*.35+BlurScore(p,t,x,y)*.65;
                if(current.Score>best.Score)best=current;
            }return best;
        }
        // Count new bright marks, including digits drawn directly over the existing label. A
        // neighborhood mask would hide such digits when they overlap nearby Chinese strokes.
        private static int ExtraLight(Pixels p,Template t,int x,int y) {
            if(t==null || x<0 || y<0 || x+t.Width>p.Width || y+t.Height>p.Height)return Int32.MaxValue;
            int count=0;
            for(int row=1;row<t.Height-1;row++)for(int col=1;col<t.Width-1;col++) {
                double value=Gray(p,x+col,y+row);if(value<145 || value<t.Gray[row*t.Width+col]+45)continue;
                count++;
            }
            return count;
        }
        internal HudObservation Read(Pixels p) {
            var result=new HudObservation();
            var title=Find(p,deathTitle,758,(int)Math.Round(p.Height*271/540.0),10,12);
            result.DeathConfidence=title.Score;
            if(title.Score>=.80 && title.LightRatio>=.68) {
                int offsetX=title.X-758,offsetY=title.Y-(int)Math.Round(p.Height*271/540.0);
                var label=Find(p,reviveLabel,752+offsetX,(int)Math.Round(p.Height*382/540.0)+offsetY,4,5);
                result.DeathVisible=label.Score>=.72 && label.LightRatio>=.45;
                if(result.DeathVisible) {
                    result.TransformReason="death";
                    result.BattleEvidence="death";
                    int buttonX=label.X-3,buttonY=label.Y-43;
                    result.ReviveX=(buttonX+29)/(double)p.Width;result.ReviveY=(buttonY+28)/(double)p.Height;
                    foreach(var template in reviveTemplates) {
                        var ready=At(p,template,buttonX,buttonY);int extra=ExtraLight(p,template,buttonX,buttonY);
                        if(ready.Score>result.ReviveConfidence){result.ReviveConfidence=ready.Score;result.ReviveExtraLight=extra;}
                        if(ready.Score>=.88 && ready.LightRatio>=.80 && extra<=5)result.ReviveReady=true;
                    }
                    return result;
                }
            }
            ReadBattle(p,result);
            // Portrait icon sits immediately to the left of HP. Brightness is checked separately
            // because normalized correlation also matches the same portrait when it is disabled.
            foreach(var template in transformTemplates) {
                var transform=FindTransform(p,template);
                int extra=ExtraLight(p,template,transform.X,transform.Y);
                bool cooldown=HasCooldownNumber(p,template,transform.X,transform.Y,true) || HasCooldownNumber(p,template,273,(int)Math.Round(p.Height*464/540.0),false);
                // Up to 2% isolated bright-pixel changes are normal when the crop/resampling
                // phase changes. Larger overlays still block, independently of digit recognition.
                bool ready=transform.Score>=.80 && transform.RawScore>=.65 && transform.LightRatio>=.74 && transform.LightRatio<=1.6 && extra<=10 && !cooldown;
                if(transform.Score>result.TransformConfidence) {
                    result.TransformConfidence=transform.Score;result.TransformLightRatio=transform.LightRatio;result.TransformExtraLight=extra;
                    result.TransformReady=ready;
                    result.TransformRawConfidence=transform.RawScore;result.TransformCooldownVisible=cooldown;
                    result.TransformX=(transform.X+template.Width*.5)/p.Width;result.TransformY=(transform.Y+template.Height*.5)/p.Height;result.TransformModel=template.Name;
                    result.TransformReason=cooldown?"cooldown-number":transform.LightRatio<.74?"dim":transform.Score<.80 || transform.RawScore<.65?"portrait-mismatch":transform.LightRatio>1.6?"over-bright":extra>10?"icon-overlay":"ready";
                }
            }
            if(transformTemplates.Count==0)result.TransformReason="missing-model";
            ReadGenericTransform(p,result);
            ReadLetterCues(p,new Rectangle((int)(p.Width*.20),(int)(p.Height*.18),(int)(p.Width*.60),(int)(p.Height*.64)),result);
            if(!result.InterruptE)ReadInterruptText(p,result);
            if(!result.InterruptE)ReadDuanCue(p,result);
            ReadWhiteCircleG(p,new Rectangle((int)(p.Width*.06),(int)(p.Height*.14),(int)(p.Width*.88),(int)(p.Height*.72)),result,actualFollowupLetters);
            return result;
        }

        private void ReadGenericTransform(Pixels p,HudObservation result) {
            // Existing exact portraits retain their stricter overlay checks. An unfamiliar
            // portrait is evaluated from the fixed control, rather than rejected by identity.
            if(result.TransformReady || transformKeys.Count==0)return;
            // New bright pixels relative to a different portrait are not cooldown evidence.
            // Retain reference-based rejection only while the old portrait is still similar;
            // otherwise the control's independent numeral/overlay check below decides.
            if(result.TransformCooldownVisible && result.TransformConfidence>=.65)return;
            if(result.TransformConfidence>=.80 && result.TransformReason!="portrait-mismatch" && result.TransformReason!="missing-model")return;
            var key=new Match();foreach(var template in transformKeys){var candidate=Find(p,template,277,(int)Math.Round(p.Height*489/540.0),3,10);if(candidate.Score>key.Score)key=candidate;}
            if(key.Score<.80 || key.LightRatio<.65)return;
            // The nearby player-health HUD must also exist; a matching glyph in a menu or
            // scene texture alone cannot make the fixed transform slot actionable.
            if(Vision.ReadHealthAligned(p,new Region(.317,.901,.158,.012))<0)return;
            int x=key.X-4,y=key.Y-25;
            if(x<0 || y<0 || x+21>p.Width || y+24>p.Height)return;
            double sum=0,square=0;int bright=0,dark=0,total=0;var values=new List<double>();
            for(int row=y+1;row<y+23;row++)for(int col=x+1;col<x+20;col++) {
                double value=Gray(p,col,row);sum+=value;square+=value*value;total++;values.Add(value);if(value>=100)bright++;if(value<60)dark++;
            }
            double mean=sum/total,contrast=Math.Sqrt(Math.Max(0,square/total-mean*mean));values.Sort();double upper=values[(int)(values.Count*.85)];
            bool lit=mean>=65 && upper>=90 && bright>=total*.10 && contrast>=18;
            // Dark overlays support the normal digit detector. A crisp white numeral also
            // vetoes readiness independently when a radial cooldown mask is almost clear.
            bool cooldown=dark>=total*.35 && HasCooldownNumber(p,transformControl,x,y,false,controlDigits)
                || HasCooldownNumber(p,transformControl,x,y,false,brightControlDigits,225,true)
                || HasBrightCooldownCore(p,x,y) || !lit && HasDimCooldownPair(p,x,y);
            result.TransformModel="fixed-control-no-portrait";result.TransformRawConfidence=key.Score;
            result.TransformConfidence=Math.Min(key.Score,Math.Min(1,.60+contrast/120));
            result.TransformLightRatio=mean/100;result.TransformExtraLight=0;
            result.TransformX=(x+10.5)/p.Width;result.TransformY=(y+12.0)/p.Height;
            result.TransformCooldownVisible=cooldown;result.TransformReady=lit && !cooldown;
            result.TransformReason=cooldown?"cooldown-number":lit?"ready-generic":"generic-icon-dim";
        }

        private void ReadBattle(Pixels p,HudObservation result) {
            if(battleEnter==null || battleExit==null){result.BattleEvidence="missing-battle-model";return;}
            int y=(int)Math.Round(p.Height*56/540.0);
            var enter=Find(p,battleEnter,444,y,5,6);var leave=Find(p,battleExit,444,y,5,6);
            double enteringPrefix=PrefixScore(p,battleEnter,enter.X,enter.Y),leavingAtEnter=PrefixScore(p,battleExit,enter.X,enter.Y);
            double leavingPrefix=PrefixScore(p,battleExit,leave.X,leave.Y),enteringAtLeave=PrefixScore(p,battleEnter,leave.X,leave.Y);
            bool entering=enter.Score>=.78 && enter.LightRatio>=.62 && enteringPrefix>=.76 && enteringPrefix-leavingAtEnter>=.10;
            bool leaving=leave.Score>=.78 && leave.LightRatio>=.62 && leavingPrefix>=.76 && leavingPrefix-enteringAtLeave>=.10;
            // "进入战斗" and "退出战斗" share their last two glyphs. Match the distinct prefix
            // independently; nearby enemy bars, damage text, cooldowns and attack effects are
            // deliberately insufficient. A leave cue always wins if evidence is ambiguous.
            if(leaving){result.BattleEnded=true;result.BattleEvidence="exit-toast";result.BattleConfidence=Math.Min(leave.Score,leavingPrefix);return;}
            if(entering){result.BattleVisible=true;result.BattleEvidence="enter-toast";result.BattleConfidence=Math.Min(enter.Score,enteringPrefix);}
            // This observation is frame-local. It grants no persistent combat state or timeout.
        }
        private static double PrefixScore(Pixels p,Template template,int x,int y) {
            int width=Math.Min(36,template.Width);if(x<0 || y<0 || x+width>p.Width || y+template.Height>p.Height)return 0;
            double leftMean=0,rightMean=0,leftSquare=0,rightSquare=0,dot=0;int count=width*template.Height;
            for(int row=0;row<template.Height;row++)for(int col=0;col<width;col++){
                double expected=template.Gray[row*template.Width+col],actual=Gray(p,x+col,y+row);
                leftMean+=expected;rightMean+=actual;leftSquare+=expected*expected;rightSquare+=actual*actual;dot+=expected*actual;
            }
            double variance=(leftSquare-leftMean*leftMean/count)*(rightSquare-rightMean*rightMean/count);
            return variance>1?(dot-leftMean*rightMean/count)/Math.Sqrt(variance):0;
        }

        private static bool HasCooldownNumber(Pixels p,Template reference,int x,int y,bool requireChanged) {return HasCooldownNumber(p,reference,x,y,requireChanged,digits);}
        private static bool HasCooldownNumber(Pixels p,Template reference,int x,int y,bool requireChanged,List<DigitShape> digitShapes) {return HasCooldownNumber(p,reference,x,y,requireChanged,digitShapes,145,false);}
        private static bool HasCooldownNumber(Pixels p,Template reference,int x,int y,bool requireChanged,List<DigitShape> digitShapes,int maskThreshold,bool brightOnly) {
            Rectangle area=Rectangle.Intersect(new Rectangle(x+2,y+4,reference.Width-4,reference.Height-5),new Rectangle(0,0,p.Width,p.Height));
            if(area.Width<8 || area.Height<8)return false;
            var mask=new bool[area.Width*area.Height];var queue=new Queue<int>();var numerals=new List<Rectangle>();
            for(int row=0;row<area.Height;row++)for(int col=0;col<area.Width;col++) {
                var c=p.At(area.X+col,area.Y+row);mask[row*area.Width+col]=Luma(c)>maskThreshold && Math.Max(c.R,Math.Max(c.G,c.B))-Math.Min(c.R,Math.Min(c.G,c.B))<65;
            }
            for(int row=0;row<area.Height;row++)for(int col=0;col<area.Width;col++) {
                int index=row*area.Width+col;if(!mask[index])continue;mask[index]=false;queue.Enqueue(index);
                int left=col,right=col,top=row,bottom=row,count=0,changed=0;double peak=0;
                while(queue.Count>0) {
                    int cell=queue.Dequeue(),cx=cell%area.Width,cy=cell/area.Width;count++;left=Math.Min(left,cx);right=Math.Max(right,cx);top=Math.Min(top,cy);bottom=Math.Max(bottom,cy);peak=Math.Max(peak,Gray(p,area.X+cx,area.Y+cy));
                    int tx=area.X+cx-x,ty=area.Y+cy-y;if(Gray(p,area.X+cx,area.Y+cy)>reference.Gray[ty*reference.Width+tx]+35)changed++;
                    for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++) {
                        int nx=cx+dx,ny=cy+dy;if(nx<0 || ny<0 || nx>=area.Width || ny>=area.Height)continue;int next=ny*area.Width+nx;
                        if(mask[next]){mask[next]=false;queue.Enqueue(next);}
                    }
                }
                int width=right-left+1,height=bottom-top+1;
                if(height<5 || height>13 || width<2 || width>11 || width>height*1.05 || count<5 || requireChanged && changed<Math.Max(2,count*.22))continue;
                Rectangle box=new Rectangle(area.X+left,area.Y+top,width,height);
                if(Math.Abs(box.Y+box.Height*.5-(y+reference.Height*.50))>reference.Height*.24)continue;
                double[] shape=BrightSignature(p,box,brightOnly);double best=0;
                foreach(var digit in digitShapes) {
                    if(Math.Abs(digit.Aspect-width/(double)height)>.30)continue;
                    double error=0;for(int i=0;i<shape.Length;i++)error+=Math.Abs(shape[i]-digit.Signature[i]);best=Math.Max(best,1-error/shape.Length);
                }
                // A high-white glyph matching the actual numeral font is strong evidence
                // even after the radial/dim cooldown mask has mostly cleared. Its tighter
                // score and peak brightness distinguish it from pale portrait decoration.
                if(brightOnly){if(best>=.88 && peak>=235 && count>=box.Width*box.Height*.22)return true;continue;}
                if(best>=.80 && requireChanged)return true;
                if(best>=.80 && DarkBackdrop(p,box)>=.72)return true;
                if(best>=.78)numerals.Add(box);
            }
            // Two aligned numeral glyphs do not need a portrait reference; the dark cooldown
            // overlay can remove enough portrait detail to make its best template drift away.
            for(int i=0;i<numerals.Count;i++)for(int j=i+1;j<numerals.Count;j++) {
                Rectangle a=numerals[i],b=numerals[j];int gap=Math.Max(a.Left,b.Left)-Math.Min(a.Right,b.Right);
                if(Math.Abs(a.Top-b.Top)<=2 && Math.Abs(a.Height-b.Height)<=3 && gap>=0 && gap<=5)return true;
            }
            return false;
        }
        private static bool HasBrightCooldownCore(Pixels p,int x,int y) {
            // Anti-aliased digits such as 5 can split into separate white components. Match
            // the whole glyph core as well, with both occupied and empty pixels checked.
            foreach(var digit in brightControlDigits) {
                if(digit.Width<2 || digit.Width>11 || digit.Height<5 || digit.Height>13)continue;
                for(int top=y+5;top<=y+16-digit.Height/2;top++)for(int left=x+2;left<=x+19-digit.Width;left++) {
                    int expected=0,actual=0,shared=0;double peak=0;
                    for(int row=0;row<digit.Height;row++)for(int col=0;col<digit.Width;col++) {
                        var c=p.At(left+col,top+row);double value=Luma(c);bool light=value>235 && Math.Max(c.R,Math.Max(c.G,c.B))-Math.Min(c.R,Math.Min(c.G,c.B))<45;
                        bool core=digit.Core[row*digit.Width+col]>.33;
                        if(core)expected++;if(light)actual++;if(light && core)shared++;peak=Math.Max(peak,value);
                    }
                    if(expected>=7 && peak>=245 && shared>=expected*.90 && shared>=actual*.90)return true;
                }
            }return false;
        }
        private static double DarkBackdrop(Pixels p,Rectangle box) {
            box.Inflate(1,1);int dark=0,background=0;
            for(int y=box.Top;y<box.Bottom;y++)for(int x=box.Left;x<box.Right;x++) {
                double value=Gray(p,x,y);if(value>145)continue;background++;if(value<100)dark++;
            }return background>0?dark/(double)background:0;
        }
        private static bool HasDimCooldownPair(Pixels p,int x,int y) {
            // Real "33" at 960px has disconnected anti-aliased strokes. The icon
            // is already dim/unavailable; this refines its diagnostic reason only.
            // Project both complete numerals instead of requiring connected ink.
            Rectangle area=new Rectangle(x+2,y+4,17,19);
            for(int split=area.Left+4;split<=area.Right-4;split++) {
                var boxes=new Rectangle[2];bool valid=true;
                for(int half=0;half<2;half++) {
                    int left=area.Right,right=-1,top=area.Bottom,bottom=-1,count=0;
                    for(int yy=area.Top;yy<area.Bottom;yy++)for(int xx=half==0?area.Left:split;xx<(half==0?split:area.Right);xx++) {
                        var c=p.At(xx,yy);if(Luma(c)<=145 || Math.Max(c.R,Math.Max(c.G,c.B))-Math.Min(c.R,Math.Min(c.G,c.B))>=65)continue;
                        left=Math.Min(left,xx);right=Math.Max(right,xx);top=Math.Min(top,yy);bottom=Math.Max(bottom,yy);count++;
                    }
                    int width=right-left+1,height=bottom-top+1;
                    if(count<5 || width<2 || width>10 || height<5 || height>13 || width>height*1.05){valid=false;break;}
                    boxes[half]=new Rectangle(left,top,width,height);var shape=BrightSignature(p,boxes[half]);double best=0;
                    foreach(var digit in controlDigits)if(Math.Abs(digit.Aspect-width/(double)height)<=.30)best=Math.Max(best,FollowupShapeScore(shape,digit.Signature));
                    if(best<.78){valid=false;break;}
                }
                if(valid && Math.Abs(boxes[0].Top-boxes[1].Top)<=2 && Math.Abs(boxes[0].Height-boxes[1].Height)<=2 && boxes[1].Left-boxes[0].Right<=4 && DarkBackdrop(p,Rectangle.Union(boxes[0],boxes[1]))>=.80)return true;
            }
            return false;
        }
        private static double[] BrightSignature(Pixels p,Rectangle box) {return BrightSignature(p,box,false);}
        private static double[] BrightSignature(Pixels p,Rectangle box,bool brightOnly) {
            var result=new double[12*16];
            for(int y=0;y<16;y++)for(int x=0;x<12;x++) {
                double sum=0;for(int yy=0;yy<2;yy++)for(int xx=0;xx<2;xx++)sum+=Math.Max(0,Math.Min(1,(Gray(p,box.X+(int)((x+(xx+.5)*.5)*box.Width/12),box.Y+(int)((y+(yy+.5)*.5)*box.Height/16))-(brightOnly?225:90))/(brightOnly?30:110)));
                result[y*12+x]=sum*.25;
            }return result;
        }
        private static List<DigitShape> BuildDigits() {return BuildDigits(false);}
        private static List<DigitShape> BuildDigits(bool includeBold) {return BuildDigits(includeBold,145);}
        private static List<DigitShape> BuildDigits(bool includeBold,int threshold) {
            var result=new List<DigitShape>();
            foreach(char number in "0123456789")foreach(string face in new[]{"Arial","Segoe UI","Tahoma"})foreach(int size in includeBold?new[]{10,11,12,14}:new[]{10,12,14})foreach(var style in includeBold?new[]{FontStyle.Regular,FontStyle.Bold}:new[]{FontStyle.Regular}) {
                using(var bitmap=new Bitmap(32,28))using(var graphics=Graphics.FromImage(bitmap))using(var font=new Font(face,size,style,GraphicsUnit.Pixel)) {
                    graphics.Clear(Color.Black);graphics.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;graphics.DrawString(number.ToString(),font,Brushes.White,2,2,StringFormat.GenericTypographic);
                    int left=32,right=-1,top=28,bottom=-1;
                    for(int y=0;y<28;y++)for(int x=0;x<32;x++)if(Luma(bitmap.GetPixel(x,y))>threshold){left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);}
                    if(right<left)continue;int width=right-left+1,height=bottom-top+1;var signature=new double[12*16];
                    for(int y=0;y<16;y++)for(int x=0;x<12;x++){
                        double sum=0;for(int yy=0;yy<2;yy++)for(int xx=0;xx<2;xx++)sum+=Math.Max(0,Math.Min(1,(Luma(bitmap.GetPixel(left+(int)((x+(xx+.5)*.5)*width/12),top+(int)((y+(yy+.5)*.5)*height/16)))-(threshold>145?225:90))/(threshold>145?30:110)));
                        signature[y*12+x]=sum*.25;
                    }
                    var core=new double[width*height];for(int row=0;row<height;row++)for(int col=0;col<width;col++)core[row*width+col]=Math.Max(0,Math.Min(1,(Luma(bitmap.GetPixel(left+col,top+row))-225)/30));
                    result.Add(new DigitShape{Signature=signature,Aspect=width/(double)height,Width=width,Height=height,Core=core});
                }
            }return result;
        }

        internal static bool IsCue(Pixels p,Region region,char letter) {
            var result=new HudObservation();Rectangle box=p.Rect(region);box.Inflate(5,5);ReadLetterCues(p,box,result);
            if(letter=='G')ReadWhiteCircleG(p,box,result,null);
            return letter=='E'?result.InterruptE:letter=='G' && result.FollowupG;
        }
        // A real combat frame supplies this game's large calligraphic “断”. Match
        // its two halves at several UI sizes, independently of the tiny E label
        // below it. Gold/white color alone never authorizes an interrupt.
        private static bool DuanInk(int r,int g,int b) {return r>=200 && g>=176 && r>=g*.97 && g>=b*.95;}
        private static List<DuanPart> DuanParts(bool[] ink,int width,int height,Rectangle area) {
            var result=new List<DuanPart>();var queue=new Queue<int>();
            for(int y=area.Top;y<area.Bottom;y++)for(int x=area.Left;x<area.Right;x++) {
                int index=y*width+x;if(!ink[index])continue;ink[index]=false;queue.Enqueue(index);
                int left=x,right=x,top=y,bottom=y,count=0;
                while(queue.Count>0) {
                    int i=queue.Dequeue(),cx=i%width,cy=i/width;count++;
                    left=Math.Min(left,cx);right=Math.Max(right,cx);top=Math.Min(top,cy);bottom=Math.Max(bottom,cy);
                    for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++) {
                        int xx=cx+dx,yy=cy+dy;if(xx<area.Left || xx>=area.Right || yy<area.Top || yy>=area.Bottom)continue;
                        int n=yy*width+xx;if(ink[n]){ink[n]=false;queue.Enqueue(n);}
                    }
                }
                if(count>=40)result.Add(new DuanPart{Box=new Rectangle(left,top,right-left+1,bottom-top+1),Count=count});
            }
            result.Sort((a,b)=>b.Count.CompareTo(a.Count));return result;
        }
        private void LoadDuanShapes(string directory) {
            string path=Path.Combine(directory,"hud-interrupt-duan.png");if(!File.Exists(path))return;
            try {using(var source=new Bitmap(path))for(int height=30;height<=90;height+=2) {
                using(var scaled=new Bitmap(Math.Max(1,(int)Math.Round(source.Width*height/(double)source.Height)),height)) {
                    using(var g=Graphics.FromImage(scaled))g.DrawImage(source,0,0,scaled.Width,scaled.Height);
                    var ink=new bool[scaled.Width*scaled.Height];
                    for(int y=0;y<scaled.Height;y++)for(int x=0;x<scaled.Width;x++){Color c=scaled.GetPixel(x,y);ink[y*scaled.Width+x]=DuanInk(c.R,c.G,c.B);}
                    var parts=DuanParts(ink,scaled.Width,scaled.Height,new Rectangle(0,0,scaled.Width,scaled.Height));
                    if(parts.Count>0)duanShapes.Add(new DuanShape{Image=new Template(scaled),Core=parts[0].Box});
                }
            }}catch(IOException){}catch(ArgumentException){}
        }
        private static double DuanHalfScore(Pixels p,Template shape,int x,int y,int half) {
            double ea=0,aa=0,ee=0,aSum=0,eSum=0;int count=0;
            for(int row=0;row<shape.Height;row++)for(int col=half*shape.Width/2;col<(half+1)*shape.Width/2;col++) {
                double a=Gray(p,x+col,y+row),e=shape.Gray[row*shape.Width+col];count++;ea+=e*a;aa+=a*a;ee+=e*e;aSum+=a;eSum+=e;
            }
            double variance=(aa-aSum*aSum/count)*(ee-eSum*eSum/count);
            return variance>1?(ea-aSum*eSum/count)/Math.Sqrt(variance):0;
        }
        private void ReadDuanCue(Pixels p,HudObservation result) {
            if(duanShapes.Count==0)return;
            var area=new Rectangle((int)(p.Width*.16),(int)(p.Height*.15),(int)(p.Width*.70),(int)(p.Height*.65));
            var ink=new bool[p.Width*p.Height];
            for(int y=area.Top;y<area.Bottom;y++)for(int x=area.Left;x<area.Right;x++) {
                int i=(y*p.Width+x)*4;ink[y*p.Width+x]=DuanInk(p.Data[i+2],p.Data[i+1],p.Data[i]);
            }
            var parts=DuanParts(ink,p.Width,p.Height,area);int checkedParts=0;
            foreach(var part in parts) {
                Rectangle b=part.Box;
                if(b.Height<24 || b.Height>80 || b.Width<b.Height*.68 || b.Width>b.Height*1.35 || part.Count<b.Width*b.Height*.20 || part.Count>b.Width*b.Height*.85)continue;
                if(!WorldNameRegion.Allows(b.X,b.Y,b.Width,b.Height,p.Width,p.Height))continue;
                if(checkedParts++>=12)break;
                foreach(var shape in duanShapes) {
                    if(Math.Abs(shape.Core.Height-b.Height)>2 || Math.Abs(shape.Core.Width-b.Width)>3)continue;
                    int anchorX=b.X-shape.Core.X,anchorY=b.Y-shape.Core.Y;
                    for(int y=anchorY-2;y<=anchorY+2;y++)for(int x=anchorX-2;x<=anchorX+2;x++) {
                        if(x<1 || y<1 || x+shape.Image.Width>=p.Width || y+shape.Image.Height>=p.Height)continue;
                        var match=At(p,shape.Image,x,y);if(match.Score<.82 || match.LightRatio<.75 || match.LightRatio>1.35)continue;
                        double left=DuanHalfScore(p,shape.Image,x,y,0),right=DuanHalfScore(p,shape.Image,x,y,1);
                        if(Math.Min(left,right)<.74)continue;
                        result.InterruptE=true;result.InterruptConfidence=Math.Min(match.Score,Math.Min(left,right));
                        result.InterruptX=(b.X+b.Width*.5)/p.Width;result.InterruptY=(b.Y+b.Height*.5)/p.Height;
                        result.InterruptEvidence="large-duan-glyph";return;
                    }
                }
            }
        }
        private static bool InterruptTextInk(Pixels p,int x,int y) {
            int i=(y*p.Width+x)*4,r=p.Data[i+2],g=p.Data[i+1],b=p.Data[i];
            if(r<135 || g<115 || b<65 || Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b))>90 && !(r>g && g>r*.58 && g>b*1.12))return false;
            double value=Gray(p,x,y),minimum=value;
            for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)minimum=Math.Min(minimum,Gray(p,x+dx,y+dy));
            return value-minimum>=18;
        }
        private static double[] InterruptInkSignature(bool[] ink,int stride,Rectangle box) {
            var values=new double[12*16];
            for(int y=0;y<16;y++)for(int x=0;x<12;x++)for(int dy=0;dy<2;dy++)for(int dx=0;dx<2;dx++) {
                int px=box.X+(int)((x+(dx+.5)*.5)*box.Width/12),py=box.Y+(int)((y+(dy+.5)*.5)*box.Height/16);
                if(ink[py*stride+px])values[y*12+x]+=.25;
            }
            return values;
        }
        private static Dictionary<char,List<double[]>> BuildInterruptTextLetters() {
            var all=new Dictionary<char,List<double[]>>();
            foreach(char letter in new[]{'E','F','G','C','O','B','P','R','S','6','8'}) {
                var shapes=new List<double[]>();all.Add(letter,shapes);
                foreach(string face in new[]{"Arial","Segoe UI","Times New Roman","Microsoft YaHei","SimHei","SimSun","KaiTi"})foreach(FontStyle style in new[]{FontStyle.Regular,FontStyle.Bold})foreach(int size in new[]{10,12,14,16,18})
                using(var image=new Bitmap(960,40))using(var g=Graphics.FromImage(image))using(var font=new Font(face,size,style,GraphicsUnit.Pixel)) {
                    g.Clear(Color.Black);g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.DrawString(letter.ToString(),font,Brushes.White,4,4,StringFormat.GenericTypographic);
                    var p=new Pixels(image);var ink=new bool[p.Width*p.Height];int left=40,top=40,right=-1,bottom=-1;
                    for(int y=1;y<32;y++)for(int x=1;x<32;x++)if(InterruptTextInk(p,x,y)){ink[y*p.Width+x]=true;left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);}
                    if(right>=left)shapes.Add(InterruptInkSignature(ink,p.Width,new Rectangle(left,top,right-left+1,bottom-top+1)));
                }
            }
            return all;
        }
        private static List<Template> BuildInterruptWords() {
            var words=new List<Template>();
            // Until a live text prompt is available, use literal Chinese glyphs in
            // several installed fonts. These are layout/shape models, not evidence
            // that the game's exact interrupt lettering has already been captured.
            foreach(string face in new[]{"Microsoft YaHei","SimHei","SimSun","KaiTi"})foreach(FontStyle style in new[]{FontStyle.Regular,FontStyle.Bold})foreach(int size in new[]{10,12,14,16,18})
            using(var image=new Bitmap(70,36))using(var g=Graphics.FromImage(image))using(var font=new Font(face,size,style,GraphicsUnit.Pixel)) {
                g.Clear(Color.Black);g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.DrawString("打断",font,Brushes.White,4,4,StringFormat.GenericTypographic);
                int left=image.Width,top=image.Height,right=-1,bottom=-1;
                for(int y=1;y<image.Height-1;y++)for(int x=1;x<image.Width-1;x++)if(Luma(image.GetPixel(x,y))>65){left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);bottom=Math.Max(bottom,y);}
                if(right<left)continue;
                using(var crop=image.Clone(new Rectangle(left-1,top-1,right-left+3,bottom-top+3),image.PixelFormat))words.Add(new Template(crop){Name=face+"-"+style+"-"+size});
            }
            return words;
        }
        private static double InterruptTextLetterScore(double[] observed,char letter) {
            double best=0;foreach(var shape in interruptTextLetters[letter])best=Math.Max(best,FollowupShapeScore(observed,shape));return best;
        }
        private static double InterruptWordScore(Pixels p,Template word,int x,int y) {
            if(x<1 || y<1 || x+word.Width>=p.Width || y+word.Height>=p.Height)return 0;
            double minimum=1;
            for(int half=0;half<2;half++) {
                double ea=0,aa=0,ee=0,actual=0,expected=0,light=0,dark=0;int n=0,nl=0,nd=0;
                for(int row=0;row<word.Height;row++)for(int col=word.Width*half/2;col<word.Width*(half+1)/2;col++) {
                    double e=word.Gray[row*word.Width+col],a=Gray(p,x+col,y+row);n++;ea+=e*a;aa+=a*a;ee+=e*e;actual+=a;expected+=e;
                    if(e>=145){light+=a;nl++;}else if(e<25){dark+=a;nd++;}
                }
                if(nl<5 || nd<5 || light/nl-dark/nd<20)return 0;
                double denominator=(aa-actual*actual/n)*(ee-expected*expected/n);
                double score=denominator>1?(ea-actual*expected/n)/Math.Sqrt(denominator):0;
                minimum=Math.Min(minimum,score);
            }
            return minimum;
        }
        private static void ReadInterruptText(Pixels p,HudObservation result) {
            var area=new Rectangle((int)(p.Width*.16),(int)(p.Height*.17),(int)(p.Width*.70),(int)(p.Height*.63));
            var ink=new bool[p.Width*p.Height];var used=new bool[ink.Length];var queue=new Queue<int>();
            for(int y=area.Top;y<area.Bottom;y++)for(int x=area.Left;x<area.Right;x++)if(WorldNameRegion.Allows(x,y,1,1,p.Width,p.Height))ink[y*p.Width+x]=InterruptTextInk(p,x,y);
            var candidates=new List<Tuple<Rectangle,double>>();
            for(int y=area.Top;y<area.Bottom;y++)for(int x=area.Left;x<area.Right;x++) {
                int index=y*p.Width+x;if(!ink[index] || used[index])continue;
                used[index]=true;queue.Enqueue(index);int left=x,right=x,top=y,bottom=y,count=0;
                while(queue.Count>0) {
                    int next=queue.Dequeue(),cx=next%p.Width,cy=next/p.Width;count++;
                    left=Math.Min(left,cx);right=Math.Max(right,cx);top=Math.Min(top,cy);bottom=Math.Max(bottom,cy);
                    for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++) {
                        int xx=cx+dx,yy=cy+dy;if(xx<area.Left || xx>=area.Right || yy<area.Top || yy>=area.Bottom)continue;
                        int n=yy*p.Width+xx;if(ink[n] && !used[n]){used[n]=true;queue.Enqueue(n);}
                    }
                }
                int width=right-left+1,height=bottom-top+1;
                if(height<6 || height>20 || width<3 || width>16 || width>height*.95 || count<9 || count>width*height*.86)continue;
                var box=new Rectangle(left,top,width,height);var signature=InterruptInkSignature(ink,p.Width,box);
                double e=InterruptTextLetterScore(signature,'E');if(e<.84)continue;
                double other=0;foreach(char letter in new[]{'F','G','C','O','B','P','R','S','6','8'})other=Math.Max(other,InterruptTextLetterScore(signature,letter));
                if(e<other+.025)continue;
                candidates.Add(Tuple.Create(box,e));
            }
            candidates.Sort((a,b)=>b.Item2.CompareTo(a.Item2));
            // Dense ice/grass and repeated text can produce many E-shaped pieces.
            // Bound the costly adjacent-word search to the strongest twelve in
            // this frame; never let a texture flood extend one vision tick.
            for(int candidateIndex=0;candidateIndex<Math.Min(12,candidates.Count);candidateIndex++) {
                var candidate=candidates[candidateIndex];
                Rectangle letter=candidate.Item1;double best=0;Rectangle wordBox=Rectangle.Empty;
                foreach(var word in interruptWords) {
                    if(word.Height<letter.Height*.85 || word.Height>letter.Height*1.7+2)continue;
                    int center=(int)Math.Round(letter.Y+letter.Height*.5-word.Height*.5);
                    foreach(int side in new[]{-1,1})for(int gap=0;gap<=20;gap++)for(int y=center-3;y<=center+3;y++) {
                        int x=side<0?letter.Left-gap-word.Width:letter.Right+gap;
                        if(!WorldNameRegion.Allows(x,y,word.Width,word.Height,p.Width,p.Height))continue;
                        double score=InterruptWordScore(p,word,x,y);
                        if(score>best){best=score;wordBox=new Rectangle(x,y,word.Width,word.Height);}
                    }
                }
                if(best<.73)continue;
                result.InterruptE=true;result.InterruptConfidence=Math.Min(candidate.Item2,best);
                result.InterruptX=(letter.X+letter.Width*.5)/p.Width;result.InterruptY=(letter.Y+letter.Height*.5)/p.Height;
                result.InterruptEvidence=wordBox.Right<=letter.Left?"interrupt-text-打断-E":"interrupt-text-E-打断";
                return;
            }
        }
        private static bool LightPixel(Pixels p,int x,int y) {
            int i=(y*p.Width+x)*4,r=p.Data[i+2],g=p.Data[i+1],b=p.Data[i];return r>165 && g>155 && b>145 && Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b))<65;
        }
        private static void ReadWhiteCircleG(Pixels p,Rectangle area,HudObservation result,List<double[]> actualShapes) {
            // Actual game G text is small and antialiased: a fixed <100 black-pixel
            // cutoff removes its upper curve. Read the glyph relative to its white disk,
            // independently of E's existing interrupt detector and of combat/HP state.
            area=Rectangle.Intersect(area,new Rectangle(1,1,p.Width-2,p.Height-2));
            var mask=new bool[p.Width*p.Height];var queue=new Queue<int>();
            for(int y=area.Top;y<area.Bottom;y++)for(int x=area.Left;x<area.Right;x++)mask[y*p.Width+x]=LightPixel(p,x,y);
            for(int y=area.Top;y<area.Bottom;y++)for(int x=area.Left;x<area.Right;x++) {
                int index=y*p.Width+x;if(!mask[index])continue;
                mask[index]=false;queue.Enqueue(index);int count=0,x0=x,x1=x,y0=y,y1=y;double lightSum=0;
                while(queue.Count>0) {
                    int cell=queue.Dequeue(),cx=cell%p.Width,cy=cell/p.Width;count++;lightSum+=Gray(p,cx,cy);
                    x0=Math.Min(x0,cx);x1=Math.Max(x1,cx);y0=Math.Min(y0,cy);y1=Math.Max(y1,cy);
                    for(int direction=0;direction<4;direction++) {
                        int neighbor=direction==0?cell-1:direction==1?cell+1:direction==2?cell-p.Width:cell+p.Width;
                        int nx=neighbor%p.Width,ny=neighbor/p.Width;
                        if(nx<area.Left || nx>=area.Right || ny<area.Top || ny>=area.Bottom || !mask[neighbor])continue;
                        mask[neighbor]=false;queue.Enqueue(neighbor);
                    }
                }
                int width=x1-x0+1,height=y1-y0+1;
                if(width<14 || height<14 || width>58 || height>58 || width<height*.78 || width>height*1.28 || count<width*height*.40 || count>width*height*.87)continue;
                double centerX=(x0+x1)*.5,centerY=(y0+y1)*.5,radius=(width+height)*.25;
                int rim=0,darkRing=0;
                for(int i=0;i<24;i++) {
                    double a=i*Math.PI/12;bool dark=false;
                    int px=(int)Math.Round(centerX+Math.Cos(a)*radius*.78),py=(int)Math.Round(centerY+Math.Sin(a)*radius*.78);
                    if(LightPixel(p,px,py))rim++;
                    for(int dr=1;dr<=5;dr++) {
                        px=(int)Math.Round(centerX+Math.Cos(a)*(radius+dr));py=(int)Math.Round(centerY+Math.Sin(a)*(radius+dr));
                        if(px>=0 && py>=0 && px<p.Width && py<p.Height && Gray(p,px,py)<145)dark=true;
                    }
                    if(dark)darkRing++;
                }
                if(rim<17 || darkRing<15)continue;
                double threshold=Math.Min(180,lightSum/count-42);
                Rectangle inner=new Rectangle((int)Math.Round(centerX-width*.32),(int)Math.Round(centerY-height*.32),Math.Max(1,(int)Math.Round(width*.64)),Math.Max(1,(int)Math.Round(height*.64)));
                Rectangle glyph=FollowupGlyph(p,inner,threshold);
                if(glyph.IsEmpty || glyph.Height<height*.24 || glyph.Height>height*.70 || glyph.Width<width*.14 || glyph.Width>width*.63 || Math.Abs(glyph.X+glyph.Width*.5-centerX)>width*.17 || Math.Abs(glyph.Y+glyph.Height*.5-centerY)>height*.17)continue;
                double[] signature=FollowupSignature(p,glyph,threshold+10);
                double g=FollowupScore(signature,'G'),other=0;
                if(actualShapes!=null)foreach(var shape in actualShapes)g=Math.Max(g,FollowupShapeScore(signature,shape));
                foreach(char letter in new[]{'E','F','C','O','D','Q','6','9'})other=Math.Max(other,FollowupScore(signature,letter));
                // At 6-8 px the short G crossbar shares antialiasing with C/O. Allow
                // a small tie there, while retaining a clear margin over E/F prompts.
                if(g<.77 || g<other-.010 || g<FollowupScore(signature,'E')+.04 || g<FollowupScore(signature,'F')+.04)continue;
                result.FollowupG=true;
                if(g>=result.FollowupGConfidence) {
                    result.FollowupGConfidence=g;result.FollowupGX=centerX/p.Width;result.FollowupGY=centerY/p.Height;
                    result.FollowupGEvidence="white-circle-G "+width+"x"+height+" glyph="+glyph.Width+"x"+glyph.Height;
                }
            }
        }
        private static Rectangle FollowupGlyph(Pixels p,Rectangle area,double threshold) {
            int x0=area.Right,y0=area.Bottom,x1=-1,y1=-1;
            for(int y=area.Top;y<area.Bottom;y++)for(int x=area.Left;x<area.Right;x++)if(Gray(p,x,y)<threshold){x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);}
            return x1<x0?Rectangle.Empty:new Rectangle(x0,y0,x1-x0+1,y1-y0+1);
        }
        private static double[] FollowupSignature(Pixels p,Rectangle box,double threshold) {
            var signature=new double[12*16];double darkest=threshold;
            for(int y=box.Top;y<box.Bottom;y++)for(int x=box.Left;x<box.Right;x++)darkest=Math.Min(darkest,Gray(p,x,y));
            double contrast=Math.Max(50,threshold-darkest);
            for(int y=0;y<16;y++)for(int x=0;x<12;x++) {
                double sum=0;for(int yy=0;yy<2;yy++)for(int xx=0;xx<2;xx++) {
                    int px=box.X+(int)((x+(xx+.5)*.5)*box.Width/12),py=box.Y+(int)((y+(yy+.5)*.5)*box.Height/16);
                    sum+=Math.Max(0,Math.Min(1,(threshold-Gray(p,px,py))/contrast));
                }
                signature[y*12+x]=sum*.25;
            }
            return signature;
        }
        private static Dictionary<char,List<double[]>> BuildFollowupLetters() {
            var all=new Dictionary<char,List<double[]>>();
            foreach(char letter in new[]{'G','E','F','C','O','D','Q','6','9'}) {
                var shapes=new List<double[]>();all.Add(letter,shapes);
                foreach(string face in new[]{"Arial","Segoe UI","Times New Roman"})foreach(FontStyle style in new[]{FontStyle.Regular,FontStyle.Bold})foreach(int size in new[]{8,10,12,14,18,24})
                using(var bitmap=new Bitmap(960,48))using(var graphics=Graphics.FromImage(bitmap))using(var font=new Font(face,size,style,GraphicsUnit.Pixel)) {
                    graphics.Clear(Color.White);graphics.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    graphics.DrawString(letter.ToString(),font,Brushes.Black,8,8,StringFormat.GenericTypographic);
                    var pixels=new Pixels(bitmap);Rectangle box=FollowupGlyph(pixels,new Rectangle(6,6,40,40),180);
                    if(!box.IsEmpty)shapes.Add(FollowupSignature(pixels,box,190));
                }
            }
            return all;
        }
        private static double FollowupScore(double[] signature,char letter) {
            double best=0;foreach(double[] shape in followupLetters[letter]) {
                best=Math.Max(best,FollowupShapeScore(signature,shape));
            }
            return best;
        }
        private static double FollowupShapeScore(double[] signature,double[] shape) {
            double error=0;for(int i=0;i<signature.Length;i++)error+=Math.Abs(signature[i]-shape[i]);return 1-error/signature.Length;
        }
        private static void ReadLetterCues(Pixels p,Rectangle area,HudObservation result) {
            area=Rectangle.Intersect(area,new Rectangle(1,1,p.Width-2,p.Height-2));
            var mask=new bool[p.Width*p.Height];var queue=new Queue<int>();
            for(int y=area.Top;y<area.Bottom;y++)for(int x=area.Left;x<area.Right;x++)mask[y*p.Width+x]=LightPixel(p,x,y);
            for(int y=area.Top;y<area.Bottom;y++)for(int x=area.Left;x<area.Right;x++){
                int index=y*p.Width+x;if(!mask[index])continue;
                mask[index]=false;queue.Enqueue(index);int count=0,x0=x,x1=x,y0=y,y1=y;
                while(queue.Count>0){int cell=queue.Dequeue(),cx=cell%p.Width,cy=cell/p.Width;count++;x0=Math.Min(x0,cx);x1=Math.Max(x1,cx);y0=Math.Min(y0,cy);y1=Math.Max(y1,cy);
                    for(int direction=0;direction<4;direction++){
                        int neighbor=direction==0?cell-1:direction==1?cell+1:direction==2?cell-p.Width:cell+p.Width;
                        int nx=neighbor%p.Width,ny=neighbor/p.Width;if(nx<area.Left || nx>=area.Right || ny<area.Top || ny>=area.Bottom)continue;
                        if(mask[neighbor]){mask[neighbor]=false;queue.Enqueue(neighbor);}
                    }
                }
                int width=x1-x0+1,height=y1-y0+1;
                if(width<17 || height<17 || width>51 || height>51 || width<height*.80 || width>height*1.25 || count<width*height*.42 || count>width*height*.86)continue;
                double centerX=(x0+x1)*.5,centerY=(y0+y1)*.5,radius=(width+height)*.25;
                int darkRing=0;
                for(int i=0;i<24;i++){double a=i*Math.PI/12;bool dark=false;for(int dr=1;dr<=4;dr++){
                    int px=(int)Math.Round(centerX+Math.Cos(a)*(radius+dr)),py=(int)Math.Round(centerY+Math.Sin(a)*(radius+dr));
                    if(px>=0 && py>=0 && px<p.Width && py<p.Height && Gray(p,px,py)<115)dark=true;
                }if(dark)darkRing++;}
                if(darkRing<16)continue;
                Rectangle glyph=DarkGlyph(p,new Rectangle((int)(centerX-width*.34),(int)(centerY-height*.34),Math.Max(1,(int)(width*.68)),Math.Max(1,(int)(height*.68))));
                if(glyph.IsEmpty || glyph.Height<height*.28 || glyph.Height>height*.74 || glyph.Width<width*.15 || glyph.Width>width*.64 || Math.Abs(glyph.X+glyph.Width*.5-centerX)>width*.17 || Math.Abs(glyph.Y+glyph.Height*.5-centerY)>height*.17)continue;
                double[] signature=GlyphSignature(p,glyph);double e=LetterScore(signature,'E'),g=LetterScore(signature,'G'),f=LetterScore(signature,'F');
                if(e>=.73 && e>g+.07 && e>f+.045) {
                    result.InterruptE=true;result.InterruptConfidence=e;
                    result.InterruptX=centerX/p.Width;result.InterruptY=centerY/p.Height;result.InterruptEvidence="white-circle-E";
                }
                // G is accepted only by the dedicated white-disk detector above. The
                // legacy E/F-only comparison mistook ice shards for a G in real combat.
                if(result.InterruptE)return;
            }
        }
        private static Rectangle DarkGlyph(Pixels p,Rectangle area) {
            int x0=area.Right,y0=area.Bottom,x1=-1,y1=-1;
            for(int y=area.Top;y<area.Bottom;y++)for(int x=area.Left;x<area.Right;x++)if(Gray(p,x,y)<100){x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);}
            return x1<x0?Rectangle.Empty:new Rectangle(x0,y0,x1-x0+1,y1-y0+1);
        }
        private static double[] GlyphSignature(Pixels p,Rectangle box) {
            var signature=new double[12*16];
            for(int y=0;y<16;y++)for(int x=0;x<12;x++){
                double sum=0;for(int yy=0;yy<2;yy++)for(int xx=0;xx<2;xx++){
                    int px=box.X+(int)((x+(xx+.5)*.5)*box.Width/12),py=box.Y+(int)((y+(yy+.5)*.5)*box.Height/16);
                    sum+=Math.Max(0,Math.Min(1,(155-Gray(p,px,py))/95));
                }signature[y*12+x]=sum*.25;
            }return signature;
        }
        private static Dictionary<char,List<double[]>> BuildLetters() {
            var all=new Dictionary<char,List<double[]>>();
            foreach(char letter in new[]{'E','G','F'}) {
                var shapes=new List<double[]>();all.Add(letter,shapes);
                foreach(string face in new[]{"Arial","Segoe UI","Times New Roman"})foreach(FontStyle style in new[]{FontStyle.Regular,FontStyle.Bold}){
                    using(var bitmap=new Bitmap(64,64))using(var graphics=Graphics.FromImage(bitmap))using(var font=new Font(face,24,style,GraphicsUnit.Pixel)) {
                        graphics.Clear(Color.White);graphics.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;graphics.DrawString(letter.ToString(),font,Brushes.Black,8,8,StringFormat.GenericTypographic);
                        // Keep an unscaled local image: Pixels always scales to 960, so read its
                        // magnified glyph and normalize back to the same 12 x 16 feature grid.
                        var pixels=new Pixels(bitmap);Rectangle box=DarkGlyph(pixels,new Rectangle(0,0,pixels.Width,pixels.Height));shapes.Add(GlyphSignature(pixels,box));
                    }
                }
            }return all;
        }
        private static double LetterScore(double[] signature,char letter) {
            double best=0;foreach(double[] shape in letters[letter]){
                double error=0;for(int i=0;i<signature.Length;i++)error+=Math.Abs(signature[i]-shape[i]);best=Math.Max(best,1-error/signature.Length);
            }return best;
        }
    }
}
