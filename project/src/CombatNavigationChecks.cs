using System;
using System.Windows.Forms;

namespace QijieFarm {
    // Offline controller integration only: FakeInput never sends operating-system input.
    internal static class CombatNavigationChecks {
        private static Settings Options(){return new Settings{Heal=false,AutoTeleportReset=false,VisualSearch=false,Transform=false};}
        private static int Taps(FakeInput input,Keys key){return input.Events.FindAll(e=>e=="tap:"+key).Count;}
        private static int Skills(FakeInput input){return input.Events.FindAll(e=>e=="tap:D1" || e=="tap:D2" || e=="tap:D3" || e=="tap:D4" || e=="tap:D5" || e=="tap:R").Count;}
        private static bool Idle(FakeInput input){return input.Held.Count==0 && !input.LeftHeld && input.Steering==0;}
        private static NavigationFrame Ground(bool blocked) {
            var sample=new byte[120];for(int i=0;i<sample.Length;i++)sample[i]=(byte)(70+i%20);
            return new NavigationFrame{SceneSample=sample,SceneTexture=10,Confidence=.9,
                GroundMeasured=true,GroundConfidence=.85,CenterRisk=blocked?.9:0,CenterOpen=blocked?0:1,
                LeftRisk=.05,RightRisk=blocked?.8:.05,LeftOpen=.9,RightOpen=blocked?.05:.9};
        }
        private static Observation Named(NavigationFrame navigation,double x){return new Observation{Health=1,Navigation=navigation,Enemy=new Enemy{X=x,Y=.4,NameConfirmed=true}};}
        private static double StartSearchRecovery(Controller bot,FakeInput input,NavigationFrame navigation) {
            var scene=new Observation{Health=1,Navigation=navigation};
            for(int i=1;i<=160;i++){double now=i*.1;bot.Tick(scene,now);if(bot.RecoveryCount>0 && input.Held.Contains(Keys.S))return now;}
            return -1;
        }
        internal static void Run(Action<bool,string> assert) {
            var settings=Options();var input=new FakeInput();var bot=new Controller(settings,input,0);
            var blocked=Ground(true);var combat=Named(blocked,.5);
            bool held=true,oneMovementDecision=true,sawTurn=false,sawBack=false,sawSide=false;
            for(int i=1;i<=100;i++) {
                int before=input.Events.Count;bot.Tick(combat,i*.1);
                held&=input.LeftHeld && bot.Phase==Phase.Combat;
                oneMovementDecision&=input.Events.GetRange(before,input.Events.Count-before).FindAll(e=>e.StartsWith("hold:W:")).Count==1;
                sawTurn|=input.Steering!=0;sawBack|=input.Held.Contains(Keys.S);
                sawSide|=input.Held.Contains(Keys.A) || input.Held.Contains(Keys.D);
            }
            assert(held,"命名目标前路持续被挡时，绕障和脱困全程保持Combat与左键普攻");
            assert(oneMovementDecision,"战斗及活动脱困每个视觉帧只提交一次移动决策，不重复调用导航覆盖同帧动作");
            assert(sawTurn && sawBack && sawSide && bot.RecoveryCount>0,"持续障碍会实际执行查看、后退和侧移，不只记录脱困计数");
            foreach(var key in new[]{Keys.D1,Keys.D2,Keys.D3,Keys.D4,Keys.D5,Keys.R})assert(Taps(input,key)>0,"战斗避障期间仍轮放技能："+key);
            assert(Taps(input,Keys.E)==0 && Taps(input,Keys.Oemtilde)==0,"普通导航障碍不会凭空产生E提示或化形授权");

            input=new FakeInput();bot=new Controller(settings,input,0);double recoveryAt=StartSearchRecovery(bot,input,blocked);
            assert(recoveryAt>0 && bot.Phase==Phase.Search,"非战斗恢复接入测试先实际进入搜索后退脱困");
            int recoveryCount=bot.RecoveryCount;double holdUntil=bot.DirectionHoldUntil;int skillBefore=Skills(input);
            bot.Tick(Named(blocked,.1),recoveryAt+.1);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && input.Held.Contains(Keys.S),"后退中识别侧面命名怪立即开始普攻，同时保留原后退阶段而非重新追墙");
            assert(Skills(input)>skillBefore && bot.RecoveryCount==recoveryCount && bot.DirectionHoldUntil>=holdUntil,"新命名目标开始技能输出，但不重开脱困或丢失失败方向记忆");
            int expectedDirection=bot.EscapeDirection;bool consistentDirection=true,offscreenAttack=true,offscreenSide=false;
            var absent=new Observation{Health=1,Navigation=blocked};
            for(int i=2;i<=22;i++) {
                bot.Tick(absent,recoveryAt+i*.1);
                offscreenAttack&=bot.Phase==Phase.Combat && input.LeftHeld;
                offscreenSide|=input.Held.Contains(Keys.A) || input.Held.Contains(Keys.D);
                if(input.Steering!=0)consistentDirection&=Math.Sign(input.Steering)==expectedDirection;
            }
            assert(offscreenAttack && offscreenSide,"脱困中敌人离屏不会抢入往返索敌，原后退继续到侧移且攻击保持");
            assert(consistentDirection && String.IsNullOrEmpty(bot.ReacquireStage),"活动脱困未完成前不被离屏目标的左右扫描反向覆盖");
            assert(bot.RecoveryCount==recoveryCount,"命名目标消失后原脱困连续执行，没有每帧Reset后重开");

