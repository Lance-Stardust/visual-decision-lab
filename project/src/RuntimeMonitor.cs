using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace QijieFarm {
    [DataContract] internal sealed class RuntimeStatus {
        [DataMember] internal string SessionId,StartedUtc,UpdatedUtc,FrameUtc,Phase,Status,Error;
        [DataMember] internal string ProgramVersion="0.5.20";
        [DataMember] internal string SearchPatternStage;
        [DataMember] internal int SearchLegIndex,NearbyScanCount;
        [DataMember] internal double PlannedWalkSeconds;
        [DataMember] internal bool StationaryObservation;
        [DataMember] internal bool BattleRemembered,MapVisible,MapDestinationFound,MapDestinationSelected,TeleportReady,AutoTeleportReset;
        [DataMember] internal string BattleMemoryReason,ReacquireStage,ResetStage,ResetNote,InteractionEvidence,MapEvidence;
        [DataMember] internal string MapDestinationId,MapDestinationName,MapSelectedDestinationId,MapSelectedDestinationName,ResetDestinationId,ResetDestinationName;
        [DataMember] internal bool MapSelectedPointVerified;
        [DataMember] internal int InteractionCount,ReacquireCount,ResetAttempts,TeleportClicks,ResetArrivals,ResetFailures;
        [DataMember] internal double NoCombatSeconds,InteractionConfidence,MapConfidence;
        [DataMember] internal int ResetReviewCount;
        [DataMember] internal double ResetReviewSeconds;
        [DataMember] internal string ResetReviewStage,ResetReviewNote;
        [DataMember] internal double InteractionWaitRemaining;
        [DataMember] internal string InteractionKind,LastInteractionKind;
        [DataMember] internal int CaptureCount,GCueCount;
        [DataMember] internal int DodgeQCount,SkillAttemptCount;
        [DataMember] internal int TabAttackCount,FailedExitCount,EscalatedRecoveryCount;
        [DataMember] internal int TradeIgnoredCount;
        [DataMember] internal bool TradeInteractionBlocked;
        [DataMember] internal int OfferingIgnoredCount;
        [DataMember] internal bool OfferingInteractionBlocked;
        [DataMember] internal bool EnemyEdgeClipped,ChestSearchDeferred;
        [DataMember] internal double VisionMilliseconds,ChestSearchMilliseconds;
        [DataMember] internal bool GroundHazardVisible,AttackRequested;
        [DataMember] internal double GroundHazardConfidence,GroundHazardX,GroundHazardY,GroundHazardRadiusX,GroundHazardRadiusY;
        [DataMember] internal string GroundHazardEvidence,FollowupGEvidence;
        [DataMember] internal double FollowupGConfidence,FollowupGX,FollowupGY;
        [DataMember] internal double InterruptConfidence,InterruptX,InterruptY;
        [DataMember] internal string InterruptEvidence;
        [DataMember] internal bool CaptureCandidate;
        [DataMember] internal double CaptureKeyConfidence,CaptureTextConfidence;
        [DataMember] internal double CapturePromptStructureConfidence,CaptureKeyX,CaptureKeyY;
        [DataMember] internal string CapturePromptEvidence;
        [DataMember] internal string CaptureRejectReason;
        [DataMember] internal string ObjectTargetName,ObjectTargetKind,ObjectApproachNote;
        [DataMember] internal string NamedObjectEvidence;
        [DataMember] internal int ObjectApproachCount,ObjectAbandonCount,ObjectTargetTrackId,VisibleNamedObjects,VisibleNamedEnemies;
        [DataMember] internal double ObjectTargetX,ObjectTargetY,ObjectTargetConfidence;
        [DataMember] internal bool EnemyNameConfirmed;
        [DataMember] internal bool TargetFocusActive;
        [DataMember] internal string TargetFocusReason;
        [DataMember] internal double TargetFocusAge,TargetFocusMissingSeconds,TargetFocusX,TargetFocusY;
        [DataMember] internal int TargetFocusGeneration,TargetSwitchSuppressedCount,TargetTabSuppressedCount;
        [DataMember] internal string NamedEnemyEvidence;
        [DataMember] internal double EnemyTargetX,EnemyTargetY;
        [DataMember] internal string EnemyTargetKind;
        [DataMember] internal double EnemyTargetNameDepth=-1;
        [DataMember] internal int NamedEnemyFrames;
        [DataMember] internal bool BattleVisible,BattleEnded,TransformCombatConfirmed,CandidateMotionConfirmed;
        [DataMember] internal string BattleEvidence,TransformGateReason,CandidateMotionEvidence,MotionObservation;
        [DataMember] internal double BattleConfidence,CandidateMotionScore,GlobalMotionX,GlobalMotionY,GlobalMotionConfidence,LowProgressSeconds,SuppressCandidatesUntil;
        [DataMember] internal int CandidateMotionTrackId,RecoveryLevel;
        [DataMember] internal bool HealEnabled,TransformCooldownVisible;
        [DataMember] internal double TransformConfidence,TransformLightRatio;
        [DataMember] internal int TransformExtraLight;
        [DataMember] internal string TransformReason,TransformModel;
        [DataMember] internal bool DeathVisible,ReviveReady,InterruptE,TransformReady;
        [DataMember] internal int DeathCount,ReviveCount,ReviveClicks,TransformAttempts,InterruptCount,RecoveryCount;
        [DataMember] internal double LeftRisk,CenterRisk,RightRisk,NavigationConfidence;
        [DataMember] internal bool GroundMeasured;
        [DataMember] internal bool ReachabilityMeasured;
        [DataMember] internal double LeftReachable,CenterReachable,RightReachable,LeftDropRisk,CenterDropRisk,RightDropRisk;
        [DataMember] internal string TerrainEvidence;
        [DataMember] internal bool ForwardClear,SolidObstacle;
        [DataMember] internal double LeftOpen,CenterOpen,RightOpen,GroundConfidence,DirectionHoldUntil;
        [DataMember] internal int EscapeDirection;
        [DataMember] internal string PassageEvidence;
        [DataMember] internal string NavigationNote;
        [DataMember] internal double RecoveryEpisodeSeconds;
        [DataMember] internal int UnresolvedRecoveryCycles,StuckCount,NavigationProbeCount;
        [DataMember] internal bool StuckDetected;
        [DataMember] internal string StallReason,NavigationProbeNote;
        [DataMember] internal string CandidateEvidence;
        [DataMember] internal double CandidateX,CandidateY,CandidateConfidence,SteeringSpeed;
        [DataMember] internal int VisibleCandidates;
        [DataMember] internal int PuzzleRegionCount,PuzzleIgnoredCandidates;
        [DataMember] internal int TransparentRegionCount,ReviewedIgnoredCandidates,VisibleCollectibles;
        [DataMember] internal double ReviewedVisionMilliseconds;
        [DataMember] internal string TransparentRegions;
        [DataMember] internal string PuzzleRegions;
        [DataMember] internal double InterruptedWalkNoProgressSeconds,InterruptedWalkWindowSeconds;
        [DataMember] internal InputPermissionReport InputPermissions;
        [DataMember] internal bool Running,ObserveOnly,EnemyDetected,G,F,Loot;
        [DataMember] internal double Health=-1,ElapsedSeconds;
        [DataMember] internal int Frames,CombatRounds,TurnStep;
        [DataMember] internal double SearchWalkSeconds;
    }
    internal sealed class RuntimeMonitor {
        private readonly string directory;
        private readonly RuntimeStatus status=new RuntimeStatus();
        private readonly Settings settings;
        private double lastWrite=-10,lastFrame=-10;
        private Phase previous=Phase.Search;
        private readonly bool captureEvidence;
        private bool lastDeathVisible;
        private int previousRevives,previousInterrupts,previousTransforms,previousRecoveries;
        private int previousNearbyScans,previousSearchLeg;
        private int previousInteractions,previousReacquires,previousResets,previousTeleportClicks,previousArrivals,previousResetFailures;
        private int previousCaptures;
        private int previousResetReviews;
        private string previousResetReviewStage;
        private int previousStuckCount;
        private int previousGCues;
        private int previousDodges;
        private int previousTabAttacks;
        private int previousTradesIgnored;
        private int previousOfferingsIgnored;
        private int previousTargetFocusGeneration,previousTargetTabsSuppressed;
        private double lastTargetTabSuppressedEvidence=-100;
        private int previousEscalatedRecoveries;
        private double rerouteAfterThree=-1;
        private double lastTabAttackEvidence=-100;
        private double dodgeAfterOne=-1;
        private double stuckAfterThree=-1;
        private int previousObjectApproaches,previousObjectAbandons;
        private bool lastNamedEnemyVisible;
        private double lastNamedEnemyEvidence=-100;
        private double lastPuzzleEvidence=-100;
        private double lastReviewedEvidence=-100;
        private double transformAfterOne=-1,transformAfterThree=-1;
        private double captureAfterOne=-1;
        private double lastCaptureCandidateEvidence=-100;
        private bool lastCaptureCandidateVisible;
        internal RuntimeMonitor(Settings settings,string outputDirectory=null) {
            this.settings=settings;directory=outputDirectory??Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime");captureEvidence=outputDirectory==null;
            status.SessionId=Guid.NewGuid().ToString("N");status.StartedUtc=DateTime.UtcNow.ToString("o");
            status.ObserveOnly=settings.ObserveOnly;status.TurnStep=settings.TurnStep;status.SearchWalkSeconds=settings.SearchWalkSeconds;
            status.HealEnabled=settings.Heal;
            status.AutoTeleportReset=settings.AutoTeleportReset;
        }
        private static void Replace(string temporary,string path) {if(File.Exists(path))File.Replace(temporary,path,null);else File.Move(temporary,path);}
        internal void SetInputPermissions(InputPermissionReport permissions) {status.InputPermissions=permissions;}
        private void Evidence(string kind,Bitmap frame,Observation observation) {
            string stem=Path.Combine(directory,"event-"+kind),imagePath=stem+".png",jsonPath=stem+".json";
            // This is the observed frame used for the decision, not proof that a key succeeded.
            using(var annotated=Vision.Annotate(frame,observation,settings))using(var scaled=new Bitmap(960,(int)Math.Round(frame.Height*960.0/frame.Width))) {
                using(var graphics=Graphics.FromImage(scaled))graphics.DrawImage(annotated,0,0,scaled.Width,scaled.Height);
                scaled.Save(imagePath+".tmp",ImageFormat.Png);
            }
            Replace(imagePath+".tmp",imagePath);
            string savedFrameUtc=status.FrameUtc,savedUpdatedUtc=status.UpdatedUtc;
            try {
                status.FrameUtc=status.UpdatedUtc=DateTime.UtcNow.ToString("o");
                using(var stream=File.Create(jsonPath+".tmp"))new DataContractJsonSerializer(typeof(RuntimeStatus)).WriteObject(stream,status);
                Replace(jsonPath+".tmp",jsonPath);
                // A later run may start before a human/monitor reads the event.
                // Keep the latest pair of each event kind inside its own session.
                string archive=Path.Combine(directory,"sessions",status.SessionId);
                Directory.CreateDirectory(archive);
                File.Copy(imagePath,Path.Combine(archive,"event-"+kind+".png"),true);
                File.Copy(jsonPath,Path.Combine(archive,"event-"+kind+".json"),true);
                if(kind=="capture-candidate" || kind=="capture") {
                    // Preserve several native-resolution prompt frames: a later
                    // grass false candidate must not erase the only readable text.
                    FrameEvidenceArchive.Save(archive,frame,jsonPath,status.Frames);
                }
                if(kind=="dodge-q" || kind=="dodge-q-after-1s") {
                    // Keep earlier Q decisions too; the latest named event alone
                    // cannot explain a reported false trigger from earlier in a run.
                    FrameEvidenceArchive.Save(archive,frame,jsonPath,status.Frames,kind=="dodge-q"?"q-observations":"q-after-observations");
                }
            }finally{status.FrameUtc=savedFrameUtc;status.UpdatedUtc=savedUpdatedUtc;}
        }
        private void Write() {
            Directory.CreateDirectory(directory);status.UpdatedUtc=DateTime.UtcNow.ToString("o");
            string path=Path.Combine(directory,"status.json"),temp=path+".tmp";
            using(var stream=File.Create(temp))new DataContractJsonSerializer(typeof(RuntimeStatus)).WriteObject(stream,status);
            Replace(temp,path);
        }
        internal void Update(Bitmap frame,Observation observation,Controller controller,double elapsed,string text) {
            status.Frames++;status.Running=true;status.ElapsedSeconds=elapsed;status.Health=observation.Health;
            status.EnemyDetected=observation.Enemy!=null || observation.TopTarget;status.G=observation.G;status.F=observation.F;status.Loot=observation.Loot.HasValue;
            if(observation.NamedEnemies.Count>0)status.NamedEnemyFrames++;
            status.Phase=settings.ObserveOnly?"Observe":controller.Phase.ToString();status.Status=text;
            status.SearchPatternStage=controller.SearchPatternStage;status.SearchLegIndex=controller.SearchLegIndex;status.PlannedWalkSeconds=controller.PlannedWalkSeconds;status.NearbyScanCount=controller.NearbyScanCount;status.StationaryObservation=controller.StationaryObservation;
            status.BattleRemembered=controller.BattleRemembered;status.BattleMemoryReason=controller.BattleMemoryReason;
            status.InteractionCount=controller.InteractionCount;status.InteractionEvidence=observation.Interaction.Evidence;status.InteractionConfidence=observation.Interaction.Confidence;
            status.InteractionWaitRemaining=controller.InteractionWaitRemaining;
            status.InteractionKind=observation.Interaction.Kind;status.LastInteractionKind=controller.LastInteractionKind;status.CaptureCount=controller.CaptureCount;status.GCueCount=controller.GCueCount;
            status.DodgeQCount=controller.DodgeQCount;status.AttackRequested=controller.AttackRequested;status.SkillAttemptCount=controller.SkillAttemptCount;
            status.TabAttackCount=controller.TabAttackCount;status.FailedExitCount=controller.FailedExitCount;status.EscalatedRecoveryCount=controller.EscalatedRecoveryCount;
            status.TradeIgnoredCount=controller.TradeIgnoredCount;status.TradeInteractionBlocked=controller.TradeInteractionBlocked;
            status.OfferingIgnoredCount=controller.OfferingIgnoredCount;status.OfferingInteractionBlocked=controller.OfferingInteractionBlocked;
            status.EnemyEdgeClipped=observation.Enemy!=null && observation.Enemy.EdgeClipped;
            status.VisionMilliseconds=observation.VisionMilliseconds;status.ChestSearchMilliseconds=observation.ChestSearchMilliseconds;status.ChestSearchDeferred=observation.ChestSearchDeferred;
            var hazard=observation.GroundHazard;
            status.GroundHazardVisible=hazard.Visible;status.GroundHazardConfidence=hazard.Confidence;status.GroundHazardEvidence=hazard.Evidence;
            status.GroundHazardX=hazard.X;status.GroundHazardY=hazard.Y;status.GroundHazardRadiusX=hazard.RadiusX;status.GroundHazardRadiusY=hazard.RadiusY;
            status.FollowupGConfidence=observation.Hud.FollowupGConfidence;status.FollowupGX=observation.Hud.FollowupGX;status.FollowupGY=observation.Hud.FollowupGY;status.FollowupGEvidence=observation.Hud.FollowupGEvidence;
            status.InterruptConfidence=observation.Hud.InterruptConfidence;status.InterruptX=observation.Hud.InterruptX;status.InterruptY=observation.Hud.InterruptY;status.InterruptEvidence=observation.Hud.InterruptEvidence;
            status.CaptureCandidate=observation.Interaction.CaptureCandidate;status.CaptureKeyConfidence=observation.Interaction.CaptureKeyConfidence;
            status.CaptureTextConfidence=observation.Interaction.CaptureTextConfidence;status.CaptureRejectReason=observation.Interaction.CaptureRejectReason;
            status.CapturePromptStructureConfidence=observation.Interaction.CapturePromptStructureConfidence;
            status.CaptureKeyX=observation.Interaction.CaptureKeyX;status.CaptureKeyY=observation.Interaction.CaptureKeyY;status.CapturePromptEvidence=observation.Interaction.CapturePromptEvidence;
            status.ReacquireCount=controller.ReacquireCount;status.ReacquireStage=controller.ReacquireStage;
            status.ResetAttempts=controller.ResetAttempts;status.TeleportClicks=controller.TeleportClicks;status.ResetArrivals=controller.ResetArrivals;status.ResetFailures=controller.ResetFailures;
            status.ResetStage=controller.ResetStage;status.ResetNote=controller.ResetNote;status.NoCombatSeconds=controller.NoCombatSeconds;
            status.ResetReviewCount=controller.ResetReviewCount;status.ResetReviewStage=controller.ResetReviewStage;status.ResetReviewNote=controller.ResetReviewNote;status.ResetReviewSeconds=controller.ResetReviewSeconds;
            status.ResetDestinationId=controller.ResetDestinationId;status.ResetDestinationName=controller.ResetDestinationName;
            status.MapDestinationId=observation.Map.DestinationId;status.MapDestinationName=observation.Map.DestinationName;
            status.MapSelectedDestinationId=observation.Map.SelectedDestinationId;status.MapSelectedDestinationName=observation.Map.SelectedDestinationName;status.MapSelectedPointVerified=observation.Map.SelectedPointVerified;
            status.MapVisible=observation.Map.Visible;status.MapDestinationFound=observation.Map.DestinationFound;status.MapDestinationSelected=observation.Map.DestinationSelected;status.TeleportReady=observation.Map.TeleportReady;status.MapEvidence=observation.Map.Evidence;status.MapConfidence=observation.Map.Confidence;
            var objectTarget=controller.SelectedObject;
            status.ObjectTargetName=objectTarget==null?null:objectTarget.Name;status.ObjectTargetKind=objectTarget==null?null:objectTarget.Kind;
            status.ObjectTargetTrackId=objectTarget==null?0:objectTarget.TrackId;status.ObjectTargetX=objectTarget==null?-1:objectTarget.X;status.ObjectTargetY=objectTarget==null?-1:objectTarget.Y;status.ObjectTargetConfidence=objectTarget==null?0:objectTarget.Confidence;
            status.ObjectApproachCount=controller.ObjectApproachCount;status.ObjectAbandonCount=controller.ObjectAbandonCount;status.ObjectApproachNote=controller.ObjectApproachNote;
            status.VisibleNamedObjects=observation.Objects.Count;status.VisibleNamedEnemies=observation.NamedEnemies.Count;status.EnemyNameConfirmed=observation.Enemy!=null && observation.Enemy.NameConfirmed;
            status.TargetFocusActive=controller.TargetFocusActive;status.TargetFocusReason=controller.TargetFocusReason;
            status.TargetFocusAge=controller.TargetFocusAge;status.TargetFocusMissingSeconds=controller.TargetFocusMissingSeconds;
            status.TargetFocusX=controller.TargetFocusX;status.TargetFocusY=controller.TargetFocusY;
            status.TargetFocusGeneration=controller.TargetFocusGeneration;status.TargetSwitchSuppressedCount=controller.TargetSwitchSuppressedCount;status.TargetTabSuppressedCount=controller.TargetTabSuppressedCount;
            status.NamedObjectEvidence=String.Join("; ",observation.Objects.ConvertAll(n=>n.Kind+":"+n.Name+" @"+n.X.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)+","+n.Y.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)+" size="+n.LabelBox.Width+"x"+n.LabelBox.Height+" score="+n.Confidence.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)+" track="+n.TrackId).ToArray());
            status.NamedEnemyEvidence=String.Join("; ",observation.NamedEnemies.ConvertAll(n=>n.Evidence+" @"+n.X.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)+","+n.Y.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)+" score="+n.Confidence.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture)).ToArray());
            status.EnemyTargetX=observation.Enemy==null?-1:observation.Enemy.X;status.EnemyTargetY=observation.Enemy==null?-1:observation.Enemy.Y;
            status.EnemyTargetKind=observation.Enemy==null?null:observation.Enemy.NameKind;
            status.EnemyTargetNameDepth=observation.Enemy==null?-1:observation.Enemy.NameDepth;
            status.DeathVisible=observation.Hud.DeathVisible;status.ReviveReady=observation.Hud.ReviveReady;status.InterruptE=observation.Hud.InterruptE;status.TransformReady=observation.Hud.TransformReady;
            status.TransformCooldownVisible=observation.Hud.TransformCooldownVisible;status.TransformConfidence=observation.Hud.TransformConfidence;status.TransformLightRatio=observation.Hud.TransformLightRatio;status.TransformExtraLight=observation.Hud.TransformExtraLight;status.TransformReason=observation.Hud.TransformReason;status.TransformModel=observation.Hud.TransformModel;
            status.BattleVisible=observation.Hud.BattleVisible;status.BattleEnded=observation.Hud.BattleEnded;status.BattleConfidence=observation.Hud.BattleConfidence;status.BattleEvidence=observation.Hud.BattleEvidence;
            status.TransformCombatConfirmed=controller.TransformCombatConfirmed;status.TransformGateReason=controller.TransformGateReason;
            status.DeathCount=controller.DeathCount;status.ReviveCount=controller.ReviveCount;status.ReviveClicks=controller.ReviveClicks;status.TransformAttempts=controller.TransformAttempts;status.InterruptCount=controller.InterruptCount;
            status.RecoveryCount=controller.RecoveryCount;status.NavigationNote=controller.NavigationNote;
            status.RecoveryLevel=controller.RecoveryLevel;status.LowProgressSeconds=controller.LowProgressSeconds;status.SuppressCandidatesUntil=controller.SuppressCandidatesUntil;
            status.InterruptedWalkNoProgressSeconds=controller.InterruptedWalkNoProgressSeconds;status.InterruptedWalkWindowSeconds=controller.InterruptedWalkWindowSeconds;
            status.PuzzleRegionCount=observation.PuzzleRegions.Count;status.PuzzleIgnoredCandidates=observation.PuzzleIgnoredCandidates;
            status.PuzzleRegions=String.Join("; ",observation.PuzzleRegions.ConvertAll(r=>r.ToString()).ToArray());
            status.TransparentRegionCount=observation.TransparentRegions.Count;
            status.TransparentRegions=String.Join("; ",observation.TransparentRegions.ConvertAll(r=>r.ToString()).ToArray());
            status.ReviewedIgnoredCandidates=observation.ReviewedIgnoredCandidates;
            status.ReviewedVisionMilliseconds=observation.ReviewedVisionMilliseconds;
            status.VisibleCollectibles=observation.Objects.FindAll(item=>item.Kind=="Collectible").Count;
            status.EscapeDirection=controller.EscapeDirection;status.DirectionHoldUntil=controller.DirectionHoldUntil;
            status.RecoveryEpisodeSeconds=controller.RecoveryEpisodeSeconds;status.UnresolvedRecoveryCycles=controller.UnresolvedRecoveryCycles;
            status.StuckDetected=controller.StuckDetected;status.StuckCount=controller.StuckCount;status.StallReason=controller.StallReason;
            status.NavigationProbeCount=controller.NavigationProbeCount;status.NavigationProbeNote=controller.NavigationProbeNote;
            var nav=observation.Navigation;
            status.LeftRisk=nav==null?0:nav.LeftRisk;status.CenterRisk=nav==null?0:nav.CenterRisk;status.RightRisk=nav==null?0:nav.RightRisk;status.NavigationConfidence=nav==null?0:nav.Confidence;
            status.GroundMeasured=nav!=null && nav.GroundMeasured;status.LeftOpen=nav==null?0:nav.LeftOpen;status.CenterOpen=nav==null?0:nav.CenterOpen;status.RightOpen=nav==null?0:nav.RightOpen;
            status.GroundConfidence=nav==null?0:nav.GroundConfidence;status.PassageEvidence=nav==null?null:nav.PassageEvidence;
            status.ForwardClear=nav!=null && nav.ForwardClear;status.SolidObstacle=nav!=null && nav.SolidObstacle;
            status.ReachabilityMeasured=nav!=null && nav.ReachabilityMeasured;
            status.LeftReachable=nav==null?0:nav.LeftReachable;status.CenterReachable=nav==null?0:nav.CenterReachable;status.RightReachable=nav==null?0:nav.RightReachable;
            status.LeftDropRisk=nav==null?0:nav.LeftDropRisk;status.CenterDropRisk=nav==null?0:nav.CenterDropRisk;status.RightDropRisk=nav==null?0:nav.RightDropRisk;status.TerrainEvidence=nav==null?null:nav.TerrainEvidence;
            var target=controller.SelectedTarget??observation.Unit;
            status.VisibleCandidates=observation.Units.Count;status.SteeringSpeed=controller.SteeringSpeed;
            status.CandidateEvidence=target==null?null:target.Evidence;status.CandidateConfidence=target==null?0:target.Confidence;
            status.CandidateX=target==null?-1:target.X;status.CandidateY=target==null?-1:target.Y;
            status.CandidateMotionConfirmed=target!=null && target.MotionConfirmed;status.CandidateMotionScore=target==null?0:target.MotionScore;status.CandidateMotionEvidence=target==null?null:target.MotionEvidence;status.CandidateMotionTrackId=target==null?0:target.MotionTrackId;
            status.MotionObservation=observation.MotionObservation;status.GlobalMotionX=observation.GlobalMotionX;status.GlobalMotionY=observation.GlobalMotionY;status.GlobalMotionConfidence=observation.GlobalMotionConfidence;
            if(!settings.ObserveOnly && controller.Phase==Phase.Combat && previous!=Phase.Combat)status.CombatRounds++;
            previous=controller.Phase;
            // Keep only the latest local frame and state; diagnostics do not stop gameplay.
            try {
                Directory.CreateDirectory(directory);
                if(captureEvidence) {
                    if(status.DeathVisible && !lastDeathVisible)Evidence("death",frame,observation);
                    if(status.PuzzleIgnoredCandidates>0 && elapsed-lastPuzzleEvidence>=10){Evidence("puzzle-ignored",frame,observation);lastPuzzleEvidence=elapsed;}
                    if(status.ReviewedIgnoredCandidates>0 && elapsed-lastReviewedEvidence>=10){Evidence("reviewed-ignored",frame,observation);lastReviewedEvidence=elapsed;}
                    if(status.ReviveCount>previousRevives)Evidence("revive",frame,observation);
                    if(status.InterruptCount>previousInterrupts)Evidence("interrupt",frame,observation);
                    if(status.TransformAttempts>previousTransforms){Evidence("transform",frame,observation);transformAfterOne=elapsed+1;transformAfterThree=elapsed+3;}
                    if(transformAfterOne>=0 && elapsed>=transformAfterOne){Evidence("transform-after-1s",frame,observation);transformAfterOne=-1;}
                    if(transformAfterThree>=0 && elapsed>=transformAfterThree){Evidence("transform-after-3s",frame,observation);transformAfterThree=-1;}
                    if(status.RecoveryCount>previousRecoveries)Evidence("navigation",frame,observation);
                    if(status.EscalatedRecoveryCount>previousEscalatedRecoveries){Evidence("navigation-reroute",frame,observation);rerouteAfterThree=elapsed+3;}
                    if(rerouteAfterThree>=0 && elapsed>=rerouteAfterThree){Evidence("navigation-reroute-after-3s",frame,observation);rerouteAfterThree=-1;}
                    if(status.StuckCount>previousStuckCount){Evidence("navigation-stuck",frame,observation);stuckAfterThree=elapsed+3;}
                    if(stuckAfterThree>=0 && elapsed>=stuckAfterThree){Evidence("navigation-stuck-after-3s",frame,observation);stuckAfterThree=-1;}
                    if(status.NearbyScanCount>previousNearbyScans)Evidence("nearby-scan",frame,observation);
                    if(status.SearchLegIndex>previousSearchLeg)Evidence("search-leg",frame,observation);
                    if(status.InteractionCount>previousInteractions)Evidence("interact",frame,observation);
                    if(status.CaptureCount>previousCaptures){Evidence("capture",frame,observation);captureAfterOne=elapsed+1;}
                    if(status.CaptureCandidate && status.InteractionKind!="Capture" &&
                        (elapsed-lastCaptureCandidateEvidence>=10 || !lastCaptureCandidateVisible && elapsed-lastCaptureCandidateEvidence>=2)) {
                        Evidence("capture-candidate",frame,observation);lastCaptureCandidateEvidence=elapsed;
                    }
                    if(status.GCueCount>previousGCues)Evidence("g-cue",frame,observation);
                    if(status.TabAttackCount>previousTabAttacks && elapsed-lastTabAttackEvidence>=3){Evidence("tab-attack",frame,observation);lastTabAttackEvidence=elapsed;}
                    if(status.TargetFocusGeneration>previousTargetFocusGeneration)Evidence("target-focus",frame,observation);
                    if(status.TargetTabSuppressedCount>previousTargetTabsSuppressed && elapsed-lastTargetTabSuppressedEvidence>=5){Evidence("target-tab-suppressed",frame,observation);lastTargetTabSuppressedEvidence=elapsed;}
                    if(status.TradeIgnoredCount>previousTradesIgnored)Evidence("trade-ignored",frame,observation);
                    if(status.OfferingIgnoredCount>previousOfferingsIgnored)Evidence("offering-ignored",frame,observation);
                    if(dodgeAfterOne>=0 && elapsed>=dodgeAfterOne){Evidence("dodge-q-after-1s",frame,observation);dodgeAfterOne=-1;}
                    if(status.DodgeQCount>previousDodges){Evidence("dodge-q",frame,observation);dodgeAfterOne=elapsed+1;}
                    if(captureAfterOne>=0 && elapsed>=captureAfterOne){Evidence("capture-after-1s",frame,observation);captureAfterOne=-1;}
                    if(status.ReacquireCount>previousReacquires)Evidence("reacquire",frame,observation);
                    if(status.ResetReviewCount>previousResetReviews || status.ResetReviewStage=="Engage" && previousResetReviewStage!="Engage")Evidence("reset-review",frame,observation);
                    if(status.ResetAttempts>previousResets)Evidence("position-reset",frame,observation);
                    if(status.TeleportClicks>previousTeleportClicks)Evidence("teleport",frame,observation);
                    if(status.ResetArrivals>previousArrivals)Evidence("teleport-arrival",frame,observation);
                    if(status.ResetFailures>previousResetFailures)Evidence("teleport-failed",frame,observation);
                    if(status.ObjectApproachCount>previousObjectApproaches)Evidence("object-approach",frame,observation);
                    if(status.ObjectAbandonCount>previousObjectAbandons)Evidence("object-abandon",frame,observation);
                    if(status.VisibleNamedEnemies>0 && !lastNamedEnemyVisible && elapsed-lastNamedEnemyEvidence>=2){Evidence("named-enemy",frame,observation);lastNamedEnemyEvidence=elapsed;}
                }
                lastDeathVisible=status.DeathVisible;previousRevives=status.ReviveCount;previousInterrupts=status.InterruptCount;previousTransforms=status.TransformAttempts;previousRecoveries=status.RecoveryCount;
                previousNearbyScans=status.NearbyScanCount;previousSearchLeg=status.SearchLegIndex;
                previousInteractions=status.InteractionCount;previousReacquires=status.ReacquireCount;previousResets=status.ResetAttempts;previousTeleportClicks=status.TeleportClicks;previousArrivals=status.ResetArrivals;previousResetFailures=status.ResetFailures;
                previousCaptures=status.CaptureCount;
                previousResetReviews=status.ResetReviewCount;previousResetReviewStage=status.ResetReviewStage;
                lastCaptureCandidateVisible=status.CaptureCandidate;
                previousStuckCount=status.StuckCount;
                previousGCues=status.GCueCount;
                previousTabAttacks=status.TabAttackCount;
                previousTradesIgnored=status.TradeIgnoredCount;
                previousOfferingsIgnored=status.OfferingIgnoredCount;
                previousTargetFocusGeneration=status.TargetFocusGeneration;previousTargetTabsSuppressed=status.TargetTabSuppressedCount;
                previousEscalatedRecoveries=status.EscalatedRecoveryCount;
                previousDodges=status.DodgeQCount;
                previousObjectApproaches=status.ObjectApproachCount;previousObjectAbandons=status.ObjectAbandonCount;
                lastNamedEnemyVisible=status.VisibleNamedEnemies>0;
                if(elapsed-lastFrame>=5) {
                    Directory.CreateDirectory(directory);string path=Path.Combine(directory,"latest.png"),temp=path+".tmp";
                    using(var scaled=new Bitmap(960,(int)Math.Round(frame.Height*960.0/frame.Width))) {
                        using(var annotated=Vision.Annotate(frame,observation,settings))using(var graphics=Graphics.FromImage(scaled))graphics.DrawImage(annotated,0,0,scaled.Width,scaled.Height);
                        scaled.Save(temp,ImageFormat.Png);
                    }
                    Replace(temp,path);lastFrame=elapsed;status.FrameUtc=DateTime.UtcNow.ToString("o");
                }
                if(elapsed-lastWrite>=1) {Write();lastWrite=elapsed;}
            } catch(IOException) {} catch(UnauthorizedAccessException) {} catch(System.Runtime.InteropServices.ExternalException) {}
        }
        internal void Stop(string error) {
            status.Running=false;status.Error=error;status.Status=String.IsNullOrEmpty(error)?"已停止":error;
            try{
                Write();
                // Preserve each session's terminal state before the next launch
                // replaces status/latest. FrameUtc still describes the periodic
                // image (up to five seconds old), not the Stop call's wall time.
                string archive=Path.Combine(directory,"sessions",status.SessionId);
                Directory.CreateDirectory(archive);
                File.Copy(Path.Combine(directory,"status.json"),Path.Combine(archive,"final.json"),true);
                string latest=Path.Combine(directory,"latest.png");
                if(!String.IsNullOrEmpty(status.FrameUtc) && File.Exists(latest))File.Copy(latest,Path.Combine(archive,"final.png"),true);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
