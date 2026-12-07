using System;
using System.Drawing;
using System.IO;
namespace QijieFarm {
    internal static class EdgeEnemyChecks {
        private static void Bar(Bitmap image,int x,int y,int width,bool border) {
            using(var g=Graphics.FromImage(image)) {if(border)g.FillRectangle(Brushes.White,x,y,width,9);g.FillRectangle(Brushes.Maroon,x,y+3,width,3);}
        }
        internal static void Run(Action<bool,string> assert,string samples) {
            using(var image=new Bitmap(960,540)) {
                using(var g=Graphics.FromImage(image))g.Clear(Color.FromArgb(45,65,95));
                Bar(image,944,312,16,true);
                assert(Vision.FindSideBars(new Pixels(image)).Count==1,"右屏缘截断红白血条不因小于32像素而漏掉");
                using(var g=Graphics.FromImage(image))g.Clear(Color.FromArgb(45,65,95));
                Bar(image,800,312,16,true);
                assert(Vision.FindSideBars(new Pixels(image)).Count==0,"非屏幕边缘的短红白线不因放宽截断条而被认怪");
                using(var g=Graphics.FromImage(image))g.Clear(Color.FromArgb(45,65,95));
                Bar(image,944,312,16,false);
                assert(Vision.FindSideBars(new Pixels(image)).Count==0,"屏缘仅红色特效没有上下白边不算血条");
                using(var g=Graphics.FromImage(image))g.Clear(Color.FromArgb(45,65,95));
                Bar(image,0,245,17,true);
                assert(Vision.FindSideBars(new Pixels(image)).Count==1,"左屏缘世界区域也能接管截断敌条");
                using(var g=Graphics.FromImage(image))g.Clear(Color.FromArgb(45,65,95));
                Bar(image,890,135,60,true);Bar(image,0,385,60,true);
                assert(Vision.FindSideBars(new Pixels(image)).Count==0,"右上榜单和左下队伍位置不会进入侧边敌条探测");
            }
            string path=Path.Combine(samples,"edge-enemy-final-0510.png");
            if(File.Exists(path))using(var source=new Bitmap(path)) {
                var settings=new Settings{Heal=false,Transform=false,AutoTeleportReset=false};
                var observed=new Vision(settings).Read(source);
                assert(observed.Enemy!=null && observed.Enemy.X>.97 && observed.Enemy.EdgeClipped,"本轮最终实图右边缘真实敌条恢复，保留截断来源");
                var input=new FakeInput();var bot=new Controller(settings,input,0);bot.Tick(observed,.1);
                assert(bot.Phase==Phase.Combat && input.LeftHeld && input.Steering>0,"真实侧边截断条能进入战斗，向右找回并请求普攻");
            }
        }
    }
}
