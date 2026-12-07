using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class Selection0520Checks {
        private static Settings Options(bool teleport=false){return new Settings{Heal=false,Transform=false,AutoTeleportReset=teleport,AvoidObstacles=false,VisualSearch=true};}
        private static Enemy E(double x,double depth,string kind){return new Enemy{X=x,Y=depth,NameDepth=depth,NameConfirmed=true,NameKind=kind,Box=new Rectangle((int)(x*960)-15,(int)(depth*540),30,10)};}
        private static Observation Scene(Enemy preferred,params Enemy[] choices){return new Observation{Health=1,Enemy=preferred,Enemies=new List<Enemy>(choices)};}
        private static NamedWorldObject Lamp(){return new NamedWorldObject{TrackId=52,Kind="Lantern",Name="神秘妖啼灯",X=.5,Y=.43,Confidence=.95,StableFrames=3,LabelBox=new Rectangle(440,220,70,15)};}
        private static int Taps(FakeInput input,Keys key){return input.Events.FindAll(e=>e=="tap:"+key).Count;}
        internal static void Run(Action<bool,string> assert) {
            // B05/B09: a nearby monster must beat a lantern even when only its
            // spatial bar survived the name recognition on this frame.
            var input=new FakeInput();var bot=new Controller(Options(),input,0);
            var lamp=Lamp();var scene=new Observation{Health=1};scene.Objects.Add(lamp);bot.Tick(scene,.1);
            assert(bot.Phase==Phase.ApproachInteract && bot.ObjectApproachCount==1,"新标注优先级检查先实际进入灯笼接近");
            scene.Enemy=new Enemy{X=.18,Y=.48};scene.Enemies.Add(scene.Enemy);bot.Tick(scene,.2);
            assert(bot.Phase==Phase.Combat && bot.SelectedObject==null && input.LeftHeld && input.Steering<0 && !input.Held.Contains(Keys.W),"灯前出现侧面空间敌人即转向攻击，不再向无怪的灯方向前行");

            input=new FakeInput();bot=new Controller(Options(),input,0);
            scene=new Observation{Health=1,TopTarget=true};scene.Objects.Add(Lamp());bot.Tick(scene,.1);
            assert(bot.Phase==Phase.ApproachInteract && bot.SelectedObject!=null && !input.LeftHeld,"单独顶部残留条不会当作空间怪物永久阻止追灯");

            input=new FakeInput();bot=new Controller(Options(),input,0);
            scene=new Observation{Health=1};scene.Objects.Add(Lamp());bot.Tick(scene,.1);
            scene.Unit=new UnitCandidate{X=.2,Y=.45,Confidence=.95,StableFrames=3,MotionConfirmed=true,MotionTrackId=520};scene.Units.Add(scene.Unit);
            bot.Tick(scene,.2);
            assert(bot.Phase==Phase.Approach && bot.SelectedObject==null && input.Steering<0 && !input.LeftHeld,"已确认运动的侧边候选先获有界接近索敌机会，不被灯笼目标抢走也不冒充已入战");
            assert(!bot.BattleRemembered && !bot.TransformCombatConfirmed,"对象优先级修正不让名称或运动证据首次授权化形");

            // First choose the nearest group, then preserve an actual/attempted
            // acquisition. New close monsters must not revive periodic Tab.
            input=new FakeInput();bot=new Controller(Options(),input,0);
            var far=E(.80,.31,"头目");bot.Tick(Scene(far,far),.1);
            var near=E(.20,.60,"小妖");scene=Scene(near,far,near);bot.Tick(scene,.2);
            assert(bot.TargetFocusGeneration==2 && bot.TargetFocusX<.3 && input.Steering<0 && input.LeftHeld && Taps(input,Keys.Tab)==0,"尚未Tab的远头目可让位给明显更近的小妖，转向近怪而不走中央空地");
            near=E(.5,.6,"小妖");scene=Scene(near,near);scene.GlobalMotionConfidence=.9;scene.GlobalMotionX=288;bot.Tick(scene,.4);
            assert(Taps(input,Keys.Tab)==1 && input.LeftHeld,"转向近怪至面前后尝试Tab并保持输出");
            var closest=E(.8,.82,"头目");scene=Scene(closest,near,closest);bot.Tick(scene,.6);
            assert(bot.TargetFocusGeneration==2 && bot.TargetFocusX<.6 && Taps(input,Keys.Tab)==1,"首次Tab后即使锁定条漏检，更近头目也不切走可能仍存活的当前小妖");

            var focus=new CombatTargetFocus();far=E(.7,.3,"小妖");far.Y=.6;focus.Update(Scene(far,far),0);
            near=E(.2,.5,"小妖");near.Y=.4;var selected=focus.Update(Scene(near,far,near),.1);
            assert(selected!=null && selected.X<.3 && selected.NameDepth==.5,"候选距离采用名字深度，匹配血条高度差不能颠倒近远且复制保留深度");
            focus=new CombatTargetFocus();far=E(.7,.3,"小妖");focus.Update(Scene(far,far),0);
            near=E(.2,.6,"头目");scene=Scene(near,far,near);scene.TopTarget=true;selected=focus.Update(scene,.1);
            assert(selected!=null && selected.X>.6 && focus.Generation==1,"当前目标已出现锁定条时近怪排序不抢活怪");
            focus=new CombatTargetFocus();focus.Update(Scene(far,far),0);
            focus.Update(new Observation{Health=1,TopTarget=true},.1);
            selected=focus.Update(Scene(near,far,near),.3);
            assert(selected!=null && selected.X>.6 && focus.Generation==1 && !focus.AllowsProbe,"空间名称暂缺时出现的锁定证据仍被保留，不在下一帧抢新怪");

            input=new FakeInput();bot=new Controller(Options(true),input,0);
            near=E(.85,.55,"小妖");scene=Scene(near,near);scene.Objects.Add(Lamp());bot.Tick(scene,60.1);
            assert(bot.ResetReviewStage=="Engage" && Taps(input,Keys.M)==0 && bot.ObjectApproachCount==0 && input.Steering>0 && input.LeftHeld,"一分钟到期仍先转向侧面真实名称，不能选灯或直开地图");
            scene.Hud.BattleVisible=true;bot.Tick(scene,60.4);
            assert(bot.NoCombatSeconds==0 && Taps(input,Keys.M)==0 && bot.ResetReviewStage=="Idle","实际入战刷新无战斗时钟并结束传送复查");

            input=new FakeInput();bot=new Controller(Options(true),input,0);near=E(.5,.55,"小妖");scene=Scene(near,near);scene.Objects.Add(Lamp());
            for(int i=0;i<130 && Taps(input,Keys.M)==0;i++)bot.Tick(scene,60.1+i*.1);
            assert(Taps(input,Keys.M)==1 && Taps(input,Keys.Tab)<=3 && bot.ObjectApproachCount==0,"只有持续假名称而从无真实交战仍受十秒复查与三次Tab上限约束，不永久拖延重置");
        }
    }
}
