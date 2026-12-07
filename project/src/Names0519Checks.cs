using System;
using System.Drawing;
using System.IO;
using System.Collections.Generic;

namespace QijieFarm {
    internal static class Names0519Checks {
        private static bool Has(List<NamedEnemy> names,int x,int y) {return names.Exists(n=>Math.Abs(n.Box.X-x)<=4 && Math.Abs(n.Box.Y-y)<=3 && n.Kind=="小妖");}
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            string crowd=Path.Combine(sampleRoot,"names-0519-gray-crowd.png");if(!File.Exists(crowd))return;
            var detector=new MonsterNameVision(Path.Combine(Path.GetDirectoryName(sampleRoot),"models"));
            using(var image=new Bitmap(crowd)) {
                var found=detector.Read(new Pixels(image));
                assert(found.Count==2 && Has(found,110,209) && Has(found,103,237),"0.5.19左侧灰白境界近怪恢复两只明确名称，雕像与宝箱不报怪");
                assert(found.Exists(n=>n.Evidence.Contains("灰白色境界")),"灰白境界路径明确记录完整境界字形与独立名称证据");
                using(var erased=(Bitmap)image.Clone()) {
                    using(var graphics=Graphics.FromImage(erased))using(var brush=new SolidBrush(Color.FromArgb(75,76,86)))graphics.FillRectangle(brush,115,198,37,9);
                    assert(!Has(detector.Read(new Pixels(erased)),110,209),"删去完整灰白境界后弱小字不能只凭身体外观确认");
                }
                using(var erased=(Bitmap)image.Clone()) {
                    using(var graphics=Graphics.FromImage(erased))using(var brush=new SolidBrush(Color.FromArgb(75,76,86)))graphics.FillRectangle(brush,108,207,20,12);
                    assert(!Has(detector.Read(new Pixels(erased)),110,209),"保留灰白境界但删去名称字形时不确认敌人");
                }
                foreach(int bracketX in new[]{116,147})using(var erased=(Bitmap)image.Clone()) {
                    using(var graphics=Graphics.FromImage(erased))using(var brush=new SolidBrush(Color.FromArgb(75,76,86)))graphics.FillRectangle(brush,bracketX,198,4,10);
                    assert(!Has(detector.Read(new Pixels(erased)),110,209),"灰白境界缺少任一独立括号时弱小字不确认："+bracketX);
                }
                using(var cue=image.Clone(new Rectangle(105,198,51,21),image.PixelFormat)) {
                    foreach(int x in new[]{25,450,825})using(var canvas=new Bitmap(960,540)) {
                        using(var graphics=Graphics.FromImage(canvas)){graphics.Clear(Color.FromArgb(76,78,90));graphics.DrawImageUnscaled(cue,x,265);}
                        assert(Has(detector.Read(new Pixels(canvas)),x+5,276),"灰白小字移到左右侧与中间仍识别："+x);
                    }
                    foreach(int x in new[]{-28,944})using(var canvas=new Bitmap(960,540)) {
                        using(var graphics=Graphics.FromImage(canvas)){graphics.Clear(Color.FromArgb(76,78,90));graphics.DrawImageUnscaled(cue,x,265);}
                        assert(detector.Read(new Pixels(canvas)).Count==0,"屏缘截断两字或独立境界时不凭残片猜怪："+x);
                    }
                    foreach(double scale in new[]{.85,.90,1.10,1.20})foreach(int x in new[]{35,440,820})using(var canvas=new Bitmap(960,540)) {
                        using(var graphics=Graphics.FromImage(canvas)){graphics.Clear(Color.FromArgb(76,78,90));graphics.DrawImage(cue,x,260,(int)Math.Round(cue.Width*scale),(int)Math.Round(cue.Height*scale));}
                        var resized=detector.Read(new Pixels(canvas));
                        assert(resized.Count==1 && resized[0].Kind=="小妖" && resized[0].Box.X>=x && resized[0].Box.X<=x+9 && resized[0].Box.Y>=267 && resized[0].Box.Y<=275,"灰白小字不同距离字号与侧面位置通过双重字形确认："+scale+"/"+x);
                    }
                    using(var canvas=new Bitmap(960,540)) {
                        using(var graphics=Graphics.FromImage(canvas)){graphics.Clear(Color.FromArgb(76,78,90));graphics.DrawImageUnscaled(cue,35,120);graphics.DrawImageUnscaled(cue,795,120);}
                        assert(detector.Read(new Pixels(canvas)).Count==0,"任务和附近高手UI中的相同灰白文字仍排除");
                    }
                }
                using(var source=new Bitmap(Path.Combine(sampleRoot,"field056-event-search-leg-214.png")))using(var player=source.Clone(new Rectangle(446,293,63,27),source.PixelFormat))using(var realm=image.Clone(new Rectangle(116,199,35,8),image.PixelFormat))using(var canvas=new Bitmap(960,540)) {
                    using(var graphics=Graphics.FromImage(canvas)){graphics.Clear(Color.FromArgb(76,78,90));graphics.DrawImageUnscaled(realm,425,199);graphics.DrawImageUnscaled(player,420,211);}
                    assert(detector.Read(new Pixels(canvas)).Count==0,"真实玩家名字配灰白境界也不能冒充小妖前缀");
                }
                var settings=new Settings{Heal=false,AutoTeleportReset=false,Transform=true};var observation=new Vision(settings).Read(image,.1,true);
                assert(observation.NamedEnemies.Count==2 && observation.Enemy!=null && observation.Enemy.NameConfirmed,"成群灰白近怪进入真实视觉优先级，绕过外观运动等待");
                var input=new FakeInput();var controller=new Controller(settings,input,0);controller.Tick(observation,.1);
                assert(controller.Phase==Phase.Combat && controller.AttackRequested && input.LeftHeld,"左侧灰白怪开始战斗输出，不继续等待满一分钟传送");
                assert(!controller.TransformCombatConfirmed && controller.TransformAttempts==0,"灰白名字仍不单独授予首次化形许可");
            }
            using(var image=new Bitmap(Path.Combine(sampleRoot,"names-0519-gray-untrained.png"))) {
                var found=detector.Read(new Pixels(image));
                assert(found.Count==1 && Has(found,272,192),"未参与裁模板的另一帧灰白小妖按正确位置恢复");
            }
            foreach(string file in new[]{"names-0519-negative-rock.png","names-0519-negative-owned.png"})using(var image=new Bitmap(Path.Combine(sampleRoot,file)))
                assert(detector.Read(new Pixels(image)).Count==0,"新灰白路径不把石台、任务UI或带倒计时所属信息的物体判为小妖："+file);
        }
    }
}
