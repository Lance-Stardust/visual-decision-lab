using System;
using System.Drawing;
using System.Drawing.Text;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class InterruptTextChecks {
        // Generated lettering verifies small-word layout/letter discrimination.
        // DuanInterruptChecks separately covers the real large game glyph; real
        // combat screenshots below are independent false-positive fixtures.
        private static Bitmap Prompt(string text,string face,int size,Color color,int x,int y) {
            var image=new Bitmap(960,540);
            using(var g=Graphics.FromImage(image))using(var font=new Font(face,size,FontStyle.Regular,GraphicsUnit.Pixel))using(var brush=new SolidBrush(color)) {
                g.Clear(Color.FromArgb(35,48,59));g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.DrawString(text,font,brush,x,y,StringFormat.GenericTypographic);
            }
            return image;
        }
        internal static void Run(Action<bool,string> assert,HudVision hud,string sampleRoot) {
            foreach(string face in new[]{"Microsoft YaHei","SimHei","SimSun","KaiTi"})foreach(int size in new[]{12,16})foreach(string phrase in new[]{"打断 E","E 打断","按 E 打断技能","立即打断 E 技能"})using(var image=Prompt(phrase,face,size,Color.White,400,245)) {
                var o=hud.Read(new Pixels(image));
                assert(o.InterruptE && o.InterruptConfidence>=.73 && o.InterruptEvidence.StartsWith("interrupt-text-"),"合成文字打断提示支持前后排列及周围说明："+phrase+" "+face+" "+size+" "+o.InterruptEvidence);
                assert(o.InterruptX>.35 && o.InterruptX<.65 && o.InterruptY>.40 && o.InterruptY<.60,"文字提示记录相邻 E 位置，不引用底部技能键位");
            }
            using(var image=Prompt("打断 E","Microsoft YaHei",14,Color.FromArgb(238,201,120),310,360)) {
                var o=hud.Read(new Pixels(image));assert(o.InterruptE,"合成金色打断文字与相邻 E 也可识别");
            }
            foreach(string phrase in new[]{"E","打断","打断 F","打断 G","打扰 E","普攻 E","头目 E","打断 R","打断 C","打断 B"})using(var image=Prompt(phrase,"Microsoft YaHei",16,Color.White,400,245))
                assert(!hud.Read(new Pixels(image)).InterruptE,"合成近似文字或错误按键不能触发 E："+phrase);
            foreach(string phrase in new[]{"打断 F","打断 G","打扰 E","普攻 E"})using(var image=Prompt(phrase,"KaiTi",16,Color.White,400,245))
                assert(!hud.Read(new Pixels(image)).InterruptE,"楷体近似文字仍受两个汉字与E字形约束："+phrase);
            foreach(Point point in new[]{new Point(90,495),new Point(380,498),new Point(800,135),new Point(30,120)})using(var image=Prompt("打断 E","Microsoft YaHei",14,Color.White,point.X,point.Y))
                assert(!hud.Read(new Pixels(image)).InterruptE,"技能栏、聊天、任务和排行榜中的打断说明不触发："+point);
            using(var image=Prompt("打断                  E","Microsoft YaHei",16,Color.White,360,245))
                assert(!hud.Read(new Pixels(image)).InterruptE,"距离过远的 E 与打断文字不拼成操作提示");
            using(var image=new Bitmap(960,540)) {
                using(var g=Graphics.FromImage(image))using(var font=new Font("Arial",16,FontStyle.Regular,GraphicsUnit.Pixel)) {
                    g.Clear(Color.FromArgb(35,48,59));g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    for(int y=180;y<=360;y+=60)for(int x=250;x<=750;x+=50)g.DrawString("E",font,Brushes.White,x,y,StringFormat.GenericTypographic);
                }
                hud.Read(new Pixels(image));var watch=Stopwatch.StartNew();var o=hud.Read(new Pixels(image));watch.Stop();
                assert(!o.InterruptE,"密集的44个独立 E 缺少打断字样不能触发");
                assert(watch.Elapsed.TotalMilliseconds<350,"密集 E 字形洪泛按最多12候选进行文字搜索，不长期阻塞视觉帧");
            }
            foreach(string name in new[]{"hud-0513-0d00-event-dodge-q.png","hud-0513-0d00-event-g-cue.png","hud-0513-0d00-final.png","hud-0513-e776-event-transform.png","hud-0513-e776-event-transform-after-1s.png","hud-0513-e776-event-transform-after-3s.png","hud-0513-e776-event-capture-candidate.png","names-0512-event-named-enemy.png","names-0512-final.png","live055-event-transform-after-3s.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var image=new Bitmap(path))assert(!hud.Read(new Pixels(image)).InterruptE,"真实特效、世界文字、G 提示不冒充文字打断 E："+name);
            }
            ControllerChecks(assert,hud);
        }
        private static int ETaps(FakeInput input){return input.Events.FindAll(e=>e=="tap:E").Count;}
        private static void ControllerChecks(Action<bool,string> assert,HudVision hud) {
            HudObservation cue;using(var image=Prompt("按 E 打断技能","Microsoft YaHei",16,Color.White,400,245))cue=hud.Read(new Pixels(image));
            var settings=new Settings{Heal=false,AutoTeleportReset=false,Transform=false};
            var input=new FakeInput();var bot=new Controller(settings,input,0);var scene=new Observation{Health=1,Hud=cue};
            bot.Tick(scene,.1);bot.Tick(scene,.2);bot.Tick(scene,1);
            assert(cue.InterruptE && ETaps(input)==1 && bot.InterruptCount==1,"文字识别结果在无敌人名称/血条时也当帧发送一次 E，持续提示不连按");
            scene.Hud=new HudObservation();bot.Tick(scene,1.1);bot.Tick(scene,1.6);scene.Hud=cue;bot.Tick(scene,1.7);
            assert(ETaps(input)==2,"文字打断提示消失超过消抖窗口后重新出现可再次 E");
            foreach(string priority in new[]{"death","map","capture"}) {
                input=new FakeInput();bot=new Controller(settings,input,0);scene=new Observation{Health=1,Hud=new HudObservation{InterruptE=true}};
                scene.Hud.DeathVisible=priority=="death";scene.Map.Visible=priority=="map";
                if(priority=="capture"){scene.F=true;scene.Interaction.Kind="Capture";}
                bot.Tick(scene,.1);assert(ETaps(input)==0,"更高优先级界面/交互保留，不因新文字 E 路径抢按："+priority);
            }
            input=new FakeInput();bot=new Controller(settings,input,0);scene=new Observation{Health=1,F=true};scene.Interaction.Kind="Chest";bot.Tick(scene,.1);scene.Hud=cue;
            for(int i=2;i<=40;i++)bot.Tick(scene,i*.1);
            assert(ETaps(input)==0 && bot.Phase==Phase.InteractionWait && !input.LeftHeld,"已开始的完整四秒宝箱等待内文字 E 不提前恢复动作");
            scene.F=false;bot.Tick(scene,4.2);assert(ETaps(input)==1,"宝箱等待结束后仍可见的文字 E 正常触发");
        }
    }
}
