using System;

namespace QijieFarm {
    internal static class InterruptControllerChecks {
        private static Observation Cue() {return new Observation{Health=.8,Hud=new HudObservation{InterruptE=true}};}
        private static int Taps(FakeInput input) {return input.Events.FindAll(e=>e=="tap:E").Count;}
        internal static void Run(Action<bool,string> assert) {
            var settings=new Settings{Heal=false,AutoTeleportReset=false,Transform=false};
            var input=new FakeInput();var bot=new Controller(settings,input,0);var cue=Cue();
            bot.Tick(cue,.1);bot.Tick(cue,.2);bot.Tick(cue,1);
            assert(Taps(input)==1 && bot.InterruptCount==1,"可见打断E提示无需先锁敌，持续显示只按一次");
            bot.Tick(new Observation{Health=.8},1.1);bot.Tick(cue,1.3);
            assert(Taps(input)==1,"E提示短暂漏检不重复按键");
            bot.Tick(new Observation{Health=.8},1.4);bot.Tick(new Observation{Health=.8},1.8);bot.Tick(cue,1.9);
            assert(Taps(input)==2,"非战斗期间也更新E提示消失状态，新提示可以再次触发");

            input=new FakeInput();bot=new Controller(settings,input,0);cue=Cue();cue.F=true;
            bot.Tick(cue,.1);
            assert(Taps(input)==1 && bot.InteractionCount==0,"打断提示优先于尚未开始的普通F等待");
            cue.Interaction.Kind="Capture";bot.Tick(cue,.5);
            assert(bot.CaptureCount==1 && Taps(input)==1,"已确认捕捉当帧不会追加E");

            input=new FakeInput();bot=new Controller(settings,input,0);
            bot.Tick(new Observation{Health=.8,F=true,Interaction=new InteractionObservation{Visible=true,Kind="Chest"}},.1);
            cue=Cue();bot.Tick(cue,.2);bot.Tick(cue,4.09);
            assert(Taps(input)==0 && bot.Phase==Phase.InteractionWait,"E提示不打断已开始的完整开箱等待");
            bot.Tick(cue,4.1);
            assert(Taps(input)==1,"开箱等待完成后仍可见的E提示立即响应");

            input=new FakeInput();bot=new Controller(settings,input,0);cue=Cue();cue.Map.Visible=true;bot.Tick(cue,.1);
            assert(Taps(input)==0,"地图界面不响应E");
            cue.Map.Visible=false;cue.Hud.DeathVisible=true;bot.Tick(cue,.2);
            assert(Taps(input)==0,"死亡界面不响应E");
        }
    }
}
