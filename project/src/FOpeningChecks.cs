using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;

namespace QijieFarm {
    internal static class FOpeningChecks {
        private static Bitmap Client(Bitmap source) {
            var output=new Bitmap(1920,1080);
            using(var g=Graphics.FromImage(output))g.DrawImage(source,new Rectangle(0,0,1920,1080),new Rectangle(1,31,1920,1080),GraphicsUnit.Pixel);
            return output;
        }
        internal static void Run(Action<bool,string> assert,string samples,string models) {
            var interaction=new InteractionVision(models);var chests=new ChestVision(models);
            string[] files={"opening-white-chest-0515.png","opening-cyan-cauldron-0515.png","offering-real-0515.png"};
            foreach(string file in files) {
                string path=Path.Combine(samples,file);if(!File.Exists(path))continue;
                string expected=file.StartsWith("offering")?"Offering":"Opening";
                using(var source=new Bitmap(path))using(var client=Client(source)) {
                    foreach(Bitmap image in new[]{source,client}) {
                        var p=new Pixels(image);var cue=interaction.Read(p);
                        assert(cue.Visible && cue.Kind==expected,"真实白底宝箱/青底鼎/供奉准确分型："+file+" client="+(image==client)+" "+cue.Kind+" "+cue.Evidence+" key="+cue.CaptureKeyConfidence);
                        chests.ClassifyPrompt(p,cue);
                        assert(cue.Kind==expected,"开启不是宝箱专属，供奉禁止不会被Chest重分类："+file);
                    }
                    foreach(int width in new[]{1280,1600,2560})using(var resized=new Bitmap(width,(int)Math.Round(1080*width/1920.0))) {
                        using(var g=Graphics.FromImage(resized))g.DrawImage(client,0,0,resized.Width,resized.Height);
                        var cue=interaction.Read(new Pixels(resized));
                        assert(cue.Kind==expected,"实际提示经过不同窗口分辨率采样仍匹配："+file+" "+width+" "+cue.Kind);
                    }
                    int cropY=expected=="Offering"?620:649;
                    using(var prompt=source.Clone(new Rectangle(1178,cropY,230,69),source.PixelFormat)) {
                        foreach(double scale in new[]{.85,1.0,1.15,1.30})using(var scene=new Bitmap(1920,1080)) {
                            using(var g=Graphics.FromImage(scene)){g.Clear(Color.FromArgb(40,50,62));g.DrawImage(prompt,780,470,(int)Math.Round(prompt.Width*scale),(int)Math.Round(prompt.Height*scale));}
                            var cue=interaction.Read(new Pixels(scene));
                            assert(cue.Kind==expected,"真实F标签字号变化："+file+" scale="+scale+" "+cue.Kind+" "+cue.Evidence+" key="+cue.CaptureKeyConfidence);
                        }
                    }
                    // Keep the real banner and remove only its key. The action
                    // word alone must never become a keypress authorization.
                    using(var noKey=(Bitmap)source.Clone()) {
                        using(var g=Graphics.FromImage(noKey))using(var brush=new SolidBrush(Color.FromArgb(40,50,62)))g.FillRectangle(brush,1176,cropY,61,69);
                        assert(interaction.Read(new Pixels(noKey)).Kind!=expected,"真实标签缺少F不凭动作文字产生提示："+file);
                    }
                    foreach(string letter in new[]{"E","G"})using(var wrong=(Bitmap)source.Clone()) {
                        int centerY=expected=="Offering"?659:687;
                        using(var g=Graphics.FromImage(wrong))using(var font=new Font("Arial",24,FontStyle.Regular,GraphicsUnit.Pixel))using(var fill=new SolidBrush(expected=="Offering" || file.Contains("cyan")?Color.FromArgb(195,238,226):Color.FromArgb(247,247,242)))using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}) {
                            g.FillRectangle(fill,1192,centerY-14,22,28);g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.DrawString(letter,font,Brushes.Black,new RectangleF(1190,centerY-15,26,30),format);
                        }
                        var rejected=interaction.Read(new Pixels(wrong));
                        assert(expected=="Offering"?rejected.Kind!="Opening" && rejected.Kind!="Capture":rejected.Kind!=expected,"真实提示F改为"+letter+"后不产生可执行交互："+file);
                    }
                    var settings=new Settings{Heal=false,Transform=false,AutoTeleportReset=false};
                    var observed=new Vision(settings).Read(client,1,true);
                    var input=new FakeInput();var controller=new Controller(settings,input,0);controller.Tick(observed,1);
                    if(expected=="Offering") {
                        assert(observed.Interaction.Kind=="Offering" && controller.InteractionCount==0,"真实供奉经过完整Vision到Controller仍禁止F");
                    } else {
                        assert(controller.InteractionCount==1 && controller.Phase==Phase.InteractionWait,"真实开启经过完整Vision到Controller实际发出模拟F："+file);
                        observed.Enemy=new Enemy{X=.72,Y=.53};input=new FakeInput();controller=new Controller(settings,input,0);controller.Tick(observed,1);
                        if(file.Contains("cauldron"))assert(observed.Interaction.Kind=="Cauldron" && controller.InteractionCount==1,"真实近身鼎按名称关联为Cauldron，不误套宝箱清怪门控");
                        else assert(controller.InteractionCount==0 && input.LeftHeld,"未知身份的真实宝箱Opening遇怪先输出，不能提前开箱");
                    }
                }
            }
        }
    }
}

