using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;

namespace QijieFarm {
    internal static class CaptureInteractionChecks {
        private static Bitmap Cue(string label,string key,string face,int size,Color ink,bool paleKey,int x,int y) {
            var image=new Bitmap(960,540);
            using(var g=Graphics.FromImage(image))using(var word=new Font(face,size,FontStyle.Regular,GraphicsUnit.Pixel))using(var letter=new Font("Arial",12,FontStyle.Regular,GraphicsUnit.Pixel))using(var brush=new SolidBrush(ink)) {
                g.Clear(Color.FromArgb(32,44,58));g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                if(key.Length>0) {
                    if(paleKey){g.FillEllipse(brush,x,y,22,22);g.DrawString(key,letter,Brushes.Black,x+7,y+4,StringFormat.GenericTypographic);}
                    else{g.FillRectangle(Brushes.Black,x,y,22,22);g.DrawRectangle(Pens.Gray,x,y,22,22);g.DrawString(key,letter,brush,x+7,y+4,StringFormat.GenericTypographic);}
                }
                g.DrawString(label,word,Brushes.Black,x+30,y+2,StringFormat.GenericTypographic);
                g.DrawString(label,word,brush,x+29,y+1,StringFormat.GenericTypographic);
            }
            return image;
        }
        private static Bitmap NativeCue(string face,int size,Color ink,int phase) {
            return NativeCueWithLabel(face,size,ink,phase,"F","捕捉妖灵");
        }
        private static Bitmap NativeCueWithLabel(string face,int size,Color ink,int phase,string key,string label) {
            var image=new Bitmap(1920,1080);
            using(var g=Graphics.FromImage(image))using(var word=new Font(face,size,FontStyle.Regular,GraphicsUnit.Pixel))using(var letter=new Font("Arial",24,FontStyle.Regular,GraphicsUnit.Pixel))using(var brush=new SolidBrush(ink)) {
                g.Clear(Color.FromArgb(32,44,58));g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.FillEllipse(brush,990+phase,570+phase,44,44);g.DrawString(key,letter,Brushes.Black,1004+phase,578+phase,StringFormat.GenericTypographic);
                g.DrawString(label,word,Brushes.Black,1050+phase,574+phase,StringFormat.GenericTypographic);
                g.DrawString(label,word,brush,1048+phase,572+phase,StringFormat.GenericTypographic);
            }
            return image;
        }
        private static Bitmap SpacedCue(string label,Color color,int size) {
            var image=new Bitmap(960,540);
            using(var g=Graphics.FromImage(image))using(var letter=new Font("Arial",12,FontStyle.Regular,GraphicsUnit.Pixel))using(var word=new Font("楷体",size,FontStyle.Regular,GraphicsUnit.Pixel))using(var brush=new SolidBrush(color)) {
                g.Clear(Color.FromArgb(32,44,58));g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                g.FillEllipse(Brushes.White,495,285,22,22);g.DrawString("F",letter,Brushes.Black,502,289,StringFormat.GenericTypographic);
                using(var format=new StringFormat{Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
                    g.DrawString(label,word,brush,new RectangleF(524,276,130,40),format);
            }
            return image;
        }
        private static Bitmap CaptureScene(Bitmap crop,int x,int y,int width=1920) {
            using(var client=new Bitmap(1920,1080)) {
                using(var g=Graphics.FromImage(client)){g.Clear(Color.FromArgb(34,45,53));g.DrawImageUnscaled(crop,x,y);}
                var output=new Bitmap(width,(int)Math.Round(1080*width/1920.0));using(var g=Graphics.FromImage(output))g.DrawImage(client,0,0,output.Width,output.Height);return output;
            }
        }
        private static void ActualPromptChecks(Action<bool,string> assert,InteractionVision vision,string sampleRoot) {
            string path=Path.Combine(sampleRoot,"capture-real-orange-0514.png");if(!File.Exists(path))return;
            using(var original=new Bitmap(path)) {
                var actual=vision.Read(new Pixels(original));assert(actual.Visible && actual.Kind=="Capture","用户真实橙字白底捕捉截图恢复识别："+actual.CaptureTextConfidence);
                foreach(Point offset in new[]{new Point(250,200),new Point(251,200),new Point(250,201),new Point(251,201),new Point(400,300)})using(var scene=CaptureScene(original,offset.X,offset.Y)) {
                    var found=vision.Read(new Pixels(scene));assert(found.Visible && found.Kind=="Capture" && Math.Abs(found.X-(620+offset.X)/1920.0)<.012,"真实截图原样放入1080客户区再降采样："+offset+" key="+found.CaptureKeyConfidence+" text="+found.CaptureTextConfidence);
                }
                foreach(int width in new[]{1280,1600,1920})using(var scene=CaptureScene(original,250,200,width)) {
                    var found=vision.Read(new Pixels(scene));assert(found.Kind=="Capture","真实提示跨窗口重采样："+width+" key="+found.CaptureKeyConfidence+" text="+found.CaptureTextConfidence);
                }
                // This recoloring is a regression variation of one real image,
                // not a second observed capture event from the game.
                using(var purple=(Bitmap)original.Clone()) {
                    for(int y=160;y<205;y++)for(int x=660;x<850;x++){Color c=purple.GetPixel(x,y);if(c.R>=125 && c.R-c.G>=18 && c.G-c.B>=12)purple.SetPixel(x,y,Color.FromArgb(171,74,220));}
                    using(var scene=CaptureScene(purple,250,200)){var found=vision.Read(new Pixels(scene));assert(found.Kind=="Capture","实际捕捉字形的紫色重着色变体仍匹配，不限橙色");}
                }
                foreach(Rectangle area in new[]{new Rectangle(596,151,58,60),new Rectangle(677,168,49,26),new Rectangle(677,168,24,26)})using(var removed=(Bitmap)original.Clone()) {
                    using(var g=Graphics.FromImage(removed))using(var fill=new SolidBrush(area.X<650?Color.FromArgb(45,62,60):Color.FromArgb(243,243,236)))g.FillRectangle(fill,area);
                    using(var scene=CaptureScene(removed,250,200))assert(vision.Read(new Pixels(scene)).Kind!="Capture","真实提示移除F/捕捉二字/首字后不凭横条或残字触发："+area);
                }
                foreach(string key in new[]{"G","E"})using(var replaced=(Bitmap)original.Clone()) {
                    using(var g=Graphics.FromImage(replaced))using(var font=new Font("Arial",21,FontStyle.Regular,GraphicsUnit.Pixel))using(var fill=new SolidBrush(Color.FromArgb(250,250,246)))using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}) {
                        g.FillRectangle(fill,607,165,25,29);g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.DrawString(key,font,Brushes.Black,new RectangleF(606,164,27,31),format);
                    }
                    using(var scene=CaptureScene(replaced,250,200))assert(vision.Read(new Pixels(scene)).Kind!="Capture","真实捕捉横条左侧换成"+key+"不冒充F");
                }
            }
        }
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            string models=Path.Combine(Path.GetDirectoryName(sampleRoot),"models");var vision=new InteractionVision(models);
            // Synthetic UI variants exercise the color-independent contract. They
            // are not evidence that the game's unknown capture prompt was detected.
            foreach(string face in new[]{"楷体","宋体","Microsoft YaHei"})foreach(int size in new[]{10,13,17})foreach(Color color in new[]{Color.FromArgb(237,192,81),Color.FromArgb(196,108,244),Color.White})using(var image=Cue("捕捉妖灵","F",face,size,color,true,495,285)) {
                var found=vision.Read(new Pixels(image));assert(found.Visible && found.Kind=="Capture","合成捕捉提示："+face+" size="+size+" color="+color.ToArgb()+" "+found.Evidence);
            }
            foreach(int size in new[]{10,13,17})foreach(Color color in new[]{Color.FromArgb(239,151,66),Color.FromArgb(196,108,244)})using(var image=SpacedCue("捕捉妖灵",color,size)) {
                var found=vision.Read(new Pixels(image));assert(found.Kind=="Capture","标准文字间距的橙/紫捕捉仍识别：size="+size+" color="+color.ToArgb()+" "+found.CaptureTextConfidence);
            }
            foreach(Color color in new[]{Color.FromArgb(239,151,66),Color.FromArgb(196,108,244)})using(var image=SpacedCue("妖灵收取",color,13)) {
                var found=vision.Read(new Pixels(image));
                assert(found.Visible && found.Kind=="UnclassifiedColoredF" && found.CaptureCandidate && found.CapturePromptStructureConfidence>0 && found.CaptureRejectReason=="white-circle-F-with-colored-label-capture-word-unconfirmed","独立白色圆F右侧橙/紫文字走未分类普通交互，不冒充已确认捕捉："+color.ToArgb());
                assert(Math.Abs(found.CaptureKeyX-506/960.0)<.01 && Math.Abs(found.CaptureKeyY-296/540.0)<.01,"疑似提示保留其本身F的位置，不混入其它候选");
            }
            foreach(string key in new[]{"E","G",""})using(var image=Cue("妖灵收取",key,"楷体",13,Color.FromArgb(196,108,244),true,495,285)) {
                var found=vision.Read(new Pixels(image));assert(found.Kind!="Capture" && found.CapturePromptStructureConfidence==0,"右侧紫色文字缺少独立F不能成为结构候选："+key);
            }
            foreach(bool rectangle in new[]{true,false})using(var image=SpacedCue("妖灵收取",Color.FromArgb(196,108,244),13)) {
                using(var g=Graphics.FromImage(image))using(var background=new SolidBrush(Color.FromArgb(32,44,58)))using(var font=new Font("Arial",12,FontStyle.Regular,GraphicsUnit.Pixel)) {
                    g.FillRectangle(background,491,281,30,30);g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    if(rectangle)g.FillRectangle(Brushes.White,495,285,22,22);
                    g.DrawString("F",font,rectangle?Brushes.Black:Brushes.White,502,289,StringFormat.GenericTypographic);
                }
                var found=vision.Read(new Pixels(image));assert(!found.Visible && found.Kind!="UnclassifiedColoredF","矩形F键/孤立F字母加彩字不满足白色圆盘兜底：rectangle="+rectangle);
            }
            using(var image=SpacedCue("妖灵收取",Color.FromArgb(196,108,244),13)) {
                using(var g=Graphics.FromImage(image))using(var background=new SolidBrush(Color.FromArgb(32,44,58))){g.FillRectangle(background,521,275,130,45);g.FillEllipse(Brushes.Purple,527,290,60,15);}
                assert(!vision.Read(new Pixels(image)).Visible,"独立F加一团紫色特效不等于右侧动作文字");
            }
            foreach(string word in new[]{"开启","打开","传送","交易"})foreach(Color color in new[]{Color.FromArgb(239,151,66),Color.FromArgb(196,108,244)})using(var image=SpacedCue(word,color,13)) {
                var found=vision.Read(new Pixels(image));assert(found.Kind!="Capture","橙紫普通标签仍不当捕捉跳过宝箱等待或交易排除："+word);
                if(word=="交易")assert(found.Kind=="Trade","白色圆F加橙紫交易优先排除，不能走普通兜底");
            }
            using(var image=Cue("捕捉妖灵","F","楷体",13,Color.FromArgb(197,119,237),false,495,285))assert(vision.Read(new Pixels(image)).Kind=="Capture","紫色亮F配捕捉字形，不要求淡青圆底");
            foreach(string face in new[]{"楷体","宋体","Microsoft YaHei"})foreach(int size in new[]{22,28,34})foreach(int phase in new[]{0,1})using(var image=NativeCue(face,size,Color.FromArgb(196,108,244),phase)) {
                var found=vision.Read(new Pixels(image));
                // This smallest, half-pixel KaiTi rendering remains ambiguous.
                // Keep its evidence rather than lower the action threshold solely
                // to make a synthetic positive pass without a real game sample.
                if(face=="楷体" && size==22 && phase==1)assert(found.CaptureCandidate && found.CaptureKeyConfidence>=.84 && found.CaptureTextConfidence>=.45,"极小降采样文字保留可信F和文字近似证据，不能静默丢弃");
                else assert(found.Kind=="Capture","原生1080字体降采样与半像素位置："+face+" size="+size+" phase="+phase+" "+found.Evidence+" key="+found.CaptureKeyConfidence+" text="+found.CaptureTextConfidence);
            }
            foreach(string key in new[]{"E","G","R","P","T",""})foreach(int phase in new[]{0,1})using(var image=NativeCueWithLabel("楷体",28,Color.FromArgb(196,108,244),phase,key,"捕捉妖灵"))assert(vision.Read(new Pixels(image)).Kind!="Capture","原生1080降采样其他按键不误当F："+key+" phase="+phase);
            foreach(string label in new[]{"打开宝箱","传送","唤醒","捕获","捕杀","抓捕","捕猴"})foreach(int phase in new[]{0,1})using(var image=NativeCueWithLabel("楷体",28,Color.Gold,phase,"F",label))assert(vision.Read(new Pixels(image)).Kind!="Capture","原生1080降采样非捕捉交互不跳过普通等待："+label+" phase="+phase);
            foreach(string label in new[]{"立即捕捉","开始捕捉妖灵","稀有妖灵捕捉"})foreach(int size in new[]{10,13,17})foreach(Color color in new[]{Color.Gold,Color.FromArgb(196,108,244)})using(var image=Cue(label,"F","楷体",size,color,true,495,285))assert(vision.Read(new Pixels(image)).Kind=="Capture","捕捉可出现在同一交互提示中段/末尾："+label+" size="+size+" color="+color.ToArgb());
            foreach(Point offset in new[]{new Point(29,-25),new Point(29,26),new Point(165,1)})using(var image=Cue("打开","F","楷体",13,Color.Gold,true,495,285)) {
                using(var g=Graphics.FromImage(image))using(var font=new Font("楷体",13,FontStyle.Regular,GraphicsUnit.Pixel)) {
                    g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.DrawString("捕捉妖灵",font,Brushes.Gold,495+offset.X,285+offset.Y,StringFormat.GenericTypographic);
                }
                assert(vision.Read(new Pixels(image)).Kind!="Capture","另一行或过远捕捉文字不能授权当前F："+offset);
            }
            foreach(string key in new[]{"E","G","R","P","T",""})using(var image=Cue("捕捉妖灵",key,"楷体",13,Color.Gold,true,495,285))assert(vision.Read(new Pixels(image)).Kind!="Capture","捕捉文字没有F不能触发："+key);
            foreach(string word in new[]{"打开宝箱","传送","捕获","采集","对话","拾取","唤醒","捕杀","抓捕","捕猴",""})using(var image=Cue(word,"F","楷体",13,Color.Gold,true,495,285))assert(vision.Read(new Pixels(image)).Kind!="Capture","其它交互不当捕捉："+word);
            foreach(Point point in new[]{new Point(120,130),new Point(760,120),new Point(115,435),new Point(490,495)})using(var image=Cue("捕捉妖灵","F","楷体",13,Color.Gold,true,point.X,point.Y))assert(vision.Read(new Pixels(image)).Kind!="Capture","HUD/聊天/任务/技能栏排除："+point);
            string model=Path.Combine(models,"interaction-f-lantern.png");
            if(File.Exists(model))using(var cue=new Bitmap(model))using(var image=Cue("捕捉妖灵","","楷体",13,Color.Gold,true,495,285)) {
                using(var g=Graphics.FromImage(image))g.DrawImage(cue,495,285,22,22);
                assert(vision.Read(new Pixels(image)).Kind=="Capture","真实青色F样本配合成捕捉文字优先分类捕捉");
            }
            foreach(Point point in new[]{new Point(190,245),new Point(695,285),new Point(510,405)})using(var image=Cue("捕捉妖灵","F","楷体",13,Color.FromArgb(196,108,244),true,point.X,point.Y))assert(vision.Read(new Pixels(image)).Kind=="Capture","捕捉浮动提示在可用世界视野位置："+point);
            string awaken=Path.Combine(sampleRoot,"interaction-awaken-057.png");
            if(File.Exists(awaken))using(var image=new Bitmap(awaken)) {
                var value=vision.Read(new Pixels(image));assert(value.Visible && value.Kind=="Generic","真实唤醒F继续普通交互等待，不能误作捕捉");
            }
            foreach(string name in new[]{"field-unlocked.png","combat-regression.png","menu-regression.png","death-ready.png","layout.png","alive-hud-05.png","map-reset-unselected.png","map-reset-selected.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var photo=new Bitmap(path))using(var client=photo.Width==1922?photo.Clone(new Rectangle(1,31,1920,1080),photo.PixelFormat):(Bitmap)photo.Clone())assert(vision.Read(new Pixels(client)).Kind!="Capture","真实实景负例不误报捕捉："+name);
            }
            foreach(string path in Directory.GetFiles(sampleRoot,"capture-negative-0513-*.png"))using(var image=new Bitmap(path)) {
                var found=vision.Read(new Pixels(image));assert(!found.Visible && found.Kind!="Capture","真实草地/木材/紫色技能/普通战斗疑似记录不误触发任何F："+Path.GetFileName(path));
            }
            foreach(string path in Directory.GetFiles(sampleRoot,"capture-negative-0514-*.png"))using(var image=new Bitmap(path))assert(vision.Read(new Pixels(image)).Kind!="Capture","本轮真实祈求/G/战斗特效不当捕捉："+Path.GetFileName(path));
            ActualPromptChecks(assert,vision,sampleRoot);
        }
    }
}
