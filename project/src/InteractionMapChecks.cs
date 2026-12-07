using System;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal static class InteractionMapChecks {
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            string modelRoot=Path.Combine(Path.GetDirectoryName(sampleRoot),"models");
            var interaction=new InteractionVision(modelRoot);var maps=new MapVision(modelRoot);
            foreach(string name in new[]{"interaction-lantern.png","interaction-chest.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var photo=new Bitmap(path))foreach(double scale in new[]{.42,.50,.60})using(var client=new Bitmap(960,540)) {
                    using(var g=Graphics.FromImage(client)){g.Clear(Color.FromArgb(75,86,106));g.DrawImage(photo,160,90,(int)(photo.Width*scale),(int)(photo.Height*scale));}
                    var value=interaction.Read(new Pixels(client));
                    assert(value.Visible,"真实淡青F交互圆标可识别："+name+" scale="+scale);
                    assert(!maps.Read(new Pixels(client)).Visible,"交互场景不能冒充地图："+name+" scale="+scale);
                }
            }
            foreach(string oldMap in new[]{"map-reset-unselected.png","map-reset-selected.png"}) {
                string oldPath=Path.Combine(sampleRoot,oldMap);if(!File.Exists(oldPath))continue;
                using(var image=new Bitmap(oldPath)) {
                    var observed=maps.Read(new Pixels(image));
                    assert(observed.Visible,"旧地图仍识别为地图以便安全关闭："+oldMap);
                    assert(!observed.DestinationFound && !observed.DestinationSelected && !observed.TeleportReady,"旧溟沧祭庭地图不属于新的无妄峰传送白名单："+oldMap);
                    assert(!interaction.Read(new Pixels(image)).Visible,"旧地图节点不是F交互提示："+oldMap);
                }
            }
            foreach(string name in new[]{"field-unlocked.png","combat-regression.png","menu-regression.png","death-ready.png","layout.png","alive-hud-05.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var image=new Bitmap(path))using(var client=image.Width==1922?image.Clone(new Rectangle(1,31,1920,1080),image.PixelFormat):(Bitmap)image.Clone()) {
                    assert(!maps.Read(new Pixels(client)).Visible,"普通实景/菜单/死亡不识别成地图："+name);
                    assert(!interaction.Read(new Pixels(client)).Visible,"普通实景/菜单/死亡不误报新F圆标："+name);
                }
            }
            using(var image=new Bitmap(960,540)) {
                using(var g=Graphics.FromImage(image))g.Clear(Color.Black);
                assert(!maps.Read(new Pixels(image)).Visible,"黑屏加载过程不识别成地图");
                foreach(string letter in new[]{"E","G","Q","R"}) {
                    using(var g=Graphics.FromImage(image))using(var font=new Font("Arial",12,FontStyle.Regular,GraphicsUnit.Pixel))using(var brush=new SolidBrush(Color.FromArgb(170,235,216))) {
                        g.Clear(Color.FromArgb(75,86,106));g.FillEllipse(brush,480,280,20,20);g.DrawString(letter,font,Brushes.Black,484,282);
                    }
                    assert(!interaction.Read(new Pixels(image)).Visible,"淡青色圆形其他字母不能当F："+letter);
                }
            }
            string cueModel=Path.Combine(modelRoot,"interaction-f-lantern.png");
            if(File.Exists(cueModel))using(var cue=new Bitmap(cueModel))using(var image=new Bitmap(960,540)) {
                using(var g=Graphics.FromImage(image)){g.Clear(Color.FromArgb(75,86,106));g.DrawImageUnscaled(cue,480,280);}
                assert(interaction.Read(new Pixels(image)).Visible,"真实F圆标作为独立按钮仍可识别");
                using(var g=Graphics.FromImage(image))using(var ink=new SolidBrush(Color.FromArgb(44,61,56)))g.FillRectangle(ink,486,292,5,1);
                assert(!interaction.Read(new Pixels(image)).Visible,"真实圆标F添加底横变成E后不能继续当F");
            }
        }
    }
}
