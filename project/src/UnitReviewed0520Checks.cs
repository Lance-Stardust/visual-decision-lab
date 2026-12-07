using System;
using System.Drawing;
using System.IO;
using System.Diagnostics;

namespace QijieFarm {
    internal static class UnitReviewed0520Checks {
        private static bool Reviewed(UnitCandidate u){return u.Evidence!=null && u.Evidence.StartsWith("人工标注异形候选");}
        internal static void Run(Action<bool,string> assert,string samples,string models) {
            string path=Path.Combine(samples,"unit-reviewed-0520-B06.png");
            assert(File.Exists(path) && File.Exists(Path.Combine(models,"monster-scorpion-reviewed-0520.png")),"B06标注怪物与候选样本随新版保存");
            var detector=new UnitDetector();
            using(var image=new Bitmap(path)) {
                var pixels=new Pixels(image);var found=detector.Find(pixels);var scorpion=found.Find(u=>Reviewed(u) && u.Box.Contains(128,234));
                assert(scorpion!=null && scorpion.X<.14 && scorpion.Similarity>=.84,"B06左侧蝎子原本被搜索边界截断，现在保留完整长尾外观候选");
                assert(scorpion!=null && !scorpion.MotionConfirmed && scorpion.MotionTrackId==0,"人工外观仅提出候选，不直接确认敌人、自主运动或首次化形许可");
                var tracker=new UnitMotionTracker();bool wronglyConfirmed=false;
                for(int i=0;i<18;i++) {var repeated=detector.Find(pixels);tracker.Update(pixels,repeated,i*.2,true);wronglyConfirmed|=repeated.Exists(u=>Reviewed(u)&&u.MotionConfirmed);}
                assert(!wronglyConfirmed,"静止B06连续回放也不凭样本高分跳过独立运动确认");
                using(var shifted=new Bitmap(960,540)) {
                    using(var g=Graphics.FromImage(shifted)){g.Clear(Color.Gray);g.DrawImageUnscaled(image,18,4);}
                    assert(detector.Find(new Pixels(shifted)).Exists(u=>Reviewed(u) && u.Box.Contains(146,238)),"B06真实像素水平移位后仍按主体重框匹配，不能依赖原位置");
                }
                using(var flippedPatch=new Bitmap(Path.Combine(models,"monster-scorpion-reviewed-0520.png")))using(var canvas=new Bitmap(960,540)) {
                    flippedPatch.RotateFlip(RotateFlipType.RotateNoneFlipX);
                    using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(155,155,155));g.DrawImageUnscaled(flippedPatch,84,220);}
                    assert(detector.Find(new Pixels(canvas)).Exists(u=>Reviewed(u) && u.Box.Contains(124,246)),"同一真实蝎子左右朝向镜像后仍可提名候选");
                }
                var clock=Stopwatch.StartNew();for(int i=0;i<8;i++)detector.Find(pixels);clock.Stop();
                assert(clock.Elapsed.TotalMilliseconds/8<100,"候选组件局部重框离线平均耗时小于100毫秒，避免全画面逐像素模板扫描");
            }
            foreach(string name in new[]{"reviewed-capture-0518.png","reviewed-tab-0518.png","reviewed-reacquire-0518.png","reviewed-gold-0518.png",
                "nav-0520-wall-B01.png","nav-0520-right-rock-B09.png","ground-negative-white-0511.png","combat-regression.png","field-unlocked.png","layout.png"}) {
                string negative=Path.Combine(samples,name);if(!File.Exists(negative))continue;
                using(var source=new Bitmap(negative))using(var client=source.Width>1500?source.Clone(new Rectangle(0,31,source.Width,source.Height-31),source.PixelFormat):new Bitmap(source)) {
                    assert(!detector.Find(new Pixels(client)).Exists(Reviewed),"石头/木头/雕像/采集物/透明召唤物与技能白光不匹配新增蝎子候选："+name);
                }
            }
            using(var blank=new Bitmap(960,540)) {
                using(var g=Graphics.FromImage(blank)){g.Clear(Color.Gray);g.FillEllipse(Brushes.Black,74,200,65,40);g.FillRectangle(Brushes.DarkRed,114,175,4,32);}
                assert(!detector.Find(new Pixels(blank)).Exists(Reviewed),"黑色主体加红色突出物并非完整蝎子结构，不能凭异形或色块直接提名");
            }
        }
    }
#if UNIT_REVIEWED_0520_CHECKS
    internal static class UnitReviewed0520Runner {
        private static int Main() {
            try {int count=0;Action<bool,string> check=(ok,label)=>{if(!ok)throw new Exception(label);count++;};
                string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));
                UnitReviewed0520Checks.Run(check,Path.Combine(root,"samples"),Path.Combine(root,"models"));
                ReviewedWorldChecks.Run(check,Path.Combine(root,"samples"),Path.Combine(root,"models"));
                MotionChecks.Run(check,Path.Combine(root,"samples"));
                Console.WriteLine(count+" reviewed unit checks passed.");return 0;
            }catch(Exception error){Console.Error.WriteLine(error);return 1;}
        }
    }
#endif
}
