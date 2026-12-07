using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal static class TerrainPassageChecks {
        private static NavigationFrame Synthetic(int kind) {
            const int width=80,height=54;
            var gray=new double[width*height];var red=new double[gray.Length];var blue=new double[gray.Length];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++) {
                int i=y*width+x;gray[i]=68+(x+y)%5;red[i]=blue[i]=1.0/3;
                if(kind==1 && y>=22 && y<=36)gray[i]=148; // Synthetic smooth bright gap.
                if(kind==2 && y>=22 && y<=36){red[i]=.52;blue[i]=.20;} // Unknown material band.
                if(kind==3 && x>=30 && x<=50 && y>=18 && y<=43){red[i]=.52;blue[i]=.20;} // Model-shaped occlusion.
                if(kind==4 && y>=22 && y<=36)gray[i]=255; // White skill flash, never a cliff.
                if(kind==5 && y>=22 && y<=36)gray[i]=40+(x+y)%5; // Same-ground shadow.
            }
            var frame=new NavigationFrame{GroundMeasured=true,GroundConfidence=.85,SceneTexture=8,
                LeftOpen=1,CenterOpen=1,RightOpen=1,SceneSample=new byte[120]};
            GroundReachability.Apply(gray,red,blue,width,height,new List<double>{1.0/3},new List<double>{1.0/3},new List<double>{70},frame);
            return frame;
        }
        internal static void Run(Action<bool,string> assert) {
            var flat=Synthetic(0);
            assert(flat.ReachabilityMeasured && flat.ForwardClear && flat.CenterReachable>.70,"连通地面合成基准：从脚边到前方连续的低照度地面仍允许前进");
            var gap=Synthetic(1);
            assert(gap.CenterDropRisk>=.55 && gap.CenterReachable<.10 && !gap.ForwardClear && !gap.CautiousPassage,
                "合成断层：隔着平滑高反差带的相似地面不再算作脚边连通通路");
            assert(gap.SolidObstacle && gap.TerrainEvidence=="smooth-contrast-gap-ahead","合成断层：明确记录疑似缺口线索，不能只看原地面宽度");
            var nav=new NavigationPlanner();var plan=nav.Step(gap,0,true,0,true);
            assert(plan.StationaryObservation && !plan.Forward && plan.SteeringSpeed==0,"合成断层：战斗追击也先停步，不继续向疑似缺口前进");
            for(int i=1;i<=8;i++)plan=nav.Step(gap,i*.1,true,0,true);
            assert(!plan.Forward && plan.SteeringSpeed!=0,"合成断层持续确认后才转向查看，单帧不猛烈改道");
            var material=Synthetic(2);
            assert(material.CenterReachable<.10 && !material.ForwardClear && !material.SolidObstacle,"陌生材质断连只记为通路不确定，不能直接宣称是墙或空洞");
            nav=new NavigationPlanner();plan=nav.Step(material,0,true,0);
            assert(plan.StationaryObservation && !plan.Forward,"探索阶段不能向仅有远处相似地面、脚边尚未连通的方向盲走");
            nav=new NavigationPlanner();plan=nav.Step(material,0,true,0,true);
            assert(plan.Forward && !plan.Active,"战斗中仅颜色断连没有实体或缺口证据，不抢占目标追击方向");
            var model=Synthetic(3);
            assert(model.CenterDropRisk==0 && !model.SolidObstacle,"合成大模型遮挡不会被新增连通检查误报为明确空洞");
            var flash=Synthetic(4);
            assert(flash.CenterDropRisk==0 && !flash.SolidObstacle,"合成白色技能闪光不会被高反差缺口检测当作悬崖");
            var shadow=Synthetic(5);
            assert(shadow.ForwardClear && shadow.CenterDropRisk==0,"相同地面阴影继续连通，不能只因前方变暗就躲避");

            string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","samples"));
            string edgePath=Path.Combine(root,"terrain-platform-edge-0517.png");
            if(File.Exists(edgePath))using(var source=new Bitmap(edgePath))using(var client=source.Clone(new Rectangle(0,31,source.Width,source.Height-31),source.PixelFormat)) {
                var terrain=NavigationVision.Read(new Pixels(client));
                assert(!terrain.ForwardClear,"用户平台边缘实图前方缺少脚边连通，不通过降低阈值批准朝远山前进");
                var edgePlanner=new NavigationPlanner();var edgePlan=edgePlanner.Step(terrain,0,true,0);
                assert(edgePlan.StationaryObservation && !edgePlan.Forward,"用户平台边缘图探索请求前进时立即停步观察");
            }
            string failedViewPath=Path.Combine(root,"terrain-edge-search-leg-0517.png");
            if(File.Exists(failedViewPath))using(var source=new Bitmap(failedViewPath)) {
                var terrain=NavigationVision.Read(new Pixels(source));var edgePlanner=new NavigationPlanner();
                NavigationPlan edgePlan=null;double now=0;bool recovery=false,side=false,turn=false;
                // The saved frame is real; repeated frozen frames and the
                // walk/pause schedule are an explicitly synthetic replay.
                for(int leg=0;leg<4 && !recovery;leg++) {
                    for(int i=0;i<8;i++){edgePlan=edgePlanner.Step(terrain,now,true,0);now+=.35;if(edgePlanner.RecoveryCount>0){recovery=true;break;}}
                    if(recovery)break;
                    for(int i=0;i<4;i++){edgePlan=edgePlanner.Step(terrain,now,false,i%2==0?140:0);now+=.35;}
                    edgePlanner.Reset();
                }
                assert(recovery && now<12,"本会话台阶/对岸实景冻结回放：短走停稳或普通Reset不能反复洗掉受阻证据");
                for(int i=0;i<30;i++){edgePlan=edgePlanner.Step(terrain,now,true,0);now+=.2;side|=edgePlan.Strafe!=0;turn|=edgePlan.SteeringSpeed!=0;}
                assert(side && turn,"本会话平台实景冻结回放：高地面评分下仍会后退、侧移并换角度查看");
            }
            foreach(string name in new[]{"terrain-dark-lantern-0516.png","opening-cyan-cauldron-0515.png",
                "field-unlocked.png","layout.png","transform-new-icon-056.png","opening-white-chest-0515.png"}) {
                string path=Path.Combine(root,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path))using(var client=source.Width>1500?
                    source.Clone(new Rectangle(0,31,source.Width,source.Height-31),source.PixelFormat):new Bitmap(source)) {
                    var terrain=NavigationVision.Read(new Pixels(client));
                    assert(terrain.ReachabilityMeasured && terrain.ForwardClear,"实景暗路/木道/雪地/断崖旁前方地面保留通行："+name);
                    assert(terrain.CenterDropRisk<.55 && !terrain.SolidObstacle,"实景可行走的前方不因阴影、地面材质或侧面深谷误报空洞："+name);
                }
            }
            foreach(string name in new[]{"combat-regression.png","monster-names-960.png","hud-0513-e776-event-transform-after-3s.png",
                "ground-yellow-filled-0511.png","ground-negative-ice-0511.png","ground-negative-white-0511.png"}) {
                string path=Path.Combine(root,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path))using(var client=source.Width>1500?
                    source.Clone(new Rectangle(0,31,source.Width,source.Height-31),source.PixelFormat):new Bitmap(source)) {
                    var terrain=NavigationVision.Read(new Pixels(client));
                    assert(terrain.CenterDropRisk<.55,"实景黄圈/大模型/冰和白光不会被新增检测认成明确缺口："+name);
                }
            }
        }
    }
}
