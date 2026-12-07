using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal static class NamedEnemySelectionChecks {
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            var names=new List<NamedEnemy>{new NamedEnemy{Kind="小妖",X=.64,Y=.37,Box=new Rectangle(578,192,20,10)}};
            var bars=new List<Rectangle>{new Rectangle(440,210,60,4),new Rectangle(580,206,60,4)};
            var enemy=Vision.PreferNamedEnemy(names,bars,960,540);
            assert(enemy.NameConfirmed && enemy.Box==bars[1],"优先名称下方的敌条，旁边更居中的无名红条不抢走目标");
            bars.RemoveAt(1);enemy=Vision.PreferNamedEnemy(names,bars,960,540);
            assert(enemy.NameConfirmed && enemy.X==.64 && enemy.Box==names[0].Box,"名称下没有对应敌条时仍使用名称位置，不吸附旁边红条");
            bars.Add(new Rectangle(582,140,60,4));enemy=Vision.PreferNamedEnemy(names,bars,960,540);
            assert(enemy.Box==names[0].Box,"名称上方不相邻的红条不被配成同一个怪物");
            names.Clear();assert(Vision.PreferNamedEnemy(names,bars,960,540)==null,"没有名称时保留原有血条检测路径");
            names.Add(new NamedEnemy{Kind="小妖",X=.15,Y=.48,Box=new Rectangle(100,253,18,8)});
            names.Add(new NamedEnemy{Kind="头目",X=.50,Y=.23,Box=new Rectangle(450,118,18,8)});
            enemy=Vision.PreferNamedEnemy(names,new List<Rectangle>(),960,540);
            assert(enemy!=null && enemy.X==.15,"侧面较近的名称优先于正中央远处名称，避免绕过脸边的怪物");
            using(var source=new Bitmap(Path.Combine(sampleRoot,"monster-names-client.png"))) {
                var vision=new Vision(new Settings{Heal=false});var o=vision.Read(source,1,false);
                assert(o.NamedEnemies.Count==4 && o.Enemy!=null && o.Enemy.NameConfirmed,"完整视觉流程将四个真实头顶名称交给直接寻敌优先级");
                var input=new FakeInput();var bot=new Controller(new Settings{Heal=false,AutoTeleportReset=false},input,0);bot.Tick(o,1);
                assert(bot.Phase==Phase.Combat && input.LeftHeld && bot.SelectedObject==null,"真实小妖头目截图能直接驱动战斗接近，不进入运动等待或路过漫游");
                using(var marked=Vision.Annotate(source,o,new Settings()))marked.Save(Path.Combine(sampleRoot,"monster-names-recognized.png"));
            }
            using(var source=new Bitmap(Path.Combine(sampleRoot,"named-world-objects.png"))) {
                var vision=new Vision(new Settings{Heal=false});vision.Read(source,1,false);var o=vision.Read(source,1.3,false);
                assert(o.Objects.Count==2 && o.Objects.TrueForAll(x=>x.StableFrames>=2),"完整视觉流程稳定识别静止灯和鼎并分配轨迹");
                var input=new FakeInput();var bot=new Controller(new Settings{Heal=false,AutoTeleportReset=false},input,0);bot.Tick(o,1.3);
                assert(o.NamedEnemies.Count==1 && o.Enemy.NameConfirmed && bot.Phase==Phase.Combat && bot.SelectedObject==null && input.LeftHeld,"灯鼎同屏时优先应对前方已有名称和红色境界的怪物");
                using(var marked=Vision.Annotate(source,o,new Settings()))marked.Save(Path.Combine(sampleRoot,"named-objects-recognized.png"));
                using(var masked=(Bitmap)source.Clone()) {
                    using(var g=Graphics.FromImage(masked))g.FillRectangle(Brushes.Gray,440,130,70,30);
                    vision=new Vision(new Settings{Heal=false});vision.Read(masked,1,false);o=vision.Read(masked,1.3,false);
                    input=new FakeInput();bot=new Controller(new Settings{Heal=false,AutoTeleportReset=false},input,0);bot.Tick(o,1.3);
                    assert(o.NamedEnemies.Count==0 && o.Objects.Count==2 && bot.Phase==Phase.ApproachInteract && bot.SelectedObject!=null && !input.LeftHeld,"没有近怪名称时真实灯鼎截图会驱动主动靠近交互物体");
                }
            }
        }
    }
}
