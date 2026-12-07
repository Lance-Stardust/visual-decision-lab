using System;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class SurvivalChecks {
        private static int Taps(FakeInput input,Keys key){return input.Events.FindAll(e=>e=="tap:"+key).Count;}
        private static int SkillTaps(FakeInput input,Keys key,bool withAlt) {
            bool alt=false;int count=0;
            foreach(string action in input.Events) {
                if(action=="hold:Menu:True")alt=true;else if(action=="hold:Menu:False" || action=="release")alt=false;
                else if(action=="tap:"+key && alt==withAlt)count++;
            }
            return count;
        }
        internal static void Run(Action<bool,string> assert) {
            var settings=new Settings();var input=new FakeInput();var bot=new Controller(settings,input,0);
            var combat=new Observation{Health=.8,Enemy=new Enemy{X=.5,Y=.6}};
            bool heldThroughout=true;
            for(int i=0;i<24;i++){bot.Tick(combat,.1+i*.25);heldThroughout &= input.LeftHeld;}
            assert(heldThroughout,"技能轮放期间普攻始终保持按住");
            foreach(var key in new[]{Keys.D1,Keys.D2,Keys.D3,Keys.D4,Keys.D5,Keys.R})assert(SkillTaps(input,key,false)==3,"24次技能机会中八技能循环完整三轮，普通技能不被Alt代替："+key);
            assert(SkillTaps(input,Keys.D1,true)==3 && SkillTaps(input,Keys.D2,true)==3 && !input.Held.Contains(Keys.Menu),"三轮技能循环各包含Alt+1和Alt+2，结束后无残留Alt");
            assert(Taps(input,Keys.E)==0,"没有打断提示时从不常态释放 E");
            combat.Hud.InterruptE=true;bot.Tick(combat,6.2);bot.Tick(combat,6.5);
            assert(Taps(input,Keys.E)==1 && input.LeftHeld,"持续 E 提示触发一次且不松开普攻");
            combat.Hud.InterruptE=false;bot.Tick(combat,6.8);bot.Tick(combat,7.2);combat.Hud.InterruptE=true;bot.Tick(combat,7.5);
            assert(Taps(input,Keys.E)==2,"新的 E 提示再次触发");
            combat.Hud.InterruptE=false;combat.Hud.TransformReady=true;bot.Tick(combat,8);bot.Tick(combat,8.4);
            assert(Taps(input,Keys.Oemtilde)==0,"仅有敌方血条和化形就绪不能按波浪号");
            combat.Hud.BattleVisible=true;bot.Tick(combat,8.5);bot.Tick(combat,8.9);
            assert(Taps(input,Keys.Oemtilde)==1 && input.LeftHeld,"明确进入战斗且图标连续就绪才化形并保持普攻");
            bot.Tick(combat,9);bot.Tick(combat,20);bot.Tick(combat,40);
            assert(Taps(input,Keys.Oemtilde)==1,"化形期间不因图标误亮反复按键");
            combat.Hud.TransformReady=false;bot.Tick(combat,48);
            assert(Taps(input,Keys.Oemtilde)==1,"间隔到达但图标冷却时不化形");
            combat.Hud.TransformReady=true;bot.Tick(combat,49);bot.Tick(combat,49.4);
            assert(Taps(input,Keys.Oemtilde)==2,"下一轮图标确实就绪时再次化形");
            combat.Hud.BattleVisible=false;bot.Tick(combat,88);bot.Tick(combat,88.4);
            assert(Taps(input,Keys.Oemtilde)==2,"长时间没有观察帧后旧战斗证明失效，敌条不能独自恢复化形授权");
            input=new FakeInput();bot=new Controller(settings,input,0);combat.Hud.BattleVisible=true;combat.Hud.BattleEnded=true;
            bot.Tick(combat,.1);bot.Tick(combat,.5);
            assert(Taps(input,Keys.Oemtilde)==0,"退出战斗证据优先否决化形");
            combat.Hud.BattleEnded=false;

            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(combat,.1);
            var dead=new Observation{Health=0,Enemy=new Enemy{X=.5,Y=.4},G=true,F=true,Hud=new HudObservation{DeathVisible=true,ReviveReady=true,ReviveX=.81,ReviveY=.68,InterruptE=true,TransformReady=true}};
            int tapsBefore=input.Events.FindAll(e=>e.StartsWith("tap:")).Count;bot.Tick(dead,1);
            assert(bot.Phase==Phase.ReviveWait && !input.LeftHeld && input.Held.Count==0 && input.Steering==0,"死亡界面优先释放所有输入并进入等待");
            bot.Tick(dead,7.2);assert(bot.ReviveClicks==0,"死亡后未等够六秒不点击");
            dead.Hud.ReviveReady=false;bot.Tick(dead,8);assert(bot.ReviveClicks==0,"等待结束但按钮仍有倒计时不点击");
            dead.Hud.ReviveReady=true;bot.Tick(dead,8.1);
            assert(bot.ReviveClicks==1 && bot.Phase==Phase.ReviveConfirm,"原地复活可用时点击一次");
            assert(input.Events.FindAll(e=>e.StartsWith("tap:")).Count==tapsBefore,"死亡期间不发送技能、G、E、F或Tab");
            bot.Tick(dead,9);assert(bot.ReviveClicks==1,"等待复活响应期间不连点");
            var alive=new Observation{Health=.8};bot.Tick(alive,9.3);assert(bot.Phase==Phase.ReviveConfirm,"复活界面刚消失仍先确认人物恢复");
            bot.Tick(alive,10.2);assert(bot.Phase==Phase.Search && bot.ReviveCount==1 && !input.LeftHeld,"血条恢复并稳定后回到寻怪");
            bot.Tick(combat,10.5);assert(bot.Phase==Phase.Combat && input.LeftHeld,"复活后遇到怪物恢复持续普攻");
            var unknown=new Observation{Health=-1};bot.Tick(dead,12);bot.Tick(unknown,20);bot.Tick(unknown,22);
            assert(bot.Phase==Phase.ReviveWait && bot.ReviveCount==1,"死亡面板消失但无血条时不会贸然恢复攻击");
            settings=new Settings{AutoRevive=false};input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(dead,1);bot.Tick(dead,20);
            assert(bot.ReviveClicks==0 && !input.LeftHeld,"关闭自动复活时只停止输入");

            settings=new Settings{Heal=true};input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(combat,.1);
            var low=new Observation{Health=.1,Hud=new HudObservation{BattleEnded=true}};bot.Tick(low,2);int afterCombat=input.Events.Count;
            low.Hud.BattleEnded=false;
            low.Enemy=new Enemy{X=.65,Y=.5};low.F=true;bot.Tick(low,2.3);bot.Tick(low,2.7);
            assert(bot.Phase==Phase.RestMenu && input.Events.Contains("tap:F11"),"脱战低血优先回血，不被附近怪物重新拉去攻击");
            assert(!input.LeftHeld && !input.Held.Contains(Keys.W) && !input.Events.GetRange(afterCombat,input.Events.Count-afterCombat).Contains("tap:Tab"),"低血确认期间停止移动与索敌");
            bot.Tick(low,3.6);assert(bot.Phase==Phase.Resting,"只看到附近怪物血条不会中断调息");
            low.Health=.06;bot.Tick(low,4);assert(bot.Phase==Phase.Combat,"调息时实际掉血才恢复战斗");
            bot.Tick(dead,4.2);assert(bot.Phase==Phase.ReviveWait,"调息或战斗中死亡都优先处理复活");

            settings=new Settings{Heal=false};input=new FakeInput();bot=new Controller(settings,input,0);
            var noRest=new Observation{Health=.05};bot.Tick(noRest,.1);bot.Tick(noRest,3);bot.Tick(noRest,4);
            assert(!input.Events.Contains("tap:F11") && !input.Events.Contains("tap:Escape") && bot.Phase==Phase.Search,"关闭调息后残血不打开动作栏或主菜单");
            noRest.Enemy=new Enemy{X=.5,Y=.6};bot.Tick(noRest,4.2);
            assert(bot.Phase==Phase.Combat && input.LeftHeld,"关闭调息后低血继续打怪");
            bot.Tick(dead,5);bot.Tick(dead,12);
            assert(bot.Phase==Phase.ReviveConfirm && bot.ReviveClicks==1,"关闭调息不影响死亡后原地复活");
            input=new FakeInput();bot=new Controller(settings,input,0);
            var nav=new NavigationFrame{SceneSample=new byte[120],SceneTexture=10,Confidence=.1};
            var clear=new Observation{Health=.8,Navigation=nav};
            for(int i=0;i<=44;i++)bot.Tick(clear,i*.1);
            assert(bot.RecoveryCount==1 && (input.Held.Contains(Keys.S) || input.Held.Contains(Keys.A) || input.Held.Contains(Keys.D)),"搜索持续前进无位移后执行后退横移脱困");
            clear.Unit=new UnitCandidate{X=.7,Y=.4,Confidence=.9,StableFrames=3};bot.Tick(clear,4.45);
            assert(bot.Phase==Phase.Search && (input.Held.Contains(Keys.S) || input.Held.Contains(Keys.A) || input.Held.Contains(Keys.D)),"搜索脱困动作不被新出现的外观候选打断");
            bot.Tick(combat,4.5);
            assert(bot.Phase==Phase.Combat && !input.Held.Contains(Keys.S) && !input.Held.Contains(Keys.A) && !input.Held.Contains(Keys.D) && input.LeftHeld,"脱困时遭遇怪物释放横移后退并保持普攻");
        }
    }
}