            input=new FakeInput();bot=new Controller(settings,input,0);recoveryAt=StartSearchRecovery(bot,input,blocked);
            var entering=new Observation{Health=1,Navigation=blocked,Hud=new HudObservation{BattleVisible=true}};
            bot.Tick(entering,recoveryAt+.1);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && input.Held.Contains(Keys.S),"仅出现真实入战提示也保留搜索中的后退，同时启动战斗输出");
            int beforeDelayed=Skills(input);bot.Tick(entering,recoveryAt+2.2);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && input.Held.Count==0 && input.Steering==0,"活动脱困遇长视觉帧只停步重新观察，不跳过验证向前冲或停止普攻");
            assert(Skills(input)>beforeDelayed,"长帧后的停步确认仍允许常规战斗技能");

            input=new FakeInput();bot=new Controller(settings,input,0);recoveryAt=StartSearchRecovery(bot,input,blocked);
            combat=Named(blocked,.5);bot.Tick(combat,recoveryAt+.1);combat.F=true;bot.Tick(combat,recoveryAt+.2);
            int waitSkills=Skills(input),waitActions=input.Events.FindAll(e=>e.StartsWith("tap:")).Count;
            assert(bot.Phase==Phase.InteractionWait && Idle(input) && Taps(input,Keys.F)==1,"战斗脱困中F交互可抢占导航，并释放后退、侧移、普攻和镜头");
            combat.Hud.BattleVisible=true;combat.Hud.InterruptE=true;combat.G=true;
            for(int i=3;i<=41;i++)bot.Tick(combat,recoveryAt+i*.1);
            assert(bot.Phase==Phase.InteractionWait && Idle(input) && Skills(input)==waitSkills && input.Events.FindAll(e=>e.StartsWith("tap:")).Count==waitActions,"原脱困阶段不能穿透四秒交互等待重新移动或放技能");
            combat.F=false;combat.Hud.InterruptE=false;combat.G=false;bot.Tick(combat,recoveryAt+4.3);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && Skills(input)>waitSkills,"完整交互等待结束后可重新应敌，旧后退阶段不阻止战斗恢复");

            input=new FakeInput();bot=new Controller(settings,input,0);recoveryAt=StartSearchRecovery(bot,input,blocked);
            bot.Tick(Named(blocked,.5),recoveryAt+.1);
            var dead=new Observation{Health=0,Navigation=blocked,F=true,G=true,Enemy=new Enemy{X=.5,Y=.4},Hud=new HudObservation{DeathVisible=true,ReviveReady=true,ReviveX=.8,ReviveY=.7,InterruptE=true,TransformReady=true}};
            int deathSkills=Skills(input),deathF=Taps(input,Keys.F);bot.Tick(dead,recoveryAt+.2);
            assert(bot.Phase==Phase.ReviveWait && Idle(input) && bot.DirectionHoldUntil==0,"死亡优先取消战斗脱困并清空地形方向记忆，所有输入释放");
            bot.Tick(dead,recoveryAt+6.6);
            assert(bot.ReviveClicks==0 && Skills(input)==deathSkills && Taps(input,Keys.F)==deathF && Idle(input),"死亡倒计时未满时原脱困不能继续动作或提前点击复活");
            bot.Tick(dead,recoveryAt+6.8);
            assert(bot.ReviveClicks==1 && bot.Phase==Phase.ReviveConfirm && !input.LeftHeld,"脱困中死亡仍按实际死亡时间等待后再执行原地复活");
        }
    }
}
