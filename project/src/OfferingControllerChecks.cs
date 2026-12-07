using System;
namespace QijieFarm {
    internal static class OfferingControllerChecks {
        private static int Fs(FakeInput input){return input.Events.FindAll(e=>e=="tap:F").Count;}
        private static Settings Options(){return new Settings{Heal=false,AutoTeleportReset=false,Transform=false,Interact=true};}
        internal static void Run(Action<bool,string> assert) {
            var input=new FakeInput();var bot=new Controller(Options(),input,0);
            var o=new Observation{Health=1,F=true,Interaction=new InteractionObservation{Visible=true,Kind="Offering",X=.63,Y=.58}};
            for(int i=1;i<50;i++)bot.Tick(o,i*.1);
            assert(Fs(input)==0 && bot.OfferingIgnoredCount==1 && bot.OfferingInteractionBlocked && bot.Phase!=Phase.InteractionWait,"供奉连续可见只忽略一次，无F和开启等待");
            o.Interaction.Kind="Generic";bot.Tick(o,5);o.F=false;bot.Tick(o,5.1);o.F=true;bot.Tick(o,5.4);
            assert(Fs(input)==0 && bot.OfferingInteractionBlocked,"同位置供奉文字漏一帧或短暂闪烁不会变成普通F");
            o.Enemy=new Enemy{X=.7,Y=.55};o.G=true;o.GroundHazard.Visible=true;bot.Tick(o,5.5);
            assert(Fs(input)==0 && bot.AttackRequested && bot.GCueCount==1 && bot.DodgeQCount==1,"屏蔽供奉仍可攻击怪物及响应G/Q");
            o.Enemy=null;o.G=false;o.GroundHazard.Visible=false;o.Interaction.Kind="Opening";bot.Tick(o,5.6);
            assert(Fs(input)==1 && bot.Phase==Phase.InteractionWait && !bot.OfferingInteractionBlocked,"明确换成开启文字后允许新F并完整等待");
            input=new FakeInput();bot=new Controller(Options(),input,0);o.Interaction.Kind="Opening";o.Enemy=new Enemy{X=.7,Y=.55};bot.Tick(o,.1);
            assert(Fs(input)==0 && bot.AttackRequested,"身份未确认的开启先清怪，不能因白底F绕开宝箱规则");
            o.Interaction.Kind="Cauldron";bot.Tick(o,.2);
            assert(Fs(input)==1 && bot.InteractionWaitRemaining==4 && bot.LastInteractionKind=="Cauldron","已确认鼎的开启保留普通交互并静止完整四秒");
            o=new Observation{F=true,Interaction=new InteractionObservation{Visible=true,Kind="Opening",X=.63,Y=.61}};
            o.Objects.Add(new NamedWorldObject{Kind="Cauldron",Name="聚魂玄鼎",X=.55,Y=.575});Vision.AssociateOpening(o);
            assert(o.Interaction.Kind=="Cauldron","近身鼎标签与F开启关联身份");
            o.Interaction.Kind="Opening";o.Objects[0].Y=.30;Vision.AssociateOpening(o);
            assert(o.Interaction.Kind=="Opening","远处鼎不能替附近未知开启解除清怪限制");
            o.Interaction.Kind="Offering";o.Objects[0].Y=.575;Vision.AssociateOpening(o);
            assert(o.Interaction.Kind=="Offering","鼎名或附近宝箱不得覆盖供奉禁用词");
            input=new FakeInput();bot=new Controller(Options(),input,0);
            o=new Observation{Health=1};o.Objects.Add(new NamedWorldObject{Kind="Cauldron",Name="聚魂玄鼎",TrackId=7,StableFrames=2,Confidence=.95,X=.5,Y=.3});
            bot.Tick(o,.1);assert(bot.Phase==Phase.ApproachInteract,"旧鼎目标回归先建立远处鼎的接近状态");
            o.Objects.Clear();o.F=true;o.Interaction=new InteractionObservation{Visible=true,Kind="Opening",X=.63,Y=.61};o.Enemy=new Enemy{X=.6,Y=.55,NameConfirmed=true};
            bot.Tick(o,.2);
            assert(Fs(input)==0 && bot.AttackRequested,"追远鼎时路过未知开启与怪物，旧鼎身份不能绕过宝箱清怪");
        }
    }
}
