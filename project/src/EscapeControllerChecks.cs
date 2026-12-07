using System;
using System.Drawing;
using System.Windows.Forms;

namespace QijieFarm {
    // Replays controller decisions with fake input; never touches the game.
    internal static class EscapeControllerChecks {
        private static Settings Options(){return new Settings{Heal=false,AutoTeleportReset=false,Transform=false,Interact=true};}
        private static NavigationFrame Ground(bool blocked) {
            var sample=new byte[120];for(int i=0;i<sample.Length;i++)sample[i]=(byte)(70+i%20);
            return new NavigationFrame{SceneSample=sample,SceneTexture=10,Confidence=.9,
                GroundMeasured=true,GroundConfidence=.85,CenterRisk=blocked?.9:0,CenterOpen=blocked?0:1,
                LeftRisk=.05,RightRisk=blocked?.8:.05,LeftOpen=.9,RightOpen=blocked?.05:.9};
        }
        private static UnitCandidate Moving(int id,double x){return new UnitCandidate{MotionTrackId=id,X=x,Y=.4,Confidence=.95,StableFrames=4,MotionConfirmed=true,Box=new Rectangle(400,200,25,25)};}
        private static int Taps(FakeInput input,Keys key){return input.Events.FindAll(e=>e=="tap:"+key).Count;}
        internal static void Run(Action<bool,string> assert) {
            var settings=Options();var input=new FakeInput();var bot=new Controller(settings,input,0);
            var scene=new Observation{Health=1,Navigation=Ground(true)};
            int probes=0;bool probesStationary=true,throttled=true;double lastProbe=-100;
            for(int i=1;i<=250;i++) {
                double now=i*.1;int before=bot.NavigationProbeCount;bot.Tick(scene,now);
                if(bot.NavigationProbeCount>before) {
                    probes++;probesStationary &= bot.StationaryObservation && input.Held.Count==0 && input.Steering==0;
                    throttled &= now-lastProbe>=1.19;lastProbe=now;
                }
            }
            assert(bot.RecoveryCount>0 && probes>0,"持续障碍脱困的停稳阶段仍执行Tab索敌，避免整个恢复过程失明");
            assert(probesStationary && throttled,"脱困Tab只在停止移动转向后的观察阶段触发，并保持节流");
            int probesBefore=bot.NavigationProbeCount;
            scene.F=true;bot.Tick(scene,25.1);scene.G=true;scene.Enemy=new Enemy{X=.5,Y=.4,NameConfirmed=true};
            for(int i=252;i<=290;i++)bot.Tick(scene,i*.1);
            assert(bot.Phase==Phase.InteractionWait && bot.NavigationProbeCount==probesBefore && !input.LeftHeld && input.Held.Count==0,"新的脱困索敌不能穿透F后的完整四秒等待");

            // The old rejected identity stays excluded, while a different moving
            // identity at the same screen position can immediately take over.
            input=new FakeInput();bot=new Controller(settings,input,0);
            var failed=Moving(21,.5);scene=new Observation{Health=1,Unit=failed};
            bot.Tick(scene,.1);bot.Tick(scene,8.2);bot.Tick(scene,8.3);
            assert(bot.Phase==Phase.Search && bot.SelectedTarget==null,"确认失败的同一跟踪目标在冷却期内仍被放弃");
            var fresh=Moving(22,.5);scene.Unit=fresh;bot.Tick(scene,8.4);
            assert(bot.Phase==Phase.Approach && bot.SelectedTarget==fresh,"失败目标的屏幕位置不会屏蔽另一自主移动的新跟踪目标");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=new Observation{Health=1,Unit=Moving(31,.5),Navigation=Ground(true)};
            double started=-1;
            for(int i=1;i<=200;i++){double now=i*.1;bot.Tick(scene,now);if(bot.RecoveryCount>0){started=now;break;}}
            assert(started>0,"新候选接管回归先因实际阻挡进入脱困");
            var other=Moving(32,.51);scene.Unit=other;scene.Navigation=Ground(false);
            bool reacquired=false;
            for(int i=1;i<=160;i++){bot.Tick(scene,started+i*.1);if(bot.Phase==Phase.Approach && bot.SelectedTarget==other){reacquired=true;break;}}
            assert(reacquired,"脱困完成后新的运动目标可直接接管，不等待全局候选冷却到期");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=new Observation{Health=1,Navigation=Ground(true)};
            started=-1;for(int i=1;i<=200;i++){bot.Tick(scene,i*.1);if(bot.RecoveryCount>0 && input.Held.Contains(Keys.S)){started=i*.1;break;}}
            assert(started>0,"命名怪恢复回归先进入承诺的后退动作");
            scene.Enemy=new Enemy{X=.1,Y=.45,NameConfirmed=true};bot.Tick(scene,started+.1);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && input.Held.Contains(Keys.S),"近怪被确认后立即攻击，仍完成后退而不追回障碍");
            assert(Taps(input,Keys.D1)>0 && !input.Held.Contains(Keys.Menu),"脱困应敌恢复技能且不会遗留Alt修饰键");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=new Observation{Health=1,Navigation=Ground(true)};
            double stuckAt=-1;
            for(int i=1;i<=650;i++){bot.Tick(scene,i*.1);if(bot.StuckDetected){stuckAt=i*.1;break;}}
            assert(stuckAt>0,"多次脱困无实际位移后可明确标记受困，而不是无限重复左右动作");
            int stationaryProbes=bot.NavigationProbeCount;bool heldStill=true;
            for(int i=1;i<=65;i++){bot.Tick(scene,stuckAt+i*.1);heldStill &= input.Held.Count==0 && input.Steering==0;}
            assert(heldStill && bot.NavigationProbeCount>=stationaryProbes+2,"已标记受困时保持停步，并每隔数秒继续Tab探测附近目标");
            scene.Enemy=new Enemy{X=.5,Y=.4,NameConfirmed=true};scene.TopTarget=true;bot.Tick(scene,stuckAt+6.6);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && bot.StuckDetected && input.Held.Count==0,"受困告警期间确认脸前怪后立即普攻技能，不盲目恢复撞墙前行");
            var centerEnemy=scene.Enemy;var sideEnemy=new Enemy{X=.12,Y=.4,NameConfirmed=true};
            int centerGeneration=bot.TargetFocusGeneration,centerTabs=Taps(input,Keys.Tab);
            scene.Enemies.Add(centerEnemy);scene.Enemies.Add(sideEnemy);scene.Enemy=sideEnemy;
            bool retainedCenter=true;
            for(int i=67;i<=72;i++) {
                bot.Tick(scene,stuckAt+i*.1);
                retainedCenter &= bot.TargetFocusGeneration==centerGeneration && Math.Abs(bot.TargetFocusX-.5)<.01 && input.Steering==0 && input.LeftHeld && input.Held.Count==0;
            }
            assert(retainedCenter && Taps(input,Keys.Tab)==centerTabs,"受困时旧中央怪仍在，新侧面近怪不抢走目标或诱发Tab换怪，持续攻击且不撞墙");
            scene.Enemies.Clear();scene.TopTarget=false;bool retainedGrace=true;
            for(int i=73;i<=103;i++) {
                bot.Tick(scene,stuckAt+i*.1);
                retainedGrace &= bot.TargetFocusGeneration==centerGeneration && input.LeftHeld && input.Held.Count==0;
            }
            assert(retainedGrace && Taps(input,Keys.Tab)==centerTabs,"旧中央怪刚消失时保持有界找回宽限，不能立即追另一只侧面怪");
            bot.Tick(scene,stuckAt+10.5);
            assert(bot.TargetFocusGeneration==centerGeneration+1 && input.Steering<0 && input.LeftHeld && input.Held.Count==0 && bot.StuckDetected,"旧怪缺失超时后受困侧面怪可原地转向攻击，位移仍暂停而非永久朝旧方向空打");
            // The next observation confirms the side monster is now locked.
            // This is observed HUD evidence, not inferred from sending attack.
            scene.TopTarget=true;
            bool noWalking=true;double turnTime=0;int probesAfterAim=bot.NavigationProbeCount,tabsSuppressedBefore=bot.TargetTabSuppressedCount;
            for(int i=106;i<=215;i++) {
                bot.Tick(scene,stuckAt+i*.1);noWalking &= input.Held.Count==0;
                if(input.Steering!=0)turnTime+=.1;
            }
            assert(noWalking && turnTime<2.5 && input.Steering==0 && bot.NavigationProbeCount==probesAfterAim && bot.TargetTabSuppressedCount>tabsSuppressedBefore,"受困侧面坐标不变也只有有限转向预算，随后停稳保持该怪而非无限转圈或周期Tab切怪");
            scene.Health=-1;bot.Tick(scene,stuckAt+21.6);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && bot.StuckDetected,"受困期间血条读数未知不会阻止已确认近怪的战斗输出");
            scene.Enemy=null;scene.TopTarget=true;scene.Health=1;
            bool stoppedEmptyAttack=false,remainedStopped=true;int probesBeforeEmpty=bot.NavigationProbeCount;
            for(int i=217;i<=1340;i++) {
                bot.Tick(scene,stuckAt+i*.1);
                if(i>=298){stoppedEmptyAttack|=bot.Phase==Phase.Search;remainedStopped &= bot.Phase!=Phase.Combat && !input.LeftHeld;}
            }
            assert(stoppedEmptyAttack && remainedStopped && bot.StuckDetected && bot.NavigationProbeCount>probesBeforeEmpty,"受困时目标离屏且残留顶部条超过100秒也不会空打至90秒异常，保留停稳Tab并忽略同一旧条");
            scene.TopTarget=false;scene.Enemy=new Enemy{X=.5,Y=.4,NameConfirmed=true};scene.Hud.BattleVisible=true;bot.Tick(scene,stuckAt+134.1);
            assert(bot.Phase==Phase.Combat && input.LeftHeld,"受困停攻之后真实近怪和新的入战证据仍立即恢复攻击");
            scene.Enemy=null;scene.Hud.BattleVisible=false;scene.TopTarget=true;
            bool damageKeepsCombat=true;
            for(int i=1;i<=200;i++) {
                // Each real fall persists for a second sample, unlike single-frame
                // health flicker. Periodic recovery only keeps the trace above zero.
                scene.Health=i%10<5?1:.90;
                bot.Tick(scene,stuckAt+134.1+i*.1);
                damageKeepsCombat &= bot.Phase==Phase.Combat && input.LeftHeld;
            }
            assert(damageKeepsCombat,"受困目标离屏但仍连续出现已确认掉血时保持战斗，不因八秒目标缺失提前停攻");

            // A recognized side target takes ownership during a walk. Telemetry
            // must describe sent input, never imply that the skill hit a monster.
            input=new FakeInput();bot=new Controller(settings,input,0);scene=new Observation{Health=1};
            for(int i=1;i<=20;i++)bot.Tick(scene,i*.1);
            scene.Enemy=new Enemy{X=.15,Y=.42,NameConfirmed=true};bot.Tick(scene,2.1);
            assert(bot.Phase==Phase.Combat && bot.AttackRequested && input.LeftHeld && bot.SkillAttemptCount>0 && input.Steering<0 && !input.Held.Contains(Keys.W),"探索途中出现侧面名字立即转向、保持普攻并发送技能，记录实际输入请求");
            scene.Enemy=null;scene.Hud.BattleEnded=true;bot.Tick(scene,2.2);
            assert(!bot.AttackRequested && !input.LeftHeld,"战后释放普攻时输入请求记录同时清除");

            // Chest opening is interruptible: clear nearby enemies first. An
            // existing opening still has the full four-second input exclusion.
            input=new FakeInput();bot=new Controller(settings,input,0);
            scene=new Observation{Health=1,F=true,Enemy=new Enemy{X=.3,Y=.4}};scene.Interaction.Kind="Chest";
            bot.Tick(scene,.1);
            assert(Taps(input,Keys.F)==0 && input.LeftHeld && bot.Phase==Phase.Combat,"宝箱F和无名称敌条同帧出现先打怪，不提前开启");
            scene.Enemy=null;scene.Hud.BattleEnded=true;bot.Tick(scene,.2);
            assert(bot.Phase==Phase.InteractionWait && Taps(input,Keys.F)==1,"附近敌人消失且确认退出战斗后开启宝箱");
            scene.Enemy=new Enemy{X=.5,Y=.4};scene.Hud.BattleEnded=false;bot.Tick(scene,1);
            assert(!input.LeftHeld && !bot.AttackRequested && bot.Phase==Phase.InteractionWait,"宝箱已经开启后仍保持完整四秒，后来出现怪物不打断");
            input=new FakeInput();bot=new Controller(settings,input,0);
            var chest=new NamedWorldObject{TrackId=91,Kind="Chest",Name="神秘宝箱",X=.5,Y=.4,Confidence=.95,StableFrames=3};
            scene=new Observation{Health=1};scene.Objects.Add(chest);bot.Tick(scene,.1);
            assert(bot.Phase==Phase.ApproachInteract,"无怪时可以主动靠近已识别宝箱");
            scene.Enemy=new Enemy{X=.3,Y=.4};bot.Tick(scene,.2);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && bot.SelectedObject==null,"靠近宝箱时出现普通敌条也优先应战");
            input=new FakeInput();bot=new Controller(settings,input,0);scene=new Observation{Health=1};scene.Objects.Add(chest);bot.Tick(scene,.1);
            scene.F=true;scene.Enemy=new Enemy{X=.3,Y=.4};bot.Tick(scene,.2);
            assert(Taps(input,Keys.F)==0 && input.LeftHeld,"已追踪宝箱出现泛用F时沿用宝箱身份，附近有怪先打怪");

            // The real 0.5.9 stop frame had zero center obstruction but only
            // 0.48 center floor visibility and a fully open left shoulder.
            input=new FakeInput();bot=new Controller(settings,input,0);double walked=0;
            for(int i=1;i<=1800;i++) {
                var nav=Ground(false);nav.CenterOpen=.478;nav.LeftOpen=1;nav.RightOpen=0;nav.RightRisk=.9;
                // Actual visual travel across a sequence, not a frozen screenshot.
                for(int j=0;j<nav.SceneSample.Length;j++)nav.SceneSample[j]=(byte)(50+(i+j)%140);
                scene=new Observation{Health=1,Navigation=nav};
                if(i==1)scene.Enemy=new Enemy{X=.5,Y=.6};
                if(i==2)scene.Hud.BattleEnded=true;
                bot.Tick(scene,i*.1);if(input.Held.Contains(Keys.W))walked+=.1;
            }
            assert(walked>70 && bot.SearchLegIndex>12 && !bot.StuckDetected,"战斗结束后部分地面可见且持续位移的180秒回放继续多个探索路段，不被通路硬阈值停死");
        }
    }
}
