using System;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal static class WorldNameRegionChecks {
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            var labels=new[]{new Rectangle(78,190,15,9),new Rectangle(96,207,15,9),new Rectangle(179,190,16,9)};
            foreach(Rectangle box in labels) {
                assert(WorldNameRegion.Allows(box.X,box.Y,box.Width,box.Height,960,540),"左侧真实浮空怪名在任务框下方，不再被象限裁掉："+box);
                assert(WorldNameRegion.Allows(box.X*2,box.Y*2,box.Width*2,box.Height*2,1920,1080),"世界文字区域在1080p保持同样判定："+box);
            }
            foreach(Rectangle box in new[]{new Rectangle(21,260,16,9),new Rectangle(900,260,16,9),new Rectangle(235,184,18,9),new Rectangle(750,183,18,9),new Rectangle(216,169,42,8)})
                assert(WorldNameRegion.Allows(box.X,box.Y,box.Width,box.Height,960,540),"左右边缘和UI面板旁世界区域可检查："+box);
            foreach(Rectangle box in new[]{new Rectangle(40,85,18,9),new Rectangle(70,112,18,9),new Rectangle(70,158,18,9),new Rectangle(820,98,18,9),new Rectangle(812,221,18,9),new Rectangle(70,360,18,9),new Rectangle(70,476,18,9),new Rectangle(480,505,18,9),new Rectangle(900,362,18,9),new Rectangle(3,230,12,9)})
                assert(!WorldNameRegion.Allows(box.X,box.Y,box.Width,box.Height,960,540),"仅排除实际HUD文字框或屏幕边界："+box);
            assert(!WorldNameRegion.Allows(762,155,23,9,960,540),"名称框跨入右榜单时整词拒绝，不能只检查起点");
            assert(WorldNameRegion.SamplingBounds(960,540).Contains(78,190),"共享灰度采样包含此前丢弃的x78侧面目标");
            string path=Path.Combine(sampleRoot,"monster-names-side-960.png");if(!File.Exists(path))return;
            using(var source=new Bitmap(path)) {
                var pixels=new Pixels(source);var shared=WorldTextPixels.For(pixels);
                assert(Object.ReferenceEquals(shared,WorldTextPixels.For(pixels)),"同一帧继续共享一次灰度与描边计算");
                foreach(Rectangle box in labels) {
                    int visible=0,strokes=0,starts=0,rawPass=0;double light=0;
                    for(int y=box.Top;y<box.Bottom;y++)for(int x=box.Left;x<box.Right;x++) {
                        int i=y*960+x;Color c=pixels.At(x,y);double luminance=c.R*.299+c.G*.587+c.B*.114;
                        if(shared.Gray[i]>0)visible++;light+=shared.Gray[i];if(shared.MonsterText[i])strokes++;
                        int maximum=Math.Max(c.R,Math.Max(c.G,c.B)),minimum=Math.Min(c.R,Math.Min(c.G,c.B));
                        bool color=c.R>=85 && c.G>=75 && c.R>=c.B-14 && c.G>=c.B-12 && (maximum-minimum<85 || c.R>c.G && c.G>c.B*1.12 && c.G>c.R*.56);
                        double min=luminance;for(int yy=-1;yy<=1;yy++)for(int xx=-1;xx<=1;xx++){Color n=pixels.At(x+xx,y+yy);min=Math.Min(min,n.R*.299+n.G*.587+n.B*.114);}
                        if(color && luminance-min>=15)rawPass++;
                    }
                    foreach(Point start in shared.MonsterStarts)if(box.Contains(start))starts++;
                    assert(visible==box.Width*box.Height && light>0,"侧面怪名每个像素都有实际灰度，不再留为0："+box);
                    assert(strokes>=8 && starts>=8,"原颜色门槛已经接受侧面怪名足够笔画，无需以放宽颜色掩盖ROI问题："+box);
                    assert(strokes==rawPass,"共享预处理与原颜色/对比度规则逐像素等价："+box);
                }
                assert(shared.MonsterStarts.TrueForAll(p=>WorldNameRegion.Allows(p.X,p.Y,1,1,960,540)),"HUD文字不会进入怪物名称候选起点列表");
                using(var other=(Bitmap)source.Clone())assert(!Object.ReferenceEquals(shared,WorldTextPixels.For(new Pixels(other))),"下一截图重新计算，不复用上一帧文字证据");
            }
        }
    }
}
