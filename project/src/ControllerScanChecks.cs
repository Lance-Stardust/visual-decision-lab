using System;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class ControllerScanChecks {
        private static bool Moving(FakeInput input){return input.Held.Contains(Keys.W)||input.Held.Contains(Keys.A)||input.Held.Contains(Keys.S)||input.Held.Contains(Keys.D);}
        internal static void Run(Action<bool,string> assert) {
            var settings=new Settings{Heal=false,AutoTeleportReset=false};var input=new FakeInput();var bot=new Controller(settings,input,0);
            var enemy=new Observation{Health=.8,Enemy=new Enemy{X=.5,Y=.6}};var empty=new Observation{Health=.8};
            var ended=new Observation{Health=.8,Hud=new HudObservation{BattleEnded=true}};
            bot.Tick(enemy,.1);bot.Tick(ended,1.5);
            assert(bot.Phase==Phase.LookAround && !Moving(input) && !input.LeftHeld,"明确退出战斗后先原地查看附近，释放行走和攻击");
            bool left=false,right=false,alwaysStationary=true;int probes=0;bool leftScan=false;
            for(double t=1.6;t<8;t+=.1){int before=input.Events.FindAll(e=>e=="tap:Tab").Count;bot.Tick(empty,t);if(bot.Phase==Phase.LookAround){left|=input.Steering<0;right|=input.Steering>0;alwaysStationary &= !Moving(input);probes+=input.Events.FindAll(e=>e=="tap:Tab").Count-before;}else leftScan=true;}
            assert(left && right && alwaysStationary && probes==3,"附近扫描左右都查看且每个停稳方向只索敌一次，不往前走");
            assert(leftScan && bot.NearbyScanCount==1,"附近无目标时有限扫视结束，不原地无限扫描");
            for(double t=8;t<25;t+=.1)bot.Tick(empty,t);
            assert(bot.Phase==Phase.Search && bot.NearbyScanCount==1 && bot.SearchLegIndex>0,"扫视完拾取并进入漫游，无新战斗不重复战后扫视");

            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(enemy,.1);bot.Tick(ended,1.5);
            bot.Tick(new Observation{Health=.8,Enemy=new Enemy{X=.23,Y=.44}},1.7);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && input.Steering<0 && !Moving(input),"扫视发现侧面怪立即转向攻击，未对准时不盲目前进");
            bot.Tick(ended,3.1);
            assert(bot.Phase==Phase.Loot && bot.NearbyScanCount==1,"扫视被短暂血条打断后不马上重头再扫同一圈");

            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(enemy,.1);bot.Tick(ended,1.5);
            bot.Tick(new Observation{Health=0,Hud=new HudObservation{DeathVisible=true}},1.7);
            assert(bot.Phase==Phase.ReviveWait && input.Steering==0 && !Moving(input),"附近扫描中死亡立即取消镜头动作并进入复活流程");

            input=new FakeInput();bot=new Controller(settings,input,0);bool walking=false,stoppedByRock=false;int walkingFrames=0;
            for(double t=.1;t<5.5;t+=.1){var frame=new Observation{Health=.8};if(walking)frame.Unit=new UnitCandidate{X=.6,Y=.4,Confidence=.99,StableFrames=5,MotionConfirmed=false};bot.Tick(frame,t);if(input.Held.Contains(Keys.W)){walking=true;walkingFrames++;}if(walking && bot.Phase==Phase.ObserveTarget)stoppedByRock=true;if(walking && bot.SearchLegIndex>1)break;}
            assert(walkingFrames>=30 && !stoppedByRock && bot.PlannedWalkSeconds>=3 && bot.PlannedWalkSeconds<=4,"完整3至4秒漫游路段不会被新的未确认石块候选中途打断");
            for(double t=5.6;t<100;t+=.1)bot.Tick(empty,t);
            assert(bot.SearchLegIndex>=8 && bot.NearbyScanCount==0,"长期无目标仍推进多个探索路段，不触发无限战后扫视");
        }
    }
}
