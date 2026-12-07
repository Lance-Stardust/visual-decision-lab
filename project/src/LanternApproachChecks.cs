using System;
using System.Drawing;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class LanternApproachChecks {
        private static NamedWorldObject Lantern(int id,double x) {
            return new NamedWorldObject{Kind="Lantern",Name="神秘妖啼灯",TrackId=id,StableFrames=3,Confidence=.91,X=x,Y=.42,LabelBox=new Rectangle(290,219,49,13)};
        }
        private static Observation Scene(NamedWorldObject item) {
            var frame=new Observation{Health=1};if(item!=null)frame.Objects.Add(item);return frame;
        }
        private static bool Moving(FakeInput input) {return input.Held.Contains(Keys.W)||input.Held.Contains(Keys.S)||input.Held.Contains(Keys.A)||input.Held.Contains(Keys.D);}
        internal static void Run(Action<bool,string> assert) {
            var settings=new Settings{Heal=false,AutoTeleportReset=false};var input=new FakeInput();var bot=new Controller(settings,input,0);
            var lamp=Lantern(71,.5);bot.Tick(Scene(lamp),.1);bot.Tick(Scene(lamp),.3);
            assert(bot.Phase==Phase.ApproachInteract && input.Held.Contains(Keys.W),"灯名已确认且正前时实际开始靠近");
            foreach(double now in new[]{.8,1.5,2.6}) {
                bot.Tick(Scene(null),now);
                assert(bot.Phase==Phase.ApproachInteract && bot.SelectedObject==lamp && !Moving(input) && input.Steering==0 && !input.LeftHeld,"灯名被系统横幅遮挡时有界保留同一目标并停步停攻："+now);
            }
            bot.Tick(Scene(lamp),2.7);
            assert(bot.Phase==Phase.ApproachInteract && bot.ObjectApproachCount==1 && input.Held.Contains(Keys.W),"两秒遮挡后同轨迹完整灯名重现即继续靠近，不重新黑名单");
            assert(input.Events.FindAll(e=>e.StartsWith("tap:")).Count==0,"灯名遮挡与恢复不触发Tab/F或战斗技能试探");

            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(Scene(lamp),.1);
            bot.Tick(Scene(Lantern(72,.5)),1);
            assert(bot.SelectedObject==lamp && !Moving(input),"遮挡时出现另一个灯轨迹不能悄悄改追新目标");
            bot.Tick(Scene(null),2.7);
            assert(bot.Phase==Phase.Search && bot.ObjectAbandonCount==1 && bot.SelectedObject==null,"灯名丢失超过2.5秒仍有界放弃");
            bot.Tick(Scene(lamp),4);
            assert(bot.ObjectApproachCount==1 && bot.SelectedObject==null,"遮挡放弃后仍执行三秒冷却，避免快速重复靠近");
            bot.Tick(Scene(lamp),5.8);
            assert(bot.ObjectApproachCount==2 && bot.SelectedObject==lamp,"遮挡后的三秒冷却结束即可重试，不再错误禁追二十秒");

            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(Scene(lamp),.1);
            bot.Tick(Scene(null),2.1);bot.Tick(Scene(lamp),2.4);bot.Tick(Scene(lamp),8.2);
            assert(bot.ObjectAbandonCount==1 && bot.SelectedObject==null,"恢复灯名不重置八秒总靠近预算");
            bot.Tick(Scene(lamp),12);
            assert(bot.ObjectApproachCount==1 && bot.SelectedObject==null,"八秒仍未到达保留长冷却，不套用短遮挡重试");
        }
    }
}
