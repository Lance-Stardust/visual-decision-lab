using System;
using System.Collections.Generic;

namespace QijieFarm {
    // Short visual tracks, not world coordinates. Compensate shared camera motion
    // so a recently visited static prop keeps its identity through small turns.
    internal sealed class WorldObjectTracker {
        private sealed class Track {internal string Kind;internal double X,Y,Seen;internal int Id,Frames;}
        private readonly List<Track> tracks=new List<Track>();
        private int nextId;
        private double lastTime=-1;
        private bool paused;
        internal void Clear(){tracks.Clear();lastTime=-1;paused=false;}
        // Opening a map does not move the world. Keep short-lived identities but
        // never refresh their last sighting or carry map motion into the scene.
        internal void Pause(double now){lastTime=now;paused=true;}
        internal void Update(List<NamedWorldObject> objects,double now,double dx,double dy,double flowConfidence) {
            bool resumed=paused;paused=false;
            if(lastTime>=0 && (now<lastTime || !resumed && now-lastTime>2))tracks.Clear();
            if(!resumed && flowConfidence>=.45 && lastTime>=0 && now-lastTime<=1)foreach(var track in tracks){track.X+=dx;track.Y+=dy;}
            tracks.RemoveAll(t=>now-t.Seen>8);
            var assigned=new HashSet<int>();
            foreach(var item in objects) {
                Track best=null;double score=.23;
                foreach(var track in tracks) {
                    if(track.Kind!=item.Kind || assigned.Contains(track.Id))continue;
                    double distance=Math.Abs(track.X-item.X)+Math.Abs(track.Y-item.Y)*1.5;
                    if(distance<score){score=distance;best=track;}
                }
                if(best==null){best=new Track{Id=++nextId,Kind=item.Kind};tracks.Add(best);}
                best.Frames=now-best.Seen<=.8?best.Frames+1:1;best.X=item.X;best.Y=item.Y;best.Seen=now;
                item.TrackId=best.Id;item.StableFrames=best.Frames;assigned.Add(best.Id);
            }
            lastTime=now;
        }
    }
}
