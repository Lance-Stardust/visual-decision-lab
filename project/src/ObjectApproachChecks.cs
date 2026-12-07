using System;
using System.Drawing;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class ObjectApproachChecks {
        private static Settings Options(){return new Settings{Heal=false,AutoTeleportReset=false};}
        private static int Taps(FakeInput input,Keys key){return input.Events.FindAll(e=>e=="tap:"+key).Count;}
        private static bool Moving(FakeInput input){return input.Held.Contains(Keys.W)||input.Held.Contains(Keys.A)||input.Held.Contains(Keys.S)||input.Held.Contains(Keys.D);}
        private static NamedWorldObject Object(int id,string kind,string name,double x,int stable) {
            return new NamedWorldObject{TrackId=id,Kind=kind,Name=name,X=x,Y=.43,Confidence=.95,StableFrames=stable,LabelBox=new Rectangle((int)(x*960)-35,220,70,15)};
        }
        private static Observation Frame(NamedWorldObject item,double health) {
            var frame=new Observation{Health=health};if(item!=null)frame.Objects.Add(item);return frame;
        }
        internal static void Run(Action<bool,string> assert) {
            var settings=Options();var input=new FakeInput();var bot=new Controller(settings,input,0);
            var lantern=Object(1,"Lantern","神秘妖啼灯",.5,1);var scene=Frame(lantern,1);
            bot.Tick(scene,.1);
            assert(bot.SelectedObject==null && bot.ObjectApproachCount==0,"仅一帧物体名称不会立即开始追逐");
            lantern.StableFrames=2;bot.Tick(scene,.2);
            assert(bot.Phase==Phase.ApproachInteract && bot.SelectedObject==lantern && bot.ObjectApproachCount==1 && input.Held.Contains(Keys.W) && !input.LeftHeld,"稳定两帧的静止灯笼可直接靠近，无需怪物运动证明");
            assert(!String.IsNullOrEmpty(bot.ObjectApproachNote) && Taps(input,Keys.Tab)==0,"靠近交互物体有独立状态且不按Tab锁怪");

            input=new FakeInput();bot=new Controller(settings,input,0);var side=Object(2,"Cauldron","聚魂玄鼎",.8,2);scene=Frame(side,1);bot.Tick(scene,.1);
            assert(bot.Phase==Phase.ApproachInteract && input.Steering>0 && !Moving(input) && !input.LeftHeld,"玄鼎在侧面时先朝它转向，不盲目往当前朝向走");
            side.X=.54;bot.Tick(scene,.3);
            assert(input.Held.Contains(Keys.W),"物体进入前方后再向其靠近");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=Frame(lantern,1);bot.Tick(scene,.1);scene.F=true;bot.Tick(scene,.4);
            assert(Taps(input,Keys.F)==1 && bot.InteractionCount==1 && bot.SelectedObject==null && bot.Phase!=Phase.ApproachInteract && !Moving(input) && input.Steering==0,"到达物体出现F时停止靠近并只尝试一次交互");
            for(int i=5;i<=26;i++)bot.Tick(scene,i*.1);
            assert(Taps(input,Keys.F)==1 && bot.ObjectApproachCount==1 && bot.SelectedObject==null,"持续提示及同一物体轨迹不会导致重复F或重新追逐");
            var cauldron=Object(3,"Cauldron","聚魂玄鼎",.5,2);bot.Tick(Frame(cauldron,1),4.5);
            assert(bot.SelectedObject==cauldron && bot.ObjectApproachCount==2,"交互后的短等待结束后仍能靠近其它类型和名称的物体");

            input=new FakeInput();bot=new Controller(settings,input,0);
            var barOnly=new Observation{Health=1,Enemy=new Enemy{X=.5,Y=.6}};bot.Tick(barOnly,.1);
            barOnly.Objects.Add(lantern);bot.Tick(barOnly,.4);
            assert(bot.Phase==Phase.Combat && bot.SelectedObject==null && input.LeftHeld,"空间敌条已经可见时先攻击，不因小字名称漏识别转去追灯");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=Frame(lantern,1);bot.Tick(scene,.1);scene.Hud.BattleVisible=true;bot.Tick(scene,.3);
            assert(bot.Phase==Phase.Combat && bot.SelectedObject==null && input.LeftHeld && !Moving(input),"接近物体途中出现真实入战提示立即停止靠近并应战");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=Frame(lantern,1);scene.Hud.TransformReady=true;bot.Tick(scene,.1);
            scene.Health=.8;bot.Tick(scene,.3);
            assert(bot.Phase==Phase.ApproachInteract,"单帧血条下降不会误中止物体靠近");
            bot.Tick(scene,.5);bot.Tick(scene,.9);
            assert(bot.Phase==Phase.Combat && bot.SelectedObject==null && input.LeftHeld && !Moving(input),"即使进入提示漏识别，两帧确认受伤也立即中断物体靠近并应战");
            assert(Taps(input,Keys.Oemtilde)==0 && !bot.TransformCombatConfirmed,"物体接近时的独立受伤检测不能首次授权化形");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=Frame(lantern,1);bot.Tick(scene,.1);
            scene.F=true;scene.Hud.BattleVisible=true;bot.Tick(scene,.3);
            assert(bot.Phase==Phase.InteractionWait && !input.LeftHeld && bot.SelectedObject==null,"到达F和入战提示同帧出现时先完整等待开启，战斗不能提前打断");
            bot.Tick(scene,4.4);
            assert(bot.Phase==Phase.Combat && input.LeftHeld,"四秒开启完成后仍在战斗时立即应战而非返回漫游");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=Frame(cauldron,1);bot.Tick(scene,.1);
            var empty=Frame(null,1);bot.Tick(empty,.5);
            assert(bot.Phase==Phase.ApproachInteract && !Moving(input),"物体名称短暂遮挡时停步等待而不是继续盲走");
            bot.Tick(empty,1.2);
            assert(bot.Phase==Phase.Search && bot.SelectedObject==null && bot.ObjectAbandonCount==1,"玄鼎消失超过一秒后仍按原规则有界放弃");
            bot.Tick(scene,4.5);
            assert(bot.ObjectApproachCount==1 && bot.SelectedObject==null,"消失失败的同一物体在冷却内不会马上重新追逐");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=Frame(lantern,1);
            for(int i=1;i<=84;i++)bot.Tick(scene,i*.1);
            assert(bot.Phase==Phase.Search && bot.ObjectAbandonCount==1 && bot.ObjectApproachCount==1 && bot.SelectedObject==null,"物体一直可见但八秒内未出现F时放弃，避免无限追逐");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=Frame(lantern,1);
            scene.Navigation=new NavigationFrame{SceneSample=new byte[120],SceneTexture=10,Confidence=.1};
            for(int i=1;i<=32;i++)bot.Tick(scene,i*.1);
            assert(bot.RecoveryCount==1 && bot.Phase==Phase.Search && bot.SelectedObject==null && bot.ObjectAbandonCount==1,"靠近物体前进无位移时启动脱困并清除旧物体目标");
            scene.Objects.Clear();scene.Objects.Add(Object(4,"Cauldron","聚魂玄鼎",.5,2));
            for(int i=33;i<=42;i++)bot.Tick(scene,i*.1);
            assert(bot.RecoveryCount==1 && bot.ObjectApproachCount==1 && bot.SelectedObject==null && (input.Held.Contains(Keys.S)||input.Held.Contains(Keys.A)||input.Held.Contains(Keys.D)),"脱困期间出现另一物体不会重新接近或重置后退侧移计划");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=Frame(lantern,1);
            scene.Navigation=new NavigationFrame{SceneSample=new byte[120],SceneTexture=10,Confidence=.8,CenterRisk=.8};
            for(int i=1;i<=8;i++)bot.Tick(scene,i*.1);
            assert(bot.RecoveryCount==0 && input.Steering!=0 && !input.Held.Contains(Keys.W),"前方持续遮挡时先执行绕障转向");
            scene.Objects.Clear();for(int i=9;i<=27;i++)bot.Tick(scene,i*.1);
            assert(bot.RecoveryCount==1 && bot.SelectedObject==null && bot.Phase==Phase.Search,"绕障期间名称丢失不能取消导航，仍受阻时继续升级脱困");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=Frame(lantern,1);bot.Tick(scene,.1);
            scene.Hud.DeathVisible=true;scene.Health=0;scene.F=true;bot.Tick(scene,.3);
            assert(bot.Phase==Phase.ReviveWait && bot.SelectedObject==null && !Moving(input) && input.Steering==0 && Taps(input,Keys.F)==0,"靠近物体时死亡优先取消动作，F也不能抢先触发");
            input=new FakeInput();bot=new Controller(settings,input,0);scene=Frame(lantern,1);bot.Tick(scene,.1);
            scene.Map.Visible=true;scene.F=true;bot.Tick(scene,.3);
            assert(!Moving(input) && input.Steering==0 && !input.LeftHeld && Taps(input,Keys.F)==0,"地图出现后停止靠近和交互输入");

            settings=Options();settings.AutoTeleportReset=true;input=new FakeInput();bot=new Controller(settings,input,0);scene=Frame(lantern,1);bot.Tick(scene,60);
            ResetReview0519Checks.AdvanceUntilReset(bot,input,scene,60);
            assert(bot.Phase==Phase.PositionReset && Taps(input,Keys.M)==1 && bot.ObjectApproachCount==0,"一分钟重置已经到期时，新物体不能抢在地图重置之前无限拖延");
            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(scene,59.5);
            for(int i=240;i<=271;i++)bot.Tick(scene,i*.25);
            ResetReview0519Checks.AdvanceUntilReset(bot,input,scene,67.75);
            assert(bot.Phase==Phase.PositionReset && Taps(input,Keys.M)==1 && bot.ObjectApproachCount==1,"已开始的物体靠近只获有限八秒预算，之后允许一分钟地图重置");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=Frame(lantern,1);bot.Tick(scene,59);
            scene.Health=.8;bot.Tick(scene,59.2);bot.Tick(scene,59.4);
            bot.Tick(scene,61.5);bot.Tick(scene,61.8);
            assert(Taps(input,Keys.M)==0,"独立检测到受伤会刷新交战计时，不能在两秒提示过期后马上打开地图");

            settings=Options();input=new FakeInput();bot=new Controller(settings,input,0);scene=Frame(lantern,1);
            scene.Enemy=new Enemy{X=.5,Y=.45,NameConfirmed=true};bot.Tick(scene,.1);
            assert(bot.Phase==Phase.Combat && bot.SelectedObject==null && bot.ObjectApproachCount==0 && input.LeftHeld && input.Held.Contains(Keys.W) && Taps(input,Keys.Tab)==1,"确认中文怪物名称后无需运动证明，优先于物体并在对准时Tab索敌");
            input=new FakeInput();bot=new Controller(settings,input,0);scene.Enemy.X=.8;bot.Tick(scene,.1);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && input.Steering>0 && !Moving(input) && Taps(input,Keys.Tab)==0,"确认名字的侧面怪物先转向，未对准时不盲走或Tab");
            scene.Enemy.X=.5;scene.GlobalMotionConfidence=.9;scene.GlobalMotionX=-288;bot.Tick(scene,.3);
            assert(input.Held.Contains(Keys.W) && Taps(input,Keys.Tab)==1,"镜头背景与同一命名怪一起移入前方后恢复接近与首次索敌");
        }
    }
}
