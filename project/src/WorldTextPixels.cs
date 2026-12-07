using System;
using System.Collections.Generic;
using System.Drawing;

namespace QijieFarm {
    // A Pixels instance represents one immutable captured frame. Both world-name
    // classifiers share its luminance and local-outline work on the worker thread.
    // Only the most recent frame is retained; nothing accumulates between captures.
    internal sealed class WorldTextPixels {
        [ThreadStatic] private static Pixels lastSource;
        [ThreadStatic] private static WorldTextPixels lastFrame;
        internal readonly float[] Gray;
        internal readonly bool[] ObjectText,MonsterText;
        internal readonly List<Point> ObjectStarts=new List<Point>(),MonsterStarts=new List<Point>();
        internal readonly List<Point> RealmPairStarts=new List<Point>();
        internal static WorldTextPixels For(Pixels source) {
            if(Object.ReferenceEquals(source,lastSource))return lastFrame;
            var result=new WorldTextPixels(source);lastSource=source;lastFrame=result;return result;
        }
        private WorldTextPixels(Pixels p) {
            int count=p.Width*p.Height;Gray=new float[count];ObjectText=new bool[count];MonsterText=new bool[count];
            var horizontal=new float[count];
            Rectangle bounds=WorldNameRegion.SamplingBounds(p.Width,p.Height);
            int left=bounds.Left,right=bounds.Right-1,top=bounds.Top,bottom=bounds.Bottom-1;
            for(int y=top;y<=bottom;y++)for(int x=left;x<=right;x++) {
                int i=y*p.Width+x,q=i*4,r=p.Data[q+2],g=p.Data[q+1],b=p.Data[q];
                Gray[i]=(float)(r*.299+g*.587+b*.114);
                int maximum=r>g?(r>b?r:b):(g>b?g:b),minimum=r<g?(r<b?r:b):(g<b?g:b),spread=maximum-minimum;
                ObjectText[i]=r>=90 && g>=90 && r>=b-14 && g>=b-9 && spread<65;
                MonsterText[i]=r>=85 && g>=75 && r>=b-14 && g>=b-12 && (spread<85 || r>g && g>b*1.12 && g>r*.56);
            }
            // A separable 3x3 minimum gives exactly the same outline contrast as
            // scanning nine neighbours for every bright pixel, using four comparisons.
            for(int y=top;y<=bottom;y++)for(int x=left+1;x<right;x++) {
                int i=y*p.Width+x;float a=Gray[i-1],b=Gray[i],c=Gray[i+1],minimum=a<b?a:b;horizontal[i]=minimum<c?minimum:c;
            }
            int objectLeft=(int)(p.Width*.12),objectRight=(int)(p.Width*.88),objectTop=(int)(p.Height*.17);
            for(int y=top+1;y<bottom;y++)for(int x=left+1;x<right;x++) {
                int i=y*p.Width+x;if(!ObjectText[i] && !MonsterText[i])continue;
                float a=horizontal[i-p.Width],b=horizontal[i],c=horizontal[i+p.Width],minimum=a<b?a:b;
                if(c<minimum)minimum=c;float contrast=Gray[i]-minimum;
                ObjectText[i] &= contrast>=17;MonsterText[i] &= contrast>=15;
                if(MonsterText[i] && WorldNameRegion.Allows(x,y,1,1,p.Width,p.Height))MonsterStarts.Add(new Point(x,y));
                if(MonsterText[i] && WorldNameRegion.AllowsRealmPair(x,y,1,1,p.Width,p.Height))RealmPairStarts.Add(new Point(x,y));
                if(ObjectText[i] && Gray[i]>=120 && x>=objectLeft && x<objectRight && y>=objectTop && y<p.Height*.81)ObjectStarts.Add(new Point(x,y));
            }
        }
    }
}
