using System;
using System.Drawing;

namespace QijieFarm {
    // Floating names can be at either edge of the world view. Keep the exclusion
    // rectangles tight to visible HUD panels instead of blanking a whole quadrant.
    // This policy is for monster names; stationary-object policy remains independent.
    internal static class WorldNameRegion {
        internal const double Left=.02,Right=.995,Top=.15,Bottom=.81;
        private static readonly RectangleF[] hud={
            new RectangleF(0,0,.125f,.198f),          // minimap and nearby minimap controls
            new RectangleF(0,.195f,.282f,.048f),     // long first quest lines
            new RectangleF(0,.243f,.20f,.05f),      // shorter quest progress lines
            new RectangleF(0,.293f,.13f,.035f),     // compact lower quest rows
            new RectangleF(.81f,.11f,.16f,.262f),   // nearby-player title and rank rows
            new RectangleF(.81f,.375f,.17f,.074f),  // right quest text under the rank list
            new RectangleF(0,.615f,.18f,.175f),      // party/name plates and left action icons
            new RectangleF(.912f,.62f,.088f,.19f)   // right control/key-help text
        };
        internal static Rectangle SamplingBounds(int width,int height) {
            int left=Math.Max(1,(int)Math.Floor(width*Left)-2),right=Math.Min(width-2,(int)Math.Ceiling(width*Right)+2);
            int top=Math.Max(1,(int)Math.Floor(height*Top)-2),bottom=Math.Min(height-2,(int)Math.Ceiling(height*Bottom)+2);
            return Rectangle.FromLTRB(left,top,right+1,bottom+1);
        }
        internal static bool Allows(int x,int y,int width,int height,int screenWidth,int screenHeight) {
            if(width<=0 || height<=0 || screenWidth<=0 || screenHeight<=0)return false;
            if(x<screenWidth*Left || y<screenHeight*Top || x+width>screenWidth*Right || y+height>screenHeight*Bottom)return false;
            double left=x/(double)screenWidth,top=y/(double)screenHeight,right=(x+width)/(double)screenWidth,bottom=(y+height)/(double)screenHeight;
            foreach(var panel in hud)if(left<panel.Right && right>panel.Left && top<panel.Bottom && bottom>panel.Top)return false;
            return true;
        }
        // Small world names may overlap the lower quest text. This exception is
        // only used after recognizing a separate complete realm row and two name
        // glyphs. It never exposes the minimap, rank list or key-help panel.
        internal static bool AllowsRealmPair(int x,int y,int width,int height,int screenWidth,int screenHeight) {
            if(Allows(x,y,width,height,screenWidth,screenHeight))return true;
            return width>0 && height>0 && x>=screenWidth*.145 && x+width<=screenWidth*.30 && y>=screenHeight*.247 && y+height<=screenHeight*.335;
        }
    }
}
