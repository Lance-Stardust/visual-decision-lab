using System;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class GroundHazardControllerChecks {
        private static Observation Cue(){return new Observation{Health=.8,GroundHazard=new GroundHazardObservation{Visible=true,Confidence=.9}};}
        internal static void Run(Action<bool,string> assert) {
            var settings=new Settings{Heal=false,AutoTeleportReset=false,Transform=false};
            var input=new FakeInput();var bot=new Controller(settings,input,0);
            var cue=Cue();bot.Tick(cue,.1);bot.Tick(cue,.2);bot.Tick(cue,1);
            assert(bot.DodgeQCount==1 && input.Events.FindAll(e=>e=="tap:Q").Count==1,"同一持续黄圈仅按一次Q，无敌人名称也响应");
            bot.Tick(new Observation{Health=.8},1.1);bot.Tick(cue,1.3);
            assert(bot.DodgeQCount==1,"黄圈短暂闪烁不会连按Q");
            bot.Tick(new Observation{Health=.8},1.4);bot.Tick(new Observation{Health=.8},2.2);bot.Tick(cue,2.3);
            assert(bot.DodgeQCount==2,"黄圈消失后新圈可以再次按Q");
            input=new FakeInput();bot=new Controller(settings,input,0);
            var opening=new Observation{Health=.8,F=true,Interaction=new InteractionObservation{Visible=true,Kind="Chest"}};
            bot.Tick(opening,.1);
            cue.Enemy=new Enemy{X=.2,Y=.6};cue.G=true;
            for(double t=.2;t<4;t+=.1)bot.Tick(cue,t);
            assert(bot.DodgeQCount==0 && bot.GCueCount==0 && !input.LeftHeld && input.Held.Count==0,"开启四秒内黄圈G和新怪都不打断开箱");
            bot.Tick(cue,4.2);
            assert(bot.DodgeQCount==1 && bot.GCueCount==1 && input.LeftHeld,"开箱等待结束仍有黄圈G时恢复响应并攻击");
            input=new FakeInput();bot=new Controller(settings,input,0);cue=Cue();cue.Map.Visible=true;bot.Tick(cue,.1);
            assert(bot.DodgeQCount==0,"地图界面不按Q");
            cue.Map.Visible=false;cue.Hud.DeathVisible=true;bot.Tick(cue,.2);
            assert(bot.DodgeQCount==0,"死亡界面不按Q");
            input=new FakeInput();bot=new Controller(settings,input,0);cue=Cue();cue.F=true;cue.Interaction=new InteractionObservation{Visible=true,Kind="Capture"};bot.Tick(cue,.1);
            assert(bot.CaptureCount==1 && bot.DodgeQCount==0,"捕捉按F的本帧不追加Q打断");
            cue.F=false;bot.Tick(cue,.2);assert(bot.DodgeQCount==1,"捕捉下一帧仍有危险圈即可Q");
            input=new FakeInput();bot=new Controller(settings,input,0);cue=Cue();cue.F=true;bot.Tick(cue,.1);
            assert(bot.DodgeQCount==1 && bot.InteractionCount==0,"黄圈与尚未开始的普通F同时出现时先Q");
        }
    }
}
