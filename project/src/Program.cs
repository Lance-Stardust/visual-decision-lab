using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace QijieFarm {
    internal static class Program {
        [STAThread] private static int Main(string[] args) {
            try {
                Native.SetProcessDPIAware();
                if(args.Length>0 && args[0]=="--self-test") {Tests.Run();return 0;}
                if(args.Length>1 && args[0]=="--diagnose-input") {
                    var report=InputPermissions.ReadProcess(Int32.Parse(args[1]));
                    string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"input-diagnostics.json");
                    using(var stream=File.Create(path))new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(InputPermissionReport)).WriteObject(stream,report);
                    return 0;
                }
                var settings=Settings.Load();
                if(args.Length>1 && args[0]=="--analyze") {
                    using(var source=new Bitmap(args[1])) {
                        int top=args.Length>2?Int32.Parse(args[2]):0;
                        using(var cropped=source.Clone(new Rectangle(0,top,source.Width,source.Height-top),source.PixelFormat)) {
                            var vision=new Vision(settings);vision.Read(cropped);var observation=vision.Read(cropped);
                            string output=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"samples","analysis.png");Directory.CreateDirectory(Path.GetDirectoryName(output));
                            using(var marked=Vision.Annotate(cropped,observation,settings))marked.Save(output);
                            File.WriteAllText(Path.ChangeExtension(output,"txt"),observation.Describe());
                            var details=new StringBuilder();foreach(var unit in observation.Units)details.AppendLine(unit.Box+" confidence="+unit.Confidence.ToString("0.000")+" density="+unit.DarkDensity.ToString("0.000")+" similarity="+unit.Similarity.ToString("0.000"));File.WriteAllText(Path.Combine(Path.GetDirectoryName(output),"units.txt"),details.ToString());
                        }
                    }
                    return 0;
                }
                Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm(settings));return 0;
            } catch(Exception e) {
                File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"error.txt"),e.ToString());
                if(args.Length==0)MessageBox.Show(e.Message,"七界自动战斗",MessageBoxButtons.OK,MessageBoxIcon.Error);
                return 1;
            }
        }
    }
    internal sealed class FakeInput : IInput {
        internal readonly System.Collections.Generic.List<string> Events=new System.Collections.Generic.List<string>();
        internal readonly System.Collections.Generic.List<PointF> Clicks=new System.Collections.Generic.List<PointF>();
        internal readonly System.Collections.Generic.HashSet<Keys> Held=new System.Collections.Generic.HashSet<Keys>();
        internal bool LeftHeld;
        public void Hold(Keys key,bool down) {if(down)Held.Add(key);else Held.Remove(key);Events.Add("hold:"+key+":"+down);}
        public void Left(bool down) {LeftHeld=down;Events.Add("left:"+down);}
        public void Tap(Keys key) {Events.Add("tap:"+key);}
        public void Turn(int dx) {Events.Add("turn:"+dx);}
        internal double Steering;
        public void Steer(double speed) {Steering=speed;Events.Add("steer:"+speed);}
        public void Click(double x,double y) {Events.Add("click");Clicks.Add(new PointF((float)x,(float)y));}
        public void ReleaseAll() {Held.Clear();LeftHeld=false;Steering=0;Events.Add("release");}
    }
    internal static class Tests {
        private static int count;
        private static void Assert(bool value,string label) {if(!value)throw new Exception("测试失败："+label);count++;}
        internal static void Run() {
            Assert(Marshal.SizeOf(typeof(Native.INPUT))==(IntPtr.Size==8?40:28),"SendInput 结构体大小");
            int ownIntegrity=InputPermissions.ReadIntegrity(System.Diagnostics.Process.GetCurrentProcess().Id);
            Assert(ownIntegrity>0,"读取当前进程的实际 Windows 权限级别");
            bool rejected=false;
            try{new InputPermissionReport{ProgramIntegrity=0x2000,GameIntegrity=0x3000,CanSendInput=false}.RequireInput();}catch(InvalidOperationException){rejected=true;}
            Assert(rejected,"普通权限对管理员游戏在发送输入前明确拒绝");
            InputPermissions.ReadProcess(System.Diagnostics.Process.GetCurrentProcess().Id).RequireInput();
            Assert(true,"相同权限的进程通过权限检查");
            var settings=new Settings{Heal=true};
            var camera=new SmoothCamera();camera.SetSpeed(600,0);int totalCamera=0,largestStep=0;
            for(int i=0;i<=20;i++){double time=i*.015;if(i%5==0)camera.SetSpeed(600,time);int dx=camera.Step(time);totalCamera+=dx;largestStep=Math.Max(largestStep,Math.Abs(dx));}
            Assert(totalCamera>80 && totalCamera<180 && largestStep<=12,"转向保持速度并以细小帧步进渐进加速");
            camera.SetSpeed(-600,.31);int reversed=0,largestReverse=0;
            for(int i=21;i<=55;i++){double time=i*.015;if(i%5==0)camera.SetSpeed(-600,time);int dx=camera.Step(time);reversed+=dx;largestReverse=Math.Max(largestReverse,Math.Abs(dx));}
            Assert(reversed<0 && largestReverse<=12,"目标换方向后能平滑反转且无大幅鼠标跳变");
            for(int i=56;i<=110;i++)camera.Step(i*.015);
            Assert(camera.Step(1.68)==0,"视觉控制停止更新后平滑转向自行减速到零");
            camera.Reset();Assert(camera.Step(2)==0 && camera.Step(2.02)==0,"暂停立即清除转向速度和剩余小数位移");
            string configTest=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"config-test.json");
            try {
                foreach(var encoding in new Encoding[]{new UTF8Encoding(false),new UTF8Encoding(true),Encoding.Unicode}) {
                    string json;
                    using(var memory=new MemoryStream()) {
                        new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Settings)).WriteObject(memory,settings);
                        json=Encoding.UTF8.GetString(memory.ToArray());
                    }
                    File.WriteAllText(configTest,json,encoding);
                    var loaded=Settings.LoadFile(configTest);
                    Assert(loaded.WindowTitle==settings.WindowTitle && loaded.Health.W==settings.Health.W && loaded.ObserveOnly==settings.ObserveOnly,"配置兼容无 BOM / UTF-8 BOM / UTF-16 BOM");
                }
            } finally {if(File.Exists(configTest))File.Delete(configTest);}
            using(var image=new Bitmap(960,540)) {
                using(var g=Graphics.FromImage(image))g.Clear(Color.FromArgb(55,65,75));
                var blank=new Vision(settings).Read(image);
                Assert(blank.Health<0 && blank.Enemy==null && blank.Units.Count==0 && !blank.G && !blank.F,"空场景不产生提示或外观目标");
                var r=new Region(.2,.90,.2,.02);
                foreach(var fill in new[]{Color.White,Color.FromArgb(220,130,35),Color.FromArgb(200,35,25)}) {
                    using(var g=Graphics.FromImage(image)) {g.Clear(Color.FromArgb(55,65,75));g.FillRectangle(new SolidBrush(fill),192,486,96,10);}
                    double hp=Vision.ReadHealth(new Pixels(image),r);Assert(hp>.46 && hp<.54,"白/黄/红血条按长度计算");
                }
                using(var g=Graphics.FromImage(image)) {g.Clear(Color.FromArgb(80,100,130));g.FillRectangle(Brushes.White,420,225,80,10);g.FillRectangle(Brushes.Maroon,421,228,78,4);}
                Assert(Vision.FindBars(new Pixels(image),new Rectangle(100,100,700,340),32,150).Count==1,"识别有上下白边的红色血条");
                using(var g=Graphics.FromImage(image)) {g.Clear(Color.FromArgb(80,100,130));g.FillRectangle(Brushes.Maroon,421,228,78,4);}
                Assert(Vision.FindBars(new Pixels(image),new Rectangle(100,100,700,340),32,150).Count==0,"红色背景不被当成血条");
                using(var g=Graphics.FromImage(image)) {g.Clear(Color.FromArgb(80,100,130));g.FillEllipse(Brushes.Black,336,221,33,33);g.FillEllipse(Brushes.White,339,224,27,27);using(var font=new Font("Arial",12,FontStyle.Bold))g.DrawString("G",font,Brushes.Black,344,228);}
                Assert(Vision.CircleCue(new Pixels(image),new Region(336/960.0,221/540.0,33/960.0,33/540.0)),"圆形 G 提示识别");
            }
            var input=new FakeInput();var bot=new Controller(settings,input,0);
            var visibleUnit=new UnitCandidate{X=.72,Y=.42,Box=new Rectangle(680,200,24,22),Confidence=.82,StableFrames=3,Evidence="外观样本",MotionConfirmed=true};
            bot.Tick(new Observation{Health=.8,Unit=visibleUnit},.1);
            Assert(bot.Phase==Phase.Approach && bot.SelectedTarget==visibleUnit && input.Steering>0 && input.Held.Contains(Keys.W),"未锁定且无血条时优先转向并靠近可见模型");
            Assert(!input.LeftHeld && !input.Events.Exists(e=>e=="tap:D1"),"远处外观候选尚未确认时先靠近");
            var shiftedUnit=new UnitCandidate{X=.64,Y=.42,Box=visibleUnit.Box,Confidence=.80,StableFrames=1,Evidence="外观样本",MotionConfirmed=true};
            bot.Tick(new Observation{Health=.8,Unit=shiftedUnit},.2);Assert(bot.Phase==Phase.Approach && bot.SelectedTarget==shiftedUnit,"转向后的候选位置变化不要求重新静止两帧");
            bot.Tick(new Observation{Health=.8},.5);Assert(!input.Held.Contains(Keys.W) && input.Steering==0,"模型短暂遮挡时停止盲目前行");
            bot.Tick(new Observation{Health=.8},1.1);Assert(bot.Phase==Phase.Search,"模型丢失后恢复搜索");
            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(new Observation{Health=.8,Unit=visibleUnit},.1);
            bot.Tick(new Observation{Health=.8,Enemy=new Enemy{X=.5,Y=.65}},.3);
            Assert(bot.Phase==Phase.Combat && input.LeftHeld,"靠近模型时发现敌方血条转入正式战斗");
            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(new Observation{Health=.8,Unit=visibleUnit},.1);bot.Tick(new Observation{Health=.8,Unit=visibleUnit},8.2);
            Assert(bot.Phase==Phase.Search && !input.LeftHeld && input.Held.Count==0,"疑似怪物久未确认时释放输入并放弃");
            bot.Tick(new Observation{Health=.8,Unit=visibleUnit},8.4);Assert(bot.Phase==Phase.Search,"短期忽略刚刚追逐失败的同位置候选");
            input=new FakeInput();bot=new Controller(settings,input,0);
            var enemy=new Observation{Health=.8,Enemy=new Enemy{X=.5,Y=.45},G=true};
            bot.Tick(enemy,.1);bot.Tick(enemy,.3);
            Assert(input.LeftHeld && input.Held.Contains(Keys.W),"战斗按住普攻并靠近远目标");
            Assert(input.Events.FindAll(e=>e=="tap:G").Count==1,"一个持续 G 提示只按一次");
            enemy.G=false;bot.Tick(enemy,.5);bot.Tick(enemy,.9);enemy.G=true;bot.Tick(enemy,1);
            Assert(input.Events.FindAll(e=>e=="tap:G").Count==2,"新出现的 G 再次触发");
            bot.Tick(new Observation{Health=.8,Hud=new HudObservation{BattleEnded=true}},2.5);
            Assert(bot.Phase==Phase.Loot && !input.LeftHeld && input.Held.Count==0,"战斗结束释放鼠标与移动");
            input=new FakeInput();bot=new Controller(settings,input,0);
            var low=new Observation{Health=.4};bot.Tick(low,3);bot.Tick(low,3.8);
            Assert(bot.Phase==Phase.RestMenu && input.Events.Contains("tap:F11"),"战后低血打开动作栏");
            bot.Tick(low,4.7);Assert(bot.Phase==Phase.Resting && input.Events.Contains("click"),"点击已标定调息");
            var full=new Observation{Health=.99};bot.Tick(full,6.8);bot.Tick(full,7.5);
            Assert(bot.Phase==Phase.RestClose && input.Events.Contains("tap:Escape"),"回血完成退出动作栏");
            bot.Tick(full,8.2);Assert(bot.Phase==Phase.Search,"回血后继续寻怪");
            input=new FakeInput();bot=new Controller(settings,input,0);
            bot.Tick(new Observation{Health=.8,F=true,Shield=true},1);
            Assert(!input.Events.Contains("tap:F"),"金色罩子附近不按 F");
            bot.Tick(new Observation{Health=.8,F=true},5);
            Assert(input.Events.Contains("tap:F"),"普通交互提示按 F");
            input=new FakeInput();bot=new Controller(settings,input,0);bot.Tick(low,3);bot.Tick(low,4);bot.Tick(low,5);
            bool timedOut=false;try{bot.Tick(low,41);}catch(InvalidOperationException){timedOut=true;}
            Assert(timedOut && input.Events.Contains("tap:Escape"),"回血失败有超时退出");
            input=new FakeInput();bot=new Controller(settings,input,0);
            var clear=new Observation{Health=.8};bot.Tick(clear,.1);bot.Tick(clear,.3);
            Assert(!input.Held.Contains(Keys.W) && !input.Events.Exists(e=>e.StartsWith("turn:")),"开始搜索先停稳看清当前方向，不突然向右跳转");
            for(double t=.4;t<3;t+=.1)bot.Tick(clear,t);Assert(input.Held.Contains(Keys.W),"停稳观察后执行完整前行段");
            bool observedStop=false,observedNextWalk=false;
            for(double t=3;t<16;t+=.1){bot.Tick(clear,t);if(!input.Held.Contains(Keys.W))observedStop=true;else if(observedStop)observedNextWalk=true;}
            Assert(observedStop && observedNextWalk,"完整前行后查看新方向，并继续下一段探索");
            bot.Tick(new Observation{Health=.8,Enemy=new Enemy{X=.5,Y=.65}},16.1);
            Assert(bot.Phase==Phase.Combat && input.LeftHeld && !input.Held.Contains(Keys.W),"前行中发现近怪立即转为战斗");
            string legacy=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"config-test.json");
            try {
                File.WriteAllText(legacy,"{\"WindowTitle\":\"七界梦谭\",\"Health\":{\"X\":0.317,\"Y\":0.901,\"W\":0.158,\"H\":0.012},\"GCue\":{\"X\":0.349,\"Y\":0.41,\"W\":0.034,\"H\":0.06},\"FCue\":{\"X\":0.609,\"Y\":0.579,\"W\":0.029,\"H\":0.052},\"HealBelow\":0.5,\"HealUntil\":0.94,\"TurnStep\":22,\"SkillInterval\":0.22,\"LootSeconds\":4}",new UTF8Encoding(false));
                var upgraded=Settings.LoadFile(legacy);
                Assert(upgraded.TurnStep==100 && upgraded.SearchWalkSeconds==4 && upgraded.SearchTurnInterval==.18 && upgraded.HealBelow==.5,"旧配置迁移新参数且保留血量阈值");
            } finally {if(File.Exists(legacy))File.Delete(legacy);}
            string monitorTest=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"monitor-test-"+Guid.NewGuid().ToString("N")),monitorSession=null;
            try {
                var monitor=new RuntimeMonitor(settings,monitorTest);
                using(var frame=new Bitmap(960,540))monitor.Update(frame,clear,bot,1,"测试监控");
                string statusPath=Path.Combine(monitorTest,"status.json");
                var serializer=new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(RuntimeStatus));
                RuntimeStatus saved;using(var stream=File.OpenRead(statusPath))saved=(RuntimeStatus)serializer.ReadObject(stream);
                monitorSession=saved.SessionId;
                Assert(saved.Running && saved.Frames==1 && saved.Health==.8 && File.Exists(Path.Combine(monitorTest,"latest.png")),"监控记录真实状态及最新图片");
                var brieflyNamed=new Observation{Health=.8,Enemy=new Enemy{X=.1,Y=.4,NameConfirmed=true,NameKind="小妖",NameDepth=.37}};brieflyNamed.NamedEnemies.Add(new NamedEnemy{Kind="小妖",X=.1,Y=.4});
                using(var frame=new Bitmap(960,540))monitor.Update(frame,brieflyNamed,bot,2.1,"短暂识别名称");
                using(var stream=File.OpenRead(statusPath))saved=(RuntimeStatus)serializer.ReadObject(stream);
                Assert(saved.EnemyTargetKind=="小妖" && saved.EnemyTargetNameDepth==.37,"监控保留候选类别与近远代理，便于核对近怪优先而不冒充实际距离");
                using(var frame=new Bitmap(960,540))monitor.Update(frame,clear,bot,3.2,"名称已离开画面");
                using(var stream=File.OpenRead(statusPath))saved=(RuntimeStatus)serializer.ReadObject(stream);
                Assert(saved.VisibleNamedEnemies==0 && saved.NamedEnemyFrames==1,"短暂识别名称后累计帧数仍保留，监控不会把瞬时零当成从未识别");
                var stalledBot=new Controller(new Settings{Heal=false,AutoTeleportReset=false,Transform=false},new FakeInput(),0);
                var blockedObservation=new Observation{Health=1,G=true,Navigation=new NavigationFrame{SceneSample=new byte[120],SceneTexture=10,
                    GroundMeasured=true,GroundConfidence=.85,Confidence=.9,CenterRisk=.9,LeftRisk=.8,RightRisk=.8}};
                for(int i=1;i<=650;i++)stalledBot.Tick(blockedObservation,i*.1);
                using(var frame=new Bitmap(960,540))monitor.Update(frame,blockedObservation,stalledBot,65.1,stalledBot.Status);
                using(var stream=File.OpenRead(statusPath))saved=(RuntimeStatus)serializer.ReadObject(stream);
                Assert(saved.StuckDetected && saved.StuckCount==1 && saved.UnresolvedRecoveryCycles==3 && saved.RecoveryEpisodeSeconds>30 && !String.IsNullOrEmpty(saved.StallReason),"监控区分持续局部受困与短时前进低进展，不因停步清空告警");
                Assert(saved.NavigationProbeCount>0 && saved.GCueCount==1,"监控记录受困停稳索敌与可见G单次尝试");
                var cueInput=new FakeInput();var cueBot=new Controller(new Settings{Heal=false,AutoTeleportReset=false,Transform=false},cueInput,0);
                var urgent=new Observation{Health=.8,G=true,Enemy=new Enemy{X=.7,Y=.6},GroundHazard=new GroundHazardObservation{Visible=true,Confidence=.9,Evidence="test-ground-outline"}};
                urgent.Navigation=new NavigationFrame{ReachabilityMeasured=true,LeftReachable=.2,CenterReachable=.8,RightReachable=.7,LeftDropRisk=.9,TerrainEvidence="test-connected-front-and-left-gap"};
                urgent.Hud.FollowupGConfidence=.95;urgent.Hud.FollowupGEvidence="test-white-circle-G";cueBot.Tick(urgent,.1);
                urgent.TransparentRegions.Add(new Rectangle(400,200,160,180));urgent.ReviewedIgnoredCandidates=2;urgent.ReviewedVisionMilliseconds=12;
                urgent.Objects.Add(new NamedWorldObject{Kind="Collectible",Name="青绿采集物",X=.3,Y=.5,TrackId=1});
                using(var frame=new Bitmap(960,540))monitor.Update(frame,urgent,cueBot,66.2,cueBot.Status);
                using(var stream=File.OpenRead(statusPath))saved=(RuntimeStatus)serializer.ReadObject(stream);
                Assert(saved.ProgramVersion=="0.5.20" && saved.GroundHazardVisible && saved.DodgeQCount==1 && saved.FollowupGConfidence==.95 && saved.GroundHazardEvidence=="test-ground-outline","监控保留本版黄圈Q与白圈G的识别依据和输入次数");
                Assert(saved.TransparentRegionCount==1 && saved.ReviewedIgnoredCandidates==2 && saved.VisibleCollectibles==1 && saved.ReviewedVisionMilliseconds==12,"监控区分透明模型排除、人工背景排除以及可见低优先级采集物");
                Assert(saved.AttackRequested && saved.SkillAttemptCount==1,"监控能区分侧怪时程序已经请求攻击与未发送动作");
                Assert(saved.TargetFocusActive && saved.TargetFocusGeneration>0 && saved.TargetFocusX>=0 && !String.IsNullOrEmpty(saved.TargetFocusReason),"监控保留当前战斗焦点和保持原因，便于核对切换目标");
                Assert(saved.ReachabilityMeasured && saved.CenterReachable==.8 && saved.LeftDropRisk==.9 && saved.TerrainEvidence=="test-connected-front-and-left-gap","监控区分脚边连通通路与各方向断层风险");
                monitor.Stop("测试暂停");using(var stream=File.OpenRead(statusPath))saved=(RuntimeStatus)serializer.ReadObject(stream);
                Assert(!saved.Running && saved.Error=="测试暂停","停止时写入监控停止状态");
                string archive=Path.Combine(monitorTest,"sessions",monitorSession);
                RuntimeStatus archived;using(var stream=File.OpenRead(Path.Combine(archive,"final.json")))archived=(RuntimeStatus)serializer.ReadObject(stream);
                Assert(archived.SessionId==saved.SessionId && !archived.Running && archived.FrameUtc==saved.FrameUtc && File.Exists(Path.Combine(archive,"final.png")),"每轮末态按会话独立留存，保留截图原时间而非冒充停止瞬间");
            } finally {
                foreach(var name in new[]{"status.json","status.json.tmp","latest.png","latest.png.tmp"}) {string path=Path.Combine(monitorTest,name);if(File.Exists(path))File.Delete(path);}
                if(monitorSession!=null){string archive=Path.Combine(monitorTest,"sessions",monitorSession);foreach(var name in new[]{"final.json","final.png"}){string path=Path.Combine(archive,name);if(File.Exists(path))File.Delete(path);}if(Directory.Exists(archive))Directory.Delete(archive,false);}
                string sessions=Path.Combine(monitorTest,"sessions");if(Directory.Exists(sessions))Directory.Delete(sessions,false);
                if(Directory.Exists(monitorTest))Directory.Delete(monitorTest,false);
            }
            string sampleRoot=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","samples"));
            NavigationChecks.Run(Assert);
            Navigation0520Checks.Run(Assert);
            SearchPlannerChecks.Run(Assert);
            NearbyScanChecks.Run(Assert);
            MotionChecks.Run(Assert,sampleRoot);
            UnitReviewed0520Checks.Run(Assert,sampleRoot,Path.Combine(Path.GetDirectoryName(sampleRoot),"models"));
            HealthChecks.Run(Assert,sampleRoot);
            HudChecks.Run(Assert,sampleRoot);
            GroundHazardChecks.Run(Assert,sampleRoot);
            GroundHazardControllerChecks.Run(Assert);
            InterruptControllerChecks.Run(Assert);
            EdgeEnemyChecks.Run(Assert,sampleRoot);
            TabAttackChecks.Run(Assert);
            CombatTargetFocusChecks.Run(Assert);
            TradeControllerChecks.Run(Assert,sampleRoot);
            OfferingControllerChecks.Run(Assert);
            FOpeningChecks.Run(Assert,sampleRoot,Path.Combine(Path.GetDirectoryName(sampleRoot),"models"));
            TradeInteractionChecks.Run(Assert,Path.Combine(Path.GetDirectoryName(sampleRoot),"models"),sampleRoot);
            ChestChecks.Run(Assert,sampleRoot,Path.Combine(Path.GetDirectoryName(sampleRoot),"models"));
            GoldPuzzleChecks.Run(Assert,sampleRoot);
            ReviewedWorldChecks.Run(Assert,sampleRoot,Path.Combine(Path.GetDirectoryName(sampleRoot),"models"));
            SurvivalChecks.Run(Assert);
            SearchChecks.Run(Assert,sampleRoot);
            ControllerScanChecks.Run(Assert);
            BattleMemoryChecks.Run(Assert);
            Controller054Checks.Run(Assert);
            ResetReview0519Checks.Run(Assert);
            PositionResetChecks.Run(Assert);
            InteractionMapChecks.Run(Assert,sampleRoot);
            MapWhitelistChecks.Run(Assert,sampleRoot);
            DamageWatchChecks.Run(Assert);
            NamedObjectVisionChecks.Run(Assert,Path.Combine(Path.GetDirectoryName(sampleRoot),"models"),sampleRoot);
            MonsterNameVisionChecks.Run(Assert,sampleRoot);
            Names0520Checks.Run(Assert,sampleRoot);
            ObjectApproachChecks.Run(Assert);
            CollectibleControllerChecks.Run(Assert);
            WorldObjectTrackerChecks.Run(Assert);
            NamedEnemySelectionChecks.Run(Assert,sampleRoot);
            EnemyPriority0520Checks.Run(Assert);
            Selection0520Checks.Run(Assert);
            WorldNameRegionChecks.Run(Assert,sampleRoot);
            SideEnemyControllerChecks.Run(Assert,sampleRoot);
            CombatNavigationChecks.Run(Assert);
            EscapeControllerChecks.Run(Assert);
            StuckTargetAimChecks.Run(Assert);
            ExtraCombatChecks.Run(Assert);
            InteractionWaitChecks.Run(Assert);
            CaptureControllerChecks.Run(Assert);
            CaptureEvidenceChecks.Run(Assert);
            CaptureInteractionChecks.Run(Assert,sampleRoot);
            TransformIconChecks.Run(Assert,sampleRoot);
            string field=Path.Combine(sampleRoot,"field-unlocked.png");
            if(File.Exists(field))using(var source=new Bitmap(field))using(var cropped=source.Clone(new Rectangle(0,31,source.Width,source.Height-31),source.PixelFormat)) {
                var vision=new Vision(settings);vision.Read(cropped);var result=vision.Read(cropped);
                Assert(result.Enemy==null && result.Unit!=null && Math.Abs(result.Unit.X-.51)<.04 && result.Unit.Y>.30 && result.Unit.Y<.39,"实景未锁定怪物外观优先于草丛及画面中的玩家");
                Assert(result.Health>.85 && result.Health<1,"当前实景血条在小幅垂直偏移后仍识别正常");
            }
            string menu=Path.Combine(sampleRoot,"menu-regression.png");
            if(File.Exists(menu))using(var source=new Bitmap(menu))using(var cropped=source.Clone(new Rectangle(0,31,source.Width,source.Height-31),source.PixelFormat)) {
                var vision=new Vision(settings);vision.Read(cropped);var result=vision.Read(cropped);Assert(result.Unit==null && result.Units.Count==0,"菜单卡片不被当成可接近的怪物模型");
            }
            string previousFrame=Path.Combine(sampleRoot,"combat-regression.png");
            if(File.Exists(previousFrame))using(var source=new Bitmap(previousFrame)) {
                double health=Vision.ReadHealthAligned(new Pixels(source),settings.Health);Assert(health>.55 && health<.80,"上一轮未识别的真实血条可读取约 68% 血量");
            }
            File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"self-test.txt"),count+" 项检查通过。"+Environment.NewLine+"所有控制器测试使用模拟输入，未向游戏发送任何按键。");
        }
    }
}
