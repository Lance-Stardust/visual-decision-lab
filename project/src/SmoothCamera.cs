using System;

namespace QijieFarm {
    // The vision loop requests a velocity; the mouse thread integrates it at ~60 Hz.
    internal sealed class SmoothCamera {
        private double target,velocity,fraction,previous=-1,requested=-100;
        internal void SetSpeed(double speed,double now) {target=Math.Max(-1800,Math.Min(1800,speed));requested=now;}
        internal void Reset() {target=velocity=fraction=0;previous=-1;requested=-100;}
        internal int Step(double now) {
            if(previous<0){previous=now;return 0;}
            double dt=Math.Max(0,Math.Min(.02,now-previous));previous=now;
            double desired=now-requested>.45?0:target;
            double change=4000*dt;
            velocity+=Math.Max(-change,Math.Min(change,desired-velocity));
            fraction+=velocity*dt;
            int pixels=(int)fraction;fraction-=pixels;
            return pixels;
        }
    }
}
