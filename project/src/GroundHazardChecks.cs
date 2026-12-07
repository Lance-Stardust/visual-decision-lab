using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace QijieFarm {
    internal static class GroundHazardChecks {
        private static Bitmap Scene() {var image=new Bitmap(960,540);using(var g=Graphics.FromImage(image))g.Clear(Color.FromArgb(31,58,85));return image;}
        private static void Ring(Bitmap image,Rectangle bounds,Color color,int thickness,int gap) {
            using(var g=Graphics.FromImage(image))using(var pen=new Pen(color,thickness)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                if(gap==0)g.DrawEllipse(pen,bounds);else g.DrawArc(pen,bounds,20+gap,360-gap);
            }
        }
        private static void Area(Bitmap image,Rectangle bounds,Color color,int sweep,bool outline) {
            using(var g=Graphics.FromImage(image))using(var brush=new SolidBrush(color)) {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                if(sweep>=360)g.FillEllipse(brush,bounds);else g.FillPie(brush,bounds,270,sweep);
            }
            if(outline)Ring(image,bounds,color,3,0);
        }
        private static void GrassHoles(Bitmap image) {
            var random=new Random(5217);
            using(var g=Graphics.FromImage(image))using(var brush=new SolidBrush(Color.FromArgb(31,58,85))) {
                for(int i=0;i<250;i++)g.FillRectangle(brush,300+random.Next(350),290+random.Next(130),2+random.Next(3),3+random.Next(7));
                g.FillRectangle(brush,455,320,35,90);
            }
        }
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            var detector=new GroundHazardVision();
            foreach(Rectangle box in new[]{new Rectangle(350,300,260,115),new Rectangle(250,255,400,180),new Rectangle(405,345,120,46),new Rectangle(290,320,380,65)})
            foreach(Color color in new[]{Color.FromArgb(255,225,30),Color.FromArgb(250,184,48),Color.FromArgb(226,212,120)})
            foreach(int gap in new[]{0,65,90})using(var image=Scene()) {
                Ring(image,box,color,3,gap);var result=detector.Read(new Pixels(image));
                assert(result.Visible,"合成地面黄圈不同透视/金黄浅黄/局部遮挡："+box+" gap="+gap+" "+result.Evidence);
                if(result.Visible)assert(Math.Abs(result.X-(box.X+box.Width*.5)/960)<.02 && Math.Abs(result.Y-(box.Y+box.Height*.5)/540)<.03,"黄圈拟合中心随遮挡保持稳定");
            }
            foreach(Color color in new[]{Color.White,Color.Cyan,Color.Magenta,Color.Red,Color.FromArgb(255,65,22),Color.FromArgb(123,110,66)})using(var image=Scene()) {
                Ring(image,new Rectangle(300,285,330,145),color,4,0);
                assert(!detector.Read(new Pixels(image)).Visible,"非黄圈或暗金地面纹理不触发Q："+color);
                Area(image,new Rectangle(300,285,330,145),color,270,true);
                assert(!detector.Read(new Pixels(image)).Visible,"非黄色填充技能范围不触发Q："+color);
            }
            foreach(Rectangle box in new[]{new Rectangle(120,250,135,50),new Rectangle(740,305,170,65),new Rectangle(365,165,115,35),new Rectangle(70,345,220,80),new Rectangle(660,240,170,48)})using(var image=Scene()) {
                Ring(image,box,Color.Gold,3,0);var result=detector.Read(new Pixels(image));
                assert(result.Visible,"远处及左右侧地面黄圈，不要求在角色脚下："+box+" "+result.Evidence);
            }
            foreach(Rectangle box in new[]{new Rectangle(455,230,40,160),new Rectangle(410,300,45,45),new Rectangle(250,482,330,35),new Rectangle(590,60,270,70)})using(var image=Scene()) {
                Ring(image,box,Color.Gold,4,0);assert(!detector.Read(new Pixels(image)).Visible,"竖直金色物体/小图标/HUD不触发Q："+box);
            }
            foreach(Rectangle box in new[]{new Rectangle(300,290,350,130),new Rectangle(100,255,150,50),new Rectangle(740,305,150,70),new Rectangle(350,175,120,45)})
            foreach(int sweep in new[]{60,120,180,270,360})foreach(bool outline in new[]{false,true})using(var image=Scene()) {
                Area(image,box,Color.FromArgb(253,211,35),sweep,outline);var result=detector.Read(new Pixels(image));
                // Before a sector has grown far enough, its own short
                // arc cannot distinguish it from a gold object. A visible full
                // yellow outline still provides enough ground-area evidence.
                if(outline || sweep>=120)assert(result.Visible,"合成黄色填充/逐渐填充地面范围："+box+" sweep="+sweep+" outline="+outline+" "+result.Evidence);
            }
            foreach(int start in new[]{0,90,180,270})foreach(int sweep in new[]{120,180,270})using(var image=Scene()) {
                using(var g=Graphics.FromImage(image)) {g.SmoothingMode=SmoothingMode.AntiAlias;g.FillPie(Brushes.Gold,new Rectangle(300,290,350,130),start,sweep);}
                var result=detector.Read(new Pixels(image));assert(result.Visible,"无完整外圈的黄色扇形范围：start="+start+" sweep="+sweep+" "+result.Evidence);
            }
            foreach(int alpha in new[]{150,190,230})using(var image=Scene()) {
                Area(image,new Rectangle(280,280,360,150),Color.FromArgb(alpha,255,225,20),270,false);
                assert(detector.Read(new Pixels(image)).Visible,"半透明黄色地面填充可检测 alpha="+alpha);
            }
            foreach(int sweep in new[]{180,270,360})using(var image=Scene()) {
                Area(image,new Rectangle(300,290,350,130),Color.Gold,sweep,true);GrassHoles(image);
                var result=detector.Read(new Pixels(image));assert(result.Visible,"草叶和人物切碎黄色填充，仍由外围弧线确认：sweep="+sweep+" "+result.Evidence);
            }
            foreach(bool fill in new[]{false,true})using(var image=Scene()) {
                using(var g=Graphics.FromImage(image))using(var pen=new Pen(Color.Gold,3)) {
                    if(fill)g.FillRectangle(Brushes.Gold,310,290,340,150);else g.DrawRectangle(pen,310,290,340,150);
                }
                assert(!detector.Read(new Pixels(image)).Visible,"金色矩形区域不当黄圈，fill="+fill);
                if(fill){GrassHoles(image);assert(!detector.Read(new Pixels(image)).Visible,"破碎金色矩形仍不当填充黄圈");}
            }
            using(var image=Scene()) {
                using(var g=Graphics.FromImage(image))using(var font=new Font("宋体",18)){g.DrawString("头目 · 元婴圆满",font,Brushes.Gold,320,305);g.DrawString("神秘妖啼灯",font,Brushes.Gold,415,350);}
                assert(!detector.Read(new Pixels(image)).Visible,"金色名称字形不当黄圈");
            }
            foreach(Point[] points in new[]{new[]{new Point(280,380),new Point(650,380),new Point(480,290)},new[]{new Point(270,310),new Point(650,320),new Point(400,400)},new[]{new Point(290,300),new Point(640,310),new Point(600,370),new Point(320,395)}})using(var image=Scene()) {
                using(var g=Graphics.FromImage(image)){g.FillPolygon(Brushes.Gold,points);}
                assert(!detector.Read(new Pixels(image)).Visible,"金色直线多边形模型不误作填充地面黄圈");
                GrassHoles(image);
                assert(!detector.Read(new Pixels(image)).Visible,"破碎金色多边形不能仅因有内部孔洞就当作地面黄圈");
            }
            foreach(string name in new[]{"combat-regression.png","field-unlocked.png","monster-names-side-client.png","monster-names-client.png","named-objects-058-client.png","named-world-objects.png","navigation-shell-blocked.png","navigation-tree-blocked.png","interaction-awaken-057.png","field056-latest.png","live055-event-transform-after-3s.png","map-reset-unselected.png","map-reset-selected.png","menu-regression.png","death-ready.png","layout.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var photo=new Bitmap(path))using(var client=photo.Width==1922?photo.Clone(new Rectangle(1,31,1920,1080),photo.PixelFormat):(Bitmap)photo.Clone()) {
                    var result=detector.Read(new Pixels(client));assert(!result.Visible,"真实负例无黄圈技能不触发Q："+name+" "+result.Evidence);
                }
            }
            foreach(string name in new[]{"ground-negative-0510-final.png","ground-negative-0510-red-combat.png","ground-negative-0510-transform-1s.png","ground-negative-0510-transform-3s.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var scene=new Bitmap(path)) {var result=detector.Read(new Pixels(scene));assert(!result.Visible,"本轮实景红色技能/空中金色光点/名称框不触发Q："+name+" "+result.Evidence);}
            }
            string groundPositive=Path.Combine(sampleRoot,"ground-yellow-filled-0511.png");
            if(File.Exists(groundPositive))using(var scene=new Bitmap(groundPositive)) {
                var result=detector.Read(new Pixels(scene));
                assert(result.Visible && result.X>.30 && result.X<.67 && result.Y>.50 && result.Y<.90,"实战草叶/模型遮挡的黄色填充地面圈恢复识别："+result.Evidence);
            }
            foreach(string name in new[]{"ground-negative-red-0511.png","ground-negative-white-0511.png","ground-negative-ice-0511.png","ground-negative-lantern-0511.png","ground-negative-death-0511.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var scene=new Bitmap(path)){var result=detector.Read(new Pixels(scene));assert(!result.Visible,"本轮红白蓝技能、灯鼎和死亡UI不触发Q："+name+" "+result.Evidence);}
            }
            foreach(string name in new[]{"ground-negative-0513-sample-a-frame-00000020.png","ground-negative-0513-sample-a-frame-00000036.png","ground-negative-0513-sample-a-frame-00000126.png","ground-negative-0513-sample-b-frame-00000063.png","ground-negative-0513-sample-b-frame-00000084.png","ground-review-0513-sample-a-event-dodge-q-after-1s.png","ground-review-0513-sample-b-event-dodge-q-after-1s.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var scene=new Bitmap(path)){var result=detector.Read(new Pixels(scene));assert(!result.Visible,"0.5.13实战金色怪物、掉落文字、空中金光及红白蓝技能不当黄圈："+name+" "+result.Evidence);}
            }
            string recentGroundPositive=Path.Combine(sampleRoot,"ground-review-0513-sample-a-event-dodge-q.png");
            if(File.Exists(recentGroundPositive))using(var scene=new Bitmap(recentGroundPositive)) {
                var result=detector.Read(new Pixels(scene));
                assert(result.Visible && result.X>.35 && result.X<.65 && result.Y>.64 && result.Y<.86,"0.5.13实景有明确黄色地面圈时保留响应："+result.Evidence);
            }
            foreach(string name in new[]{"ground-negative-chest-full.png","ground-negative-chest-roof.png","ground-negative-chest-flat.png","ground-negative-chest-near.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var photo=new Bitmap(path)) {
                    if(photo.Width==1922)using(var client=photo.Clone(new Rectangle(1,31,1920,1080),photo.PixelFormat))assert(!detector.Read(new Pixels(client)).Visible,"用户实景金色宝箱不能误作地面黄圈："+name);
                    else foreach(int targetWidth in new[]{180,280,420})using(var scene=Scene()) {
                        int targetHeight=(int)Math.Round(photo.Height*targetWidth/(double)photo.Width);
                        using(var g=Graphics.FromImage(scene))g.DrawImage(photo,480-targetWidth/2,365-targetHeight/2,targetWidth,targetHeight);
                        assert(!detector.Read(new Pixels(scene)).Visible,"用户宝箱裁图按真实世界尺度嵌入，不触发Q："+name+" width="+targetWidth);
                    }
                }
            }
            // Composite fixtures are synthetic positives on real scenery, not
            // screenshots of a confirmed in-game ground skill.
            foreach(string name in new[]{"field-unlocked.png","named-objects-058-client.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var photo=new Bitmap(path))using(var client=photo.Width==1922?photo.Clone(new Rectangle(1,31,1920,1080),photo.PixelFormat):(Bitmap)photo.Clone())
                using(var scene=new Bitmap(960,540)) {
                    using(var g=Graphics.FromImage(scene))g.DrawImage(client,0,0,960,540);
                    Ring(scene,new Rectangle(310,290,340,140),Color.FromArgb(253,219,46),3,75);
                    assert(detector.Read(new Pixels(scene)).Visible,"真实草地背景叠加合成遮挡黄圈可检测："+name);
                }
            }
        }
    }
}
