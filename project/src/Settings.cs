using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace QijieFarm {
    [DataContract] public sealed class Region {
        [DataMember] public double X, Y, W, H;
        public Region() {}
        public Region(double x, double y, double w, double h) { X=x; Y=y; W=w; H=h; }
    }
    [DataContract] public sealed class Settings {
        [DataMember] public string WindowTitle = "七界梦谭";
        [DataMember] public bool ObserveOnly = false;
        [DataMember] public bool MoveToFind = true;
        [DataMember] public bool Interact = true;
        [DataMember] public bool Heal = false;
        [DataMember] public bool VisualSearch = true;
        [DataMember] public bool AutoRevive = true;
        [DataMember] public bool Transform = true;
        [DataMember] public bool AvoidObstacles = true;
        [DataMember] public bool AutoTeleportReset = false;
        [DataMember] public double UnitConfidence=.62;
        [DataMember] public double HealBelow = .55;
        [DataMember] public double HealUntil = .94;
        [DataMember] public Region Health = new Region(.317, .901, .158, .012);
        [DataMember] public Region GCue = new Region(.349, .410, .034, .060);
        [DataMember] public Region FCue = new Region(.609, .579, .029, .052);
        [DataMember] public double RestX = .058, RestY = .620;
        [DataMember] public int TurnStep = 100;
        [DataMember] public int Revision = 6;
        [DataMember] public double SearchTurnInterval = .18;
        [DataMember] public double SearchWalkSeconds = 4;
        [DataMember] public double SearchScanSeconds = 1;
        [DataMember] public double SkillInterval = .22;
        [DataMember] public double LootSeconds = 4;
        internal static string PathName { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json"); } }
        [OnDeserializing] private void BeforeRead(StreamingContext context) {
            Revision=0;SearchTurnInterval=.18;SearchWalkSeconds=4;SearchScanSeconds=1;VisualSearch=true;UnitConfidence=.62;AutoRevive=true;Transform=true;AvoidObstacles=true;AutoTeleportReset=false;
        }
        [OnDeserialized] private void AfterRead(StreamingContext context) {
            if(Revision<2 && TurnStep==22)TurnStep=100;
            if(Revision<5)Heal=false;
            Revision=6;
        }
        internal static Settings Load() {
            return LoadFile(PathName);
        }
        internal static Settings LoadFile(string path) {
            if (!File.Exists(path)) return new Settings();
            // StreamReader handles UTF-8/UTF-16 BOMs; the JSON reader expects BOM-free UTF-8.
            var json = File.ReadAllText(path, Encoding.UTF8).TrimStart('\uFEFF');
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json))) {
                var value = (Settings)new DataContractJsonSerializer(typeof(Settings)).ReadObject(stream);
                value.Validate(); return value;
            }
        }
        internal void Validate() {
            if (String.IsNullOrWhiteSpace(WindowTitle) || Health == null || GCue == null || FCue == null) throw new InvalidDataException("配置不完整。");
            foreach (var r in new[] { Health, GCue, FCue })
                if (r.X<0 || r.Y<0 || r.W<=0 || r.H<=0 || r.X+r.W>1 || r.Y+r.H>1) throw new InvalidDataException("标定区域超出画面。");
            if (HealBelow<.1 || HealBelow>.9 || HealUntil<HealBelow || HealUntil>1 || RestX<0 || RestX>1 || RestY<0 || RestY>1 || TurnStep<1 || TurnStep>400 || UnitConfidence<.45 || UnitConfidence>.95 || SearchTurnInterval<.10 || SearchTurnInterval>1 || SearchWalkSeconds<.5 || SearchWalkSeconds>20 || SearchScanSeconds<.5 || SearchScanSeconds>5 || SkillInterval<.12 || SkillInterval>2 || LootSeconds<0 || LootSeconds>15)
                throw new InvalidDataException("配置数值超出允许范围。");
        }
        internal void Save() {
            Validate(); string temp = PathName + ".tmp";
            using (var stream = File.Create(temp)) new DataContractJsonSerializer(typeof(Settings)).WriteObject(stream, this);
            if (File.Exists(PathName)) File.Replace(temp, PathName, null); else File.Move(temp, PathName);
        }
    }
}
