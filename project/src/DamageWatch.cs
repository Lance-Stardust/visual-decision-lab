using System;

namespace QijieFarm {
    // This is a short-lived threat hint, not permission to transform. Health may
    // include a gold overlay; even a persistent visual drop is not proof of damage.
    internal sealed class DamageWatch {
        internal const double RecentSeconds=2;
        private const double MaximumSampleGap=1.5;
        internal double LastDamageTime {get;private set;}
        private double lastUpdate,previousHealth,previousHealthTime,pendingCeiling,pendingTime;

        internal DamageWatch(){Reset();}
        internal void Reset() {
            LastDamageTime=lastUpdate=Double.NegativeInfinity;
            ResetSamples();
        }
        private void ResetSamples() {
            previousHealth=pendingCeiling=-1;
            previousHealthTime=pendingTime=Double.NegativeInfinity;
        }
        private static bool Finite(double value){return !Double.IsNaN(value) && !Double.IsInfinity(value);}

        internal bool Recent(double now) {
            return Finite(now) && now>=lastUpdate && now>=LastDamageTime && now-LastDamageTime<=RecentSeconds;
        }

        internal void Update(double now,double health,bool blocked) {
            if(blocked || !Finite(now) || now<lastUpdate){Reset();return;}
            // Re-reading the same timestamp must not supply a second confirmation.
            if(now==lastUpdate)return;
            lastUpdate=now;
            if(!Finite(health) || health<=0 || health>1){ResetSamples();return;}
            bool continuous=now>previousHealthTime && now-previousHealthTime<=MaximumSampleGap;
            if(!continuous){ResetSamples();previousHealth=health;previousHealthTime=now;return;}

            bool confirmed=pendingCeiling>=0 && now>pendingTime && now-pendingTime<=MaximumSampleGap && health<=pendingCeiling;
            if(confirmed)LastDamageTime=now;
            if(confirmed || pendingCeiling>=0 && (now-pendingTime>MaximumSampleGap || health>pendingCeiling)) {
                pendingCeiling=-1;pendingTime=Double.NegativeInfinity;
            }
            // A second, still-lower sample confirms the pending fall. Do not keep
            // renewing that one fall while the bar stays at its new stable value.
            if(!confirmed && previousHealth-health>.025) {
                pendingCeiling=previousHealth-.020;pendingTime=now;
            }
            previousHealth=health;previousHealthTime=now;
        }
    }
}
