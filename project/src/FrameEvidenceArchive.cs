using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace QijieFarm {
    // Bounded session-local history, ordered by Frames in each matching JSON.
    // No accepted detection is ever read back into the controller from here.
    internal static class FrameEvidenceArchive {
        internal static void Save(string sessionDirectory,Bitmap frame,string metadataPath,int frameNumber,string category="capture-observations") {
            if(category!="capture-observations" && category!="q-observations" && category!="q-after-observations")throw new ArgumentException("Unknown diagnostic category.","category");
            string directory=Path.Combine(sessionDirectory,category);Directory.CreateDirectory(directory);
            string stem=Path.Combine(directory,"frame-"+frameNumber.ToString("D8"));
            frame.Save(stem+".png.tmp",ImageFormat.Png);
            if(File.Exists(stem+".png"))File.Replace(stem+".png.tmp",stem+".png",null);else File.Move(stem+".png.tmp",stem+".png");
            File.Copy(metadataPath,stem+".json",true);
            var files=Directory.GetFiles(directory,"frame-????????.json");Array.Sort(files,StringComparer.Ordinal);
            for(int i=0;i<files.Length-12;i++) {
                // Only our fixed-name pairs inside this session's diagnostics.
                File.Delete(files[i]);string png=Path.ChangeExtension(files[i],".png");if(File.Exists(png))File.Delete(png);
            }
        }
    }
}
