using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace QijieFarm {
    internal sealed class Pixels {
        internal readonly int Width, Height;
        internal readonly byte[] Data;
        internal Pixels(Bitmap source) {
            Width = 960; Height = (int)Math.Round(source.Height * 960.0 / source.Width);
            using (var scaled = new Bitmap(Width, Height, PixelFormat.Format32bppArgb)) {
                using (var graphics = Graphics.FromImage(scaled)) graphics.DrawImage(source, 0, 0, Width, Height);
                var bits = scaled.LockBits(new Rectangle(0,0,Width,Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try { Data = new byte[Width*Height*4]; for(int y=0;y<Height;y++) Marshal.Copy(IntPtr.Add(bits.Scan0, y*bits.Stride),Data,y*Width*4,Width*4); }
                finally { scaled.UnlockBits(bits); }
            }
        }
        internal Color At(int x, int y) {
            x=Math.Max(0,Math.Min(Width-1,x)); y=Math.Max(0,Math.Min(Height-1,y)); int i=(y*Width+x)*4;
            return Color.FromArgb(Data[i+2],Data[i+1],Data[i]);
        }
        internal Rectangle Rect(Region r) { return Rectangle.Intersect(new Rectangle(0,0,Width,Height), new Rectangle((int)(r.X*Width),(int)(r.Y*Height),Math.Max(1,(int)(r.W*Width)),Math.Max(1,(int)(r.H*Height)))); }
    }
    internal sealed class Enemy { internal double X,Y; internal double NameDepth=-1; internal Rectangle Box; internal bool NameConfirmed,EdgeClipped; internal string NameKind; }
    internal sealed class Observation {
        internal double Health = -1;
        internal double VisionMilliseconds,ChestSearchMilliseconds;
        internal bool ChestSearchDeferred;
        internal bool G, F, Shield;
        internal bool TopTarget;
        internal List<Rectangle> PuzzleRegions=new List<Rectangle>();
        internal int PuzzleIgnoredCandidates;
        internal List<Rectangle> TransparentRegions=new List<Rectangle>();
        internal int ReviewedIgnoredCandidates;
        internal double ReviewedVisionMilliseconds;
        internal Enemy Enemy;
        internal List<Enemy> Enemies=new List<Enemy>();
        internal int FrameWidth=960,FrameHeight=540;
        internal Observation WithEnemy(Enemy enemy){var result=(Observation)MemberwiseClone();result.Enemy=enemy;return result;}
        internal UnitCandidate Unit;
        internal List<UnitCandidate> Units=new List<UnitCandidate>();
        internal PointF? Loot;
        internal List<Rectangle> Bars = new List<Rectangle>();
        internal double Motion;
        internal string MotionObservation;
        internal double GlobalMotionX,GlobalMotionY,GlobalMotionConfidence;
        internal HudObservation Hud=new HudObservation();
        internal InteractionObservation Interaction=new InteractionObservation();
        internal GroundHazardObservation GroundHazard=new GroundHazardObservation();
        internal MapObservation Map=new MapObservation();
        internal List<NamedWorldObject> Objects=new List<NamedWorldObject>();
        internal List<NamedEnemy> NamedEnemies=new List<NamedEnemy>();
        internal NavigationFrame Navigation;
        internal string Describe() {
            return String.Format("血量 {0} | 敌方目标 {1} | 候选 {2} | G {3} E {4} | 化形 {5}{6}", Health<0?"未识别":(Health*100).ToString("0")+"%",Enemy!=null && Enemy.NameConfirmed?"名称确认":Enemy!=null || TopTarget?"血条确认":"无",Unit==null?"无":Unit.Evidence+" "+(Unit.MotionConfirmed?"运动已确认":"运动待确认"),G?"有":"无",Hud.InterruptE?"有":"无",Hud.TransformReady?"可用":"等待",Hud.DeathVisible?" | 死亡界面":Hud.BattleVisible?" | 进入战斗":Hud.BattleEnded?" | 退出战斗":"");
        }
    }
    internal sealed class Vision {
        private readonly Settings settings;
        private byte[] previous;
        private readonly UnitDetector units=new UnitDetector();
        private readonly HudVision hud=new HudVision();
        private readonly InteractionVision interaction=new InteractionVision();
        private readonly GroundHazardVision groundHazards=new GroundHazardVision();
        private readonly MapVision map=new MapVision();
        private readonly NamedObjectVision objectVision=new NamedObjectVision();
        private readonly ReviewedWorldVision reviewedWorld=new ReviewedWorldVision();
        private readonly ChestVision chests=new ChestVision();
        private readonly MonsterNameVision monsterNames=new MonsterNameVision();
        private readonly WorldObjectTracker objectTracks=new WorldObjectTracker();
        private readonly UnitMotionTracker motion=new UnitMotionTracker();
        private List<UnitCandidate> previousUnits=new List<UnitCandidate>();
        internal Vision(Settings settings) { this.settings=settings; }
        internal static bool White(Color c) { return c.R>165 && c.G>155 && c.B>145 && Math.Max(c.R,Math.Max(c.G,c.B))-Math.Min(c.R,Math.Min(c.G,c.B))<65; }
        internal static bool Red(Color c) { return c.R>58 && c.R>c.G*1.45 && c.R>c.B*1.35; }
        internal static bool Gold(Color c) { return c.R>150 && c.G>95 && c.G<c.R*.94 && c.B<c.G*.72; }
        private static bool Fill(Color c) { return White(c) || (c.R>150 && c.G>55 && c.G<190 && c.B<110) || (c.R>125 && c.G<85 && c.B<85); }
        private static bool HealthFill(Color c) {
            // A transformation overlays the same bar with pale gold (for example 220/178/116).
            // Its blue channel exceeds the ordinary yellow/red range, breaking the left-to-right
            // fill run unless it is included. Keep cyan/blue resource bars and map colors excluded.
            // This measures visible fill in the health-HUD region; it does not distinguish the
            // transformation overlay from underlying remaining HP and should not imply healing.
            bool transformedGold=c.R>185 && c.G>140 && c.G<c.R*.94 && c.B>=105 && c.B<c.G*.75;
            return Fill(c) || transformedGold;
        }
        internal static double ReadHealth(Pixels p, Region region) {
            Rectangle r=p.Rect(region); if(r.Width<10 || r.Height<2) return -1;
            int extent=0, gap=0, total=0;
            for(int x=r.Left;x<r.Right;x++) {
                int count=0; for(int y=r.Top;y<r.Bottom;y++) if(HealthFill(p.At(x,y))) count++;
                bool filled=count>=Math.Max(2,(int)Math.Ceiling(r.Height*.45));
                if(filled) total++;
                if(filled && gap<4) { extent=x-r.Left+1; gap=0; } else gap++;
            }
            if(total<2 || extent<2) return -1;
            return Math.Min(1,extent/(double)r.Width);
        }
        internal static double ReadHealthAligned(Pixels p,Region region) {
            Rectangle baseRect=p.Rect(region);double best=-1,bestScore=-1;
            // The client crop can shift the thin HUD bar a few pixels vertically.
            for(int offset=-10;offset<=10;offset++) {
                int y=baseRect.Y+offset;if(y<0 || y+baseRect.Height>=p.Height)continue;
                var adjusted=new Region(region.X,y/(double)p.Height,region.W,region.H);
                double health=ReadHealth(p,adjusted);if(health<0)continue;
                int filled=0,total=0;
                for(int x=baseRect.X+2;x<Math.Min(baseRect.Right,baseRect.X+15);x++)for(int row=y;row<y+baseRect.Height;row++){total++;if(HealthFill(p.At(x,row)))filled++;}
                double score=filled/(double)Math.Max(1,total)-Math.Abs(offset)*.006;
                if(score>bestScore){bestScore=score;best=health;}
            }
            return best;
        }
        internal static bool CircleCue(Pixels p, Region region) {
            Rectangle r=p.Rect(region); if(r.Width<12 || r.Height<12) return false;
            double cx=r.Left+r.Width/2.0, cy=r.Top+r.Height/2.0, radius=Math.Min(r.Width,r.Height)*.46;
            int centerLight=0, centerDark=0, centerTotal=0, darkRing=0;
            for(int y=(int)(cy-radius*.55);y<=cy+radius*.55;y++) for(int x=(int)(cx-radius*.55);x<=cx+radius*.55;x++) {
                var c=p.At(x,y); centerTotal++; if(White(c)) centerLight++; if(c.R<95 && c.G<100 && c.B<110) centerDark++;
            }
            for(int i=0;i<24;i++) {
                double a=i*Math.PI/12; bool dark=false;
                for(int offset=-1;offset<=1;offset++) { var c=p.At((int)(cx+Math.Cos(a)*(radius+offset)),(int)(cy+Math.Sin(a)*(radius+offset))); if(c.R<110 && c.G<115 && c.B<135) dark=true; }
                if(dark) darkRing++;
            }
            return centerLight>centerTotal*.52 && centerDark>centerTotal*.035 && darkRing>=15;
        }
        private static double WhiteLine(Pixels p,int x,int y,int width) {
            int white=0; for(int i=x;i<x+width;i++) if(White(p.At(i,y))) white++; return white/(double)width;
        }
        internal static List<Rectangle> FindBars(Pixels p, Rectangle area, int minimum, int maximum) {
            var bars=new List<Rectangle>();
            for(int y=area.Top+5;y<area.Bottom-6;y+=2) {
                int start=-1;
                for(int x=area.Left;x<=area.Right;x++) {
                    bool red=x<area.Right && Red(p.At(x,y));
                    if(red && start<0) start=x;
                    if(!red && start>=0) {
                        int width=x-start;
                        if(width>=minimum && width<=maximum) {
                            double upper=0,lower=0;
                            for(int d=1;d<=5;d++) { upper=Math.Max(upper,WhiteLine(p,start,y-d,width)); lower=Math.Max(lower,WhiteLine(p,start,y+d,width)); }
                            if(upper>.60 && lower>.60 && !bars.Exists(b=>Math.Abs(b.Y-y)<10 && Math.Abs(b.X-start)<12)) bars.Add(new Rectangle(start,y-4,width,9));
                        }
                        start=-1;
                    }
                }
            }
            return bars;
        }
        internal static List<Rectangle> FindSideBars(Pixels p) {
            var result=new List<Rectangle>();
            // The leaderboard occupies the upper right, and party frames the
            // lower left. Extend only the remaining world strips. A short bar
            // needs the physical image edge to explain its missing length.
            foreach(var area in new[]{
                new Rectangle((int)(p.Width*.77),(int)(p.Height*.54),p.Width-(int)(p.Width*.77),(int)(p.Height*.27)),
                new Rectangle(0,(int)(p.Height*.355),(int)(p.Width*.14),(int)(p.Height*.265))}) {
                foreach(var b in FindBars(p,area,12,150))
                    if(b.Width>=32 || b.Left<=1 || b.Right>=p.Width-1)result.Add(b);
            }
            return result;
        }
        // Gold cages have several long parallel columns. They are excluded from F interactions.
        private static bool GoldShield(Pixels p) {
            int columns=0;
            for(int x=(int)(p.Width*.24);x<p.Width*.77;x+=3) {
                int count=0; for(int y=(int)(p.Height*.22);y<p.Height*.82;y++) if(Gold(p.At(x,y))) count++;
                if(count>p.Height*.19) columns++;
            }
            return columns>=9;
        }
        internal static PointF? FindLoot(Pixels p) {
            int x0=(int)(p.Width*.22),x1=(int)(p.Width*.78),y0=(int)(p.Height*.40),y1=(int)(p.Height*.87);
            var mask=new bool[p.Width*p.Height];
            for(int y=y0;y<y1;y++) for(int x=x0;x<x1;x++) {
                var c=p.At(x,y);
                bool blue=c.B>205 && c.B>c.R*1.35 && c.G>100;
                bool purple=c.R>180 && c.B>190 && c.G<155;
                bool gold=Gold(c) && c.R>220;
                mask[y*p.Width+x]=blue || purple || gold;
            }
            Rectangle best=Rectangle.Empty; double bestScore=0;
            var queue=new Queue<int>();
            for(int y=y0;y<y1;y++) for(int x=x0;x<x1;x++) {
                int index=y*p.Width+x; if(!mask[index]) continue;
                mask[index]=false; queue.Enqueue(index); int count=0,minX=x,maxX=x,minY=y,maxY=y;
                while(queue.Count>0) {
                    int cell=queue.Dequeue(), px=cell%p.Width,py=cell/p.Width; count++;
                    minX=Math.Min(minX,px);maxX=Math.Max(maxX,px);minY=Math.Min(minY,py);maxY=Math.Max(maxY,py);
                    for(int dy=-1;dy<=1;dy++) for(int dx=-1;dx<=1;dx++) {
                        int nx=px+dx,ny=py+dy; if(nx<x0 || nx>=x1 || ny<y0 || ny>=y1) continue;
                        int next=ny*p.Width+nx; if(mask[next]) {mask[next]=false;queue.Enqueue(next);}
                    }
                }
                int w=maxX-minX+1,h=maxY-minY+1;
                if(w<=14 && h>=16 && h<=p.Height*.24 && h>=w*3 && count>=12) {
                    double score=h/(1+Math.Abs((minX+maxX)/2.0-p.Width*.5)*.02);
                    if(score>bestScore) {bestScore=score;best=new Rectangle(minX,minY,w,h);}
                }
            }
            if(best.IsEmpty) return null;
            return new PointF((best.Left+best.Width*.5f)/p.Width,(best.Bottom)/(float)p.Height);
        }
        internal Observation Read(Bitmap source) {return Read(source,DateTime.UtcNow.Ticks/(double)TimeSpan.TicksPerSecond,false);}
        internal Observation Read(Bitmap source,double now,bool stationaryObservation) {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var p=new Pixels(source); var o=new Observation{FrameWidth=p.Width,FrameHeight=p.Height};
            o.Hud=hud.Read(p);
            o.Map=map.Read(p);
            if(o.Map.Visible){previousUnits.Clear();motion.Reset();if(o.Hud.DeathVisible)objectTracks.Clear();else objectTracks.Pause(now);o.VisionMilliseconds=timer.Elapsed.TotalMilliseconds;return o;}
            o.Interaction=interaction.Read(p);
            if(settings.AvoidObstacles)o.Navigation=NavigationVision.Read(p);
            o.Health=ReadHealthAligned(p,settings.Health);o.G=o.Hud.FollowupG;o.F=o.Interaction.Visible;
            if(o.Hud.DeathVisible){o.Health=0;previousUnits.Clear();motion.Reset();objectTracks.Clear();o.VisionMilliseconds=timer.Elapsed.TotalMilliseconds;return o;}
            // A visible opening prompt keeps its chest priority even when a
            // depleted/obscured health bar cannot currently be measured.
            if(settings.Interact)chests.ClassifyPrompt(p,o.Interaction);
            if(o.Health<0)objectTracks.Clear();
            if(o.Health>=0){
                o.GroundHazard=groundHazards.Read(p);
                if(settings.Interact || settings.VisualSearch) {
                    var reviewed=reviewedWorld.Read(p);
                    o.TransparentRegions=reviewed.TransparentRegions;
                    o.ReviewedVisionMilliseconds=reviewed.Milliseconds;
                    if(settings.Interact)o.Objects.AddRange(reviewed.Collectibles);
                }
                if(settings.Interact){
                    o.Objects.AddRange(objectVision.Read(p));
                }
                o.NamedEnemies=monsterNames.Read(p);
            }
            o.PuzzleRegions=GoldPuzzleVision.Read(p);
            o.Shield=GoldShield(p) || o.PuzzleRegions.Exists(r=>r.Contains(p.Width/2,(int)(p.Height*.70)));
            o.Bars=FindBars(p,new Rectangle((int)(p.Width*.14),(int)(p.Height*.15),(int)(p.Width*.63),(int)(p.Height*.65)),32,150);
            o.Bars.AddRange(FindSideBars(p));
            // A pavilion's highlights can resemble a bar, and its animated
            // particles can pass motion checks. Only a separately confirmed
            // monster name can preserve a bar inside this excluded structure.
            o.PuzzleIgnoredCandidates+=o.Bars.RemoveAll(b=>GoldPuzzleVision.Overlaps(b,o.PuzzleRegions) &&
                !o.NamedEnemies.Exists(named=>Math.Abs(named.X-(b.Left+b.Width*.5)/p.Width)<.08 && Math.Abs(named.Y-b.Top/(double)p.Height)<.12));
            double score=Double.MaxValue;
            foreach(var b in o.Bars) {
                double x=(b.X+b.Width*.5)/p.Width,y=b.Y/(double)p.Height;
                double s=Math.Abs(x-.5)*.9+Math.Abs(y-.60)*.35;
                if(s<score) {score=s;o.Enemy=new Enemy {X=x,Y=y,Box=b,EdgeClipped=b.Width<32 && (b.Left<=1 || b.Right>=p.Width-1)};}
            }
            o.Enemy=PreferNamedEnemy(o.NamedEnemies,o.Bars,p.Width,p.Height) ?? o.Enemy;
            o.Enemies=EnemyChoices(o.NamedEnemies,o.Bars,p.Width,p.Height);
            o.TopTarget=FindBars(p,new Rectangle((int)(p.Width*.34),0,(int)(p.Width*.34),(int)(p.Height*.09)),110,330).Count>0;
            // Monsters own the frame. The more expensive body search is only
            // useful in a clear scene without a known chest/name/opening prompt.
            if(settings.Interact && o.Health>=0 && o.Enemy==null && !o.TopTarget && !o.Hud.BattleVisible && o.Interaction.Kind!="Chest" && !o.Objects.Exists(item=>item.Kind=="Chest")) {
                o.Objects.AddRange(chests.Read(p,true));
                o.ChestSearchMilliseconds=chests.SearchMilliseconds;o.ChestSearchDeferred=chests.SearchDeferred;
            }
            o.PuzzleIgnoredCandidates+=o.Objects.RemoveAll(item=>item.Kind=="Chest" && GoldPuzzleVision.Overlaps(item.LabelBox,o.PuzzleRegions));
            AssociateOpening(o);
            o.Loot=FindLoot(p);
            if(o.Loot.HasValue && GoldPuzzleVision.Overlaps(new Rectangle((int)(o.Loot.Value.X*p.Width)-2,(int)(o.Loot.Value.Y*p.Height)-4,5,5),o.PuzzleRegions))o.Loot=null;
            if(settings.VisualSearch && o.Health>=0) {
                o.Units=units.Find(p);
                o.ReviewedIgnoredCandidates=units.ReviewedBackgroundRejects;
                // Reviewed non-enemy appearances filter only model proposals.
                // Independently confirmed names and enemy bars remain usable.
                o.ReviewedIgnoredCandidates+=o.Units.RemoveAll(unit=>
                    o.TransparentRegions.Exists(r=>ReviewedOverlap(unit.Box,r)) ||
                    o.Objects.Exists(item=>item.Kind=="Collectible" && ReviewedOverlap(unit.Box,item.LabelBox)));
                o.PuzzleIgnoredCandidates+=o.Units.RemoveAll(unit=>GoldPuzzleVision.Overlaps(unit.Box,o.PuzzleRegions));
                foreach(var unit in o.Units) {
                    UnitCandidate prior=previousUnits.Find(u=>Math.Abs(u.X-unit.X)<.14 && Math.Abs(u.Y-unit.Y)<.075 && Math.Abs(u.Box.Width-unit.Box.Width)<Math.Max(10,unit.Box.Width*.6));
                    unit.StableFrames=prior==null?1:prior.StableFrames+1;
                    if(o.Unit==null && unit.Confidence>=settings.UnitConfidence && unit.StableFrames>=2)o.Unit=unit;
                }
                previousUnits=o.Units;
            }
            if(settings.VisualSearch && o.Health>=0) {
                motion.Update(p,o.Units,now,stationaryObservation);
                o.MotionObservation=motion.Status;o.GlobalMotionX=motion.GlobalX;o.GlobalMotionY=motion.GlobalY;o.GlobalMotionConfidence=motion.GlobalConfidence;
            }else motion.Reset();
            objectTracks.Update(o.Objects,now,o.GlobalMotionX/p.Width,o.GlobalMotionY/p.Height,o.GlobalMotionConfidence);
            var sample=new byte[240];int n=0;
            for(int y=0;y<12;y++) for(int x=0;x<20;x++) {var c=p.At((int)(p.Width*(.24+x*.026)),(int)(p.Height*(.24+y*.035)));sample[n++]=(byte)((c.R+c.G+c.B)/3);}
            if(previous!=null && previous.Length==sample.Length) {double difference=0;for(int i=0;i<sample.Length;i++) difference+=Math.Abs(previous[i]-sample[i]);o.Motion=difference/sample.Length;}
            else o.Motion=100;
            previous=sample;o.VisionMilliseconds=timer.Elapsed.TotalMilliseconds;return o;
        }
        private static bool ReviewedOverlap(Rectangle candidate,Rectangle region) {
            if(region.Contains(candidate.Left+candidate.Width/2,candidate.Top+candidate.Height/2))return true;
            var overlap=Rectangle.Intersect(candidate,region);
            return overlap.Width*overlap.Height>=candidate.Width*candidate.Height*.5;
        }
        internal static void AssociateOpening(Observation o) {
            if(!o.F || o.Interaction.Kind!="Opening")return;
            NamedWorldObject nearest=null;double best=Double.MaxValue;
            foreach(var item in o.Objects) {
                if(item.Kind!="Cauldron" && item.Kind!="Chest")continue;
                // Only a nearby label associated with this banner can supply
                // identity. A far cauldron elsewhere must not exempt a chest.
                double dx=item.X-o.Interaction.X,dy=item.Y-o.Interaction.Y;
                if(Math.Abs(dx)>.24 || dy<-.18 || dy>.07 || item.Y<.42)continue;
                double distance=dx*dx+dy*dy*2;
                if(distance<best){best=distance;nearest=item;}
            }
            if(nearest!=null){o.Interaction.Kind=nearest.Kind;o.Interaction.Evidence+=";opening-object="+nearest.Name;}
        }
        internal static Enemy PreferNamedEnemy(List<NamedEnemy> names,List<Rectangle> bars,int width,int height) {
            var choices=EnemyChoices(names,new List<Rectangle>(bars),width,height);
            double nearest=-1;
            foreach(var candidate in choices)if(candidate.NameConfirmed)nearest=Math.Max(nearest,candidate.NameDepth);
            Enemy best=null;double score=Double.MaxValue;
            foreach(var candidate in choices) {
                // Head-label depth is a screen-space proximity proxy, not world
                // distance. A side target must not lose just because it is off
                // center. Only a narrow same-depth group permits boss priority.
                if(!candidate.NameConfirmed || candidate.NameDepth<nearest-.04)continue;
                double rank=(candidate.NameKind=="头目"?0:1)-candidate.NameDepth*.5+Math.Abs(candidate.X-.5)*.025;
                if(rank<score){score=rank;best=candidate;}
            }
            return best;
        }
        internal static List<Enemy> EnemyChoices(List<NamedEnemy> names,List<Rectangle> bars,int width,int height) {
            var choices=new List<Enemy>();var used=new HashSet<Rectangle>();
            foreach(var item in names) {
                // The prefix identifies an enemy even without a bar. When present,
                // the bar below the label supplies its full horizontal center.
                Rectangle matched=Rectangle.Empty;double gap=Double.MaxValue;
                foreach(var bar in bars) {
                    double dy=bar.Top-item.Box.Bottom,dx=Math.Abs((bar.Left+bar.Width*.5)/width-item.X);
                    if(dy < -2 || dy>18 || dx>.055)continue;
                    double distance=dy+dx*width;
                    if(distance<gap){gap=distance;matched=bar;}
                }
                double x=matched.IsEmpty?item.X:(matched.Left+matched.Width*.5)/width;
                double y=matched.IsEmpty?Math.Min(.85,item.Y+.055):matched.Top/(double)height;
                // Lower head labels generally belong to nearer units. Do not let
                // a distant centered monster consistently hide one beside us.
                choices.Add(new Enemy{X=x,Y=y,NameDepth=item.Box.Bottom/(double)height,Box=matched.IsEmpty?item.Box:matched,NameConfirmed=true,NameKind=item.Kind});
                if(!matched.IsEmpty)used.Add(matched);
            }
            foreach(var b in bars)if(!used.Contains(b))choices.Add(new Enemy{X=(b.X+b.Width*.5)/width,Y=b.Y/(double)height,Box=b,EdgeClipped=b.Width<32 && (b.Left<=1 || b.Right>=width-1)});
            return choices;
        }
        internal static Bitmap Annotate(Bitmap source,Observation o,Settings settings) {
            var result=(Bitmap)source.Clone(); double sx=source.Width/960.0,sy=sx;
            using(var g=Graphics.FromImage(result)) using(var pen=new Pen(Color.Lime,3)) using(var font=new Font("Microsoft YaHei UI",16)) {
                foreach(var b in o.Bars) g.DrawRectangle(pen,(float)(b.X*sx),(float)(b.Y*sy),(float)(b.Width*sx),(float)(b.Height*sy));
                foreach(var b in o.PuzzleRegions)g.DrawRectangle(Pens.Gray,(float)(b.X*sx),(float)(b.Y*sy),(float)(b.Width*sx),(float)(b.Height*sy));
                foreach(var item in o.Objects){var b=item.LabelBox;g.DrawRectangle(Pens.DeepSkyBlue,(float)(b.X*sx),(float)(b.Y*sy),(float)(b.Width*sx),(float)(b.Height*sy));}
                foreach(var b in o.TransparentRegions)g.DrawRectangle(Pens.SlateGray,(float)(b.X*sx),(float)(b.Y*sy),(float)(b.Width*sx),(float)(b.Height*sy));
                foreach(var item in o.NamedEnemies){var b=item.Box;g.DrawRectangle(Pens.Magenta,(float)(b.X*sx),(float)(b.Y*sy),(float)(b.Width*sx),(float)(b.Height*sy));}
                if(o.GroundHazard.Visible){var b=o.GroundHazard.Box;g.DrawEllipse(Pens.Yellow,(float)(b.X*sx),(float)(b.Y*sy),(float)(b.Width*sx),(float)(b.Height*sy));}
                foreach(var unit in o.Units){if(unit.Confidence<settings.UnitConfidence)continue;var color=unit==o.Unit?Color.Orange:Color.FromArgb(180,255,180,0);using(var marker=new Pen(color,2))g.DrawRectangle(marker,(float)(unit.Box.X*sx),(float)(unit.Box.Y*sy),(float)(unit.Box.Width*sx),(float)(unit.Box.Height*sy));using(var brush=new SolidBrush(color))g.DrawString(unit.Evidence+" "+unit.Confidence.ToString("0%"),SystemFonts.DefaultFont,brush,(float)(unit.Box.X*sx),(float)(unit.Box.Y*sy-14));}
                foreach(var r in new[]{settings.Health,settings.GCue,settings.FCue}) g.DrawRectangle(Pens.Cyan,(float)(r.X*source.Width),(float)(r.Y*source.Height),(float)(r.W*source.Width),(float)(r.H*source.Height));
                if(o.Loot.HasValue) g.DrawEllipse(pen,o.Loot.Value.X*source.Width-15,o.Loot.Value.Y*source.Height-15,30,30);
                g.FillRectangle(Brushes.Black,10,10,Math.Min(source.Width-20,1150),42);g.DrawString(o.Describe(),font,Brushes.White,15,14);
            }
            return result;
        }
    }
}
