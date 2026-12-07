using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal sealed class MapObservation {
        internal bool Visible,DestinationFound,DestinationSelected,TeleportReady,SelectedPointVerified;
        internal double DestinationX=-1,DestinationY=-1,TeleportX=-1,TeleportY=-1;
        internal double Confidence,DestinationConfidence,PanelConfidence,ButtonConfidence;
        internal string DestinationId="",DestinationName="",SelectedDestinationId="",SelectedDestinationName="";
        internal string Evidence="none";
    }
    internal sealed class MapVision {
        private readonly ScreenTemplate header,region,teleportText;
        private readonly List<Site> sites=new List<Site>();
        private sealed class Variant {internal ScreenTemplate Label,Terrain,Swirl,SelectedSwirl;internal double Scale;internal int LabelDx,LabelDy,TerrainDx,TerrainDy;}
        private sealed class Site {internal string Id,Name;internal readonly List<Variant> Variants=new List<Variant>();internal readonly List<ScreenTemplate> Titles=new List<ScreenTemplate>();}
        private sealed class Match {internal Site Site;internal double X,Y,Confidence,Scale;}
        internal MapVision():this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"models")){}
        internal MapVision(string directory) {
            header=ScreenTemplate.Load(directory,"map-common-header-0515.png");region=ScreenTemplate.Load(directory,"map-wuwang-region-0515.png");teleportText=ScreenTemplate.Load(directory,"map-reset-teleport-text.png");
            AddSite(directory,"duanhong","断虹墟",633-588,327-352,535-588,302-352);
            AddSite(directory,"guiyun","归云川",535-585,492-481,495-585,434-481);
        }
        private void AddSite(string directory,string id,string name,int labelDx,int labelDy,int terrainDx,int terrainDy) {
            string label=Path.Combine(directory,"map-"+id+"-label-0515.png"),terrain=Path.Combine(directory,"map-"+id+"-terrain-0515.png"),swirl=Path.Combine(directory,"map-wuwang-swirl-0515.png");
            if(!File.Exists(label)||!File.Exists(terrain)||!File.Exists(swirl))return;
            var site=new Site{Id=id,Name=name};
            string selectedSwirl=Path.Combine(directory,"map-wuwang-swirl-selected-0517.png");
            using(var labelImage=new Bitmap(label))using(var terrainImage=new Bitmap(terrain))using(var swirlImage=new Bitmap(swirl))using(var selectedImage=File.Exists(selectedSwirl)?new Bitmap(selectedSwirl):null) {
                for(int percent=80;percent<=125;percent+=5) {
                    double scale=percent/100.0;
                    site.Variants.Add(new Variant{Scale=scale,Label=Resize(labelImage,scale),Terrain=Resize(terrainImage,scale),Swirl=Resize(swirlImage,scale),SelectedSwirl=selectedImage==null?null:Resize(selectedImage,scale),LabelDx=(int)Math.Round(labelDx*scale),LabelDy=(int)Math.Round(labelDy*scale),TerrainDx=(int)Math.Round(terrainDx*scale),TerrainDy=(int)Math.Round(terrainDy*scale)});
                }
                // Panel text is larger. Keep sampled-map variants as an additional path;
                // bundled rendered title glyphs cover the panel's distinct calligraphy.
                for(int percent=170;percent<=250;percent+=5)site.Titles.Add(Resize(labelImage,percent/100.0));
            }
            foreach(string titlePath in Directory.GetFiles(directory,"map-"+id+"-panel-0515-*.png"))using(var title=new Bitmap(titlePath))site.Titles.Add(new ScreenTemplate(title));
            foreach(string titlePath in Directory.GetFiles(directory,"map-"+id+"-panel-0517-*.png"))using(var title=new Bitmap(titlePath))site.Titles.Add(new ScreenTemplate(title));
            sites.Add(site);
        }
        private static ScreenTemplate Resize(Bitmap source,double scale) {
            using(var image=new Bitmap(Math.Max(1,(int)Math.Round(source.Width*scale)),Math.Max(1,(int)Math.Round(source.Height*scale)))) {
                using(var g=Graphics.FromImage(image))g.DrawImage(source,0,0,image.Width,image.Height);return new ScreenTemplate(image);
            }
        }
        private static bool Gold(Color c) {return c.R>=177 && c.G>=136 && c.B<c.G*.88 && c.G<c.R*.97;}
        private static List<Rectangle> GoldGroups(Pixels p) {
            var groups=new List<Rectangle>();var seen=new bool[p.Width*p.Height];var queue=new Queue<Point>();
            for(int y=48;y<p.Height-17;y++)for(int x=45;x<p.Width-25;x++) {
                int index=y*p.Width+x;if(seen[index] || !Gold(p.At(x,y)))continue;
                int left=x,right=x,top=y,bottom=y,count=0;queue.Enqueue(new Point(x,y));seen[index]=true;
                while(queue.Count>0) {
                    Point q=queue.Dequeue();count++;left=Math.Min(left,q.X);right=Math.Max(right,q.X);top=Math.Min(top,q.Y);bottom=Math.Max(bottom,q.Y);
                    for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++) {
                        int xx=q.X+dx,yy=q.Y+dy;if(xx<45 || xx>=p.Width-25 || yy<48 || yy>=p.Height-17)continue;
                        int next=yy*p.Width+xx;if(!seen[next] && Gold(p.At(xx,yy))){seen[next]=true;queue.Enqueue(new Point(xx,yy));}
                    }
                }
                int w=right-left+1,h=bottom-top+1;if(count>=14 && w>=8 && h>=8 && w<=34 && h<=34 && w/(double)h>.55 && w/(double)h<1.7)groups.Add(new Rectangle(left,top,w,h));
            }
            return groups;
        }
        private Match FindSite(Pixels p,Site site,List<Rectangle> groups) {
            Match best=null;
            foreach(Rectangle group in groups)foreach(Variant variant in site.Variants) {
                Point iconAt;double icon=variant.Swirl.FindLocal(p,group.X+group.Width/2-variant.Swirl.Width/2,group.Y+group.Height/2-variant.Swirl.Height/2,3,3,out iconAt);
                // Selection changes the vortex strokes/glow enough to miss the
                // unselected template. Its alternate appearance only qualifies
                // with the independent four selection corners at that icon.
                if(icon<.76 && variant.SelectedSwirl!=null) {
                    Point selectedAt;double selected=variant.SelectedSwirl.FindLocal(p,group.X+group.Width/2-variant.SelectedSwirl.Width/2,group.Y+group.Height/2-variant.SelectedSwirl.Height/2,3,3,out selectedAt);
                    if(selected>icon && HasSelectionCorners(p,selectedAt.X+variant.SelectedSwirl.Width*.5,selectedAt.Y+variant.SelectedSwirl.Height*.5)){icon=selected;iconAt=selectedAt;}
                }
                if(icon<.76)continue;
                Point labelAt;double text=variant.Label.FindLocal(p,iconAt.X+variant.LabelDx,iconAt.Y+variant.LabelDy,2,2,out labelAt);if(text<.78)continue;
                // Same gold hue is insufficient: require this site's name and landscape at
                // their particular relative offsets. Arrow and neighboring vortex fail.
                int terrainX=labelAt.X+variant.TerrainDx-variant.LabelDx,terrainY=labelAt.Y+variant.TerrainDy-variant.LabelDy;
                double context=variant.Terrain.Score(p,terrainX,terrainY,2);if(context<.75)continue;
                double confidence=Math.Min(icon,Math.Min(text,context));if(best==null || confidence>best.Confidence)best=new Match{Site=site,X=iconAt.X+variant.Swirl.Width*.5,Y=iconAt.Y+variant.Swirl.Height*.5,Scale=variant.Scale,Confidence=confidence};
            }
            return best;
        }
        internal static bool HasSelectionCorners(Pixels p,double x,double y) {
            int cx=(int)Math.Round(x),cy=(int)Math.Round(y);
            for(int radius=13;radius<=22;radius++) {
                int corners=0;foreach(int sx in new[]{-1,1})foreach(int sy in new[]{-1,1}) {
                    int xx=cx+sx*radius,yy=cy+sy*radius,horizontal=0,vertical=0;
                    for(int along=0;along<6;along++) {
                        bool h=false,v=false;for(int thickness=-1;thickness<=1;thickness++) {
                            Color hc=p.At(xx-sx*along,yy+thickness),vc=p.At(xx+thickness,yy-sy*along);
                            h|=hc.R>198 && hc.G>181 && hc.B>102 && hc.B<hc.R*.96;v|=vc.R>198 && vc.G>181 && vc.B>102 && vc.B<vc.R*.96;
                        }
                        if(h)horizontal++;if(v)vertical++;
                    }
                    if(horizontal>=5 && vertical>=5)corners++;
                }
                if(corners==4)return true;
            }
            return false;
        }
        internal static double MatchPanelTitle(Pixels p,IEnumerable<ScreenTemplate> titles) {
            double best=0;int dark=0,total=0;for(int y=35;y<110;y+=5)for(int x=705;x<930;x+=7){Color c=p.At(x,y);total++;if(c.R+c.G+c.B<175)dark++;}
            if(dark<total*.65)return 0;
            foreach(var title in titles)for(int y=40;y<64;y+=2)for(int x=704;x<735;x+=2) {
                if(title.Score(p,x,y,3)<.49)continue;Point at;double score=title.FindLocal(p,x,y,1,1,out at);if(score>best)best=score;
            }
            return best;
        }
        internal MapObservation Read(Pixels p) {
            var result=new MapObservation();if(header==null || region==null || sites.Count!=2 || teleportText==null){result.Evidence="missing-map-model";return result;}
            Point at;result.Confidence=header.FindLocal(p,21,8,4,4,out at);result.Visible=result.Confidence>=.82;if(!result.Visible)return result;
            result.Evidence="map-visible-outside-wuwang-whitelist";if(region.FindLocal(p,132,12,4,4,out at)<.83)return result;
            var groups=GoldGroups(p);var matches=new List<Match>();foreach(Site site in sites){Match match=FindSite(p,site,groups);if(match!=null)matches.Add(match);}
            if(matches.Count==0){result.Evidence="wuwang-map-no-verified-allowed-vortex";return result;}
            Match preferred=matches[0];result.DestinationFound=true;result.DestinationId=preferred.Site.Id;result.DestinationName=preferred.Site.Name;
            result.DestinationX=preferred.X/p.Width;result.DestinationY=preferred.Y/p.Height;result.DestinationConfidence=preferred.Confidence;result.Evidence="wuwang-"+preferred.Site.Id+"-name-terrain-and-specific-gold-vortex";
            foreach(Match match in matches) {
                if(!HasSelectionCorners(p,match.X,match.Y))continue;double title=MatchPanelTitle(p,match.Site.Titles);result.PanelConfidence=Math.Max(result.PanelConfidence,title);if(title<.68)continue;
                result.SelectedPointVerified=true;result.DestinationSelected=true;result.SelectedDestinationId=match.Site.Id;result.SelectedDestinationName=match.Site.Name;
                Point buttonAt;result.ButtonConfidence=teleportText.FindLocal(p,808,(int)Math.Round(p.Height*477/540.0),8,6,out buttonAt);
                int gold=0,total=0;for(int y=buttonAt.Y-1;y<buttonAt.Y+teleportText.Height+1;y+=2)for(int x=buttonAt.X-50;x<buttonAt.X+teleportText.Width+50;x+=3){total++;if(Gold(p.At(x,y)))gold++;}
                result.TeleportReady=result.ButtonConfidence>=.83 && total>0 && gold>total*.62;result.Evidence="wuwang-"+match.Site.Id+"-selected-corners-and-same-name-panel"+(result.TeleportReady?"-teleport-ready":"-button-not-ready");
                if(result.TeleportReady){result.TeleportX=(buttonAt.X+teleportText.Width*.5)/p.Width;result.TeleportY=(buttonAt.Y+teleportText.Height*.5)/p.Height;}break;
            }
            return result;
        }
    }
}
