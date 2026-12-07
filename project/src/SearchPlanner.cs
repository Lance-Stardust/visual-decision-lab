using System;

namespace QijieFarm {
    internal enum SearchStage { Turn, Settle, Observe, Walk, Suspended }

    internal sealed class SearchPlan {
        internal SearchStage Stage;
        internal bool Forward, Probe, ProbeSent, StationaryObservation, LargeTurn;
        internal double SteeringSpeed, WalkSeconds, TurnSeconds;
        internal int LegIndex;
    }

    // A local exploration schedule, not a map or path finder. All input is owned by
    // Controller; NavigationPlanner may interrupt this schedule to avoid a wall.
    internal sealed class SearchPlanner {
        private uint randomState;
        private bool initialized,suspended,probeSent,skipTurn,lastLegArc,beginWalkingAfterInitialization;
        private double entered,lastStep=-1,walkSeconds,turnSeconds,turnSpeed,observeSeconds,arcSpeed;
        private int legIndex,lastDirection,sameDirectionCount,nextLargeLeg;
        private bool largeTurn;
        private int escapeDirection;
        private double escapeUntil;
        internal SearchStage Stage {get;private set;}
        internal int LegIndex {get{return legIndex;}}
        internal double WalkSeconds {get{return walkSeconds;}}
        internal bool IsSuspended {get{return suspended;}}

