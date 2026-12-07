using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    // User-confirmed regions are tested in their original context. Event screenshots
    // contain old diagnostic rectangles; those rectangles are never name templates.
    internal static class ReviewedNamesChecks {
        private static Bitmap Load(string root,string source) {
            using(var image=new Bitmap(Path.Combine(root,"names-reviewed-0518-"+source+".png")))
                return image.Width==1922?image.Clone(new Rectangle(1,31,1920,1080),image.PixelFormat):(Bitmap)image.Clone();
        }
        private static bool AtReviewedEnemy(List<NamedEnemy> names) {
            return names.Exists(n=>n.Box.IntersectsWith(new Rectangle(101,185,34,15)) && n.X>=.115 && n.X<=.155 && n.Y>=.34 && n.Y<=.37);
        }
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            if(!File.Exists(Path.Combine(sampleRoot,"names-reviewed-0518-tab.png")))return;
            var detector=new MonsterNameVision(Path.Combine(Path.GetDirectoryName(sampleRoot),"models"));
            using(var original=Load(sampleRoot,"tab")) {
                var found=detector.Read(new Pixels(original));
                assert(found.Count==1 && AtReviewedEnemy(found),"人工A10：灰雾中暗红境界与小字共同恢复左侧真实怪物，雕像不增报");
                assert(found[0].Evidence.Contains("字形") && found[0].Evidence.Contains("红色境界"),"人工A10：仍保留两字字形和独立境界证据，不把身体外观作名称");
                foreach(var erased in new[]{new Rectangle(106,178,36,9),new Rectangle(101,186,26,12)})using(var masked=(Bitmap)original.Clone()) {
                    using(var graphics=Graphics.FromImage(masked))using(var brush=new SolidBrush(Color.FromArgb(66,65,80)))graphics.FillRectangle(brush,erased);
                    assert(!AtReviewedEnemy(detector.Read(new Pixels(masked))),"人工A10：删掉境界或名称任一证据后不得只凭怪物轮廓确认："+erased);
                }
                using(var cue=original.Clone(new Rectangle(100,178,47,23),original.PixelFormat))foreach(int x in new[]{35,440,820})using(var scene=new Bitmap(960,540)) {
                    using(var graphics=Graphics.FromImage(scene)){graphics.Clear(Color.FromArgb(67,67,81));graphics.DrawImageUnscaled(cue,x,260);}
                    var shifted=detector.Read(new Pixels(scene));
                    assert(shifted.Count==1 && Math.Abs(shifted[0].Box.X-(x+7))<4 && Math.Abs(shifted[0].Box.Y-267)<4,"人工A10：暗淡名称在左右边缘及中央均识别，不依赖原位置："+x);
                }
                // Integer image enlargement has the same underlying glyph raster;
                // it exercises normalization without pretending to create new detail.
                using(var large=new Bitmap(1920,1080)) {
                    using(var graphics=Graphics.FromImage(large)){graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;graphics.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;graphics.DrawImage(original,0,0,1920,1080);}
                    assert(AtReviewedEnemy(detector.Read(new Pixels(large))),"人工A10：1920像素截图归一化后保留相同名称证据");
                }
                var settings=new Settings{Heal=false,AutoTeleportReset=false,Transform=true};
                var observation=new Vision(settings).Read(original,.1,true);
                assert(AtReviewedEnemy(observation.NamedEnemies) && observation.Enemy!=null && observation.Enemy.NameConfirmed,"人工A10：真实名称进入完整Vision直接敌人选择");
                var input=new FakeInput();var controller=new Controller(settings,input,0);controller.Tick(observation,.1);
                assert(controller.Phase==Phase.Combat && controller.AttackRequested && input.LeftHeld,"人工A10：左侧真实小怪进入战斗输出而非继续等待外观运动");
                assert(!controller.TransformCombatConfirmed && controller.TransformAttempts==0,"人工A10：新恢复的名称仍不能单独授权化形");
            }
            string[] sources={"capture","reacquire","tab","search","chests","capture"};
            string[] labels={"A04石块场景道具","A05远处背景","A06不可交互雕像","A07大石头","A08浮空平台边缘","A09石头背景"};
            Rectangle[] regions={new Rectangle(539,182,58,45),new Rectangle(477,99,40,51),new Rectangle(682,99,147,252),new Rectangle(500,286,202,139),new Rectangle(473,180,249,95),new Rectangle(574,302,47,52)};
            for(int i=0;i<sources.Length;i++)using(var image=Load(sampleRoot,sources[i])) {
                var region=regions[i];var found=detector.Read(new Pixels(image));
                assert(!found.Exists(n=>n.Box.IntersectsWith(region)),"人工负例区域不当作怪物名称："+labels[i]);
            }
            // This screenshot also contains real world names to the left of the
            // death panel. It is not an unconditional whole-frame name negative.
            using(var full=new Bitmap(Path.Combine(sampleRoot,"death-ready.png")))using(var client=full.Clone(new Rectangle(1,31,1920,1080),full.PixelFormat)) {
                var names=detector.Read(new Pixels(client));
                assert(names.TrueForAll(n=>n.X<.66),"死亡统计面板文字不作世界怪物，左侧真实名字仍可被感知");
                var settings=new Settings{Heal=false,AutoTeleportReset=false};var observation=new Vision(settings).Read(client,.1,true);
                var input=new FakeInput();var controller=new Controller(settings,input,0);controller.Tick(observation,.1);
                assert(observation.Hud.DeathVisible && observation.NamedEnemies.Count==0 && controller.Phase==Phase.ReviveWait && !input.LeftHeld && !controller.AttackRequested,"真实死亡画面优先复活等待，不能因背景名称继续攻击");
            }
        }
    }
}
