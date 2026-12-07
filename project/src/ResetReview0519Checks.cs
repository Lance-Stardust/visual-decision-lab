using System;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class ResetReview0519Checks {
        private static int Taps(FakeInput input,Keys key){return input.Events.FindAll(e=>e=="tap:"+key).Count;}
        private static bool Moving(FakeInput input){return input.Held.Contains(Keys.W)||input.Held.Contains(Keys.A)||input.Held.Contains(Keys.S)||input.Held.Contains(Keys.D);}
        private static Settings Options(){return new Settings{Heal=false,AutoTeleportReset=true,Transform=true,AvoidObstacles=false,VisualSearch=false};}
        private static Observation Empty(){return new Observation{Health=.8};}
        private static Observation Named(double x){return new Observation{Health=.8,Enemy=new Enemy{X=x,Y=.46,NameConfirmed=true,NameKind="小妖"}};}
        internal static double AdvanceUntilReset(Controller bot,FakeInput input,Observation frame,double from) {
            for(int i=1;i<=85;i++) {
                double now=from+i*.2;bot.Tick(frame,now);
                if(bot.Phase==Phase.PositionReset)return now;
            }
            throw new InvalidOperationException("传送前检查未在有限预算内结束");
        }
        internal static void Run(Action<bool,string> assert) {
            var input=new FakeInput();var bot=new Controller(Options(),input,0);var empty=Empty();bot.Tick(empty,60);
            bool left=false,right=false,stopped=true,probeStopped=true;
            for(int i=1;i<=65 && bot.Phase!=Phase.PositionReset;i++) {
                int before=Taps(input,Keys.Tab);bot.Tick(empty,60+i*.1);
                left|=input.Steering<0;right|=input.Steering>0;stopped&=!Moving(input);
                if(Taps(input,Keys.Tab)>before)probeStopped&=input.Steering==0 && bot.StationaryObservation;
            }
            assert(left && right && stopped && probeStopped && Taps(input,Keys.Tab)==3,"传送前有限左右回中检查：停步转向，每方向实际停稳才Tab");
            assert(Taps(input,Keys.M)==1 && bot.ResetReviewCount==1 && bot.ResetReviewStage=="Ready","无敌人时检查一次后启动地图，不反复扫视拖延");

            input=new FakeInput();bot=new Controller(Options(),input,0);var named=Named(.2);named.Hud.TransformReady=true;bot.Tick(named,60);
            assert(bot.ResetReviewStage=="Engage" && Taps(input,Keys.M)==0 && input.LeftHeld && input.Steering<0,"一分钟到期同帧出现侧面名字，先转向和输出，不能由M抢占");
            named.Enemy.X=.5;named.GlobalMotionX=288;named.GlobalMotionConfidence=.95;
            bot.Tick(named,60.3);named.GlobalMotionX=0;
            for(int i=4;i<=97;i++)bot.Tick(named,60+i*.1);
            assert(Taps(input,Keys.Tab)>=1 && Taps(input,Keys.M)==0 && bot.NoCombatSeconds>=69 && bot.TransformAttempts==0,"对准名字后有获取机会，但名字与攻击请求不能刷新交战时间或授权化形");
            bot.Tick(named,70.1);
            assert(Taps(input,Keys.M)==1 && bot.ResetReviewStage=="Ready","持续名字始终未入战十秒后仍可传送，宽限不按帧续期");

            input=new FakeInput();bot=new Controller(Options(),input,0);bot.Tick(empty,60);bot.Tick(empty,60.3);bot.Tick(Named(.8),60.5);
            assert(bot.ResetReviewStage=="Engage" && input.Steering>0 && input.LeftHeld && Taps(input,Keys.M)==0,"传送前扫视途中发现侧面怪立即交给战斗转向");
            var real=Named(.8);real.Hud.BattleVisible=true;bot.Tick(real,60.8);
            real.Hud.BattleVisible=false;for(int i=1;i<=80;i++)bot.Tick(real,60.8+i*.2);
            assert(bot.ResetReviewStage=="Idle" && Taps(input,Keys.M)==0 && bot.NoCombatSeconds<1,"真实入战后取消旧传送检查并继续战斗");

            input=new FakeInput();bot=new Controller(Options(),input,0);bot.Tick(empty,60);bot.Tick(empty,60.3);bot.Tick(Named(.2),60.5);
            var hurt=Empty();hurt.Health=.7;bot.Tick(hurt,60.8);bot.Tick(hurt,61.0);
            assert(bot.ResetReviewStage=="Idle" && bot.NoCombatSeconds==0 && Taps(input,Keys.M)==0,"检查中的实际受伤更新交战时钟，取消传送宽限");

            input=new FakeInput();bot=new Controller(Options(),input,0);var top=Empty();top.TopTarget=true;bot.Tick(top,60);
            assert(bot.ResetReviewStage=="Scan","残留顶部目标框不单独申请十秒交战宽限");
            AdvanceUntilReset(bot,input,top,60);
            assert(Taps(input,Keys.M)==1 && bot.ResetReviewSeconds<8,"只有残留顶部条也能在有限扫描后重置");

            input=new FakeInput();bot=new Controller(Options(),input,0);var dead=Empty();dead.Health=0;dead.Hud.DeathVisible=true;bot.Tick(dead,58);
            bot.Tick(dead,140);bot.Tick(empty,140.1);bot.Tick(empty,141.1);bot.Tick(Named(.2),141.2);
            assert(bot.ReviveCount==1 && bot.NoCombatSeconds<1 && Taps(input,Keys.M)==0 && input.LeftHeld,"死亡等待超过一分钟，复活后从零计时，先攻击身边名字");

            input=new FakeInput();bot=new Controller(Options(),input,0);bot.Tick(empty,60);bot.Tick(dead,60.2);
            assert(bot.Phase==Phase.ReviveWait && input.Steering==0 && !Moving(input) && Taps(input,Keys.M)==0 && bot.ResetReviewStage=="Idle","死亡优先取消传送前扫视，禁止发地图和移动");

            input=new FakeInput();bot=new Controller(Options(),input,0);bot.Tick(empty,60);bot.Tick(empty,60.8);
            assert(Taps(input,Keys.M)==0 && Taps(input,Keys.Tab)==0 && input.Steering==0 && bot.ResetReviewStage=="Settle","一次0.8秒慢帧中断扫视只停稳，不把中断当完成直接传送");
            bot.Tick(empty,61.1);assert(Taps(input,Keys.Tab)==0,"慢帧后的补充索敌仍等待实际停稳时间");
            bot.Tick(empty,61.3);assert(Taps(input,Keys.Tab)==1 && Taps(input,Keys.M)==0,"补一次新鲜Tab后至少留下一帧观察结果");
            bot.Tick(Named(.2),61.5);assert(bot.ResetReviewStage=="Engage" && input.LeftHeld && Taps(input,Keys.M)==0,"慢帧补充索敌发现怪物仍给有限战斗机会");
            AdvanceUntilReset(bot,input,Named(.2),61.5);assert(Taps(input,Keys.M)==1,"慢帧补查和名字宽限仍有总界限，不反复重启扫描");

            foreach(string cue in new[]{"battle","capture","E","G","Q"}) {
                input=new FakeInput();bot=new Controller(Options(),input,0);bot.Tick(empty,60);
                double mapAt=AdvanceUntilReset(bot,input,empty,60);var fresh=cue=="battle"?Named(.25):Empty();
                fresh.Hud.BattleVisible=cue=="battle";fresh.F=cue=="capture";fresh.Interaction.Kind=cue=="capture"?"Capture":"Generic";
                fresh.Hud.InterruptE=cue=="E";fresh.G=cue=="G";fresh.GroundHazard.Visible=cue=="Q";
                bot.Tick(fresh,mapAt+.2);
                bool responded=cue=="battle"?input.LeftHeld:cue=="capture"?bot.CaptureCount==1:cue=="E"?bot.InterruptCount==1:cue=="G"?bot.GCueCount==1:bot.DodgeQCount==1;
                assert(responded && bot.ResetStage=="Cancelled" && bot.Phase!=Phase.PositionReset,"按M后地图尚未显示时，新战斗或即时提示能取消等待并响应："+cue);
                var delayedMap=Empty();delayedMap.Map.Visible=true;bot.Tick(delayedMap,mapAt+.4);
                assert(!Moving(input) && input.Steering==0 && !input.LeftHeld,"取消后地图延迟出现依然先停步处理UI："+cue);
            }
            foreach(string cue in new[]{"E","G","Q"}) {
                input=new FakeInput();bot=new Controller(Options(),input,0);
                for(int i=0;i<=55;i++)bot.Tick(empty,60+i*.1);
                var fresh=Empty();fresh.Hud.InterruptE=cue=="E";fresh.G=cue=="G";fresh.GroundHazard.Visible=cue=="Q";
                bot.Tick(fresh,65.6);
                bool responded=cue=="E"?bot.InterruptCount==1:cue=="G"?bot.GCueCount==1:bot.DodgeQCount==1;
                assert(responded && Taps(input,Keys.M)==0,"扫视完成同帧新提示不能刚按键又立即M抢占："+cue);
                bot.Tick(fresh,66.2);assert(Taps(input,Keys.M)==0,"新提示为地图保留至少一秒短宽限："+cue);
                AdvanceUntilReset(bot,input,fresh,66.2);
                assert(Taps(input,Keys.M)==1,"持续已消费提示不会无限延长传送等待："+cue);
            }

            input=new FakeInput();bot=new Controller(Options(),input,0);var opening=Empty();opening.F=true;opening.Interaction.Kind="Opening";bot.Tick(opening,60);
            var interruption=Named(.2);interruption.G=true;interruption.Hud.InterruptE=true;interruption.GroundHazard.Visible=true;
            for(int i=1;i<40;i++)bot.Tick(interruption,60+i*.1);
            assert(bot.Phase==Phase.InteractionWait && !Moving(input) && !input.LeftHeld && Taps(input,Keys.M)==0 && Taps(input,Keys.G)==0 && Taps(input,Keys.E)==0 && Taps(input,Keys.Q)==0,"传送计时到期仍完整等待开启四秒，新怪和提示不能抢占");
            bot.Tick(interruption,64.1);assert(input.LeftHeld && Taps(input,Keys.M)==0,"开启四秒后先恢复附近怪物攻击");

            input=new FakeInput();var options=Options();options.AutoTeleportReset=false;bot=new Controller(options,input,0);
            bot.Tick(Named(.5),.1);var ended=Empty();ended.Hud.BattleEnded=true;bot.Tick(ended,1.5);
            bool leftProbe=false;
            for(int i=16;i<29;i++){int before=Taps(input,Keys.Tab);bot.Tick(ended,i*.1);if(Taps(input,Keys.Tab)>before && bot.SearchPatternStage=="左侧停稳索敌")leftProbe=true;}
            assert(leftProbe && bot.TargetTabSuppressedCount==0,"退出横幅仍显示时不会吞掉战后左侧停稳Tab");
        }
    }
}
