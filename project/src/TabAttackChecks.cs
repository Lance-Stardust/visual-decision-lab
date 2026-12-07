using System;
using System.Drawing;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class TabAttackChecks {
        private sealed class PulsedInput : IInput,IAttackPulse {
            internal readonly FakeInput Fake=new FakeInput();
            internal int Pulses;internal bool Ordering=true,Duration=true;
            public void Hold(Keys key,bool down){Fake.Hold(key,down);}
            public void Left(bool down){Fake.Left(down);}
            public void Tap(Keys key){Fake.Tap(key);}
            public void Turn(int dx){Fake.Turn(dx);}
            public void Steer(double speed){Fake.Steer(speed);}
            public void Click(double x,double y){Fake.Click(x,y);}
            public void ReleaseAll(){Fake.ReleaseAll();}
            public void PulseLeft(int milliseconds) {
                Ordering &= Fake.Events.Count>0 && Fake.Events[Fake.Events.Count-1]=="tap:Tab";
                Duration &= milliseconds>=60 && milliseconds<=120;
                bool held=Fake.LeftHeld;Fake.Left(true);Fake.Events.Add("attack-pulse:"+milliseconds);Fake.Left(held);Pulses++;
            }
        }
        private static Settings Options(){return new Settings{Heal=false,AutoTeleportReset=false,Transform=false,Interact=true};}
        private static NavigationFrame Wall() {
            var sample=new byte[120];for(int i=0;i<sample.Length;i++)sample[i]=(byte)(70+i%20);
            return new NavigationFrame{SceneSample=sample,SceneTexture=10,Confidence=.9,GroundMeasured=true,GroundConfidence=.85,
                CenterRisk=.9,CenterOpen=0,LeftRisk=.05,RightRisk=.8,LeftOpen=.9,RightOpen=.05};
        }
        private static int Tabs(FakeInput input){return input.Events.FindAll(e=>e=="tap:Tab").Count;}
        private static void Ordered(Action<bool,string> assert,Controller bot,PulsedInput input,string stage) {
            assert(input.Pulses>0 && input.Pulses<=Tabs(input.Fake) && input.Pulses==bot.TabAttackCount && input.Ordering && input.Duration,
                stage+"只在节流允许时Tab后补一段有界左键按压");
        }
        internal static void Run(Action<bool,string> assert) {
            var input=new PulsedInput();var bot=new Controller(Options(),input,0);var empty=new Observation{Health=1};
            bool released=true;for(int i=1;i<=200;i++){bot.Tick(empty,i*.1);released &= !input.Fake.LeftHeld && !bot.AttackRequested;}
            Ordered(assert,bot,input,"无敌证据搜索");
            assert(input.Pulses<=4 && input.Pulses<Tabs(input.Fake),"二十秒探索最多四次试探普攻，其余Tab继续索敌而不阻塞前行");
            assert(released && bot.Phase==Phase.Search && bot.SkillAttemptCount==0,"空Tab后只完成一次普攻试射，不进入无限空打或凭空施放技能");

            input=new PulsedInput();bot=new Controller(Options(),input,0);empty=new Observation{Health=1,Navigation=Wall()};
            released=true;for(int i=1;i<=1000;i++){bot.Tick(empty,i*.1);released &= !input.Fake.LeftHeld;}
            Ordered(assert,bot,input,"绕障与长期受困停稳");
            assert(input.Pulses<=20 && input.Pulses<Tabs(input.Fake),"长期受困探测也共用五秒间隔，不能从脱困入口绕过普攻节流");
            assert(bot.NavigationProbeCount>10 && bot.StuckDetected && released && bot.SkillAttemptCount==0,"受困时Tab试射持续可用且每次自行释放，Navigate不会把按压变成零时长或持续空打");

            input=new PulsedInput();bot=new Controller(Options(),input,0);
            var enemy=new Observation{Health=1,Enemy=new Enemy{X=.5,Y=.42,NameConfirmed=true}};
            bot.Tick(enemy,.1);for(int i=2;i<=45;i++)bot.Tick(enemy,i*.1);
            assert(Tabs(input.Fake)>0 && input.Pulses==0,"对准近怪已有持续普攻，Tab不再追加短按或阻塞调用");
            assert(input.Fake.LeftHeld && bot.AttackRequested && bot.SkillAttemptCount>0,"战斗中Tab试射保持已有普攻，不在短按结束后关闭持续攻击");
            enemy.Enemy=null;enemy.TopTarget=true;
            int before=input.Pulses;for(int i=46;i<=100;i++)bot.Tick(enemy,i*.1);
            assert(input.Pulses==before && input.Fake.LeftHeld && bot.Phase==Phase.Combat,"目标离屏找回保留持续普攻，Tab无需再追加试探短按");

            input=new PulsedInput();bot=new Controller(Options(),input,0);enemy=new Observation{Health=1,Enemy=new Enemy{X=.5,Y=.5}};
            bot.Tick(enemy,.1);enemy.Enemy=null;enemy.Hud.BattleEnded=true;bot.Tick(enemy,.2);enemy.Hud.BattleEnded=false;
            before=input.Pulses;released=true;for(int i=3;i<=80;i++){bot.Tick(enemy,i*.1);released &= !input.Fake.LeftHeld;}
            assert(input.Pulses>before && released && bot.Phase!=Phase.Combat,"战后左右扫视Tab短按一次普攻后释放，无新敌证据不重新空打");
            Ordered(assert,bot,input,"战后左右扫描");

            input=new PulsedInput();bot=new Controller(Options(),input,0);
            var moving=new UnitCandidate{X=.5,Y=.42,Confidence=.95,StableFrames=4,MotionConfirmed=true,MotionTrackId=9,Box=new Rectangle(465,205,24,24)};
            var approach=new Observation{Health=1,Unit=moving};for(int i=1;i<=35;i++)bot.Tick(approach,i*.1);
            Ordered(assert,bot,input,"接近运动候选");
            assert(input.Pulses==1 && Tabs(input.Fake)>1,"三秒内靠近运动候选可继续Tab，但只补第一次试探普攻");
            assert(bot.Phase==Phase.Approach && !input.Fake.LeftHeld,"接近尚未确认敌人时Tab试射已完成，后续普通导航释放不吞掉这次按压");

            input=new PulsedInput();bot=new Controller(Options(),input,0);empty=new Observation{Health=1};bot.Tick(empty,.1);
            var waiting=new Observation{Health=1,F=true};waiting.Interaction.Kind="Chest";bot.Tick(waiting,.2);before=input.Pulses;
            waiting.Enemy=new Enemy{X=.5,Y=.4,NameConfirmed=true};
            for(int i=3;i<=41;i++)bot.Tick(waiting,i*.1);
            assert(input.Pulses==before && !input.Fake.LeftHeld && bot.Phase==Phase.InteractionWait,"新Tab短普攻不能穿透已开始的四秒开箱等待");
            waiting.F=false;bot.Tick(waiting,4.3);assert(input.Fake.LeftHeld,"开箱等待结束后可正常恢复已确认怪物的持续攻击");

            foreach(string mode in new[]{"map","death","capture"}) {
                input=new PulsedInput();bot=new Controller(Options(),input,0);empty=new Observation{Health=1};
                bot.Tick(empty,.1);before=input.Pulses;
                empty.Map.Visible=mode=="map";empty.Hud.DeathVisible=mode=="death";
                if(mode=="capture"){empty.F=true;empty.Interaction.Kind="Capture";}
                bot.Tick(empty,.4);
                assert(input.Pulses==before && !input.Fake.LeftHeld && !bot.AttackRequested,"地图/死亡/捕捉当帧优先，不残留Tab试射："+mode);
            }
            // Old fakes still preserve the same press/release ordering without
            // sleeping or operating-system input.
            var plain=new FakeInput();bot=new Controller(Options(),plain,0);for(int i=1;i<=12 && Tabs(plain)==0;i++)bot.Tick(new Observation{Health=1},i*.1);
            int tab=plain.Events.IndexOf("tap:Tab");
            assert(tab>=0 && tab+2<plain.Events.Count && plain.Events[tab+1]=="left:True" && plain.Events[tab+2]=="left:False" && !plain.LeftHeld,"普通离线IInput也能验证Tab后有完整左键按下释放顺序");
        }
    }
}
