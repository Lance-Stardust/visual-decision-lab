using System;

namespace QijieFarm {
    // Only an observed enter-combat notice can establish this memory. Enemy bars
    // and health changes may renew an established fight, never invent one.
    internal sealed class BattleMemory {
        internal const double EvidenceGraceSeconds=8;
        internal const double DirectEvidenceLimitSeconds=60;
        internal const double TransformEvidenceSeconds=2;
        internal bool Active {get;private set;}
        internal double LastEvidenceTime {get;private set;}
        internal double LastDirectEvidenceTime {get;private set;}
        internal double LastEngagedTime {get;private set;}
        internal double LastDamageTime {get;private set;}
        internal string Reason {get;private set;}
        private double lastEnter,lastEnemy,lastUpdate,previousHealth,previousHealthTime;
        private double pendingDamageCeiling,pendingDamageTime;

        internal BattleMemory(){Reset();}

        internal void Reset() {
            Active=false;Reason="no-enter-combat";
            LastEvidenceTime=LastDirectEvidenceTime=LastEngagedTime=LastDamageTime=Double.NegativeInfinity;
            lastEnter=lastEnemy=lastUpdate=Double.NegativeInfinity;
            ResetHealth();
        }

        // Keep LastEngagedTime: opening a map or dying does not constitute a new
        // fight, nor should it erase the no-combat duration used by navigation.
        internal void Clear(string reason) {
            Active=false;Reason=reason;
            LastEvidenceTime=LastDirectEvidenceTime=LastDamageTime=Double.NegativeInfinity;
            lastEnter=lastEnemy=Double.NegativeInfinity;
            ResetHealth();
        }

        private void ResetHealth() {
            previousHealth=-1;previousHealthTime=Double.NegativeInfinity;
            pendingDamageCeiling=-1;pendingDamageTime=Double.NegativeInfinity;
        }

        private static bool Finite(double value){return !Double.IsNaN(value) && !Double.IsInfinity(value);}

        internal bool Confirmed(double now) {
            if(!Finite(now) || !Active || now<lastUpdate || now-LastEvidenceTime>EvidenceGraceSeconds || now-LastDirectEvidenceTime>DirectEvidenceLimitSeconds)return false;
            // The longer Active interval is for rotating to recover an offscreen
            // enemy. It must not also permit transformation throughout that gap.
            return now-lastEnter<=TransformEvidenceSeconds || now-lastEnemy<=TransformEvidenceSeconds || now-LastDamageTime<=TransformEvidenceSeconds;
        }

        internal void Update(double now,bool battleEntered,bool battleEnded,bool deathVisible,bool mapVisible,bool enemyVisible,double health) {
            if(!Finite(now)){Clear("invalid-clock");return;}
            if(now<lastUpdate){Clear("clock-regressed");lastUpdate=now;return;}
            lastUpdate=now;
            if(deathVisible){Clear("death");return;}
            if(mapVisible){Clear("map");return;}
            if(battleEnded){Clear("battle-ended");return;}

            // Expiry is checked before considering enemy bars. A late or stale
            // bar cannot restart a fight once genuine combat evidence expires.
            if(Active && now-LastEvidenceTime>EvidenceGraceSeconds)Clear("evidence-expired");
            else if(Active && now-LastDirectEvidenceTime>DirectEvidenceLimitSeconds)Clear("direct-evidence-expired");
            if(battleEntered) {
                Active=true;lastEnter=now;
                LastEvidenceTime=LastDirectEvidenceTime=LastEngagedTime=now;
            }

            bool damage=ObserveHealth(now,health);
            if(!Active)return;
            if(enemyVisible){lastEnemy=now;LastEvidenceTime=LastEngagedTime=now;}
            if(damage){LastDamageTime=LastDirectEvidenceTime=LastEvidenceTime=LastEngagedTime=now;}
            Reason=battleEntered?"enter-combat-visible":now-LastDamageTime<=TransformEvidenceSeconds?"combat-memory-recent-damage":now-lastEnemy<=TransformEvidenceSeconds?"combat-memory-recent-enemy":Confirmed(now)?"combat-memory-recent-enter":"reacquiring-target";
        }

        private bool ObserveHealth(double now,double health) {
            if(!Finite(health) || health<=0 || health>1){ResetHealth();return false;}
            bool continuous=now>previousHealthTime && now-previousHealthTime<=1.5;
            // A single misread bar, including a changing gold overlay, must not
            // renew combat. Require a second timely sample to retain the drop.
            bool damage=Active && continuous && pendingDamageCeiling>=0 && now>pendingDamageTime && now-pendingDamageTime<=1 && health<=pendingDamageCeiling;
            if(damage || !continuous || pendingDamageCeiling>=0 && (now-pendingDamageTime>1 || health>pendingDamageCeiling)) {
                pendingDamageCeiling=-1;pendingDamageTime=Double.NegativeInfinity;
            }
            if(Active && !damage && continuous && previousHealth-health>=.025) {
                pendingDamageCeiling=previousHealth-.020;pendingDamageTime=now;
            }
            previousHealth=health;previousHealthTime=now;
            return damage;
        }
    }
}
