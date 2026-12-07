using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class TradeControllerChecks {
        private static Settings Options(){return new Settings{Heal=false,AutoTeleportReset=false,Transform=false,Interact=true};}
        private static Observation Trade(){return new Observation{Health=1,F=true,Interaction=new InteractionObservation{Visible=true,Kind="Trade",X=.63,Y=.55}};}
        private static int FCount(FakeInput input){return input.Events.FindAll(e=>e=="tap:F").Count;}
        internal static void Run(Action<bool,string> assert,string samples) {
            Run(assert);
            string path=Path.Combine(samples,"ground-yellow-filled-0511.png");if(!File.Exists(path))return;
            using(var image=new Bitmap(path)) {
                var settings=Options();var observation=new Vision(settings).Read(image,1,true);
                var input=new FakeInput();var bot=new Controller(settings,input,0);bot.Tick(observation,1);
                assert(observation.Interaction.Kind=="Trade" && observation.GroundHazard.Visible && bot.TradeInteractionBlocked &&
                    bot.DodgeQCount==1 && FCount(input)==0 && bot.Phase!=Phase.InteractionWait,
                    "本轮真实黄圈与F交易同帧：完整识别管线请求一次Q，交易不按F也不进入四秒等待");
            }
        }
        internal static void Run(Action<bool,string> assert) {
            var input=new FakeInput();var bot=new Controller(Options(),input,0);var observed=Trade();
            for(int i=1;i<=80;i++)bot.Tick(observed,i*.1);
            assert(FCount(input)==0 && bot.InteractionCount==0 && bot.Phase!=Phase.InteractionWait && bot.TradeIgnoredCount==1,
                "持续F交易只记录一次忽略，不按F、不进入四秒等待");
            observed.Interaction.Kind="Generic";bot.Tick(observed,8.1);
            observed.F=false;bot.Tick(observed,8.2);observed.F=true;bot.Tick(observed,8.5);
            assert(FCount(input)==0 && bot.TradeInteractionBlocked,"同一交易横幅文字暂漏或短闪后不降级为可按的普通F");
            observed.F=false;bot.Tick(observed,8.6);bot.Tick(observed,9.5);
            observed.F=true;bot.Tick(observed,9.6);
            assert(FCount(input)==1 && !bot.TradeInteractionBlocked && bot.Phase==Phase.InteractionWait,
                "交易提示完整消失后出现的普通F仍可交互");

            input=new FakeInput();bot=new Controller(Options(),input,0);observed=Trade();
            observed.Enemy=new Enemy{X=.7,Y=.55};observed.G=true;
            observed.GroundHazard=new GroundHazardObservation{Visible=true,Confidence=.95};bot.Tick(observed,.1);
            assert(FCount(input)==0 && input.LeftHeld && input.Events.Contains("tap:G") && input.Events.Contains("tap:Q"),
                "交易排除不阻止应战、白圈G或黄圈Q");
            observed.Interaction.Kind="Capture";bot.Tick(observed,.2);
            assert(FCount(input)==1 && bot.CaptureCount==1 && bot.LastInteractionKind=="Capture",
                "同位置明确变为捕捉文本后允许立即F捕捉");

            input=new FakeInput();bot=new Controller(Options(),input,0);observed=Trade();bot.Tick(observed,.1);
            observed.Interaction.Kind="Chest";bot.Tick(observed,.2);
            assert(FCount(input)==1 && bot.LastInteractionKind=="Chest","明确开启宝箱文本可替换旧交易提示，仍执行开启等待");
            input=new FakeInput();bot=new Controller(Options(),input,0);observed=Trade();bot.Tick(observed,.1);
            observed.Interaction.Kind="Generic";observed.Interaction.X=.30;bot.Tick(observed,.2);
            assert(FCount(input)==1,"另一位置的新普通F不被旧交易横幅身份阻挡");
        }
    }
}
