using System;
using System.Collections.Generic;

namespace QijieFarm {
    internal static class NearbyScanChecks {
        internal static void Run(Action<bool,string> assert) {
            foreach(int turnStep in new[]{1,100,400}) {
                var planner=new NearbyScanPlanner();planner.Start(0,turnStep);
                int probes=0;bool probesStopped=true,stationaryStopped=true;double signed=0,travel=0,maximum=0;
                var directions=new List<int>();int prior=0;NearbyScanPlan last=null;
                for(int i=0;i<800;i++) {
                    double now=i*.01;last=planner.Step(now);
                    if(last.Probe){probes++;probesStopped &= last.Steering==0 && last.StationaryObservation;}
                    if(last.StationaryObservation)stationaryStopped &= last.Steering==0;
                    int direction=Math.Sign(last.Steering);
                    if(direction!=0 && direction!=prior){directions.Add(direction);prior=direction;}
                    signed+=last.Steering*.01;travel+=Math.Abs(last.Steering)*.01;maximum=Math.Max(maximum,Math.Abs(signed));
                    if(last.Done)break;
                }
                assert(last.Done && !planner.Active && planner.PlannedDuration<6.1,"原地扫视在有限时长完成：转向设置 "+turnStep);
                assert(directions.Count==3 && directions[0]==-1 && directions[1]==1 && directions[2]==-1,"扫视依次左、右、回中，避免一直朝同一侧转："+turnStep);
                assert(probes==3 && probesStopped && stationaryStopped,"三个方向各停稳后索敌一次，转动中不按Tab或报告静止："+turnStep);
                assert(Math.Abs(signed)<planner.TurnSpeed*.05 && maximum<=planner.Excursion+planner.TurnSpeed*.03 && travel<=planner.Excursion*4+planner.TurnSpeed*.06,"扫视指令往返对称且累计转向量有界："+turnStep);
            }
            var scan=new NearbyScanPlanner();scan.Start(10,100);
            var first=scan.Step(10);scan.Cancel();var canceled=scan.Step(10.2);
            assert(first.Steering<0 && canceled.Done && canceled.Steering==0 && !canceled.Probe && !canceled.StationaryObservation,"近怪或死亡打断后不再产生转向和Tab命令");
            scan.Start(20,100);scan.Step(20);var stalled=scan.Step(21);
            assert(stalled.Done && stalled.Steering==0 && !stalled.Probe,"视觉记录中断后不补发错过的扫视或索敌动作");
            scan.Start(30,100);scan.Step(30.1);var reversed=scan.Step(30.0);
            assert(reversed.Done && reversed.Steering==0,"时钟回退结束扫视而不是重新累计转向");
            scan.Start(40,100);double leftStop=scan.Excursion/scan.TurnSpeed;
            scan.Step(40);scan.Step(40+leftStop+.1);
            var settling=scan.Step(40+leftStop+.2);var ready=scan.Step(40+leftStop+.55);var repeated=scan.Step(40+leftStop+.7);
            assert(settling.Steering==0 && !settling.StationaryObservation && !settling.Probe && ready.StationaryObservation && ready.Probe && !repeated.Probe,"停止转向先留减速时间，相同方向停留期间不重复索敌");
            scan.Cancel();scan.Start(50,100);scan.Step(50);scan.Step(50+leftStop+.1);var restarted=scan.Step(50+leftStop+.55);
            assert(restarted.Probe,"下一轮新战斗重新启动时恢复每个方向的一次索敌机会");
            scan.Reset();var reset=scan.Step(60);
            assert(reset.Done && reset.Steering==0 && !reset.Probe && !scan.Active,"重置完全结束旧扫视计划");
            var slow=new NearbyScanPlanner();var fast=new NearbyScanPlanner();slow.Start(0,1);fast.Start(0,400);
            assert(fast.TurnSpeed>slow.TurnSpeed && fast.Excursion>slow.Excursion && fast.Excursion<=220,"转向设置影响速度和扫视范围，但范围有硬上限");
            scan.Start(0,100);scan.Step(0);scan.Step(.2);var lateStop=scan.Step(.85);
            assert(lateStop.Steering==0 && !lateStop.Probe && !lateStop.StationaryObservation,"不规则帧0、0.2、0.85首次真正停止转向时不能同时索敌");
            var tooSoon=scan.Step(1.10);var stationary=scan.Step(1.16);var actualProbe=scan.Step(1.26);
            assert(!tooSoon.Probe && !tooSoon.StationaryObservation && stationary.StationaryObservation && !stationary.Probe && actualProbe.Probe,"从实际停止转向起等够0.30秒才观察、0.40秒才索敌");
            scan.Start(0,100);int delayedProbes=0;bool probedExpiredLeft=false;
            foreach(double time in new[]{0,.35,1.04,1.73,2.40,3.07,3.70,4.30,5.0,5.7}) {
                var plan=scan.Step(time);if(plan.Probe){delayedProbes++;if(plan.Stage=="左侧停稳索敌")probedExpiredLeft=true;}
            }
            assert(delayedProbes==2 && !probedExpiredLeft && !scan.Active,"某个方向实际停稳时间不足时直接略过，不在转向后补发过期Tab");
        }
#if NEARBY_SCAN_CHECKS
        private static int Main() {
            try{int count=0;Run(delegate(bool value,string name){if(!value)throw new Exception(name);count++;Console.WriteLine(name);});Console.WriteLine(count+" nearby scan checks passed.");return 0;}
            catch(Exception error){Console.Error.WriteLine(error);return 1;}
        }
#endif
    }
}
