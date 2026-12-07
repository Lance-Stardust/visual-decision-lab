using System;

namespace QijieFarm {
    internal static class PositionResetChecks {
        private static Observation Map(string id) {
            return new Observation{Map=new MapObservation{Visible=true,DestinationFound=true,DestinationId=id,
                DestinationName=id=="duanhong"?"断虹墟":"归云川",DestinationX=id=="duanhong"?.6224:.6182,
                DestinationY=id=="duanhong"?.6694:.9065,TeleportX=.856,TeleportY=.899}};
        }
        private static void Select(Observation o,string id,bool verified) {
            o.Map.DestinationSelected=true;o.Map.TeleportReady=true;o.Map.SelectedDestinationId=id;o.Map.SelectedPointVerified=verified;
        }
        internal static void Run(Action<bool,string> assert) {
            foreach(string id in new[]{"duanhong","guiyun"}) {
                var input=new FakeInput();var reset=new PositionReset();reset.Start(60,input);
                assert(reset.Active && input.Events.Contains("tap:M") && !input.LeftHeld,"一分钟重置释放动作后打开地图");
                var map=Map(id);map.Map.DestinationFound=false;
                reset.Tick(map,61,input);reset.Tick(map,62,input);
                assert(input.Clicks.Count==0,"地图可见但白名单点未确认时不盲点");
                map.Map.DestinationFound=true;reset.Tick(map,63,input);reset.Tick(map,63.2,input);
                assert(input.Clicks.Count==1 && Math.Abs(input.Clicks[0].X-map.Map.DestinationX)<.00001 &&
                    Math.Abs(input.Clicks[0].Y-map.Map.DestinationY)<.00001 && reset.DestinationId==id,"只点击视觉确认的允许漩涡并锁定本次地点身份");
                Select(map,id,false);reset.Tick(map,63.5,input);
                assert(reset.TeleportClicks==0,"同名面板和按钮没有允许点选中框不能传送");
                Select(map,id=="duanhong"?"guiyun":"duanhong",true);reset.Tick(map,63.8,input);
                assert(reset.TeleportClicks==0,"其它允许点的选中框也不能替换本次已点击的地点");
                Select(map,id,true);reset.Tick(map,64,input);reset.Tick(map,64.4,input);reset.Tick(map,65,input);
                assert(reset.TeleportClicks==1 && input.Clicks.Count==2 && reset.Stage=="WaitArrival","本轮点击后对应选中证据稳定，传送按钮只点击一次");
                reset.Tick(new Observation{Health=-1},67,input);
                assert(reset.Arrivals==0 && input.Held.Count==0,"加载未恢复血条时等待，不发送移动攻击");
                var field=new Observation{Health=.8};reset.Tick(field,68,input);reset.Tick(field,69.1,input);
                assert(reset.Arrivals==1 && !reset.Active && reset.Stage=="Completed" && input.Held.Count==0 && input.Steering==0,
                    "场景稳定后交回正常导航，不沿旧地图固定向右盲走");
            }
            var blockedInput=new FakeInput();var blocked=new PositionReset();blocked.Start(0,blockedInput);
            var preselected=Map("guiyun");preselected.Map.DestinationFound=false;Select(preselected,"guiyun",true);
            blocked.Tick(preselected,.1,blockedInput);blocked.Tick(preselected,.6,blockedInput);blocked.Tick(preselected,1,blockedInput);
            assert(blockedInput.Clicks.Count==0,"已有同名面板不能跳过本轮白名单节点点击而直接传送");
            foreach(string id in new[]{"mingcang","player-arrow","bottom-right","",null}) {
                var input=new FakeInput();var reset=new PositionReset();reset.Start(0,input);var map=Map(id);Select(map,id,true);
                reset.Tick(map,.1,input);reset.Tick(map,.5,input);reset.Tick(map,1,input);reset.Tick(map,11,input);
                assert(input.Clicks.Count==0 && reset.Failures==1 && input.Events.Contains("tap:Escape"),"非允许身份不可点击，包括旧地图/人物箭头/右下禁点："+id);
            }
            foreach(double invalid in new[]{-1.0,0,1,Double.NaN,Double.PositiveInfinity}) {
                var input=new FakeInput();var reset=new PositionReset();reset.Start(0,input);var map=Map("duanhong");map.Map.DestinationX=invalid;
                reset.Tick(map,.1,input);reset.Tick(map,1,input);assert(input.Clicks.Count==0,"无效目的地坐标不能发出点击");
            }
            var timeoutInput=new FakeInput();var timeout=new PositionReset();timeout.Start(0,timeoutInput);
            var selected=Map("duanhong");timeout.Tick(selected,.1,timeoutInput);timeout.Tick(selected,.2,timeoutInput);
            Select(selected,"duanhong",true);timeout.Tick(selected,.3,timeoutInput);timeout.Tick(selected,.7,timeoutInput);timeout.Tick(selected,32,timeoutInput);
            assert(!timeout.Active && timeout.Failures==1 && timeout.TeleportClicks==1 && timeoutInput.Events.Contains("tap:Escape"),"传送界面不消失则超时退出，不循环传送");
            var missingInput=new FakeInput();var missing=new PositionReset();missing.Start(0,missingInput);missing.Tick(new Observation(),6,missingInput);
            assert(!missing.Active && missing.Failures==1 && missingInput.Clicks.Count==0,"地图未打开时超时退出，不点击");
            var deadInput=new FakeInput();var dead=new PositionReset();dead.Start(0,deadInput);dead.Tick(new Observation{Hud=new HudObservation{DeathVisible=true}},1,deadInput);
            assert(!dead.Active && deadInput.Held.Count==0 && deadInput.Clicks.Count==0,"地图重置期间死亡立即取消");
        }
    }
}
