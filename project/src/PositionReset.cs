using System;
using System.Windows.Forms;

namespace QijieFarm {
    // Each click depends on the observed map destination/button, never a blind fixed coordinate.
    internal sealed class PositionReset {
        internal bool Active {get;private set;}
        internal string Stage {get;private set;}
        internal string Note {get;private set;}
        internal int Attempts {get;private set;}
        internal int TeleportClicks {get;private set;}
        internal int Arrivals {get;private set;}
        internal int Failures {get;private set;}
        internal double Steering {get;private set;}
        internal string DestinationId {get;private set;}
        internal string DestinationName {get;private set;}
        private double entered,started,stableSince=-1,lastClick=-100;
        private int pointClicks;
        private void Change(string stage,double now){Stage=stage;entered=now;stableSince=-1;}
        internal void Start(double now,IInput input) {
            input.ReleaseAll();Active=true;Attempts++;started=now;pointClicks=0;lastClick=-100;
            DestinationId="";DestinationName="";
            Change("OpenMap",now);Note="一分钟未交战：打开地图重置位置";input.Tap(Keys.M);
        }
        internal void Cancel(IInput input,string reason) {input.ReleaseAll();Active=false;Steering=0;Stage="Cancelled";Note=reason;}
        private void Fail(double now,IInput input,bool mapVisible,string reason) {
            input.ReleaseAll();if(mapVisible)input.Tap(Keys.Escape);
            Active=false;Steering=0;Failures++;Stage="Failed";Note=reason;
        }
        internal void Tick(Observation o,double now,IInput input) {
            if(!Active)return;
            input.ReleaseAll();
            Steering=0;
            if(o.Hud.DeathVisible){Cancel(input,"重置期间死亡，转入复活");return;}
            if(now-started>45){Fail(now,input,o.Map.Visible,"传送等待超时，稍后重新寻找");return;}
            if(Stage=="OpenMap") {
                if(o.Map.Visible){Change("SelectDestination",now);Note="定位断虹墟左下或归云川右侧的指定漩涡";}
                else if(now-entered>5)Fail(now,input,false,"未识别到地图，取消本次重置");
                return;
            }
            if(Stage=="SelectDestination") {
                if(!o.Map.Visible){Fail(now,input,false,"地图意外关闭，取消本次重置");return;}
                // A panel title alone is insufficient: the disallowed nearby
                // node can have the same name. Require our own verified node
                // click plus selection brackets at that exact allowed node.
                if(pointClicks>0 && Allowed(DestinationId) && o.Map.SelectedPointVerified &&
                    o.Map.SelectedDestinationId==DestinationId && o.Map.DestinationSelected && o.Map.TeleportReady &&
                    ValidPoint(o.Map.TeleportX,o.Map.TeleportY)) {
                    if(stableSince<0)stableSince=now;
                    if(now-stableSince>=.3) {
                        input.Click(o.Map.TeleportX,o.Map.TeleportY);TeleportClicks++;
                        Change("WaitArrival",now);Note="已点击指定地点传送，等待场景恢复";
                    }
                }else {
                    stableSince=-1;
                    if(o.Map.DestinationFound && Allowed(o.Map.DestinationId) &&
                        (pointClicks==0 || o.Map.DestinationId==DestinationId) &&
                        ValidPoint(o.Map.DestinationX,o.Map.DestinationY) && now-lastClick>=1.5 && pointClicks<3) {
                        input.Click(o.Map.DestinationX,o.Map.DestinationY);lastClick=now;pointClicks++;
                        DestinationId=o.Map.DestinationId;DestinationName=o.Map.DestinationName;
                        Note="已选择"+DestinationName+"指定漩涡，等待选中标记与同名面板";
                    }
                }
                if(Stage=="SelectDestination" && now-entered>10)Fail(now,input,true,"指定传送点或传送按钮未确认，取消本次重置");
                return;
            }
            if(Stage=="WaitArrival") {
                // HUD reappearance confirms an arrival-like screen, not a world coordinate.
                if(!o.Map.Visible && o.Health>=0 && now-entered>=3) {
                    if(stableSince<0)stableSince=now;
                    if(now-stableSince>=1){Arrivals++;Active=false;Stage="Completed";Note="地图消失且场景恢复，重新观察前路并寻找怪物";}
                }else stableSince=-1;
                if(now-entered>30)Fail(now,input,o.Map.Visible,"传送后场景未恢复，取消本次重置");
                return;
            }
        }
        private static bool Allowed(string id){return id=="duanhong" || id=="guiyun";}
        private static bool ValidPoint(double x,double y){return x>0 && x<1 && y>0 && y<1;}
    }
}
