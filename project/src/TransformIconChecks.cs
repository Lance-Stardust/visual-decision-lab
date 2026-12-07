using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;

namespace QijieFarm {
    internal static class TransformIconChecks {
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            string modelRoot=Path.Combine(Path.GetDirectoryName(sampleRoot),"models");
            var hud=new HudVision(modelRoot);var controlsOnly=new HudVision(modelRoot,false);
            RecentSessionChecks(assert,hud,sampleRoot);
            string path=Path.Combine(sampleRoot,"transform-new-icon-056.png");if(!File.Exists(path))return;
            using(var source=new Bitmap(path))using(var canvas=ScaleClient(source)) {
                var actual=hud.Read(new Pixels(canvas));
                assert(actual.TransformReady && !actual.TransformCooldownVisible && actual.TransformReason=="ready-generic","真实新白蓝化形图标亮起无数字时不再被旧肖像拒绝");
                var generic=controlsOnly.Read(new Pixels(canvas));
                assert(generic.TransformReady && generic.TransformModel=="fixed-control-no-portrait","完全不加载任何肖像模板也能识别新图标就绪");
                assert(!actual.BattleVisible && !generic.BattleVisible,"控件就绪判定不伪造进入战斗授权");
                foreach(int width in new[]{960,1280,1920})using(var scaled=new Bitmap(width,(int)Math.Round(canvas.Height*width/960.0))) {
                    using(var g=Graphics.FromImage(scaled))g.DrawImage(canvas,0,0,scaled.Width,scaled.Height);
                    assert(controlsOnly.Read(new Pixels(scaled)).TransformReady,"无肖像规则支持重采样："+width);
                }
                using(var changed=(Bitmap)canvas.Clone())using(var portrait=canvas.Clone(new Rectangle(273,464,21,24),canvas.PixelFormat)) {
                    portrait.RotateFlip(RotateFlipType.RotateNoneFlipX);
                    using(var g=Graphics.FromImage(changed))g.DrawImageUnscaled(portrait,273,464);
                    assert(controlsOnly.Read(new Pixels(changed)).TransformReady,"左右完全翻转的陌生肖像仍由控件状态识别");
                }
                using(var dim=(Bitmap)canvas.Clone()) {
                    using(var g=Graphics.FromImage(dim))using(var shade=new SolidBrush(Color.FromArgb(190,0,0,0)))g.FillRectangle(shade,273,464,21,24);
                    assert(!controlsOnly.Read(new Pixels(dim)).TransformReady,"新肖像整体灰暗蒙层不视为就绪");
                }
                using(var noKey=(Bitmap)canvas.Clone()) {
                    using(var g=Graphics.FromImage(noKey))g.FillRectangle(Brushes.Black,270,486,28,17);
                    assert(!controlsOnly.Read(new Pixels(noKey)).TransformReady,"没有固定波浪号快捷键控件时不因亮图案触发");
                }
                using(var noHealth=(Bitmap)canvas.Clone()) {
                    using(var g=Graphics.FromImage(noHealth))g.FillRectangle(Brushes.Black,300,474,164,34);
                    assert(!controlsOnly.Read(new Pixels(noHealth)).TransformReady,"缺少邻近角色HUD时单独图标不授权化形");
                }
                foreach(int opacity in new[]{0,40,80,120,160,200})foreach(string number in new[]{"0","1","2","3","4","5","6","7","8","9","38"})using(var cooldown=(Bitmap)canvas.Clone()) {
                    using(var g=Graphics.FromImage(cooldown))using(var shade=new SolidBrush(Color.FromArgb(opacity,0,0,0)))using(var font=new Font("Arial",11,FontStyle.Bold,GraphicsUnit.Pixel)) {
                        g.FillRectangle(shade,273,464,21,24);g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                        g.DrawString(number,font,Brushes.White,number.Length>1?276:280,468,StringFormat.GenericTypographic);
                    }
                    var observed=controlsOnly.Read(new Pixels(cooldown));
                    assert(!observed.TransformReady && observed.TransformCooldownVisible,"陌生肖像上的冷却读秒不依赖参考肖像或深色蒙层："+number+" opacity="+opacity);
                }
            }
            foreach(string name in new[]{"transform-ready-051.png","alive-hud-05.png","field-unlocked.png"}) {
                path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path))using(var client=ScaleClient(source))assert(controlsOnly.Read(new Pixels(client)).TransformReady,"旧可用图标也能通过无肖像规则："+name);
            }
            foreach(string name in new[]{"transform-cooldown-39-051.png","layout.png","menu-regression.png","death-ready.png","map-reset-unselected.png","map-reset-selected.png"}) {
                path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path))using(var client=ScaleClient(source)) {
                    var observed=controlsOnly.Read(new Pixels(client));assert(!observed.TransformReady,"无肖像规则继续拒绝CD/灰暗/菜单/死亡/地图："+name);
                    if(name=="transform-cooldown-39-051.png")assert(observed.TransformCooldownVisible,"真实39秒数字在没有任何肖像模板时仍识别");
                }
            }
        }
        private static void RecentSessionChecks(Action<bool,string> assert,HudVision hud,string sampleRoot) {
            // Frozen 0.5.13 session events: the first run's ready icon was blocked
            // by absent enter-combat permission, not by its portrait. Later screenshots
            // show real 36/33 and 41 second cooldowns, which must remain rejected.
            foreach(string name in new[]{"hud-0513-0d00-event-dodge-q.png","hud-0513-e776-event-transform.png","hud-0513-e776-event-transform-after-1s.png","hud-0513-e776-event-transform-after-3s.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var image=new Bitmap(path)) {
                    var read=hud.Read(new Pixels(image));assert(read.TransformReady && !read.TransformCooldownVisible,"0.5.13真实无冷却槽仍就绪，不因更换肖像或化形中模型拒绝："+name);
                    if(name=="hud-0513-0d00-event-dodge-q.png")assert(!read.BattleVisible,"第一轮已就绪截图不凭战斗特效伪造进入提示");
                    if(name=="hud-0513-e776-event-transform.png")assert(read.BattleVisible,"第二轮实际化形按键前图存在真实进入战斗提示");
                }
            }
            foreach(string name in new[]{"hud-0513-0d00-event-g-cue.png","hud-0513-0d00-final.png","hud-0513-e776-event-capture-candidate.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var image=new Bitmap(path)) {
                    var read=hud.Read(new Pixels(image));assert(!read.TransformReady && read.TransformCooldownVisible,"0.5.13真实36/33/41秒冷却继续阻止再次化形："+name);
                }
            }
        }
        private static Bitmap ScaleClient(Bitmap source) {
            using(var client=source.Width==1922?source.Clone(new Rectangle(1,31,1920,1080),source.PixelFormat):(Bitmap)source.Clone()) {
                var result=new Bitmap(960,(int)Math.Round(client.Height*960.0/client.Width));using(var g=Graphics.FromImage(result))g.DrawImage(client,0,0,result.Width,result.Height);return result;
            }
        }
    }
}
