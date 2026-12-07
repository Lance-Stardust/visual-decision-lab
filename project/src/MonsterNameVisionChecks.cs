using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Collections.Generic;

namespace QijieFarm {
    internal static class MonsterNameVisionChecks {
        private static bool Has(List<NamedEnemy> values,string kind,int x,int y) {return values.Exists(e=>e.Kind==kind && Math.Abs(e.Box.X-x)<6 && Math.Abs(e.Box.Y-y)<4);}
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            string modelRoot=Path.Combine(Path.GetDirectoryName(sampleRoot),"models");
            var detector=new MonsterNameVision(modelRoot);
            string sample=Path.Combine(sampleRoot,"monster-names-960.png");
            if(!File.Exists(sample))throw new FileNotFoundException("Monster name calibration sample missing",sample);
            using(var image=new Bitmap(sample)) {
                var p=new Pixels(image);var values=detector.Read(p);
                assert(Has(values,"小妖",381,122),"左侧小妖头顶名称可确认");
                assert(Has(values,"小妖",523,170),"中央上方小妖名称可确认");
                assert(Has(values,"小妖",665,199),"右侧小妖名称可确认");
                assert(Has(values,"头目",538,186),"中央头目名称可确认");
                assert(values.Count==4,"多个名称一次返回且近似模板不会产生重复目标");
                assert(values.TrueForAll(e=>e.StableFrames==1 && e.X>(e.Box.X+e.Box.Width*.5)/p.Width && e.Confidence>=.88),"名称目标独立于运动确认并向完整名称中心校正");
                using(var masked=(Bitmap)image.Clone()) {
                    using(var g=Graphics.FromImage(masked))using(var brush=new SolidBrush(Color.FromArgb(124,143,156))) {
                        foreach(var box in new[]{new Rectangle(374,133,68,10),new Rectangle(517,181,72,6),new Rectangle(534,196,69,10),new Rectangle(658,209,70,10)})g.FillRectangle(brush,box);
                    }
                    var withoutBars=detector.Read(new Pixels(masked));
                    assert(Has(withoutBars,"小妖",381,122) && Has(withoutBars,"小妖",523,170) && Has(withoutBars,"小妖",665,199) && Has(withoutBars,"头目",538,186),"涂掉敌方血条后名称仍可独立识别");
                }
                var watch=Stopwatch.StartNew();for(int i=0;i<3;i++)detector.Read(p);watch.Stop();
                assert(watch.Elapsed.TotalMilliseconds/3<250,"名称识别平均耗时小于250毫秒，避免长期阻塞视觉循环");
            }
            string prefix=Path.Combine(modelRoot,"enemy-name-xiaoyao-1.png");
            using(var cue=new Bitmap(prefix))using(var canvas=new Bitmap(960,540)) {
                using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(105,124,145));foreach(var point in new[]{new Point(100,120),new Point(820,100),new Point(80,490),new Point(490,500)})g.DrawImageUnscaled(cue,point);}
                assert(detector.Read(new Pixels(canvas)).Count==0,"任务高手榜聊天和技能栏内同样字样不视为世界怪物");
                using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(105,124,145));g.DrawImageUnscaled(cue,420,200);g.FillRectangle(Brushes.Gray,429,200,9,10);}
                assert(detector.Read(new Pixels(canvas)).Count==0,"只有小字或半个名称不能确认小妖");
                using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(105,124,145));g.DrawImageUnscaled(cue,420,200);g.FillRectangle(Brushes.Gray,420,200,9,10);}
                assert(detector.Read(new Pixels(canvas)).Count==0,"只有妖字或半个名称不能确认小妖");
                using(var g=Graphics.FromImage(canvas))using(var font=new Font("Microsoft YaHei",10,FontStyle.Regular,GraphicsUnit.Pixel)) {
                    g.Clear(Color.FromArgb(105,124,145));g.DrawString("小妹 小队 目标 头发 玩家名字",font,Brushes.Black,390,202);g.DrawString("小妹 小队 目标 头发 玩家名字",font,Brushes.White,389,201);
                }
                assert(detector.Read(new Pixels(canvas)).Count==0,"相似汉字和普通玩家名字不当成指定敌人前缀");
                using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(105,124,145));g.DrawImageUnscaled(cue,430,250);}
                assert(Has(detector.Read(new Pixels(canvas)),"小妖",430,250),"真实名称在场景中的不同位置仍可找到");
                using(var gold=(Bitmap)cue.Clone()) {
                    for(int y=0;y<gold.Height;y++)for(int x=0;x<gold.Width;x++) {
                        var c=gold.GetPixel(x,y);if(c.R<100 || c.G<95 || Math.Abs(c.R-c.B)>70)continue;
                        int light=(c.R+c.G+c.B)/3;gold.SetPixel(x,y,Color.FromArgb(Math.Min(255,(int)(light*1.18)),(int)(light*.96),(int)(light*.60)));
                    }
                    using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(105,124,145));g.DrawImageUnscaled(gold,430,250);}
                    assert(Has(detector.Read(new Pixels(canvas)),"小妖",430,250),"同一名称由灰白变为金色时仍按字形确认");
                }
            }
            // Historical images may legitimately contain these monster prefixes. Only
            // UI-only scenes are unconditional negatives; field scenes require inspection.
            foreach(string name in new[]{"menu-regression.png","map-reset-unselected.png","map-reset-selected.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var image=new Bitmap(path))using(var client=image.Width==1922?image.Clone(new Rectangle(1,31,1920,1080),image.PixelFormat):(Bitmap)image.Clone())
                    assert(detector.Read(new Pixels(client)).Count==0,"界面负例没有怪物名称目标："+name);
            }
            using(var blank=new Bitmap(960,540))assert(new MonsterNameVision(Path.Combine(sampleRoot,"missing-models")).Read(new Pixels(blank)).Count==0,"缺失名称模板时不产生猜测目标");
            SideChecks(assert,detector,modelRoot,sampleRoot);
            RealmChecks(assert,detector,sampleRoot);
            FieldChecks(assert,detector,sampleRoot);
            GoldRealmFieldChecks(assert,detector,sampleRoot);
            ReviewedNamesChecks.Run(assert,sampleRoot);
            Names0519Checks.Run(assert,sampleRoot);
        }
        private static void GoldRealmFieldChecks(Action<bool,string> assert,MonsterNameVision detector,string sampleRoot) {
            string first=Path.Combine(sampleRoot,"names-0512-event-search-leg.png");if(!File.Exists(first))return;
            string[] names={"names-0512-event-search-leg.png","names-0512-event-reacquire.png","names-0512-event-navigation-stuck-after-3s.png","names-0512-event-named-enemy.png"};
            string[] kinds={"小妖","小妖","头目","头目"};
            Point[] expected={new Point(462,166),new Point(425,220),new Point(337,184),new Point(489,229)};
            for(int n=0;n<names.Length;n++)using(var image=new Bitmap(Path.Combine(sampleRoot,names[n]))) {
                var found=detector.Read(new Pixels(image));
                assert(found.Count==1 && Has(found,kinds[n],expected[n].X,expected[n].Y),"0.5.12真实金橙境界近怪按位置恢复且特效不产生额外敌人："+names[n]);
                if(n<3)assert(found.Count==1 && found[0].Evidence.Contains("金橙色境界"),"小字容错证据准确记录金橙境界，不再限定红字："+names[n]);
                // Full pipeline uses the packaged default models, just like a real
                // run. It must deliver a named enemy and then request actual fake
                // input; a detector count alone would miss selection/gate regressions.
                var settings=new Settings{Heal=false,AutoTeleportReset=false,Transform=true,Interact=true};
                var observation=new Vision(settings).Read(image,.1,true);
                assert(observation.NamedEnemies.Count==1 && observation.Enemy!=null && observation.Enemy.NameConfirmed,"完整Vision将金橙境界名称交给直接敌人优先级："+names[n]);
                var input=new FakeInput();var bot=new Controller(settings,input,0);bot.Tick(observation,.1);
                assert(bot.Phase==Phase.Combat && input.LeftHeld && bot.AttackRequested && bot.SkillAttemptCount>0,"真实漏检图直接请求普攻与技能，不停在运动观察或继续漫游："+names[n]);
                assert(observation.Hud.BattleVisible || !bot.TransformCombatConfirmed && bot.TransformAttempts==0,"真实图中的名称不能代替首次入战许可："+names[n]);
            }
            foreach(string name in new[]{"names-0512-event-navigation-reroute-after-3s.png","names-0512-event-transform-after-1s.png","names-0512-final.png"})using(var image=new Bitmap(Path.Combine(sampleRoot,name)))
                assert(detector.Read(new Pixels(image)).Count==0,"0.5.12真实石墙玩家与技能画面没有可读前缀时不猜怪："+name);
            using(var image=new Bitmap(first)) {
                using(var masked=(Bitmap)image.Clone()) {
                    using(var g=Graphics.FromImage(masked))g.FillRectangle(Brushes.Gray,463,153,43,11);
                    assert(detector.Read(new Pixels(masked)).Count==0,"金橙境界弱小字仍需要独立境界证据");
                }
                using(var masked=(Bitmap)image.Clone()) {
                    using(var g=Graphics.FromImage(masked))g.FillRectangle(Brushes.Gray,459,164,22,13);
                    assert(detector.Read(new Pixels(masked)).Count==0,"只有金橙境界而删去小妖两个字时不能确认敌人");
                }
                using(var cue=image.Clone(new Rectangle(459,153,45,24),image.PixelFormat))foreach(int x in new[]{40,820})using(var canvas=new Bitmap(960,540)) {
                    using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(74,92,117));g.DrawImageUnscaled(cue,x,250);}
                    assert(Has(detector.Read(new Pixels(canvas)),"小妖",x+3,263),"真实金橙小字号移至侧面仍识别，不需要先正对或等待运动："+x);
                }
            }
            using(var image=new Bitmap(Path.Combine(sampleRoot,"names-0512-event-named-enemy.png"))) {
                using(var g=Graphics.FromImage(image))g.FillRectangle(Brushes.Gray,486,228,31,18);
                assert(detector.Read(new Pixels(image)).Count==0,"删去真实头目后右下红色剑气和原紫框不能冒充小妖境界名称");
            }
        }
        private static void FieldChecks(Action<bool,string> assert,MonsterNameVision detector,string sampleRoot) {
            string first=Path.Combine(sampleRoot,"field056-event-search-leg-214.png");if(!File.Exists(first))return;
            string[] names={"field056-event-search-leg-214.png","field056-latest-041342.png","field056-event-named-enemy-231.png","field056-event-transform-225.png"};
            // The rightmost tiny head-boss label in 214 remains a known miss;
            // this fixture verifies the two recovered small-monster labels only.
            Point[][] expected={new[]{new Point(135,208),new Point(262,202)},new[]{new Point(215,180)},new[]{new Point(473,198),new Point(856,278)},new[]{new Point(173,184)}};
            for(int i=0;i<names.Length;i++)using(var image=new Bitmap(Path.Combine(sampleRoot,names[i]))) {
                var result=detector.Read(new Pixels(image));bool all=result.Count==expected[i].Length;
                foreach(var point in expected[i])all &= Has(result,"小妖",point.X,point.Y);
                assert(all,"未训练实战小字号名称按位置确认且没有重复目标："+names[i]);
                assert(result.TrueForAll(e=>e.StableFrames==1),"清晰文字不需要等待怪物移动："+names[i]);
            }
            foreach(string name in new[]{"field056-event-named-enemy.png","field056-event-search-leg.png","field056-event-navigation.png","field056-latest.png","field056-event-navigation-161.png"})using(var image=new Bitmap(Path.Combine(sampleRoot,name)))
                assert(detector.Read(new Pixels(image)).Count==0,"独立石像岩壁草地与地图区域标题不冒充小妖："+name);
            using(var original=new Bitmap(first)) {
                using(var masked=(Bitmap)original.Clone()) {
                    using(var g=Graphics.FromImage(masked)){g.FillRectangle(Brushes.Gray,139,199,39,10);g.FillRectangle(Brushes.Gray,263,192,38,10);g.FillRectangle(Brushes.Gray,645,189,39,10);}
                    assert(detector.Read(new Pixels(masked)).Count==0,"小字号宽容字形必须保留独立境界证据");
                }
                using(var masked=(Bitmap)original.Clone()) {
                    using(var g=Graphics.FromImage(masked)){g.FillRectangle(Brushes.Gray,132,208,23,12);g.FillRectangle(Brushes.Gray,258,201,23,12);g.FillRectangle(Brushes.Gray,643,199,24,12);}
                    assert(detector.Read(new Pixels(masked)).Count==0,"只有红色境界而没有两个名字字形不确认敌人");
                }
                using(var canvas=new Bitmap(960,540))using(var realm=original.Clone(new Rectangle(141,200,35,8),original.PixelFormat))using(var player=original.Clone(new Rectangle(446,293,63,27),original.PixelFormat)) {
                    using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(74,92,117));g.DrawImageUnscaled(realm,425,183);g.DrawImageUnscaled(player,420,195);}
                    var playerResult=detector.Read(new Pixels(canvas));
                    assert(playerResult.Count==0,"玩家名字即使配上红色境界也不满足指定两个汉字："+String.Join(";",playerResult.ConvertAll(e=>e.Kind+" "+e.Box+" "+e.Confidence.ToString(".000"))));
                }
            }
        }
        private static void RealmChecks(Action<bool,string> assert,MonsterNameVision detector,string sampleRoot) {
            string[] names={"live055-event-transform.png","live055-event-transform-after-1s.png"};
            Point[] labels={new Point(531,229),new Point(585,281)};
            for(int n=0;n<names.Length;n++) {
                string path=Path.Combine(sampleRoot,names[n]);if(!File.Exists(path))continue;
                Point label=labels[n];
                using(var image=new Bitmap(path)) {
                    var result=detector.Read(new Pixels(image));
                    assert(result.Count==1 && Has(result,"小妖",label.X,label.Y) && result[0].Evidence.Contains("红色境界"),"非训练实战小妖通过字形与上方红色境界共同确认："+names[n]);
                    using(var masked=(Bitmap)image.Clone()) {
                        using(var g=Graphics.FromImage(masked))g.FillRectangle(Brushes.Gray,label.X-8,label.Y-20,70,17);
                        assert(detector.Read(new Pixels(masked)).Count==0,"较弱字形失去独立境界证据后不能确认："+names[n]);
                    }
                    using(var cue=image.Clone(new Rectangle(label.X-4,label.Y-4,25,16),image.PixelFormat))using(var canvas=new Bitmap(960,540)) {
                        using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(100,115,130));g.DrawImageUnscaled(cue,420,254);g.FillRectangle(Brushes.Red,420,275,55,4);}
                        assert(detector.Read(new Pixels(canvas)).Count==0,"下方红血条不冒充上方境界文字："+names[n]);
                        using(var g=Graphics.FromImage(canvas))g.FillRectangle(Brushes.Red,420,240,55,7);
                        assert(detector.Read(new Pixels(canvas)).Count==0,"上方连续红色方块不冒充境界文字："+names[n]);
                    }
                }
            }
        }
        private static void SideChecks(Action<bool,string> assert,MonsterNameVision detector,string modelRoot,string sampleRoot) {
            string path=Path.Combine(sampleRoot,"monster-names-side-960.png");if(!File.Exists(path))return;
            using(var image=new Bitmap(path)) {
                var found=detector.Read(new Pixels(image));
                assert(found.Count==3 && Has(found,"小妖",95,208) && Has(found,"小妖",178,189) && Has(found,"头目",78,188),"真实侧面画面同时确认两个小妖和一个头目");
                using(var masked=(Bitmap)image.Clone()) {
                    using(var g=Graphics.FromImage(masked)){g.FillRectangle(Brushes.Gray,78,188,18,12);g.FillRectangle(Brushes.Gray,95,208,18,11);g.FillRectangle(Brushes.Gray,178,189,18,11);}
                    assert(detector.Read(new Pixels(masked)).Count==0,"删去三个前缀后玩家名草丛与阁楼不产生敌人名称");
                }
            }
            foreach(string name in new[]{"xiaoyao-side-1","xiaoyao-side-2","toumu-side-1"})using(var source=new Bitmap(Path.Combine(modelRoot,"enemy-name-"+name+".png")))using(var cutout=NameCutout(source)) {
                foreach(double scale in name.StartsWith("toumu")?new[]{.9,1.0,1.1}:new[]{.8,1.0,1.1})using(var canvas=new Bitmap(960,540)) {
                    int x=scale<1?40:scale==1?460:820,y=270;
                    using(var g=Graphics.FromImage(canvas))using(var gradient=new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0,0,960,540),Color.FromArgb(70,89,110),Color.FromArgb(170,178,182),35)) {
                        g.FillRectangle(gradient,0,0,960,540);g.DrawImage(cutout,x,y,(int)Math.Round(cutout.Width*scale),(int)Math.Round(cutout.Height*scale));
                    }
                    string kind=name.StartsWith("toumu")?"头目":"小妖";
                    assert(Has(detector.Read(new Pixels(canvas)),kind,x,y),"侧面字形更换渐变背景、位置与尺寸仍可识别："+name+" "+scale);
                }
            }
            string empty=Path.Combine(sampleRoot,"live055-latest.png");if(File.Exists(empty))using(var image=new Bitmap(empty))
                assert(detector.Read(new Pixels(image)).Count==0,"独立实战无敌人画面中的玩家名石块和草地不误报");
        }
        private static Bitmap NameCutout(Bitmap source) {
            var result=new Bitmap(source.Width,source.Height);var strokes=new bool[source.Width*source.Height];
            for(int y=0;y<source.Height;y++)for(int x=0;x<source.Width;x++) {
                Color c=source.GetPixel(x,y);strokes[y*source.Width+x]=c.R>=85 && c.G>=75 && c.R>=c.B-14 && c.G>=c.B-12 && Math.Max(c.R,Math.Max(c.G,c.B))-Math.Min(c.R,Math.Min(c.G,c.B))<85;
            }
            for(int y=0;y<source.Height;y++)for(int x=0;x<source.Width;x++) {
                bool nearby=false;for(int dy=Math.Max(0,y-1);dy<=Math.Min(source.Height-1,y+1);dy++)for(int dx=Math.Max(0,x-1);dx<=Math.Min(source.Width-1,x+1);dx++)if(strokes[dy*source.Width+dx])nearby=true;
                result.SetPixel(x,y,nearby?source.GetPixel(x,y):Color.Transparent);
            }
            return result;
        }
#if MONSTER_NAME_CHECKS
        private static int Main(string[] args) {
            try {
                int count=0;string root=args[0];
                using(var image=new Bitmap(Path.Combine(root,"monster-names-960.png"))) {
                    var detector=new MonsterNameVision(Path.Combine(Path.GetDirectoryName(root),"models"));var p=new Pixels(image);
                    var watch=Stopwatch.StartNew();var values=detector.Read(p);watch.Stop();
                    foreach(var value in values)Console.WriteLine(value.Kind+" "+value.Box+" score="+value.Confidence.ToString("0.000"));Console.WriteLine("Read milliseconds="+watch.Elapsed.TotalMilliseconds.ToString("0.0"));
                    watch.Restart();for(int i=0;i<10;i++)detector.Read(p);watch.Stop();Console.WriteLine("Warm mean milliseconds="+(watch.Elapsed.TotalMilliseconds/10).ToString("0.0"));
                }
                Run((value,label)=>{if(!value)throw new Exception(label);count++;},root);Console.WriteLine(count+" monster name checks passed.");return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
#endif
    }
}
