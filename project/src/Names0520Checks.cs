using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal static class Names0520Checks {
        private static bool At(List<NamedEnemy> names,string kind,int x,int y) {
            return names.Exists(n=>n.Kind==kind && Math.Abs(n.Box.X-x)<=4 && Math.Abs(n.Box.Y-y)<=3);
        }
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            string first=Path.Combine(sampleRoot,"names-0520-b03.png");if(!File.Exists(first))return;
            var detector=new MonsterNameVision(Path.Combine(Path.GetDirectoryName(sampleRoot),"models"));
            string[] sources={"b03","b04","b05","sides","sides","sides"};
            string[] kinds={"小妖","小妖","小妖","小妖","头目","小妖"};
            Point[] names={new Point(154,144),new Point(186,177),new Point(245,230),new Point(204,211),new Point(839,247),new Point(929,281)};
            Rectangle[] cues={new Rectangle(151,133,44,23),new Rectangle(184,166,48,24),new Rectangle(243,217,54,25),new Rectangle(202,200,49,25),new Rectangle(837,244,50,18),new Rectangle(927,271,33,26)};
            for(int i=0;i<sources.Length;i++)using(var source=new Bitmap(Path.Combine(sampleRoot,"names-0520-"+sources[i]+".png"))) {
                var found=detector.Read(new Pixels(source));
                assert(At(found,kinds[i],names[i].X,names[i].Y),"人工B03/B04/B05/B07/B08六处真实灰字名称恢复："+i);
                assert(found.Count==(sources[i]=="sides"?3:1),"原始上下文只识别已确认怪物，不额外把人物或草地报作名字："+i);
                if(i==0)assert(!found.Exists(n=>n.Box.IntersectsWith(new Rectangle(100,198,33,56)) || n.Box.IntersectsWith(new Rectangle(207,154,33,58))),"B03人物A/C保持排除，绿色B确认可攻击");
                using(var large=new Bitmap(1920,1080)) {
                    using(var g=Graphics.FromImage(large)){g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;g.DrawImage(source,0,0,1920,1080);}
                    assert(At(detector.Read(new Pixels(large)),kinds[i],names[i].X,names[i].Y),"双倍分辨率归一化保留同一真实名称："+i);
                }
                using(var crop=source.Clone(cues[i],source.PixelFormat))foreach(int x in new[]{35,435,870})using(var scene=new Bitmap(960,540)) {
                    using(var g=Graphics.FromImage(scene)){g.Clear(Color.FromArgb(68,69,82));g.DrawImageUnscaled(crop,x,255);}
                    var shifted=detector.Read(new Pixels(scene));
                    assert(shifted.Count==1 && At(shifted,kinds[i],x+names[i].X-cues[i].X,255+names[i].Y-cues[i].Y),"新灰字移至左右和中央仍按字形识别，不绑定原图坐标："+i+"/"+x);
                }
                if(i<3)using(var crop=source.Clone(cues[i],source.PixelFormat))using(var scene=new Bitmap(960,540)) {
                    using(var g=Graphics.FromImage(scene)){g.Clear(Color.FromArgb(68,69,82));g.DrawImage(crop,425,255,(int)Math.Round(crop.Width*1.10),(int)Math.Round(crop.Height*1.10));}
                    var scaled=detector.Read(new Pixels(scene));
                    assert(scaled.Count==1 && scaled[0].Kind==kinds[i] && scaled[0].Box.X>=425 && scaled[0].Box.X<436 && scaled[0].Box.Y>260 && scaled[0].Box.Y<276,"距离变化导致10%缩放和重采样时保留两字判断："+i);
                }
                using(var erased=(Bitmap)source.Clone()) {
                    using(var g=Graphics.FromImage(erased))using(var brush=new SolidBrush(Color.FromArgb(65,67,80)))g.FillRectangle(brush,names[i].X-2,names[i].Y-2,25,16);
                    assert(!At(detector.Read(new Pixels(erased)),kinds[i],names[i].X,names[i].Y),"擦除名字后不凭已标注怪物外形/旧框确认："+i);
                }
            }
            using(var image=new Bitmap(first)) {
                using(var erased=(Bitmap)image.Clone()) {
                    using(var g=Graphics.FromImage(erased))using(var brush=new SolidBrush(Color.FromArgb(65,67,80)))g.FillRectangle(brush,153,134,42,10);
                    assert(detector.Read(new Pixels(erased)).Count==0,"任务行重叠区缺少独立完整境界时，不能使用名称例外");
                }
                using(var realm=image.Clone(new Rectangle(157,135,36,8),image.PixelFormat))using(var player=image.Clone(new Rectangle(207,157,34,26),image.PixelFormat))using(var scene=new Bitmap(960,540)) {
                    using(var g=Graphics.FromImage(scene)){g.Clear(Color.FromArgb(65,67,80));g.DrawImageUnscaled(realm,157,135);g.DrawImageUnscaled(player,153,145);}
                    assert(detector.Read(new Pixels(scene)).Count==0,"任务行例外仍需小妖/头目双字，真实玩家名字配灰白境界不冒充敌人");
                }
            }
            using(var image=new Bitmap(Path.Combine(sampleRoot,"names-0520-b03-next.png")))
                assert(detector.Read(new Pixels(image)).Count==1 && At(detector.Read(new Pixels(image)),"小妖",154,144),"B03未用来裁模板的后续帧同一绿色怪物也恢复，人物仍不增报");
            using(var image=new Bitmap(Path.Combine(sampleRoot,"names-0520-negative-wall.png")))
                assert(detector.Read(new Pixels(image)).Count==0,"B01已确认岩壁、背景和旧候选框不报怪名");
            assert(WorldNameRegion.Allows(929,281,20,12,960,540),"屏缘完整小妖不因96%边界被裁掉");
            assert(!WorldNameRegion.Allows(929,356,20,12,960,540),"扩展屏缘仍排除右下快捷键文字");
            assert(!WorldNameRegion.Allows(154,144,16,9,960,540) && WorldNameRegion.AllowsRealmPair(154,144,16,9,960,540),"HUD重叠仅开放双证据路径，普通名称路径保持屏蔽");
        }
    }
}