        internal SearchPlanner() : this(19790327) {}
        internal SearchPlanner(int seed) {
            randomState=unchecked((uint)seed);if(randomState==0)randomState=0x6D2B79F5;
            nextLargeLeg=4+(int)(Next()*2);Stage=SearchStage.Settle;
        }
        private double Next() {
            randomState^=randomState<<13;randomState^=randomState>>17;randomState^=randomState<<5;
            return randomState/(double)UInt32.MaxValue;
        }
        internal void RememberEscape(int direction,double until){escapeDirection=direction;escapeUntil=until;}
        private void Change(SearchStage stage,double now) {Stage=stage;entered=now;probeSent=false;}
        private static double BaseWalk(double value) {
            return Double.IsNaN(value) || Double.IsInfinity(value)?4:Math.Max(.5,Math.Min(20,value));
        }
        private int Direction(NavigationFrame frame,bool allowStraight) {
            int opening=frame==null?0:frame.ClearerSide();
            if(opening==0 && escapeDirection!=0 && lastStep<escapeUntil)return escapeDirection;
            bool trusted=frame!=null && frame.Confidence>=.25;
            int direction=opening;
            if(direction==0) {
                if(frame!=null && frame.GroundMeasured && frame.GroundConfidence>=.35 && Math.Abs(frame.LeftOpen-frame.RightOpen)>.12)direction=frame.LeftOpen>frame.RightOpen?-1:1;
                else if(trusted && frame.LeftRisk+.14<frame.RightRisk)direction=-1;
                else if(trusted && frame.RightRisk+.14<frame.LeftRisk)direction=1;
            }
            if(direction==0 && frame!=null && frame.GroundMeasured && !frame.ForwardClear && lastDirection!=0)direction=lastDirection;
            if(direction==0) {
                if(lastDirection==0)direction=Next()<.5?-1:1;
                else direction=sameDirectionCount>=2 || Next()<.72?-lastDirection:lastDirection;
            }
            // A persistent one-sided opening can otherwise create repeated circles.
            // Prefer an additional straight segment when the forward view is open.
            if(allowStraight && direction==lastDirection && sameDirectionCount>=3 && (frame==null || frame.ForwardClear)) {sameDirectionCount=0;return 0;}
            if(direction==lastDirection)sameDirectionCount++;else sameDirectionCount=1;
            lastDirection=direction;return direction;
        }
        private void BeginLeg(double now,double baseWalkSeconds,int turnStep,NavigationFrame frame,bool observeFirst) {
            if(!initialized){initialized=true;legIndex=1;}else legIndex++;
            // Treat the configured duration as the upper bound. A default of four
            // seconds now gives a complete 3–4 second leg before looking again.
            double basis=BaseWalk(baseWalkSeconds),minimum=Math.Max(.5,basis*.75),maximum=basis;
            walkSeconds=minimum+(maximum-minimum)*Next();
            largeTurn=legIndex>=nextLargeLeg;
            if(largeTurn)nextLargeLeg=legIndex+4+(int)(Next()*3);
            int direction=Direction(frame,!largeTurn);
            bool open=frame==null || frame.ForwardClear;
            if(!largeTurn && open && Next()<.18 && now>=escapeUntil)direction=0;
            turnSeconds=direction==0?0:largeTurn ? .78+Next()*.32 : .26+Next()*.40;
            double speedScale=Math.Max(.05,Math.Min(4,turnStep/100.0));
            turnSpeed=direction*Math.Min(1400,(largeTurn?500+Next()*120:300+Next()*150)*speedScale);
            observeSeconds=.60+Next()*.22;
            bool arc=open && now>=escapeUntil && !observeFirst && !lastLegArc && !largeTurn && Next()<.32;
            arcSpeed=arc?(direction==0?(Next()<.5?-1:1):direction)*Math.Min(80,(42+Next()*28)*speedScale):0;
            lastLegArc=arc;
            Change(observeFirst || turnSeconds==0?SearchStage.Settle:SearchStage.Turn,now);
        }
        internal void Suspend(double now) {
            if(suspended)return;
            suspended=true;Stage=SearchStage.Suspended;lastStep=now;
        }
        internal void Resume(double now) {Resume(now,false);}
        internal void Resume(double now,bool walkImmediately) {
            if(!suspended)return;
            suspended=false;lastStep=now;arcSpeed=0;
            // An interruption may have changed the facing direction. Observe the new
            // view and then execute a complete walking segment, not leftover wall time.
            if(initialized)Change(walkImmediately?SearchStage.Walk:SearchStage.Settle,now);
            else {skipTurn=true;beginWalkingAfterInitialization=walkImmediately;}
        }
        internal void RestartAfterInterruption(double now) {RestartAfterInterruption(now,false);}
        internal void RestartAfterInterruption(double now,bool walkImmediately) {
            suspended=false;lastStep=now;arcSpeed=0;skipTurn=!initialized;
            beginWalkingAfterInitialization=!initialized && walkImmediately;
            if(initialized)Change(walkImmediately?SearchStage.Walk:SearchStage.Settle,now);
        }
        internal SearchPlan Step(double now,double baseWalkSeconds,NavigationFrame frame) {return Step(now,baseWalkSeconds,100,frame);}
        internal SearchPlan Step(double now,double baseWalkSeconds,int turnStep,NavigationFrame frame) {
            if(suspended)return Output(false);
            if(lastStep>=0 && (now<lastStep || now-lastStep>1.2))RestartAfterInterruption(now);
            lastStep=now;
            if(!initialized) {
                BeginLeg(now,baseWalkSeconds,turnStep,frame,skipTurn);skipTurn=false;
                if(beginWalkingAfterInitialization){Change(SearchStage.Walk,now);beginWalkingAfterInitialization=false;}
            }
            double elapsed=now-entered;
            switch(Stage) {
                case SearchStage.Turn:
                    if(elapsed>=turnSeconds)Change(SearchStage.Settle,now);
                    break;
                case SearchStage.Settle:
                    if(elapsed>=.32)Change(SearchStage.Observe,now);
                    break;
                case SearchStage.Observe:
                    if(elapsed>=observeSeconds)Change(SearchStage.Walk,now);
                    break;
                case SearchStage.Walk:
                    if(elapsed>=walkSeconds)BeginLeg(now,baseWalkSeconds,turnStep,frame,false);
                    break;
            }
            bool probe=Stage==SearchStage.Observe && now-entered>=.15 && !probeSent;
            if(probe)probeSent=true;
            return Output(probe);
        }
        private SearchPlan Output(bool probe) {
            double steering=Stage==SearchStage.Turn?turnSpeed:0;
            // Gentle curves occupy only the middle of selected legs. The beginning
            // and end remain straight, and the speed is below navigation's limits.
            if(Stage==SearchStage.Walk && arcSpeed!=0) {
                double progress=(lastStep-entered)/walkSeconds;
                if(progress>=.25 && progress<=.60)steering=arcSpeed;
            }
            return new SearchPlan{Stage=Stage,Forward=Stage==SearchStage.Walk,SteeringSpeed=steering,
                Probe=probe,ProbeSent=probeSent,StationaryObservation=Stage==SearchStage.Observe,LegIndex=legIndex,
                WalkSeconds=walkSeconds,TurnSeconds=turnSeconds,LargeTurn=largeTurn};
        }
    }
}
