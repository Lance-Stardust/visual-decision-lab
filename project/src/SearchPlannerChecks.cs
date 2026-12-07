using System;
using System.Collections.Generic;

namespace QijieFarm {
    internal static class SearchPlannerChecks {
        internal static void Run(Action<bool,string> assert) {
            var open=new NavigationFrame{LeftRisk=.1,CenterRisk=.1,RightRisk=.1,Confidence=.8};
            var planner=new SearchPlanner(72);var second=new SearchPlanner(72);var different=new SearchPlanner(73);
            bool reproducible=true,differentSequence=false,bounded=true,probesOnlyStill=true,oncePerLeg=true;
            bool continuousWalk=true,hasLeft=false,hasRight=false,hasArc=false,arcBound=true;
            int largeTurns=0,completedWalks=0,straightWalks=0,probes=0;
            double walkStart=-1,plannedWalk=0,lastWalkSeconds=-1,stationaryStart=0,longestStop=0;
            bool thisWalkStraight=true;SearchStage previous=SearchStage.Suspended;
            var walkLengths=new HashSet<int>();var probedLegs=new HashSet<int>();var largeLegs=new HashSet<int>();
            for(int i=0;i<=3600;i++) {
                double now=i*.05;var plan=planner.Step(now,4,open);var same=second.Step(now,4,open);var other=different.Step(now,4,open);
                reproducible&=plan.Stage==same.Stage && plan.LegIndex==same.LegIndex && plan.SteeringSpeed==same.SteeringSpeed && plan.WalkSeconds==same.WalkSeconds;
                differentSequence|=plan.SteeringSpeed!=other.SteeringSpeed || plan.WalkSeconds!=other.WalkSeconds;
                bounded&=plan.WalkSeconds>=3 && plan.WalkSeconds<=4 && plan.TurnSeconds<=1.1;
                if(plan.Stage==SearchStage.Turn){hasLeft|=plan.SteeringSpeed<0;hasRight|=plan.SteeringSpeed>0;}
                if(plan.LargeTurn && plan.Stage==SearchStage.Turn && largeLegs.Add(plan.LegIndex))largeTurns++;
                if(plan.Probe) {
                    probes++;probesOnlyStill&=plan.Stage==SearchStage.Observe && plan.StationaryObservation && !plan.Forward && plan.SteeringSpeed==0;
                    oncePerLeg&=probedLegs.Add(plan.LegIndex);
                }
                if(plan.Forward) {
                    if(previous!=SearchStage.Walk) {walkStart=now;plannedWalk=plan.WalkSeconds;thisWalkStraight=true;longestStop=Math.Max(longestStop,now-stationaryStart);}
                    thisWalkStraight&=plan.SteeringSpeed==0;hasArc|=plan.SteeringSpeed!=0;
                    arcBound&=Math.Abs(plan.SteeringSpeed)<=70;
                }else if(previous==SearchStage.Walk) {
                    completedWalks++;if(thisWalkStraight)straightWalks++;
                    continuousWalk&=now-walkStart>=plannedWalk && now-walkStart<plannedWalk+.11;
                    walkLengths.Add((int)(plannedWalk*100));lastWalkSeconds=plannedWalk;stationaryStart=now;
                }
                previous=plan.Stage;
            }
            assert(reproducible && differentSequence,"相同种子可复现漫游，不同种子能改变方向与步程");
            assert(bounded && walkLengths.Count>4 && lastWalkSeconds>0,"默认步程在 3 至 4 秒之间变化，转向持续时间有界");
            assert(continuousWalk && completedWalks>=15,"每次行走阶段持续完成整段前行，不按固定两步节奏停转");
            assert(hasLeft && hasRight && largeTurns>=3,"长时间搜索包含左右转向及周期性较大换向");
            assert(probes>10 && probesOnlyStill && oncePerLeg,"每段最多在镜头停稳观察时探测一次，走动和转向时不探测");
            assert(longestStop<3 && straightWalks>=completedWalks/2,"无目标时保证多数路段直行且不会无限原地扫描");
            assert(hasArc && arcBound,"部分路段有轻微弧线且转速低于导航进展检测上限");

            planner=new SearchPlanner(13);SearchPlan current=null;double time=0;
            for(;time<10;time+=.05){current=planner.Step(time,4,open);if(current.Forward)break;}
            int interruptedLeg=current.LegIndex;double retainedWalk=current.WalkSeconds;
            planner.Step(time+.5,4,open);planner.Suspend(time+.6);
            current=planner.Step(time+50,4,open);
            assert(current.Stage==SearchStage.Suspended && !current.Forward && current.SteeringSpeed==0 && !current.Probe,"暂停期间时间流逝不会输出移动或探测");
            double resumeAt=time+50.1;planner.Resume(resumeAt);current=planner.Step(resumeAt,4,open);
            assert(current.Stage==SearchStage.Settle && !current.Forward && current.SteeringSpeed==0,"恢复后先停止镜头并重新观察，不接着旧时钟跳段");
            double resumedWalk=-1,resumedEnd=-1;
            for(int i=1;i<200;i++) {
                double now=resumeAt+i*.05;current=planner.Step(now,4,open);
                if(current.Forward && resumedWalk<0)resumedWalk=now;
                if(resumedWalk>=0 && !current.Forward){resumedEnd=now;break;}
            }
            assert(resumedWalk>resumeAt+.8 && resumedEnd-resumedWalk>=retainedWalk,"恢复后给出完整的前行时间，而不是已过期的剩余时间");
            assert(current.LegIndex==interruptedLeg+1,"只有恢复后完整走完一段才进入下一段");

            planner=new SearchPlanner(42);current=planner.Step(0,4,open);planner.RestartAfterInterruption(25);
            current=planner.Step(25,4,open);
            assert(current.Stage==SearchStage.Settle && !current.Forward && !current.Probe,"战斗或避障结束后可从停稳观察重新开始");
            planner=new SearchPlanner(4);planner.Step(0,4,open);current=planner.Step(100,4,open);
            assert(current.Stage==SearchStage.Settle && !current.Forward,"漏帧或长时间未调用不会直接跳过所有扫描进入走动");

            var leftOpen=new NavigationFrame{LeftRisk=.02,CenterRisk=.5,RightRisk=.85,Confidence=.9};
            var rightOpen=new NavigationFrame{LeftRisk=.85,CenterRisk=.5,RightRisk=.02,Confidence=.9};
            planner=new SearchPlanner(1);current=planner.Step(0,4,leftOpen);
            assert(current.Stage==SearchStage.Turn && current.SteeringSpeed<0,"左侧明显更开阔时优先向左转");
            current=planner.Step(.1,4,rightOpen);
            assert(current.SteeringSpeed<0,"单次转向期间的风险波动不会引发左右振荡");
            planner=new SearchPlanner(1);current=planner.Step(0,4,rightOpen);
            assert(current.Stage==SearchStage.Turn && current.SteeringSpeed>0,"右侧明显更开阔时优先向右转");
            planner=new SearchPlanner(9);current=planner.Step(0,8,open);
            assert(current.WalkSeconds>=6 && current.WalkSeconds<=8,"用户设置较长步程时在基准的四分之三至基准之间变化");
            current=new SearchPlanner(9).Step(0,2,open);
            assert(current.WalkSeconds>=1.5 && current.WalkSeconds<=2,"用户设置较短步程时不再被固定最小步程拉长");
            var invalidBase=new SearchPlanner(9).Step(0,Double.NaN,open);
            var infiniteBase=new SearchPlanner(9).Step(0,Double.PositiveInfinity,open);
            assert(invalidBase.WalkSeconds>=3 && invalidBase.WalkSeconds<=4 && invalidBase.WalkSeconds==infiniteBase.WalkSeconds,"无效步程设置回退到默认三至四秒");
            current=new SearchPlanner(9).Step(0,-1,open);
            var tooLong=new SearchPlanner(9).Step(0,100,open);
            assert(current.WalkSeconds==.5 && tooLong.WalkSeconds>=15 && tooLong.WalkSeconds<=20,"超出范围的步程设置仍限制在有限正数范围内");
            var normalSpeed=new SearchPlanner(1).Step(0,4,100,leftOpen);
            var doubleSpeed=new SearchPlanner(1).Step(0,4,200,leftOpen);
            assert(Math.Abs(doubleSpeed.SteeringSpeed-normalSpeed.SteeringSpeed*2)<.001 && doubleSpeed.WalkSeconds==normalSpeed.WalkSeconds,"UI 转向速度影响巡游转速，步程保持独立");
            planner=new SearchPlanner(1);planner.Step(0,4,open);planner.Suspend(.1);planner.Resume(10,true);current=planner.Step(10,4,open);
            assert(current.Stage==SearchStage.Walk && current.Forward && current.SteeringSpeed==0 && !current.Probe,"观察候选失败后可直接完整前行，不在原地再次扫视和索敌");
            double fullWalk=current.WalkSeconds;
            for(int i=1;i<=59;i++)current=planner.Step(10+i*.05,4,open);
            assert(current.Forward && fullWalk>=3 && fullWalk<=4,"直接恢复前行也保留至少三秒连续进展检测窗口");
            planner=new SearchPlanner(1);planner.RestartAfterInterruption(5,true);current=planner.Step(5,4,open);
            assert(current.Forward && current.WalkSeconds>=3 && current.WalkSeconds<=4 && current.SteeringSpeed==0,"首次进入搜索也支持观察失败后直接选择完整直行段");
            planner=new SearchPlanner(5);planner.RememberEscape(-1,35);bool reverse=false,sawRememberedTurn=false;
            for(int i=0;i<=600;i++) {
                if(i==80){planner.Suspend(4);planner.Resume(4.1);}
                current=planner.Step(i*.05,4,rightOpen);
                if(current.Stage==SearchStage.Turn){reverse|=current.SteeringSpeed>0;sawRememberedTurn|=current.SteeringSpeed<0;}
            }
            assert(!sawRememberedTurn && reverse,"可信的开阔方向覆盖旧脱困方向，不能因历史一直朝明显障碍转向");
            planner.RememberEscape(-1,0);planner.RestartAfterInterruption(40);bool newDirection=false;
            for(int i=0;i<300;i++){current=planner.Step(40+i*.05,4,rightOpen);newDirection|=current.SteeringSpeed>0;}
            assert(newDirection,"成功离开或历史到期后可以重新依据实际开阔方向选路");
            var moderateLeft=new NavigationFrame{GroundMeasured=true,GroundConfidence=.85,LeftOpen=.5535,RightOpen=0,LeftRisk=.13,RightRisk=.9,Confidence=.9};
            planner=new SearchPlanner(1);planner.RememberEscape(1,45);current=planner.Step(0,4,moderateLeft);
            assert(current.SteeringSpeed<0,"实测左侧0.55开阔右侧0.9风险时覆盖旧右转方向");
            var ambiguous=new NavigationFrame{GroundMeasured=true,GroundConfidence=.85,LeftOpen=.50,RightOpen=.46,CenterOpen=.2,LeftRisk=.1,RightRisk=.15,Confidence=.6};
            planner=new SearchPlanner(1);planner.RememberEscape(1,45);current=planner.Step(0,4,ambiguous);
            assert(current.SteeringSpeed>0,"两侧近似时仍保持离开方向，避免微小分数波动导致来回振荡");
        }
#if SEARCH_PLANNER_CHECKS
        private static int Main() {
            try {int count=0;Run((value,label)=>{if(!value)throw new Exception(label);count++;});Console.WriteLine(count+" search planner checks passed.");return 0;}
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
#endif
    }
}
