using System;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal static class ChestChecks {
        private static Bitmap Scene(Bitmap source,bool window,int x,int y) {
            var canvas=new Bitmap(1920,1080);
            using(var g=Graphics.FromImage(canvas)) {
                g.Clear(Color.FromArgb(70,100,140));
                if(window)g.DrawImage(source,new Rectangle(0,0,1920,1080),new Rectangle(1,31,1920,1080),GraphicsUnit.Pixel);
                else g.DrawImageUnscaled(source,x,y);
            }
            return canvas;
        }
        internal static void Run(Action<bool,string> assert,string samples,string models) {
            var detector=new ChestVision(models);var names=new NamedObjectVision(models);var interaction=new InteractionVision(models);
            string far=Path.Combine(samples,"chest-far-0510.png");
            if(!File.Exists(far))return;
            using(var source=new Bitmap(far))using(var canvas=Scene(source,true,0,0)) {
                var found=detector.Read(new Pixels(canvas));
                assert(found.Count==1 && found[0].Kind=="Chest" && found[0].X>.19 && found[0].X<.28,"真实远处无名称屋顶箱按形状与材质发现，落在左前方而非右侧角色HUD");
                var settings=new Settings{Heal=false,AutoTeleportReset=false,Transform=false};
                var vision=new Vision(settings);vision.Read(canvas,1,true);var observed=vision.Read(canvas,1.2,true);
                assert(observed.Objects.Exists(item=>item.Kind=="Chest" && item.StableFrames>=2),"远箱经过完整视觉管线仍输出稳定交互物，不被未出现F挡住");
                var input=new FakeInput();var controller=new Controller(settings,input,0);controller.Tick(observed,1.2);
                assert(controller.Phase==Phase.ApproachInteract && controller.SelectedObject.Kind=="Chest" && input.Steering<0 && !input.LeftHeld,"真实远箱画面在无怪时驱动向左靠近，而不是当怪物攻击");
            }
            foreach(string kind in new[]{"roof","flat"})using(var source=new Bitmap(Path.Combine(samples,"chest-"+kind+"-crop-0510.png"))) {
                foreach(Point position in new[]{new Point(650,300),new Point(850,450)})using(var canvas=Scene(source,false,position.X,position.Y)) {
                    var p=new Pixels(canvas);var found=detector.Read(p);
                    assert(found.Count==1 && found[0].Kind=="Chest" && found[0].X>position.X/1920.0 && found[0].X<(position.X+source.Width)/1920.0,"真实"+kind+"宝箱原像素贴入全屏再正常下采样可识别，坐标随物体移动 "+position);
                    if(kind=="roof")assert(names.Read(p).Exists(o=>o.Kind=="Chest" && o.Name=="神秘宝箱"),"宝箱名称提供独立的完整字形证据 "+position);
                }
                foreach(double scale in new[]{.70,.85,1.15,1.30,1.50})using(var canvas=new Bitmap(1920,1080)) {
                    using(var g=Graphics.FromImage(canvas)) {
                        g.Clear(Color.FromArgb(70,100,140));
                        g.DrawImage(source,650,300,(int)Math.Round(source.Width*scale),(int)Math.Round(source.Height*scale));
                    }
                    assert(detector.Read(new Pixels(canvas)).Count==1,"真实"+kind+"外观在额外距离缩放后仍覆盖连续像素尺度："+scale);
                }
            }
            using(var source=new Bitmap(Path.Combine(samples,"chest-open-crop-0510.png")))using(var canvas=Scene(source,false,650,300)) {
                var p=new Pixels(canvas);var cue=interaction.Read(p);detector.ClassifyPrompt(p,cue);
                assert(cue.Visible && cue.Kind=="Opening","真实近处F开启字样产生Opening，物体身份与字样分开");
                var withoutHealth=new Vision(new Settings{Heal=false}).Read(canvas);
                assert(withoutHealth.Health<0 && (withoutHealth.Interaction.Kind=="Opening" || withoutHealth.Interaction.Kind=="Chest"),"血条暂时不可读也不能把开箱误退回战斗中可按的普通F");
                using(var g=Graphics.FromImage(canvas))g.FillRectangle(Brushes.White,610,974,300,12);
                var settings=new Settings{Heal=false,AutoTeleportReset=false,Transform=false};
                var observed=new Vision(settings).Read(canvas);
                assert(observed.F && (observed.Interaction.Kind=="Opening" || observed.Interaction.Kind=="Chest"),"完整视觉管线保留真实开启提示，未知物体仍先清怪");
                var input=new FakeInput();var controller=new Controller(settings,input,0);
                observed.Enemy=new Enemy{X=.7,Y=.6};controller.Tick(observed,.1);
                assert(controller.InteractionCount==0 && controller.Phase==Phase.Combat && input.LeftHeld,"真实宝箱F与附近怪同时出现时先普攻，不能抢先开箱");
                cue.Kind="Capture";detector.ClassifyPrompt(p,cue);
                assert(cue.Kind=="Capture","宝箱文字判定不覆盖更高优先级的捕捉类型");
                // Keep the real button/banner pixels, remove the world chest.
                using(var g=Graphics.FromImage(canvas))g.FillRectangle(new SolidBrush(Color.FromArgb(70,100,140)),650,300,450,source.Height);
                p=new Pixels(canvas);cue=interaction.Read(p);detector.ClassifyPrompt(p,cue);
                assert(cue.Visible && cue.Kind=="Opening" && detector.Read(p).Count==0,"完整箱体被遮挡时仍凭真实F开启识别Opening，不冒充物体身份");
            }
            if(File.Exists(Path.Combine(models,"interaction-open2-source.png")))using(var source=new Bitmap(Path.Combine(samples,"interaction-chest.png")))using(var canvas=Scene(source,false,600,240)) {
                var p=new Pixels(canvas);var cue=interaction.Read(p);detector.ClassifyPrompt(p,cue);
                assert(cue.Visible && cue.Kind=="Opening","旧实战宝箱的F打开仍识别为Opening");
            }
            using(var source=new Bitmap(Path.Combine(samples,"interaction-lantern.png")))using(var canvas=Scene(source,false,600,240)) {
                var p=new Pixels(canvas);var cue=interaction.Read(p);detector.ClassifyPrompt(p,cue);
                assert(cue.Visible && cue.Kind!="Chest","真实灯笼F传送不因同色横幅误套宝箱开启规则");
            }
            foreach(string name in new[]{"named-objects-058-client.png","named-world-objects.png","interaction-awaken-057.png","field-unlocked.png","navigation-shell-blocked.png","navigation-tree-blocked.png","combat-regression.png","followup-g-negative-ice-059.png","monster-names-side-client.png","menu-regression.png","map-reset-selected.png"}) {
                string path=Path.Combine(samples,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path)) {
                    var p=new Pixels(source);
                    assert(detector.Read(p).Count==0,"独立实战场景/灯鼎/技能/菜单不会被金色候选误当宝箱："+name);
                }
            }
            using(var canvas=new Bitmap(1920,1080)) {
                using(var g=Graphics.FromImage(canvas)) {
                    g.Clear(Color.FromArgb(45,70,110));var random=new Random(817);
                    for(int i=0;i<1300;i++)g.FillEllipse(Brushes.Gold,350+random.Next(1100),220+random.Next(560),random.Next(2,8),random.Next(2,8));
                }
                assert(detector.Read(new Pixels(canvas)).Count==0,"只有金色粒子而没有宝箱完整结构不会触发靠近");
                using(var g=Graphics.FromImage(canvas))g.Clear(Color.Gold);
                assert(detector.Read(new Pixels(canvas)).Count==0,"大面积金色技能覆盖不识别宝箱且快速结束检测");
            }
            BoundedSearchChecks(assert,samples,models);
            Chest0517Checks.Run(assert,samples,models);
        }
        private static void BoundedSearchChecks(Action<bool,string> assert,string samples,string models) {
            string densePath=Path.Combine(samples,"chest-negative-wood-complex-0511.png");if(!File.Exists(densePath))return;
            using(var wood=new Bitmap(densePath)) {
                var detector=new ChestVision(models);var pixels=new Pixels(wood);
                assert(detector.Read(pixels).Count==0,"真实复杂木材/金边负例的完整搜索也不误识别宝箱");
                bool deferred=false,clean=true;double maximum=0;
                for(int frame=0;frame<12;frame++) {
                    clean &= detector.Read(pixels,true).Count==0;deferred |= detector.SearchDeferred;maximum=Math.Max(maximum,detector.SearchMilliseconds);
                }
                assert(deferred && clean,"复杂木材的密集搜索分帧轮转，预算耗尽不伪造宝箱结果");
                // Allow scheduler/JIT noise beyond the 70 ms internal deadline; the old
                // full scan of this frame exceeded a second and interrupted movement.
                assert(maximum<110,"真实复杂木材连续12帧检测受70ms预算约束，最大="+maximum.ToString("F1")+"ms");
                using(var body=new Bitmap(Path.Combine(samples,"chest-roof-crop-0510.png")))using(var composite=new Bitmap(1920,1080))using(var withoutChest=new Bitmap(1920,1080)) {
                    using(var g=Graphics.FromImage(withoutChest))g.DrawImage(wood,0,0,1920,1080);
                    using(var g=Graphics.FromImage(composite)){g.DrawImageUnscaled(withoutChest,0,0);g.DrawImageUnscaled(body,1060,380);}
                    var positive=new Pixels(composite);var noChest=new Pixels(withoutChest);var tracker=new WorldObjectTracker();var bounded=new ChestVision(models);
                    bool stable=false,split=false;int track=0,firstSeen=-1;maximum=0;
                    for(int frame=0;frame<30;frame++) {
                        var found=bounded.Read(positive,true);tracker.Update(found,frame*.2,0,0,0);
                        maximum=Math.Max(maximum,bounded.SearchMilliseconds);split |= bounded.SearchDeferred;
                        var item=found.Find(o=>o.Kind=="Chest" && o.X>.55 && o.X<.76 && o.Y>.35 && o.Y<.61);
                        if(item==null)continue;
                        if(firstSeen<0){firstSeen=frame;track=item.TrackId;}
                        if(item.TrackId==track && item.StableFrames>=2){stable=true;break;}
                    }
                    assert(split && stable && firstSeen>=0,"复杂背景下预算搜索最终找到真实箱体，当前帧优先复核保持同一Track连续至少2帧");
                    assert(maximum<110,"包含真实宝箱的复杂背景仍不突破单帧检测预算，最大="+maximum.ToString("F1")+"ms");
                    assert(bounded.Read(noChest,true).Count==0,"宝箱从下一帧消失即撤销旧坐标，预算续搜不能复用前帧命中结果");
                }
            }
        }
    }
}
