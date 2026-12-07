using System;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal static class Navigation0520Checks {
        private static NavigationFrame Grid(int shiftY) {
            const int width=80,height=54;var data=new byte[width*height];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++) {
                double yy=y-shiftY,v=120+42*Math.Sin(x*.31)+35*Math.Cos(yy*.37)+27*Math.Sin(x*.17+yy*.51);
                data[y*width+x]=(byte)Math.Max(0,Math.Min(255,v));
            }
            var sample=new byte[120];Array.Copy(data,width*20+10,sample,0,sample.Length);
            return new NavigationFrame{SceneSample=sample,SceneTexture=9,MotionGrid=data,MotionWidth=width,MotionHeight=height,
                GroundMeasured=true,GroundConfidence=.85,CenterOpen=.9,LeftOpen=.9,RightOpen=.9};
        }
        internal static void Run(Action<bool,string> assert) {
            string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","samples"));
            foreach(string name in new[]{"nav-0520-wall-B01.png","nav-0520-right-rock-B09.png"}) {
                string path=Path.Combine(root,name);assert(File.Exists(path),"0.5.20人工地形标注回归样本必须随包存在："+name);
                if(!File.Exists(path))continue;
                using(var image=new Bitmap(path)) {
                    var frame=NavigationVision.Read(new Pixels(image));
                    assert(!frame.ForwardClear && frame.SolidObstacle,"人工确认岩壁/右前岩石不能因相似灰色被当作通路："+name);
                    assert(frame.TerrainEvidence.StartsWith("reviewed-"),"已确认的宽区域结构匹配提供可追溯阻挡证据："+name);
                    if(name.Contains("B09"))assert(frame.ClearerSide()==-1 && frame.LeftOpen>.6,"B09保留左侧实际开阔肩部，绕行选择左侧而非继续撞右前岩石");
                    var planner=new NavigationPlanner();var plan=planner.Step(frame,0,true,0);bool turn=false,back=false;
                    assert(plan.StationaryObservation && !plan.Forward,"人工岩壁请求前进立即停步确认："+name);
                    for(int i=1;i<=14;i++){plan=planner.Step(frame,i*.2,true,0);turn|=plan.SteeringSpeed!=0;back|=plan.Backward;}
                    assert(turn && back,"确认阻挡三秒内开始同向观察并后退，不能再试走三十秒："+name);
                    if(name.Contains("B09"))assert(planner.EscapeDirection==-1,"B09整轮保持向左绕行，不因每帧风险浮动左右抖");
                    using(var adjusted=new Bitmap(image.Width,image.Height)) {
                        using(var g=Graphics.FromImage(adjusted)){g.Clear(Color.Black);g.DrawImageUnscaled(image,4,-3);}
                        var moved=NavigationVision.Read(new Pixels(adjusted));
                        assert(!moved.ForwardClear && moved.TerrainEvidence.StartsWith("reviewed-"),"轻微镜头平移仍保留人工岩壁识别："+name);
                    }
                    using(var adjusted=new Bitmap(image.Width,image.Height)) {
                        using(var attributes=new System.Drawing.Imaging.ImageAttributes()) {
                            var matrix=new System.Drawing.Imaging.ColorMatrix();matrix.Matrix40=matrix.Matrix41=matrix.Matrix42=.055f;
                            attributes.SetColorMatrix(matrix);
                            using(var g=Graphics.FromImage(adjusted))g.DrawImage(image,new Rectangle(0,0,image.Width,image.Height),0,0,image.Width,image.Height,GraphicsUnit.Pixel,attributes);
                        }
                        var brighter=NavigationVision.Read(new Pixels(adjusted));
                        assert(!brighter.ForwardClear && brighter.TerrainEvidence.StartsWith("reviewed-"),"亮度变化后空间结构仍匹配，不能依赖固定岩石色值："+name);
                    }
                }
            }
            foreach(string name in new[]{"field-unlocked.png","layout.png","terrain-dark-lantern-0516.png","opening-cyan-cauldron-0515.png",
                "combat-regression.png","monster-names-960.png","transform-new-icon-056.png","ground-negative-white-0511.png",
                "ground-negative-ice-0511.png","opening-white-chest-0515.png"}) {
                string path=Path.Combine(root,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path))using(var image=source.Width>1500?source.Clone(new Rectangle(0,31,source.Width,source.Height-31),source.PixelFormat):new Bitmap(source)) {
                    var frame=NavigationVision.Read(new Pixels(image));
                    assert(!frame.TerrainEvidence.StartsWith("reviewed-"),"可走地面、白光或大模型不能仅因色调相似套用岩壁标注："+name);
                }
            }
            var p=new NavigationPlanner();NavigationPlan result=null;double now=0;int[] bob={0,2,0,-2};
            for(int i=0;i<45 && p.RecoveryCount==0;i++){result=p.Step(Grid(bob[i%4]),now,true,0);now+=.2;}
            assert(p.RecoveryCount==1 && result.Backward && now<=5,"持续前进时两像素往复摇摆不能清除净位移窗口，五秒内后退改向");
            p=new NavigationPlanner();now=0;
            for(int leg=0;leg<5 && p.RecoveryCount==0;leg++) {
                for(int i=0;i<7;i++){result=p.Step(Grid(bob[i%4]),now,true,0);now+=.2;if(p.RecoveryCount>0)break;}
                if(p.RecoveryCount>0)break;
                for(int i=0;i<2;i++){p.Step(Grid(0),now,false,0);now+=.2;}p.Reset();
            }
            assert(p.RecoveryCount==1 && now<9,"短走/停步/换候选的Reset仍保留无净位移累计，不重复尝试同一阻挡方向");
            p=new NavigationPlanner();bool falseRecovery=false;
            for(int i=0;i<100;i++){p.Step(Grid(i*2),i*.2,true,0);falseRecovery|=p.RecoveryCount>0;}
            assert(!falseRecovery,"持续实际位移会更新净位移基准，不把正常行走判为原地抖动");
            p=new NavigationPlanner();for(int i=0;i<100;i++)p.Step(Grid(bob[i%4]),i*.2,false,0);
            assert(p.RecoveryCount==0,"没有移动请求的镜头摇摆/站立不产生脱困动作");
            p.ClearHistory();assert(p.RecoveryCount==0 && p.InterruptedWalkNoProgressSeconds==0,"传送/新会话显式清理历史后没有旧受阻债务");
        }
    }
#if NAVIGATION_0520_CHECKS
    internal static class Navigation0520CheckRunner {
        private static int Main() {
            try {int count=0;Navigation0520Checks.Run((ok,label)=>{if(!ok)throw new Exception(label);count++;});
                NavigationChecks.Run((ok,label)=>{if(!ok)throw new Exception(label);count++;});
                Console.WriteLine(count+" navigation checks passed.");return 0;
            }catch(Exception error){Console.Error.WriteLine(error);return 1;}
        }
    }
#endif
}
