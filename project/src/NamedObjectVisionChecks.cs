using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class NamedObjectVisionChecks {
        internal static void Run(Action<bool,string> assert,string modelRoot,string sampleRoot) {
            var vision=new NamedObjectVision(modelRoot);string scene=Path.Combine(sampleRoot,"named-world-objects.png");
            if(File.Exists(scene))using(var image=new Bitmap(scene)) {
                var found=vision.Read(new Pixels(image));
                assert(found.Count==2,"真实场景只识别两个指定可交互名称");
                assert(found.Exists(o=>o.Kind=="Lantern" && Math.Abs(o.X-.7698)<.015 && Math.Abs(o.Y-.3176)<.015),"右侧神秘妖啼灯标签位置正确");
                assert(found.Exists(o=>o.Kind=="Cauldron" && Math.Abs(o.X-.2172)<.015 && Math.Abs(o.Y-.3787)<.015),"左侧聚魂玄鼎标签位置正确");
                assert(found.TrueForAll(o=>o.StableFrames==1 && o.TrackId==0),"识别器不伪造连续帧或轨迹编号");
                using(var removed=(Bitmap)image.Clone()) {
                    using(var g=Graphics.FromImage(removed)){g.FillRectangle(Brushes.Black,709,162,61,20);g.FillRectangle(Brushes.Black,187,196,44,17);}
                    assert(vision.Read(new Pixels(removed)).Count==0,"只留其他中文名玩家排行榜任务聊天时不误报目标名称");
                }
                using(var blocked=(Bitmap)image.Clone()) {
                    using(var g=Graphics.FromImage(blocked)){g.FillRectangle(Brushes.Black,711,164,22,15);g.FillRectangle(Brushes.Black,189,198,20,13);}
                    assert(vision.Read(new Pixels(blocked)).Count==0,"名称前半被遮挡时不凭共享后缀推断目标");
                }
            }
            foreach(string suffix in new[]{"","-far"})foreach(string kind in new[]{"lantern","cauldron"}) {
                string path=Path.Combine(modelRoot,"named-object-"+kind+suffix+".png");if(!File.Exists(path))continue;
                using(var label=new Bitmap(path))using(var cutout=TextCutout(label)) {
                    int backgroundIndex=0;
                    foreach(Color background in new[]{Color.FromArgb(55,68,90),Color.FromArgb(158,137,105),Color.FromArgb(205,211,224)})foreach(double scale in new[]{.75,.85,.90,.95,1.0,1.05,1.10,1.20,1.35,1.50,1.75,2.0})using(var canvas=new Bitmap(960,540)) {
                        int x=295+(backgroundIndex%8)*43,y=225+(backgroundIndex%3)*29;
                        using(var g=Graphics.FromImage(canvas)){g.Clear(background);g.DrawImage(cutout,x,y,(int)Math.Round(cutout.Width*scale),(int)Math.Round(cutout.Height*scale));}
                        var found=vision.Read(new Pixels(canvas));
                        assert(found.Exists(o=>o.Kind==(kind=="lantern"?"Lantern":"Cauldron") && Math.Abs(o.X-(x+cutout.Width*scale*.5)/960)<.02),"文字保留描边换背景与连续字号："+kind+suffix+" bg="+backgroundIndex+" scale="+scale);
                        backgroundIndex++;
                    }
                    foreach(Point where in new[]{new Point(100,465),new Point(815,130),new Point(140,125),new Point(480,500)})using(var canvas=new Bitmap(960,540)) {
                        using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(55,68,90));g.DrawImageUnscaled(label,where);}
                        assert(vision.Read(new Pixels(canvas)).Count==0,"聊天/排行榜/任务/技能区域即使出现完整名称也排除："+kind+suffix+" "+where);
                    }
                    using(var canvas=new Bitmap(960,540)) {
                        using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(55,68,90));int middle=label.Width/2;g.DrawImage(label,new Rectangle(350,235,label.Width-middle,label.Height),new Rectangle(middle,0,label.Width-middle,label.Height),GraphicsUnit.Pixel);g.DrawImage(label,new Rectangle(350+label.Width-middle,235,middle,label.Height),new Rectangle(0,0,middle,label.Height),GraphicsUnit.Pixel);}
                        assert(vision.Read(new Pixels(canvas)).Count==0,"相同笔画但文字顺序错误不能识别为名称："+kind+suffix);
                    }
                }
            }
            using(var canvas=new Bitmap(960,540)) {
                using(var g=Graphics.FromImage(canvas))g.Clear(Color.Black);assert(vision.Read(new Pixels(canvas)).Count==0,"加载黑屏无目标名称");
                assert(new NamedObjectVision(Path.Combine(sampleRoot,"does-not-exist")).Read(new Pixels(canvas)).Count==0,"缺模型时不给物体候选");
            }
            // Shared historical pictures are read-only regressions, not deployed templates.
            string historical=sampleRoot;var ancestor=new DirectoryInfo(sampleRoot);
            for(int depth=0;ancestor!=null && depth<5;depth++,ancestor=ancestor.Parent)if(Directory.Exists(Path.Combine(ancestor.FullName,"src"))){historical=Path.Combine(ancestor.FullName,"samples");break;}
            string distantScene=Path.Combine(sampleRoot,"named-objects-058.png");if(!File.Exists(distantScene))distantScene=Path.Combine(historical,"named-objects-058.png");
            if(File.Exists(distantScene))using(var source=new Bitmap(distantScene))using(var client=source.Width==1922?source.Clone(new Rectangle(1,31,1920,1080),source.PixelFormat):(Bitmap)source.Clone()) {
                var pixels=new Pixels(client);var found=vision.Read(pixels);
                assert(found.Count==2,"0.5.8真实远距场景恰好识别灯和鼎两处名称");
                assert(found.Exists(o=>o.Kind=="Lantern" && Math.Abs(o.X-.6141)<.012 && Math.Abs(o.Y-.2102)<.012),"0.5.8远处神秘妖啼灯名称位置正确");
                assert(found.Exists(o=>o.Kind=="Cauldron" && Math.Abs(o.X-.3177)<.012 && Math.Abs(o.Y-.2796)<.012),"0.5.8远处聚魂玄鼎名称位置正确");
                // Keep the object's body, task text, player name and all surrounding scenery.
                // Only the full name strokes, then only their leading characters, are removed.
                using(var removed=new Bitmap(960,540)) {
                    using(var g=Graphics.FromImage(removed)){g.DrawImage(client,0,0,960,540);g.FillRectangle(Brushes.Black,569,108,41,11);g.FillRectangle(Brushes.Black,287,145,36,12);}
                    assert(vision.Read(new Pixels(removed)).Count==0,"0.5.8移除名称但保留灯鼎模型与其他中文时无目标");
                }
                using(var blocked=new Bitmap(960,540)) {
                    using(var g=Graphics.FromImage(blocked)){g.DrawImage(client,0,0,960,540);g.FillRectangle(Brushes.Black,569,108,18,11);g.FillRectangle(Brushes.Black,287,145,17,12);}
                    assert(vision.Read(new Pixels(blocked)).Count==0,"0.5.8小字名称前半遮挡后不凭后缀误报");
                }
                if(client.Width==1920)foreach(string kind in new[]{"Lantern","Cauldron"}) {
                    Rectangle area=kind=="Lantern"?new Rectangle(1138,216,82,22):new Rectangle(574,290,72,24);
                    using(var raw=client.Clone(area,client.PixelFormat))using(var cutout=TextCutout(raw,2)) {
                        int sample=0;
                        // Start from original 1920px camera pixels, not the deployed 960px
                        // template. A single downsample to each new size changes the aliasing.
                        foreach(double scale in new[]{.75,.85,.95,1.05,1.20,1.35,1.50,1.75,2.0})using(var canvas=new Bitmap(960,540)) {
                            int x=310+(sample%5)*47,y=220+(sample%3)*41;int width=(int)Math.Round(area.Width*.5*scale),height=(int)Math.Round(area.Height*.5*scale);
                            using(var g=Graphics.FromImage(canvas)){g.Clear(sample%2==0?Color.FromArgb(55,68,90):Color.FromArgb(158,137,105));g.DrawImage(cutout,x,y,width,height);}
                            var scaled=vision.Read(new Pixels(canvas));
                            assert(scaled.Exists(o=>o.Kind==kind && Math.Abs(o.X-(x+width*.5)/960)<.02),"原1920实景独立重采样名称："+kind+" scale="+scale);
                            sample++;
                        }
                        var tracker=new WorldObjectTracker();var input=new FakeInput();var bot=new Controller(new Settings{Heal=false,AutoTeleportReset=false},input,0);
                        int frame=0,trackId=0;bool stable=true;
                        foreach(double scale in new[]{.75,.85,.95,1.05,1.20,1.35,1.50,1.75,2.0})using(var canvas=new Bitmap(960,540)) {
                            int width=(int)Math.Round(area.Width*.5*scale),height=(int)Math.Round(area.Height*.5*scale),center=670-frame*25;
                            using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(55,68,90));g.DrawImage(cutout,center-width/2,250-height/2,width,height);}
                            var moving=vision.Read(new Pixels(canvas));double now=.1+frame*.2;tracker.Update(moving,now,0,0,0);
                            var item=moving.Find(o=>o.Kind==kind);if(item==null)stable=false;
                            else {if(frame==0)trackId=item.TrackId;stable &= item.TrackId==trackId && item.StableFrames>=frame+1;}
                            bot.Tick(new Observation{Health=1,Objects=moving},now);
                            if(frame==0)assert(bot.SelectedObject==null && bot.ObjectApproachCount==0,"实际小字首次识别不跳过两帧确认："+kind);
                            if(frame==1)assert(bot.Phase==Phase.ApproachInteract && bot.SelectedObject!=null && input.Steering>0 && !input.Held.Contains(Keys.W),"实际名称两帧确认后朝右侧物体转向："+kind);
                            frame++;
                        }
                        assert(stable && trackId>0,"从小到大九个中间字号保持同一物体轨迹："+kind);
                        assert(bot.Phase==Phase.ApproachInteract && bot.SelectedObject!=null && bot.SelectedObject.TrackId==trackId && input.Held.Contains(Keys.W),"名称放大并移到正前方后继续前行靠近："+kind);
                    }
                }
            }
            foreach(string name in new[]{"menu-regression.png","death-ready.png","map-reset-unselected.png","map-reset-selected.png"}) {
                string path=Path.Combine(historical,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path))using(var client=source.Width==1922?source.Clone(new Rectangle(1,31,1920,1080),source.PixelFormat):(Bitmap)source.Clone())
                    assert(vision.Read(new Pixels(client)).Count==0,"真实菜单死亡地图无指定世界物体："+name);
            }
            Lantern0511Checks(vision,assert,modelRoot,sampleRoot);
            Cauldron0515Checks(vision,assert,modelRoot,sampleRoot);
            Lantern0516Checks(vision,assert,modelRoot,sampleRoot);
            LanternApproachChecks.Run(assert);
        }
        private static void Lantern0516Checks(NamedObjectVision vision,Action<bool,string> assert,string modelRoot,string sampleRoot) {
            string path=Path.Combine(sampleRoot,"named-lantern-near-0516.png");
            if(File.Exists(path))using(var original=new Bitmap(path))using(var client=original.Clone(new Rectangle(1,31,1920,1080),original.PixelFormat))using(var reduced=new Bitmap(960,540)) {
                using(var g=Graphics.FromImage(reduced))g.DrawImage(client,0,0,960,540);
                var found=vision.Read(new Pixels(client));
                assert(found.Count==1 && found.Exists(o=>o.Kind=="Lantern" && Math.Abs(o.X-.328)<.015 && Math.Abs(o.Y-.419)<.015),"0.5.16用户灯图已有完整名称证据，正确识别左前方灯而非任务或远怪");
                foreach(int width in new[]{1280,1366,1600,1920,2560})using(var resized=new Bitmap(width,(int)Math.Round(width*1080.0/1920))) {
                    using(var g=Graphics.FromImage(resized))g.DrawImage(client,0,0,resized.Width,resized.Height);
                    assert(vision.Read(new Pixels(resized)).Exists(o=>o.Kind=="Lantern" && Math.Abs(o.X-.328)<.015),"0.5.16新灯图整帧跨窗口重采样："+width);
                }
                foreach(Rectangle cover in new[]{new Rectangle(289,218,52,15),new Rectangle(289,218,26,15),new Rectangle(315,218,26,15)})using(var erased=(Bitmap)reduced.Clone()) {
                    using(var g=Graphics.FromImage(erased))g.FillRectangle(Brushes.Black,cover);
                    assert(!vision.Read(new Pixels(erased)).Exists(o=>o.Kind=="Lantern"),"0.5.16擦除完整/前半/后半灯名后保留紫光和灯身仍不追逐："+cover);
                }
                var tracker=new WorldObjectTracker();var input=new FakeInput();var bot=new Controller(new Settings{Heal=false,AutoTeleportReset=false},input,0);
                for(int frame=0;frame<2;frame++) {
                    var objects=vision.Read(new Pixels(client));tracker.Update(objects,.1+frame*.2,0,0,0);
                    bot.Tick(new Observation{Health=1,Objects=objects},.1+frame*.2);
                }
                assert(bot.Phase==Phase.ApproachInteract && bot.SelectedObject!=null && bot.SelectedObject.Kind=="Lantern" && input.Steering<0 && !input.LeftHeld,"0.5.16实际新灯名两帧确认后朝左侧灯转向，不误普攻");
            }
            path=Path.Combine(sampleRoot,"named-lantern-occluded-0516.png");
            if(File.Exists(path))using(var occluded=new Bitmap(path))assert(!vision.Read(new Pixels(occluded)).Exists(o=>o.Kind=="Lantern"),"0.5.15帧668黑色系统横幅实际遮住灯名，不把可见灯身当文字证据");
            path=Path.Combine(modelRoot,"named-object-lantern-source-0516.png");
            if(File.Exists(path))using(var source=new Bitmap(path))using(var cutout=TextCutout(source,2)) {
                foreach(double scale in new[]{.75,.85,.95,1.05,1.20,1.50,1.85,2.0})foreach(bool light in new[]{false,true})using(var canvas=new Bitmap(960,540)) {
                    int width=(int)Math.Round(source.Width*.5*scale),height=(int)Math.Round(source.Height*.5*scale);
                    using(var g=Graphics.FromImage(canvas)){g.Clear(light?Color.FromArgb(205,211,224):Color.FromArgb(55,68,90));g.DrawImage(cutout,350,240,width,height);}
                    assert(vision.Read(new Pixels(canvas)).Exists(o=>o.Kind=="Lantern" && Math.Abs(o.X-(350+width*.5)/960)<.015),"0.5.16真实灯名字形独立重采样，含38x10半像素边界：scale="+scale+" light="+light);
                }
            }
        }
        private static void Cauldron0515Checks(NamedObjectVision vision,Action<bool,string> assert,string modelRoot,string sampleRoot) {
            string[] names={"named-cauldron-near-0515.png","named-cauldron-medium-0515.png"};
            Rectangle[] labels={new Rectangle(509,303,40,12),new Rectangle(575,191,35,12)};
            for(int i=0;i<names.Length;i++) {
                string path=Path.Combine(sampleRoot,names[i]);if(!File.Exists(path))continue;
                using(var original=new Bitmap(path))using(var client=original.Clone(new Rectangle(1,31,1920,1080),original.PixelFormat))using(var reduced=new Bitmap(960,540)) {
                    using(var g=Graphics.FromImage(reduced))g.DrawImage(client,0,0,960,540);
                    var found=vision.Read(new Pixels(client));Rectangle label=labels[i];
                    assert(found.Count==1 && found.Exists(o=>o.Kind=="Cauldron" && label.Contains((int)(o.X*960),(int)(o.Y*540))),"0.5.15真实近身/建筑旁鼎名均恢复，且不把供奉物或金建筑当鼎："+names[i]);
                    using(var erased=(Bitmap)reduced.Clone()) {
                        using(var g=Graphics.FromImage(erased))g.FillRectangle(Brushes.Black,label);
                        assert(vision.Read(new Pixels(erased)).Count==0,"0.5.15移除鼎名，保留鼎身和金建筑不误报："+names[i]);
                    }
                    foreach(bool removePrefix in new[]{false,true})using(var half=(Bitmap)reduced.Clone()) {
                        using(var g=Graphics.FromImage(half))g.FillRectangle(Brushes.Black,label.Left+(removePrefix?0:label.Width/2),label.Top,(label.Width+1)/2,label.Height);
                        assert(vision.Read(new Pixels(half)).Count==0,"0.5.15半词仅供定位，名称前后半缺失都不能授权追逐："+names[i]+" prefix="+removePrefix);
                    }
                    // The same actual label feeds the tracker and controller; no hand-made
                    // object is substituted for a failed visual detection. Remove only F
                    // to test the approach before the prompt takes interaction priority.
                    var tracker=new WorldObjectTracker();var input=new FakeInput();var controller=new Controller(new Settings{Heal=false,AutoTeleportReset=false},input,0);
                    for(int frame=0;frame<2;frame++) {
                        var actual=vision.Read(new Pixels(client));tracker.Update(actual,.1+frame*.2,0,0,0);
                        controller.Tick(new Observation{Health=1,Objects=actual},.1+frame*.2);
                    }
                    assert(controller.Phase==Phase.ApproachInteract && controller.ObjectApproachCount==1 && controller.SelectedObject!=null && controller.SelectedObject.Kind=="Cauldron" && !input.LeftHeld,"0.5.15实图鼎名连续两帧后实际进入主动靠近："+names[i]);
                    assert(i==0?input.Held.Contains(Keys.W):input.Steering>0,"0.5.15实图近鼎前行、侧鼎先转向："+names[i]);
                }
            }
            foreach(string name in new[]{"named-object-cauldron-near-0515.png","named-object-cauldron-medium-0515.png"}) {
                string path=Path.Combine(modelRoot,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path))using(var cutout=TextCutout(source))foreach(double scale in new[]{.85,1.0,1.2,1.5,1.85})using(var image=new Bitmap(960,540)) {
                    int width=(int)Math.Round(source.Width*scale),height=(int)Math.Round(source.Height*scale);
                    using(var g=Graphics.FromImage(image)){g.Clear(Color.FromArgb(55,68,90));g.DrawImage(cutout,370,260,width,height);}
                    assert(vision.Read(new Pixels(image)).Exists(o=>o.Kind=="Cauldron" && Math.Abs(o.X-(370+width*.5)/960)<.02),"0.5.15鼎名新字号样本覆盖多个距离尺度："+name+" scale="+scale);
                }
            }
        }
        private static void Lantern0511Checks(NamedObjectVision vision,Action<bool,string> assert,string modelRoot,string sampleRoot) {
            string[] scenes={"named-lantern-small-0511.png","named-lantern-left-0511.png","named-lantern-approach-0511.png","named-lantern-right-0511.png","named-lantern-far-0511.png"};
            double[] xs={.503,.255,.503,.742,.780},ys={.307,.335,.307,.328,.204};
            for(int i=0;i<scenes.Length;i++) {
                string path=Path.Combine(sampleRoot,scenes[i]);if(!File.Exists(path))continue;
                using(var image=new Bitmap(path)) {
                    var found=vision.Read(new Pixels(image));int slot=i;
                    assert(found.Exists(o=>o.Kind=="Lantern" && Math.Abs(o.X-xs[slot])<.012 && Math.Abs(o.Y-ys[slot])<.012),"0.5.10 实景灰色小字灯名及左右距离变化恢复："+scenes[i]);
                    using(var removed=(Bitmap)image.Clone()) {
                        using(var g=Graphics.FromImage(removed))g.FillRectangle(Brushes.Black,(int)(xs[i]*960)-31,(int)(ys[i]*540)-10,62,20);
                        assert(!vision.Read(new Pixels(removed)).Exists(o=>o.Kind=="Lantern"),"移除灯名后保留灯身紫光、怪名和场景不能误认："+scenes[i]);
                    }
                    using(var half=(Bitmap)image.Clone()) {
                        using(var g=Graphics.FromImage(half))g.FillRectangle(Brushes.Black,(int)(xs[i]*960)-31,(int)(ys[i]*540)-10,31,20);
                        assert(!vision.Read(new Pixels(half)).Exists(o=>o.Kind=="Lantern"),"只剩部分灯名时不能凭轮廓/后缀冒充完整名称："+scenes[i]);
                    }
                }
            }
            foreach(string name in new[]{"named-object-negative-wall-0511.png","named-object-negative-fight-0511.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var image=new Bitmap(path))assert(vision.Read(new Pixels(image)).Count==0,"当前受困与战斗特效实景不误报灯鼎："+name);
            }
            foreach(string name in new[]{"named-object-lantern-small-0511.png","named-object-lantern-dim-0511.png"}) {
                string path=Path.Combine(modelRoot,name);if(!File.Exists(path))continue;
                using(var label=new Bitmap(path))using(var cutout=TextCutout(label)) {
                    foreach(double scale in new[]{.85,.95,1.05,1.20,1.50,1.85})using(var scene=new Bitmap(960,540)) {
                        int width=(int)Math.Round(label.Width*scale),height=(int)Math.Round(label.Height*scale);
                        using(var g=Graphics.FromImage(scene)){g.Clear(Color.FromArgb(55,68,90));g.DrawImage(cutout,225,185,width,height);}
                        assert(vision.Read(new Pixels(scene)).Exists(o=>o.Kind=="Lantern" && Math.Abs(o.X-(225+width*.5)/960)<.02),"真实8px灯名字号变化仍覆盖左侧可见世界区域："+name+" scale="+scale);
                    }
                    using(var taskText=new Bitmap(960,540)) {
                        using(var g=Graphics.FromImage(taskText)){g.Clear(Color.FromArgb(55,68,90));g.DrawImageUnscaled(label,140,125);}
                        assert(vision.Read(new Pixels(taskText)).Count==0,"新增灯名字形出现在任务文本区仍不作为世界目标："+name);
                    }
                }
            }
        }
        private static Bitmap TextCutout(Bitmap source,int outlineRadius=1) {
            var result=new Bitmap(source.Width,source.Height);var strokes=new bool[source.Width*source.Height];
            for(int y=0;y<source.Height;y++)for(int x=0;x<source.Width;x++){Color c=source.GetPixel(x,y);strokes[y*source.Width+x]=c.R>=90 && c.G>=90 && c.R>=c.B-14 && c.G>=c.B-9 && Math.Max(c.R,Math.Max(c.G,c.B))-Math.Min(c.R,Math.Min(c.G,c.B))<65;}
            for(int y=0;y<source.Height;y++)for(int x=0;x<source.Width;x++) {
                bool nearby=false;for(int yy=Math.Max(0,y-outlineRadius);yy<=Math.Min(source.Height-1,y+outlineRadius);yy++)for(int xx=Math.Max(0,x-outlineRadius);xx<=Math.Min(source.Width-1,x+outlineRadius);xx++)if(strokes[yy*source.Width+xx])nearby=true;
                result.SetPixel(x,y,nearby?source.GetPixel(x,y):Color.Transparent);
            }return result;
        }
    }
}
