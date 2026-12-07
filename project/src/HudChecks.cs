using System;
using System.Drawing;
using System.Drawing.Text;
using System.IO;

namespace QijieFarm {
    internal static class HudChecks {
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            var hud=new HudVision(Path.Combine(Path.GetDirectoryName(sampleRoot),"models"));
            string death=Path.Combine(sampleRoot,"death-ready.png");
            if(File.Exists(death))using(var source=new Bitmap(death))using(var client=source.Clone(new Rectangle(0,31,source.Width,source.Height-31),source.PixelFormat)) {
                HudObservation ready=hud.Read(new Pixels(client));
                assert(ready.DeathVisible && ready.ReviveReady && Math.Abs(ready.ReviveX-.810)<.008 && Math.Abs(ready.ReviveY-.680)<.015,"实景死亡面板识别原地复活及其准确按钮中心");
                assert(!ready.TransformReady && !ready.InterruptE && !ready.FollowupG,"死亡面板禁止识别战斗和化形快捷键");
                using(var scaled=Scale(client)) {
                    foreach(Point point in new[]{new Point(772,346),new Point(772,363),new Point(772,383),new Point(789,395)})using(var countdown=(Bitmap)scaled.Clone()) {
                        using(var graphics=Graphics.FromImage(countdown))using(var font=new Font("Arial",12,FontStyle.Bold,GraphicsUnit.Pixel)) {
                            graphics.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                            graphics.DrawString("6",font,Brushes.White,point.X,point.Y,StringFormat.GenericTypographic);
                        }
                        var pending=hud.Read(new Pixels(countdown));
                        assert(pending.DeathVisible && !pending.ReviveReady,"原地复活图标或文字上出现倒计时不判为可点击");
                    }
                }
                // Native.Capture uses the client area, excluding the one-pixel side/bottom
                // borders retained in a full-window screenshot. Check its antialiasing too.
                using(var nativeClient=source.Clone(new Rectangle(1,31,source.Width-2,source.Height-32),source.PixelFormat))using(var scaled=Scale(nativeClient)) {
                    var actual=hud.Read(new Pixels(nativeClient));
                    assert(actual.DeathVisible && actual.ReviveReady,"准确裁去窗口边框的真实客户区同样能识别可复活");
                    foreach(Point point in new[]{new Point(772,346),new Point(772,363),new Point(772,383),new Point(789,395)})using(var countdown=(Bitmap)scaled.Clone()) {
                        using(var graphics=Graphics.FromImage(countdown))using(var font=new Font("Arial",12,FontStyle.Bold,GraphicsUnit.Pixel)) {
                            graphics.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;graphics.DrawString("6",font,Brushes.White,point.X,point.Y,StringFormat.GenericTypographic);
                        }
                        var pending=hud.Read(new Pixels(countdown));assert(pending.DeathVisible && !pending.ReviveReady,"真实客户区内各位置复活倒计时仍禁止点击");
                    }
                }
            }
            foreach(string name in new[]{"field-unlocked.png","alive-hud-05.png","layout.png","menu-regression.png","combat-regression.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path))using(var client=source.Clone(new Rectangle(0,source.Width>1000?31:0,source.Width,source.Height-(source.Width>1000?31:0)),source.PixelFormat)) {
                    HudObservation result=hud.Read(new Pixels(client));
                    assert(!result.DeathVisible && !result.ReviveReady,"普通场景和菜单不误判死亡："+name);
                    assert(!result.InterruptE && !result.FollowupG,"常驻技能栏和场景文字不误判弹出 E/G："+name);
                    assert(!result.BattleVisible,"场景、菜单及退出战斗画面不能授权战斗化形："+name);
                    if(name=="field-unlocked.png" || name=="alive-hud-05.png") {
                        assert(result.TransformReady,"实景化形亮起且无冷却数字可用");
                        using(var scaled=Scale(client))using(var cooldown=(Bitmap)scaled.Clone()) {
                            using(var graphics=Graphics.FromImage(cooldown))using(var font=new Font("Arial",11,FontStyle.Bold,GraphicsUnit.Pixel))graphics.DrawString("38",font,Brushes.White,276,468,StringFormat.GenericTypographic);
                            assert(!hud.Read(new Pixels(cooldown)).TransformReady,"化形图标有白色冷却数字不触发");
                        }
                        bool digitRejected=true;
                        using(var scaled=Scale(client))for(int digit=0;digit<10;digit++)using(var cooldown=(Bitmap)scaled.Clone()) {
                            using(var graphics=Graphics.FromImage(cooldown))using(var font=new Font("Arial",11,FontStyle.Bold,GraphicsUnit.Pixel)) {
                                graphics.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;graphics.DrawString(digit.ToString(),font,Brushes.White,280,470,StringFormat.GenericTypographic);
                            }
                            if(hud.Read(new Pixels(cooldown)).TransformReady)digitRejected=false;
                        }
                        assert(digitRejected,"化形中央所有单个读秒数字 0 至 9 均不触发");
                    }
                    if(name=="layout.png")assert(!result.TransformReady,"实景化形图标灰暗不可用");
                }
            }
            string independentReady=Path.Combine(sampleRoot,"transform-ready-051.png");
            if(File.Exists(independentReady))using(var source=new Bitmap(independentReady)) {
                foreach(int border in new[]{0,1})using(var client=source.Clone(new Rectangle(border,31,source.Width-2*border,source.Height-31-border),source.PixelFormat)) {
                    foreach(int width in new[]{1920,1600,1280,960})using(var scaled=new Bitmap(width,(int)Math.Round(client.Height*width/(double)client.Width))) {
                        using(var graphics=Graphics.FromImage(scaled))graphics.DrawImage(client,0,0,scaled.Width,scaled.Height);
                        var observed=hud.Read(new Pixels(scaled));
                        assert(observed.TransformReady && !observed.TransformCooldownVisible && observed.TransformReason=="ready","独立化形可用实景兼容客户区边框和重采样：border="+border+" width="+width);
                    }
                }
            }
            string cooldown39=Path.Combine(sampleRoot,"transform-cooldown-39-051.png");
            if(File.Exists(cooldown39))using(var source=new Bitmap(cooldown39)) {
                var observed=hud.Read(new Pixels(source));
                assert(!observed.TransformReady && observed.TransformCooldownVisible && observed.TransformReason=="cooldown-number","真实39秒读秒由独立数字形状检查识别并阻止化形");
            }
            string battleRoot=Path.Combine(Path.GetDirectoryName(sampleRoot),"runtime","monitor-evidence","fixture-session-b");
            string battleEntry=Path.Combine(battleRoot,"event-transform.png");
            if(File.Exists(battleEntry))using(var source=new Bitmap(battleEntry)) {
                foreach(int width in new[]{960,1280,1920})using(var scaled=new Bitmap(width,(int)Math.Round(source.Height*width/(double)source.Width))) {
                    using(var graphics=Graphics.FromImage(scaled))graphics.DrawImage(source,0,0,scaled.Width,scaled.Height);
                    var observed=hud.Read(new Pixels(scaled));
                    assert(observed.BattleVisible && !observed.BattleEnded && observed.BattleEvidence=="enter-toast" && observed.BattleConfidence>=.78,"真实进入战斗提示可授权当前帧，兼容缩放："+width);
                }
                using(var onlyBars=(Bitmap)source.Clone()) {
                    using(var graphics=Graphics.FromImage(onlyBars))graphics.FillRectangle(Brushes.Black,432,42,102,42);
                    var observed=hud.Read(new Pixels(onlyBars));
                    assert(!observed.BattleVisible,"敌方血条、伤害、技能特效和CD均不能代替进入战斗提示");
                }
                string exitPath=Path.Combine(sampleRoot,"combat-regression.png");
                if(File.Exists(exitPath))using(var exitImage=new Bitmap(exitPath)) {
                    hud.Read(new Pixels(source));var exited=hud.Read(new Pixels(exitImage));
                    assert(exited.BattleEnded && !exited.BattleVisible && exited.BattleEvidence=="exit-toast","进入后读取退出战斗提示立即撤销权限");
                    using(var prefixChanged=(Bitmap)source.Clone())using(var prefix=exitImage.Clone(new Rectangle(444,56,36,18),exitImage.PixelFormat)) {
                        using(var graphics=Graphics.FromImage(prefixChanged))graphics.DrawImageUnscaled(prefix,444,56);
                        assert(!hud.Read(new Pixels(prefixChanged)).BattleVisible,"共享战斗后缀但前缀为退出时不能误识别进入");
                    }
                }
                foreach(string name in new[]{"event-navigation.png","latest.png"}) {
                    string path=Path.Combine(battleRoot,name);if(!File.Exists(path))continue;
                    using(var scene=new Bitmap(path)) {
                        hud.Read(new Pixels(source));var observed=hud.Read(new Pixels(scene));
                        assert(!observed.BattleVisible && !observed.BattleEnded,"进入提示消失后不保留内部战斗状态："+name);
                    }
                }
                if(File.Exists(death))using(var deadSource=new Bitmap(death))using(var deadClient=deadSource.Clone(new Rectangle(1,31,deadSource.Width-2,deadSource.Height-32),deadSource.PixelFormat)) {
                    hud.Read(new Pixels(source));var dead=hud.Read(new Pixels(deadClient));
                    assert(dead.DeathVisible && !dead.BattleVisible && dead.BattleEvidence=="death","死亡界面立即清除战斗化形权限");
                }
            }
            foreach(char letter in new[]{'E','G','F'})using(var image=new Bitmap(960,540)) {
                using(var graphics=Graphics.FromImage(image))using(var font=new Font("Arial",12,FontStyle.Bold)) {
                    graphics.Clear(Color.FromArgb(55,65,75));graphics.FillEllipse(Brushes.Black,336,221,33,33);graphics.FillEllipse(Brushes.White,339,224,27,27);graphics.DrawString(letter.ToString(),font,Brushes.Black,344,228);
                }
                var cue=hud.Read(new Pixels(image));
                assert(cue.InterruptE==(letter=='E') && cue.FollowupG==(letter=='G'),"中央圆形提示区分 E/G/F 字母："+letter);
                assert(HudVision.IsCue(new Pixels(image),new Region(336/960.0,221/540.0,33/960.0,33/540.0),letter)==(letter!='F'),"固定提示区域验证字母："+letter);
            }
            using(var image=new Bitmap(960,540)) {
                using(var graphics=Graphics.FromImage(image))using(var font=new Font("Arial",12,FontStyle.Bold)) {
                    graphics.Clear(Color.FromArgb(55,65,75));graphics.FillEllipse(Brushes.Black,376,486,33,33);graphics.FillEllipse(Brushes.White,379,489,27,27);graphics.DrawString("E",font,Brushes.Black,384,493);
                }
                assert(!hud.Read(new Pixels(image)).InterruptE,"技能栏位置即使有圆形 E 也不视为打断提示");
            }
            FollowupGChecks(hud,assert,sampleRoot);
            InterruptTextChecks.Run(assert,hud,sampleRoot);
            DuanInterruptChecks.Run(assert,hud,sampleRoot);
        }
        private static void FollowupGChecks(HudVision hud,Action<bool,string> assert,string sampleRoot) {
            foreach(string name in new[]{"followup-g-real-stuck-059.png","followup-g-real-named-059.png","followup-g-real-transform-059.png","followup-g-negative-ice-059.png"}) {
                string actual=Path.Combine(sampleRoot,name);if(!File.Exists(actual))continue;
                using(var source=new Bitmap(actual)) {
                    var observed=hud.Read(new Pixels(source));
                    assert(observed.FollowupG==!name.Contains("negative"),"独立 0.5.9 实景白圈 G 漏检与冰刺误报回归："+name);
                }
            }
            string path=Path.Combine(sampleRoot,"followup-g-real-0510.png");
            if(File.Exists(path))using(var source=new Bitmap(path)) {
                foreach(int width in new[]{960,1280,1600,1920})using(var scaled=new Bitmap(width,(int)Math.Round(source.Height*width/(double)source.Width))) {
                    using(var graphics=Graphics.FromImage(scaled))graphics.DrawImage(source,0,0,scaled.Width,scaled.Height);
                    var observed=hud.Read(new Pixels(scaled));
                    assert(observed.FollowupG && observed.FollowupGConfidence>=.77 && Math.Abs(observed.FollowupGX-351/960.0)<.01,"真实白圈 G 的灰色抗锯齿笔画仍识别，缩放="+width);
                }
                // Relocate only the observed cue to verify screen position does not gate it;
                // this is an offline composite, not additional live-session evidence.
                using(var cue=source.Clone(new Rectangle(332,218,38,39),source.PixelFormat))foreach(Point location in new[]{new Point(80,150),new Point(840,315),new Point(450,420)})using(var scene=new Bitmap(960,540)) {
                    using(var graphics=Graphics.FromImage(scene)){graphics.Clear(Color.FromArgb(60,70,85));graphics.DrawImageUnscaled(cue,location);}
                    assert(hud.Read(new Pixels(scene)).FollowupG,"实际白圈 G 在两侧和下方仍可见即识别："+location);
                }
            }
            foreach(char letter in new[]{'G','E','F','C','O','D','Q','6','9'})foreach(int diameter in new[]{18,24,32,44})using(var image=new Bitmap(960,540)) {
                using(var graphics=Graphics.FromImage(image))using(var font=new Font("Arial",diameter*.43f,FontStyle.Regular,GraphicsUnit.Pixel)) {
                    graphics.Clear(Color.FromArgb(55,65,75));graphics.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    graphics.FillEllipse(Brushes.Black,790,230,diameter+6,diameter+6);graphics.FillEllipse(Brushes.White,793,233,diameter,diameter);
                    using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})graphics.DrawString(letter.ToString(),font,Brushes.Black,new RectangleF(793,233,diameter,diameter),format);
                }
                assert(hud.Read(new Pixels(image)).FollowupG==(letter=='G'),"侧面圆圈只接受 G，不把 E/F/相似字母数字当 G："+letter+" size="+diameter);
            }
            foreach(Color fill in new[]{Color.FromArgb(255,200,65),Color.FromArgb(120,80,230)})using(var image=new Bitmap(960,540)) {
                using(var graphics=Graphics.FromImage(image))using(var font=new Font("Arial",16,FontStyle.Regular,GraphicsUnit.Pixel))using(var brush=new SolidBrush(fill)) {
                    graphics.Clear(Color.FromArgb(55,65,75));graphics.FillEllipse(Brushes.Black,390,230,36,36);graphics.FillEllipse(brush,393,233,30,30);graphics.DrawString("G",font,Brushes.Black,402,238);
                }
                assert(!hud.Read(new Pixels(image)).FollowupG,"普通金色/紫色圆形图案不冒充白圈 G");
            }
        }
        private static Bitmap Scale(Bitmap source) {
            var image=new Bitmap(960,(int)Math.Round(source.Height*960.0/source.Width));using(var graphics=Graphics.FromImage(image))graphics.DrawImage(source,0,0,image.Width,image.Height);return image;
        }
    }
}
