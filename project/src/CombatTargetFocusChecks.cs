using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class CombatTargetFocusChecks {
        private static Enemy E(double x,double y,string kind){return new Enemy{X=x,Y=y,NameConfirmed=true,NameKind=kind,Box=new Rectangle((int)(x*960)-12,(int)(y*540),24,10)};}
        private static Observation Scene(Enemy preferred,params Enemy[] all){return new Observation{Health=1,Enemy=preferred,Enemies=new List<Enemy>(all)};}
        private static int Tabs(FakeInput input){return input.Events.FindAll(e=>e=="tap:Tab").Count;}
        private static Controller Bot(FakeInput input){return new Controller(new Settings{Heal=false,AutoTeleportReset=false,Transform=false,AvoidObstacles=false,VisualSearch=false},input,0);}
        internal static void Run(Action<bool,string> assert) {
            var input=new FakeInput();var bot=Bot(input);var original=E(.5,.46,"小妖");
            bot.Tick(Scene(original,original),.1);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && Tabs(input)==1,"首次对准名称怪仍立即Tab一次并持续普攻，不被保持目标机制阻塞");
            int generation=bot.TargetFocusGeneration;
            for(int i=2;i<=90;i++) {
                original=E(.51,.46,"小妖");var newcomer=E(.30,.63,"头目");
                var o=Scene(newcomer,original,newcomer);o.TopTarget=true;bot.Tick(o,i*.1);
            }
            assert(Tabs(input)==1 && bot.TargetFocusGeneration==generation && bot.TargetFocusX>.49 && bot.TargetFocusX<.53,"当前怪连续存在且锁定条有效时，路过更近头目不抢走目标或再次Tab");
            assert(input.LeftHeld && bot.SkillAttemptCount>6 && bot.TargetSwitchSuppressedCount>0,"保持旧怪期间仍持续普攻与技能，并记录新候选被延后");
            assert(input.Steering>=0,"新的左侧近怪不能让原本右侧目标的转向反转");

            input=new FakeInput();bot=Bot(input);original=E(.72,.45,"小妖");bot.Tick(Scene(original,original),.1);
            var other=E(.25,.47,"头目");var onlyOther=Scene(other,other);onlyOther.TopTarget=true;
            bot.Tick(onlyOther,.8);
            assert(bot.TargetFocusActive && bot.TargetFocusMissingSeconds>.6 && input.Steering>0 && input.LeftHeld,"旧目标短暂离屏时朝旧位置找回，另一侧新名称不改变追索方向");
            for(int i=9;i<=36;i++)bot.Tick(onlyOther,i*.1);
            assert(Tabs(input)==0 && bot.TargetFocusGeneration==1,"仍有顶部目标条的短暂离屏期间，停稳追索也不Tab切怪");
            onlyOther.TopTarget=false;bot.Tick(onlyOther,3.7);
            assert(bot.TargetFocusGeneration==1 && bot.TargetFocusActive,"顶部锁定条瞬间漏检不把追索宽限突然缩短并抢锁新怪");
            original=E(.74,.45,"小妖");var restored=Scene(other,original,other);restored.TopTarget=true;bot.Tick(restored,3.8);
            assert(bot.TargetFocusGeneration==1 && bot.TargetFocusMissingSeconds==0 && bot.TargetFocusX>.70,"原怪回到原位置后续接同一空间目标，不重建到新怪");
            var stale=new Observation{Health=1,TopTarget=true};for(int i=39;i<=130;i++)bot.Tick(stale,i*.1);
            assert(!bot.TargetFocusActive && !input.LeftHeld && bot.Phase!=Phase.Combat,"顶部条残留而空间怪物消失满八秒后，释放目标并停止空打");

            input=new FakeInput();bot=Bot(input);original=E(.7,.45,"小妖");bot.Tick(Scene(original,original),.1);
            other=E(.2,.48,"头目");onlyOther=Scene(other,other);bot.Tick(onlyOther,1);
            assert(bot.TargetFocusGeneration==1 && bot.TargetFocusX>.6,"无锁定条时仍给旧怪短暂遮挡宽限，不立即追另一侧怪");
            bot.Tick(onlyOther,3.4);
            assert(bot.TargetFocusGeneration==2 && bot.TargetFocusX<.3 && input.LeftHeld,"旧怪无任何锁定证据超过3.2秒后才允许接管另一只可见怪");

            // Same-kind monsters crossing: geometry/velocity may become
            // ambiguous. We test that ambiguity cannot request Tab or select
            // the frame's nearer-ranked passer-by as a proven new identity.
            var focus=new CombatTargetFocus();original=E(.30,.46,"小妖");focus.Update(Scene(original,original,E(.7,.46,"小妖")),0);
            original=E(.36,.46,"小妖");other=E(.64,.46,"小妖");focus.Update(Scene(other,original,other),.5);
            original=E(.41,.46,"小妖");other=E(.48,.46,"小妖");focus.Update(Scene(other,original,other),1);
            assert(focus.Generation==1 && focus.X<.46,"两只同类靠近交叉时延续原来运动轨迹，不按当前靠近中心排序切换");
            original=E(.465,.46,"小妖");other=E(.475,.46,"小妖");var ambiguous=focus.Update(Scene(other,original,other),1.5);
            assert(ambiguous==null && focus.Active && focus.Reason.StartsWith("ambiguous") && !focus.AllowsProbe,"两怪交叉无法区分时保留原方向并暂停Tab，不把歧义当成功识别同一实体");
            original=E(.55,.46,"小妖");other=E(.39,.46,"小妖");var resumed=focus.Update(Scene(other,original,other),2);
            assert(resumed!=null && resumed.X>.5 && focus.Generation==1,"交叉后与原运动方向连续的目标恢复，同类反向路过者不夺取焦点");

            focus=new CombatTargetFocus();original=E(.70,.45,"小妖");focus.Update(Scene(original,original),0);
            original=E(.5,.45,"小妖");var camera=Scene(original,original,E(.7,.45,"小妖"));camera.GlobalMotionConfidence=.9;camera.GlobalMotionX=-192;
            var moved=focus.Update(camera,.4);
            assert(moved!=null && Math.Abs(moved.X-.5)<.01 && focus.Generation==1,"可测背景位移用于跟随原怪，镜头把其移向中心不当成换怪");

            foreach(string clear in new[]{"death","map","battle-ended"}) {
                input=new FakeInput();bot=Bot(input);original=E(.5,.45,"小妖");bot.Tick(Scene(original,original),.1);
                var o=new Observation{Health=1};o.Map.Visible=clear=="map";o.Hud.DeathVisible=clear=="death";o.Hud.BattleEnded=clear=="battle-ended";
                bot.Tick(o,.2);
                assert(!bot.TargetFocusActive && !input.LeftHeld,"实际Tick即时清理空间焦点并释放攻击："+clear);
            }
            input=new FakeInput();bot=Bot(input);original=E(.5,.45,"小妖");var caption=Scene(original,original);bot.Tick(caption,.1);
            caption.F=true;caption.Interaction.Kind="Capture";bot.Tick(caption,.2);
            assert(bot.CaptureCount==1 && !input.LeftHeld,"保持战斗目标不能阻止真实捕捉F抢占");
            caption.Interaction.Kind="Offering";bot.Tick(caption,.3);
            assert(bot.InteractionCount==1 && bot.OfferingInteractionBlocked,"保持目标改动不放行供奉交互");

            var names=new List<NamedEnemy>{new NamedEnemy{X=.30,Y=.4,Kind="小妖",Box=new Rectangle(275,210,20,9)},new NamedEnemy{X=.6,Y=.3,Kind="头目",Box=new Rectangle(565,155,20,9)}};
            var choices=Vision.EnemyChoices(names,new List<Rectangle>{new Rectangle(270,220,48,9)},960,540);
            assert(choices.Count==2 && choices[0].NameKind=="小妖" && choices[1].NameKind=="头目","视觉保留全体命名怪及对应血条，每个空间目标只计一次供持续跟踪");
            TargetFocus0519Checks.Run(assert);
        }
    }
}
