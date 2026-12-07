using System;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class ExtraCombatChecks {
        private static int Taps(FakeInput input,Keys key){return input.Events.FindAll(e=>e=="tap:"+key).Count;}
        private static Observation Enemy(){return new Observation{Health=1,Enemy=new Enemy{X=.5,Y=.6,NameConfirmed=true}};}
        private sealed class FailingAltInput : IInput {
            internal readonly FakeInput Fake=new FakeInput();
            public void Hold(Keys key,bool down){Fake.Hold(key,down);}
            public void Left(bool down){Fake.Left(down);}
            public void Tap(Keys key){if(Fake.Held.Contains(Keys.Menu))throw new InvalidOperationException("simulated digit send failure");Fake.Tap(key);}
            public void Turn(int dx){Fake.Turn(dx);}public void Steer(double speed){Fake.Steer(speed);}
            public void Click(double x,double y){Fake.Click(x,y);}public void ReleaseAll(){Fake.ReleaseAll();}
        }
        internal static void Run(Action<bool,string> assert) {
            var settings=new Settings{Heal=false,AutoTeleportReset=false,Transform=false,SkillInterval=.1};
            var input=new FakeInput();var bot=new Controller(settings,input,0);var enemy=Enemy();
            bool released=true;for(int i=1;i<=18;i++){bot.Tick(enemy,i*.2);released &= !input.Held.Contains(Keys.Menu);}
            bool altOne=false,altTwo=false,ordered=true;
            for(int i=0;i<input.Events.Count;i++)if(input.Events[i]=="hold:Menu:True") {
                ordered &= i+2<input.Events.Count && (input.Events[i+1]=="tap:D1" || input.Events[i+1]=="tap:D2") && input.Events[i+2]=="hold:Menu:False";
                if(i+1<input.Events.Count){altOne|=input.Events[i+1]=="tap:D1";altTwo|=input.Events[i+1]=="tap:D2";}
            }
            assert(altOne && altTwo && ordered && released,"正常战斗轮放Alt+1和Alt+2，按Alt再数字并立即释放Alt");
            foreach(var key in new[]{Keys.D1,Keys.D2,Keys.D3,Keys.D4,Keys.D5,Keys.R})assert(Taps(input,key)>0,"增加组合技能不丢失原有技能："+key);
            var failing=new FailingAltInput();bot=new Controller(settings,failing,0);bool threw=false;
            try{for(int i=1;i<=10;i++)bot.Tick(enemy,i*.2);}catch(InvalidOperationException){threw=true;}
            assert(threw && !failing.Fake.Held.Contains(Keys.Menu),"组合键数字发送失败时finally释放Alt，避免后续按键被修饰");

            input=new FakeInput();bot=new Controller(settings,input,0);var cue=new Observation{Health=1,G=true};
            bot.Tick(cue,.1);bot.Tick(cue,.2);bot.Tick(cue,1);
            assert(Taps(input,Keys.G)==1 && bot.GCueCount==1,"只有G提示但尚未识别敌名时也立即G，持续提示只触发一次");
            cue.G=false;bot.Tick(cue,1.1);cue.G=true;bot.Tick(cue,1.3);
            assert(Taps(input,Keys.G)==1,"G提示短暂闪烁不会重复触发");
            cue.G=false;bot.Tick(cue,1.4);bot.Tick(cue,1.8);cue.G=true;bot.Tick(cue,1.9);
            assert(Taps(input,Keys.G)==2,"G提示消失足够时间后再出现可以再次触发");

            input=new FakeInput();bot=new Controller(settings,input,0);cue=Enemy();cue.F=true;bot.Tick(cue,.1);cue.G=true;
            for(int i=2;i<=40;i++)bot.Tick(cue,i*.1);
            assert(Taps(input,Keys.G)==0 && !input.Events.Contains("hold:Menu:True") && input.Held.Count==0,"宝箱完整四秒等待期间G和Alt组合技能都不能打断开启");
            cue.F=false;bot.Tick(cue,4.2);
            assert(Taps(input,Keys.G)==1 && input.LeftHeld,"四秒结束后仍可见的G触发一次并恢复战斗");
            input=new FakeInput();bot=new Controller(settings,input,0);cue=new Observation{Health=1,F=true,G=true};bot.Tick(cue,.1);
            assert(Taps(input,Keys.G)==1 && Taps(input,Keys.F)==0,"白圈G与尚未开始的普通F同时出现时先立即G，不提前进入四秒等待");
            bot.Tick(cue,.2);assert(Taps(input,Keys.F)==1 && bot.Phase==Phase.InteractionWait,"G处理后的下一帧才开始仍可见的普通F交互");
            input=new FakeInput();bot=new Controller(settings,input,0);cue=Enemy();cue.G=true;cue.Map.Visible=true;bot.Tick(cue,.1);
            assert(Taps(input,Keys.G)==0 && !input.Events.Contains("hold:Menu:True"),"地图遮挡时不发送G或Alt组合技能");
            cue.Map.Visible=false;cue.Hud.DeathVisible=true;bot.Tick(cue,.2);
            assert(Taps(input,Keys.G)==0 && !input.Events.Contains("hold:Menu:True"),"死亡时不发送G或Alt组合技能");
            input=new FakeInput();bot=new Controller(settings,input,0);cue=Enemy();cue.F=true;cue.G=true;cue.Interaction.Kind="Capture";bot.Tick(cue,.1);
            assert(Taps(input,Keys.F)==1 && Taps(input,Keys.G)==0 && !input.Events.Contains("hold:Menu:True"),"捕捉立即F的单帧不混入G或Alt技能");
            cue.F=false;bot.Tick(cue,.2);assert(Taps(input,Keys.G)==1,"捕捉后的下一帧可处理仍可见的G提示");
        }
    }
}
