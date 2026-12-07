using System;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal static class HealthChecks {
        // Checks verify visible fill in the health-HUD region, not the meaning of a gold overlay.
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            var region=new Settings().Health;
            string evidence=Path.Combine(Path.GetDirectoryName(sampleRoot),"runtime","monitor-evidence","fixture-session-a");
            foreach(string name in new[]{"event-transform.png","event-transform-after-1s.png","event-transform-after-3s.png"}) {
                string path=Path.Combine(evidence,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path)) {
                    double value=Vision.ReadHealthAligned(new Pixels(source),region);
                    assert(value>.94 && value<=1,"化形前后血条区域的金白可见填充比例仍可识别："+name);
                }
            }
            string map=Path.Combine(evidence,"latest.png");
            if(File.Exists(map))using(var source=new Bitmap(map))assert(Vision.ReadHealthAligned(new Pixels(source),region)<0,"末帧地图即使有青色标注框也不当作健康HUD");
            foreach(string name in new[]{"field-unlocked.png","alive-hud-05.png","layout.png","combat-regression.png","transform-ready-051.png","menu-regression.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path))using(var client=source.Clone(new Rectangle(source.Width>1000?1:0,source.Width>1000?31:0,source.Width-(source.Width>1000?2:0),source.Height-(source.Width>1000?32:0)),source.PixelFormat)) {
                    double value=Vision.ReadHealthAligned(new Pixels(client),region);
                    if(name=="menu-regression.png")assert(value<0,"装备菜单继续拒绝健康HUD识别");
                    else if(name=="combat-regression.png")assert(value>.60 && value<.80,"原战斗白色残血条保留长度读数");
                    else if(name=="layout.png")assert(value>.70 && value<.85,"原副本白色血条保留长度读数");
                    else assert(value>.85 && value<=1,"原实景白色健康条正常："+name);
                }
            }
            var testRegion=new Region(.2,.90,.2,.02);
            using(var image=new Bitmap(960,540)) {
                foreach(Color color in new[]{Color.White,Color.FromArgb(220,130,35),Color.FromArgb(200,35,25),Color.FromArgb(220,178,116),Color.FromArgb(255,227,154)}) {
                    using(var graphics=Graphics.FromImage(image))using(var brush=new SolidBrush(color)) {
                        graphics.Clear(Color.FromArgb(55,65,75));graphics.FillRectangle(brush,192,486,96,10);
                    }
                    double value=Vision.ReadHealth(new Pixels(image),testRegion);
                    assert(value>.46 && value<.54,"血条区域可见填充比例支持白黄红和浅金色："+color);
                }
                using(var graphics=Graphics.FromImage(image))using(var gold=new SolidBrush(Color.FromArgb(220,178,116))) {
                    graphics.Clear(Color.FromArgb(55,65,75));graphics.FillRectangle(gold,192,486,96,10);graphics.FillRectangle(Brushes.White,288,486,96,10);
                }
                assert(Vision.ReadHealth(new Pixels(image),testRegion)>.97,"金色叠层和后续白色填充不会在颜色边界断开");
                foreach(Color color in new[]{Color.FromArgb(80,180,230),Color.FromArgb(128,238,200),Color.FromArgb(99,112,143)}) {
                    using(var graphics=Graphics.FromImage(image))using(var brush=new SolidBrush(color)) {
                        graphics.Clear(Color.FromArgb(55,65,75));graphics.FillRectangle(brush,192,486,192,10);
                    }
                    assert(Vision.ReadHealth(new Pixels(image),testRegion)<0,"青蓝资源或地图色条不能伪装血条："+color);
                }
                using(var graphics=Graphics.FromImage(image))using(var gold=new SolidBrush(Color.FromArgb(255,221,144))) {
                    graphics.Clear(Color.FromArgb(55,65,75));graphics.FillRectangle(gold,192,490,192,1);
                }
                assert(Vision.ReadHealthAligned(new Pixels(image),testRegion)<0,"只有一像素金色装饰线不能代替血条");
            }
        }
    }
}
