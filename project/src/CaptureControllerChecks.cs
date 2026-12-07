using System;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class CaptureControllerChecks {
        private static int Taps(FakeInput input,Keys key){return input.Events.FindAll(e=>e=="tap:"+key).Count;}
        private static bool Idle(FakeInput input){return input.Held.Count==0 && !input.LeftHeld && input.Steering==0;}
        private static Observation Cue(){return new Observation{Health=1,F=true,Interaction=new InteractionObservation{Visible=true,Kind="Capture",Evidence="capture-text+F",Confidence=.9}};}
        internal static void Run(Action<bool,string> assert) {
            var settings=new Settings{Heal=false,AutoTeleportReset=false};
            var input=new FakeInput();var bot=new Controller(settings,input,0);
            var scene=new Observation{Health=1,Enemy=new Enemy{X=.5,Y=.4,NameConfirmed=true}};
            bot.Tick(scene,.1);
            assert(input.LeftHeld && input.Held.Contains(Keys.W),"捕捉回归先建立正在移动与普攻的场景");
            scene.F=true;scene.Interaction=Cue().Interaction;scene.Shield=true;
            scene.Hud.InterruptE=true;scene.Hud.TransformReady=true;scene.Hud.BattleVisible=true;scene.G=true;
            int before=input.Events.Count;bot.Tick(scene,.2);
            var actions=input.Events.GetRange(before,input.Events.Count-before);
            assert(Taps(input,Keys.F)==1 && bot.CaptureCount==1 && bot.InteractionCount==1,"包含捕捉的真实F无需等待运动或避开金色罩子即可立即触发");
            assert(Idle(input) && actions.Count==2 && actions[0]=="release" && actions[1]=="tap:F","捕捉本帧先释放动作再F，不混入攻击技能或转向");
            assert(bot.Phase==Phase.Combat && bot.InteractionWaitRemaining==0 && bot.LastInteractionKind=="Capture","捕捉不进入宝箱四秒等待，保留原战斗流程");
            bot.Tick(scene,.3);
            assert(input.LeftHeld && bot.InteractionWaitRemaining==0 && Taps(input,Keys.F)==1,"捕捉后下一帧恢复战斗，同一个提示不会重复F");
            scene.Interaction.Kind="Generic";scene.Shield=false;bot.Tick(scene,2.5);
            assert(Taps(input,Keys.F)==1 && bot.Phase!=Phase.InteractionWait,"捕捉字形短暂漏识别成普通F不触发第二次F或开启等待");
            scene.Interaction.Kind="Capture";bot.Tick(scene,2.7);
            assert(Taps(input,Keys.F)==1,"持续捕捉提示经过普通F分类抖动后仍保持去重");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=Cue();bot.Tick(scene,.1);
            scene.F=false;bot.Tick(scene,.15);bot.Tick(scene,.951);scene.F=true;bot.Tick(scene,.952);
            assert(Taps(input,Keys.F)==2 && bot.CaptureCount==2,"捕捉消失0.8秒后新提示立即F，不受普通两秒节流限制");
            scene.F=false;bot.Tick(scene,1);scene.F=true;bot.Tick(scene,1.5);
            assert(Taps(input,Keys.F)==2,"捕捉短暂闪烁小于0.8秒不会重复F");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=Cue();scene.Interaction.Kind="Generic";bot.Tick(scene,.1);
            scene.Interaction.Kind="Capture";bot.Tick(scene,1);bot.Tick(scene,4.099);
            assert(bot.Phase==Phase.InteractionWait && Taps(input,Keys.F)==1 && bot.CaptureCount==0,"已有宝箱开启的完整四秒不能被新捕捉提示提前打断");
            bot.Tick(scene,4.1);
            assert(Taps(input,Keys.F)==2 && bot.CaptureCount==1 && bot.InteractionWaitRemaining==0,"宝箱等待完成后可立即处理捕捉，不要求先消失普通F");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=Cue();scene.Hud.DeathVisible=true;bot.Tick(scene,.1);
            assert(Taps(input,Keys.F)==0 && bot.Phase==Phase.ReviveWait,"死亡面板优先于捕捉提示");
            input=new FakeInput();bot=new Controller(settings,input,0);scene=Cue();scene.Map.Visible=true;bot.Tick(scene,.1);
            assert(Taps(input,Keys.F)==0 && Idle(input),"地图界面不触发捕捉F");
            input=new FakeInput();bot=new Controller(new Settings{Interact=false,Heal=false,AutoTeleportReset=false},input,0);bot.Tick(Cue(),.1);
            assert(Taps(input,Keys.F)==0 && bot.CaptureCount==0,"关闭F自动交互也关闭捕捉");

            input=new FakeInput();bot=new Controller(settings,input,0);scene=Cue();scene.Interaction.Kind="UnclassifiedColoredF";
            scene.Enemy=new Enemy{X=.6,Y=.45};bot.Tick(scene,.1);
            assert(Taps(input,Keys.F)==0 && input.LeftHeld,"只确认白圆F和右侧彩色标签时先处理附近怪物，不能误把开箱当立即捕捉");
            scene.Enemy=null;scene.Hud.BattleEnded=true;bot.Tick(scene,.2);
            assert(Taps(input,Keys.F)==1 && bot.LastInteractionKind=="UnclassifiedColoredF" && bot.CaptureCount==0 && bot.InteractionWaitRemaining==4,
                "清场后恢复彩色F的通用交互，保留四秒等待且不冒报捕捉成功");
            bot.Tick(scene,4.3);bot.Tick(scene,5);
            assert(Taps(input,Keys.F)==1,"同一未知彩色F提示不重复按键");
            input=new FakeInput();bot=new Controller(settings,input,0);scene=Cue();scene.Interaction.Kind="UnclassifiedColoredF";
            scene.NamedEnemies.Add(new NamedEnemy{Kind="小妖",X=.7,Y=.4});bot.Tick(scene,.1);
            assert(Taps(input,Keys.F)==0,"单独可见小妖名称也阻止未知彩色F先于清怪");

            string actualPrompt=Path.Combine(Path.GetDirectoryName(AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar)),"samples","capture-real-orange-0514.png");
            if(File.Exists(actualPrompt))using(var supplied=new Bitmap(actualPrompt))using(var frame=new Bitmap(1920,1080)) {
                using(var graphics=Graphics.FromImage(frame)){graphics.Clear(Color.FromArgb(35,48,59));graphics.DrawImageUnscaled(supplied,250,200);}
                var vision=new Vision(settings);var actual=vision.Read(frame);
                assert(actual.F && actual.Interaction.Kind=="Capture","用户白底橙字实图经过完整Vision而非仅交互模块后仍确认捕捉");
                input=new FakeInput();bot=new Controller(settings,input,0);
                bot.Tick(new Observation{Health=.8,Enemy=new Enemy{X=.5,Y=.4}},.1);
                int actionsBefore=input.Events.Count;bot.Tick(actual,.2);var sent=input.Events.GetRange(actionsBefore,input.Events.Count-actionsBefore);
                assert(Taps(input,Keys.F)==1 && bot.CaptureCount==1 && bot.InteractionWaitRemaining==0 && Idle(input) && sent.Count==2 && sent[0]=="release" && sent[1]=="tap:F",
                    "用户捕捉实图从识别进入控制器，当帧释放动作再F且不混入四秒开箱或技能");
                bot.Tick(actual,.3);bot.Tick(actual,.5);
                assert(Taps(input,Keys.F)==1,"真实捕捉图持续可见时只发送一次F");
            }

            // Recording verifies decisions only; it deliberately does not claim game success.
            string directory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"capture-monitor-check");
            Directory.CreateDirectory(directory);
            try {
                input=new FakeInput();bot=new Controller(settings,input,0);scene=Cue();bot.Tick(scene,.1);
                var monitor=new RuntimeMonitor(settings,directory);
                using(var frame=new Bitmap(960,540))monitor.Update(frame,scene,bot,.1,bot.Status);
                RuntimeStatus saved;using(var file=File.OpenRead(Path.Combine(directory,"status.json")))saved=(RuntimeStatus)new DataContractJsonSerializer(typeof(RuntimeStatus)).ReadObject(file);
                assert(saved.CaptureCount==1 && saved.InteractionKind=="Capture" && saved.LastInteractionKind=="Capture" && saved.InteractionWaitRemaining==0,"监控记录捕捉类型及尝试计数，区别宝箱等待");
            } finally {
                foreach(string file in new[]{"status.json","status.json.tmp","latest.png","latest.png.tmp"}){string path=Path.Combine(directory,file);if(File.Exists(path))File.Delete(path);}
                Directory.Delete(directory,false);
            }
        }
    }
}
