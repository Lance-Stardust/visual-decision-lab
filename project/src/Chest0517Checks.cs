using System;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal static class Chest0517Checks {
        private static Bitmap Client(Bitmap image) {
            var result=new Bitmap(1920,1080);
            using(var g=Graphics.FromImage(result)) {
                g.Clear(Color.FromArgb(70,100,140));
                if(image.Width==1922)g.DrawImage(image,new Rectangle(0,0,1920,1080),new Rectangle(1,31,1920,1080),GraphicsUnit.Pixel);
                else g.DrawImageUnscaled(image,650,300);
            }
            return result;
        }
        internal static void Run(Action<bool,string> assert,string samples,string models) {
            string pair=Path.Combine(samples,"chest-pair-side-0517.png");if(!File.Exists(pair))return;
            var detector=new ChestVision(models);var names=new NamedObjectVision(models);
            using(var source=new Bitmap(pair))using(var client=Client(source)) {
                var pixels=new Pixels(client);var found=detector.Read(pixels);
                assert(found.Count==2 && found.Exists(item=>item.X>.37 && item.X<.47) && found.Exists(item=>item.X>.62 && item.X<.75),"0.5.17真实双箱图完整搜索识别屋顶箱和侧面方箱，仅两处而非左侧金罩");
                assert(names.Read(pixels).Exists(item=>item.Kind=="Chest" && item.X>.37 && item.X<.47),"0.5.17双箱图屋顶神秘宝箱名字即使连到金色粒子仍完整识别");
                foreach(int width in new[]{1280,1600,2560})using(var resized=new Bitmap(width,(int)Math.Round(width*1080.0/1920))) {
                    using(var g=Graphics.FromImage(resized))g.DrawImage(client,0,0,resized.Width,resized.Height);
                    assert(detector.Read(new Pixels(resized)).Count==2,"0.5.17新屋顶与侧面方箱跨窗口重采样仍两处："+width);
                }
                var tracker=new WorldObjectTracker();var bounded=new ChestVision(models);bool stable=false;int first=-1;double maximum=0;
                for(int frame=0;frame<18;frame++) {
                    var objects=bounded.Read(pixels,true);tracker.Update(objects,frame*.2,0,0,0);maximum=Math.Max(maximum,bounded.SearchMilliseconds);
                    if(objects.Count>0 && first<0)first=frame;
                    if(objects.Count==2 && objects.TrueForAll(item=>item.StableFrames>=2)){stable=true;break;}
                }
                assert(stable && first>=0,"0.5.17双箱分帧搜索最终对两个箱体都获得连续帧，不仅完整无预算搜索能发现");
                assert(maximum<120,"0.5.17新增角度仍约束单帧搜索预算，最大="+maximum.ToString("F1")+"ms");
                using(var cleared=(Bitmap)client.Clone()) {
                    using(var g=Graphics.FromImage(cleared)){g.FillRectangle(Brushes.Black,704,370,215,180);g.FillRectangle(Brushes.Black,1170,540,245,180);}
                    assert(bounded.Read(new Pixels(cleared),true).Count==0,"0.5.17箱体撤去后不复用旧坐标，剩余金罩仍不可开");
                }
            }
            string roof=Path.Combine(samples,"chest-roof-angle-crop-0517.png");
            using(var source=new Bitmap(roof))using(var client=Client(source)) {
                var found=detector.Read(new Pixels(client));
                assert(found.Count==1 && found[0].X>.4 && found[0].X<.49,"0.5.17用户近处背面屋顶箱角度恢复完整外观识别");
                assert(names.Read(new Pixels(client)).Exists(item=>item.Kind=="Chest"),"0.5.17背面屋顶箱名字与所有权小字及金光相邻仍识别完整词");
                foreach(Rectangle removed in new[]{new Rectangle(810,374,82,25),new Rectangle(810,374,41,25),new Rectangle(851,374,41,25)})using(var erased=(Bitmap)client.Clone()) {
                    using(var g=Graphics.FromImage(erased))g.FillRectangle(Brushes.Black,removed);
                    assert(!names.Read(new Pixels(erased)).Exists(item=>item.Kind=="Chest"),"0.5.17宝箱完整/半名字擦除不能仅凭金粒子或剩余字接受："+removed);
                }
            }
            foreach(string model in new[]{"chest-roof-back-body-0517.png","chest-roof-side-body-0517.png","chest-flat-side-body-0517.png"})using(var source=new Bitmap(Path.Combine(models,model))) {
                foreach(double scale in new[]{.70,.85,1.15,1.30,1.50})using(var canvas=new Bitmap(1920,1080)) {
                    using(var g=Graphics.FromImage(canvas)){g.Clear(Color.FromArgb(70,100,140));g.DrawImage(source,770,360,(int)Math.Round(source.Width*scale),(int)Math.Round(source.Height*scale));}
                    assert(detector.Read(new Pixels(canvas)).Count==1,"0.5.17真实新视角箱体在独立重采样距离下唯一检出："+model+" "+scale);
                }
            }
            string puzzle=Path.Combine(samples,"chest-puzzle-shield-negative-0517.png");
            using(var source=new Bitmap(puzzle))using(var client=Client(source)) {
                assert(GoldPuzzleVision.Read(new Pixels(client)).Count>0,"0.5.17近处解谜亭具有独立金柱屋顶结构证据");
                assert(detector.Read(new Pixels(client)).Count==0,"0.5.17解谜金罩中的金箱不可作为可开宝箱，即使箱体外观相似");
            }
        }
    }
}
