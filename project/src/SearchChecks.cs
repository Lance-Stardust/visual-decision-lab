using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class SearchChecks {
        private static UnitCandidate Unit(double x,bool moving) {return new UnitCandidate{X=x,Y=.43,Box=new Rectangle((int)(x*960)-15,210,30,22),Confidence=.9,StableFrames=4,MotionConfirmed=moving,MotionTrackId=1,MotionEvidence=moving?"已观察到自主位移":"等待自主位移"};}
        internal static void Run(Action<bool,string> assert,string sampleRoot) {
            var settings=new Settings{Heal=false};var input=new FakeInput();var bot=new Controller(settings,input,0);
            var candidate=Unit(.62,false);var frame=new Observation{Health=.8,Unit=candidate};
            bot.Tick(frame,.1);bot.Tick(frame,.5);bot.Tick(frame,.7);
            assert(bot.Phase==Phase.ObserveTarget && input.Held.Count==0 && input.Steering==0 && !input.LeftHeld,"外观相似的静态物体只停步观察，不移动或试探攻击");
            assert(input.Events.FindAll(e=>e=="tap:Tab").Count==1,"普通候选开始运动观察前已完成该方向的停稳索敌");
            candidate.MotionConfirmed=true;bot.Tick(frame,.8);
            assert(bot.Phase==Phase.Approach && input.Held.Contains(Keys.W),"观察到自主运动后才允许靠近目标");
            candidate.MotionConfirmed=false;bot.Tick(frame,1.0);
            assert(bot.Phase==Phase.ObserveTarget && input.Held.Count==0,"运动确认过期后停下重新观察，不一直追逐");
            var other=Unit(.63,true);other.MotionTrackId=2;frame.Unit=other;bot.Tick(frame,1.2);
            assert(bot.Phase==Phase.Approach && bot.SelectedTarget==other,"观察期间优先选取已独立证实自主移动的其他候选");
            var replacement=Unit(.64,true);replacement.MotionTrackId=3;frame.Unit=replacement;bot.Tick(frame,1.3);
            assert(bot.SelectedTarget==other && !input.Held.Contains(Keys.W),"接近时另一跟踪编号不能继承当前目标身份");

            input=new FakeInput();bot=new Controller(settings,input,0);candidate=Unit(.5,false);frame=new Observation{Health=.8,Unit=candidate};
            bot.Tick(frame,.1);bot.Tick(frame,.5);bot.Tick(frame,.7);bot.Tick(frame,3.4);
            assert(bot.Phase==Phase.Search && !input.LeftHeld,"候选长时间不动则结束观察并继续搜索，不认定为怪物");
            frame.Unit=Unit(.72,false);frame.Navigation=new NavigationFrame{SceneSample=new byte[120],SceneTexture=10,Confidence=.1};
            for(double t=3.5;t<7.6;t+=.1)bot.Tick(frame,t);
            assert(bot.RecoveryCount==1 && bot.Phase==Phase.Search,"失败观察后保留完整前行机会，可积累无位移并触发脱困");
            assert(bot.SelectedTarget==null && bot.SuppressCandidatesUntil>7.6,"脱困开始丢弃受阻候选并记录有限绕行窗口");
            frame.Unit=Unit(.5,true);frame.Unit.MotionTrackId=2;bool acceptedFresh=false;
            for(double t=7.6;t<12.4;t+=.1){bot.Tick(frame,t);acceptedFresh|=bot.Phase==Phase.Approach && bot.SelectedTarget==frame.Unit;}
            assert(acceptedFresh,"承诺的脱困结束后可接受不同跟踪编号的新运动候选，不再全局屏蔽新怪");
            bot.Tick(new Observation{Health=.8,Enemy=new Enemy{X=.5,Y=.6}},12.5);
            assert(bot.Phase==Phase.Combat && input.LeftHeld && !input.Held.Contains(Keys.S) && !input.Held.Contains(Keys.A) && !input.Held.Contains(Keys.D),"脱困冷却仍允许明确怪物接管战斗");
            string coral=Path.GetFullPath(Path.Combine(sampleRoot,"..","runtime","monitor-evidence","fixture-session-b","event-navigation.png"));
            if(File.Exists(coral))using(var source=new Bitmap(coral)) {
                input=new FakeInput();bot=new Controller(settings,input,0);var vision=new Vision(settings);bool pursued=false,confirmed=false;
                for(int i=0;i<18;i++) {
                    double time=.1+i*.2;var observed=vision.Read(source,time,bot.Phase==Phase.ObserveTarget);
                    foreach(var unit in observed.Units)confirmed|=unit.MotionConfirmed;
                    bot.Tick(observed,time);pursued|=bot.Phase==Phase.Approach;
                }
                assert(!confirmed && !pursued,"真实珊瑚误判图静态重放不会通过运动验证或进入主动追逐");
                assert(!input.Events.Contains("tap:Oemtilde"),"真实脱战珊瑚画面化形就绪也不按波浪号");
            }
        }
    }
}
