using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace QijieFarm {
    internal sealed class MainForm : Form {
        private readonly Settings settings;
        private CheckBox observe,move,heal,interact,visualSearch,autoRevive,transform,avoidObstacles,teleportReset;
        private NumericUpDown threshold,turnStep,walkSeconds;
        private Label status,reading;
        private TextBox log;
        private Button start,calibrate;
        private volatile bool running,closing;
        private Thread worker;
        private IntPtr game;
        private Bitmap calibrationImage;
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        private DateTime countdown;
        private bool pendingStart,pendingCapture;
        internal MainForm(Settings settings) {
            this.settings=settings;settings.Heal=false;Text="七界自动战斗 · 原型 0.5.20";ClientSize=new Size(660,635);MinimumSize=Size;StartPosition=FormStartPosition.CenterScreen;Font=new Font("Microsoft YaHei UI",10);BackColor=Color.FromArgb(245,247,250);
            var title=new Label{Text="七界自动战斗",Font=new Font(Font.FontFamily,20,FontStyle.Bold),Location=new Point(24,18),AutoSize=true};Controls.Add(title);
            Controls.Add(new Label{Text="F8 开始 / 暂停    ·    F9 停止    ·    切出游戏自动暂停",Location=new Point(26,62),AutoSize=true});
            observe=Check("只观察画面（不发送按键）",26,101,settings.ObserveOnly);
            move=Check("允许自动移动找怪、拾取",26,136,settings.MoveToFind);
            visualSearch=Check("优先靠近可见怪物模型",320,136,settings.VisualSearch);
            Controls.Add(new Label{Text="转向速度",Location=new Point(26,173),AutoSize=true});
            turnStep=new NumericUpDown{Location=new Point(103,169),Width=65,Minimum=1,Maximum=400,Value=settings.TurnStep};Controls.Add(turnStep);
            Controls.Add(new Label{Text="找怪前行上限",Location=new Point(250,173),AutoSize=true});
            walkSeconds=new NumericUpDown{Location=new Point(372,169),Width=65,Minimum=.5m,Maximum=20,DecimalPlaces=1,Increment=.5m,Value=(decimal)settings.SearchWalkSeconds};Controls.Add(walkSeconds);
            Controls.Add(new Label{Text="秒",Location=new Point(447,173),AutoSize=true});
            heal=Check("自动调息（本版停用）",26,211,false);heal.Enabled=false;
            interact=Check("靠近灯鼎宝箱 / F 交互",320,211,settings.Interact);
            Controls.Add(new Label{Text="血量低于",Location=new Point(26,249),AutoSize=true});
            threshold=new NumericUpDown{Location=new Point(103,245),Width=65,Minimum=10,Maximum=90,Value=(decimal)(settings.HealBelow*100),Enabled=false};Controls.Add(threshold);
            Controls.Add(new Label{Text="%（暂不使用）；当前采用死亡后原地复活",Location=new Point(180,249),AutoSize=true});
            start=new Button{Text="开始（5 秒后切回游戏）",Location=new Point(26,287),Size=new Size(256,40)};start.Click+=delegate{if(running||pendingStart)Stop();else Arm(false);};Controls.Add(start);
            calibrate=new Button{Text="标定画面（5 秒后截图）",Location=new Point(306,287),Size=new Size(310,40)};calibrate.Click+=delegate{Arm(true);};Controls.Add(calibrate);
            status=new Label{Text="已停止。切回游戏按 F8 即可开始输出按键。",Location=new Point(26,346),Size=new Size(600,30),ForeColor=Color.FromArgb(25,80,140)};Controls.Add(status);
            reading=new Label{Text="血条、G / F 提示和怪物目标会显示在这里。",Location=new Point(26,381),Size=new Size(608,40)};Controls.Add(reading);
            log=new TextBox{Location=new Point(26,428),Size=new Size(590,111),Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical};Controls.Add(log);
            autoRevive=Check("死亡后原地复活",26,552,settings.AutoRevive);
            transform=Check("就绪后使用化形",229,552,settings.Transform);
            avoidObstacles=Check("避障与卡住脱困",433,552,settings.AvoidObstacles);
            teleportReset=Check("一分钟未交战：断虹墟 / 归云川指定传送点",26,592,settings.AutoTeleportReset);
            timer.Interval=150;timer.Tick+=OnTimer;timer.Start();
            FormClosing+=delegate{closing=true;Stop();if(worker!=null)worker.Join(2000);if(calibrationImage!=null)calibrationImage.Dispose();};
        }
        private CheckBox Check(string text,int x,int y,bool value) {var c=new CheckBox{Text=text,Location=new Point(x,y),AutoSize=true,Checked=value};Controls.Add(c);return c;}
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            bool a=Native.RegisterHotKey(Handle,8,0x4000,(uint)Keys.F8),b=Native.RegisterHotKey(Handle,9,0x4000,(uint)Keys.F9);
            if(!a || !b) Append("热键注册失败：可能被其他程序占用，请先关闭冲突程序。");
        }
        protected override void OnHandleDestroyed(EventArgs e) {Native.UnregisterHotKey(Handle,8);Native.UnregisterHotKey(Handle,9);base.OnHandleDestroyed(e);}
        protected override void WndProc(ref Message m) {
            if(m.Msg==0x0312) {if(m.WParam.ToInt32()==9)Stop();else if(m.WParam.ToInt32()==8){if(running||pendingStart)Stop();else Arm(false);}}
            base.WndProc(ref m);
        }
        private void Append(string message) {if(closing)return;log.AppendText(DateTime.Now.ToString("HH:mm:ss")+"  "+message+Environment.NewLine);if(log.TextLength>14000)log.Text=log.Text.Substring(log.TextLength-9000);}
        private void SaveControls() {settings.ObserveOnly=observe.Checked;settings.MoveToFind=move.Checked;settings.Heal=heal.Checked;settings.Interact=interact.Checked;settings.VisualSearch=visualSearch.Checked;settings.AutoRevive=autoRevive.Checked;settings.Transform=transform.Checked;settings.AvoidObstacles=avoidObstacles.Checked;settings.AutoTeleportReset=teleportReset.Checked;settings.HealBelow=(double)threshold.Value/100;settings.TurnStep=(int)turnStep.Value;settings.SearchWalkSeconds=(double)walkSeconds.Value;settings.Save();}
        private void SetControls(bool enabled) {observe.Enabled=move.Enabled=interact.Enabled=visualSearch.Enabled=autoRevive.Enabled=transform.Enabled=avoidObstacles.Enabled=teleportReset.Enabled=turnStep.Enabled=walkSeconds.Enabled=calibrate.Enabled=enabled;heal.Enabled=threshold.Enabled=false;start.Text=enabled?"开始（5 秒后切回游戏）":"暂停 / 取消";}
        private void Arm(bool capture) {
            if(worker!=null && worker.IsAlive) {Append("正在释放按键，请稍后再开始。");return;}
            game=Native.FindGame(settings.WindowTitle);
            if(game==IntPtr.Zero){Append("没有找到唯一的“七界梦谭”窗口。");return;}
            if(!capture && !observe.Checked) {
                try {var permissions=InputPermissions.ReadWindow(game);Append("输入权限："+permissions.Describe());permissions.RequireInput();}
                catch(Exception e){Append(e.Message);status.Text="无法开始输入，请检查日志中的权限提示。";return;}
            }
            SaveControls();pendingCapture=capture;pendingStart=true;SetControls(false);
            if(!capture && Native.GetForegroundWindow()==game) {pendingStart=false;BeginRun();return;}
            countdown=DateTime.UtcNow.AddSeconds(5);status.Text="请在 5 秒内切回游戏。";
        }
        private void Stop() {
            running=false;pendingStart=false;pendingCapture=false;SetControls(true);status.Text="已停止；正在释放已按住的输入。";
        }
        private void OnTimer(object sender,EventArgs args) {
            if(calibrationImage!=null) {
                var image=calibrationImage;calibrationImage=null;
                using(var form=new CalibrationForm(image,settings))form.ShowDialog(this);
                image.Dispose();settings.Save();SetControls(true);status.Text="标定已保存。";return;
            }
            if(!pendingStart)return;
            double remaining=(countdown-DateTime.UtcNow).TotalSeconds;
            if(remaining>0){status.Text="请切回游戏，"+Math.Ceiling(remaining)+" 秒后"+(pendingCapture?"采集标定画面":"开始")+"。";return;}
            pendingStart=false;
            if(Native.GetForegroundWindow()!=game){SetControls(true);status.Text="游戏不在前台，已取消。";return;}
            if(pendingCapture) {
                pendingCapture=false;
                try {calibrationImage=Native.Capture(game);status.Text="已采集游戏画面，切回本窗口进行标定。";}
                catch(Exception e){Append(e.Message);SetControls(true);}
            } else BeginRun();
        }
        private void BeginRun() {
            running=true;Append(settings.ObserveOnly?"开始观察，所有输入均关闭。":"开始自动刷怪。F9 可停止。");
            worker=new Thread(Work){IsBackground=true,Name="QijieFarmWorker"};worker.Start();
        }
        private void Work() {
            var input=new GameInput(game);var clock=Stopwatch.StartNew();var vision=new Vision(settings);var controller=new Controller(settings,input,0);var monitor=new RuntimeMonitor(settings);string last="",failure="";
            try {
                if(!settings.ObserveOnly) {
                    var permissions=InputPermissions.ReadWindow(game);monitor.SetInputPermissions(permissions);permissions.RequireInput();
                }
                while(running && !closing) {
                    if(Native.GetForegroundWindow()!=game || Native.IsIconic(game))throw new OperationCanceledException("切出游戏，自动暂停。");
                    using(var image=Native.Capture(game)) {
                        double observedAt=clock.Elapsed.TotalSeconds;
                        Observation o=vision.Read(image,observedAt,settings.ObserveOnly || controller.StationaryObservation);
                        if(!running || closing)break;
                        if(!settings.ObserveOnly)controller.Tick(o,clock.Elapsed.TotalSeconds);
                        string state=settings.ObserveOnly?"只观察："+(o.Hud.DeathVisible?"检测到死亡界面":o.Enemy!=null||o.TopTarget?"检测到敌方目标":"正在读取画面"):controller.Status;
                        string detail=o.Describe();bool changed=state!=last;last=state;
                        monitor.Update(image,o,controller,clock.Elapsed.TotalSeconds,state);
                        Publish(delegate{status.Text=state;reading.Text=detail;if(changed)Append(state);});
                    }
                    // Leave time for capture/evidence writes inside the camera's
                    // freshness window even on dense small-text scenes.
                    for(int i=0;i<3 && running && !closing;i++)Thread.Sleep(30);
                }
            } catch(Exception e) {failure=e.Message;Publish(delegate{Append(e.Message);status.Text="已暂停："+e.Message;});}
            finally {
                running=false;
                try{input.Dispose();}catch(Exception e){failure="释放输入失败："+e.Message;Publish(delegate{Append(failure);});}
                monitor.Stop(failure);
                Publish(delegate{SetControls(true);if(status.Text.StartsWith("只观察") || status.Text.StartsWith("战斗") || status.Text.StartsWith("寻找") || status.Text.StartsWith("已停止"))status.Text="已停止，已释放程序持有的按键和鼠标。";});
            }
        }
        private void Publish(Action action) {if(closing)return;try{BeginInvoke(action);}catch(InvalidOperationException){}}
    }
    internal sealed class CalibrationForm : Form {
        private readonly Bitmap image;
        private readonly Settings settings;
        private PictureBox picture;
        private ComboBox kind;
        private Label hint;
        private Point origin,current;
        private bool dragging;
        internal CalibrationForm(Bitmap image,Settings settings) {
            this.image=image;this.settings=settings;Text="标定 — 在截图上拖选区域";ClientSize=new Size(1100,720);StartPosition=FormStartPosition.CenterParent;Font=new Font("Microsoft YaHei UI",10);
            kind=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(15,12),Width=235};kind.Items.AddRange(new object[]{"血条：只框长条填充部分","G 提示：框整个圆形","F 提示：框整个圆形","调息：点击动作栏的调息","怪物外观：框模型和少量背景"});kind.SelectedIndex=0;Controls.Add(kind);
            hint=new Label{Text="选择项目后在图上标定；标定 G/F 时要先采集出现提示的画面。",Location=new Point(270,17),AutoSize=true};Controls.Add(hint);
            picture=new PictureBox{Location=new Point(15,52),Size=new Size(1070,615),Image=image,SizeMode=PictureBoxSizeMode.Zoom};Controls.Add(picture);
            picture.MouseDown+=Down;picture.MouseMove+=MoveSelection;picture.MouseUp+=Up;picture.Paint+=PaintSelection;
            var done=new Button{Text="完成并保存",Location=new Point(930,677),Size=new Size(155,32)};done.Click+=delegate{DialogResult=DialogResult.OK;};Controls.Add(done);
        }
        private Rectangle ImageRect() {double scale=Math.Min(picture.Width/(double)image.Width,picture.Height/(double)image.Height);int w=(int)(image.Width*scale),h=(int)(image.Height*scale);return new Rectangle((picture.Width-w)/2,(picture.Height-h)/2,w,h);}
        private void Down(object sender,MouseEventArgs e) {if(!ImageRect().Contains(e.Location))return;origin=current=e.Location;dragging=true;picture.Capture=true;}
        private void MoveSelection(object sender,MouseEventArgs e) {if(dragging){current=e.Location;picture.Invalidate();}}
        private void Up(object sender,MouseEventArgs e) {
            if(!dragging)return;dragging=false;picture.Capture=false;current=e.Location;var bounds=ImageRect();
            if(!bounds.Contains(e.Location)){hint.Text="标定点超出图片，请重新选择。";return;}
            if(kind.SelectedIndex==3) {settings.RestX=(current.X-bounds.X)/(double)bounds.Width;settings.RestY=(current.Y-bounds.Y)/(double)bounds.Height;hint.Text="调息点击位置已更新。";return;}
            int x=Math.Min(origin.X,current.X),y=Math.Min(origin.Y,current.Y),w=Math.Abs(origin.X-current.X),h=Math.Abs(origin.Y-current.Y);
            if(w<8 || h<3){hint.Text="区域太小，请拖选完整提示或血条。";return;}
            var r=new Region((x-bounds.X)/(double)bounds.Width,(y-bounds.Y)/(double)bounds.Height,w/(double)bounds.Width,h/(double)bounds.Height);
            if(kind.SelectedIndex==4){try{UnitDetector.AddSample(image,new Rectangle((int)(r.X*image.Width),(int)(r.Y*image.Height),(int)(r.W*image.Width),(int)(r.H*image.Height)));hint.Text="怪物外观已保存，下次开始会加载新样本。";}catch(Exception error){hint.Text=error.Message;}return;}
            if(kind.SelectedIndex==0)settings.Health=r;else if(kind.SelectedIndex==1)settings.GCue=r;else settings.FCue=r;
            hint.Text="已更新："+kind.Text;picture.Invalidate();
        }
        private void PaintSelection(object sender,PaintEventArgs e) {
            var bounds=ImageRect();foreach(var r in new[]{settings.Health,settings.GCue,settings.FCue})e.Graphics.DrawRectangle(Pens.Cyan,(float)(bounds.X+r.X*bounds.Width),(float)(bounds.Y+r.Y*bounds.Height),(float)(r.W*bounds.Width),(float)(r.H*bounds.Height));
            if(dragging)e.Graphics.DrawRectangle(Pens.Lime,Math.Min(origin.X,current.X),Math.Min(origin.Y,current.Y),Math.Abs(origin.X-current.X),Math.Abs(origin.Y-current.Y));
        }
    }
}
