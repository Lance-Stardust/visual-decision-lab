using System;
using System.Collections.Generic;

namespace QijieFarm {
    internal static class WorldObjectTrackerChecks {
        private static NamedWorldObject Item(string kind,double x,double y) {
            return new NamedWorldObject{Kind=kind,Name=kind=="Lantern"?"神秘妖啼灯":"聚魂玄鼎",X=x,Y=y,Confidence=.95};
        }
        private static List<NamedWorldObject> Items(params NamedWorldObject[] items){return new List<NamedWorldObject>(items);}
        internal static void Run(Action<bool,string> assert) {
            var tracker=new WorldObjectTracker();
            var left=Item("Lantern",.2,.4);var right=Item("Lantern",.7,.4);
            tracker.Update(Items(left,right),0,0,0,0);
            int leftId=left.TrackId,rightId=right.TrackId;
            assert(leftId>0 && rightId>0 && leftId!=rightId && left.StableFrames==1 && right.StableFrames==1,"同时出现的两个同名灯笼获得不同轨迹，首帧均未稳定");
            var rightNext=Item("Lantern",.71,.4);var leftNext=Item("Lantern",.21,.4);
            tracker.Update(Items(rightNext,leftNext),.2,0,0,0);
            assert(leftNext.TrackId==leftId && rightNext.TrackId==rightId && leftNext.StableFrames==2 && rightNext.StableFrames==2,"同类实例检测顺序交换时仍按位置保持各自身份和稳定帧");

            tracker=new WorldObjectTracker();var original=Item("Lantern",.5,.4);tracker.Update(Items(original),0,0,0,0);int originalId=original.TrackId;
            var first=Item("Lantern",.501,.4);var second=Item("Lantern",.51,.4);tracker.Update(Items(first,second),.2,0,0,0);
            assert(first.TrackId==originalId && second.TrackId!=originalId && first.TrackId!=second.TrackId,"一条旧轨迹在同一帧只能匹配一个实例，不被两个相近检测重复占用");
            assert(first.StableFrames==2 && second.StableFrames==1,"新出现的第二实例不能继承旧实例的稳定帧数");
            var cauldron=Item("Cauldron",.501,.4);tracker.Update(Items(cauldron),.4,0,0,0);
            assert(cauldron.TrackId!=first.TrackId && cauldron.TrackId!=second.TrackId && cauldron.StableFrames==1,"同一位置出现另一类型物体时不复用灯笼轨迹");

            tracker=new WorldObjectTracker();original=Item("Lantern",.25,.35);tracker.Update(Items(original),0,0,0,0);originalId=original.TrackId;
            var shifted=Item("Lantern",.53,.43);tracker.Update(Items(shifted),.2,.28,.08,.9);
            assert(shifted.TrackId==originalId && shifted.StableFrames==2,"可信整体镜头位移补偿使静物大于原匹配半径的屏幕位移仍保持身份");
            var shiftedBack=Item("Lantern",.23,.38);tracker.Update(Items(shiftedBack),.4,-.30,-.05,.9);
            assert(shiftedBack.TrackId==originalId && shiftedBack.StableFrames==3,"反向水平和垂直镜头位移也使用同一补偿方向");

            tracker=new WorldObjectTracker();original=Item("Lantern",.25,.35);tracker.Update(Items(original),0,0,0,0);originalId=original.TrackId;
            shifted=Item("Lantern",.53,.43);tracker.Update(Items(shifted),.2,.28,.08,.44);
            assert(shifted.TrackId!=originalId && shifted.StableFrames==1,"低置信度整体运动不把远处另一实例强行关联到旧物体");
            tracker=new WorldObjectTracker();original=Item("Lantern",.25,.35);tracker.Update(Items(original),0,0,0,0);originalId=original.TrackId;
            shifted=Item("Lantern",.53,.43);tracker.Update(Items(shifted),1.2,.28,.08,.9);
            assert(shifted.TrackId!=originalId,"超过一秒的帧间隔不沿用可能过期的镜头运动量");

            tracker=new WorldObjectTracker();original=Item("Lantern",.5,.4);tracker.Update(Items(original),0,0,0,0);originalId=original.TrackId;
            var visible=Item("Lantern",.5,.4);tracker.Update(Items(visible),.2,0,0,0);
            tracker.Update(Items(),.4,0,0,0);
            var reappeared=Item("Lantern",.51,.4);tracker.Update(Items(reappeared),.6,0,0,0);
            assert(reappeared.TrackId==originalId && reappeared.StableFrames==3,"短暂遮挡后同物体保留身份和之前的稳定帧");
            tracker.Update(Items(),1,0,0,0);tracker.Update(Items(),1.5,0,0,0);
            reappeared=Item("Lantern",.51,.4);tracker.Update(Items(reappeared),2,0,0,0);
            assert(reappeared.TrackId==originalId && reappeared.StableFrames==1,"遮挡较久但未超轨迹寿命时保留身份并重新确认稳定性");
            var stableAgain=Item("Lantern",.51,.4);tracker.Update(Items(stableAgain),2.2,0,0,0);
            assert(stableAgain.TrackId==originalId && stableAgain.StableFrames==2,"较长遮挡后的第二个有效检测重新达到两帧稳定");

            tracker=new WorldObjectTracker();original=Item("Lantern",.2,.4);tracker.Update(Items(original),0,0,0,0);originalId=original.TrackId;
            tracker.Update(Items(),.2,.15,0,.9);tracker.Update(Items(),.4,.15,0,.9);
            reappeared=Item("Lantern",.65,.4);tracker.Update(Items(reappeared),.6,.15,0,.9);
            assert(reappeared.TrackId==originalId,"遮挡期间的可信镜头位移也补偿旧轨迹，重新出现不会轻易更换身份");

            tracker=new WorldObjectTracker();original=Item("Lantern",.5,.4);tracker.Update(Items(original),0,0,0,0);originalId=original.TrackId;
            for(int i=1;i<=17;i++)tracker.Update(Items(),i*.5,0,0,0);
            reappeared=Item("Lantern",.5,.4);tracker.Update(Items(reappeared),8.6,0,0,0);
            assert(reappeared.TrackId>originalId && reappeared.StableFrames==1,"持续读取但物体离开超过八秒时创建新身份，不复用过期轨迹ID");

            tracker=new WorldObjectTracker();original=Item("Lantern",.5,.4);tracker.Update(Items(original),0,0,0,0);originalId=original.TrackId;
            reappeared=Item("Lantern",.5,.4);tracker.Update(Items(reappeared),2.1,0,0,0);
            assert(reappeared.TrackId>originalId && reappeared.StableFrames==1,"读取中断超过两秒后重新观察时不复用旧身份");
            int beforeClear=reappeared.TrackId;tracker.Clear();
            var afterMap=Item("Lantern",.5,.4);tracker.Update(Items(afterMap),2.3,0,0,0);
            assert(afterMap.TrackId>beforeClear && afterMap.StableFrames==1,"地图或死亡触发Clear后不会复用此前已访问物体的ID");
            beforeClear=afterMap.TrackId;tracker.Clear();tracker.Clear();
            afterMap=Item("Lantern",.5,.4);tracker.Update(Items(afterMap),0,0,0,0);
            assert(afterMap.TrackId>beforeClear && afterMap.StableFrames==1,"重复清理或重新计时也不重置ID分配器造成已访问记录碰撞");

            tracker=new WorldObjectTracker();original=Item("Lantern",.5,.4);tracker.Update(Items(original),10,0,0,0);originalId=original.TrackId;
            var reversedClock=Item("Lantern",.5,.4);tracker.Update(Items(reversedClock),9.9,0,0,0);
            assert(reversedClock.TrackId>originalId && reversedClock.StableFrames==1,"时钟回退清除旧关联，但新轨迹仍使用全新ID");

            tracker=new WorldObjectTracker();original=Item("Lantern",.2,.4);tracker.Update(Items(original),0,0,0,0);originalId=original.TrackId;
            var distant=Item("Lantern",.6,.4);tracker.Update(Items(distant),.2,0,0,0);
            assert(distant.TrackId!=originalId && distant.StableFrames==1,"无镜头运动证据时相隔较远的同名物体不会共用访问记录");

            tracker=new WorldObjectTracker();original=Item("Lantern",.5,.4);tracker.Update(Items(original),0,0,0,0);originalId=original.TrackId;
            visible=Item("Lantern",.5,.4);tracker.Update(Items(visible),.2,0,0,0);
            tracker.Pause(.4);tracker.Pause(.6);
            afterMap=Item("Lantern",.5,.4);tracker.Update(Items(afterMap),.8,.4,.1,.9);
            assert(afterMap.TrackId==originalId && afterMap.StableFrames==3,"短地图暂停保持物体身份，地图帧不增加稳定帧且恢复首帧不套用地图位移");

            tracker=new WorldObjectTracker();original=Item("Lantern",.5,.4);tracker.Update(Items(original),0,0,0,0);originalId=original.TrackId;
            tracker.Pause(.5);
            afterMap=Item("Lantern",.5,.4);tracker.Update(Items(afterMap),4,.3,0,.9);
            assert(afterMap.TrackId==originalId && afterMap.StableFrames==1,"显式地图暂停期间超过普通缺帧上限但不足八秒时保留身份并重新确认稳定性");
            stableAgain=Item("Lantern",.52,.4);tracker.Update(Items(stableAgain),4.2,.02,0,.9);
            assert(stableAgain.TrackId==originalId && stableAgain.StableFrames==2,"地图返回后下一帧恢复正常位置跟踪和两帧稳定判据");

            tracker=new WorldObjectTracker();original=Item("Lantern",.5,.4);tracker.Update(Items(original),0,0,0,0);originalId=original.TrackId;
            for(int i=1;i<=18;i++)tracker.Pause(i*.5);
            afterMap=Item("Lantern",.5,.4);tracker.Update(Items(afterMap),9.2,0,0,0);
            assert(afterMap.TrackId>originalId && afterMap.StableFrames==1,"长时间停留地图不会刷新最后见到物体的时间，超过八秒必须换新身份");

            tracker=new WorldObjectTracker();original=Item("Lantern",.5,.4);tracker.Update(Items(original),0,0,0,0);originalId=original.TrackId;
            tracker.Pause(.5);tracker.Clear();
            afterMap=Item("Lantern",.5,.4);tracker.Update(Items(afterMap),.7,0,0,0);
            assert(afterMap.TrackId>originalId && afterMap.StableFrames==1,"地图暂停后出现死亡或加载的Clear仍丢弃旧世界身份");
        }
    }
}
