using System;
using System.Drawing;
using System.IO;

namespace QijieFarm {
    internal static class CaptureEvidenceChecks {
        internal static void Run(Action<bool,string> assert) {
            string root=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory);
            string directory=Path.GetFullPath(Path.Combine(root,"capture-evidence-check-"+Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(directory);
            try {
                string metadata=Path.Combine(directory,"source.json");
                using(var frame=new Bitmap(1280,720)) {
                    for(int number=1;number<=14;number++) {
                        using(var g=Graphics.FromImage(frame))g.Clear(Color.FromArgb(number,20,30));
                        File.WriteAllText(metadata,"{\"SessionId\":\"test\",\"Frames\":"+number+"}");
                        FrameEvidenceArchive.Save(directory,frame,metadata,number);
                    }
                }
                string archive=Path.Combine(directory,"capture-observations");
                assert(Directory.GetFiles(archive,"*.png").Length==12 && Directory.GetFiles(archive,"*.json").Length==12,
                    "捕捉疑似原始画面按会话保留最近十二组，不无限增长");
                assert(!File.Exists(Path.Combine(archive,"frame-00000001.png")) && File.Exists(Path.Combine(archive,"frame-00000003.png")),
                    "捕捉历史仅淘汰最老的成对记录，新图不会立即覆盖上一张证据");
                bool paired=true;
                foreach(string path in Directory.GetFiles(archive,"*.png"))using(var image=new Bitmap(path)) {
                    int number=Int32.Parse(Path.GetFileNameWithoutExtension(path).Substring(6));
                    paired &= image.Width==1280 && image.Height==720 && image.GetPixel(0,0).R==number &&
                        File.ReadAllText(Path.ChangeExtension(path,".json")).Contains("\"Frames\":"+number+"}");
                }
                assert(paired,"捕捉历史保留原始分辨率，PNG与JSON对应同一个Frames");
                using(var frame=new Bitmap(960,540)) {
                    FrameEvidenceArchive.Save(directory,frame,metadata,14,"q-observations");
                    FrameEvidenceArchive.Save(directory,frame,metadata,14,"q-after-observations");
                }
                assert(File.Exists(Path.Combine(directory,"q-observations","frame-00000014.png")) &&
                    File.Exists(Path.Combine(directory,"q-after-observations","frame-00000014.json")) &&
                    Directory.GetFiles(archive,"*.png").Length==12,"Q按键前后原图独立保留，不覆盖捕捉提示历史");
            } finally {
                // The target was freshly created for this test and remains a
                // verified child of this test executable's own workspace.
                if(directory.StartsWith(root,StringComparison.OrdinalIgnoreCase) && Path.GetFileName(directory).StartsWith("capture-evidence-check-"))Directory.Delete(directory,true);
            }
        }
    }
}
