using System;
using System.Drawing;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class CollectibleControllerChecks {
        private static NamedWorldObject Item() {return new NamedWorldObject{Kind="Collectible",Name="青绿采集物",TrackId=400,X=.53,Y=.62,Confidence=.9,StableFrames=2,LabelBox=new Rectangle(497,301,24,34)};}
        private static Observation Frame(NamedWorldObject item){var o=new Observation{Health=1};o.Objects.Add(item);return o;}
        private static Controller Bot(FakeInput input){return new Controller(new Settings{Heal=false,AutoTeleportReset=false,Transform=false},input,0);}
        internal static void Run(Action<bool,string> assert) {
            var input=new FakeInput();var bot=Bot(input);var item=Item();var o=Frame(item);bot.Tick(o,.1);
            assert(bot.SelectedObject==item && input.Held.Contains(Keys.W) && !input.LeftHeld,"人工标注采集物稳定且近处时才低优先级靠近");
            assert(!input.Events.Contains("tap:F"),"物体外观本身不能授权盲按 F");
            o.F=true;bot.Tick(o,.2);
            assert(bot.InteractionCount==1 && bot.Phase==Phase.InteractionWait && !input.LeftHeld && input.Held.Count==0,"顺路到达真实 F 后释放动作并沿用开启等待");
            o.Enemy=new Enemy{X=.5,Y=.6};bot.Tick(o,2);
            assert(bot.Phase==Phase.InteractionWait && input.Held.Count==0 && !input.LeftHeld,"采集已按 F 后新敌人也不能打断四秒等待");

            input=new FakeInput();bot=Bot(input);item=Item();item.Y=.38;o=Frame(item);bot.Tick(o,.1);
            assert(bot.ObjectApproachCount==0,"远处采集物不专门追逐");
            item.Y=.62;item.LabelBox=new Rectangle(497,320,8,12);bot.Tick(o,.2);
            assert(bot.ObjectApproachCount==0,"仅出现在下方但尺寸极小的采集物不被认定为近处");

            input=new FakeInput();bot=Bot(input);o=Frame(Item());o.Objects.Add(new NamedWorldObject{Kind="Lantern",Name="神秘妖啼灯",TrackId=401,X=.7,Y=.4,Confidence=.8,StableFrames=2});bot.Tick(o,.1);
            assert(bot.SelectedObject!=null && bot.SelectedObject.Kind=="Lantern","灯鼎宝箱优先于更高分的采集物");
            input=new FakeInput();bot=Bot(input);o=Frame(Item());o.Enemy=new Enemy{X=.65,Y=.6};bot.Tick(o,.1);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && bot.ObjectApproachCount==0,"仅敌条也能优先于低优先级采集");
            input=new FakeInput();bot=Bot(input);o=Frame(Item());o.Enemy=new Enemy{X=.65,Y=.6,NameConfirmed=true};bot.Tick(o,.1);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && bot.ObjectApproachCount==0,"命名怪优先于采集物");
            input=new FakeInput();bot=Bot(input);o=Frame(Item());o.Enemy=new Enemy{X=.65,Y=.6};o.F=true;o.Interaction.X=.63;o.Interaction.Y=.61;bot.Tick(o,.1);
            assert(bot.Phase==Phase.Combat && bot.InteractionCount==0 && input.LeftHeld,"采集物和关联F首次同帧出现也不能抢先打断近怪战斗");
            input=new FakeInput();bot=Bot(input);o.Objects.Add(new NamedWorldObject{Kind="Cauldron",X=.52,Y=.6,Confidence=.95,StableFrames=2});bot.Tick(o,.1);
            assert(bot.InteractionCount==1,"同位置独立玄鼎身份不因其它采集外观而被阻止按F");

            input=new FakeInput();bot=Bot(input);o=Frame(Item());bot.Tick(o,.1);
            o.Unit=new UnitCandidate{X=.65,Y=.4,Box=new Rectangle(600,190,40,40),Confidence=.95,StableFrames=3,MotionConfirmed=true};o.F=true;bot.Tick(o,.3);
            assert(bot.SelectedObject==null && bot.InteractionCount==0 && bot.SelectedTarget==o.Unit,"靠近采集途中确认怪物运动时让出接近流程且不抢先按 F");

            input=new FakeInput();bot=Bot(input);o=Frame(Item());for(int i=1;i<=32;i++)bot.Tick(o,i*.1);
            assert(bot.ObjectApproachCount==1 && bot.ObjectAbandonCount==1 && bot.SelectedObject==null,"采集接近最多三秒未出现 F 即有界放弃");

            input=new FakeInput();bot=Bot(input);var empty=new Observation{Health=1};for(int i=1;i<=20;i++)bot.Tick(empty,i*.1);
            assert(input.Held.Contains(Keys.W),"采集回归前置：探索已进入完整前行段");
            bot.Tick(Frame(Item()),2.1);
            assert(bot.ObjectApproachCount==0 && input.Held.Contains(Keys.W),"普通采集物不打断已经开始的完整探索前行段");

            input=new FakeInput();bot=Bot(input);o=Frame(Item());o.Navigation=new NavigationFrame{SceneSample=new byte[120],SceneTexture=10,Confidence=.1};
            for(int i=1;i<=32;i++)bot.Tick(o,i*.1);
            o.Objects.Clear();var other=Item();other.TrackId=402;o.Objects.Add(other);for(int i=33;i<=40;i++)bot.Tick(o,i*.1);
            assert(bot.RecoveryCount>0 && bot.ObjectApproachCount==1 && bot.SelectedObject==null,"采集物不能取消无进展后的后退侧移脱困");

            input=new FakeInput();bot=Bot(input);o=Frame(Item());o.Navigation=new NavigationFrame{SceneSample=new byte[120],SceneTexture=10,Confidence=.8,CenterRisk=.8};
            for(int i=1;i<=8;i++)bot.Tick(o,i*.1);
            assert(bot.SelectedObject!=null && input.Steering!=0 && !input.Held.Contains(Keys.W),"采集遇障前置：已进入停步转向避障");
            double oldSteering=input.Steering;o.Enemy=new Enemy{X=.5,Y=.55,NameConfirmed=true};bot.Tick(o,.9);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && !input.Held.Contains(Keys.W) && input.Steering!=0 && Math.Sign(oldSteering)==Math.Sign(input.Steering),"采集避障中遇到新命名怪保持转向避障，同时开始攻击");
        }
    }
}
