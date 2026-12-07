using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace QijieFarm {
    internal static class MotionChecks {
        private static Bitmap Background() {
            var bitmap=new Bitmap(960,540);var random=new Random(1729);
            using(var seed=new Bitmap(120,68)) {
                for(int y=0;y<seed.Height;y++)for(int x=0;x<seed.Width;x++){int gray=random.Next(95,220);seed.SetPixel(x,y,Color.FromArgb(gray,gray,gray));}
                using(var g=Graphics.FromImage(bitmap)){g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.DrawImage(seed,0,0,960,540);}
            }
            return bitmap;
        }
        private static UnitCandidate Candidate(int x,int y) {
            return new UnitCandidate{Box=new Rectangle(x,y,44,30),X=(x+22)/960.0,Y=(y+30)/540.0,Confidence=.84,DarkDensity=.58,StableFrames=3,Evidence="外观样本"};
        }
        private static Bitmap Scene(Bitmap background,int shiftX,int shiftY,UnitCandidate unit) {
            var bitmap=new Bitmap(960,540);
            using(var g=Graphics.FromImage(bitmap)) {
                g.Clear(Color.Gray);g.DrawImageUnscaled(background,shiftX,shiftY);
                var b=unit.Box;g.FillEllipse(Brushes.Black,b.X+1,b.Y+1,b.Width-2,b.Height-7);
                g.FillRectangle(Brushes.Black,b.X+6,b.Y+b.Height-10,7,10);g.FillRectangle(Brushes.Black,b.Right-14,b.Bottom-10,7,10);
                g.FillRectangle(Brushes.DimGray,b.X+10,b.Y+5,12,6);
            }
            return bitmap;
        }
        private static UnitCandidate Step(UnitMotionTracker tracker,Bitmap background,double now,int bodyX,int bodyY,int cameraX,int cameraY,bool stationary) {
            var unit=Candidate(bodyX+cameraX,bodyY+cameraY);
            using(var frame=Scene(background,cameraX,cameraY,unit))tracker.Update(new Pixels(frame),new List<UnitCandidate>{unit},now,stationary);
            return unit;
        }
        private static UnitCandidate Warm(UnitMotionTracker tracker,Bitmap background,bool stationary) {
            UnitCandidate unit=null;
            for(int i=0;i<15;i++)unit=Step(tracker,background,i*.2,350+Math.Max(0,i-5)*3,220,0,0,stationary);
            return unit;
        }
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            using(var background=Background()) {
                var tracker=new UnitMotionTracker();UnitCandidate unit=null;
                for(int i=0;i<18;i++)unit=Step(tracker,background,i*.2,350,220,0,0,true);
                assert(tracker.ObservationStable && !unit.MotionConfirmed && unit.MotionObservedSeconds>2,"静止珊瑚或石块持续观察仍不放行且保持待观察");
                tracker.Reset();bool wronglyConfirmed=false;
                for(int i=0;i<15;i++){unit=Step(tracker,background,i*.2,350,220,i*3,0,true);wronglyConfirmed|=unit.MotionConfirmed;}
                assert(!wronglyConfirmed && Math.Abs(tracker.GlobalX-3)<.1 && !tracker.ObservationStable,"整幅背景水平平移会识别为镜头运动，不把石块当自主移动");
                tracker.Reset();wronglyConfirmed=false;
                for(int i=0;i<15;i++){unit=Step(tracker,background,i*.2,350,220,i,i,true);wronglyConfirmed|=unit.MotionConfirmed;}
                assert(!wronglyConfirmed && Math.Abs(tracker.GlobalX-1)<.1 && Math.Abs(tracker.GlobalY-1)<.1,"缓慢斜向镜头漂移扣除全局运动后静态候选仍不放行");
                tracker.Reset();
                for(int i=0;i<15;i++)unit=Step(tracker,background,i*.2,350+Math.Max(0,i-5)*3,220,0,0,true);
                assert(unit.MotionConfirmed && unit.MotionScore>=.86,"稳定观察窗内单位连续同向自主移动后确认");
                var continuationTracker=new UnitMotionTracker();var original=Warm(continuationTracker,background,true);
                var continued=Step(continuationTracker,background,3.0,380,220,0,0,false);
                assert(original.MotionConfirmed && continued.MotionConfirmed && continued.MotionTrackId==original.MotionTrackId,"已确认单位正常小位移进入靠近阶段仍保留原身份与确认");
                var jumpTracker=new UnitMotionTracker();var beforeJump=Warm(jumpTracker,background,true);
                var jumped=Step(jumpTracker,background,3.0,397,220,0,0,false);
                var looseJumpTracker=new UnitMotionTracker();var looseBeforeJump=Warm(looseJumpTracker,background,false);
                var looseJumped=Step(looseJumpTracker,background,3.0,397,220,0,0,false);
                assert(beforeJump.MotionConfirmed && looseJumped.MotionTrackId==looseBeforeJump.MotionTrackId && !jumped.MotionConfirmed && jumped.MotionTrackId!=beforeJump.MotionTrackId,"相似物体在普通匹配范围内明显跳位不能继承已确认目标身份");
                bool rejectedSimilarStone=false;
                foreach(int cut in new[]{5,8,11,14,17,20,23,26,29,32}) {
                    var strict=new UnitMotionTracker();var strictOriginal=Warm(strict,background,true);
                    var loose=new UnitMotionTracker();var looseOriginal=Warm(loose,background,false);
                    var strictStone=Candidate(378,220);var looseStone=Candidate(378,220);
                    using(var stone=Scene(background,0,0,strictStone)) {
                        using(var g=Graphics.FromImage(stone))g.FillRectangle(Brushes.Gray,strictStone.Box.Left+3,strictStone.Box.Top+6,cut,15);
                        var pixels=new Pixels(stone);
                        strict.Update(pixels,new List<UnitCandidate>{strictStone},3.0,false);
                        loose.Update(pixels,new List<UnitCandidate>{looseStone},3.0,false);
                    }
                    // The loose track proves this is still similar enough to match an outline;
                    // only the stronger rules for inheriting confirmation must reject it.
                    if(strictOriginal.MotionConfirmed && looseStone.MotionTrackId==looseOriginal.MotionTrackId && !strictStone.MotionConfirmed && strictStone.MotionTrackId!=strictOriginal.MotionTrackId){rejectedSimilarStone=true;break;}
                }
                assert(rejectedSimilarStone,"相邻位置外观相似的石块接续不能继承运动确认和原跟踪身份");
                int id=unit.MotionTrackId;
                for(int i=15;i<25;i++)unit=Step(tracker,background,i*.2,377,220,0,0,true);
                assert(unit.MotionConfirmed && unit.MotionTrackId==id,"已确认怪物短暂站立保留同一目标的运动证据");
                for(int i=25;i<50;i++)unit=Step(tracker,background,i*.2,377,220,0,0,true);
                assert(!unit.MotionConfirmed,"运动证据超时后要求重新观察，静态候选不会永久获准");
                unit=Step(tracker,background,10,380,220,0,0,true);
                assert(!unit.MotionConfirmed,"长期静止后的单帧位置变化不能复用数秒前的累计位移重新确认");
                tracker.Reset();wronglyConfirmed=false;
                for(int i=0;i<20;i++){unit=Step(tracker,background,i*.2,350+(i%2==0?0:4),220,0,0,true);wronglyConfirmed|=unit.MotionConfirmed;}
                assert(!wronglyConfirmed,"往返摆动草丛的位移缺乏方向一致性不会累积为怪物移动");
                tracker.Reset();wronglyConfirmed=false;
                for(int i=0;i<14;i++) {
                    int sway=Math.Max(0,i-5)*6;unit=Candidate(350,220);unit.Box=new Rectangle(350,220,44+sway,30);
                    using(var frame=(Bitmap)background.Clone()) {
                        using(var g=Graphics.FromImage(frame)){g.FillEllipse(Brushes.Black,350+sway,220,42,16);g.FillRectangle(Brushes.Black,369,233,6,17);}
                        tracker.Update(new Pixels(frame),new List<UnitCandidate>{unit},i*.2,true);
                    }
                    wronglyConfirmed|=unit.MotionConfirmed;
                }
                assert(!wronglyConfirmed,"草叶持续向一侧弯曲但根部留在原地，不作为整体自主位移");
                tracker.Reset();
                for(int i=0;i<18;i++)unit=Step(tracker,background,i*.2,350+i*3,220,0,0,false);
                assert(!unit.MotionConfirmed && !tracker.ObservationStable,"机器人仍在移动或转向时不凭局部变化确认新候选");
                tracker.Reset();
                for(int i=0;i<18;i++)unit=Step(tracker,background,i*.2,350,220,0,0,true);
                for(int i=18;i<25;i++)unit=Step(tracker,background,i*.2,350+(i-17)*3,220,0,0,true);
                assert(unit.MotionConfirmed,"起初站立不否定怪物，稍后开始走动仍可确认");
                unit=Step(tracker,background,10,371,220,0,0,true);
                assert(!unit.MotionConfirmed && !tracker.ObservationStable,"超过一秒断帧清除运动确认，防止复活或切图复用旧证据");
                tracker.Reset();
                using(var blank=new Bitmap(960,540))for(int i=0;i<15;i++)unit=Step(tracker,blank,i*.2,350+i*3,220,0,0,true);
                assert(!unit.MotionConfirmed && !tracker.ObservationStable,"背景缺少纹理无法估计镜头运动时不确认自主移动");
            }
            string path=Path.Combine(sampleRoot,"field-unlocked.png");
            if(File.Exists(path))using(var source=new Bitmap(path))using(var cropped=source.Clone(new Rectangle(1,31,source.Width-2,source.Height-32),source.PixelFormat))using(var scaled=new Bitmap(960,540)) {
                using(var g=Graphics.FromImage(scaled))g.DrawImage(cropped,0,0,960,540);
                var tracker=new UnitMotionTracker();var units=new List<UnitCandidate>();
                for(int i=0;i<7;i++)tracker.Update(new Pixels(scaled),units,i*.2,true);
                assert(tracker.ObservationStable,"已有实景截图的静止背景能建立可靠观察窗");
                using(var shifted=new Bitmap(960,540)) {
                    using(var g=Graphics.FromImage(shifted)){g.Clear(Color.Gray);g.DrawImageUnscaled(scaled,4,2);}
                    tracker.Update(new Pixels(shifted),units,1.4,true);
                    assert(!tracker.ObservationStable && Math.Abs(tracker.GlobalX-4)<=1 && Math.Abs(tracker.GlobalY-2)<=1,"已有实景背景平移正确识别全局运动");
                }
            }
        }
#if MOTION_CHECKS
        private static int Main() {
            try {
                int count=0;string samples=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","samples"));
                Run(delegate(bool value,string name){if(!value)throw new Exception(name);count++;Console.WriteLine(name);},samples);
                Console.WriteLine(count+" motion checks passed.");return 0;
            }catch(Exception error){Console.Error.WriteLine(error);return 1;}
        }
#endif
    }
}
