using System;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class Controller054Checks {
        private static int Taps(FakeInput input,Keys key){return input.Events.FindAll(e=>e=="tap:"+key).Count;}
        private static int Clicks(FakeInput input){return input.Events.FindAll(e=>e=="click").Count;}
        private static bool Moving(FakeInput input){return input.Held.Contains(Keys.W)||input.Held.Contains(Keys.A)||input.Held.Contains(Keys.S)||input.Held.Contains(Keys.D);}
        private static Observation EnemyFrame(double x){return new Observation{Health=.8,Enemy=new Enemy{X=x,Y=.6}};}
        internal static void Run(Action<bool,string> assert) {
            var settings=new Settings{Heal=false,AutoTeleportReset=false};
            var input=new FakeInput();var bot=new Controller(settings,input,0);
            var enemy=EnemyFrame(.5);enemy.Hud.BattleVisible=true;
            bot.Tick(enemy,.1);enemy.Hud.BattleVisible=false;
            for(int i=1;i<=16;i++)bot.Tick(enemy,.1+i*.25);
            enemy.Hud.TransformReady=true;bot.Tick(enemy,4.5);bot.Tick(enemy,4.9);
            assert(bot.TransformAttempts==1 && Taps(input,Keys.Oemtilde)==1 && input.LeftHeld,"入战提示消失数秒后化形图标才就绪，仍能借助已确认战斗触发");
            assert(bot.TransformGateReason=="remembered-combat-with-recent-evidence","化形监控准确标注使用了持续战斗记忆");
            for(int i=20;i<=180;i++)bot.Tick(enemy,i*.25);
            assert(bot.TransformAttempts==2,"持续可见敌人在长战斗中允许化形冷却恢复后再次使用");

            input=new FakeInput();bot=new Controller(settings,input,0);enemy=EnemyFrame(.5);enemy.Hud.BattleVisible=true;
            bot.Tick(enemy,.1);enemy.Hud.BattleVisible=false;
            for(int i=1;i<=244;i++)bot.Tick(enemy,i*.25);
            enemy.Hud.TransformReady=true;bot.Tick(enemy,61.25);bot.Tick(enemy,61.65);
            assert(Taps(input,Keys.Oemtilde)==0 && !bot.BattleRemembered,"即使敌条一直存在，60秒无新的直接战斗证据后化形授权也会硬失效");

            input=new FakeInput();bot=new Controller(settings,input,0);enemy=EnemyFrame(.5);enemy.Hud.BattleVisible=true;
            bot.Tick(enemy,.1);enemy.Hud.BattleVisible=false;enemy.Hud.BattleEnded=true;enemy.Hud.TransformReady=true;
            bot.Tick(enemy,.4);bot.Tick(enemy,.8);enemy.Hud.BattleEnded=false;bot.Tick(enemy,1.2);bot.Tick(enemy,1.6);
            assert(Taps(input,Keys.Oemtilde)==0 && !bot.BattleRemembered,"退出战斗明确取消授权，残留敌条不能让波浪号打开化形选择");

            input=new FakeInput();bot=new Controller(settings,input,0);enemy=EnemyFrame(.72);enemy.Hud.BattleVisible=true;bot.Tick(enemy,.1);
            var absent=new Observation{Health=.8};bot.Tick(absent,.7);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && input.Steering>0 && !Moving(input) && bot.ReacquireCount==1,"右侧怪物冲出画面后保持普攻并向最后方向找回，避免原地停止输出");
            int skillBefore=Taps(input,Keys.D1)+Taps(input,Keys.D2)+Taps(input,Keys.D3)+Taps(input,Keys.D4)+Taps(input,Keys.D5)+Taps(input,Keys.R);
            bool held=true,sawOpposite=false,sawTab=false;
            for(int i=8;i<=44;i++){bot.Tick(absent,i*.1);held &= input.LeftHeld;sawOpposite |= input.Steering<0;sawTab |= Taps(input,Keys.Tab)>0;}
            int skillAfter=Taps(input,Keys.D1)+Taps(input,Keys.D2)+Taps(input,Keys.D3)+Taps(input,Keys.D4)+Taps(input,Keys.D5)+Taps(input,Keys.R);
            assert(held && sawOpposite && !sawTab && skillAfter>skillBefore && bot.TargetTabSuppressedCount>0,"丢目标追索先看向原方向和另一侧，短暂遮挡期间不Tab切怪，普攻和常规技能继续输出");
            bot.Tick(EnemyFrame(.36),4.5);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && input.Steering<0 && String.IsNullOrEmpty(bot.ReacquireStage),"重新发现敌条位置立即结束追索并朝实际敌人转向");
            bot.Tick(new Observation{Health=.8,Hud=new HudObservation{BattleEnded=true}},4.7);
            assert(!input.LeftHeld && bot.Phase==Phase.LookAround,"追索中出现退出战斗提示立即停止战斗输出并扫视附近");

            input=new FakeInput();bot=new Controller(settings,input,0);enemy=EnemyFrame(.72);enemy.Hud.BattleVisible=true;bot.Tick(enemy,.1);
            var staleTop=new Observation{Health=.8,TopTarget=true};
            for(int i=7;i<=91;i++)bot.Tick(staleTop,i*.1);
            assert(bot.Phase==Phase.LookAround && !input.LeftHeld && bot.NearbyScanCount==1 && bot.NoCombatSeconds>8,"屏幕外残留目标框不能无限维持原地追索，八秒后进入有限附近扫描");

            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(EnemyFrame(.5),.1);
            bot.Tick(new Observation{Health=.8,Hud=new HudObservation{BattleEnded=true}},1.5);
            var interact=new Observation{Health=.8,F=true};bot.Tick(interact,1.6);
            assert(Taps(input,Keys.F)==1 && bot.InteractionCount==1 && input.Steering==0 && !input.LeftHeld,"战后左右扫视时出现灯笼或宝箱F提示优先停止镜头并交互");
            for(int i=17;i<=60;i++)bot.Tick(interact,i*.1);
            assert(Taps(input,Keys.F)==1,"同一个连续显示的F提示只交互一次，防止反复打开面板");
            bot.Tick(absent,6.1);bot.Tick(absent,7);bot.Tick(interact,7.1);
            assert(Taps(input,Keys.F)==2,"旧提示消失后新F提示重新允许交互");

            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(interact,.1);
            enemy=EnemyFrame(.5);bot.Tick(enemy,.4);bot.Tick(enemy,1.4);
            bot.Tick(new Observation{Health=.8,F=true,Hud=new HudObservation{BattleEnded=true}},1.5);bot.Tick(interact,2.3);
            assert(Taps(input,Keys.F)==1 && bot.Phase==Phase.InteractionWait,"F提示消失重现也不能打断当前四秒开启等待");
            bot.Tick(interact,4.2);bot.Tick(interact,4.3);
            assert(Taps(input,Keys.F)==2,"等待中F提示消失仍完成去抖，四秒结束后下一只宝箱可以交互");
            input=new FakeInput();bot=new Controller(settings,input,0);enemy=EnemyFrame(.5);enemy.F=true;bot.Tick(enemy,.1);bot.Tick(enemy,.4);
            assert(Taps(input,Keys.F)==1 && !input.LeftHeld && bot.Phase==Phase.InteractionWait,"战斗中看到真实F提示也交互一次，并暂停普攻等待完整开启");
            bot.Tick(enemy,4.2);
            assert(Taps(input,Keys.F)==1 && input.LeftHeld && bot.Phase==Phase.Combat,"四秒开启等待结束后当前怪物立即恢复持续普攻");

            input=new FakeInput();bot=new Controller(settings,input,0);enemy=EnemyFrame(.7);enemy.Hud.BattleVisible=true;bot.Tick(enemy,.1);
            var hurt=new Observation{Health=.8};
            for(int i=2;i<=96;i++){hurt.Health=.8-Math.Floor(i/6.0)*.03;bot.Tick(hurt,i*.1);}
            assert(bot.Phase==Phase.Combat && input.LeftHeld && bot.ReacquireCount>=2,"视野外仍持续受伤时重新转向追索且不断普攻，不按八秒误判脱战");

            settings=new Settings{Heal=false,AutoTeleportReset=true};input=new FakeInput();bot=new Controller(settings,input,0);
            for(int i=0;i<240;i++)bot.Tick(absent,i*.25);
            assert(Taps(input,Keys.M)==0,"未满一分钟不打开地图重置位置");
            bot.Tick(absent,60);
            assert(Taps(input,Keys.M)==0 && bot.ResetReviewStage=="Scan" && !Moving(input),"一分钟未进入战斗时先停步检查左右，不能直接打开地图");
            double resetAt=ResetReview0519Checks.AdvanceUntilReset(bot,input,absent,60);
            assert(Taps(input,Keys.M)==1 && bot.Phase==Phase.PositionReset && bot.ResetAttempts==1 && !Moving(input) && !input.LeftHeld,"有限周边检查结束后释放动作并按M启动位置重置");
            var missingMap=new Observation{Health=-1,Map=new MapObservation{Evidence="missing-map-model"}};
            for(int i=1;i<=24;i++)bot.Tick(missingMap,resetAt+i*.25);
            assert(Clicks(input)==0 && bot.ResetFailures==1,"地图模板缺失时不根据固定坐标乱点，等待超时后放弃本次重置");
            for(int i=25;i<160;i++)bot.Tick(absent,resetAt+i*.25);
            assert(Taps(input,Keys.M)==1,"一次重置失败后保留重试间隔，避免每帧打开地图");

            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(absent,60);
            resetAt=ResetReview0519Checks.AdvanceUntilReset(bot,input,absent,60);
            var unknownDestination=new Observation{Health=-1,Map=new MapObservation{Visible=true,Evidence="map-visible-destination-unmatched"}};
            bot.Tick(unknownDestination,resetAt+.2);for(int i=2;i<=60;i++)bot.Tick(unknownDestination,resetAt+i*.2);
            assert(Clicks(input)==0 && bot.ResetFailures==1 && Taps(input,Keys.Escape)>=1,"已打开地图但指定地名与漩涡未确认时不点击任何传送点");

            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(absent,60);
            resetAt=ResetReview0519Checks.AdvanceUntilReset(bot,input,absent,60);
            bot.Tick(new Observation{Health=0,Hud=new HudObservation{DeathVisible=true}},resetAt+.2);
            assert(bot.Phase==Phase.ReviveWait && Clicks(input)==0 && !Moving(input),"地图重置中死亡优先转入复活并取消传送操作");
            input=new FakeInput();bot=new Controller(settings,input,0);enemy=EnemyFrame(.5);
            for(int i=0;i<=240;i++)bot.Tick(enemy,i*.25);
            ResetReview0519Checks.AdvanceUntilReset(bot,input,enemy,60);
            assert(Taps(input,Keys.M)==1 && bot.Phase==Phase.PositionReset,"仅有远处敌条却始终无真实入战证明不能永久阻止有限尝试后的传送");
        }
    }
}
