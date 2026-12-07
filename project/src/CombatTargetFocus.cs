using System;
using System.Collections.Generic;

namespace QijieFarm {
    // This is a bounded screen-space association, not a game entity identifier.
    // The two-character name prefix alone cannot identify one of two same-kind
    // monsters. Ambiguous crossings retain the previous direction until a
    // continuous match returns or the bounded missing-evidence grace expires.
    internal sealed class CombatTargetFocus {
        internal bool Active {get;private set;}
        internal bool Visible {get;private set;}
        internal string Reason {get;private set;}
        internal int Generation {get;private set;}
        internal int SwitchSuppressedCount {get;private set;}
        internal double X {get;private set;}
        internal double Y {get;private set;}
        internal double Age {get;private set;}
        internal double MissingSeconds {get;private set;}
        private double acquired,lastSeen,lastUpdate,velocityX,velocityY,predictedDriftX,predictedDriftY,topOnlySince=-1,lastTopSeen=-100;
        private string kind;
        private bool confirmedLock;
        private int acquisitionProbes;
        private double lastAcquisitionProbe=-100;
        private bool topOnlyProtected;
        internal CombatTargetFocus(){Reason="none";X=Y=-1;}
        internal void Clear(string reason) {
            Active=Visible=confirmedLock=topOnlyProtected=false;Reason=reason;
            X=Y=-1;Age=MissingSeconds=0;velocityX=velocityY=predictedDriftX=predictedDriftY=0;kind=null;acquisitionProbes=0;lastAcquisitionProbe=-100;topOnlySince=-1;lastTopSeen=-100;
        }
        private static Enemy Copy(Enemy e){return new Enemy{X=e.X,Y=e.Y,NameDepth=e.NameDepth,Box=e.Box,NameConfirmed=e.NameConfirmed,NameKind=e.NameKind,EdgeClipped=e.EdgeClipped};}
        private static double Depth(Enemy e){return e.NameDepth>=0?e.NameDepth:e.Y;}
        private static bool SamePosition(Enemy a,Enemy b){return a!=null && b!=null && Math.Abs(a.X-b.X)<.012 && Math.Abs(a.Y-b.Y)<.025;}
        private Enemy Acquire(Enemy e,Observation o,double now) {
            if(e==null)return null;
            Active=Visible=true;acquired=lastSeen=lastUpdate=now;X=e.X;Y=e.Y;kind=e.NameKind;
            Age=MissingSeconds=0;velocityX=velocityY=predictedDriftX=predictedDriftY=0;acquisitionProbes=0;lastAcquisitionProbe=-100;Generation++;
            confirmedLock=o.TopTarget || o.Hud.BattleVisible;
            Reason="acquired-spatial-target";return Copy(e);
        }
        internal Enemy Update(Observation o,double now) {
            if(o.Hud.DeathVisible || o.Map.Visible || o.Hud.BattleEnded) {
                Clear(o.Hud.DeathVisible?"death":o.Map.Visible?"map":"battle-ended");
                // A name surviving an exit banner is still visible to the rest
                // of the controller, but must not carry the former lock forward.
                return o.Enemy;
            }
            if(!o.TopTarget)topOnlySince=-1;
            else if(topOnlySince<0)topOnlySince=now;
            if(o.TopTarget)lastTopSeen=now;
            topOnlyProtected=o.TopTarget && now-topOnlySince<8;
            if(!Active)return Acquire(o.Enemy,o,now);
            // A lock observed during a spatial-name miss still belongs to this
            // focus; it must not be forgotten merely because association below
            // cannot find the old monster on this frame.
            confirmedLock|=o.TopTarget || o.Hud.BattleVisible;
            Age=Math.Max(0,now-acquired);MissingSeconds=Math.Max(0,now-lastSeen);
            double dt=Math.Max(.01,now-lastUpdate),sinceSeen=Math.Max(.01,now-lastSeen);
            // Background motion is measured in the normalized vision pixels.
            // Apply it once per frame; do not multiply it over a detection gap.
            double dx=o.GlobalMotionConfidence>=.60?o.GlobalMotionX/Math.Max(1,o.FrameWidth):0;
            double dy=o.GlobalMotionConfidence>=.60?o.GlobalMotionY/Math.Max(1,o.FrameHeight):0;
            // Cap extrapolation across the entire occlusion, not per frame.
            // Otherwise a little name-box jitter could slowly march a missing
            // target across the screen until it absorbs an unrelated monster.
            double driftX=Math.Max(-.12-predictedDriftX,Math.Min(.12-predictedDriftX,velocityX*Math.Min(dt,1)));
            double driftY=Math.Max(-.08-predictedDriftY,Math.Min(.08-predictedDriftY,velocityY*Math.Min(dt,1)));
            double predictedX=X+dx+driftX;
            double predictedY=Y+dy+driftY;
            var choices=o.Enemies.Count>0?o.Enemies:new List<Enemy>();
            if(choices.Count==0 && o.Enemy!=null)choices.Add(o.Enemy);
            Enemy best=null;double bestScore=Double.MaxValue,secondScore=Double.MaxValue;
            double allowance=Math.Min(.23,.085+Math.Min(sinceSeen,1.2)*.10);
            foreach(var e in choices) {
                if(!String.IsNullOrEmpty(kind) && !String.IsNullOrEmpty(e.NameKind) && e.NameKind!=kind)continue;
                double ex=Math.Abs(e.X-predictedX),ey=Math.Abs(e.Y-predictedY);
                if(ex>allowance || ey>Math.Min(.16,allowance))continue;
                double rank=ex+ey*.8;
                if(rank<bestScore){secondScore=bestScore;bestScore=rank;best=e;}else secondScore=Math.Min(secondScore,rank);
            }
            bool ambiguous=best!=null && secondScore-bestScore<.026;
            if(best!=null && !ambiguous) {
                // Before we have even attempted acquisition, screen depth may
                // reveal a much nearer named enemy than the first distant one.
                // Reprioritize only while the old candidate is still visible,
                // with a wide gap to reject jitter. Once Tab was attempted (its
                // resulting bar can be missed), keep the original target.
                if(!confirmedLock && acquisitionProbes==0 && o.Enemy!=null && o.Enemy.NameConfirmed &&
                    !SamePosition(best,o.Enemy) && Depth(o.Enemy)-Depth(best)>=.08) {
                    var nearer=Acquire(o.Enemy,o,now);Reason="nearer-named-before-first-acquisition";return nearer;
                }
                double observedVX=(best.X-X-dx)/sinceSeen,observedVY=(best.Y-Y-dy)/sinceSeen;
                velocityX=Math.Max(-.25,Math.Min(.25,observedVX*.65+velocityX*.35));
                velocityY=Math.Max(-.16,Math.Min(.16,observedVY*.65+velocityY*.35));
                X=best.X;Y=best.Y;lastSeen=lastUpdate=now;MissingSeconds=0;Visible=true;predictedDriftX=predictedDriftY=0;
                if(!String.IsNullOrEmpty(best.NameKind))kind=best.NameKind;
                confirmedLock|=o.TopTarget || o.Hud.BattleVisible;
                bool alternative=o.Enemy!=null && !SamePosition(best,o.Enemy);
                if(alternative)SwitchSuppressedCount++;
                Reason=alternative?"keep-current-over-new-nearer-enemy":"continuous-spatial-target";
                return Copy(best);
            }
            Visible=false;lastUpdate=now;
            // When the camera moves, preserve the expected old location rather
            // than adopting whichever new name happens to be nearest the center.
            X=Math.Max(-.15,Math.Min(1.15,predictedX));Y=Math.Max(0,Math.Min(1,predictedY));
            predictedDriftX+=driftX;predictedDriftY+=driftY;
            if(o.Enemy!=null)SwitchSuppressedCount++;
            // A one-frame top-HUD miss must not shorten an already running
            // eight-second reacquisition grace to 3.2 seconds mid-search.
            double grace=now-lastTopSeen<=.8?8:3.2;
            if(MissingSeconds>=grace) {
                Clear("target-evidence-expired");
                if(o.Enemy!=null){var next=Acquire(o.Enemy,o,now);Reason="reacquired-after-evidence-expired";return next;}
                return null;
            }
            Reason=ambiguous?"ambiguous-crossing-keep-prior-direction":"briefly-missing-keep-prior-direction";
            return null;
        }
        internal bool AllowsProbe {
            get {
                if(topOnlyProtected)return false;
                // A sent Tab is only an acquisition attempt. If no lock or real
                // combat has ever followed, allow two spaced retries; a visible
                // name alone must not permanently freeze an unsuccessful first
                // attempt. Actual lock/combat still owns the current monster.
                // The fixed budget belongs to this spatial focus, not each frame.
                return !Active || Visible && !confirmedLock && acquisitionProbes<3 &&
                    (acquisitionProbes==0 || lastUpdate-lastAcquisitionProbe>=3);
            }
        }
        internal void ProbeSent(){if(Active){acquisitionProbes++;lastAcquisitionProbe=lastUpdate;}}
    }
}
