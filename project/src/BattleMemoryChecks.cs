using System;

namespace QijieFarm {
    internal static class BattleMemoryChecks {
        internal static void Run(Action<bool,string> assert) {
            var memory=new BattleMemory();
            memory.Update(0,false,false,false,false,true,1);
            memory.Update(.2,false,false,false,false,true,.8);
            memory.Update(.4,false,false,false,false,true,.8);
            assert(!memory.Active && !memory.Confirmed(.4) && Double.IsNegativeInfinity(memory.LastEngagedTime),"敌条和自身掉血均不能首次授权化形");
            memory.Update(1,true,false,false,false,false,1);
            assert(memory.Active && memory.Confirmed(1) && memory.LastEngagedTime==1,"真实进入战斗提示建立可供化形使用的战斗记忆");
            memory.Update(1.5,false,false,false,false,true,1);
            memory.Update(2,false,false,false,false,true,1);
            assert(memory.Confirmed(2) && memory.Reason=="combat-memory-recent-enemy","进入提示消失后最近敌条延续已确认战斗");
            memory.Update(4.1,false,false,false,false,false,1);
            assert(memory.Active && !memory.Confirmed(4.1) && memory.Reason=="reacquiring-target","目标离开视野保留追索记忆但不在整个宽限期间化形");
            memory.Update(9.9,false,false,false,false,false,1);
            assert(memory.Active,"丢失目标不足8秒仍可尝试转向追索");
            memory.Update(10.1,false,false,false,false,true,1);
            assert(!memory.Active && !memory.Confirmed(10.1) && memory.LastEngagedTime==2,"空白超过8秒后孤立敌条不能重新激活战斗记忆");

            memory.Reset();memory.Update(0,true,false,false,false,true,1);
            for(int second=1;second<=45;second++)memory.Update(second,false,false,false,false,true,1);
            assert(memory.Confirmed(45),"持续战斗超过40秒仍允许冷却恢复后的化形");
            for(int second=46;second<=61;second++)memory.Update(second,false,false,false,false,true,1);
            assert(!memory.Active && !memory.Confirmed(61) && memory.Reason=="direct-evidence-expired","一直残留敌条但60秒无直接战斗证据时必须失效");
            memory.Update(62,true,false,false,false,true,1);
            assert(memory.Active && memory.Confirmed(62),"过期后新的真实进入战斗提示可以建立新战斗");

            memory.Reset();memory.Update(0,true,false,false,false,true,1);
            for(int second=1;second<=50;second++)memory.Update(second,false,false,false,false,true,1);
            memory.Update(50.2,false,false,false,false,false,.8);
            assert(memory.LastDirectEvidenceTime==0,"一帧血条下降不作为新的直接战斗证据");
            memory.Update(50.4,false,false,false,false,false,.8);
            assert(memory.LastDirectEvidenceTime==50.4 && memory.LastDamageTime==50.4 && memory.Confirmed(50.4),"已知战斗中连续帧确认掉血可支持屏幕外受击和化形");
            for(int second=51;second<=80;second++)memory.Update(second,false,false,false,false,true,.8);
            assert(memory.Active && memory.Confirmed(80),"真实入战后持续敌条与已确认掉血能够延长长战斗记忆");

            memory.Reset();memory.Update(0,true,false,false,false,true,1);
            memory.Update(.2,false,false,false,false,false,.5);
            memory.Update(.4,false,false,false,false,false,1);
            assert(memory.LastDamageTime==Double.NegativeInfinity,"单帧低血误读随即恢复不会被记为受击");
            memory.Update(.6,false,false,false,false,false,-1);
            memory.Update(.8,false,false,false,false,false,.5);
            memory.Update(1,false,false,false,false,false,.5);
            assert(memory.LastDamageTime==Double.NegativeInfinity,"血条未知后重新出现的低数值不能凭空构成掉血");
            memory.Update(3,false,false,false,false,false,.3);
            memory.Update(3.2,false,false,false,false,false,.3);
            assert(memory.LastDamageTime==Double.NegativeInfinity,"采样中断后较低血条不能直接算作近期受击");

            foreach(string terminal in new[]{"end","death","map"}) {
                memory.Reset();memory.Update(0,true,false,false,false,true,1);
                memory.Update(1,true,terminal=="end",terminal=="death",terminal=="map",true,.5);
                assert(!memory.Active && !memory.Confirmed(1) && memory.LastEngagedTime==0,"结束界面优先于同帧进入提示与敌条并保留最后战斗时间："+terminal);
                memory.Update(1.2,false,false,false,false,true,.3);
                memory.Update(1.4,false,false,false,false,true,.3);
                assert(!memory.Active && !memory.Confirmed(1.4),"结束界面消失后敌条或受击不能复用旧授权："+terminal);
            }
            memory.Reset();memory.Update(5,true,false,false,false,true,1);
            assert(!memory.Confirmed(14),"即便尚未收到下一帧查询化形授权也会按时间失效");
            memory.Update(4,true,false,false,false,true,1);
            assert(!memory.Active && memory.Reason=="clock-regressed","时钟回退取消旧战斗并且不接受该帧进入提示");
            memory.Update(5,true,false,false,false,true,1);memory.Update(Double.NaN,true,false,false,false,true,1);
            assert(!memory.Active && !memory.Confirmed(Double.NaN),"无效时间不能建立或保留化形授权");
            memory.Reset();
            assert(!memory.Active && Double.IsNegativeInfinity(memory.LastEngagedTime),"全局重置清除上一运行的战斗时间");
        }
#if BATTLE_MEMORY_CHECKS
        private static int Main() {
            try{int count=0;Run(delegate(bool value,string name){if(!value)throw new Exception(name);count++;Console.WriteLine(name);});Console.WriteLine(count+" battle memory checks passed.");return 0;}
            catch(Exception error){Console.Error.WriteLine(error);return 1;}
        }
#endif
    }
}
