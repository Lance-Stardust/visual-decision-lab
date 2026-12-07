using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class SideEnemyControllerChecks {
        private static Settings Options(){return new Settings{Heal=false,AutoTeleportReset=false};}
        private static int Taps(FakeInput input,Keys key){return input.Events.FindAll(e=>e=="tap:"+key).Count;}
        private static bool SideResponse(Controller bot,FakeInput input){return bot.Phase==Phase.Combat && input.Steering<0 && input.LeftHeld && !input.Held.Contains(Keys.W);}
        private static Observation Side(){return new Observation{Health=1,Enemy=new Enemy{X=.10,Y=.39,NameConfirmed=true}};}

        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            RunSynthetic(assert);
            RunScreenshot(assert,sampleRoot);
        }

        internal static void RunSynthetic(Action<bool,string> assert) {
            var settings=Options();var input=new FakeInput();var bot=new Controller(settings,input,0);
            bot.Tick(Side(),.1);
            assert(SideResponse(bot,input) && Taps(input,Keys.Tab)==0,"左边缘命名怪无需运动证明立即左转普攻，未对准时不前进或Tab");

            input=new FakeInput();bot=new Controller(settings,input,0);
            var empty=new Observation{Health=1};double walkAt=0;
            for(int i=1;i<=50;i++){bot.Tick(empty,i*.1);if(input.Held.Contains(Keys.W)){walkAt=i*.1;break;}}
            assert(walkAt>0,"侧面寻敌回归先进入实际探索前行状态");
            bot.Tick(Side(),walkAt+.1);
            assert(SideResponse(bot,input),"探索前行途中识别左侧名字立即停止向前并转向怪物");

            input=new FakeInput();bot=new Controller(settings,input,0);double avoidAt=0;
            var obstructed=new Observation{Health=1,Navigation=new NavigationFrame{SceneSample=new byte[120],SceneTexture=10,Confidence=.8,CenterRisk=.8}};
            for(int i=1;i<=70;i++){bot.Tick(obstructed,i*.1);if(!String.IsNullOrEmpty(bot.NavigationNote) && input.Steering!=0 && bot.RecoveryCount==0){avoidAt=i*.1;break;}}
            assert(avoidAt>0,"侧面寻敌回归先进入障碍绕行状态");
            var side=Side();side.Navigation=obstructed.Navigation;bot.Tick(side,avoidAt+.1);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && !input.Held.Contains(Keys.W) && !String.IsNullOrEmpty(bot.NavigationNote),"绕障中出现侧面名字立即保持攻击，同时保留已经开始的绕障方向");

            input=new FakeInput();bot=new Controller(settings,input,0);double recoveryAt=0;
            var frozen=new Observation{Health=1,Navigation=new NavigationFrame{SceneSample=new byte[120],SceneTexture=10,Confidence=.1}};
            for(int i=1;i<=100;i++){bot.Tick(frozen,i*.1);if(bot.RecoveryCount>0){recoveryAt=i*.1;break;}}
            assert(recoveryAt>0,"侧面寻敌回归先进入卡住后的后退脱困状态");
            side=Side();side.Navigation=frozen.Navigation;bot.Tick(side,recoveryAt+.1);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && input.Held.Contains(Keys.S),"后退脱困中识别侧面名字开始普攻，但不因名称出现取消脱困重追墙面");

            input=new FakeInput();bot=new Controller(settings,input,0);
            bot.Tick(new Observation{Health=1,Enemy=new Enemy{X=.5,Y=.6}},.1);
            bot.Tick(new Observation{Health=1,Hud=new HudObservation{BattleEnded=true}},1.5);
            assert(bot.Phase==Phase.LookAround,"侧面寻敌回归先进入战后左右扫描状态");
            bot.Tick(Side(),1.7);
            assert(SideResponse(bot,input),"战后扫描发现左侧名字后停止既定扫视并转向怪物");

            input=new FakeInput();bot=new Controller(settings,input,0);side=Side();side.F=true;bot.Tick(side,.1);
            assert(bot.Phase==Phase.InteractionWait && !input.LeftHeld && input.Steering==0 && Taps(input,Keys.F)==1,"F提示与侧面怪同帧出现先交互并静止等待完整开启");
            bot.Tick(side,4.2);
            assert(SideResponse(bot,input) && Taps(input,Keys.F)==1,"四秒开启结束后立即朝侧面怪左转应敌，不重复F");
            input=new FakeInput();bot=new Controller(settings,input,0);side=Side();side.TopTarget=true;bot.Tick(side,.1);
            assert(SideResponse(bot,input),"已有顶部目标条不能阻止朝另一侧已识别名字转向");

            var names=new List<NamedEnemy>{new NamedEnemy{Kind="小妖",X=.11,Y=.35,Confidence=.95,Box=new Rectangle(73,180,20,12)}};
            var bars=new List<Rectangle>{new Rectangle(440,211,72,9),new Rectangle(72,197,62,9)};
            var named=Vision.PreferNamedEnemy(names,bars,960,540);
            assert(named!=null && named.NameConfirmed && named.X<.2 && named.Box==bars[1],"左侧名字只绑定名字下方邻近血条，更居中的无名红条不能抢走目标");
            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(new Observation{Health=1,Enemy=named,NamedEnemies=names,Bars=bars},.1);
            assert(SideResponse(bot,input),"名字优先选择产生的左侧血条位置实际驱动控制器向左转");
            bars.RemoveAt(1);named=Vision.PreferNamedEnemy(names,bars,960,540);
            assert(named!=null && named.NameConfirmed && named.X==names[0].X && named.Box==names[0].Box,"左侧名字没有敌条时仍使用名字定位，不能降级选择中央无名红条");
        }

        internal static void RunScreenshot(Action<bool,string> assert,string sampleRoot) {
            string path=Path.Combine(sampleRoot,"monster-names-side-client.png");
            using(var source=new Bitmap(path)) {
                var vision=new Vision(Options());var observed=vision.Read(source,1,false);
                assert(observed.Health>=0 && !observed.Map.Visible && !observed.Hud.DeathVisible,"真实侧面怪截图识别为可操作的游戏场景");
                assert(observed.NamedEnemies.Count>0 && observed.Enemy!=null && observed.Enemy.NameConfirmed && observed.Enemy.X<.30,"真实截图左侧头顶名称进入敌人选择，无需模型运动或先锁定");
                var input=new FakeInput();var bot=new Controller(Options(),input,0);bot.Tick(observed,1);
                assert(SideResponse(bot,input),"真实侧面怪截图经过完整Vision到Controller链路产生左转而非继续前行");
                var withCentralBar=new List<Rectangle>(observed.Bars);withCentralBar.Add(new Rectangle(444,210,72,9));
                var selected=Vision.PreferNamedEnemy(observed.NamedEnemies,withCentralBar,960,(int)Math.Round(source.Height*960.0/source.Width));
                assert(selected!=null && selected.NameConfirmed && selected.X<.30,"真实侧面名字与人工加入的中央无名红条同存时仍优先左侧命名怪");
                observed.Enemy=selected;input=new FakeInput();bot=new Controller(Options(),input,0);bot.Tick(observed,1);
                assert(SideResponse(bot,input),"中央无名红条干扰下完整选择结果仍左转且不按W");
            }
        }
    }
}
