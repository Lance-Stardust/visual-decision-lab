using System;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal static class MapWhitelistChecks {
        private static void Mask(Bitmap image,Rectangle box) {using(var g=Graphics.FromImage(image))g.FillRectangle(Brushes.Black,box);}
        private static void Corners(Bitmap image,Point center) {
            using(var g=Graphics.FromImage(image))using(var pen=new Pen(Color.FromArgb(249,231,152),1.5f))foreach(int sx in new[]{-1,1})foreach(int sy in new[]{-1,1}) {
                int x=center.X+sx*16,y=center.Y+sy*16;g.DrawLine(pen,x,y,x-sx*6,y);g.DrawLine(pen,x,y,x,y-sy*6);
            }
        }
        private static Bitmap Selected(Bitmap source,string sampleRoot,string modelRoot,string id,Point selectedAt) {
            var image=(Bitmap)source.Clone();
            using(var old=new Bitmap(Path.Combine(sampleRoot,"map-reset-selected.png")))using(var title=new Bitmap(Path.Combine(modelRoot,"map-"+id+"-label-0515.png")))using(var g=Graphics.FromImage(image)) {
                g.DrawImage(old,new Rectangle(685,0,275,540),new Rectangle(685,0,275,540),GraphicsUnit.Pixel);
                g.FillRectangle(Brushes.Black,703,37,220,43);g.DrawImage(title,710,45,(int)Math.Round(title.Width*2.1),(int)Math.Round(title.Height*2.1));
            }
            if(selectedAt!=Point.Empty)Corners(image,selectedAt);return image;
        }
        private static Bitmap RuntimeSelected(string sampleRoot) {
            // The archived event is an annotated 960px frame. Its black status
            // overlay covers only the common map heading, not the site, panel,
            // selection corners or button used by this regression. Restore only
            // that known header strip from the original user map sample.
            var image=new Bitmap(Path.Combine(sampleRoot,"map-duanhong-selected-runtime-0517.png"));
            using(var original=new Bitmap(Path.Combine(sampleRoot,"map-wuwang-0515.png")))using(var g=Graphics.FromImage(image))
                g.DrawImage(original,new Rectangle(0,0,580,27),new Rectangle(0,0,580,27),GraphicsUnit.Pixel);
            return image;
        }
        private static void RuntimeSelection(Action<bool,string> assert,string sampleRoot,MapVision vision) {
            string path=Path.Combine(sampleRoot,"map-duanhong-selected-runtime-0517.png");
            assert(File.Exists(path),"保留0.5.16真实传送失败帧：sample-map会话frame243");
            using(var image=RuntimeSelected(sampleRoot))using(var unselected=new Bitmap(Path.Combine(sampleRoot,"map-wuwang-0515.png"))) {
                var actual=vision.Read(new Pixels(image));
                assert(actual.DestinationFound && actual.DestinationId=="duanhong" && actual.DestinationSelected && actual.SelectedPointVerified && actual.SelectedDestinationId=="duanhong" && actual.TeleportReady,
                    "真实选中漩涡改变外观后仍确认断虹墟西点、对应面板及传送按钮");
                assert(Math.Abs(actual.DestinationX*960-597.5)<2 && Math.Abs(actual.DestinationY*540-361.5)<2 &&
                    Math.Abs(actual.TeleportX*960-823)<3 && Math.Abs(actual.TeleportY*540-486)<3,
                    "真实点位与真实传送按钮中心坐标正确，未使用黄色箭头或右下禁点");
                var input=new FakeInput();var reset=new PositionReset();reset.Start(60,input);
                var initial=new Observation{Map=vision.Read(new Pixels(unselected))};
                reset.Tick(initial,60.2,input);reset.Tick(initial,60.5,input);
                var selected=new Observation{Map=actual};reset.Tick(selected,60.8,input);reset.Tick(selected,61,input);
                assert(reset.TeleportClicks==0 && input.Clicks.Count==1,"真实选中面板仍需要持续确认0.3秒，不能见一次就点传送");
                reset.Tick(selected,61.2,input);reset.Tick(selected,61.8,input);
                assert(reset.TeleportClicks==1 && input.Clicks.Count==2 && Math.Abs(input.Clicks[1].X-actual.TeleportX)<.00001 &&
                    Math.Abs(input.Clicks[1].Y-actual.TeleportY)<.00001 && reset.Stage=="WaitArrival",
                    "真实地图完整读图加FakeInput回放只点击一次实际右下传送位置");
                using(var noButton=(Bitmap)image.Clone()) {
                    Mask(noButton,new Rectangle(741,472,165,28));var value=vision.Read(new Pixels(noButton));
                    assert(value.SelectedPointVerified && !value.TeleportReady,"真实选中点有效但按钮不在时仍不可传送");
                }
                using(var wrongTitle=(Bitmap)image.Clone())using(var title=new Bitmap(Path.Combine(Path.GetDirectoryName(sampleRoot),"models","map-guiyun-panel-0515-11.png"))) {
                    using(var g=Graphics.FromImage(wrongTitle)){g.FillRectangle(Brushes.Black,703,37,220,43);g.DrawImageUnscaled(title,712,50);}
                    var value=vision.Read(new Pixels(wrongTitle));assert(!value.DestinationSelected && !value.TeleportReady,"真实断虹墟选中点配归云川面板仍不允许传送");
                    var wrongInput=new FakeInput();var wrongReset=new PositionReset();wrongReset.Start(0,wrongInput);
                    wrongReset.Tick(initial,.1,wrongInput);wrongReset.Tick(initial,.3,wrongInput);
                    wrongReset.Tick(new Observation{Map=value},.5,wrongInput);wrongReset.Tick(new Observation{Map=value},1,wrongInput);
                    assert(wrongReset.TeleportClicks==0 && wrongInput.Clicks.Count==1,"错误详情面板回放不能点击右下传送按钮");
                }
                using(var wrongCorners=(Bitmap)image.Clone()) {
                    using(var g=Graphics.FromImage(wrongCorners))foreach(int sx in new[]{-1,1})foreach(int sy in new[]{-1,1}) {
                        var area=new Rectangle(598+sx*16-8,362+sy*16-8,17,17);g.DrawImage(unselected,area,area,GraphicsUnit.Pixel);
                    }
                    Corners(wrongCorners,new Point(632,479));
                    assert(!vision.Read(new Pixels(wrongCorners)).TeleportReady,"真实同名面板搭配右下禁点选中框不可传送");
                }
                using(var arrow=(Bitmap)image.Clone()) {
                    using(var g=Graphics.FromImage(arrow))g.DrawImage(unselected,new Rectangle(588,352,19,19),new Rectangle(579,454,21,20),GraphicsUnit.Pixel);
                    assert(!vision.Read(new Pixels(arrow)).TeleportReady,"即便真实面板和选中框齐全，黄色箭头仍不能冒充已选漩涡");
                }
            }
        }
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            string modelRoot=Path.Combine(Path.GetDirectoryName(sampleRoot),"models"),path=Path.Combine(sampleRoot,"map-wuwang-0515.png");
            assert(File.Exists(path),"新版无妄峰真实地图回归图存在");var vision=new MapVision(modelRoot);
            RuntimeSelection(assert,sampleRoot,vision);
            using(var panelPhoto=new Bitmap(Path.Combine(sampleRoot,"map-reset-selected.png")))using(var fontCalibration=new Bitmap(Path.Combine(sampleRoot,"map-panel-font-calibration-0515.png"))) {
                assert(MapVision.MatchPanelTitle(new Pixels(panelPhoto),new[]{new ScreenTemplate(fontCalibration)})>=.68,"标题渲染字形路径能匹配旧真实面板字体（仅校准字形，不授权旧目的地）");
                assert(MapVision.HasSelectionCorners(new Pixels(panelPhoto),442,238),"选中四角识别能读取旧真实面板的角框样式");
            }
            using(var source=new Bitmap(path)) {
                var actual=vision.Read(new Pixels(source));
                assert(actual.Visible && actual.DestinationFound && actual.DestinationId=="duanhong","真实用户地图优先定位断虹墟左下指定漩涡");
                assert(Math.Abs(actual.DestinationX*960-597.5)<2 && Math.Abs(actual.DestinationY*540-361.5)<2,"真实地图点击点在断虹墟左下金漩涡中心");
                assert(!actual.DestinationSelected && !actual.TeleportReady,"真实地图未选点绝不点击通用传送按钮");
                foreach(Point shift in new[]{new Point(-75,-40),new Point(44,-35)})using(var image=new Bitmap(960,540)) {
                    using(var g=Graphics.FromImage(image)){g.Clear(Color.FromArgb(70,70,82));g.DrawImageUnscaled(source,shift);g.DrawImage(source,new Rectangle(0,0,240,40),new Rectangle(0,0,240,40),GraphicsUnit.Pixel);}
                    var value=vision.Read(new Pixels(image));assert(value.DestinationId=="duanhong" && Math.Abs(value.DestinationX*960-597.5-shift.X)<3 && Math.Abs(value.DestinationY*540-361.5-shift.Y)<3,"合成地图平移后定位同一白名单节点："+shift);
                }
                foreach(double scale in new[]{.8,.9,1.1,1.2})using(var image=new Bitmap(960,540)) {
                    int x=(int)Math.Round(480*(1-scale)),y=(int)Math.Round(270*(1-scale));
                    using(var g=Graphics.FromImage(image)){g.Clear(Color.FromArgb(70,70,82));g.DrawImage(source,x,y,(int)Math.Round(960*scale),(int)Math.Round(540*scale));g.DrawImage(source,new Rectangle(0,0,240,40),new Rectangle(0,0,240,40),GraphicsUnit.Pixel);}
                    var value=vision.Read(new Pixels(image));assert(value.DestinationId=="duanhong" && Math.Abs(value.DestinationX*960-(597.5*scale+x))<3 && Math.Abs(value.DestinationY*540-(361.5*scale+y))<3,"合成整体缩放后仍验证地名地形和白名单节点："+scale);
                }
                using(var fallback=(Bitmap)source.Clone()) {
                    Mask(fallback,new Rectangle(588,352,19,19));var value=vision.Read(new Pixels(fallback));
                    assert(value.DestinationId=="guiyun" && Math.Abs(value.DestinationX*960-594)<3 && Math.Abs(value.DestinationY*540-490)<3,"去掉断虹墟节点后只选择归云川文字右侧的允许金点");
                    Mask(fallback,new Rectangle(584,480,20,20));value=vision.Read(new Pixels(fallback));assert(!value.DestinationFound,"两处允许节点均消失时不选最右下禁点、堕乐坊或黄色玩家箭头");
                }
                using(var arrow=(Bitmap)source.Clone()) {
                    Mask(arrow,new Rectangle(584,480,20,20));using(var g=Graphics.FromImage(arrow))g.DrawImage(source,new Rectangle(588,352,19,19),new Rectangle(579,454,21,20),GraphicsUnit.Pixel);
                    assert(!vision.Read(new Pixels(arrow)).DestinationFound,"把黄色玩家箭头放到允许地点仍不能冒充金色漩涡");
                }
                using(var names=(Bitmap)source.Clone()) {
                    Mask(names,new Rectangle(633,327,35,15));Mask(names,new Rectangle(535,492,35,16));assert(!vision.Read(new Pixels(names)).DestinationFound,"缺少两个指定地名时不能只看金色图标点击");
                }
                // Additional synthetic panels independently vary names, corners
                // and button guards alongside the real selected-site regression.
                using(var selected=Selected(source,sampleRoot,modelRoot,"duanhong",new Point(598,362))) {
                    var value=vision.Read(new Pixels(selected));assert(value.DestinationSelected && value.SelectedPointVerified && value.SelectedDestinationId=="duanhong" && value.TeleportReady,"合成断虹墟选中角框、同名面板和有效按钮同时出现才许可传送");
                    Mask(selected,new Rectangle(741,472,165,28));assert(!vision.Read(new Pixels(selected)).TeleportReady,"合成禁用传送按钮不许可点击");
                }
                using(var panelOnly=Selected(source,sampleRoot,modelRoot,"duanhong",Point.Empty))assert(!vision.Read(new Pixels(panelOnly)).TeleportReady,"仅有同名面板和按钮、没有指定点选中角框时禁止传送");
                using(var wrong=Selected(source,sampleRoot,modelRoot,"guiyun",new Point(632,479)))assert(!vision.Read(new Pixels(wrong)).TeleportReady,"同为归云川面板但角框在最右下禁点时禁止传送");
                using(var wrong=Selected(source,sampleRoot,modelRoot,"guiyun",new Point(598,362)))assert(!vision.Read(new Pixels(wrong)).TeleportReady,"允许点角框与右侧面板地名不一致时禁止传送");
                using(var selected=Selected(source,sampleRoot,modelRoot,"guiyun",new Point(594,490))) {
                    var value=vision.Read(new Pixels(selected));assert(value.DestinationSelected && value.SelectedDestinationId=="guiyun" && value.SelectedPointVerified && value.TeleportReady,"合成归云川允许点角框和同名面板可确认备选点");
                }
                foreach(string id in new[]{"duanhong","guiyun"})using(var selected=Selected(source,sampleRoot,modelRoot,id,id=="duanhong"?new Point(598,362):new Point(594,490)))using(var word=new Bitmap(Path.Combine(modelRoot,"map-"+id+"-panel-0515-11.png"))) {
                    using(var g=Graphics.FromImage(selected)){g.FillRectangle(Brushes.Black,703,37,220,43);g.DrawImageUnscaled(word,712,50);}
                    var value=vision.Read(new Pixels(selected));assert(value.DestinationSelected && value.SelectedDestinationId==id && value.TeleportReady,"合成真实面板字号楷体可匹配新地名："+id);
                }
            }
        }
    }
}
