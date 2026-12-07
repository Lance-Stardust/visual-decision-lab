using System;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class InteractionWaitChecks {
        private static Settings Options(){return new Settings{Heal=false,AutoTeleportReset=false};}
        private static int Taps(FakeInput input,Keys key){return input.Events.FindAll(e=>e=="tap:"+key).Count;}
        private static int ActionCount(FakeInput input){return input.Events.FindAll(e=>e.StartsWith("tap:") || e=="click").Count;}
        private static bool Idle(FakeInput input){return input.Held.Count==0 && !input.LeftHeld && input.Steering==0;}
        private static Observation Fight(double x){return new Observation{Health=1,Enemy=new Enemy{X=x,Y=.4,NameConfirmed=true}};}

        internal static void Run(Action<bool,string> assert) {
            var settings=Options();var input=new FakeInput();var bot=new Controller(settings,input,0);
            var scene=Fight(.5);bot.Tick(scene,.1);
            assert(input.LeftHeld && input.Held.Contains(Keys.W),"开启等待回归先建立正在前进与普攻的战斗输入");
            int before=input.Events.Count;scene.F=true;bot.Tick(scene,.2);
            var startEvents=input.Events.GetRange(before,input.Events.Count-before);
            assert(bot.Phase==Phase.InteractionWait && Idle(input) && Taps(input,Keys.F)==1,"战斗中按F立即释放前进普攻和镜头，进入专用开启等待");
            assert(startEvents.IndexOf("release")>=0 && startEvents.IndexOf("release")<startEvents.IndexOf("tap:F") && startEvents[startEvents.Count-1]=="tap:F","释放旧输入发生在F之前，F后同帧不追加攻击或技能");
            assert(bot.InteractionWaitRemaining==4 && bot.Status.Contains("4.0") && bot.SearchPatternStage=="等待交互开启","开启时状态明确显示四秒剩余时间与等待阶段");
            int actions=ActionCount(input);
            scene.Hud.BattleVisible=true;scene.Hud.InterruptE=true;scene.Hud.TransformReady=true;scene.G=true;
            scene.F=false;bot.Tick(scene,.3);scene.Health=.75;bot.Tick(scene,.5);bot.Tick(scene,.7);bot.Tick(scene,1.2);
            scene.F=true;bot.Tick(scene,1.3);bot.Tick(scene,3);bot.Tick(scene,4.199);
            assert(bot.Phase==Phase.InteractionWait && Idle(input) && ActionCount(input)==actions,"开启期间受伤、真实入战、小妖和G/E/化形提示都不能提前发出动作");
            assert(Taps(input,Keys.F)==1 && bot.InteractionCount==1,"等待期间F消失再出现也不能重新交互或重置计时");
            assert(bot.InteractionWaitRemaining>0 && bot.InteractionWaitRemaining<.002,"四秒只差一毫秒时仍保持等待");
            scene.Enemy.X=.1;bot.Tick(scene,4.2);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && input.Steering<0 && !input.Held.Contains(Keys.W),"完整四秒到期即向当前侧面怪转向普攻，不继续盲走");
            assert(bot.InteractionWaitRemaining==0 && Taps(input,Keys.F)==1 && ActionCount(input)>actions,"等待结束清零计时并恢复技能，而非再次F吞掉当前敌人");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=new Observation{Health=1,F=true};bot.Tick(scene,1);
            bot.Tick(scene,4.999);
            assert(bot.Phase==Phase.InteractionWait && Idle(input),"非战斗灯笼宝箱同样等待完整四秒");
            bot.Tick(scene,5);bot.Tick(scene,5.2);bot.Tick(scene,5.5);
            assert(bot.Phase!=Phase.InteractionWait && Taps(input,Keys.F)==1,"开启完成后持续显示同一个F提示不会不断重开四秒等待");
            scene.F=false;bot.Tick(scene,5.6);bot.Tick(scene,6.5);scene.F=true;bot.Tick(scene,6.6);
            assert(bot.Phase==Phase.InteractionWait && Taps(input,Keys.F)==2 && bot.InteractionWaitRemaining==4,"旧提示消失后新交互重新获得独立的完整四秒等待");

            settings=Options();settings.AutoTeleportReset=true;input=new FakeInput();bot=new Controller(settings,input,0);
            scene=new Observation{Health=1,F=true};bot.Tick(scene,59);bot.Tick(scene,60);bot.Tick(scene,62.999);
            assert(bot.Phase==Phase.InteractionWait && Taps(input,Keys.M)==0 && Idle(input),"一分钟无战斗阈值在开启等待中到期也不能按M打断开启");
            scene.Enemy=new Enemy{X=.8,Y=.4};scene.Objects.Add(new NamedWorldObject{Kind="Cauldron",Name="聚魂玄鼎",TrackId=3,StableFrames=3,Confidence=.95,X=.5,Y=.4});
            bot.Tick(scene,63);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && input.Steering>0 && Taps(input,Keys.M)==0,"开启结束出现怪物先转向输出，过期传送计时不能抢先开地图");
            assert(bot.SelectedObject==null && bot.ObjectApproachCount==0,"开启后的当前怪物优先于旁边可交互物体");
            bot.Tick(scene,63.2);
            assert(Taps(input,Keys.M)==0,"开启后传送宽限不只保护一帧，下一帧不会立即重置位置");
            input=new FakeInput();bot=new Controller(settings,input,0);scene=new Observation{Health=1,F=true};bot.Tick(scene,59);bot.Tick(scene,63);
            assert(bot.ResetReviewStage=="Scan" && Taps(input,Keys.M)==0,"开启等待结束且没有敌人时先执行已到期的传送前周边检查");
            ResetReview0519Checks.AdvanceUntilReset(bot,input,scene,63);
            assert(bot.Phase==Phase.PositionReset && Taps(input,Keys.M)==1,"开启结束后的有限检查仍无敌人时允许位置重置");

            settings=Options();input=new FakeInput();bot=new Controller(settings,input,0);scene=new Observation{Health=1,F=true};bot.Tick(scene,.1);
            var dead=new Observation{Health=0,F=true,G=true,Hud=new HudObservation{DeathVisible=true,ReviveReady=true,ReviveX=.8,ReviveY=.7,InterruptE=true,TransformReady=true}};
            bot.Tick(dead,1);
            assert(bot.Phase==Phase.ReviveWait && bot.DeathCount==1 && bot.InteractionWaitRemaining==0 && Idle(input),"开启等待时死亡立即取消等待并进入复活流程");
            bot.Tick(dead,7.4);
            assert(bot.ReviveClicks==0,"死亡优先仍遵守原地复活倒计时，不因为旧开启计时提前点击");
            bot.Tick(dead,7.5);
            assert(bot.Phase==Phase.ReviveConfirm && bot.ReviveClicks==1 && Taps(input,Keys.F)==1,"复活倒计时结束正常点击，旧F等待不会阻断复活");
            var alive=new Observation{Health=.8};bot.Tick(alive,7.7);bot.Tick(alive,8.6);bot.Tick(Fight(.5),8.7);
            assert(bot.ReviveCount==1 && bot.Phase==Phase.Combat && input.LeftHeld && bot.InteractionWaitRemaining==0,"复活确认后可以立即打怪，不恢复已经取消的开启等待");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=new Observation{Health=1,F=true};bot.Tick(scene,.1);
            var map=new Observation{Health=-1,F=true,Map=new MapObservation{Visible=true}};bot.Tick(map,.3);bot.Tick(map,1.31);bot.Tick(map,2);
            assert(bot.Phase==Phase.InteractionWait && Taps(input,Keys.Escape)==1 && Idle(input),"灯笼F打开地图时等待期间允许必要的Esc关闭地图");
            assert(Taps(input,Keys.M)==0 && Taps(input,Keys.F)==1 && input.Events.FindAll(e=>e=="click").Count==0,"等待中地图出现不会重新F、主动开图或点击传送");
            scene=Fight(.5);scene.Hud.BattleVisible=true;bot.Tick(scene,3.9);
            assert(bot.Phase==Phase.InteractionWait && Idle(input) && Math.Abs(bot.InteractionWaitRemaining-.2)<.0001,"地图提前关闭也不会缩短剩余开启时间");
            bot.Tick(scene,4.2);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && bot.InteractionWaitRemaining==0,"必要地图关闭后仍按最初F时间完成等待并恢复战斗");

            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(map,0);bot.Tick(map,2.5);
            assert(Taps(input,Keys.Escape)==1 && Idle(input),"地图首次零秒可见后下一帧延迟到2.5秒仍会关闭，不漏过狭窄时间窗口");
            bot.Tick(map,2.6);bot.Tick(map,3);bot.Tick(map,6.499);
            assert(Taps(input,Keys.Escape)==1,"地图持续未关闭时四秒冷却内不会逐帧重复Esc");
            bot.Tick(map,6.5);bot.Tick(map,20);
            assert(Taps(input,Keys.Escape)==3,"地图关闭重试到期可触发，长帧延迟也只补发一次而非连发");
            bot.Tick(new Observation{Health=1},20.2);bot.Tick(map,20.3);bot.Tick(map,21.31);
            assert(Taps(input,Keys.Escape)==4,"地图实际关闭后新一次打开重新等待一秒，不继承旧冷却");

            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(new Observation{Health=1,F=true},.1);
            bot.Tick(map,.2);bot.Tick(map,2.7);bot.Tick(map,3.9);
            assert(bot.Phase==Phase.InteractionWait && Taps(input,Keys.Escape)==1 && Taps(input,Keys.F)==1 && Idle(input),"四秒开启等待内地图读取延迟2.5秒也能关闭且保持交互等待与Esc节流");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=new Observation{Health=1,F=true,Shield=true};bot.Tick(scene,.1);
            assert(Taps(input,Keys.F)==0 && bot.Phase!=Phase.InteractionWait,"金罩屏蔽的交互不会凭空进入开启等待");
            settings.Interact=false;input=new FakeInput();bot=new Controller(settings,input,0);scene.Shield=false;bot.Tick(scene,.1);
            assert(Taps(input,Keys.F)==0 && bot.InteractionWaitRemaining==0,"关闭自动交互时不会启动四秒等待");
        }
    }
}
