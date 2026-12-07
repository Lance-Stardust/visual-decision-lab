using System;

namespace QijieFarm {
    internal sealed class NearbyScanPlan {
        internal double Steering;
        internal bool Probe,StationaryObservation,Done,Interrupted;
        internal string Stage;
    }

    // A finite camera-only scan. The controller must release movement/attack when entering
    // and cancel this plan as soon as a real enemy, death, or another higher priority appears.
    // Distances are relative mouse command units; they are not measured game camera angles.
    internal sealed class NearbyScanPlanner {
        private const double HoldSeconds=1.35,SettleSeconds=.30,ProbeSeconds=.40;
        private readonly bool[] probed=new bool[3];
        private double started,previous=-1,turnSeconds,speed,holdStarted;
        private int holdDirection=-1;
        private bool active;
        private string stoppedStage="扫视未启动";
        internal bool Active {get{return active;}}
        internal double PlannedDuration {get;private set;}
        internal double Excursion {get;private set;}
        internal double TurnSpeed {get{return speed;}}
        internal void Start(double now,int turnStep) {
            Reset();
            if(Double.IsNaN(now) || Double.IsInfinity(now)){stoppedStage="扫视时间无效";return;}
            int setting=Math.Max(1,Math.Min(400,turnStep));
            speed=Math.Max(220,Math.Min(620,setting*4.5));
            Excursion=Math.Max(105,Math.Min(220,setting*1.7));
            turnSeconds=Excursion/speed;PlannedDuration=turnSeconds*4+HoldSeconds*3;
            started=now;previous=now;active=true;stoppedStage="扫视完成";
        }
        internal void Cancel(){active=false;stoppedStage="扫视已中断";}
        internal void Reset() {
            active=false;previous=-1;PlannedDuration=Excursion=speed=turnSeconds=0;stoppedStage="扫视未启动";
            holdDirection=-1;holdStarted=0;
            for(int i=0;i<probed.Length;i++)probed[i]=false;
        }
        internal NearbyScanPlan Step(double now) {
            if(!active)return new NearbyScanPlan{Done=true,Stage=stoppedStage};
            // Never catch up missed camera commands or Tab presses after a stalled vision loop.
            if(Double.IsNaN(now) || Double.IsInfinity(now) || now<previous || now-previous>.75) {
                active=false;stoppedStage="观察记录中断，结束原地扫视";
                return new NearbyScanPlan{Done=true,Interrupted=true,Stage=stoppedStage};
            }
            previous=now;double elapsed=now-started;
            if(elapsed>=PlannedDuration) {active=false;return new NearbyScanPlan{Done=true,Stage="扫视完成"};}
            if(elapsed<turnSeconds)return new NearbyScanPlan{Steering=-speed,Stage="原地向左扫视"};
            elapsed-=turnSeconds;
            if(elapsed<HoldSeconds)return Hold(0,now,"左侧停稳索敌");
            elapsed-=HoldSeconds;
            if(elapsed<turnSeconds*2)return new NearbyScanPlan{Steering=speed,Stage="原地向右扫视"};
            elapsed-=turnSeconds*2;
            if(elapsed<HoldSeconds)return Hold(1,now,"右侧停稳索敌");
            elapsed-=HoldSeconds;
            if(elapsed<turnSeconds)return new NearbyScanPlan{Steering=-speed,Stage="回扫中央附近"};
            elapsed-=turnSeconds;
            return Hold(2,now,"中央停稳索敌");
        }
        private NearbyScanPlan Hold(int direction,double now,string stage) {
            // Vision frames are irregular: the camera may still be turning after the
            // scheduled boundary. Start settling when zero steering is actually issued.
            // The overall schedule stays bounded; a missed direction is never probed later.
            if(holdDirection!=direction){holdDirection=direction;holdStarted=now;}
            double elapsed=now-holdStarted;
            bool probe=elapsed>=ProbeSeconds && !probed[direction];
            if(probe)probed[direction]=true;
            return new NearbyScanPlan{Steering=0,Probe=probe,StationaryObservation=elapsed>=SettleSeconds,Stage=stage};
        }
    }
}
