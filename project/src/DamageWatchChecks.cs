using System;

namespace QijieFarm {
    internal static class DamageWatchChecks {
        internal static void Run(Action<bool,string> assert) {
            var watch=new DamageWatch();
            watch.Update(0,1,false);watch.Update(.2,.8,false);
            assert(!watch.Recent(.2) && Double.IsNegativeInfinity(watch.LastDamageTime),"单帧血量下降只建立待确认记录，不立即认定受伤");
            watch.Update(.4,.8,false);
            assert(watch.Recent(.4) && watch.LastDamageTime==.4,"无需进入战斗提示，两帧连续低血可以触发应战提示");
            watch.Update(.6,.8,false);watch.Update(1,.8,false);
            assert(watch.LastDamageTime==.4,"血量稳定在受伤后的数值时不重复延长受伤时间");
            assert(watch.Recent(2.4) && !watch.Recent(2.41),"近期受伤提示仅保持两秒");

            watch.Reset();watch.Update(0,1,false);watch.Update(.2,.5,false);watch.Update(.4,1,false);
            assert(!watch.Recent(.4),"单帧血条误读随后恢复不被认定为受伤");
            watch.Reset();watch.Update(0,1,false);watch.Update(.2,.96,false);watch.Update(.4,.979,false);
            assert(watch.Recent(.4),"第二帧仍低于原血量减百分之二时确认下降");
            watch.Reset();watch.Update(0,1,false);watch.Update(.2,.96,false);watch.Update(.4,.985,false);
            assert(!watch.Recent(.4),"第二帧已接近原血量时取消待确认下降");
            watch.Reset();watch.Update(0,1,false);watch.Update(.2,.98,false);watch.Update(.4,.98,false);
            assert(!watch.Recent(.4),"低于触发阈值的小幅血条抖动不构成受伤");

            watch.Reset();watch.Update(0,1,false);watch.Update(.2,.8,false);watch.Update(.2,.8,false);
            assert(!watch.Recent(.2),"同时间戳重复读取不能充当第二帧确认");
            watch.Update(.4,.8,false);
            assert(watch.Recent(.4),"重复时间戳不会破坏随后有效的确认帧");

            watch.Reset();watch.Update(0,1,false);watch.Update(2,.5,false);watch.Update(2.2,.5,false);
            assert(!watch.Recent(2.2),"超过一点五秒的采样缺口不能用旧高血量推断新受伤");
            watch.Reset();watch.Update(0,1,false);watch.Update(.2,.8,false);watch.Update(1.71,.8,false);
            assert(!watch.Recent(1.71),"待确认下降后超过采样时间上限则丢弃该候选");
            watch.Reset();watch.Update(0,1,false);watch.Update(1.5,.8,false);watch.Update(3,.8,false);
            assert(watch.Recent(3),"相邻采样恰好一点五秒仍允许两帧确认");

            foreach(double invalidHealth in new[]{-1.0,0.0,1.1,Double.NaN,Double.PositiveInfinity}) {
                watch.Reset();watch.Update(0,1,false);watch.Update(.2,.8,false);watch.Update(.3,invalidHealth,false);watch.Update(.4,.8,false);watch.Update(.6,.8,false);
                assert(!watch.Recent(.6),"无效血条清除待确认下降与旧血量基线："+invalidHealth);
            }
            watch.Reset();watch.Update(0,1,false);watch.Update(.2,.8,false);watch.Update(.4,.8,false);watch.Update(.6,-1,false);
            assert(watch.Recent(.6),"短暂血条未知不会提前抹掉已经确认的两秒应战提示");
            watch.Update(.8,.8,false);watch.Update(1,.6,false);watch.Update(1.2,.6,false);
            assert(watch.LastDamageTime==1.2,"有效血条重新建立基线后新的下降可以再次确认");

            watch.Reset();watch.Update(0,1,false);watch.Update(.2,.8,false);watch.Update(.4,.8,false);watch.Update(.6,.8,true);
            assert(!watch.Recent(.6) && Double.IsNegativeInfinity(watch.LastDamageTime),"地图或死亡阻断状态立即清除近期受伤提示");
            watch.Update(.8,.5,false);watch.Update(1,.5,false);
            assert(!watch.Recent(1),"离开地图或死亡界面后较低血条不会沿用原有基线认定受伤");
            watch.Reset();watch.Update(0,1,false);watch.Update(.2,.8,false);watch.Update(.3,.8,true);watch.Update(.4,.8,false);
            assert(!watch.Recent(.4),"地图或死亡也会丢弃尚未完成的两帧确认");

            watch.Reset();watch.Update(5,1,false);watch.Update(5.2,.8,false);watch.Update(5.4,.8,false);watch.Update(4,.8,false);
            assert(!watch.Recent(5.4) && Double.IsNegativeInfinity(watch.LastDamageTime),"时钟回退清除旧受伤提示");
            watch.Update(6,1,false);watch.Update(6.2,.8,false);watch.Update(6.4,.8,false);watch.Update(Double.NaN,.8,false);
            assert(!watch.Recent(6.4) && !watch.Recent(Double.NaN),"无效时间不能保留或生成受伤提示");
            watch.Reset();
            assert(!watch.Recent(10) && Double.IsNegativeInfinity(watch.LastDamageTime),"重新初始化不继承上一段运行的受伤状态");
        }
#if DAMAGE_WATCH_CHECKS
        private static int Main() {
            try{int count=0;Run(delegate(bool value,string name){if(!value)throw new Exception(name);count++;Console.WriteLine(name);});Console.WriteLine(count+" damage watch checks passed.");return 0;}
            catch(Exception error){Console.Error.WriteLine(error);return 1;}
        }
#endif
    }
}
