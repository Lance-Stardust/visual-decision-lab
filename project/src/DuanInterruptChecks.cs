using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;

namespace QijieFarm {
    internal static class DuanInterruptChecks {
        internal static void Run(Action<bool,string> assert,HudVision hud,string sampleRoot) {
            string source=Path.Combine(sampleRoot,"ground-review-0513-sample-b-event-dodge-q.png");
            assert(File.Exists(source),"大断字必须具有已留存的真实战斗回归图");if(!File.Exists(source))return;
            using(var frame=new Bitmap(source)) {
                var observed=hud.Read(new Pixels(frame));
                assert(observed.InterruptE && observed.InterruptEvidence=="large-duan-glyph","实战金白大断字在当帧识别为 E 提示");
                assert(observed.InterruptX>.71 && observed.InterruptX<.78 && observed.InterruptY>.30 && observed.InterruptY<.42,"大断字记录实际提示位置");
                var input=new FakeInput();var bot=new Controller(new Settings{Heal=false,Transform=false,AutoTeleportReset=false},input,0);
                // Inject a separate Q observation to verify dispatch independence;
                // this does not assert yellow-ground detection on the source image.
                var scene=new Observation{Health=1,Hud=observed,GroundHazard=new GroundHazardObservation{Visible=true}};
                bot.Tick(scene,1);bot.Tick(scene,1.1);bot.Tick(scene,1.3);
                assert(input.Events.FindAll(e=>e=="tap:E").Count==1 && bot.InterruptCount==1,"真实大断字进入控制器当帧按一次 E，持续出现不连按");
                assert(input.Events.FindAll(e=>e=="tap:Q").Count==1,"真实断字与注入黄圈观察同帧时 E 不替代独立 Q 响应");
                using(var withoutE=(Bitmap)frame.Clone()) {
                    using(var g=Graphics.FromImage(withoutE))g.FillRectangle(Brushes.Black,680,223,83,33);
                    assert(hud.Read(new Pixels(withoutE)).InterruptEvidence=="large-duan-glyph","不依赖下方微小 E 打断文字也能识别大断字");
                }
                using(var removed=(Bitmap)frame.Clone()) {
                    using(var g=Graphics.FromImage(removed))g.FillRectangle(Brushes.Black,681,158,86,99);
                    assert(!hud.Read(new Pixels(removed)).InterruptE,"删去断和 E 后同一实战中的冰光黄圈与金色特效不冒充打断");
                }
                using(var glyph=frame.Clone(new Rectangle(687,163,56,58),frame.PixelFormat)) {
                    foreach(int height in new[]{32,42,58,74,86})using(var image=Canvas()) {
                        int width=(int)Math.Round(56*height/58.0);
                        using(var g=Graphics.FromImage(image))g.DrawImage(glyph,430,230,width,height);
                        var cue=hud.Read(new Pixels(image));assert(cue.InterruptE && cue.InterruptEvidence=="large-duan-glyph","真实断字移动和 UI 尺寸变化仍可识别，高="+height);
                    }
                    foreach(Point point in new[]{new Point(820,90),new Point(100,485),new Point(385,475),new Point(35,112)})using(var image=Canvas()) {
                        using(var g=Graphics.FromImage(image))g.DrawImageUnscaled(glyph,point.X,point.Y);
                        assert(!hud.Read(new Pixels(image)).InterruptE,"聊天、技能、任务及排行榜位置的断字不触发 E："+point);
                    }
                    foreach(int half in new[]{0,1})using(var image=Canvas()) {
                        using(var g=Graphics.FromImage(image)){g.DrawImageUnscaled(glyph,430,230);g.FillRectangle(Brushes.Black,430+half*28,230,28,58);}
                        assert(!hud.Read(new Pixels(image)).InterruptE,"只有断字单侧残片不能让金白纹理通过："+half);
                    }
                    using(var white=Canvas())using(var gray=(Bitmap)glyph.Clone()) {
                        for(int y=0;y<gray.Height;y++)for(int x=0;x<gray.Width;x++){Color c=gray.GetPixel(x,y);int v=(int)(c.R*.299+c.G*.587+c.B*.114);gray.SetPixel(x,y,Color.FromArgb(v,v,v));}
                        using(var g=Graphics.FromImage(white))g.DrawImageUnscaled(gray,430,230);
                        assert(hud.Read(new Pixels(white)).InterruptE,"同一真实字形白色亮芯仍可识别，不只依赖金色");
                    }
                }
            }
            foreach(string phrase in new[]{"免疫","暴击","会心","头目","小妖","金","宝箱","G","E","Q"})using(var image=Canvas()) {
                using(var g=Graphics.FromImage(image))using(var font=new Font("KaiTi",48,FontStyle.Bold,GraphicsUnit.Pixel)) {
                    g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.DrawString(phrase,font,Brushes.Gold,400,235,StringFormat.GenericTypographic);
                }
                assert(!hud.Read(new Pixels(image)).InterruptE,"普通金色大字不能冒充大断字："+phrase);
            }
            foreach(string name in new[]{"puzzle-gold-cage-0517.png","chest-side-scene-0517.png","ground-negative-0510-red-combat.png","ground-negative-0510-white-flash.png","ground-review-0513-sample-a-event-dodge-q.png","hud-0513-e776-event-transform-after-1s.png","offering-real-0515.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var image=new Bitmap(path))assert(!hud.Read(new Pixels(image)).InterruptE,"实景金色解谜/宝箱/技能背景不触发大断字 E："+name);
            }
        }
        private static Bitmap Canvas(){var image=new Bitmap(960,540);using(var g=Graphics.FromImage(image))g.Clear(Color.FromArgb(35,48,59));return image;}
    }
}
