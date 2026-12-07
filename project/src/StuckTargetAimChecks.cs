using System;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class StuckTargetAimChecks {
        private static NavigationFrame Wall() {
            var sample=new byte[120];for(int i=0;i<sample.Length;i++)sample[i]=(byte)(70+i%20);
            return new NavigationFrame{SceneSample=sample,SceneTexture=10,Confidence=.9,GroundMeasured=true,GroundConfidence=.85,
                CenterRisk=.9,CenterOpen=0,LeftRisk=.05,RightRisk=.8,LeftOpen=.9,RightOpen=.05};
        }
        private static double Start(Controller bot,Observation scene) {
            for(int i=1;i<=650;i++){bot.Tick(scene,i*.1);if(bot.StuckDetected)return i*.1;}
            throw new InvalidOperationException("stuck-target test could not reproduce an unresolved navigation episode");
        }
        private static Controller Bot(FakeInput input){return new Controller(new Settings{Heal=false,AutoTeleportReset=false,Transform=false,Interact=false},input,0);}
        private static double Exhaust(Controller bot,FakeInput input,Observation scene,double start) {
            scene.Enemy=new Enemy{X=.12,Y=.42,NameConfirmed=true};
            double turned=0;for(int i=1;i<=120;i++){bot.Tick(scene,start+i*.1);if(input.Steering!=0)turned+=.1;}
            return turned;
        }
        internal static void Run(Action<bool,string> assert) {
            var input=new FakeInput();var bot=Bot(input);var scene=new Observation{Health=1,Navigation=Wall()};double start=Start(bot,scene);
            double firstTurns=Exhaust(bot,input,scene,start);
            assert(firstTurns>1.5 && firstTurns<2.7 && input.Steering==0,"受困同一静态侧面名字只得到原有两段转向预算");
            int skillsBefore=bot.SkillAttemptCount,probesBefore=bot.NavigationProbeCount;
            bool jitterTurned=false;for(int i=121;i<=160;i++){scene.Enemy.X=.12+(i%2==0?.025:-.025);bot.Tick(scene,start+i*.1);jitterTurned|=input.Steering!=0;}
            assert(!jitterTurned && input.LeftHeld && bot.SkillAttemptCount>skillsBefore && bot.NavigationProbeCount==probesBefore && bot.TargetTabSuppressedCount>0,"同侧字框抖动不续转，保持当前目标不重复Tab，普攻和技能继续");
            bool early=false,newSideTurn=false,walked=false;scene.Enemy.X=.84;
            for(int i=161;i<=216;i++) {
                bot.Tick(scene,start+i*.1);if(i<192)early|=input.Steering!=0;newSideTurn|=input.Steering>0;
                walked|=input.Held.Contains(Keys.W) || input.Held.Contains(Keys.A) || input.Held.Contains(Keys.S) || input.Held.Contains(Keys.D);
            }
            assert(!early && newSideTurn && !walked && input.LeftHeld && bot.StuckDetected,"旧目标丢失超过宽限且另一侧实名怪持续出现后才重给有限转向，不恢复撞墙位移");
            double nextTurns=0;for(int i=217;i<=325;i++){bot.Tick(scene,start+i*.1);if(input.Steering!=0)nextTurns+=.1;}
            assert(nextTurns<1.5 && input.Steering==0,"新的静态侧面名字同样只有有限转向，不能凭续期无限转圈");
            scene.Enemy.X=.15;double thirdTurns=0;
            for(int i=326;i<=465;i++){bot.Tick(scene,start+i*.1);if(input.Steering<0)thirdTurns+=.1;}
            assert(thirdTurns>1.5 && thirdTurns<2.7 && input.Steering==0,"后来再次稳定换到另一侧仍有独立有限预算，不把两次目标变化变成永久停止转向");

            input=new FakeInput();bot=Bot(input);scene=new Observation{Health=1,Navigation=Wall()};start=Start(bot,scene);
            // Change sides during the second commanded turn, as one monster can
            // slide across the viewport when the player's camera rotates.
            scene.Enemy=new Enemy{X=.12,Y=.42,NameConfirmed=true};bool wasTurn=false;int bursts=0;double cameraShiftAt=-1;
            for(int i=1;i<=160;i++) {
                if(bursts>=2){scene.Enemy.X=.84;cameraShiftAt=cameraShiftAt<0?start+i*.1:cameraShiftAt;}
                bot.Tick(scene,start+i*.1);bool turning=input.Steering!=0;if(turning && !wasTurn)bursts++;wasTurn=turning;
            }
            assert(cameraShiftAt>0 && bursts==2 && input.Steering==0,"自身第二次转向把同一怪带到另一侧，不把镜头位移误当新目标续转");

            input=new FakeInput();bot=Bot(input);scene=new Observation{Health=1,Navigation=Wall()};start=Start(bot,scene);Exhaust(bot,input,scene,start);
            bool alternatingTurn=false;
            for(int i=121;i<=200;i++){scene.Enemy.X=i%4<2?.84:.12;bot.Tick(scene,start+i*.1);alternatingTurn|=input.Steering!=0;}
            assert(!alternatingTurn,"左右误检快速交替未连续稳定0.7秒，不反复发放转向预算");
            scene.Enemy.X=.84;scene.Enemy.NameConfirmed=false;bool unconfirmedRefill=false;
            for(int i=201;i<=220;i++){bot.Tick(scene,start+i*.1);unconfirmedRefill|=input.Steering!=0;}
            assert(!unconfirmedRefill,"没有名称确认的旧血条换位置不能单独续期受困转向预算");
            scene.Enemy.NameConfirmed=true;
            scene.Enemy.X=.84;scene.GlobalMotionConfidence=.9;scene.GlobalMotionX=6;
            bool movingViewTurn=false;for(int i=221;i<=260;i++){bot.Tick(scene,start+i*.1);movingViewTurn|=input.Steering!=0;}
            assert(!movingViewTurn,"可见全局镜头运动时另一侧字框不当新目标续转");
            scene.GlobalMotionX=0;for(int i=261;i<=295;i++)bot.Tick(scene,start+i*.1);
            assert(input.Steering==0,"全局运动结束后当前坐标只建立新静止参考，不追溯授权刚才的侧别变化");
        }
    }
}
