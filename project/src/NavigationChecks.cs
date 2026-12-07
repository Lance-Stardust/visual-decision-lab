using System;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal static class NavigationChecks {
        private static NavigationFrame Scene(byte brightness) {
            var sample=new byte[120];for(int i=0;i<sample.Length;i++)sample[i]=(byte)(brightness+i%20);
            return new NavigationFrame{SceneSample=sample,SceneTexture=9,Confidence=.1};
        }
        private static NavigationFrame GridScene(int shiftX,int shiftY) {
            const int width=80,height=54;var grid=new byte[width*height];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++) {
                double xx=x-shiftX,yy=y-shiftY;
                double value=120+42*Math.Sin(xx*.31)+35*Math.Cos(yy*.37)+27*Math.Sin(xx*.17+yy*.51);
                grid[y*width+x]=(byte)Math.Max(0,Math.Min(255,value));
            }
            var sample=new byte[120];Array.Copy(grid,width*20+10,sample,0,sample.Length);
            return new NavigationFrame{SceneSample=sample,SceneTexture=9,Confidence=.1,MotionGrid=grid,MotionWidth=width,MotionHeight=height};
        }
        private static NavigationFrame ShiftGrid(NavigationFrame source,int shiftX,int shiftY) {
            int width=source.MotionWidth,height=source.MotionHeight;var grid=new byte[width*height];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
                grid[y*width+x]=source.MotionGrid[Math.Max(0,Math.Min(height-1,y-shiftY))*width+Math.Max(0,Math.Min(width-1,x-shiftX))];
            return new NavigationFrame{SceneSample=source.SceneSample,SceneTexture=source.SceneTexture,Confidence=source.Confidence,
                LeftRisk=source.LeftRisk,CenterRisk=source.CenterRisk,RightRisk=source.RightRisk,
                GroundMeasured=source.GroundMeasured,GroundConfidence=source.GroundConfidence,
                LeftOpen=source.LeftOpen,CenterOpen=source.CenterOpen,RightOpen=source.RightOpen,EffectOcclusion=source.EffectOcclusion,
                MotionGrid=grid,MotionWidth=width,MotionHeight=height};
        }
        private static NavigationFrame ParallaxScene(int travel) {
            var frame=GridScene(0,0);int width=frame.MotionWidth,height=frame.MotionHeight;
            for(int y=0;y<height;y++)for(int x=0;x<width;x++) {
                double xx=x+(x<width/2?-1:1)*travel*4;
                double value=120+42*Math.Sin(xx*.31)+35*Math.Cos(y*.37)+27*Math.Sin(xx*.17+y*.51);
                frame.MotionGrid[y*width+x]=(byte)Math.Max(0,Math.Min(255,value));
            }
            Array.Copy(frame.MotionGrid,width*20+10,frame.SceneSample,0,frame.SceneSample.Length);
            frame.GroundMeasured=true;frame.GroundConfidence=.85;frame.CenterOpen=.8;
            return frame;
        }
        private static void FrozenExitChecks(NavigationFrame frame,Action<bool,string> assert,string label) {
            var planner=new NavigationPlanner();NavigationPlan plan=null;
            int failedForwardFrames=0,backs=0,sides=0,turns=0,stops=0,firstSide=0,heldSide=0;
            bool alternate=false,directionHeld=true;
            for(int i=0;i<=900;i++) {
                bool alreadyFailed=planner.FailedExitCount>0;
                plan=planner.Step(frame,i*.2,true,0);
                if(!alreadyFailed)continue;
                if(plan.Forward)failedForwardFrames++;
                if(planner.RecoveryStartedThisStep)heldSide=0;
                if(plan.Backward)backs++;
                if(plan.Strafe!=0){sides++;heldSide=plan.Strafe;if(firstSide==0)firstSide=plan.Strafe;else alternate|=firstSide!=plan.Strafe;}
                if(plan.SteeringSpeed!=0){turns++;directionHeld&=heldSide==Math.Sign(plan.SteeringSpeed);}
                if(plan.StationaryObservation)stops++;
            }
            assert(planner.StuckDetected && planner.FailedExitCount==1 && failedForwardFrames==0,label+"：无位移出口被记住，高Open不再反复授权向同一石台前进");
            assert(backs>15 && sides>15 && turns>15 && stops>100 && planner.EscalatedRecoveryCount>=4,label+"：180秒回放继续有间隔地后退、侧移、改向和检查，不永久站桩");
            assert(alternate && directionHeld,label+"：每轮保持侧移与转向一致，整轮失败后再换侧，避免逐帧左右抖动");
            int memory=planner.FailedExitCount;planner.Reset();plan=planner.Step(frame,180.2,true,0);
            assert(!plan.Forward && planner.FailedExitCount==memory,label+"：重选目标保留失败记忆");
            bool jitterForward=false;
            for(int i=902;i<=1075;i++) {
                var jitter=ShiftGrid(frame,i%5-2,i%3-1);
                for(int j=0;j<jitter.MotionGrid.Length;j++)jitter.MotionGrid[j]=(byte)Math.Min(255,jitter.MotionGrid[j]+i%2);
                plan=planner.Step(jitter,i*.2,true,0);jitterForward|=plan.Forward;
            }
            assert(!jitterForward && planner.FailedExitCount==memory,label+"：小幅镜头晃动和亮度变化不会把同一失败出口包装成新路");
            plan=planner.Step(frame,218,true,0);
            assert(plan.StationaryObservation && !plan.Forward && !plan.Backward && plan.Strafe==0 && plan.SteeringSpeed==0,label+"：视觉延迟仍立即停步检查，不跳过升级动作时限");
            planner.ClearHistory();assert(planner.FailedExitCount==0 && planner.EscalatedRecoveryCount==0,label+"：新会话显式清除旧位置记忆");
        }
        private static void InterruptedWalkChecks(Action<bool,string> assert) {
            var planner=new NavigationPlanner();var frame=GridScene(0,0);NavigationPlan plan=null;
            frame.GroundMeasured=true;frame.GroundConfidence=.85;frame.CenterOpen=.9;
            double now=0;
            for(int i=0;i<8;i++){plan=planner.Step(frame,now,true,0);now+=.35;}
            double debt=planner.InterruptedWalkNoProgressSeconds;
            assert(planner.RecoveryCount==0 && debt>2 && debt<2.8,"短探索段未满连续阈值时保留已观察到的无位移前行时间");
            for(int i=0;i<4;i++){plan=planner.Step(frame,now,false,i%2==0?160:0);now+=.35;}
            assert(Math.Abs(planner.InterruptedWalkNoProgressSeconds-debt)<.001,"停步和小幅扫视不增加无位移前行时间，也不抹掉同一视野的已有证据");
            planner.Reset();
            assert(Math.Abs(planner.InterruptedWalkNoProgressSeconds-debt)<.001,"候选观察/交互等普通Reset保留有时限的同位置短走证据");
            for(int i=0;i<8;i++){plan=planner.Step(frame,now,true,0);now+=.35;if(planner.RecoveryCount>0)break;}
            assert(planner.RecoveryCount==1 && plan.Backward && now<8,"两个均不到三秒的无位移前行段累计后触发后退，不能靠短暂停留无限清零");
            assert(planner.InterruptedWalkNoProgressSeconds==0,"真正启动脱困后清除本次短走累计，避免一轮动作重复触发");
            bool side=false,turn=false;
            for(int i=0;i<30;i++){plan=planner.Step(frame,now,true,0);now+=.2;side|=plan.Strafe!=0;turn|=plan.SteeringSpeed!=0;}
            assert(side && turn,"跨短走段触发的脱困同样执行有限侧移和改向");

            planner=new NavigationPlanner();now=0;
            for(int i=0;i<8;i++){planner.Step(frame,now,true,0);now+=.35;}
            for(int i=0;i<50;i++){plan=planner.Step(frame,now,false,0);now+=.35;}
            assert(planner.RecoveryCount==0 && planner.InterruptedWalkNoProgressSeconds==0,"主动停留不会累计成卡住，十二秒未再前行时旧短走证据过期");
            planner=new NavigationPlanner();
            for(int i=0;i<8;i++)planner.Step(frame,i*.35,true,0);
            plan=planner.Step(frame,4.5,true,0);
            assert(plan.StationaryObservation && planner.RecoveryCount==0 && planner.InterruptedWalkNoProgressSeconds<2.8,"长视觉间隔不能补算前进时间；保留旧证据但先停步重新观察");
            planner.ClearHistory();
            assert(planner.InterruptedWalkNoProgressSeconds==0 && planner.InterruptedWalkWindowSeconds==0,"死亡/传送/新会话的ClearHistory明确清空旧位置的短走累计");

            planner=new NavigationPlanner();
            for(int i=0;i<8;i++)planner.Step(frame,i*.35,true,0);
            var changed=GridScene(18,9);changed.GroundMeasured=true;changed.GroundConfidence=.85;changed.CenterOpen=.9;
            plan=planner.Step(changed,2.8,false,0);
            assert(planner.InterruptedWalkNoProgressSeconds==0,"真正换到新视野时不能把旧位置的失败累计带入新路线");
            planner=new NavigationPlanner();
            for(int i=0;i<8;i++)planner.Step(frame,i*.35,true,0);
            bool premature=false;
            for(int i=8;i<24;i++) {
                var moving=GridScene(0,(i-7)*2);moving.GroundMeasured=true;moving.GroundConfidence=.85;moving.CenterOpen=.9;
                plan=planner.Step(moving,i*.35,true,0);premature|=planner.RecoveryCount>0;
            }
            assert(!premature && planner.InterruptedWalkNoProgressSeconds==0,"已经获得真实位移的短行走不继承之前受阻时间");

            planner=new NavigationPlanner();
            for(int i=0;i<45;i++) {
                var moving=GridScene(0,i*2);moving.GroundMeasured=true;moving.GroundConfidence=.85;moving.CenterOpen=.9;
                planner.Step(moving,i*.1,true,0);
            }
            planner.Reset();now=5;
            for(int leg=0;leg<3 && planner.RecoveryCount==0;leg++) {
                for(int i=0;i<8;i++){plan=planner.Step(frame,now,true,0);now+=.35;if(planner.RecoveryCount>0)break;}
                if(planner.RecoveryCount>0)break;
                for(int i=0;i<3;i++){planner.Step(frame,now,false,0);now+=.35;}
            }
            assert(planner.RecoveryCount==1,"此前成功走过一段路也不能让后续同位置短走失败累计每帧被历史进展清空");
        }
        private static NavigationFrame AnimatedStatic(NavigationFrame source,int tick,bool globalBrightness) {
            var frame=ShiftGrid(source,0,0);int width=frame.MotionWidth,height=frame.MotionHeight;
            for(int y=0;y<height;y++)for(int x=0;x<width;x++) {
                int i=y*width+x;
                if(globalBrightness)frame.MotionGrid[i]=(byte)Math.Min(255,Math.Max(0,frame.MotionGrid[i]+(tick%2==0?8:-8)));
                else if(x>width*.61 && x<width*.85 && y>height*.34 && y<height*.70)
                    frame.MotionGrid[i]=(byte)((x*13+y*27+tick*61)%240);
            }
            return frame;
        }
        private static void BoundedObservationChecks(Action<bool,string> assert) {
            var blocked=GridScene(0,0);blocked.GroundMeasured=true;blocked.GroundConfidence=.85;blocked.CenterOpen=.1;blocked.CenterRisk=.8;blocked.Confidence=.8;
            var planner=new NavigationPlanner();NavigationPlan plan=null;double now=0;bool safeDelays=true;double retreat=-1;
            for(int i=0;i<15;i++) {
                double dt=i==0?0:i%2==0?1.2:.25;now+=dt;plan=planner.Step(blocked,now,true,0);
                if(dt>1)safeDelays&=plan.StationaryObservation&&!plan.Backward&&!plan.Forward&&plan.Strafe==0&&plan.SteeringSpeed==0;
                if(plan.Backward){retreat=now;break;}
            }
            assert(safeDelays && retreat>0 && retreat<4,"0.5.19间歇长帧立即停步，但同一阻挡的观察总预算不续期，可靠帧四秒内后退");
            plan=planner.Step(blocked,now+1.3,true,0);assert(plan.StationaryObservation && !plan.Backward,"后退途中长帧也停步，不让旧后退键无限保持");
            plan=planner.Step(blocked,now+1.55,true,0);assert(plan.Backward,"延迟后的可靠帧继续完成后退，不跳过后退直接走向原障碍");
            planner=new NavigationPlanner();now=0;planner.Step(blocked,now,true,0);bool anyInput=false;
            for(int i=0;i<4;i++){now+=1.3;plan=planner.Step(blocked,now,true,0);anyInput|=plan.Forward||plan.Backward||plan.Strafe!=0||plan.SteeringSpeed!=0;}
            assert(!anyInput && planner.RecoveryCount==0,"每帧都过期时保持停步，不为计数好看发出未观察支持的动作");
            plan=planner.Step(blocked,now+.25,true,0);assert(plan.Backward,"长帧停步后恢复正常采样时立即兑现已耗尽的观察预算");
            planner=new NavigationPlanner();now=0;retreat=-1;
            for(int leg=0;leg<8;leg++){for(int i=0;i<3;i++){plan=planner.Step(blocked,now,true,0);now+=.25;if(plan.Backward){retreat=now;break;}}if(retreat>0)break;planner.Reset();}
            assert(retreat>0 && retreat<4,"短暂寻敌Reset取消动作但不清掉同一堵墙的总观察预算");

            var clear=GridScene(0,0);clear.GroundMeasured=true;clear.GroundConfidence=.85;clear.CenterOpen=.9;
            foreach(bool global in new[]{false,true}) {
                planner=new NavigationPlanner();now=0;
                for(int i=0;i<24 && planner.RecoveryCount==0;i++){plan=planner.Step(AnimatedStatic(clear,i,global),now,true,0);now+=.25;}
                assert(planner.RecoveryCount==1 && now<=4,"局部动画或亮度闪动不等于实际前进，不得反复清除受阻时间："+global);
            }
            planner=new NavigationPlanner();now=0;
            for(int i=0;i<60;i++){planner.Step(AnimatedStatic(clear,i,false),now,false,0);now+=.2;}
            assert(planner.RecoveryCount==0 && planner.InterruptedWalkNoProgressSeconds==0,"没有前进输入时的动画变化或静止都不能制造无位移债务");
            planner=new NavigationPlanner();bool premature=false;
            for(int i=0;i<45;i++){plan=planner.Step(ParallaxScene(i),i*.2,true,0);premature|=planner.RecoveryCount>0;}
            assert(!premature,"双侧背景存在不同方向的可配准视差时继续确认真实前行，不能把大残差一律当卡住");
            planner=new NavigationPlanner();for(int i=0;i<60;i++)planner.Step(AnimatedStatic(GridScene(0,i*2),i,false),i*.2,true,0);
            assert(planner.RecoveryCount==0,"真实连续前进叠加局部动画仍可行走，稳健配准不抹掉整片地面的移动");
            planner=new NavigationPlanner();
            for(int i=0;i<30;i++){var moving=GridScene(0,i*6);moving.GroundMeasured=true;moving.GroundConfidence=.85;moving.CenterOpen=.9;planner.Step(moving,i*.4,true,0);}
            assert(planner.RecoveryCount==0,"较慢采样下单帧较大的连续地面位移仍能由双侧局部匹配确认，不误判快速前行受阻");

            string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","samples"));
            foreach(string name in new[]{"navigation-step-0519","navigation-step-search-0519","navigation-wall-0519"}) {
                string path=Path.Combine(root,name+".png");if(!File.Exists(path))continue;
                using(var image=new Bitmap(path)) {
                    var frame=NavigationVision.Read(new Pixels(image));planner=new NavigationPlanner();now=0;retreat=-1;
                    // Source pixels are real; frame repetition, animated patch and
                    // short-walk timing below are an explicit synthetic replay.
                    for(int leg=0;leg<4 && retreat<0;leg++) {
                        for(int i=0;i<9;i++){plan=planner.Step(AnimatedStatic(frame,i+leg*9,false),now,true,0);now+=.3;if(plan.Backward){retreat=now;break;}}
                        if(retreat>=0)break;
                        for(int i=0;i<3;i++){planner.Step(frame,now,false,0);now+=.3;}
                        planner.Reset();
                    }
                    assert(retreat>0 && retreat<8,"本轮台阶/木墙真实图+合成短走动画回放八秒内后退："+name);
                }
            }
        }
        internal static void Run(Action<bool,string> assert) {
            TerrainPassageChecks.Run(assert);
            InterruptedWalkChecks(assert);
            BoundedObservationChecks(assert);
            var planner=new NavigationPlanner();var scene=Scene(80);
            NavigationPlan plan=null;
            for(int i=0;i<35;i++)plan=planner.Step(scene,i*.1,false,0);
            assert(!plan.Active && planner.RecoveryCount==0,"停止观察的静止画面不触发脱困");
            planner.Reset();
            for(int i=0;i<9;i++)plan=planner.Step(scene,i*.1,true,0);
            assert(!plan.Active,"短暂前行且画面不变不会过早判为卡住");
            for(int i=9;i<=31;i++)plan=planner.Step(scene,i*.1,true,0);
            assert(plan.Active && plan.Backward && planner.RecoveryCount==1,"连续前进多帧约三秒无位移才后退脱困");
            bool sawSide=false,sawTurn=false,sawLeave=false,sawStop=false;
            for(int i=32;i<=90;i++) {
                plan=planner.Step(scene,i*.1,true,0);
                sawSide|=plan.Active && plan.Strafe!=0 && !plan.Backward;
                sawTurn|=plan.Active && Math.Abs(plan.SteeringSpeed)>0 && plan.Strafe==0;
                sawLeave|=plan.Active && plan.Forward;
                sawStop|=plan.Active && !planner.Recovering && !plan.Forward;
            }
            assert(sawSide,"后退后采用横移避开障碍");
            assert(sawTurn,"横移后转向重新选路");
            assert(sawLeave,"换向后继续走离受阻位置，避免立刻再追同一处");
            assert(sawStop && planner.SuppressCandidatesUntil<=9,"脱困结束停下观察，整体候选冷却有界");
            planner=new NavigationPlanner();
            for(int i=0;i<45;i++)plan=planner.Step(Scene((byte)(50+i)),i*.1,true,0);
            assert(planner.RecoveryCount==0,"逐帧变化较小但累积前进明显时不判卡住");
            planner=new NavigationPlanner();
            for(int i=0;i<45;i++)plan=planner.Step(scene,i*.1,true,300);
            assert(planner.RecoveryCount==0,"持续转镜头期间不凭场景差异判卡住");
            planner=new NavigationPlanner();
            for(int i=0;i<=32;i++)plan=planner.Step(Scene((byte)(80+i%3)),i*.1,true,i%2==0?130:-130);
            assert(planner.RecoveryCount==1,"持续前进时允许轻微亮度晃动及小幅转向，仍能识别停滞");
            planner=new NavigationPlanner();
            for(int i=0;i<=32;i++)plan=planner.Step(GridScene(i,i%10<5?0:1),i*.1,true,160);
            assert(planner.RecoveryCount==1 && planner.Recovering,"剔除镜头横转与轻微上下晃动后，背景无实际进展仍触发脱困");
            planner=new NavigationPlanner();
            for(int i=0;i<60;i++)plan=planner.Step(GridScene(i,i%10<5?0:1),i*.1,false,160);
            assert(planner.RecoveryCount==0,"单纯原地扫视未请求前进时不触发脱困");
            planner=new NavigationPlanner();
            for(int i=0;i<60;i++)plan=planner.Step(GridScene(0,i/3),i*.1,true,0);
            assert(planner.RecoveryCount==0,"正常前行的地面逐渐位移不会被小帧差误判为停滞");
            planner=new NavigationPlanner();
            for(int i=0;i<60;i++)plan=planner.Step(GridScene(i/3,0),i*.1,true,0);
            assert(planner.RecoveryCount==0,"未转镜头时持续横向背景位移也算真实变化，不错误补偿掉");
            planner=new NavigationPlanner();
            for(int i=0;i<60;i++)plan=planner.Step(GridScene(i,i/3),i*.1,true,160);
            assert(planner.RecoveryCount==0,"一边正常行走一边转镜头仍能确认前进变化");
            planner=new NavigationPlanner();double firstDuration=0,firstSuppression=0;bool emitted=false;
            for(int i=0;i<120;i++) {
                plan=planner.Step(scene,i*.1,true,0);
                if(planner.RecoveryStartedThisStep && planner.RecoveryCount==1){emitted=true;firstDuration=planner.RecoveryDuration;firstSuppression=planner.SuppressCandidatesUntil;}
                if(planner.RecoveryCount>=2)break;
            }
            assert(emitted && planner.RecoveryCount==2 && planner.RecoveryLevel==2 && planner.RecoveryDuration>firstDuration,"短时间再次撞墙会升级并延长后退、横移、转向和离开动作");
            assert(planner.SuppressCandidatesUntil==firstSuppression,"同一受阻过程不会反复续期整体候选冷却");
            planner=new NavigationPlanner();var plain=Scene(80);plain.SceneTexture=.1;
            for(int i=0;i<45;i++)plan=planner.Step(plain,i*.1,true,0);
            assert(planner.RecoveryCount==0,"缺乏纹理的画面不会误判卡住");
            planner=new NavigationPlanner();
            for(int i=0;i<23;i++)plan=planner.Step(scene,i*.1,true,0);
            plan=planner.Step(scene,10,true,0);
            assert(planner.RecoveryCount==0 && plan.Active && !plan.Forward && plan.StationaryObservation,"观察记录中断后清除连续卡住计时并先停步检查");
            var blocked=Scene(80);blocked.CenterRisk=.95;blocked.LeftRisk=.1;blocked.RightRisk=.85;blocked.Confidence=.9;
            planner=new NavigationPlanner();plan=planner.Step(blocked,0,true,0);
            assert(!plan.Active,"单帧疑似遮挡不会立刻抢转向");
            for(int i=1;i<=7;i++)plan=planner.Step(blocked,i*.1,true,0);
            assert(plan.Active && !plan.Forward && plan.SteeringSpeed<0,"前方遮挡连续确认后停下并转向更开阔的左侧");
            blocked.LeftRisk=.9;blocked.RightRisk=.1;
            bool directionHeld=true;
            for(int i=8;i<=15;i++){plan=planner.Step(blocked,i*.1,true,0);directionHeld&=plan.SteeringSpeed<=0;}
            assert(directionHeld,"绕行中允许停稳检查，但左右风险抖动不会立刻反向");
            for(int i=16;i<=23;i++)plan=planner.Step(blocked,i*.1,true,0);
            assert(planner.Recovering && plan.Backward,"持续被挡的绕行达到时限后改为后退，避免无限旋转");
            var uncertain=Scene(80);uncertain.GroundMeasured=true;uncertain.GroundConfidence=.1;
            planner=new NavigationPlanner();plan=planner.Step(uncertain,0,true,500);
            assert(plan.Active && !plan.Forward && plan.StationaryObservation,"风险为零但没有地面通行证据时先停步，带转向的前进也不例外");
            bool blindForward=false,flipped=false;int firstTurn=0;
            for(int i=1;i<=230;i++) {
                uncertain.LeftRisk=i%2==0?.2:.3;uncertain.RightRisk=i%2==0?.3:.2;
                plan=planner.Step(uncertain,i*.1,true,0);blindForward|=plan.Forward;
                int direction=Math.Sign(plan.SteeringSpeed);
                if(direction!=0){if(firstTurn==0)firstTurn=direction;else flipped|=direction!=firstTurn;}
            }
            assert(!blindForward && planner.RecoveryCount>=2 && planner.RecoveryLevel>=2,"转向后始终没有通路证据时不会盲目前行，会升级退出角落");
            assert(flipped && firstTurn!=0,"第一次失败后有限尝试另一侧，不能反复沿用失效方向");
            int rememberedDirection=planner.EscapeDirection;double rememberedUntil=planner.DirectionHoldUntil;
            planner.Reset();plan=planner.Step(uncertain,24,true,0);
            assert(planner.EscapeDirection==rememberedDirection && planner.DirectionHoldUntil>=rememberedUntil,"寻敌或交互中断Reset取消动作但保留短期失败方向记忆");
            for(int i=241;i<=280;i++)plan=planner.Step(uncertain,i*.1,true,0);
            assert(planner.RecoveryLevel>=2 && planner.UnresolvedRecoveryCycles<=3,"短暂中断不重置未解决次数，脱困尝试总数仍有界");
            int recoveryCount=planner.RecoveryCount;plan=planner.Step(uncertain,40,true,0);
            assert(plan.StationaryObservation && !plan.Forward && !plan.Backward && plan.Strafe==0 && planner.RecoveryCount==recoveryCount && planner.Recovering,"长视觉帧不能跳过整个脱困动作后直接向未知前方走");
            planner.ClearHistory();assert(planner.DirectionHoldUntil==0 && planner.SuppressCandidatesUntil==0 && !planner.Recovering && planner.RecoveryLevel==0,"传送或重开会话可显式清除旧地形历史与候选冷却");

            // Regression: the final 0.5.8 run repeated 56 recoveries while a
            // usable left shoulder lost to the held right escape direction.
            planner=new NavigationPlanner();bool sawAlternate=false;int initialDirection=0;double stalledTurns=0;bool unknownWalk=false;
            for(int i=0;i<=1500;i++) {
                plan=planner.Step(uncertain,i*.1,true,0);
                if(plan.SteeringSpeed!=0){int direction=Math.Sign(plan.SteeringSpeed);if(initialDirection==0)initialDirection=direction;else sawAlternate|=direction!=initialDirection;}
                if(i>400 && plan.SteeringSpeed!=0)stalledTurns+=.1;
                unknownWalk|=plan.Forward;
            }
            assert(planner.StuckDetected && planner.StuckCount==1 && planner.RecoveryCount==3 && planner.UnresolvedRecoveryCycles==3,"持续未知地形最多三轮脱困，随后明确报告局部脱困失败而非无限循环");
            assert(sawAlternate && stalledTurns>0 && stalledTurns<12 && !unknownWalk && !plan.Backward && plan.Strafe==0,"受困后大部分时间停稳索敌，间隔有限扫视新方向；没有地面证据不会盲走");
            assert(planner.RecoveryEpisodeSeconds>140 && planner.SuppressCandidatesUntil==0,"跨子阶段保留整段停滞时长且不永久屏蔽新候选");
            planner.Reset();plan=planner.Step(uncertain,150.1,true,0,true);
            assert(planner.StuckDetected && planner.RecoveryCount==3 && plan.StationaryObservation,"战斗或目标变化的普通Reset不清除尚未解决的局部停滞");
            var moderateLeft=Scene(80);moderateLeft.GroundMeasured=true;moderateLeft.GroundConfidence=.85;
            moderateLeft.LeftOpen=.5535;moderateLeft.LeftRisk=.13;moderateLeft.RightOpen=0;moderateLeft.RightRisk=.9;
            assert(moderateLeft.ClearerSide()==-1,"实测0.5535左侧通路优于右侧0.9风险，不再要求0.65才承认左侧");
            var jitter=Scene(80);jitter.GroundMeasured=true;jitter.GroundConfidence=.85;jitter.LeftOpen=.50;jitter.RightOpen=.46;
            assert(jitter.ClearerSide()==0,"近似相同的左右开阔度不会覆盖已承诺方向");
            // A suddenly clear corridor permits one bounded real-motion trial.
            var stationaryClear=Scene(80);stationaryClear.GroundMeasured=true;stationaryClear.GroundConfidence=.85;stationaryClear.CenterOpen=.8;
            bool tried=false;for(int i=1502;i<=1600;i++){plan=planner.Step(stationaryClear,i*.1,true,0);tried|=plan.Forward;}
            assert(tried && planner.StuckDetected && planner.FailedExitCount==1 && planner.EscalatedRecoveryCount>0,"通路恢复可短程试探，但画面无位移后记住失败出口并后退改道，不伪报脱困");
            bool clearedWithTravel=false;
            for(int i=1601;i<=1700;i++) {
                var movingClear=GridScene(0,(i-1601)*2);movingClear.GroundMeasured=true;movingClear.GroundConfidence=.85;movingClear.CenterOpen=.8;
                plan=planner.Step(movingClear,i*.1,true,0);
                if(!planner.StuckDetected){clearedWithTravel=planner.UnresolvedRecoveryCycles==0 && planner.RecoveryEpisodeSeconds==0;break;}
            }
            assert(clearedWithTravel,"停滞后画面改变且连续确认真实前进位移，解除告警并恢复常规导航");
            planner.ClearHistory();assert(!planner.StuckDetected && planner.UnresolvedRecoveryCycles==0 && planner.RecoveryEpisodeSeconds==0,"明确重置地形历史同时清除局部停滞告警");
            planner=new NavigationPlanner();
            for(int i=0;i<=900;i++) {
                var flickering=Scene(80);flickering.GroundMeasured=true;flickering.GroundConfidence=.85;
                flickering.CenterOpen=i>=25 && i%12<8?.8:.1;
                plan=planner.Step(flickering,i*.1,true,0);
            }
            assert(planner.StuckDetected && planner.UnresolvedRecoveryCycles==3 && planner.RecoveryCount<10,"前路时明时暗反复重置检查/离开子阶段时，三轮后转为有间隔的失败出口改道");
            bool creditedParallax=false,largeResidual=false;
            for(int i=901;i<=1000;i++) {
                plan=planner.Step(ParallaxScene(i-901),i*.1,true,0);largeResidual|=planner.LastMotion>=5;
                if(!planner.StuckDetected){creditedParallax=planner.UnresolvedRecoveryCycles==0;break;}
            }
            assert(largeResidual && creditedParallax,"近远景视差无法用单一平移拟合时，连续直行的清晰通路变化仍能解除停滞");

            // 0.5.9 regression: partial floor visibility was treated as a wall
            // despite a zero center obstruction score and an open shoulder.
            planner=new NavigationPlanner();double partialWalk=0;bool partialStall=false;
            for(int i=0;i<=600;i++) {
                var partial=GridScene(0,i*2);partial.GroundMeasured=true;partial.GroundConfidence=.85;
                partial.CenterOpen=.39;partial.LeftOpen=1;partial.RightOpen=.05;partial.RightRisk=.9;
                plan=planner.Step(partial,i*.1,true,0);
                if(plan.Forward)partialWalk+=.1;partialStall|=planner.StuckDetected;
            }
            assert(partialWalk>55 && !partialStall && planner.RecoveryCount==0,"部分中心地面与开阔侧路下真实持续位移不会被0.52硬阈值冻结");
            planner=new NavigationPlanner();double fallbackWalk=0;
            for(int i=0;i<=600;i++) {
                var partial=Scene(80);partial.GroundMeasured=true;partial.GroundConfidence=.85;
                partial.CenterOpen=.39;partial.LeftOpen=1;
                for(int j=0;j<partial.SceneSample.Length;j++)partial.SceneSample[j]=(byte)(50+(i+j)%140);
                plan=planner.Step(partial,i*.1,true,0);if(plan.Forward)fallbackWalk+=.1;
            }
            assert(fallbackWalk>55 && planner.RecoveryCount==0,"无运动网格的慢速累计变化按完整观测窗口计进展，不低估成最后一帧并不断耗尽短探预算");
            var partialFrozen=GridScene(0,0);partialFrozen.GroundMeasured=true;partialFrozen.GroundConfidence=.85;
            partialFrozen.CenterOpen=.39;partialFrozen.LeftOpen=1;
            planner=new NavigationPlanner();bool stoppedPartial=false;double firstWalk=0;
            for(int i=0;i<=20;i++) {
                plan=planner.Step(partialFrozen,i*.1,true,0);
                if(plan.Forward && !stoppedPartial)firstWalk+=.1;
                if(i>0 && !plan.Forward)stoppedPartial=true;
            }
            assert(stoppedPartial && firstWalk<=1.3,"部分地面短探没有画面位移时约1.2秒即停止，不能因低风险一直顶墙");
            var dangerous=GridScene(0,0);dangerous.GroundMeasured=true;dangerous.GroundConfidence=.85;
            dangerous.CenterOpen=.4;dangerous.LeftOpen=1;dangerous.CenterRisk=.7;dangerous.Confidence=.9;
            planner=new NavigationPlanner();plan=planner.Step(dangerous,0,true,0);
            assert(!dangerous.CautiousPassage && !plan.Forward,"明确实体挡在前方时即使侧面开阔也不授权部分地面短探");
            dangerous.CenterRisk=0;dangerous.EffectOcclusion=.2;planner=new NavigationPlanner();plan=planner.Step(dangerous,0,true,0);
            assert(!dangerous.CautiousPassage && !plan.Forward,"白光遮挡地面不能作为试走证据");

            // 0.5.10 regression: a rock top looked open, so each retry timer
            // renewed W into the very same failed exit without changing route.
            planner=new NavigationPlanner();
            for(int i=0;i<=800;i++)plan=planner.Step(uncertain,i*.1,true,0);
            double repeatedProbeTime=0;int probeStarts=0;bool wasForward=false;
            double escapeBack=0,escapeSide=0,escapeTurn=0,escapeStop=0;int firstEscapeSide=0;bool alternateEscape=false;
            for(int i=801;i<=1300;i++) {
                plan=planner.Step(stationaryClear,i*.1,true,0);
                if(plan.Forward){repeatedProbeTime+=.1;if(!wasForward)probeStarts++;}wasForward=plan.Forward;
                if(plan.Backward)escapeBack+=.1;
                if(plan.Strafe!=0){escapeSide+=.1;if(firstEscapeSide==0)firstEscapeSide=plan.Strafe;else alternateEscape|=plan.Strafe!=firstEscapeSide;}
                if(plan.SteeringSpeed!=0)escapeTurn+=.1;
                if(plan.StationaryObservation)escapeStop+=.1;
            }
            assert(probeStarts==1 && repeatedProbeTime<=1.4 && planner.StuckDetected && planner.FailedExitCount==1,"受困后同一静态出口只短试一次，评分仍然开阔也不能周期性重复顶墙");
            assert(escapeBack>3 && escapeSide>3 && escapeTurn>3 && escapeStop>15 && planner.EscalatedRecoveryCount>=3 && alternateEscape,"失败后先后退侧移改向；连续无位移会加大并换侧，保留停稳间隔但不永久站桩");
            planner.Reset();plan=planner.Step(stationaryClear,130.1,true,0);
            assert(planner.FailedExitCount==1 && !plan.Forward,"普通目标切换不会遗忘刚刚无位移的出口并重新冲墙");
            bool escapedAfterRetries=false;
            for(int i=1301;i<=1450;i++) {
                var arrived=GridScene(0,(i-1301)*2);arrived.GroundMeasured=true;arrived.GroundConfidence=.85;arrived.CenterOpen=.8;
                plan=planner.Step(arrived,i*.1,true,0);escapedAfterRetries|=!planner.StuckDetected;
            }
            assert(escapedAfterRetries,"多次失败后真正走出仍清除受困，不能因曾用完试走次数永久待机");
            assert(planner.FailedExitCount==0 && planner.EscalatedRecoveryCount==0,"实际持续进展清除失败视野，后续探索不携带旧地点惩罚");

            planner=new NavigationPlanner();bool settledBeforeLeave=false,checkedLeave=false;double leaveAt=0;
            for(int i=0;i<=100;i++) {
                plan=planner.Step(scene,i*.1,true,0);
                if(planner.Recovering && plan.StationaryObservation)settledBeforeLeave=true;
                if(planner.Recovering && plan.Forward){checkedLeave=settledBeforeLeave;leaveAt=i*.1;break;}
            }
            assert(checkedLeave,"脱困后必须有停稳验证阶段才能重新向前走");
            var suddenlyBlocked=Scene(80);suddenlyBlocked.GroundMeasured=true;suddenlyBlocked.GroundConfidence=.9;suddenlyBlocked.CenterRisk=.9;
            plan=planner.Step(suddenlyBlocked,leaveAt+.1,true,0);
            assert(!plan.Forward,"离开阶段新出现遮挡立即停止前进重新检查");

            var solid=Scene(80);solid.GroundMeasured=true;solid.GroundConfidence=.85;solid.CenterRisk=.9;solid.Confidence=.9;
            planner=new NavigationPlanner();plan=planner.Step(solid,0,true,0,true);
            assert(plan.StationaryObservation && plan.SteeringSpeed==0 && planner.DirectionHoldUntil==0,"战斗单帧实体线索只停步，不立即偏转或写入失败方向");
            plan=planner.Step(scene,.2,true,0,true);
            assert(plan.StationaryObservation && plan.SteeringSpeed==0 && !planner.Avoiding && planner.DirectionHoldUntil==0,"短暂障碍消失取消避障且不留下方向偏置");
            plan=planner.Step(scene,.3,true,0,true);
            assert(!plan.Active && plan.Forward,"暂态结束后恢复原战斗前进请求");
            planner=new NavigationPlanner();bool prematureTurn=false;
            for(int i=0;i<6;i++){plan=planner.Step(solid,i*.1,true,0,true);prematureTurn|=plan.SteeringSpeed!=0;}
            plan=planner.Step(solid,.7,true,0,true);
            assert(!prematureTurn && plan.SteeringSpeed!=0 && !plan.Forward,"明确实体持续约0.6秒才接管战斗转向");
            plan=planner.Step(solid,3,true,0,true);
            assert(plan.StationaryObservation && !plan.Forward && !plan.Backward && plan.SteeringSpeed==0,"长视觉帧当帧仍释放动作并停步，不能盲目延续旧输入");
            plan=planner.Step(solid,3.4,true,0,true);
            assert(plan.Backward && planner.RecoveryCount==1,"下一可靠帧仍确认同一实体遮挡时兑现总观察预算，长帧不能使避障无限重新计时");

            var modelOccluded=Scene(120);modelOccluded.GroundMeasured=true;modelOccluded.GroundConfidence=.85;
            modelOccluded.CenterRisk=.10;modelOccluded.CenterOpen=.24;modelOccluded.LeftOpen=.78;modelOccluded.RightOpen=.9;
            planner=new NavigationPlanner();bool validationObserved=false,combatLeave=false;
            for(int i=0;i<95;i++) {
                plan=planner.Step(i<30?solid:modelOccluded,i*.1,true,0,true);
                validationObserved|=planner.Recovering && plan.StationaryObservation;
                if(planner.Recovering && plan.Forward){combatLeave=validationObserved;break;}
            }
            assert(combatLeave,"战斗脱困后视野确实改变且侧面地面开阔时，大模型遮挡中心不会导致无限后退转圈");
            planner=new NavigationPlanner();bool occlusionBlindLeave=false;
            for(int i=0;i<95;i++) {
                plan=planner.Step(modelOccluded,i*.1,true,0,true);
                if(planner.Recovering && plan.Forward)occlusionBlindLeave=true;
            }
            assert(planner.RecoveryCount>0 && !occlusionBlindLeave,"大模型遮挡且画面完全没变化仍由无进展兜底，不能假定脱困成功");
            var flash=Scene(120);flash.GroundMeasured=true;flash.GroundConfidence=.85;flash.CenterOpen=.24;
            flash.LeftOpen=.9;flash.RightOpen=.9;flash.EffectOcclusion=.3;
            planner=new NavigationPlanner();bool flashBlindLeave=false;
            for(int i=0;i<95;i++){plan=planner.Step(i<30?solid:flash,i*.1,true,0,true);flashBlindLeave|=planner.Recovering && plan.Forward;}
            assert(!flashBlindLeave,"白色技能特效遮住前路时不能仅凭场景变化批准脱困前行");
            using(var bitmap=new Bitmap(960,540)) {
                using(var g=Graphics.FromImage(bitmap)) {
                    g.Clear(Color.FromArgb(145,150,155));
                    g.FillRectangle(Brushes.Black,410,165,140,170);
                }
                var obstruction=NavigationVision.Read(new Pixels(bitmap));
                assert(obstruction.CenterRisk>.66 && obstruction.CenterRisk>obstruction.LeftRisk+.2,"大块竖直深色障碍给出较高正前方风险");
                using(var g=Graphics.FromImage(bitmap))g.Clear(Color.FromArgb(45,45,45));
                var darkness=NavigationVision.Read(new Pixels(bitmap));
                assert(darkness.CenterRisk<.3,"均匀暗地面不会仅凭颜色当作墙");
                assert(!darkness.ForwardClear && darkness.GroundConfidence<.35,"均匀无纹理画面没有墙证据也不能被当成已确认通路");
            }
            string sampleRoot=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","samples"));
            var gridFrozen=GridScene(0,0);gridFrozen.GroundMeasured=true;gridFrozen.GroundConfidence=.85;gridFrozen.CenterOpen=.91;
            FrozenExitChecks(gridFrozen,assert,"模拟开阔评分但实际受阻");
            string rockEvidence=Path.Combine(sampleRoot,"..","diagnostics","navigation-sample-edge","final.png");
            if(!File.Exists(rockEvidence))rockEvidence=Path.Combine(sampleRoot,"..","staging","0.5.11","diagnostics","navigation-sample-edge","final.png");
            if(File.Exists(rockEvidence))using(var source=new Bitmap(rockEvidence)) {
                var rock=NavigationVision.Read(new Pixels(source));
                // Saved PNG includes diagnostic outlines; its re-read score is
                // not identical to the original unannotated status score (.913).
                assert(rock.ForwardClear && rock.CenterOpen>.6 && rock.CenterRisk<.1,"真实0.5.10石台末帧复现：地面评分仍会误认为开阔，不能用该评分否定实际无位移");
                FrozenExitChecks(rock,assert,"真实0.5.10石台冻结画面");
            }
            foreach(var name in new[]{"field-unlocked.png","layout.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path))using(var cropped=source.Clone(new Rectangle(0,31,source.Width,source.Height-31),source.PixelFormat)) {
                    var nav=NavigationVision.Read(new Pixels(cropped));
                    assert(nav.CenterRisk<.66,"实景开阔前路不误触发建筑避障："+name);
                    assert(nav.ForwardClear && nav.CenterOpen>=.52,"实景开阔地面具有正向通行证据："+name);
                }
            }
            foreach(var name in new[]{"navigation-tree-blocked.png","navigation-shell-blocked.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path)) {
                    var nav=NavigationVision.Read(new Pixels(source));
                    assert(nav.CenterRisk>=.56 && !nav.ForwardClear,"实战树干或大型实体前方不再被当作风险为零的开阔路："+name);
                    planner=new NavigationPlanner();plan=planner.Step(nav,0,true,0);
                    assert(!plan.Forward && plan.StationaryObservation,"实景明显遮挡立即停止前行并观察："+name);
                }
            }
            foreach(var name in new[]{"field056-event-navigation.png","field056-event-search-leg.png","field056-event-named-enemy.png","field056-latest.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path)) {
                    var nav=NavigationVision.Read(new Pixels(source));
                    assert(nav.CenterRisk>=.56 && !nav.ForwardClear,"独立留出实景的石块/墙体也能阻止盲目前进："+name);
                    planner=new NavigationPlanner();bool turned=false;
                    for(int i=0;i<=8;i++){plan=planner.Step(nav,i*.1,true,0,true);turned|=plan.SteeringSpeed!=0;}
                    assert(turned && planner.Avoiding && !plan.Forward,"真实墙持续存在时战斗上下文也会转向避障："+name);
                }
            }
            foreach(var name in new[]{"combat-regression.png","monster-names-960.png","transform-ready-051.png","transform-new-icon-056.png"}) {
                string path=Path.Combine(sampleRoot,name);if(!File.Exists(path))continue;
                using(var source=new Bitmap(path))using(var cropped=source.Clone(new Rectangle(0,source.Width>1500?31:0,source.Width,source.Height-(source.Width>1500?31:0)),source.PixelFormat)) {
                    var nav=NavigationVision.Read(new Pixels(cropped));
                    assert(!nav.SolidObstacle,"木道/技能白光/前景模型不当作明确正前方墙体："+name);
                    planner=new NavigationPlanner();bool incorrectlyDiverted=false;
                    for(int i=0;i<=8;i++){plan=planner.Step(nav,i*.1,true,0,true);incorrectlyDiverted|=plan.Active || plan.SteeringSpeed!=0;}
                    assert(!incorrectlyDiverted && planner.RecoveryCount==0,"战斗0.8秒观察不因自身特效或模型遮挡而抢走转向："+name);
                    if(name=="transform-new-icon-056.png")assert(nav.ForwardClear,"相邻木道与雪地采用不同地面参考，木道路面保持通行");
                    if(name=="combat-regression.png")assert(nav.EffectOcclusion>.12 && nav.PassageEvidence=="bright-effect-occludes-ground","技能白光明确记为视野遮挡，不虚报已确认通路");
                }
            }
            string evidence=Path.GetFullPath(Path.Combine(sampleRoot,"..","runtime","monitor-evidence","fixture-session-b","event-navigation.png"));
            if(File.Exists(evidence))using(var source=new Bitmap(evidence)) {
                var coral=NavigationVision.Read(new Pixels(source));planner=new NavigationPlanner();
                for(int i=0;i<=32;i++)plan=planner.Step(coral,i*.1,true,130);
                assert(planner.RecoveryCount==1,"实景珊瑚受阻截图保持不变并请求前进时可触发脱困");
                planner=new NavigationPlanner();
                for(int i=0;i<=32;i++)plan=planner.Step(ShiftGrid(coral,i%12<6?i%6:6-i%6,i%10<5?0:1),i*.1,true,160);
                assert(planner.RecoveryCount==1,"实景珊瑚截图网格模拟镜头晃动后仍识别无前进进展");
            }
        }
#if NAVIGATION_CHECKS
        private static int Main() {
            try {
                int count=0;Run((value,label)=>{if(!value)throw new Exception(label);count++;});
                Console.WriteLine(count+" navigation checks passed.");
                string root=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","samples"));
                foreach(var name in new[]{"field-unlocked.png","layout.png"})using(var source=new Bitmap(Path.Combine(root,name)))using(var cropped=source.Clone(new Rectangle(0,31,source.Width,source.Height-31),source.PixelFormat)) {
                    var nav=NavigationVision.Read(new Pixels(cropped));
                    Console.WriteLine(name+" left="+nav.LeftRisk.ToString("0.000")+" center="+nav.CenterRisk.ToString("0.000")+" right="+nav.RightRisk.ToString("0.000")+" confidence="+nav.Confidence.ToString("0.000")+" texture="+nav.SceneTexture.ToString("0.000"));
                }
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
#endif
    }
}
