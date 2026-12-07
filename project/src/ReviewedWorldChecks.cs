using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal static class ReviewedWorldChecks {
        private static Bitmap Client(Bitmap source) {
            if(source.Width==1922 && source.Height==1112)return source.Clone(new Rectangle(1,31,1920,1080),source.PixelFormat);
            return (Bitmap)source.Clone();
        }
        private static bool CenterIn(Rectangle item,Rectangle region){return region.Contains(item.Left+item.Width/2,item.Top+item.Height/2);}
        internal static void Run(Action<bool,string> assert,string samples,string models) {
            var review=new ReviewedWorldVision(models);
            foreach(string name in new[]{"reviewed-search-0518","reviewed-tab-0518"})using(var image=new Bitmap(Path.Combine(samples,name+".png")))using(var client=Client(image)) {
                var read=review.Read(new Pixels(client));
                assert(read.Collectibles.Count>=1,"人工确认采集物保持低优先级独立类别："+name);
                foreach(var item in read.Collectibles)assert(item.Kind=="Collectible" && item.Confidence>=.835,"完整采集物外观匹配才输出，青蓝颜色本身不是确认："+name);
                assert(!read.Collectibles.Exists(item=>item.Y>=.54 && item.LabelBox.Height>=26),"原图中远处采集物均未满足近处接近门槛："+name);
                if(name.Contains("tab"))assert(read.Collectibles.Exists(item=>item.Name=="伞状采集物") && read.Collectibles.Exists(item=>item.Name=="青绿采集物"),"两种已标注可采集物彼此独立识别");
                var observation=new Vision(new Settings{Heal=false,AutoTeleportReset=false}).Read(client);
                assert(observation.Objects.Exists(item=>item.Kind=="Collectible"),"完整视觉管线保留采集物，供控制器低优先级挑选："+name);
                assert(!observation.Units.Exists(unit=>read.Collectibles.Exists(item=>CenterIn(unit.Box,item.LabelBox))),"采集物内部不作为外观主动攻击候选："+name);
            }
            using(var source=new Bitmap(Path.Combine(samples,"reviewed-gold-0518.png")))using(var client=Client(source)) {
                var read=review.Read(new Pixels(client));
                assert(read.TransparentRegions.Exists(box=>box.Contains(650,360)),"A01按透明蓝色微网格渲染识别，不依赖一种召唤物轮廓");
                var observation=new Vision(new Settings{Heal=false,AutoTeleportReset=false}).Read(client);
                assert(observation.NamedEnemies.Exists(enemy=>enemy.X<.30),"忽略透明大模型仍保留同屏左侧真实小妖名称");
                assert(!observation.Units.Exists(unit=>read.TransparentRegions.Exists(box=>CenterIn(unit.Box,box))),"完整视觉管线不将透明模型内部作为外观攻击目标");
                assert(!observation.Interaction.Visible,"透明外形本身不会生成F互动或捕捉提示");
                client.RotateFlip(RotateFlipType.RotateNoneFlipX);
                assert(review.Read(new Pixels(client)).TransparentRegions.Exists(box=>box.Contains(310,360)),"左右朝向改变仍依据材质微网格而非固定位置排除");
            }
            foreach(string name in new[]{"combat-regression","followup-g-negative-ice-059","ground-negative-0510-transform-1s","named-object-negative-fight-0511","monster-names-side-client","named-cauldron-medium-0515"})using(var source=new Bitmap(Path.Combine(samples,name+".png")))using(var client=Client(source)) {
                var read=review.Read(new Pixels(client));
                assert(read.TransparentRegions.Count==0,"蓝色雪地、冰技能、真实小妖画面不会被透明模型规则整片排除："+name);
                assert(read.Collectibles.Count==0,"真实战斗技能与名字不因青蓝色被误认采集物："+name);
            }
            using(var image=new Bitmap(Path.Combine(samples,"reviewed-capture-0518.png"))) {
                var detector=new UnitDetector();var candidates=detector.Find(new Pixels(image));
                assert(detector.ReviewedBackgroundRejects>=1,"UnitDetector实际候选阶段拒绝人工确认石头局部纹理");
                assert(!candidates.Exists(item=>CenterIn(item.Box,new Rectangle(539,182,58,45))),"A04两块小石头不再进入最终外观候选");
                assert(!candidates.Exists(item=>CenterIn(item.Box,new Rectangle(574,302,47,52))),"A09石头背景不作为最终攻击外观候选");
            }
            using(var image=new Bitmap(Path.Combine(samples,"reviewed-reacquire-0518.png"))) {
                assert(!new UnitDetector().Find(new Pixels(image)).Exists(item=>CenterIn(item.Box,new Rectangle(477,99,40,51))),"A05远处木石背景不作为最终外观候选");
            }
            using(var image=new Bitmap(Path.Combine(samples,"reviewed-tab-0518.png"))) {
                assert(!new UnitDetector().Find(new Pixels(image)).Exists(item=>CenterIn(item.Box,new Rectangle(682,99,147,252))),"A06场景托灯雕像不是最终攻击候选");
            }
            // Translate and scale real reference pixels without copying the old debug boxes.
            foreach(string name in new[]{"collectible-teal-0518.png","collectible-umbrella-0518.png"})using(var objectImage=new Bitmap(Path.Combine(models,name)))foreach(double scale in new[]{1.0,1.5,2.2,2.7})using(var canvas=new Bitmap(960,540)) {
                using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(62,66,77));g.DrawImage(objectImage,600,305,(int)Math.Round(objectImage.Width*scale),(int)Math.Round(objectImage.Height*scale));}
                var read=review.Read(new Pixels(canvas));
                assert(read.Collectibles.Exists(item=>item.X>.60 && item.X<.73 && item.Y>.54),"近处不同距离采集物可检测，位置随真实物体变化："+name+" "+scale);
            }
            using(var canvas=new Bitmap(960,540)) {
                using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(50,55,65));g.FillEllipse(Brushes.Cyan,590,280,42,35);g.FillEllipse(Brushes.LightBlue,380,290,36,28);g.FillEllipse(Brushes.RoyalBlue,160,180,200,180);}
                var read=review.Read(new Pixels(canvas));assert(read.Collectibles.Count==0 && read.TransparentRegions.Count==0,"单纯青蓝色圆块没有完整采集物外观或透明微网格，不能决定类别");
            }
            using(var source=new Bitmap(Path.Combine(samples,"monster-names-side-client.png")))using(var client=Client(source)) {
                var p=new Pixels(client);review.Read(p);var stopwatch=Stopwatch.StartNew();for(int i=0;i<4;i++)review.Read(p);stopwatch.Stop();
                assert(stopwatch.Elapsed.TotalMilliseconds/4<150,"带大量蓝草颜色提案的离线平均视觉预算小于150毫秒");
            }
        }
    }
}
