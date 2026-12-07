using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal enum NavigationDirection { Left=-1, Center=0, Right=1 }

    // Scores describe visible obstruction cues, not collision geometry or a world map.
    internal sealed class NavigationFrame {
        internal double LeftRisk, CenterRisk, RightRisk, Confidence;
        internal bool GroundMeasured;
        internal double LeftOpen, CenterOpen, RightOpen, GroundConfidence;
        internal double EffectOcclusion;
        internal bool ReachabilityMeasured;
        internal double LeftReachable,CenterReachable,RightReachable;
        internal double LeftDropRisk,CenterDropRisk,RightDropRisk;
        internal string TerrainEvidence;
        internal string PassageEvidence;
        internal NavigationDirection PreferredDirection;
        internal byte[] SceneSample;
        internal byte[] MotionGrid;
        internal int MotionWidth, MotionHeight;
        internal double SceneTexture;
        internal double Risk(NavigationDirection direction) {
            return direction==NavigationDirection.Left?LeftRisk:direction==NavigationDirection.Right?RightRisk:CenterRisk;
        }
        internal double Open(NavigationDirection direction){return direction==NavigationDirection.Left?LeftOpen:direction==NavigationDirection.Right?RightOpen:CenterOpen;}
        internal bool ForwardClear {get{return CenterRisk<.56 && CenterDropRisk<.55 && (!ReachabilityMeasured || CenterReachable>=.30) && (!GroundMeasured || GroundConfidence>=.35 && CenterOpen>=.52);}}
        internal bool SolidObstacle {get{return CenterRisk>=.56 && Confidence>=.50 || CenterDropRisk>=.55;}}
        // Partly hidden floor licenses a short motion-validated probe, not a
        // complete walk. Missing pixels alone are not evidence of a wall.
        internal bool CautiousPassage {get{return GroundMeasured && GroundConfidence>=.35 &&
            CenterRisk<.30 && CenterOpen>=.28 && Math.Max(LeftOpen,RightOpen)>=.55 &&
            SceneTexture>=2.5 && EffectOcclusion<.12 && CenterDropRisk<.40 && (!ReachabilityMeasured || CenterReachable>=.25);}}
        // A substantial, low-risk shoulder wins over a remembered turn. Small
        // left/right differences are deliberately ignored to avoid frame jitter.
        internal int ClearerSide() {
            if(GroundMeasured && GroundConfidence>=.35) {
                if(LeftOpen>=.45 && LeftRisk<.45 && LeftOpen>=RightOpen+.25 && (RightOpen<.20 || RightRisk>=.55))return -1;
                if(RightOpen>=.45 && RightRisk<.45 && RightOpen>=LeftOpen+.25 && (LeftOpen<.20 || LeftRisk>=.55))return 1;
            }
            if(!GroundMeasured && Confidence>=.50) {
                if(LeftRisk<.30 && RightRisk>=.65)return -1;
                if(RightRisk<.30 && LeftRisk>=.65)return 1;
            }
            return 0;
        }
    }

    internal static class NavigationVision {
        private const int Columns=80, Rows=54;
        private const double X0=.18, XSpan=.64, Y0=.28, YSpan=.50;
        private static double Clamp(double value) {return Math.Max(0,Math.Min(1,value));}
        internal static NavigationFrame Read(Pixels p) {
            var grid=new double[Columns*Rows];var red=new double[grid.Length];var blue=new double[grid.Length];
            for(int y=0;y<Rows;y++)for(int x=0;x<Columns;x++) {
                int px=(int)(p.Width*(X0+(x+.5)*XSpan/Columns));
                int py=(int)(p.Height*(Y0+(y+.5)*YSpan/Rows));
                double r=0,g=0,b=0;
                for(int dy=-3;dy<=3;dy+=3)for(int dx=-3;dx<=3;dx+=3){var c=p.At(px+dx,py+dy);r+=c.R;g+=c.G;b+=c.B;}
                int index=y*Columns+x;grid[index]=(r*.299+g*.587+b*.114)/9;
                double sum=Math.Max(1,r+g+b);red[index]=r/sum;blue[index]=b/sum;
            }
            double ground=0;int groundCount=0;
            for(int y=40;y<Rows;y++)for(int x=5;x<Columns-5;x++) {
                double nx=X0+(x+.5)*XSpan/Columns;
                if(nx>.42 && nx<.58)continue;
                ground+=grid[y*Columns+x];groundCount++;
            }
            ground/=Math.Max(1,groundCount);
            var frame=new NavigationFrame();
            frame.LeftRisk=Score(grid,.23,.41,ground);
            frame.CenterRisk=Score(grid,.41,.59,ground);
            frame.RightRisk=Score(grid,.59,.77,ground);
            double maximum=Math.Max(frame.CenterRisk,Math.Max(frame.LeftRisk,frame.RightRisk));
            // A very dark frame or featureless image gives no useful free-space evidence.
            frame.Confidence=ground<25?0:Clamp(maximum*.9+.08);
            frame.PreferredDirection=NavigationDirection.Center;
            if(frame.LeftRisk+.10<frame.CenterRisk && frame.LeftRisk<=frame.RightRisk)
                frame.PreferredDirection=NavigationDirection.Left;
            else if(frame.RightRisk+.10<frame.CenterRisk)
                frame.PreferredDirection=NavigationDirection.Right;
            var sample=new List<byte>();double texture=0;int edges=0;
            // Exclude the player's model, name, skill bar and side panels from motion.
            for(int y=16;y<Rows-3;y+=2)for(int x=4;x<Columns-4;x+=2) {
                double nx=X0+(x+.5)*XSpan/Columns,ny=Y0+(y+.5)*YSpan/Rows;
                if(nx>.42 && nx<.58 && ny>.58)continue;
                sample.Add((byte)grid[y*Columns+x]);
                texture+=Math.Abs(grid[y*Columns+x]-grid[y*Columns+x-2]);edges++;
            }
            frame.SceneSample=sample.ToArray();frame.SceneTexture=texture/Math.Max(1,edges);
            GroundPassage.Apply(grid,red,blue,Columns,Rows,frame);
            ReviewedNavigationTerrain.Apply(grid,Columns,Rows,frame);
            frame.MotionGrid=new byte[grid.Length];
            for(int i=0;i<grid.Length;i++)frame.MotionGrid[i]=(byte)grid[i];
            frame.MotionWidth=Columns;frame.MotionHeight=Rows;
            return frame;
        }
        private static double Score(double[] grid,double left,double right,double ground) {
            int x0=Math.Max(2,(int)((left-X0)/XSpan*Columns));
            int x1=Math.Min(Columns-2,(int)((right-X0)/XSpan*Columns));
            int y0=(int)((.38-Y0)/YSpan*Rows),y1=(int)((.68-Y0)/YSpan*Rows);
            double darkLimit=Math.Min(92,ground*.66);int tallColumns=0,edgeColumns=0,nearDark=0,total=0;
            for(int x=x0;x<x1;x++) {
                int run=0,bestRun=0,edgeRun=0,bestEdge=0,priorSign=0;
                for(int y=y0;y<y1;y++) {
                    double nx=X0+(x+.5)*XSpan/Columns,ny=Y0+(y+.5)*YSpan/Rows;
                    if(nx>.43 && nx<.57 && ny>.60){run=0;edgeRun=0;continue;}
                    double value=grid[y*Columns+x];
                    if(value<darkLimit){run++;nearDark++;}else run=0;
                    bestRun=Math.Max(bestRun,run);total++;
                    double edge=grid[y*Columns+x+1]-grid[y*Columns+x-1];
                    int sign=edge>17?1:edge< -17?-1:0;
                    edgeRun=sign!=0 && sign==priorSign?edgeRun+1:sign==0?0:1;
                    bestEdge=Math.Max(bestEdge,edgeRun);priorSign=sign;
                }
                // Long, same-position features favor walls/trunks over short grass texture.
                if(bestRun>=14)tallColumns++;
                if(bestEdge>=12)edgeColumns++;
            }
            double solid=Clamp(tallColumns/(double)Math.Max(1,x1-x0)/.45);
            double vertical=Clamp(edgeColumns/3.0);
            double dark=nearDark/(double)Math.Max(1,total);
            return Clamp(.68*solid+.27*vertical+.18*dark*vertical);
        }
    }

    // Human B01/B09 labels disambiguate these particular broad rock surfaces.
    // Similar colour is NOT a terrain class. Require the spatial shading and
    // gradients of a wide, reviewed view, with independent shoulder agreement.
    // Unknown cliffs still rely on ground evidence plus bounded motion probes.
    internal static class ReviewedNavigationTerrain {
        private sealed class Surface {internal double[] Gray;internal bool RightRock;}
        private static readonly List<Surface> surfaces=Load();
        private static List<Surface> Load() {
            var result=new List<Surface>();
            foreach(string name in new[]{"nav-0520-wall-B01.png","nav-0520-right-rock-B09.png"}) {
                string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models",name);
                if(!File.Exists(path))path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","models",name);
                if(!File.Exists(path))continue;
                using(var image=new Bitmap(path)) {
                    var p=new Pixels(image);var gray=new double[80*54];
                    for(int y=0;y<54;y++)for(int x=0;x<80;x++) {
                        int px=(int)(p.Width*(.18+(x+.5)*.64/80)),py=(int)(p.Height*(.28+(y+.5)*.50/54));double sum=0;
                        for(int dy=-3;dy<=3;dy+=3)for(int dx=-3;dx<=3;dx+=3){var c=p.At(px+dx,py+dy);sum+=c.R*.299+c.G*.587+c.B*.114;}
                        gray[y*80+x]=sum/9;
                    }
                    result.Add(new Surface{Gray=gray,RightRock=name.Contains("right-rock")});
                }
            }
            return result;
        }
        private static double Correlation(double[] a,double[] b,int width,int x0,int x1,int dx,int dy,bool gradient) {
            double sa=0,sb=0,aa=0,bb=0,ab=0;int n=0;
            // Below the top HUD, above the character and skill bar. Diagnostic
            // rectangles occupy very few samples in this 300+ pixel-wide view.
            for(int y=5;y<=33;y+=2)for(int x=x0;x<x1;x+=2) {
                int i=y*width+x,j=(y+dy)*width+x+dx;
                double va=gradient?a[i+1]-a[i-1]:a[i],vb=gradient?b[j+1]-b[j-1]:b[j];
                sa+=va;sb+=vb;aa+=va*va;bb+=vb*vb;ab+=va*vb;n++;
            }
            double av=aa-sa*sa/n,bv=bb-sb*sb/n;
            if(av<n*5 || bv<n*5)return 0;
            return (ab-sa*sb/n)/Math.Sqrt(av*bv);
        }
        internal static void Apply(double[] gray,int width,int height,NavigationFrame frame) {
            if(width!=80 || height!=54 || frame.EffectOcclusion>=.12)return;
            foreach(var surface in surfaces)for(int dy=-2;dy<=2;dy++)for(int dx=-4;dx<=4;dx++) {
                if(Correlation(surface.Gray,gray,width,9,70,dx,dy,false)<.91 ||
                    Correlation(surface.Gray,gray,width,9,38,dx,dy,false)<.79 ||
                    Correlation(surface.Gray,gray,width,41,70,dx,dy,false)<.79 ||
                    Correlation(surface.Gray,gray,width,9,70,dx,dy,true)<.62)continue;
                frame.CenterRisk=Math.Max(frame.CenterRisk,.85);frame.CenterOpen=Math.Min(frame.CenterOpen,.12);
                frame.RightRisk=Math.Max(frame.RightRisk,.90);frame.RightOpen=Math.Min(frame.RightOpen,.10);
                if(!surface.RightRock){frame.LeftRisk=Math.Max(frame.LeftRisk,.85);frame.LeftOpen=Math.Min(frame.LeftOpen,.12);}
                frame.Confidence=Math.Max(frame.Confidence,.85);
                frame.PreferredDirection=surface.RightRock?NavigationDirection.Left:NavigationDirection.Center;
                frame.TerrainEvidence=frame.PassageEvidence=surface.RightRock?"reviewed-right-rock-left-bypass":"reviewed-rockwall-turn-away";
                return;
            }
        }
    }

    // Near-ground colour continuity complements the dark-column detector. A low
    // obstruction score alone is not evidence of a walkable corridor.
    internal static class GroundPassage {
        private static double Median(List<double> values){values.Sort();return values[values.Count/2];}
        private static double Clamp(double value){return Math.Max(0,Math.Min(1,value));}
        internal static void Apply(double[] gray,double[] red,double[] blue,int width,int height,NavigationFrame frame) {
            var rs=new List<double>();var bs=new List<double>();var lights=new List<double>();
            for(int y=height-11;y<height;y++)for(int x=8;x<width-8;x++) {
                double nx=.18+(x+.5)*.64/width;if(nx>.42 && nx<.58)continue;
                int i=y*width+x;if(gray[i]<18)continue;rs.Add(red[i]);bs.Add(blue[i]);lights.Add(gray[i]);
            }
            frame.GroundMeasured=true;
            if(rs.Count<80){frame.PassageEvidence=frame.TerrainEvidence="ground-reference-unavailable";return;}
            double referenceR=Median(rs),referenceB=Median(bs),light=Median(lights);
            var referenceRs=new List<double>{referenceR};var referenceBs=new List<double>{referenceB};var referenceLights=new List<double>{light};
            // A road beside snow has two valid ground colours. A single median can
            // fall between both materials and label the entire wooden lane a wall.
            // Admit a side reference only when its lowest visible strip agrees.
            for(int side=0;side<2;side++) {
                var sr=new List<double>();var sb=new List<double>();var sl=new List<double>();
                for(int y=height-7;y<height;y++)for(int x=8;x<width-8;x++) {
                    double nx=.18+(x+.5)*.64/width;if(side==0?nx>=.42:nx<=.58)continue;
                    int i=y*width+x;if(gray[i]<18)continue;sr.Add(red[i]);sb.Add(blue[i]);sl.Add(gray[i]);
                }
                if(sr.Count<80)continue;
                double rr=Median(new List<double>(sr)),rb=Median(new List<double>(sb)),rl=Median(sl);int consistent=0;
                for(int i=0;i<sr.Count;i++)if(Math.Abs(sr[i]-rr)+Math.Abs(sb[i]-rb)<.045)consistent++;
                if(consistent>=sr.Count*.72 && Math.Abs(rr-referenceR)+Math.Abs(rb-referenceB)>=.09){referenceRs.Add(rr);referenceBs.Add(rb);referenceLights.Add(rl);}
            }
            double[] risk=new double[3],open=new double[3];
            for(int lane=0;lane<3;lane++) {
                double left=.23+lane*.18,right=left+.18;int x0=(int)((left-.18)/.64*width),x1=(int)((right-.18)/.64*width);
                int tall=0,columns=0,openColumns=0,nearMismatch=0,nearCount=0,effect=0,visible=0;
                for(int x=x0;x<x1;x++) {
                    int run=0,best=0,compatible=0,near=0;
                    for(int y=7;y<height-6;y++) {
                        double nx=.18+(x+.5)*.64/width,ny=.28+(y+.5)*.50/height;
                        if(nx>.43 && nx<.57 && ny>.60)continue;
                        int i=y*width+x;
                        visible++;
                        // White impact/shield effects can cover the entire player and
                        // road. Missing ground behind that flash is not a solid trunk.
                        if(gray[i]>Math.Max(190,light*1.45) && Math.Abs(red[i]-blue[i])<.045){effect++;run=0;continue;}
                        bool mismatch=true;
                        for(int reference=0;reference<referenceRs.Count;reference++) {
                            double chroma=Math.Abs(red[i]-referenceRs[reference])+Math.Abs(blue[i]-referenceBs[reference]);
                            if(chroma<=.070 && gray[i]>=referenceLights[reference]*.48){mismatch=false;break;}
                        }
                        run=mismatch?run+1:0;best=Math.Max(best,run);
                        if(ny>=.54 && ny<=.71){near++;nearCount++;if(mismatch)nearMismatch++;else compatible++;}
                    }
                    if(best>=15)tall++;
                    if(near>=4 && compatible/(double)near>=.72)openColumns++;
                    columns++;
                }
                double nearRatio=nearMismatch/(double)Math.Max(1,nearCount);
                risk[lane]=Clamp(tall/(double)Math.Max(1,columns)/.50)*Clamp(nearRatio/.60)*.90;
                open[lane]=openColumns/(double)Math.Max(1,columns);
                if(lane==1)frame.EffectOcclusion=effect/(double)Math.Max(1,visible);
            }
            frame.LeftRisk=Math.Max(frame.LeftRisk,risk[0]);frame.CenterRisk=Math.Max(frame.CenterRisk,risk[1]);frame.RightRisk=Math.Max(frame.RightRisk,risk[2]);
            frame.GroundConfidence=light>=24 && frame.SceneTexture>=1.5?.85:light>=18 && frame.SceneTexture>=.6?.42:.12;
            frame.LeftOpen=open[0]*(1-frame.LeftRisk);frame.CenterOpen=open[1]*(1-frame.CenterRisk);frame.RightOpen=open[2]*(1-frame.RightRisk);
            frame.Confidence=Math.Max(frame.Confidence,Math.Max(frame.LeftRisk,Math.Max(frame.CenterRisk,frame.RightRisk))*.95);
            GroundReachability.Apply(gray,red,blue,width,height,referenceRs,referenceBs,referenceLights,frame);
            frame.PreferredDirection=frame.LeftOpen>frame.RightOpen+.12?NavigationDirection.Left:frame.RightOpen>frame.LeftOpen+.12?NavigationDirection.Right:NavigationDirection.Center;
            frame.PassageEvidence=frame.ForwardClear?"near-ground-corridor":frame.EffectOcclusion>.12?"bright-effect-occludes-ground":frame.CenterRisk>=.56?"solid-surface-ahead":"ground-continuity-uncertain";
        }
    }

    // A similarly coloured surface beyond a gap is not a reachable corridor.
    // Flood only floor-compatible cells from the visible near-foot shoulders.
    // This is an image-space check, not a depth map; weak continuity alone must
    // never turn a player model or a shadow into a confirmed cliff.
    internal static class GroundReachability {
        internal static void Apply(double[] gray,double[] red,double[] blue,int width,int height,
            List<double> rs,List<double> bs,List<double> lights,NavigationFrame frame) {
            var floor=new bool[gray.Length];var smoothContrast=new bool[gray.Length];
            for(int y=2;y<height-2;y++)for(int x=2;x<width-2;x++) {
                int i=y*width+x;double nx=.18+(x+.5)*.64/width,ny=.28+(y+.5)*.50/height;
                if(nx>.43 && nx<.57 && ny>.60)continue;
                double texture=0;int count=0;
                for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++) {
                    texture+=Math.Abs(gray[(y+dy)*width+x+dx]-gray[i]);count++;
                }
                texture/=count;
                bool similar=false,normalLight=false;
                for(int reference=0;reference<rs.Count;reference++) {
                    double chroma=Math.Abs(red[i]-rs[reference])+Math.Abs(blue[i]-bs[reference]);
                    if(chroma>.085)continue;
                    similar=true;
                    if(gray[i]>=lights[reference]*.48 && gray[i]<=Math.Max(lights[reference]*1.85,lights[reference]+38))normalLight=true;
                }
                // Broad fog/smooth void behind a lip needs both low texture and
                // a strong brightness departure from ALL near-floor references.
                bool contrast=true;
                for(int reference=0;reference<lights.Count;reference++)
                    if(gray[i]<=Math.Max(lights[reference]*1.9,lights[reference]+40))contrast=false;
                smoothContrast[i]=similar && contrast && texture<5.0 && gray[i]<190;
                floor[i]=similar && normalLight && !smoothContrast[i];
            }
            // Close isolated sampling holes, never a full missing-ground band.
            var connectedFloor=(bool[])floor.Clone();
            for(int y=3;y<height-3;y++)for(int x=3;x<width-3;x++) {
                int i=y*width+x;if(floor[i] || smoothContrast[i])continue;
                int support=0;
                for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)if(floor[(y+dy)*width+x+dx])support++;
                if(support>=7)connectedFloor[i]=true;
            }
            var reachable=new bool[gray.Length];var queue=new Queue<int>();int seeds=0;
            for(int y=height-6;y<height-2;y++)for(int x=5;x<width-5;x++) {
                int i=y*width+x;if(!connectedFloor[i])continue;
                reachable[i]=true;queue.Enqueue(i);seeds++;
            }
            if(seeds<18){frame.TerrainEvidence="near-foot-reference-occluded";return;}
            while(queue.Count>0) {
                int i=queue.Dequeue(),x=i%width;
                // Move only toward the horizon. Unrestricted flood fill could
                // label a patch reachable by going around a gap as safe to walk
                // straight into. One-cell diagonals tolerate coarse sampling.
                for(int dx=-1;dx<=1;dx++) {
                    int j=i-width+dx;if(j<0 || j>=gray.Length || Math.Abs(j%width-x)>1)continue;
                    if(!reachable[j] && connectedFloor[j]){reachable[j]=true;queue.Enqueue(j);}
                }
            }
            var reach=new double[3];var drop=new double[3];
            for(int lane=0;lane<3;lane++) {
                int x0=(int)((.23+lane*.18-.18)/.64*width),x1=(int)((.41+lane*.18-.18)/.64*width);
                int nearReach=0,total=0,voidColumns=0;
                for(int x=x0;x<x1;x++) {
                    int run=0,best=0;
                    for(int y=12;y<height-14;y++) {
                        double ny=.28+(y+.5)*.50/height;
                        int i=y*width+x;
                        if(ny>=.45 && ny<=.60){total++;if(reachable[i])nearReach++;}
                        run=smoothContrast[i]?run+1:0;best=Math.Max(best,run);
                    }
                    if(best>=6)voidColumns++;
                }
                reach[lane]=nearReach/(double)Math.Max(1,total);
                drop[lane]=Math.Min(1,voidColumns/(double)Math.Max(1,x1-x0)/.55);
            }
            frame.ReachabilityMeasured=true;
            frame.LeftReachable=reach[0];frame.CenterReachable=reach[1];frame.RightReachable=reach[2];
            frame.LeftDropRisk=drop[0];frame.CenterDropRisk=drop[1];frame.RightDropRisk=drop[2];
            // Rank only connected ground. Do not overwrite obstruction scores:
            // discontinuity and physical walls have different certainty.
            frame.LeftOpen*=Math.Min(1,reach[0]/.55)*(1-drop[0]);
            frame.CenterOpen*=Math.Min(1,reach[1]/.55)*(1-drop[1]);
            frame.RightOpen*=Math.Min(1,reach[2]/.55)*(1-drop[2]);
            frame.TerrainEvidence=drop[1]>=.55?"smooth-contrast-gap-ahead":reach[1]<.30?"front-floor-not-connected":"near-foot-connected-floor";
        }
    }

    internal sealed class NavigationPlan {
        internal bool Active, Forward, Backward, StationaryObservation;
        internal int Strafe;
        internal double SteeringSpeed;
        internal string Reason;
        internal static NavigationPlan Pass(bool forward,double steering) {
            return new NavigationPlan{Forward=forward,SteeringSpeed=steering,Reason=""};
        }
    }

    // Called once per visual frame while searching/approaching. No input is sent here.
    internal sealed class NavigationPlanner {
        private byte[] previous,baseline;
        private NavigationFrame previousFrame,motionAnchor,recoveryOrigin;
        private double previousTime=-1,blockedSince=-1,cooldownUntil;
        private double stillSeconds,lastComparable=-1,motionAnchorTime=-1,baselineTime=-1,verticalDrift;
        private double lastRecovery=-100,successfulProgress;
        private double avoidanceSince=-1,clearSince=-1;
        private NavigationFrame avoidanceView;
        private double stageSince;
        private int recoveryStage,scanAttempts,avoidStage;
        private bool previousForward;
        private double previousSteering;
        private int stillFrames,blockedFrames,escapeDirection=1,lastEscapeDirection=-1,avoidDirection=1;
        private bool recovering,avoiding;
        private bool combatContext;
        private double episodeStarted=-1,clockNow,trialStarted=-1;
        private byte[] lastTrialScene;
        private int stallTrials;
        private double softProbeSince=-1,softProbeProgress,softProbeRetryAfter;
        private NavigationFrame interruptedWalkView;
        private double interruptedWalkSeconds,interruptedWalkLast=-1,interruptedWalkStarted=-1;
        private int interruptedWalkFrames;
        private NavigationFrame netWalkOrigin;
        private double netWalkSeconds,netWalkLast=-1,netWalkStarted=-1;
        private int netWalkFrames;
        private double stallRetryAt,stallSweepSince;
        private int stallSweepDirection,stallSweepCount;
        private readonly List<NavigationFrame> failedExitViews=new List<NavigationFrame>();
        private int stalledEscapeAttempts,lastStalledEscapeDirection;
        private bool escapeRequired;
        internal int FailedExitCount {get{return failedExitViews.Count;}}
        internal int EscalatedRecoveryCount {get{return stalledEscapeAttempts;}}
        internal int UnresolvedRecoveryCycles {get;private set;}
        internal double RecoveryEpisodeSeconds {get{return episodeStarted<0?0:Math.Max(0,clockNow-episodeStarted);}}
        internal bool StuckDetected {get;private set;}
        internal int StuckCount {get;private set;}
        internal string StallReason {get;private set;}
        internal int RecoveryCount {get;private set;}
        internal int RecoveryLevel {get;private set;}
        internal bool RecoveryStartedThisStep {get;private set;}
        internal double SuppressCandidatesUntil {get;private set;}
        internal double LastRecoveryStarted {get;private set;}
        internal double RecoveryDuration {get {return BackSeconds+SideSeconds+TurnSeconds+.45+LeaveSeconds;}}
        internal double LowProgressSeconds {get{return stillSeconds;}}
        internal double InterruptedWalkNoProgressSeconds {get{return interruptedWalkSeconds;}}
        internal double InterruptedWalkWindowSeconds {get{return interruptedWalkStarted<0?0:Math.Max(0,clockNow-interruptedWalkStarted);}}
        internal double LastMotion {get;private set;}
        internal bool Recovering {get{return recovering;}}
        internal bool Avoiding {get{return avoiding;}}
        internal int EscapeDirection {get{return lastEscapeDirection;}}
        internal double DirectionHoldUntil {get;private set;}
        internal void Reset() {
            RecoveryStartedThisStep=false;
            previous=null;previousFrame=null;previousTime=-1;blockedSince=-1;ClearStill();
            stillFrames=blockedFrames=0;previousForward=false;previousSteering=0;recovering=avoiding=false;
            clearSince=-1;
            recoveryOrigin=null;softProbeSince=-1;
        }
        internal void ClearHistory(){Reset();ClearEpisode();ClearNetWalk();lastRecovery=-100;successfulProgress=0;DirectionHoldUntil=SuppressCandidatesUntil=cooldownUntil=0;lastEscapeDirection=-1;RecoveryLevel=0;}
        private void ClearNetWalk(){netWalkOrigin=null;netWalkSeconds=0;netWalkFrames=0;netWalkLast=netWalkStarted=-1;}
        private bool NetWalkFailed(NavigationFrame frame,double now,double interval,bool eligible,double steering) {
            if(netWalkOrigin!=null && (now<netWalkLast || now-netWalkLast>12 || now-netWalkStarted>25))ClearNetWalk();
            if(!eligible || !HasGrid(frame) || frame.EffectOcclusion>=.12)return false;
            if(netWalkOrigin==null){netWalkOrigin=previousFrame;netWalkStarted=now-interval;}
            if(!HasGrid(netWalkOrigin)){ClearNetWalk();return false;}
            var net=Align(netWalkOrigin,frame,24,10);
            bool yaw=Math.Abs(previousSteering)>35 || Math.Abs(steering)>35;
            // Per-frame shifts can be walking-animation bob or repeatedly sliding
            // into a wall. Clear the longer window only on substantial net travel
            // or a genuinely different background, not every 2-pixel oscillation.
            if(net.Error>=7 || net.Error<4.8 && (Math.Abs(net.Y)>=8 || !yaw && Math.Abs(net.X)>=8)) {
                ClearNetWalk();return false;
            }
            netWalkSeconds+=interval;netWalkFrames++;netWalkLast=now;
            return netWalkSeconds>=3.6 && netWalkFrames>=9 && net.Error<4.8 &&
                Math.Abs(net.Y)<=3 && (yaw || Math.Abs(net.X)<=3);
        }
        private void ClearEpisode() {
            episodeStarted=-1;UnresolvedRecoveryCycles=0;StuckDetected=false;StallReason="";
            stallTrials=0;lastTrialScene=null;trialStarted=-1;stallSweepCount=0;stallRetryAt=0;
            failedExitViews.Clear();stalledEscapeAttempts=0;lastStalledEscapeDirection=0;escapeRequired=false;
            softProbeSince=-1;softProbeRetryAfter=0;DirectionHoldUntil=SuppressCandidatesUntil=0;
            avoidanceSince=-1;avoidanceView=null;
            ClearInterruptedWalk();
        }
        private void ClearInterruptedWalk() {
            interruptedWalkView=null;interruptedWalkSeconds=0;interruptedWalkFrames=0;
            interruptedWalkLast=interruptedWalkStarted=-1;
        }
        private bool SameInterruptedWalkView(NavigationFrame frame) {
            if(interruptedWalkView==null)return false;
            // This remembers a local failed view, not a global world heading.
            // Small camera bob/yaw can bridge a pause; a genuinely new view may
            // have a new route and must not inherit the old movement debt.
            return HasGrid(interruptedWalkView) && HasGrid(frame)?
                Align(interruptedWalkView,frame,8,3).Error<4.8:
                Difference(interruptedWalkView.SceneSample,frame.SceneSample)<6;
        }
        private bool SameAvoidanceView(NavigationFrame frame) {
            if(avoidanceView==null)return false;
            return HasGrid(avoidanceView)&&HasGrid(frame)?Align(avoidanceView,frame,8,3).Error<4.8:
                Difference(avoidanceView.SceneSample,frame.SceneSample)<6;
        }
        private void BeginAvoidance(NavigationFrame frame,double now) {
            if(avoidanceSince<0){avoidanceSince=now;avoidanceView=frame;}
        }
        private void ObserveInterruptedWalk(NavigationFrame frame,double now,bool forwardRequested) {
            if(interruptedWalkView==null)return;
            if(now<interruptedWalkLast || now-interruptedWalkLast>12 || now-interruptedWalkStarted>25 ||
                !forwardRequested && frame.EffectOcclusion<.12 && !SameInterruptedWalkView(frame))ClearInterruptedWalk();
        }
        private void AccumulateInterruptedWalk(NavigationFrame frame,double now,double interval) {
            if(frame.EffectOcclusion>=.12)return;
            if(interruptedWalkView==null){interruptedWalkView=frame;interruptedWalkStarted=now-interval;}
            interruptedWalkSeconds+=interval;interruptedWalkFrames++;interruptedWalkLast=now;
        }
        private double BackSeconds {get{return 1.0+Math.Max(0,RecoveryLevel-1)*.65;}}
        private double SideSeconds {get{return 1.15+Math.Max(0,RecoveryLevel-1)*.45;}}
        private double TurnSeconds {get{return 1.05+Math.Max(0,RecoveryLevel-1)*.40;}}
        private double LeaveSeconds {get{return 1.45+Math.Max(0,RecoveryLevel-1)*.45;}}
        private static double Difference(byte[] a,byte[] b) {
            if(a==null || b==null || a.Length!=b.Length || a.Length<30)return Double.MaxValue;
            var values=new int[a.Length];for(int i=0;i<a.Length;i++)values[i]=Math.Abs(a[i]-b[i]);
            Array.Sort(values);double sum=0;int count=(int)(values.Length*.80);
            for(int i=0;i<count;i++)sum+=values[i];
            return sum/Math.Max(1,count);
        }
        private sealed class Alignment {internal double Error=Double.MaxValue;internal int X,Y;}
        private static bool HasGrid(NavigationFrame frame) {
            return frame!=null && frame.MotionGrid!=null && frame.MotionWidth>=20 && frame.MotionHeight>=20 &&
                frame.MotionGrid.Length==frame.MotionWidth*frame.MotionHeight;
        }
        private static Alignment Align(NavigationFrame older,NavigationFrame newer,int maxX,int maxY) {
            var best=new Alignment();int width=older.MotionWidth,height=older.MotionHeight;
            if(width!=newer.MotionWidth || height!=newer.MotionHeight)return best;
            double bestCost=Double.MaxValue;
            // Camera yaw produces mostly a common horizontal displacement. Register the
            // background before judging travel; small vertical bobbing is compensated too.
            for(int dy=-maxY;dy<=maxY;dy++)for(int dx=-maxX;dx<=maxX;dx++) {
                var differences=new int[31];int count=0;
                for(int y=height/4;y<height-5;y+=2)for(int x=5;x<width-5;x+=3) {
                    int xx=x+dx,yy=y+dy;if(xx<3 || xx>=width-3 || yy<3 || yy>=height-3)continue;
                    if((x>width*.39 && x<width*.61 && y>height*.60) ||
                       (xx>width*.39 && xx<width*.61 && yy>height*.60))continue;
                    int difference=Math.Abs(older.MotionGrid[y*width+x]-newer.MotionGrid[yy*width+xx]);
                    differences[Math.Min(30,difference)]++;count++;
                }
                if(count<80)continue;
                // Effects, grass and a companion can animate while the wall stays put.
                // The most stable 75% of background samples determine registration;
                // a localized animation must not erase the failed-walk history.
                int take=(int)(count*.75),used=0;double sum=0;
                for(int value=0;value<differences.Length && used<take;value++){int n=Math.Min(differences[value],take-used);sum+=n*value;used+=n;}
                double error=sum/Math.Max(1,used),cost=error+.006*(Math.Abs(dx)+Math.Abs(dy));
                if(cost<bestCost){bestCost=cost;best.Error=error;best.X=dx;best.Y=dy;}
            }
            return best;
        }
        private static bool DistributedTravel(NavigationFrame older,NavigationFrame newer,bool cameraExpected) {
            int width=older.MotionWidth,height=older.MotionHeight;if(width!=newer.MotionWidth || height!=newer.MotionHeight)return false;
            int valid=0,moving=0;bool leftMoving=false,rightMoving=false;
            // Depth-dependent parallax need not fit one whole-frame translation.
            // Require matching local translations on BOTH shoulders, not just a
            // changing patch, a flashing effect or the player's central model.
            for(int side=0;side<2;side++)for(int band=0;band<3;band++) {
                int x0=side==0?5:(int)(width*.62),x1=side==0?(int)(width*.38):width-5;
                int y0=height/4+band*(height*3/4-5)/3,y1=height/4+(band+1)*(height*3/4-5)/3;
                double bestError=Double.MaxValue;int bestX=0,bestY=0;
                for(int dy=-10;dy<=10;dy++)for(int dx=-12;dx<=12;dx++) {
                    double sum=0;int count=0;
                    for(int y=y0;y<y1;y+=2)for(int x=x0;x<x1;x+=2) {
                        int xx=x+dx,yy=y+dy;if(xx<2||xx>=width-2||yy<2||yy>=height-2)continue;
                        sum+=Math.Min(30,Math.Abs(older.MotionGrid[y*width+x]-newer.MotionGrid[yy*width+xx]));count++;
                    }
                    if(count<18)continue;double error=sum/count+.006*(Math.Abs(dx)+Math.Abs(dy));
                    if(error<bestError){bestError=error;bestX=dx;bestY=dy;}
                }
                if(bestError>=4.2)continue;valid++;
                if(Math.Abs(bestY)>1 || !cameraExpected && Math.Abs(bestX)>1){moving++;if(side==0)leftMoving=true;else rightMoving=true;}
            }
            return valid>=4 && moving>=3 && leftMoving && rightMoving;
        }
        private bool HasLowProgress(NavigationFrame frame,double now,double interval,bool grid,double requestedSteering) {
            if(grid) {
                bool cameraExpected=Math.Abs(previousSteering)>35 || Math.Abs(requestedSteering)>35;
                var step=Align(previousFrame,frame,6,2);LastMotion=step.Error;
                if(step.Error>=3.2 || Math.Abs(step.Y)>1 || !cameraExpected && Math.Abs(step.X)>1) {
                    if(step.Error<5 && (Math.Abs(step.Y)>1 || !cameraExpected && Math.Abs(step.X)>1))successfulProgress+=interval;
                    // Real travel past close objects has depth-dependent parallax,
                    // so a single whole-frame translation can fit poorly. Sustained
                    // change while walking straight through a visible corridor is
                    // still progress evidence; a commanded yaw or a flash is not.
                    else if(step.Error>=5 && frame.GroundMeasured && frame.GroundConfidence>=.35 &&
                        (frame.ForwardClear || frame.CautiousPassage) && frame.EffectOcclusion<.12 &&
                        DistributedTravel(previousFrame,frame,cameraExpected)){successfulProgress+=interval;return false;}
                    else if(step.Error>=3.2)return true;
                    return false;
                }
                if(motionAnchor==null){motionAnchor=previousFrame;motionAnchorTime=previousTime;verticalDrift=0;}
                if(now-motionAnchorTime>=.60) {
                    var window=Align(motionAnchor,frame,24,4);
                    if(window.Error<4.5 && (Math.Abs(window.Y)>1 || !cameraExpected && Math.Abs(window.X)>1)) {
                        if(window.Error<5 && (Math.Abs(window.Y)>1 || !cameraExpected && Math.Abs(window.X)>1))successfulProgress+=now-motionAnchorTime;
                        return false;
                    }
                    if(window.Error>=4.5){motionAnchor=frame;motionAnchorTime=now;verticalDrift=0;return true;}
                    // Walking gradually across the ground must not be mistaken for a
                    // stationary scene just because each individual frame moved little.
                    verticalDrift+=window.Y;
                    if(Math.Abs(verticalDrift)>=2){successfulProgress+=now-motionAnchorTime;return false;}
                    motionAnchor=frame;motionAnchorTime=now;
                }
                return true;
            }
            LastMotion=Difference(previous,frame.SceneSample);
            if(baseline==null){baseline=previous;baselineTime=previousTime;}
            double total=Difference(baseline,frame.SceneSample);
            // The fallback measures travel over an accumulated window. Credit
            // that window, not only its last frame, just as the grid path does.
            // Otherwise slow continuous travel cannot renew a short probe.
            if(total>5 && Math.Abs(previousSteering)<90)successfulProgress+=Math.Max(interval,now-baselineTime);
            return LastMotion<2.6 && total<=5;
        }
        internal NavigationPlan Step(NavigationFrame frame,double now,bool forwardRequested,double steeringRequested) {return Step(frame,now,forwardRequested,steeringRequested,false);}
        internal NavigationPlan Step(NavigationFrame frame,double now,bool forwardRequested,double steeringRequested,bool combat) {
            combatContext=combat;
            clockNow=now;
            RecoveryStartedThisStep=false;
            if(frame==null || frame.SceneSample==null) {Reset();return NavigationPlan.Pass(forwardRequested,steeringRequested);}
            if(!avoiding && !recovering && avoidanceSince>=0 && (now<avoidanceSince || now-avoidanceSince>12 ||
                !SameAvoidanceView(frame) || (combatContext?!frame.SolidObstacle:frame.ForwardClear))) {
                avoidanceSince=-1;avoidanceView=null;
            }
            ObserveInterruptedWalk(frame,now,forwardRequested);
            double interval=previousTime<0?0:now-previousTime;
            if(interval<0 || interval>1.0) {
                // A delayed observation cannot authorize skipping the retreat/turn
                // schedule or continuing an old forward command without inspecting.
                ClearStill();blockedSince=-1;blockedFrames=0;previousForward=false;
                if(recovering){
                    // Resume a retreat/side-step/turn only after another reliable
                    // frame; do not skip it merely because processing ran long.
                    if(recoveryStage==4)recoveryStage=3;
                    else if(recoveryStage>=6 && recoveryStage<10)recoveryStage=6;
                    stageSince=now;clearSince=-1;
                }
                if(avoiding){avoidStage=-1;stageSince=now;clearSince=-1;}
                var delayed=new NavigationPlan{Active=true,StationaryObservation=true,Reason="视觉帧间隔过长，停步重新确认前路"};
                Remember(frame,now,delayed);return delayed;
            }
            // Reset() can cancel an action for combat/interaction, but cannot erase
            // an unresolved local-navigation episode and restart blind attempts.
            if(StuckDetected && !recovering){recovering=true;avoiding=false;recoveryStage=6;stageSince=now;clearSince=-1;}
            if(recovering) {
                if(previousForward && interval>=.05 && frame.SceneTexture>=2.5) {
                    if(HasLowProgress(frame,now,interval,HasGrid(previousFrame)&&HasGrid(frame),0)){stillSeconds+=interval;stillFrames++;}
                    else ClearStill();
                    if(successfulProgress>=3)ClearEpisode();
                }else ClearStill();
                NavigationPlan recovery=Recover(frame,now);
                Remember(frame,now,recovery);return recovery;
            }
            if(avoiding) {
                bool passageUsable=combatContext?!frame.SolidObstacle:frame.ForwardClear || frame.CautiousPassage && now>=softProbeRetryAfter;
                double avoidanceBudget=frame.GroundMeasured?2.2:1.6;
                // A long frame safely stops input but cannot renew this wall's
                // total observation budget. Act on the next reliable frame.
                if(avoidanceSince>=0 && now-avoidanceSince>=avoidanceBudget && !passageUsable)
                    return StartRecovery(frame,now,avoidDirection,"前路持续无法确认，观察预算已用完，后退换向");
                if(avoidStage<0) {
                    if(passageUsable) {
                        avoiding=false;blockedSince=-1;blockedFrames=0;avoidanceSince=-1;avoidanceView=null;
                        var cleared=new NavigationPlan{Active=true,StationaryObservation=true,Reason="短暂遮挡已消失，重新确认目标方向"};Remember(frame,now,cleared);return cleared;
                    }
                    if(now-stageSince<.60) {
                        var pending=new NavigationPlan{Active=true,StationaryObservation=true,Reason="停步确认遮挡持续存在，暂不转向"};Remember(frame,now,pending);return pending;
                    }
                    avoidStage=0;stageSince=now;lastEscapeDirection=avoidDirection;DirectionHoldUntil=Math.Max(DirectionHoldUntil,now+35);
                }
                if(now-avoidanceSince>=avoidanceBudget && !passageUsable)return StartRecovery(frame,now,avoidDirection,"连续扫描未发现通路，后退离开原角落");
                NavigationPlan avoidance;
                if(avoidStage==0 && now-stageSince>=.60){avoidStage=1;stageSince=now;clearSince=-1;}
                if(avoidStage==1) {
                    if(passageUsable){if(clearSince<0)clearSince=now;}else clearSince=-1;
                    if(now-stageSince>=.35 && clearSince>=0 && now-clearSince>=.25){
                        avoiding=false;blockedSince=-1;blockedFrames=0;avoidanceSince=-1;avoidanceView=null;
                        avoidance=new NavigationPlan{Active=true,StationaryObservation=true,Reason="前路地面连续，停稳后重新选目标"};
                    }else if(now-stageSince>=.45){
                        if(now-avoidanceSince>=avoidanceBudget)return StartRecovery(frame,now,avoidDirection,"连续扫描未发现通路，后退离开原角落");
                        avoidStage=0;stageSince=now;
                        avoidance=new NavigationPlan{Active=true,SteeringSpeed=avoidDirection*440,Reason="前路仍不明确，保持同向继续查看"};
                    }else avoidance=new NavigationPlan{Active=true,StationaryObservation=true,Reason="停稳确认前方地面是否可通过"};
                }else avoidance=new NavigationPlan{Active=true,SteeringSpeed=avoidDirection*440,Reason="前方遮挡，保持方向绕向开阔一侧"};
                Remember(frame,now,avoidance);return avoidance;
            }
            bool grid=HasGrid(previousFrame) && HasGrid(frame);
            double steeringLimit=grid?480:240;
            bool eligible=interval>=.05 && previousForward && Math.Abs(previousSteering)<=steeringLimit &&
                forwardRequested && Math.Abs(steeringRequested)<=steeringLimit && frame.SceneTexture>=2.5;
            if(NetWalkFailed(frame,now,interval,eligible && now>=cooldownUntil,steeringRequested))
                return StartRecovery(frame,now,ChooseSide(frame,now),"短走反复回到相同位置，停止原方向并后退换向");
            if(eligible && now>=cooldownUntil) {
                double progressBefore=successfulProgress;
                if(HasLowProgress(frame,now,interval,grid,steeringRequested)) {
                    stillSeconds+=interval;stillFrames++;lastComparable=now;
                    AccumulateInterruptedWalk(frame,now,interval);
                } else {
                    ClearStill();
                    if(successfulProgress>progressBefore)ClearInterruptedWalk();
                }
            }else if(!forwardRequested || !previousForward || now-lastComparable>.6 || frame.SceneTexture<2.5)ClearStill();
            if(stillSeconds>=2.8 && stillFrames>=8) {
                return StartRecovery(frame,now,ChooseSide(frame,now),"前进约三秒仍无实际进展，放弃旧目标并脱困");
            }
            if(forwardRequested && interruptedWalkSeconds>=3.6 && interruptedWalkFrames>=9) {
                return StartRecovery(frame,now,ChooseSide(frame,now),"多段短走累计无位移，停止重复前进并换向脱困");
            }
            if(successfulProgress>=3 && interruptedWalkSeconds==0)ClearEpisode();
            bool cautiousAllowed=false;
            if(!combatContext && forwardRequested && !frame.ForwardClear && frame.CautiousPassage && now>=softProbeRetryAfter) {
                if(softProbeSince<0){softProbeSince=now;softProbeProgress=successfulProgress;}
                // Actual translation renews the small budget. Static scenery
                // ends this attempt even when the obstruction score is zero.
                if(successfulProgress-softProbeProgress>=.45){softProbeSince=now;softProbeProgress=successfulProgress;}
                cautiousAllowed=now-softProbeSince<1.2;
                if(!cautiousAllowed){softProbeRetryAfter=now+4;softProbeSince=-1;}
            }else if(!forwardRequested || frame.ForwardClear || !frame.CautiousPassage)softProbeSince=-1;
            bool blocked=forwardRequested && (frame.GroundMeasured?(combatContext?frame.SolidObstacle:!frame.ForwardClear && !cautiousAllowed):Math.Abs(steeringRequested)<350 && frame.Confidence>=.58 && frame.CenterRisk>=.66);
            if(blocked) {
                if(blockedSince<0){blockedSince=now;blockedFrames=0;}blockedFrames++;
            }else {blockedSince=-1;blockedFrames=0;}
            NavigationPlan result=NavigationPlan.Pass(forwardRequested,steeringRequested);
            if(cautiousAllowed){result.SteeringSpeed=0;result.Reason="前方部分地面可见，短步验证实际位移";}
            if(blocked && frame.GroundMeasured) {
                avoiding=true;BeginAvoidance(frame,now);stageSince=now;avoidStage=-1;clearSince=-1;avoidDirection=ChooseSide(frame,now);
                result=new NavigationPlan{Active=true,StationaryObservation=true,Reason="前方缺少通路证据，先停步观察"};
            }
            if(!frame.GroundMeasured && blockedSince>=0 && now-blockedSince>=.55 && blockedFrames>=3) {
                avoiding=true;BeginAvoidance(frame,now);stageSince=now;avoidStage=0;clearSince=-1;avoidDirection=ChooseSide(frame,now);
                lastEscapeDirection=avoidDirection;DirectionHoldUntil=Math.Max(DirectionHoldUntil,now+35);
                result=new NavigationPlan{Active=true,SteeringSpeed=avoidDirection*440,Reason="前方持续出现遮挡，转向较开阔一侧"};
                ClearStill();
            }
            Remember(frame,now,result);return result;
        }
        private NavigationPlan StartRecovery(NavigationFrame frame,double now,int direction,string reason) {
            if(UnresolvedRecoveryCycles>=3)return EnterStall(frame,now);
            if(episodeStarted<0){episodeStarted=now;SuppressCandidatesUntil=now+6;}
            UnresolvedRecoveryCycles++;
            RecoveryLevel=now-lastRecovery<45 && successfulProgress<3?Math.Min(3,RecoveryLevel+1):1;
            int opening=frame.ClearerSide();
            if(opening!=0)direction=opening;
            else if(UnresolvedRecoveryCycles==2)direction=-lastEscapeDirection;
            else if(RecoveryLevel>=2 && now<DirectionHoldUntil)direction=ChooseSide(frame,now);
            recovering=true;avoiding=false;RecoveryCount++;escapeDirection=direction;
            avoidanceSince=-1;avoidanceView=null;
            ClearInterruptedWalk();
            ClearNetWalk();
            recoveryOrigin=frame;
            recoveryStage=0;stageSince=now;scanAttempts=0;clearSince=-1;DirectionHoldUntil=now+12;
            RecoveryStartedThisStep=true;LastRecoveryStarted=lastRecovery=now;successfulProgress=0;
            lastEscapeDirection=escapeDirection;ClearStill();blockedSince=-1;blockedFrames=0;
            var plan=new NavigationPlan{Active=true,Backward=true,Reason=reason};
            Remember(frame,now,plan);return plan;
        }
        private NavigationPlan EnterStall(NavigationFrame frame,double now) {
            if(!StuckDetected){StuckCount++;StuckDetected=true;}
            StallReason="连续三轮未确认进展，停稳索敌后定时查看新的出口";
            stallRetryAt=now+8;stallSweepSince=-1;
            recovering=true;avoiding=false;recoveryStage=6;stageSince=now;clearSince=-1;
            DirectionHoldUntil=SuppressCandidatesUntil=0;ClearStill();
            var plan=new NavigationPlan{Active=true,StationaryObservation=true,Reason=StallReason};
            Remember(frame,now,plan);return plan;
        }
        private bool FailedExit(NavigationFrame frame) {
            foreach(var failed in failedExitViews) {
                // Compensate only small camera bob/yaw. This is a local failed
                // view, not a global world heading or a pathfinding map.
                if(HasGrid(failed) && HasGrid(frame)) {
                    if(Align(failed,frame,4,2).Error<4.2)return true;
                }else if(Difference(failed.SceneSample,frame.SceneSample)<8)return true;
            }
            return false;
        }
        private void RememberFailedExit(NavigationFrame frame) {
            if(!FailedExit(frame)) {
                if(failedExitViews.Count>=4)failedExitViews.RemoveAt(0);
                failedExitViews.Add(new NavigationFrame{SceneSample=(byte[])frame.SceneSample.Clone(),
                    MotionGrid=frame.MotionGrid==null?null:(byte[])frame.MotionGrid.Clone(),MotionWidth=frame.MotionWidth,MotionHeight=frame.MotionHeight});
            }
            escapeRequired=true;
        }
        private NavigationPlan StartStalledEscape(NavigationFrame frame,double now) {
            int opening=frame.ClearerSide();
            int direction=lastStalledEscapeDirection==0?ChooseSide(frame,now):-lastStalledEscapeDirection;
            // A remembered failed view overrules its misleading open-floor
            // score. Otherwise a newly clear shoulder can choose the new route.
            if(opening!=0 && (!FailedExit(frame) || opening!=lastStalledEscapeDirection))direction=opening;
            stalledEscapeAttempts++;RecoveryCount++;RecoveryLevel=3;RecoveryStartedThisStep=true;
            lastStalledEscapeDirection=escapeDirection=lastEscapeDirection=direction;
            recoveryStage=10;stageSince=now;clearSince=-1;DirectionHoldUntil=now+10;
            LastRecoveryStarted=lastRecovery=now;successfulProgress=0;ClearStill();
            return new NavigationPlan{Active=true,Backward=true,Reason="同一出口试走无位移，先后退再侧移改向"};
        }
        private NavigationPlan Recover(NavigationFrame frame,double now) {
            bool passageUsable=RecoveryPassageUsable(frame);
            double elapsed=now-stageSince;
            if(recoveryStage>=6) {
                // Failed short forward probes must change position/facing before
                // another trial. A visually open patch alone cannot retry W.
                if(recoveryStage>=10) {
                    double grow=Math.Min(3,stalledEscapeAttempts-1);
                    if(recoveryStage==10 && elapsed>=1.35+grow*.35){recoveryStage=11;stageSince=now;elapsed=0;}
                    else if(recoveryStage==11 && elapsed>=1.15+grow*.30){recoveryStage=12;stageSince=now;elapsed=0;}
                    else if(recoveryStage==12 && elapsed>=1.05+grow*.30){recoveryStage=13;stageSince=now;elapsed=0;clearSince=-1;}
                    if(recoveryStage==10)return new NavigationPlan{Active=true,Backward=true,Reason="失败出口已记住，后退远离石块"};
                    if(recoveryStage==11)return new NavigationPlan{Active=true,Strafe=escapeDirection,Reason="退出原路线，保持侧移绕过阻挡"};
                    if(recoveryStage==12)return new NavigationPlan{Active=true,SteeringSpeed=escapeDirection*520,Reason="侧移后改向，避开刚才失败的出口"};
                    if(elapsed<.55)return new NavigationPlan{Active=true,StationaryObservation=true,Reason="改道后停稳索敌并验证新出口"};
                    recoveryStage=6;stageSince=now;stallRetryAt=now+6;clearSince=-1;escapeRequired=false;
                }
                // Wait and probe targets, then inspect one bounded new direction.
                // A safety limit must not become a permanent movement disable.
                if(recoveryStage==8) {
                    if(now-stallSweepSince<.70)return new NavigationPlan{Active=true,SteeringSpeed=stallSweepDirection*420,Reason="受困后定时查看新出口"};
                    recoveryStage=9;stageSince=now;clearSince=-1;
                }
                if(recoveryStage==9) {
                    if(now-stageSince<.45)return new NavigationPlan{Active=true,StationaryObservation=true,Reason="新方向停稳索敌并检查地面"};
                    recoveryStage=6;stageSince=now;stallRetryAt=now+8;
                }
                bool trialPassage=frame.ForwardClear || frame.CautiousPassage;
                if(recoveryStage==7) {
                    if(!StuckDetected){recovering=false;ClearStill();return new NavigationPlan{Active=true,StationaryObservation=true,Reason="已确认连续位移，解除局部脱困告警"};}
                    if(!trialPassage || stillSeconds>=1.2 || now-trialStarted>=4) {
                        RememberFailedExit(frame);
                        recoveryStage=6;stageSince=now;clearSince=-1;stallRetryAt=now+2;ClearStill();
                    }else return new NavigationPlan{Active=true,Forward=true,Reason="新出口短程验证实际位移"};
                }
                if(trialPassage && frame.EffectOcclusion<.12){if(clearSince<0)clearSince=now;}else clearSince=-1;
                bool failedDirection=FailedExit(frame);
                bool freshTrial=!escapeRequired && !failedDirection && (stallTrials==0 || now>=stallRetryAt || now-trialStarted>=3 && Difference(lastTrialScene,frame.SceneSample)>=12);
                if(freshTrial && clearSince>=0 && now-clearSince>=.6) {
                    stallTrials++;lastTrialScene=frame.SceneSample;trialStarted=stageSince=now;recoveryStage=7;ClearStill();
                    return new NavigationPlan{Active=true,Forward=true,Reason="新出口短程验证实际位移"};
                }
                // During combat the target-facing controller owns these pauses.
                if(!combatContext && now>=stallRetryAt) {
                    if(escapeRequired || failedDirection || stalledEscapeAttempts>0)return StartStalledEscape(frame,now);
                    int opening=frame.ClearerSide();
                    stallSweepDirection=opening!=0?opening:(++stallSweepCount%2==1?-lastEscapeDirection:lastEscapeDirection);
                    recoveryStage=8;stallSweepSince=stageSince=now;clearSince=-1;stallRetryAt=now+9;
                    return new NavigationPlan{Active=true,SteeringSpeed=stallSweepDirection*420,Reason="受困后定时查看新出口"};
                }
                return new NavigationPlan{Active=true,StationaryObservation=true,Reason=StallReason};
            }
            // Intermittent ground visibility must not reset the inspect/leave
            // timers forever within a single round. The whole round is bounded.
            if(now-LastRecoveryStarted>=RecoveryDuration+5)
                return StartRecovery(frame,now,ChooseSide(frame,now),"本轮脱困持续未确认进展，结束旧尝试后重新选择出口");
            if(recoveryStage==0 && elapsed>=BackSeconds){recoveryStage=1;stageSince=now;}
            else if(recoveryStage==1 && elapsed>=SideSeconds){recoveryStage=2;stageSince=now;}
            else if(recoveryStage==2 && elapsed>=TurnSeconds){recoveryStage=3;stageSince=now;clearSince=-1;}
            else if(recoveryStage==5 && elapsed>=.65){recoveryStage=3;stageSince=now;clearSince=-1;}
            if(recoveryStage==3) {
                if(passageUsable){if(clearSince<0)clearSince=now;}else clearSince=-1;
                if(now-stageSince>=.45 && clearSince>=0 && now-clearSince>=.3){recoveryStage=4;stageSince=now;}
                else if(now-stageSince>=.70){
                    if(++scanAttempts>=3)return StartRecovery(frame,now,escapeDirection,"换向后仍无通路，升级后退继续退出角落");
                    int opening=frame.ClearerSide();
                    if(opening!=0){escapeDirection=lastEscapeDirection=opening;DirectionHoldUntil=now+12;}
                    recoveryStage=5;stageSince=now;
                }
            }
            if(recoveryStage==4 && !passageUsable){recoveryStage=3;stageSince=now;clearSince=-1;}
            if(recoveryStage==4 && now-stageSince>=LeaveSeconds){recovering=false;cooldownUntil=now+.4;ClearStill();return new NavigationPlan{Active=true,StationaryObservation=true,Reason="脱困结束，暂时绕开原目标"};}
            if(recoveryStage==0)return new NavigationPlan{Active=true,Backward=true,Reason="前进无进展，后退离开障碍（第 "+RecoveryLevel+" 级）"};
            if(recoveryStage==1)return new NavigationPlan{Active=true,Strafe=escapeDirection,Reason="绕开遮挡，向侧面移动"};
            if(recoveryStage==2 || recoveryStage==5)return new NavigationPlan{Active=true,SteeringSpeed=escapeDirection*(500+80*(RecoveryLevel-1)),Reason="保持离开方向，继续查看开阔通路"};
            if(recoveryStage==4)return new NavigationPlan{Active=true,Forward=true,Reason="已确认前方地面，离开原来受阻的位置"};
            return new NavigationPlan{Active=true,StationaryObservation=true,Reason="脱困转向后停稳，确认前方通路"};
        }
        private bool RecoveryPassageUsable(NavigationFrame frame) {
            if(frame.ForwardClear || frame.CautiousPassage)return true;
            // A large transformed player may hide the centre even after leaving a
            // wall. In combat, a changed view plus a visible ground shoulder may
            // validate the exit. Mere absence of a wall, or a bright flash, cannot.
            return combatContext && !frame.SolidObstacle && frame.GroundMeasured && frame.GroundConfidence>=.35 &&
                frame.CenterOpen>=.18 && Math.Max(frame.LeftOpen,frame.RightOpen)>=.70 && frame.EffectOcclusion<.12 &&
                (!frame.ReachabilityMeasured || frame.CenterReachable>=.20) &&
                recoveryOrigin!=null && recoveryOrigin.SceneSample!=null && frame.SceneSample!=null &&
                recoveryOrigin.SceneSample.Length==frame.SceneSample.Length && frame.SceneSample.Length>=30 &&
                Difference(recoveryOrigin.SceneSample,frame.SceneSample)>=8;
        }
        private int ChooseSide(NavigationFrame frame,double now) {
            // A clearly observed opening can supersede history; ambiguous left/right
            // scores cannot. This avoids both oscillation and loyalty to a blocked side.
            int opening=frame.ClearerSide();if(opening!=0)return opening;
            if(now<DirectionHoldUntil && successfulProgress<3)return lastEscapeDirection;
            if(frame.GroundMeasured && frame.GroundConfidence>=.35 && Math.Abs(frame.LeftOpen-frame.RightOpen)>.12)return frame.LeftOpen>frame.RightOpen?-1:1;
            if(frame.LeftRisk+.08<frame.RightRisk)return -1;
            if(frame.RightRisk+.08<frame.LeftRisk)return 1;
            return lastEscapeDirection;
        }
        private void ClearStill(){stillSeconds=0;stillFrames=0;baseline=null;baselineTime=-1;motionAnchor=null;motionAnchorTime=-1;verticalDrift=0;lastComparable=-1;}
        private void Remember(NavigationFrame frame,double now,NavigationPlan plan) {
            previous=frame.SceneSample;previousFrame=frame;previousTime=now;previousForward=plan.Forward;previousSteering=plan.SteeringSpeed;
        }
    }
}
