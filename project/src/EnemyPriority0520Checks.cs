using System;
using System.Collections.Generic;
using System.Drawing;

namespace QijieFarm {
    internal static class EnemyPriority0520Checks {
        private static NamedEnemy Name(string kind,double x,double y) {
            return new NamedEnemy{Kind=kind,X=x,Y=y,Box=new Rectangle((int)(x*960)-10,(int)(y*540)-4,20,8),Confidence=.95};
        }
        internal static void Run(Action<bool,string> assert) {
            var empty=new List<Rectangle>();
            var near=Name("小妖",.96,.58);var farBoss=Name("头目",.50,.36);
            var names=new List<NamedEnemy>{farBoss,near};
            assert(Vision.PreferNamedEnemy(names,empty,960,540).X==near.X,"B10优先级：明显更近的屏缘小妖优于远处中央头目");
            var sameDepthBoss=Name("头目",.90,.57);names.Add(sameDepthBoss);
            assert(Vision.PreferNamedEnemy(names,empty,960,540).NameKind=="头目","B08优先级：相近头部深度的一组怪优先头目");
            names.Reverse();assert(Vision.PreferNamedEnemy(names,empty,960,540).X==sameDepthBoss.X,"近处优先组与输入枚举顺序无关");
            names=new List<NamedEnemy>{Name("小妖",.03,.49),Name("小妖",.5,.40)};
            assert(Vision.PreferNamedEnemy(names,empty,960,540).X==.03,"侧面较近小妖不被中央面向加分掩盖");
            names=new List<NamedEnemy>{Name("小妖",.50,.40),Name("小妖",.80,.415)};
            var chosen=Vision.PreferNamedEnemy(names,empty,960,540);
            var bars=new List<Rectangle>{new Rectangle(460,225,40,4)};
            assert(Vision.PreferNamedEnemy(names,bars,960,540).X==chosen.X,"出现相邻敌条不改变名称近远代理，避免血条出现引起优先级跳动");
            names=new List<NamedEnemy>{Name("小妖",.9,.58),Name("头目",.5,.50),Name("小妖",.7,.54)};
            assert(Vision.PreferNamedEnemy(names,empty,960,540).X==.9,"同层比较基于最近深度，不能由中间候选链条把远头目带入近处组");
        }
    }
}
