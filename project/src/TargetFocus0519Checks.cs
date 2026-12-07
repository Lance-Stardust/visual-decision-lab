using System;
using System.Collections.Generic;
using System.Drawing;

namespace QijieFarm {
    internal static class TargetFocus0519Checks {
        private static Enemy E(){return new Enemy{X=.5,Y=.46,NameConfirmed=true,NameKind="小妖",Box=new Rectangle(465,240,30,10)};}
        private static Observation Scene(){var e=E();return new Observation{Health=1,Enemy=e,Enemies=new List<Enemy>{e}};}
        private static int Tabs(FakeInput input){return input.Events.FindAll(e=>e=="tap:Tab").Count;}
        private static Controller Bot(FakeInput input,bool teleport){return new Controller(new Settings{Heal=false,AutoTeleportReset=teleport,Transform=false,AvoidObstacles=false,VisualSearch=false},input,0);}
        internal static void Run(Action<bool,string> assert) {
            var focus=new CombatTargetFocus();var scene=Scene();focus.Update(scene,0);
            assert(focus.AllowsProbe,"未确认锁定的可见名称允许首次获取目标");focus.ProbeSent();
            focus.Update(scene,2.99);assert(!focus.AllowsProbe,"首次Tab未获锁定仍至少等待三秒，不按帧连发");
            focus.Update(scene,3.01);assert(focus.AllowsProbe,"连续名称而无锁定或真实入战可进行第二次获取");focus.ProbeSent();
            focus.Update(scene,5.99);assert(!focus.AllowsProbe,"第二次获取后同样保持三秒间隔");
            focus.Update(scene,6.02);assert(focus.AllowsProbe,"未确认空间目标允许最后一次获取重试");focus.ProbeSent();
            focus.Update(scene,12);assert(!focus.AllowsProbe && focus.Active,"含首次共三次后停止Tab，不能因名称持续出现无限重试");
            focus.Update(new Observation{Health=1},12.5);focus.Update(scene,13);
            assert(!focus.AllowsProbe && focus.Generation==1,"短暂名称遮挡与恢复不重新填充三次预算");

            foreach(string evidence in new[]{"top-lock","enter-combat"}) {
                focus=new CombatTargetFocus();scene=Scene();focus.Update(scene,0);focus.ProbeSent();
                scene.TopTarget=evidence=="top-lock";scene.Hud.BattleVisible=evidence=="enter-combat";focus.Update(scene,1);
                scene.TopTarget=false;scene.Hud.BattleVisible=false;focus.Update(scene,5);
                assert(!focus.AllowsProbe && focus.Active,"获得真实锁定或入战后保护当前活怪，不因重试计时到期而Tab切换："+evidence);
            }
            focus=new CombatTargetFocus();var topOnly=new Observation{Health=1,TopTarget=true};focus.Update(topOnly,0);
            assert(!focus.AllowsProbe,"只有刚出现的顶部条保留原有短暂追索保护");focus.Update(topOnly,8.1);
            assert(focus.AllowsProbe && !focus.Active,"连续残留顶部条超过八秒不能永久禁止后续探测");

            var input=new FakeInput();var bot=Bot(input,false);scene=Scene();
            for(int i=1;i<=180;i++)bot.Tick(scene,i*.1);
            assert(Tabs(input)==3 && input.LeftHeld,"真实控制器对未获锁定名字只尝试三次Tab，同时保留攻击输出");
            assert(bot.NoCombatSeconds>=17,"Tab/名字和攻击请求本身不重置真实交战计时");
            input=new FakeInput();bot=Bot(input,false);scene=Scene();bot.Tick(scene,.1);scene.TopTarget=true;
            for(int i=2;i<=180;i++)bot.Tick(scene,i*.1);
            assert(Tabs(input)==1 && input.LeftHeld,"已锁定当前怪仍仅首次Tab，新增重试不恢复周期切怪");

            foreach(bool top in new[]{false,true}) {
                input=new FakeInput();bot=Bot(input,true);scene=top?new Observation{Health=1,TopTarget=true}:Scene();
                for(int i=1;i<=850 && !input.Events.Contains("tap:M");i++)bot.Tick(scene,i*.1);
                assert(input.Events.Contains("tap:M"),"无实际交战的持续假证据不能无限阻止传送："+(top?"顶部残留":"未确认名称"));
                if(!top)assert(Tabs(input)<=3,"传送前一直可见的相同假名称不会刷新获取预算");
            }
        }
    }
}