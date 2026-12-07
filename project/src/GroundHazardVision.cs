using System;
using System.Collections.Generic;
using System.Drawing;

namespace QijieFarm {
    internal sealed class GroundHazardObservation {
        internal bool Visible;
        internal double Confidence,X,Y,RadiusX,RadiusY;
        internal Rectangle Box;
        internal string Evidence="no-yellow-ground-area";
    }

    // A geometric detector for a yellow ground telegraph, not a detector for all
    // yellow pixels. Work on 2x2 cells and fit either an outline or the curved
    // edge of a filled/partly filled ground area. No player-foot distance gate.
    internal sealed class GroundHazardVision {
        private const int Step=2;
        private static bool Yellow(byte[] data,int index,bool bright) {
            int b=data[index],g=data[index+1],r=data[index+2];
            // Translucent filling areas can be dimmer than their outline.
            // Keep a yellow hue requirement: red ground attacks must not pass.
            return r>=(bright?175:140) && g>=(bright?120:95) && g>=r*.57 && r>=g*.96 && b<=g*.76 && r-b>=(bright?55:45);
        }
        internal GroundHazardObservation Read(Pixels p) {
            var bright=Read(p,true);return bright.Visible?bright:Read(p,false);
        }
        private GroundHazardObservation Read(Pixels p,bool bright) {
            var best=new GroundHazardObservation();
            int w=(p.Width+1)/Step,h=(p.Height+1)/Step;
            int x0=(int)(w*.035),x1=(int)(w*.965),y0=(int)(h*.25),y1=(int)(h*.865);
            var mask=new bool[w*h];
            for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++) {
                // Tasks and the ranking panel occupy the upper side strips.
                // Lower side ground stays eligible even far from the player.
                if(x<w*.25 && y<h*.36 || x>w*.78 && y<h*.49)continue;
                bool on=false;
                for(int dy=0;dy<Step && !on;dy++)for(int dx=0;dx<Step;dx++) {
                    int px=x*Step+dx,py=y*Step+dy;
                    if(px<p.Width && py<p.Height && Yellow(p.Data,(py*p.Width+px)*4,bright)){on=true;break;}
                }
                mask[y*w+x]=on;
            }
            // Small gaps from grass and antialiasing may interrupt a thin rim.
            // Radius one connects up to one empty 2px cell, without growing the
            // points that are used for the actual ellipse fit.
            var seen=new bool[mask.Length];var queue=new Queue<int>();
            for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++) {
                int start=y*w+x;if(!mask[start] || seen[start])continue;
                var points=new List<PointF>();var boundary=new List<PointF>();queue.Enqueue(start);seen[start]=true;
                int minX=x,maxX=x,minY=y,maxY=y;
                while(queue.Count>0) {
                    int next=queue.Dequeue(),px=next%w,py=next/w;
                    var point=new PointF(px*Step+.5f,py*Step+.5f);points.Add(point);
                    if(px<=x0 || px>=x1-1 || py<=y0 || py>=y1-1 || !mask[next-1] || !mask[next+1] || !mask[next-w] || !mask[next+w])boundary.Add(point);
                    minX=Math.Min(minX,px);maxX=Math.Max(maxX,px);minY=Math.Min(minY,py);maxY=Math.Max(maxY,py);
                    for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++) {
                        int nx=px+dx,ny=py+dy;if(nx<x0 || nx>=x1 || ny<y0 || ny>=y1)continue;
                        int ni=ny*w+nx;if(mask[ni] && !seen[ni]){seen[ni]=true;queue.Enqueue(ni);}
                    }
                }
                int width=(maxX-minX+1)*Step,height=(maxY-minY+1)*Step;
                // A filling half-sector has only half the eventual ellipse's
                // width; enforce perspective on the fitted circle, not this
                // incomplete component's bounding box.
                if(points.Count<28 || width<48 || height<16 || width>height*8 || points.Count>width*height*.238)continue;
                var candidate=points.Count<=7500 && points.Count<width*height*.12?Fit(points,p.Width,p.Height):new GroundHazardObservation();
                if(!candidate.Visible)candidate=Filled(points,boundary,p.Width,p.Height,minX*Step+.5,minY*Step+.5,width-Step,height-Step);
                // Dim small ellipses occur on lantern bowls and gold props.
                // A translucent filling area needs a larger coherent shape.
                if(candidate.Visible && (bright || candidate.RadiusX*p.Width>=32 && candidate.RadiusY*p.Height>=12) && candidate.Confidence>best.Confidence)best=candidate;
            }
            return best;
        }

        private static GroundHazardObservation Fit(List<PointF> points,int width,int height) {
            var result=new GroundHazardObservation();double ox=0,oy=0;
            foreach(var point in points){ox+=point.X;oy+=point.Y;}ox/=points.Count;oy/=points.Count;
            // x^2 + a*y^2 + b*x + c*y + d = 0; center and radius are
            // recovered from the least-squares conic. Centering avoids poor
            // conditioning at full frame coordinates.
            var normal=new double[4,5];
            foreach(var point in points) {
                double x=(point.X-ox)/100,y=(point.Y-oy)/100;
                double[] row={y*y,x,y,1};
                for(int i=0;i<4;i++){for(int j=0;j<4;j++)normal[i,j]+=row[i]*row[j];normal[i,4]-=row[i]*x*x;}
            }
            double[] answer=Solve(normal);if(answer==null || answer[0]<=0)return result;
            double a=answer[0],cx=-answer[1]/2,cy=-answer[2]/(2*a),s=cx*cx+a*cy*cy-answer[3];
            if(s<=0)return result;
            double rx=Math.Sqrt(s)*100,ry=Math.Sqrt(s/a)*100;
            cx=cx*100+ox;cy=cy*100+oy;
            if(!Geometry(cx,cy,rx,ry,width,height))return result;
            var bins=new int[32];int inliers=0;double error=0;
            foreach(var point in points) {
                double x=(point.X-cx)/rx,y=(point.Y-cy)/ry;
                double delta=Math.Abs(Math.Sqrt(x*x+y*y)-1);
                if(delta<.15){inliers++;error+=delta;double angle=Math.Atan2(y,x);if(angle<0)angle+=Math.PI*2;bins[Math.Min(31,(int)(angle*32/(Math.PI*2)))]++;}
            }
            int covered=0,quadrants=0;
            for(int q=0;q<4;q++){int n=0;for(int b=q*8;b<q*8+8;b++)if(bins[b]>=1){covered++;n++;}if(n>=3)quadrants++;}
            double ratio=inliers/(double)points.Count;
            if(ratio<.82 || covered<21 || quadrants<3 || error/Math.Max(1,inliers)>.075)return result;
            result.Visible=true;result.Confidence=Math.Min(.99,.50+ratio*.25+covered/32.0*.22);
            result.X=cx/width;result.Y=cy/height;result.RadiusX=rx/width;result.RadiusY=ry/height;
            result.Box=Rectangle.FromLTRB((int)(cx-rx),(int)(cy-ry),(int)(cx+rx),(int)(cy+ry));
            result.Evidence=String.Format("yellow-ground-ellipse sectors={0}/32 fit={1:0.00} center={2:0.000},{3:0.000} radius={4:0.000},{5:0.000}",covered,ratio,result.X,result.Y,result.RadiusX,result.RadiusY);
            return result;
        }
        private static bool Geometry(double cx,double cy,double rx,double ry,int width,int height) {
            return !Double.IsNaN(rx) && !Double.IsNaN(ry) && rx>=24 && ry>=8 && rx<=width*.46 && ry<=height*.31 &&
                rx>=ry*1.23 && rx<=ry*7.5 && cx>=width*.035 && cx<=width*.965 && cy>=height*.28 && cy<=height*.84 &&
                !(cx<width*.25 && cy<height*.36) && !(cx>width*.78 && cy<height*.49);
        }
        private static List<PointF> Subsample(List<PointF> points,int limit) {
            if(points.Count<=limit)return points;var sample=new List<PointF>();
            for(int i=0;i<limit;i++)sample.Add(points[(int)((long)i*points.Count/limit)]);return sample;
        }
        private static GroundHazardObservation Filled(List<PointF> points,List<PointF> boundary,int width,int height,double left,double top,double spanX,double spanY) {
            if(boundary.Count<30 || points.Count<55)return new GroundHazardObservation();
            var sample=Subsample(points,600);var edge=Subsample(boundary,400);
            var best=Area(sample,edge,width,height,left+spanX*.5,top+spanY*.5,spanX*.5,spanY*.5,points.Count);
            if(best.Visible)return best;
            // A filling sector can lack the rest of its outer circle. Fit a
            // bounded number of four-point conics to curved boundary samples;
            // radial straight edges and gold particles must fail the coverage,
            // interior density and outside-area checks below.
            uint random=unchecked((uint)(points.Count*31+boundary.Count*7+19));
            for(int attempt=0;attempt<144;attempt++) {
                var chosen=new List<PointF>();
                for(int i=0;i<4;i++){random=random*1664525u+1013904223u;chosen.Add(edge[(int)(random%(uint)edge.Count)]);}
                double cx,cy,rx,ry;if(!Ellipse(chosen,out cx,out cy,out rx,out ry) || !Geometry(cx,cy,rx,ry,width,height))continue;
                // Do not explain a few sparks using an arbitrarily huge ellipse.
                if(rx>spanX*1.35 || ry>spanY*1.35 || cx<left-4 || cx>left+spanX+4 || cy<top-4 || cy>top+spanY+4)continue;
                var value=Area(sample,edge,width,height,cx,cy,rx,ry,points.Count);
                if(value.Visible && (!best.Visible || value.Confidence>best.Confidence))best=value;
            }
            return best;
        }
        private static bool Ellipse(List<PointF> points,out double cx,out double cy,out double rx,out double ry) {
            cx=cy=rx=ry=0;double ox=0,oy=0;
            foreach(var p in points){ox+=p.X;oy+=p.Y;}ox/=points.Count;oy/=points.Count;
            var normal=new double[4,5];
            foreach(var point in points) {
                double x=(point.X-ox)/100,y=(point.Y-oy)/100;double[] row={y*y,x,y,1};
                for(int i=0;i<4;i++){for(int j=0;j<4;j++)normal[i,j]+=row[i]*row[j];normal[i,4]-=row[i]*x*x;}
            }
            double[] answer=Solve(normal);if(answer==null || answer[0]<=0)return false;
            double a=answer[0];cx=-answer[1]/2;cy=-answer[2]/(2*a);double s=cx*cx+a*cy*cy-answer[3];if(s<=0)return false;
            rx=Math.Sqrt(s)*100;ry=Math.Sqrt(s/a)*100;cx=cx*100+ox;cy=cy*100+oy;return true;
        }
        private static GroundHazardObservation Area(List<PointF> points,List<PointF> boundary,int width,int height,double cx,double cy,double rx,double ry,int totalCount) {
            // Centered area announcements use a flat golden glow above the
            // world-ground band. Thin distant outline telegraphs still use Fit.
            var result=new GroundHazardObservation();if(!Geometry(cx,cy,rx,ry,width,height) || cy<height*.32)return result;
            int inside=0,outside=0;double tolerance=Math.Min(.21,Math.Max(.09,2.4/ry));
            foreach(var p in points){double x=(p.X-cx)/rx,y=(p.Y-cy)/ry,r=x*x+y*y;if(r<.64)inside++;if(r>1.21)outside++;}
            double interiorDensity=inside/(double)points.Count*totalCount*4/(Math.PI*rx*ry*.64);
            if(interiorDensity<.10 || outside>points.Count*.12)return result;
            var sectors=new bool[32];var radial=new int[32];int matched=0,radialTotal=0;
            foreach(var p in boundary) {
                double x=(p.X-cx)/rx,y=(p.Y-cy)/ry,r=Math.Sqrt(x*x+y*y);
                double angle=Math.Atan2(y,x);if(angle<0)angle+=Math.PI*2;int sector=Math.Min(31,(int)(angle*32/(Math.PI*2)));
                if(Math.Abs(r-1)<=tolerance){matched++;sectors[sector]=true;}
                else if(r>.22 && r<1.1){radial[sector]++;radialTotal++;}
            }
            int covered=0,quadrants=0;
            for(int q=0;q<4;q++){int count=0;for(int i=q*8;i<q*8+8;i++)if(sectors[i]){covered++;count++;}if(count>=3)quadrants++;}
            double boundaryRatio=matched/(double)boundary.Count;
            bool clean=outside<=points.Count*.045;
            bool fillingSector=clean && covered>=5 && covered<=20 && boundaryRatio>=.22 && interiorDensity>=.10 && interiorDensity<=.68 && RadialEdges(radial,radialTotal,boundary.Count);
            // Grass blades, characters and overlapping effects turn a filled
            // ground area into many interior boundaries. Those holes should
            // not have to sit on its outer ellipse. Require a large coherent
            // filled area plus a curved edge spanning three quadrants, while
            // keeping the stricter path for small props and clean shapes.
            bool texturedFill=rx>=48 && ry>=20 && interiorDensity>=.16 && (interiorDensity<=.75 || covered>=26) && outside<=points.Count*.10 && covered>=18 && quadrants>=3 && boundaryRatio>=.35;
            if(!fillingSector && !texturedFill && (!clean || covered<24 || boundaryRatio<.68))return result;
            // A full filled rectangle can contain an ellipse, but its boundary
            // contains long straight runs instead of a continuous curved rim.
            result.Visible=true;result.Confidence=Math.Min(.98,.44+boundaryRatio*.30+covered/32.0*.20);
            result.X=cx/width;result.Y=cy/height;result.RadiusX=rx/width;result.RadiusY=ry/height;
            result.Box=Rectangle.FromLTRB((int)(cx-rx),(int)(cy-ry),(int)(cx+rx),(int)(cy+ry));
            result.Evidence=String.Format("yellow-ground-{5} sectors={0}/32 edge={1:0.00} fill={2:0.00} center={3:0.000},{4:0.000}",covered,boundaryRatio,interiorDensity,result.X,result.Y,fillingSector?"filling-sector":texturedFill?"textured-fill":"area");
            return result;
        }
        private static bool RadialEdges(int[] counts,int total,int edgeCount) {
            if(total<edgeCount*.10)return false;
            // A partly filled skill has one curved outer arc and two straight
            // edges pointing at the same ellipse center. Gold particles and
            // rectangle/model edges do not share those two radial directions.
            for(int first=0;first<32;first++)for(int second=first+4;second<32;second++) {
                if(32-second+first<4)continue;
                int a=0,b=0;
                for(int offset=-1;offset<=1;offset++){a+=counts[(first+offset+32)%32];b+=counts[(second+offset+32)%32];}
                if(a>=total*.17 && b>=total*.17 && a+b>=total*.90)return true;
            }
            return false;
        }
        private static double[] Solve(double[,] matrix) {
            for(int column=0;column<4;column++) {
                int pivot=column;for(int row=column+1;row<4;row++)if(Math.Abs(matrix[row,column])>Math.Abs(matrix[pivot,column]))pivot=row;
                if(Math.Abs(matrix[pivot,column])<.0000001)return null;
                if(pivot!=column)for(int k=column;k<=4;k++){double old=matrix[column,k];matrix[column,k]=matrix[pivot,k];matrix[pivot,k]=old;}
                double divisor=matrix[column,column];for(int k=column;k<=4;k++)matrix[column,k]/=divisor;
                for(int row=0;row<4;row++)if(row!=column){double factor=matrix[row,column];for(int k=column;k<=4;k++)matrix[row,k]-=factor*matrix[column,k];}
            }
            return new[]{matrix[0,4],matrix[1,4],matrix[2,4],matrix[3,4]};
        }
    }
}
