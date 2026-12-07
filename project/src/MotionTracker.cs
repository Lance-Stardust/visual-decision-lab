using System;
using System.Collections.Generic;
using System.Drawing;

namespace QijieFarm {
    // This confirms visible autonomous translation, not species or hostility. Stationary
    // monsters remain unknown; a real enemy health bar may bypass this appearance check.
    internal sealed class UnitMotionTracker {
        private sealed class Frame {
            internal int Width,Height;
            internal byte[] Gray;
            internal Frame(Pixels pixels) {
                Width=pixels.Width;Height=pixels.Height;Gray=new byte[Width*Height];
                for(int i=0;i<Gray.Length;i++){int j=i*4;Gray[i]=(byte)((pixels.Data[j+2]*77+pixels.Data[j+1]*150+pixels.Data[j]*29)>>8);}
            }
            internal double At(int x,int y){return Gray[Math.Max(0,Math.Min(Height-1,y))*Width+Math.Max(0,Math.Min(Width-1,x))];}
        }
        private sealed class Track {
            internal int Id;
            internal Rectangle Box;
            internal double[] Signature;
            internal double LastSeen,Confirmed=-100,ObservedSince=-1,FirstMove=-1,LastMove=-1;
            internal double ResidualX,ResidualY,Path,FootX,FootY;
            internal bool HasFoot;
            internal int MovingFrames,FootSupportedFrames;
            internal void ClearEvidence(){ObservedSince=FirstMove=LastMove=-1;ResidualX=ResidualY=Path=0;MovingFrames=FootSupportedFrames=0;}
        }
        private sealed class Flow {
            internal double X,Y,Confidence;
            internal bool Reliable;
        }
        private Frame previous;
        private readonly List<Track> tracks=new List<Track>();
        private double previousTime=-1,stationarySince=-1;
        private int nextId=1;
        internal double GlobalX {get;private set;}
        internal double GlobalY {get;private set;}
        internal double GlobalConfidence {get;private set;}
        internal bool ObservationStable {get;private set;}
        internal string Status {get;private set;}
        internal void Reset() {
            previous=null;tracks.Clear();previousTime=stationarySince=-1;
            GlobalX=GlobalY=GlobalConfidence=0;ObservationStable=false;Status="等待静止观察";
        }
        internal void Update(Pixels pixels,IList<UnitCandidate> candidates,double now,bool stationaryObservation) {
            var current=new Frame(pixels);
            if(previousTime>=0 && (now<=previousTime || now-previousTime>1.0 || previous.Width!=current.Width || previous.Height!=current.Height))Reset();
            var flow=previous==null?new Flow():Estimate(previous,current,candidates,tracks);
            GlobalX=flow.X;GlobalY=flow.Y;GlobalConfidence=flow.Confidence;
            bool settled=stationaryObservation && flow.Reliable && Math.Abs(flow.X)<=1.5 && Math.Abs(flow.Y)<=1.5;
            if(settled){if(stationarySince<0)stationarySince=now;}else stationarySince=-1;
            ObservationStable=settled && now-stationarySince>=.45;
            Status=!stationaryObservation?"等待停步观察":!flow.Reliable?"背景运动无法确认，继续观察":!settled?"画面仍在移动，等待稳定":!ObservationStable?"等待镜头稳定":"静止观察候选自主位移";
            var used=new HashSet<Track>();
            foreach(var unit in candidates) {
                unit.MotionScore=0;
                var signature=Signature(current,unit.Box);Track best=null;double bestCost=Double.MaxValue,similarity=0;
                double footX,footY;bool hasFoot=Foot(current,unit.Box,out footX,out footY);
                foreach(var track in tracks) {
                    if(used.Contains(track) || now-track.LastSeen>.75)continue;
                    double sizeX=unit.Box.Width/(double)Math.Max(1,track.Box.Width),sizeY=unit.Box.Height/(double)Math.Max(1,track.Box.Height);
                    if(sizeX<.60 || sizeX>1.67 || sizeY<.60 || sizeY>1.67)continue;
                    double dx=CenterX(unit.Box)-CenterX(track.Box)-(flow.Reliable?flow.X:0),dy=CenterY(unit.Box)-CenterY(track.Box)-(flow.Reliable?flow.Y:0);
                    double distance=Math.Sqrt(dx*dx+dy*dy),limit=Math.Max(14,Math.Min(34,track.Box.Width*.65));
                    if(distance>limit)continue;
                    double appearance=Similarity(signature,track.Signature);if(appearance<.63)continue;
                    // Carrying a confirmed identity requires stronger continuity than merely
                    // associating an unconfirmed outline. Otherwise a nearby rock can inherit
                    // six seconds of confirmation after the moving unit leaves or is hidden.
                    double confirmedLimit=Math.Max(5,Math.Min(12,track.Box.Width*.16));
                    if(now-track.Confirmed<=6 && (appearance<.84 || distance>confirmedLimit))continue;
                    double cost=distance/limit+(1-appearance)*1.3+Math.Abs(Math.Log(sizeX))*.4+Math.Abs(Math.Log(sizeY))*.4;
                    if(cost<bestCost){best=track;bestCost=cost;similarity=appearance;}
                }
                if(best==null){best=new Track{Id=nextId++,Box=unit.Box,Signature=signature,LastSeen=now};tracks.Add(best);}
                bool adjacent=previousTime>=0 && Math.Abs(best.LastSeen-previousTime)<.001;
                double residualX=CenterX(unit.Box)-CenterX(best.Box)-flow.X,residualY=CenterY(unit.Box)-CenterY(best.Box)-flow.Y;
                if(ObservationStable && adjacent && similarity>=.70) {
                    if(best.LastMove>=0 && now-best.LastMove>2.5)best.ClearEvidence();
                    if(best.ObservedSince<0)best.ObservedSince=now;
                    double step=Math.Sqrt(residualX*residualX+residualY*residualY);
                    // Small segmentation jitter is ignored; all larger reversals count against
                    // coherence, so swaying grass cannot accumulate unlimited travel distance.
                    if(step>=1.2) {
                        if(best.FirstMove<0)best.FirstMove=now;best.LastMove=now;
                        best.ResidualX+=residualX;best.ResidualY+=residualY;best.Path+=step;best.MovingFrames++;
                        double fx=footX-best.FootX-flow.X,fy=footY-best.FootY-flow.Y,footStep=Math.Sqrt(fx*fx+fy*fy);
                        // Leaves may sway while their base stays planted. Require the lower
                        // silhouette to travel with the body, not just a changing upper box.
                        if(hasFoot && best.HasFoot && footStep>=step*.45 && footStep<=step*2.5 && (fx*residualX+fy*residualY)>=footStep*step*.72)best.FootSupportedFrames++;
                    }
                    double net=Math.Sqrt(best.ResidualX*best.ResidualX+best.ResidualY*best.ResidualY);
                    double coherence=net/Math.Max(.01,best.Path),required=Math.Max(5,Math.Min(10,unit.Box.Width*.15));
                    double duration=best.FirstMove<0?0:now-best.FirstMove;
                    unit.MotionScore=Math.Min(1,net/required)*Math.Min(1,best.MovingFrames/3.0)*Math.Min(1,best.FootSupportedFrames/3.0)*coherence;
                    if(step>=1.2 && best.MovingFrames>=3 && best.FootSupportedFrames>=3 && best.FootSupportedFrames>=best.MovingFrames*.75 && duration>=.45 && net>=required && coherence>=.86 && unit.DarkDensity>=.26)best.Confirmed=now;
                    // A stationary candidate is not rejected. Drop old, incoherent wobble so a
                    // monster that starts walking later gets a fresh opportunity to confirm.
                    if(best.FirstMove>=0 && now-best.FirstMove>2.8 && coherence<.70)best.ClearEvidence();
                }else best.ClearEvidence();
                if(!adjacent && best.LastSeen!=now)best.Confirmed=-100;
                if(previous!=null && !flow.Reliable)best.Confirmed=-100;
                unit.MotionConfirmed=now-best.Confirmed<=6;
                unit.MotionTrackId=best.Id;
                unit.MotionObservedSeconds=best.ObservedSince<0?0:now-best.ObservedSince;
                unit.MotionEvidence=unit.MotionConfirmed?"已观察到自主位移":ObservationStable?"等待候选自主位移":Status;
                if(unit.MotionConfirmed)unit.MotionScore=Math.Max(.86,unit.MotionScore);
                best.Box=unit.Box;best.Signature=signature;best.FootX=footX;best.FootY=footY;best.HasFoot=hasFoot;best.LastSeen=now;used.Add(best);
            }
            tracks.RemoveAll(delegate(Track track){return now-track.LastSeen>.75;});
            previous=current;previousTime=now;
        }
        private static double CenterX(Rectangle r){return r.X+r.Width*.5;}
        private static double CenterY(Rectangle r){return r.Y+r.Height*.5;}
        private static bool Foot(Frame frame,Rectangle box,out double x,out double y) {
            double sumX=0,sumY=0;int count=0;
            int top=box.Y+(int)(box.Height*.62),bottom=box.Bottom-1;
            for(int row=top;row<bottom;row++)for(int col=box.Left+1;col<box.Right-1;col++)if(frame.At(col,row)<90){sumX+=col;sumY+=row;count++;}
            x=count>0?sumX/count:0;y=count>0?sumY/count:0;return count>=6;
        }
        private static double[] Signature(Frame frame,Rectangle box) {
            box.Inflate(Math.Max(3,box.Width/5),Math.Max(3,box.Height/5));
            var values=new double[16*12];double mean=0,norm=0;
            for(int y=0;y<12;y++)for(int x=0;x<16;x++){int i=y*16+x;values[i]=frame.At(box.X+(int)((x+.5)*box.Width/16),box.Y+(int)((y+.5)*box.Height/12));mean+=values[i];}
            mean/=values.Length;for(int i=0;i<values.Length;i++){values[i]-=mean;norm+=values[i]*values[i];}
            norm=Math.Sqrt(norm);if(norm>1)for(int i=0;i<values.Length;i++)values[i]/=norm;return values;
        }
        private static double Similarity(double[] a,double[] b){double score=0;for(int i=0;i<a.Length;i++)score+=a[i]*b[i];return score;}
        private static bool Excluded(int x,int y,IList<UnitCandidate> candidates,List<Track> tracks) {
            foreach(var unit in candidates){var box=unit.Box;box.Inflate(24,24);if(box.Contains(x,y))return true;}
            foreach(var track in tracks){var box=track.Box;box.Inflate(24,24);if(box.Contains(x,y))return true;}return false;
        }
        private static Flow Estimate(Frame before,Frame after,IList<UnitCandidate> candidates,List<Track> tracks) {
            var xs=new List<double>();var ys=new List<double>();
            for(int row=0;row<5;row++)for(int col=0;col<8;col++) {
                int x=(int)(before.Width*(.19+col*.083)),y=(int)(before.Height*(.25+row*.095));
                if(x>before.Width*.41 && x<before.Width*.59 && y>before.Height*.55 || Excluded(x,y,candidates,tracks))continue;
                double sum=0,square=0;
                for(int py=-12;py<=12;py+=4)for(int px=-12;px<=12;px+=4){double v=before.At(x+px,y+py);sum+=v;square+=v*v;}
                if(square/49-(sum/49)*(sum/49)<100)continue;
                int bestX=0,bestY=0;double best=Double.MaxValue;
                for(int dy=-12;dy<=12;dy+=3)for(int dx=-12;dx<=12;dx+=3) {
                    double cost=PatchCost(before,after,x,y,dx,dy);if(cost<best){best=cost;bestX=dx;bestY=dy;}
                }
                int coarseX=bestX,coarseY=bestY;
                for(int dy=coarseY-2;dy<=coarseY+2;dy++)for(int dx=coarseX-2;dx<=coarseX+2;dx++) {
                    double cost=PatchCost(before,after,x,y,dx,dy);if(cost<best){best=cost;bestX=dx;bestY=dy;}
                }
                if(best>13 || Math.Abs(bestX)>=12 || Math.Abs(bestY)>=12)continue;
                xs.Add(bestX);ys.Add(bestY);
            }
            var flow=new Flow();if(xs.Count<7)return flow;
            flow.X=Median(xs);flow.Y=Median(ys);int consensus=0;
            for(int i=0;i<xs.Count;i++)if(Math.Abs(xs[i]-flow.X)<=1 && Math.Abs(ys[i]-flow.Y)<=1)consensus++;
            flow.Confidence=consensus/(double)xs.Count;flow.Reliable=flow.Confidence>=.67;return flow;
        }
        private static double PatchCost(Frame before,Frame after,int x,int y,int dx,int dy) {
            double error=0;
            for(int py=-12;py<=12;py+=4)for(int px=-12;px<=12;px+=4)error+=Math.Abs(before.At(x+px,y+py)-after.At(x+px+dx,y+py+dy));
            return error/49;
        }
        private static double Median(List<double> values){var sorted=values.ToArray();Array.Sort(sorted);return sorted[sorted.Length/2];}
    }
}
