using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;

namespace QijieFarm {
    internal static class TradeInteractionChecks {
        private static Bitmap Label(string word,string face,int size,Color ink,Color background,int dx=29,int dy=0) {
            var image=new Bitmap(960,540);
            using(var g=Graphics.FromImage(image))using(var font=new Font(face,size,FontStyle.Regular,GraphicsUnit.Pixel))using(var brush=new SolidBrush(ink)) {
                g.Clear(Color.FromArgb(50,65,82));using(var fill=new SolidBrush(background))g.FillRectangle(fill,520,275,135,45);
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                using(var format=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
                    g.DrawString(word,font,brush,new RectangleF(520+dx,276+dy,120,40),format);
            }
            return image;
        }
        private static InteractionObservation F() {return new InteractionObservation{Visible=true,Confidence=.95,X=520/960.0,Y=296/540.0,Evidence="test-validated-F"};}
        internal static void Run(Action<bool,string> assert,string modelRoot,string sampleRoot) {
            var trade=new TradePromptVision(modelRoot);var interaction=new InteractionVision(modelRoot);
            foreach(string face in new[]{"楷体","宋体","Microsoft YaHei"})foreach(int size in new[]{10,13,17})foreach(bool lightText in new[]{false,true}) {
                Color ink=lightText?Color.FromArgb(202,205,210):Color.FromArgb(60,70,75),background=lightText?Color.FromArgb(50,60,75):Color.FromArgb(187,223,213);
                using(var image=Label("交易",face,size,ink,background)) {
                    var cue=F();trade.Classify(new Pixels(image),cue);
                    assert(cue.Visible && cue.Kind=="Trade" && cue.Evidence.Contains("禁止交互"),"F相邻交易字形支持字号与明暗两种极性："+face+" "+size+" light="+lightText);
                }
            }
            foreach(string word in new[]{"开启","打开","传送","捕捉","捕捉妖灵","交谈","交换","购买","拾取","唤醒"})foreach(int size in new[]{10,13,17})using(var image=Label(word,"楷体",size,Color.FromArgb(50,65,70),Color.FromArgb(187,223,213))) {
                var cue=F();trade.Classify(new Pixels(image),cue);
                assert(cue.Kind=="Generic","同色F普通标签不能被当作交易禁止："+word+" "+size);
            }
            foreach(Point offset in new[]{new Point(29,-28),new Point(29,28),new Point(100,0)})using(var image=Label("交易","楷体",13,Color.White,Color.FromArgb(40,50,65),offset.X,offset.Y)) {
                var cue=F();trade.Classify(new Pixels(image),cue);
                assert(cue.Kind=="Generic","其它行/过远交易文字不阻止当前F："+offset);
            }
            using(var image=Label("交易","楷体",13,Color.White,Color.FromArgb(40,50,65))) {
                var cue=F();cue.Visible=false;trade.Classify(new Pixels(image),cue);assert(cue.Kind=="Generic","没有可信F时交易文字不产生交互提示");
                cue=F();cue.Kind="Capture";trade.Classify(new Pixels(image),cue);assert(cue.Kind=="Capture","交易排除不会覆盖已确认捕捉");
            }
            string actual=Path.Combine(sampleRoot,"interaction-trade-real-0512.png");
            if(File.Exists(actual))using(var source=new Bitmap(actual)) {
                foreach(int width in new[]{960,1280,1600,1920})using(var scaled=new Bitmap(width,(int)Math.Round(source.Height*width/(double)source.Width))) {
                    using(var g=Graphics.FromImage(scaled))g.DrawImage(source,0,0,scaled.Width,scaled.Height);
                    var cue=interaction.Read(new Pixels(scaled));
                    assert(cue.Visible && cue.Kind=="Trade" && Math.Abs(cue.X-602/960.0)<.01,"真实错误交互帧识别F交易并保留位置用于诊断，重采样="+width);
                }
                using(var removed=(Bitmap)source.Clone()) {
                    using(var g=Graphics.FromImage(removed))using(var brush=new SolidBrush(Color.FromArgb(188,224,213)))g.FillRectangle(brush,628,291,30,15);
                    var cue=interaction.Read(new Pixels(removed));assert(cue.Visible && cue.Kind=="Generic","只去掉交易文字保留F与同色横幅时不凭场景猜交易");
                }
                using(var missingFirst=(Bitmap)source.Clone()) {
                    using(var g=Graphics.FromImage(missingFirst))using(var brush=new SolidBrush(Color.FromArgb(188,224,213)))g.FillRectangle(brush,628,291,15,15);
                    assert(interaction.Read(new Pixels(missingFirst)).Kind!="Trade","真实交易只剩单字时不凭共享笔画禁止普通F");
                }
            }
            foreach(string name in new[]{"interaction-awaken-057.png","interaction-lantern.png","interaction-chest.png","chest-open-crop-0510.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path))using(var scene=new Bitmap(1920,1080)) {
                    using(var g=Graphics.FromImage(scene)){g.Clear(Color.FromArgb(40,60,85));if(source.Width>=900)g.DrawImage(source,0,0,1920,1080);else g.DrawImageUnscaled(source,600,240);}
                    assert(interaction.Read(new Pixels(scene)).Kind!="Trade","真实唤醒/传送/开启/打开交互不误屏蔽："+name);
                }
            }
        }
    }
}
