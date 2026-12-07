using System;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal static class GoldPuzzleChecks {
        private static Bitmap Client(Bitmap source) {
            return source.Width==1922?source.Clone(new Rectangle(1,31,1920,1080),source.PixelFormat):new Bitmap(source);
        }
        internal static void Run(Action<bool,string> assert,string samples) {
            string path=Path.Combine(samples,"puzzle-gold-cage-0517.png");
            if(!File.Exists(path))return;
            using(var source=new Bitmap(path))using(var frame=Client(source)) {
                var regions=GoldPuzzleVision.Read(new Pixels(frame));
                assert(regions.Count==1 && regions[0].Contains(460,310),"真实近处金色解谜亭由长吊柱与屋顶共同确认");
                assert(GoldPuzzleVision.Overlaps(new Rectangle(428,240,30,40),regions),"亭内此前误识别的外观候选落入局部排除区");
                assert(!GoldPuzzleVision.Overlaps(new Rectangle(145,189,11,7),regions),"左侧真实小妖名称不在解谜排除区");
                var vision=new Vision(new Settings{Heal=false});
                var observation=vision.Read(frame,0,true);observation=vision.Read(frame,.3,true);
                assert(observation.PuzzleIgnoredCandidates>0 && !observation.Units.Exists(u=>GoldPuzzleVision.Overlaps(u.Box,regions)),"完整视觉管线在运动确认前排除解谜物外观候选");
                assert(observation.NamedEnemies.Exists(n=>n.Kind=="小妖") && observation.Enemy!=null && observation.Enemy.NameConfirmed,"解谜亭旁真实命名怪仍可正常索敌");
                assert(!observation.Loot.HasValue || !regions.Exists(r=>r.Contains((int)(observation.Loot.Value.X*960),(int)(observation.Loot.Value.Y*540))),"解谜金光不作为掉落物吸引前行");
                assert(!observation.Objects.Exists(o=>o.Kind=="Chest" && GoldPuzzleVision.Overlaps(o.LabelBox,regions)),"罩内宝箱不进入主动开启流程");
            }
            using(var source=new Bitmap(Path.Combine(samples,"chest-side-scene-0517.png")))using(var frame=Client(source)) {
                var regions=GoldPuzzleVision.Read(new Pixels(frame));
                assert(regions.Exists(r=>r.Contains(105,160)),"真实远处左侧解谜亭仍可检测");
                assert(!GoldPuzzleVision.Overlaps(new Rectangle(599,277,100,63),regions),"真实侧面方箱不因同屏解谜亭而被全局排除");
                assert(!GoldPuzzleVision.Overlaps(new Rectangle(362,209,80,65),regions),"真实屋顶宝箱不因金色屋顶和粒子被当解谜亭");
            }
            foreach(string name in new[]{"field056-event-navigation.png","hud-0513-0d00-final.png"}) {
                string negative=Path.Combine(samples,name);if(!File.Exists(negative))continue;
                using(var source=new Bitmap(negative))assert(GoldPuzzleVision.Read(new Pixels(source)).Count==0,"岩石/任务文字及历史诊断框不足以认作解谜亭："+name);
            }
            string combat=Path.Combine(samples,"ground-negative-0510-red-combat.png");
            if(File.Exists(combat))using(var source=new Bitmap(combat)) {
                var regions=GoldPuzzleVision.Read(new Pixels(source));
                assert(!GoldPuzzleVision.Overlaps(new Rectangle(330,290,130,115),regions),"近处红橙色技能范围不冒充解谜柱阵");
                assert(!GoldPuzzleVision.Overlaps(new Rectangle(638,367,98,85),regions),"右下技能及诊断框不冒充解谜亭");
            }
            string yellow=Path.Combine(samples,"ground-review-0513-sample-b-event-dodge-q.png");
            if(File.Exists(yellow))using(var source=new Bitmap(yellow)) {
                var regions=GoldPuzzleVision.Read(new Pixels(source));
                assert(!GoldPuzzleVision.Overlaps(new Rectangle(687,162,63,60),regions),"金白色打断大字不能当成解谜亭并屏蔽附近目标");
                assert(!GoldPuzzleVision.Overlaps(new Rectangle(564,252,231,195),regions),"黄色地面范围叠加单根石灯柱不能当成解谜亭");
            }
        }
    }
}
