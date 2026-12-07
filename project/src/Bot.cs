using System;
using System.Windows.Forms;

namespace QijieFarm {
    internal enum Phase { Search, ObserveTarget, Approach, Combat, LookAround, Loot, RestMenu, Resting, RestClose, ReviveWait, ReviveConfirm, PositionReset, ApproachInteract, InteractionWait }
    internal sealed class Controller {
        private readonly Settings settings;
        private readonly IInput input;
        private readonly NavigationPlanner navigation=new NavigationPlanner();
        private readonly SearchPlanner search=new SearchPlanner();
        private readonly NearbyScanPlanner nearby=new NearbyScanPlanner();
        private readonly NearbyScanPlanner resetReviewScan=new NearbyScanPlanner();
        private readonly BattleMemory battle=new BattleMemory();
        private readonly PositionReset positionReset=new PositionReset();
        private readonly DamageWatch damageWatch=new DamageWatch();
        private readonly CombatTargetFocus targetFocus=new CombatTargetFocus();
        internal bool TargetFocusActive {get{return targetFocus.Active;}}
        internal string TargetFocusReason {get{return targetFocus.Reason;}}
        internal double TargetFocusAge {get{return targetFocus.Age;}}
        internal double TargetFocusMissingSeconds {get{return targetFocus.MissingSeconds;}}
        internal double TargetFocusX {get{return targetFocus.X;}}
        internal double TargetFocusY {get{return targetFocus.Y;}}
        internal int TargetFocusGeneration {get{return targetFocus.Generation;}}
        internal int TargetSwitchSuppressedCount {get{return targetFocus.SwitchSuppressedCount;}}
        internal int TargetTabSuppressedCount {get;private set;}
        private double lastSuppressedTab=-100;
        private bool probeSuspended;
        internal NamedWorldObject SelectedObject {get;private set;}
        internal int ObjectApproachCount {get;private set;}
        internal int ObjectAbandonCount {get;private set;}
        internal string ObjectApproachNote {get;private set;}
        private readonly System.Collections.Generic.Dictionary<int,double> visitedObjects=new System.Collections.Generic.Dictionary<int,double>();
        private double lastObjectSeen,objectRetryAfter,lastObjectInteraction=-100;
        private double lastDamageEngaged=Double.NegativeInfinity;
        private string lastObjectKind;
        internal bool BattleRemembered {get{return battle.Active;}}
        internal string BattleMemoryReason {get{return battle.Reason;}}
        internal int InteractionCount {get;private set;}
        internal int CaptureCount {get;private set;}
        internal string LastInteractionKind {get;private set;}
        internal double InteractionWaitRemaining {get;private set;}
        internal int ReacquireCount {get;private set;}
        internal string ReacquireStage {get;private set;}
        internal string ResetStage {get{return positionReset.Stage;}}
        internal string ResetNote {get{return positionReset.Note;}}
        internal string ResetDestinationId {get{return positionReset.DestinationId;}}
        internal string ResetDestinationName {get{return positionReset.DestinationName;}}
        internal int ResetAttempts {get{return positionReset.Attempts;}}
        internal int TeleportClicks {get{return positionReset.TeleportClicks;}}
        internal int ResetArrivals {get{return positionReset.Arrivals;}}
        internal int ResetFailures {get{return positionReset.Failures;}}
        internal double NoCombatSeconds {get;private set;}
        internal int ResetReviewCount {get;private set;}
        internal string ResetReviewStage {get;private set;}
        internal string ResetReviewNote {get;private set;}
        internal double ResetReviewSeconds {get;private set;}
        private double resetReviewStarted=-1,resetEngageStarted=-1;
        private double resetInterruptedAt=-1,resetFallbackProbeAt=-1;
        internal bool StationaryObservation {get;private set;}
        internal string SearchPatternStage {get;private set;}
        internal int SearchLegIndex {get{return search.LegIndex;}}
        internal double PlannedWalkSeconds {get{return search.WalkSeconds;}}
        internal int NearbyScanCount {get;private set;}
        internal int NavigationProbeCount {get;private set;}
        internal string NavigationProbeNote {get;private set;}
        internal int TabAttackCount {get;private set;}
        internal int TradeIgnoredCount {get;private set;}
        internal bool TradeInteractionBlocked {get;private set;}
        internal int OfferingIgnoredCount {get;private set;}
        internal bool OfferingInteractionBlocked {get;private set;}
        internal int GCueCount {get;private set;}
        internal int DodgeQCount {get;private set;}
        internal bool AttackRequested {get;private set;}
        internal int SkillAttemptCount {get;private set;}
        internal Phase Phase { get; private set; }
        internal string Status { get; private set; }
        internal UnitCandidate SelectedTarget {get;private set;}
        internal double SteeringSpeed {get;private set;}
        internal string NavigationNote {get;private set;}
        internal int RecoveryCount {get{return navigation.RecoveryCount;}}
        internal int RecoveryLevel {get{return navigation.RecoveryLevel;}}
        internal int FailedExitCount {get{return navigation.FailedExitCount;}}
        internal int EscalatedRecoveryCount {get{return navigation.EscalatedRecoveryCount;}}
        internal double LowProgressSeconds {get{return navigation.LowProgressSeconds;}}
        internal double InterruptedWalkNoProgressSeconds {get{return navigation.InterruptedWalkNoProgressSeconds;}}
        internal double InterruptedWalkWindowSeconds {get{return navigation.InterruptedWalkWindowSeconds;}}
        internal double SuppressCandidatesUntil {get{return navigation.SuppressCandidatesUntil;}}
        internal int EscapeDirection {get{return navigation.EscapeDirection;}}
        internal double DirectionHoldUntil {get{return navigation.DirectionHoldUntil;}}
        internal double RecoveryEpisodeSeconds {get{return navigation.RecoveryEpisodeSeconds;}}
        internal int UnresolvedRecoveryCycles {get{return navigation.UnresolvedRecoveryCycles;}}
        internal bool StuckDetected {get{return navigation.StuckDetected;}}
        internal int StuckCount {get{return navigation.StuckCount;}}
        internal string StallReason {get{return navigation.StallReason;}}
        internal bool TransformCombatConfirmed {get;private set;}
        internal string TransformGateReason {get;private set;}
        internal int DeathCount {get;private set;}
        internal int ReviveCount {get;private set;}
        internal int ReviveClicks {get;private set;}
        internal int TransformAttempts {get;private set;}
        internal int InterruptCount {get;private set;}
        private double entered,lastEnemy,lastSkill=-100,lastTab=-100,lastF=-100,gAbsent=-100,eAbsent=-100,lowSince=-1,healthUnknown=-1,lastHealthy=-1;
        private double lastTransform=-100,transformReadySince=-1,restStartHealth,restRetryAfter;
        private double deathSince,lastReviveClick=-100,aliveSince=-1;
        private int skill,reviveAttempts;
        private bool gConsumed,eConsumed,qConsumed;
        private double qAbsent=-1,lastQ=-100;
        private double lastUnitSeen,ignoredUntil=-100,ignoredLocationUntil=-100,ignoredX,ignoredY,probeSince=-1;
        private int ignoredTrackId;
        private double navigationStationarySince=-1;
        private bool navigationProbeSent;
        private int stuckAimEpisode=-1,stuckAimAttempts;
        private double stuckAimStarted=-1,stuckAimRetryAfter;
        private bool stuckAimSettledTarget;
        private double stuckAimSettledX,stuckAimLastMotion=-100,stuckAimLastRefill=-100;
        private double stuckAimPendingSince=-1,stuckAimPendingX;
        private int stuckAimPendingSide;
        private double nextObservation;
        private double lastNearbyScan=-100;
        private double lastCombatActivity,resetRetryAfter,lastSpatial,lastEnemyX=.5,reacquireSince=-1,lastSeekTab=-100;
        private double lastThreatEvidence=Double.NegativeInfinity;
        private double fAbsent=-1,interactionPauseUntil,nextMapCloseAt=-1,ignoreTopUntil;
        private double lastProbeAttack=-100,tradeX=-1,tradeY=-1;
        private bool tradePromptSeen;
        private string forbiddenPromptKind="";
        private bool fConsumed,staleTopIgnored;
        private readonly Keys[] skills = {Keys.D1,Keys.D2,Keys.D3,Keys.D4,Keys.D5,Keys.R};
        internal Controller(Settings settings,IInput input,double now) {this.settings=settings;this.input=input;Phase=Phase.Search;entered=now;lastEnemy=lastSpatial=lastCombatActivity=now;search.RestartAfterInterruption(now);Status="寻找怪物";}
        private void Change(Phase next,double now,bool preserveEscape=false) {
            bool keepEscape=(next==Phase.Combat || preserveEscape) && (navigation.Recovering || navigation.Avoiding);
            ReleaseActions();if(!keepEscape)navigation.Reset();NavigationNote="";SteeringSpeed=0;Phase=next;entered=now;lowSince=-1;lastHealthy=-1;probeSince=-1;
            StationaryObservation=false;
            navigationStationarySince=-1;navigationProbeSent=false;NavigationProbeNote="";
            if(next==Phase.Search)search.Resume(now);else search.Suspend(now);
            if(next!=Phase.LookAround)nearby.Cancel();
            else {nearby.Start(now,settings.TurnStep);lastNearbyScan=now;NearbyScanCount++;}
            if(next!=Phase.Approach && next!=Phase.ObserveTarget)SelectedTarget=null;
            if(next!=Phase.ApproachInteract)SelectedObject=null;
            if(next!=Phase.Combat){transformReadySince=-1;TransformCombatConfirmed=false;}
            if(next!=Phase.Combat){reacquireSince=-1;ReacquireStage="";}
            if(next!=Phase.InteractionWait){interactionPauseUntil=0;InteractionWaitRemaining=0;}
            if(next==Phase.LookAround || next==Phase.Loot || next==Phase.RestMenu || next==Phase.PositionReset || next==Phase.ReviveWait || next==Phase.InteractionWait)targetFocus.Clear("phase-"+next);
        }
        private void CloseInteractionMap(double now) {
            if(nextMapCloseAt<0)nextMapCloseAt=now+1;
            // A slow vision frame must not miss a narrow close window. Retry only
            // after a fresh four-second cooldown, without catching up missed taps.
            if(now>=nextMapCloseAt){input.Tap(Keys.Escape);nextMapCloseAt=now+4;}
        }
        private void StartInteraction(double now,bool chest,string kind) {
            ClearResetReview();
            if(Phase==Phase.ApproachInteract){RememberObject(now,45);ObjectApproachNote="已到达物体并尝试 F 交互";objectRetryAfter=now+4;}
            // Release movement, held keys and attack before sending F. Any
            // following movement/attack could interrupt the full opening animation.
            Change(Phase.InteractionWait,now);
            interactionPauseUntil=now+4;InteractionWaitRemaining=4;
            input.Tap(Keys.F);lastF=now;fConsumed=true;InteractionCount++;
            LastInteractionKind=chest?"Chest":kind;
            SearchPatternStage="等待交互开启";Status="等待开启：还需 4.0 秒";
        }
        private void Capture(double now) {
            // A capture prompt is a one-tap action, not a chest opening. Stop the
            // current frame's movement/attack so it cannot carry us past the cue;
            // retain navigation and combat state and resume on the next frame.
            ReleaseActions();SteeringSpeed=0;StationaryObservation=true;
            input.Tap(Keys.F);lastF=now;fConsumed=true;InteractionCount++;CaptureCount++;
            LastInteractionKind="Capture";
            SearchPatternStage="捕捉交互";Status="发现捕捉提示，已立即按一次 F";
        }
        private void ReleaseActions(){input.ReleaseAll();AttackRequested=false;}
        private void Attack(bool held){input.Left(held);AttackRequested=held;}
        private bool ProbeTarget(double now) {
            // Every Tab source shares this gate, including navigation recovery
            // and offscreen seeking. A live focus cannot be cycled by a second
            // planner merely because it has become stationary.
            if(probeSuspended || !targetFocus.AllowsProbe) {
                if(now-lastSuppressedTab>=1){TargetTabSuppressedCount++;lastSuppressedTab=now;}
                return false;
            }
            input.Tap(Keys.Tab);lastTab=now;
            targetFocus.ProbeSent();
            // Tab can still search frequently, but exploratory attacks should
            // not repeatedly interrupt walking. Existing combat owns its hold.
            if(AttackRequested || now-lastProbeAttack<5)return true;
            // Complete one bounded press here, before another navigation branch
            // can release attack. Releasing on the next vision frame can stretch
            // a supposedly short probe into seconds when recognition is slow.
            var pulsed=input as IAttackPulse;
            if(pulsed!=null)pulsed.PulseLeft(80);
            else {
                // Offline IInput implementations model the same ordered press
                // without an operating-system delay. Preserve sustained combat.
                bool held=AttackRequested;
                input.Left(true);input.Left(held);
            }
            lastProbeAttack=now;TabAttackCount++;return true;
        }
        private void ObserveTradePrompt(Observation o,double now) {
            if(!o.F) {
                if(fAbsent>=0 && now-fAbsent>=.8)tradePromptSeen=false;
                TradeInteractionBlocked=false;OfferingInteractionBlocked=false;return;
            }
            var cue=o.Interaction;
            if(cue.Kind=="Trade" || cue.Kind=="Offering") {
                if(!tradePromptSeen || forbiddenPromptKind!=cue.Kind) {
                    if(cue.Kind=="Trade")TradeIgnoredCount++;else OfferingIgnoredCount++;
                }
                forbiddenPromptKind=cue.Kind;
                tradePromptSeen=true;tradeX=cue.X;tradeY=cue.Y;
            }else if(cue.Kind=="Capture" || cue.Kind=="Chest" || cue.Kind=="Opening" || cue.Kind=="Cauldron" || tradePromptSeen && cue.X>=0 && tradeX>=0 &&
                (Math.Abs(cue.X-tradeX)>.08 || Math.Abs(cue.Y-tradeY)>.06))tradePromptSeen=false;
            // A briefly missed word on the same F banner must not turn a
            // forbidden trade into an allowed generic interaction next frame.
            TradeInteractionBlocked=tradePromptSeen && forbiddenPromptKind=="Trade";
            OfferingInteractionBlocked=tradePromptSeen && forbiddenPromptKind=="Offering";
        }
        private void Steer(double speed){SteeringSpeed=speed;input.Steer(speed);}
        private static double Aim(double x,double maximum) {double error=x-.5;return Math.Abs(error)<.025?0:Math.Max(-maximum,Math.Min(maximum,error*2400));}
        private bool Navigate(Observation o,double now,bool forward,double steering) {
            NavigationPlan plan;
            if(settings.AvoidObstacles && settings.MoveToFind)plan=navigation.Step(o.Navigation,now,forward,steering);
            else {navigation.Reset();plan=NavigationPlan.Pass(forward,steering);}
            search.RememberEscape(navigation.EscapeDirection,navigation.DirectionHoldUntil);
            if(navigation.RecoveryStartedThisStep) {
                // Keep the active escape plan; Change() would cancel it via navigation.Reset().
                IgnoreTarget(now,15);SelectedTarget=null;Phase=Phase.Search;entered=now;probeSince=-1;
                if(SelectedObject!=null){RememberObject(now,20);SelectedObject=null;ObjectAbandonCount++;ObjectApproachNote="靠近物体受阻，先脱困";}
                // Only the failed target is excluded. Repeated recovery must not
                // keep extending a global blind period for unrelated new monsters.
            }
            input.Hold(Keys.W,plan.Forward);input.Hold(Keys.S,plan.Backward);input.Hold(Keys.A,plan.Strafe<0);input.Hold(Keys.D,plan.Strafe>0);
            Steer(plan.SteeringSpeed);NavigationNote=plan.Reason;
            if(plan.Active){Attack(false);Status=plan.Reason;StationaryObservation=plan.StationaryObservation;search.Suspend(now);SearchPatternStage="避障 / 脱困";}
            NavigationProbe(plan,now);
            return plan.Active;
        }
        private bool NavigateCombat(Observation o,double now,bool forward,double steering) {
            // A named enemy is evidence of a target, not of a clear path to it.
            // Keep combat and its output alive while the escape plan owns movement.
            NavigationPlan plan;
            if(settings.AvoidObstacles && settings.MoveToFind)plan=navigation.Step(o.Navigation,now,forward,steering,true);
            else {navigation.Reset();plan=NavigationPlan.Pass(forward,steering);}
            search.RememberEscape(navigation.EscapeDirection,navigation.DirectionHoldUntil);
            // Settled escape inspection can face a confirmed monster while
            // retaining the movement plan. Committed retreat/side/turn stages
            // remain intact and continue their attack output.
            if(!navigation.StuckDetected && plan.Active && plan.StationaryObservation && o.Enemy!=null && Math.Abs(o.Enemy.X-.5)>.06) {
                plan.SteeringSpeed=Aim(o.Enemy.X,500);plan.StationaryObservation=false;
                plan.Reason="脱困停稳时转向已确认怪物，保持攻击";
            }
            AimWhileStuck(plan,o,now);
            input.Hold(Keys.W,plan.Forward);input.Hold(Keys.S,plan.Backward);
            input.Hold(Keys.A,plan.Strafe<0);input.Hold(Keys.D,plan.Strafe>0);
            Steer(plan.SteeringSpeed);NavigationNote=plan.Reason;
            if(plan.Active){StationaryObservation=plan.StationaryObservation;SearchPatternStage="战斗中避障 / 脱困";Status="保持攻击，"+plan.Reason;}
            NavigationProbe(plan,now);
            return plan.Active;
        }
        private void AimWhileStuck(NavigationPlan plan,Observation o,double now) {
            if(!navigation.StuckDetected){stuckAimEpisode=-1;stuckAimAttempts=0;stuckAimStarted=-1;return;}
            if(stuckAimEpisode!=navigation.StuckCount){
                stuckAimEpisode=navigation.StuckCount;stuckAimAttempts=0;stuckAimStarted=-1;stuckAimRetryAfter=now;
                stuckAimSettledTarget=false;stuckAimPendingSince=-1;stuckAimLastMotion=now;stuckAimLastRefill=-100;
            }
            if(!plan.Active || !plan.StationaryObservation || plan.Forward || plan.Backward || plan.Strafe!=0 || plan.SteeringSpeed!=0) {
                // Navigation can turn or travel independently of target aiming.
                // Positions observed during that movement cannot identify a new
                // target side after the camera settles.
                stuckAimLastMotion=now;stuckAimSettledTarget=false;stuckAimPendingSince=-1;return;
            }
            bool sideEnemy=o.Enemy!=null && Math.Abs(o.Enemy.X-.5)>.06;
            if(stuckAimStarted>=0 && (!sideEnemy || now-stuckAimStarted>=1.2)) {
                stuckAimStarted=-1;stuckAimRetryAfter=now+3;
            }
            bool backgroundMoving=o.GlobalMotionConfidence>=.60 && (Math.Abs(o.GlobalMotionX)>2 || Math.Abs(o.GlobalMotionY)>2);
            if(backgroundMoving){stuckAimLastMotion=now;stuckAimSettledTarget=false;stuckAimPendingSince=-1;}
            if(stuckAimStarted<0 && now-stuckAimLastMotion>=2 && !backgroundMoving && o.Enemy!=null && o.Enemy.NameConfirmed) {
                double x=o.Enemy.X;
                if(!stuckAimSettledTarget){stuckAimSettledX=x;stuckAimSettledTarget=true;stuckAimPendingSince=-1;}
                // A new far-side name can earn another two bounded bursts, but
                // only after a stationary reference was established. Our own
                // previous turn crossing the center cannot refill this budget.
                bool changed=Math.Abs(x-.5)>=.20 && Math.Abs(x-stuckAimSettledX)>=.30;
                if(changed && stuckAimAttempts>=2 && now-stuckAimLastRefill>=8) {
                    int side=x<.5?-1:1;
                    if(stuckAimPendingSince<0 || side!=stuckAimPendingSide || Math.Abs(x-stuckAimPendingX)>.075) {
                        stuckAimPendingSince=now;stuckAimPendingSide=side;stuckAimPendingX=x;
                    }else if(now-stuckAimPendingSince>=.70) {
                        stuckAimAttempts=0;stuckAimRetryAfter=now;stuckAimLastRefill=now;
                        stuckAimSettledTarget=false;stuckAimPendingSince=-1;
                    }
                }else stuckAimPendingSince=-1;
            }else if(stuckAimStarted<0)stuckAimPendingSince=-1;
            if(!sideEnemy)return;
            // A confirmed side enemy may be faced without walking back into the
            // obstacle. A static target retains only two bursts; a clearly new
            // settled target side gets its own finite, debounced budget above.
            if(stuckAimStarted<0 && stuckAimAttempts<2 && now>=stuckAimRetryAfter){stuckAimStarted=now;stuckAimAttempts++;}
            if(stuckAimStarted>=0) {
                stuckAimLastMotion=now;stuckAimSettledTarget=false;stuckAimPendingSince=-1;
                plan.SteeringSpeed=Aim(o.Enemy.X,500);plan.StationaryObservation=false;
                plan.Reason="局部受困：原地转向已确认侧面怪，保持攻击";
            }
        }
        private void NavigationProbe(NavigationPlan plan,double now) {
            if(!plan.Active || !plan.StationaryObservation || plan.Forward || plan.Backward || plan.Strafe!=0 || plan.SteeringSpeed!=0) {
                navigationStationarySince=-1;navigationProbeSent=false;NavigationProbeNote="";return;
            }
            if(navigationStationarySince<0)navigationStationarySince=now;
            NavigationProbeNote=navigationProbeSent?"本次停稳已尝试 Tab":"脱困停稳，等待索敌";
            // A probe never cancels the committed retreat/side-step. A following
            // frame with an actual enemy can enter combat while escape continues.
            if(now-navigationStationarySince>=.20 && now-lastTab>=(navigationProbeSent?3:1.2)) {
                int beforeAttack=TabAttackCount;
                if(ProbeTarget(now)) {
                    navigationProbeSent=true;NavigationProbeCount++;
                    NavigationProbeNote=TabAttackCount>beforeAttack?"脱困停稳，已尝试 Tab 索敌并短按一次普攻":"脱困停稳，已尝试 Tab 索敌，本次不追加试探普攻";
                }else NavigationProbeNote="保持当前战斗目标，脱困停稳不切换目标";
            }
        }
        private UnitCandidate Candidate(Observation o,double now,bool tracking) {
            var choices=o.Units.Count>0?o.Units:new System.Collections.Generic.List<UnitCandidate>();
            if(choices.Count==0 && o.Unit!=null)choices.Add(o.Unit);
            UnitCandidate best=null;double score=Double.MinValue;
            foreach(var unit in choices) {
                if(unit.Confidence<(tracking?Math.Max(.5,settings.UnitConfidence-.07):settings.UnitConfidence) || !tracking && unit.StableFrames<2)continue;
                if(now<ignoredUntil && (ignoredTrackId>0 && unit.MotionTrackId>0
                    ? unit.MotionTrackId==ignoredTrackId
                    : now<ignoredLocationUntil && Math.Abs(unit.X-ignoredX)<.12 && Math.Abs(unit.Y-ignoredY)<.12))continue;
                double distance=tracking && SelectedTarget!=null?Math.Abs(unit.X-SelectedTarget.X)+Math.Abs(unit.Y-SelectedTarget.Y):0;
                if(tracking && distance>.30)continue;
                if(tracking && SelectedTarget!=null && SelectedTarget.MotionTrackId>0 && unit.MotionTrackId>0 && SelectedTarget.MotionTrackId!=unit.MotionTrackId)continue;
                double rank=unit.Confidence+unit.Y*.15-Math.Abs(unit.X-.5)*.10-distance*1.5+(unit.MotionConfirmed?1:0);
                if(rank>score){score=rank;best=unit;}
            }
            return best;
        }
        private void Abandon(double now) {
            IgnoreTarget(now,8);nextObservation=now+Math.Max(5.2,settings.SearchScanSeconds+settings.SearchWalkSeconds+.2);
            Change(Phase.Search,now);Status="疑似目标未确认，继续寻找其他怪物";
            search.RestartAfterInterruption(now,true);
        }
        private void IgnoreTarget(double now,double seconds) {
            if(SelectedTarget!=null){ignoredX=SelectedTarget.X;ignoredY=SelectedTarget.Y;ignoredTrackId=SelectedTarget.MotionTrackId;ignoredUntil=now+seconds;ignoredLocationUntil=now+Math.Min(seconds,3);}
        }
        private void RememberObject(double now,double seconds) {
            if(SelectedObject==null)return;
            visitedObjects[SelectedObject.TrackId]=now+seconds;
            lastObjectKind=SelectedObject.Kind;lastObjectInteraction=now;
        }
        private NamedWorldObject ObjectCandidate(Observation o,double now,bool tracking) {
            NamedWorldObject best=null;double score=Double.MinValue;
            foreach(var item in o.Objects) {
                if(item.StableFrames<2 && !tracking)continue;
                double until;if(visitedObjects.TryGetValue(item.TrackId,out until) && now<until)continue;
                if(!tracking && item.Kind==lastObjectKind && now-lastObjectInteraction<5)continue;
                if(tracking && (SelectedObject==null || item.TrackId!=SelectedObject.TrackId))continue;
                if(item.Kind=="Collectible" && !tracking) {
                    // Pixel size is only an opportunistic proximity cue, never
                    // a world-space distance. Do not interrupt a full search leg.
                    if(item.Y<.54 || item.LabelBox.Height<26 || item.Confidence<.78 ||
                        o.Enemy!=null || o.TopTarget || HasMovingThreat(o) ||
                        Phase!=Phase.Search && Phase!=Phase.LookAround && Phase!=Phase.Loot ||
                        Phase==Phase.Search && search.Stage==SearchStage.Walk)continue;
                }
                double rank=item.Confidence+item.Y*.4-Math.Abs(item.X-.5)*.15;
                if(item.Kind!="Collectible")rank+=2;
                if(rank>score){score=rank;best=item;}
            }
            return best;
        }
        private bool HasMovingThreat(Observation o) {
            return o.Unit!=null && o.Unit.MotionConfirmed && o.Unit.Confidence>=settings.UnitConfidence ||
                o.Units.Exists(u=>u.MotionConfirmed && u.Confidence>=settings.UnitConfidence);
        }
        private void ClearResetReview() {
            resetReviewScan.Cancel();resetReviewStarted=resetEngageStarted=-1;
            resetInterruptedAt=resetFallbackProbeAt=-1;
            ResetReviewStage="Idle";ResetReviewNote="";ResetReviewSeconds=0;
        }
        private bool ReviewBeforeReset(Observation o,double now) {
            // Names and spatial bars deserve an engagement attempt, but are not
            // combat proof. They must not refresh the real no-combat clock or
            // indefinitely renew a teleport veto. A top HUD bar alone is stale.
            if(resetReviewStarted<0) {
                resetReviewStarted=now;ResetReviewCount++;
                resetReviewScan.Start(now,settings.TurnStep);
            }
            ResetReviewSeconds=Math.Max(0,now-resetReviewStarted);
            bool target=o.Enemy!=null || o.NamedEnemies.Count>0 || HasMovingThreat(o);
            if(target && resetEngageStarted<0) {
                resetReviewScan.Cancel();resetEngageStarted=now;
                ResetReviewStage="Engage";ResetReviewNote="传送前发现空间目标，先给十秒转向索敌与攻击机会";
            }
            if(resetEngageStarted>=0 && now-resetEngageStarted<10) {
                ResetReviewStage="Engage";
                // Continue through the normal combat/approach owner, preserving
                // an already executing escape and the current target focus.
                return false;
            }
            if(resetEngageStarted<0) {
                var plan=resetInterruptedAt<0?resetReviewScan.Step(now):new NearbyScanPlan{Done=true};
                ReleaseActions();Steer(plan.Steering);search.Suspend(now);
                StationaryObservation=plan.StationaryObservation;
                ResetReviewStage="Scan";ResetReviewNote=plan.Stage;
                SearchPatternStage="传送前检查："+plan.Stage;
                if(plan.Probe)ProbeTarget(now);
                // An overlong vision frame is not a completed left/right check.
                // Stop the camera, settle in the actually reached direction and
                // make one fresh probe. Do not replay missed turns or renew the
                // entire sweep; permit at least one later frame to see the result.
                if(plan.Interrupted && resetInterruptedAt<0)resetInterruptedAt=now;
                if(resetInterruptedAt>=0) {
                    ResetReviewStage="Settle";ResetReviewNote="慢帧中断扫视，停稳后做一次补充索敌";
                    StationaryObservation=now-resetInterruptedAt>=.3;
                    if(now-resetInterruptedAt<.4){Status=ResetReviewNote;return true;}
                    if(resetFallbackProbeAt<0){ProbeTarget(now);resetFallbackProbeAt=now;Status=ResetReviewNote;return true;}
                    if(now-resetFallbackProbeAt<.5){Status=ResetReviewNote;return true;}
                }
                if(!plan.Done && ResetReviewSeconds<8) {
                    Status="一分钟未交战，先查看左右是否有漏过的怪物";return true;
                }
            }
            ResetReviewStage="Ready";
            ResetReviewNote=resetEngageStarted>=0?"有限索敌尝试后仍无真实交战，执行位置重置":"有限周边检查结束，仍无确认敌人，执行位置重置";
            Change(Phase.PositionReset,now);positionReset.Start(now,input);Status=positionReset.Note;return true;
        }
        private bool CollectiblePrompt(Observation o) {
            if(!o.F || o.Interaction.X<0 || o.Interaction.Y<0 ||
                o.Interaction.Kind!="Generic" && o.Interaction.Kind!="Opening")return false;
            // Only an associated nearby object may supply the generic F banner's
            // identity. A collectible elsewhere must not block a lamp/cauldron.
            if(SelectedObject!=null && SelectedObject.Kind!="Collectible")return false;
            if(o.Objects.Exists(item=>item.Kind!="Collectible" && Math.Abs(item.X-o.Interaction.X)<.22 && Math.Abs(item.Y-o.Interaction.Y)<.15))return false;
            return o.Objects.Exists(item=>item.Kind=="Collectible" && item.Confidence>=.835 && item.Y>=.54 &&
                item.LabelBox.Height>=26 && Math.Abs(item.X-o.Interaction.X)<.20 && Math.Abs(item.Y-o.Interaction.Y)<.12);
        }
        private void AbandonObject(double now,string reason,bool briefNameLoss=false,bool preserveEscape=false) {
            // A transient system banner can cover the lantern name. It proves
            // neither a blocked route nor a completed interaction, so do not
            // blacklist that otherwise reachable lamp for twenty seconds.
            if(briefNameLoss && SelectedObject!=null)visitedObjects[SelectedObject.TrackId]=now+3;
            else RememberObject(now,20);
            ObjectAbandonCount++;ObjectApproachNote=reason;
            objectRetryAfter=now+3;Change(Phase.Search,now,preserveEscape);search.RestartAfterInterruption(now,true);Status=reason;
        }
        private void ApproachObject(Observation o,double now) {
            if(navigation.Recovering || navigation.Avoiding){Navigate(o,now,false,0);return;}
            var target=ObjectCandidate(o,now,true);
            if(target!=null){SelectedObject=target;lastObjectSeen=now;}
            bool collecting=SelectedObject!=null && SelectedObject.Kind=="Collectible";
            double budget=collecting?3:8;
            double nameGrace=collecting?.7:SelectedObject!=null && SelectedObject.Kind=="Lantern"?2.5:1;
            if(now-entered>=budget || target==null && now-lastObjectSeen>nameGrace) {
                bool brieflyHidden=now-entered<8 && SelectedObject!=null && SelectedObject.Kind=="Lantern" && target==null;
                AbandonObject(now,brieflyHidden?"灯笼名称被遮挡，短暂等待后再试":"交互物暂未到达，继续探索后再试",brieflyHidden);return;
            }
            Attack(false);
            if(target==null) {
                Navigate(o,now,false,0);ObjectApproachNote="物体名称暂时遮挡，停步等待";Status=ObjectApproachNote;return;
            }
            bool aligned=Math.Abs(target.X-.5)<.16;
            if(Navigate(o,now,settings.MoveToFind && aligned,Aim(target.X,650)))return;
            ObjectApproachNote=aligned?"走近"+target.Name+"，等待 F 提示":"转向"+target.Name;
            Status=ObjectApproachNote;SearchPatternStage="靠近可交互物体";
        }
        private void ObserveTarget(Observation o,double now) {
            ReleaseActions();SteeringSpeed=0;
            StationaryObservation=true;SearchPatternStage="观察候选自主运动";
            var moving=Candidate(o,now,false);
            if(moving!=null && moving.MotionConfirmed) {
                Change(Phase.Approach,now);SelectedTarget=moving;lastUnitSeen=now;Approach(o,now);return;
            }
            var candidate=Candidate(o,now,true);
            if(candidate!=null){SelectedTarget=candidate;lastUnitSeen=now;}
            if(candidate!=null && candidate.MotionConfirmed) {
                Change(Phase.Approach,now);SelectedTarget=candidate;lastUnitSeen=now;Approach(o,now);return;
            }
            if(now-entered>=2.6 || candidate==null && now-lastUnitSeen>.8){Abandon(now);return;}
            Status="停步观察："+(candidate==null?"等待候选重新出现":candidate.MotionEvidence??"等待候选相对背景自主移动");
        }
        private void Approach(Observation o,double now) {
            var candidate=Candidate(o,now,true);
            if(candidate!=null){SelectedTarget=candidate;lastUnitSeen=now;}
            if(candidate!=null && !candidate.MotionConfirmed && !navigation.Recovering && !navigation.Avoiding){Change(Phase.ObserveTarget,now);SelectedTarget=candidate;lastUnitSeen=now;ObserveTarget(o,now);return;}
            double error=candidate==null?1:Math.Abs(candidate.X-.5);
            bool close=candidate!=null && (candidate.Y>.58 || candidate.Box.Height>=35);
            if(Navigate(o,now,settings.MoveToFind && candidate!=null && error<.24 && !close,candidate==null?0:Aim(candidate.X,780)))return;
            if(now-entered>8 || candidate==null && now-lastUnitSeen>.8){Abandon(now);return;}
            if(candidate==null){Attack(false);Status="目标短暂遮挡，等待重新识别";return;}
            if(!candidate.MotionConfirmed){Change(Phase.ObserveTarget,now);SelectedTarget=candidate;lastUnitSeen=now;ObserveTarget(o,now);return;}
            if(error<.07 && now-lastTab>1.5)ProbeTarget(now);
            if(close && error<.12) {
                if(probeSince<0)probeSince=now;
                Attack(now-probeSince<1.2);
                if(now-probeSince>2.2){Abandon(now);return;}
            }else{probeSince=-1;Attack(false);}
            Status=close?"疑似怪物：试探普攻，等待敌方血条确认":"主动找怪：转向并靠近可见模型（"+candidate.Evidence+"）";
        }
        private void CombatCues(Observation o,double now) {
            TransformCombatConfirmed=battle.Confirmed(now);
            TransformGateReason=!settings.Transform?"disabled":!TransformCombatConfirmed?"waiting-for-enter-combat":!o.Hud.TransformReady?"icon-not-ready":now-lastTransform<38?"attempt-cooldown":"confirming-ready";
            if(settings.Transform && TransformCombatConfirmed && o.Hud.TransformReady) {
                if(transformReadySince<0)transformReadySince=now;
                // Visual readiness plus a cooldown floor avoids toggling out of an active form.
                if(now-transformReadySince>=.3 && now-lastTransform>=38) {
                    input.Tap(Keys.Oemtilde);lastTransform=now;TransformAttempts++;transformReadySince=-1;TransformGateReason=o.Hud.BattleVisible?"enter-combat-visible":"remembered-combat-with-recent-evidence";
                }
            }else transformReadySince=-1;
        }
        private bool Revive(Observation o,double now) {
            bool inRevive=Phase==Phase.ReviveWait || Phase==Phase.ReviveConfirm;
            if(!inRevive && !o.Hud.DeathVisible)return false;
            if(!inRevive) {
                ClearResetReview();
                Change(Phase.ReviveWait,now);DeathCount++;deathSince=now;aliveSince=-1;reviveAttempts=0;
                navigation.ClearHistory();search.RememberEscape(0,0);
                gConsumed=eConsumed=qConsumed=false;gAbsent=eAbsent=-100;qAbsent=-1;transformReadySince=-1;
            }
            ReleaseActions();SteeringSpeed=0;
            if(o.Hud.DeathVisible) {
                aliveSince=-1;
                if(!settings.AutoRevive){Status="已倒下：自动原地复活已关闭";return true;}
                if(now-deathSince<6.5){Status="已倒下：等待原地复活倒计时";return true;}
                if(!o.Hud.ReviveReady){Status="已倒下：等待原地复活按钮可用";return true;}
                if(now-lastReviveClick>=3) {
                    if(reviveAttempts>=6)throw new InvalidOperationException("原地复活多次点击后仍未完成，请检查游戏提示。");
                    input.Click(o.Hud.ReviveX,o.Hud.ReviveY);lastReviveClick=now;reviveAttempts++;ReviveClicks++;
                    Phase=Phase.ReviveConfirm;Status="已点击原地复活，等待人物恢复";
                }
                return true;
            }
            if(o.Health>.02) {if(aliveSince<0)aliveSince=now;}else aliveSince=-1;
            if(aliveSince>=0 && now-aliveSince>=.8) {
                ReviveCount++;Change(Phase.Search,now);lastEnemy=now;lastSkill=-100;skill=0;restRetryAfter=now+2;
                navigation.ClearHistory();search.RememberEscape(0,0);
                lastCombatActivity=now;NoCombatSeconds=0;resetRetryAfter=now+60;ClearResetReview();
                Status="原地复活完成，继续刷怪";
            }else Status="等待复活完成与血条恢复";
            return true;
        }
        private bool NeedRest(Observation o,double now) {
            if(!settings.Heal || now<restRetryAfter || o.Health<0 || o.Health>=settings.HealBelow){lowSince=-1;return false;}
            // Suspend looting, Tab and approaching while low health is being confirmed.
            ReleaseActions();navigation.Reset();SteeringSpeed=0;NavigationNote="";
            if(lowSince<0)lowSince=now;
            Status="脱战血量偏低，先恢复血量";
            if(now-lowSince>=.6) {
                restStartHealth=o.Health;Change(Phase.RestMenu,now);input.Tap(Keys.F11);Status="战后回血：打开动作栏";
            }
            return true;
        }
        internal void Tick(Observation o,double now) {
            // The exit banner clears the old focus below; it must not consume
            // a settled post-combat scan's only Tab opportunity on that side.
            probeSuspended=o.Hud.DeathVisible || o.Map.Visible;
            // Preserve the original observation for evidence and callers. The
            // decision copy substitutes only the bounded tracked enemy, while
            // NamedEnemies still describes all threats for chest prioritization.
            if(Phase==Phase.InteractionWait && now<interactionPauseUntil && !o.Map.Visible && !o.Hud.DeathVisible)targetFocus.Clear("interaction-wait");
            else o=o.WithEnemy(targetFocus.Update(o,now));
            TransformCombatConfirmed=false;TransformGateReason="not-attacking";
            StationaryObservation=false;SearchPatternStage=Phase.ToString();
            if(Phase!=Phase.Search)search.Suspend(now);
            if(!o.TopTarget || o.Enemy!=null || o.Hud.BattleVisible)staleTopIgnored=false;
            bool enemy=o.Enemy!=null || o.TopTarget && !staleTopIgnored && now>=ignoreTopUntil;
            if(!o.F){if(fAbsent<0)fAbsent=now;if(now-fAbsent>=.8)fConsumed=false;}else fAbsent=-1;
            ObserveTradePrompt(o,now);
            if(o.G)gAbsent=-1;else {if(gAbsent<0)gAbsent=now;if(now-gAbsent>.35)gConsumed=false;}
            if(o.Hud.InterruptE)eAbsent=-1;else {if(eAbsent<0)eAbsent=now;if(now-eAbsent>.35)eConsumed=false;}
            if(o.GroundHazard.Visible)qAbsent=-1;else {if(qAbsent<0)qAbsent=now;if(now-qAbsent>=.7)qConsumed=false;}
            battle.Update(now,o.Hud.BattleVisible,o.Hud.BattleEnded,o.Hud.DeathVisible,o.Map.Visible,enemy,o.Health);
            damageWatch.Update(now,o.Health,o.Map.Visible || o.Hud.DeathVisible);
            if(o.Enemy!=null || o.Hud.BattleVisible)lastThreatEvidence=now;
            lastThreatEvidence=Math.Max(lastThreatEvidence,damageWatch.LastDamageTime);
            if(o.Hud.DeathVisible && positionReset.Active)positionReset.Cancel(input,"死亡优先，取消位置重置");
            if(Revive(o,now))return;
            if(o.Hud.BattleVisible || damageWatch.Recent(now) || battle.Active && (o.Enemy!=null || battle.LastDamageTime>=now-.5)) {lastCombatActivity=now;ClearResetReview();}
            NoCombatSeconds=Math.Max(0,now-lastCombatActivity);
            bool interactionFinished=false;
            if(Phase==Phase.InteractionWait) {
                InteractionWaitRemaining=Math.Max(0,interactionPauseUntil-now);
                if(InteractionWaitRemaining>0) {
                    ReleaseActions();SteeringSpeed=0;StationaryObservation=true;SearchPatternStage="等待交互开启";
                    if(o.Map.Visible)CloseInteractionMap(now);else nextMapCloseAt=-1;
                    Status="等待开启：还需 "+InteractionWaitRemaining.ToString("0.0")+" 秒";return;
                }
                Change(Phase.Search,now);search.RestartAfterInterruption(now);interactionFinished=true;
                // Give an enemy revealed by the opening a bounded chance to engage
                // before a previously elapsed no-combat teleport timer can take over.
                if(enemy)resetRetryAfter=Math.Max(resetRetryAfter,now+8);
            }
            if(positionReset.Active) {
                bool urgentBeforeMap=o.Hud.BattleVisible || damageWatch.Recent(now) ||
                    settings.Interact && o.F && o.Interaction.Kind=="Capture" && (!fConsumed || LastInteractionKind!="Capture") ||
                    o.G && !gConsumed || o.Hud.InterruptE && !eConsumed || o.GroundHazard.Visible && !qConsumed;
                // M has been sent but the UI is not visible yet. Fresh combat or
                // a short-lived cue may reclaim control. If the delayed map opens
                // on a following frame, the normal visible-map close gate handles it.
                if(positionReset.Stage=="OpenMap" && !o.Map.Visible && urgentBeforeMap) {
                    positionReset.Cancel(input,"地图尚未出现，先处理新战斗或即时提示");
                    Change(Phase.Search,now,true);ClearResetReview();resetRetryAfter=Math.Max(resetRetryAfter,now+8);
                }
            }
            if(positionReset.Active) {
                positionReset.Tick(o,now,input);SteeringSpeed=positionReset.Steering;Status=positionReset.Note;SearchPatternStage=positionReset.Stage;
                if(!positionReset.Active){Change(Phase.Search,now);navigation.ClearHistory();search.RememberEscape(0,0);search.RestartAfterInterruption(now,true);lastCombatActivity=now;resetRetryAfter=now+60;ClearResetReview();}
                return;
            }
            // F on a lantern may open a map. Close that UI before issuing movement/skills.
            if(o.Map.Visible) {
                ClearResetReview();
                ReleaseActions();SteeringSpeed=0;
                CloseInteractionMap(now);
                Status="交互地图已打开，关闭后继续刷怪";return;
            }
            nextMapCloseAt=-1;
            // Explicit capture text plus its adjacent F can preempt search or
            // combat immediately, even if a generic F was just used. A persistent
            // capture remains consumed if text classification briefly flickers.
            // Death and an existing four-second opening wait still take priority.
            if(settings.Interact && o.F && o.Interaction.Kind=="Capture" && (!fConsumed || LastInteractionKind!="Capture")) {Capture(now);return;}
            bool rest=Phase==Phase.RestMenu || Phase==Phase.Resting || Phase==Phase.RestClose;
            if(o.Health<0) {if(healthUnknown<0)healthUnknown=now;}else healthUnknown=-1;
            if(rest){Rest(o,now,enemy);return;}
            if(Phase!=Phase.Combat && !(interactionFinished && enemy) && NeedRest(o,now))return;
            bool knownMonster=o.Enemy!=null && o.Enemy.NameConfirmed || o.NamedEnemies.Count>0;
            bool actualFight=battle.Active || damageWatch.Recent(now);
            // Active world-object pursuit must not win over a spatial enemy
            // merely because its small name was missed. A confirmed moving
            // candidate earns a bounded approach too; a top HUD bar alone does
            // not block a lantern forever. Existing F/capture rules stay above.
            bool objectThreat=actualFight || knownMonster || o.Enemy!=null || HasMovingThreat(o);
            bool collecting=SelectedObject!=null && SelectedObject.Kind=="Collectible";
            bool collectionThreat=enemy || knownMonster || actualFight || HasMovingThreat(o);
            bool chestPrompt=o.Interaction.Kind=="Chest" || o.Interaction.Kind!="Cauldron" && SelectedObject!=null && SelectedObject.Kind=="Chest";
            bool chestThreat=enemy || knownMonster || actualFight;
            bool clearSceneRequired=chestPrompt || o.Interaction.Kind=="UnclassifiedColoredF" || o.Interaction.Kind=="Opening";
            // G is a visible one-shot cue, even if the monster's name/bar was
            // missed. Death, map and the full chest-opening wait above own input.
            bool urgentCue=false;
            if(o.G && !gConsumed){input.Tap(Keys.G);gConsumed=true;GCueCount++;urgentCue=true;}
            // The visible interrupt prompt itself is sufficient; a missed enemy
            // name or bar must not delay a short-lived E prompt until Combat.
            if(o.Hud.InterruptE && !eConsumed){input.Tap(Keys.E);eConsumed=true;InterruptCount++;urgentCue=true;}
            // A persistent ground telegraph requests one Q. A short detection gap
            // cannot re-arm it, and the opening wait / death / map above own input.
            if(o.GroundHazard.Visible && !qConsumed && now-lastQ>=.8){input.Tap(Keys.Q);qConsumed=true;lastQ=now;DodgeQCount++;urgentCue=true;}
            // A fresh cue on the final review frame must not be immediately
            // followed by M. Persistent icons are consumed and cannot renew this.
            if(urgentCue)resetRetryAfter=Math.Max(resetRetryAfter,now+1);
            // Do not start a new four-second interaction before responding to a
            // fresh urgent cue. An already-started interaction still owns input.
            if(!urgentCue && !interactionFinished && settings.Interact && o.F && !TradeInteractionBlocked && !OfferingInteractionBlocked && !o.Shield && !fConsumed && now-lastF>2 && !(clearSceneRequired && chestThreat) && !((collecting || CollectiblePrompt(o)) && collectionThreat)){StartInteraction(now,chestPrompt,o.Interaction.Kind);return;}
            if(settings.AutoTeleportReset && settings.MoveToFind && NoCombatSeconds>=60 && now>=resetRetryAfter && !battle.Active && !damageWatch.Recent(now) && !(Phase==Phase.ApproachInteract && now-entered<8)) {
                if(ReviewBeforeReset(o,now))return;
            }
            if(collecting && collectionThreat){AbandonObject(now,"采集物低优先级，先处理怪物",false,true);collecting=false;}
            if(settings.Interact && settings.MoveToFind && !objectThreat && ResetReviewStage!="Engage" && !(interactionFinished && enemy)) {
                if(Phase==Phase.ApproachInteract && !(SelectedObject!=null && SelectedObject.Kind=="Chest" && enemy)){ApproachObject(o,now);return;}
                if(now>=objectRetryAfter && !navigation.Recovering && !navigation.Avoiding && o.Health>=0) {
                    var item=ObjectCandidate(o,now,false);
                    if(item!=null && !(item.Kind=="Chest" && enemy)){Change(Phase.ApproachInteract,now);SelectedObject=item;lastObjectSeen=now;ObjectApproachCount++;ObjectApproachNote="发现"+item.Name;ApproachObject(o,now);return;}
                }
            }
            if(Phase==Phase.ApproachInteract && (objectThreat || SelectedObject!=null && SelectedObject.Kind=="Chest" && enemy)) {
                objectRetryAfter=now+2;
                if(actualFight || knownMonster || o.Enemy!=null){Change(Phase.Combat,now);lastSpatial=lastEnemy=now;}
                else Change(Phase.Search,now,true);
                ObjectApproachNote="附近发现怪物证据，先索敌，再靠近交互物";
            }
            // Fresh evidence may interrupt exploration; stale battle memory must not
            // restart the bounded offscreen-target search after it has given up.
            if((o.Hud.BattleVisible || damageWatch.Recent(now) && damageWatch.LastDamageTime>lastDamageEngaged) && Phase!=Phase.Combat){Change(Phase.Combat,now);lastSpatial=lastEnemy=now;}
            if(enemy){lastEnemy=now;if(Phase!=Phase.Combat){Change(Phase.Combat,now);lastSpatial=now;}}
            if(o.Enemy!=null){lastSpatial=now;lastEnemyX=o.Enemy.X;reacquireSince=-1;ReacquireStage="";}
            if(Phase==Phase.Combat) {
                lastDamageEngaged=Math.Max(lastDamageEngaged,damageWatch.LastDamageTime);
                if(navigation.StuckDetected && o.Enemy==null && now-Math.Max(entered,lastThreatEvidence)>=8) {
                    // The navigation owner may remain stationary indefinitely,
                    // but it cannot extend an empty combat round indefinitely.
                    // Ignore one continuously stale top bar until it disappears
                    // or fresh spatial/enter-combat evidence replaces it.
                    staleTopIgnored=o.TopTarget;ignoreTopUntil=now+10;lastEnemy=now-2;
                    battle.Clear("stuck-target-evidence-expired");
                    Change(Phase.Search,now);Navigate(o,now,false,0);
                    Status="局部受困且目标证据已丢失，停止空打并继续停稳索敌";return;
                }
                if(now-entered>90)throw new InvalidOperationException("同一轮战斗超过 90 秒，请检查目标或卡住情况。");
                if(!o.Hud.BattleEnded && (navigation.Recovering || navigation.Avoiding)) {
                    Attack(true);
                    if(NavigateCombat(o,now,false,0)){CombatCues(o,now);UseSkills(now);return;}
                }
                if(reacquireSince>=0 && now-reacquireSince>=8 && o.Enemy==null) {
                    if(battle.Active && (now-battle.LastDamageTime<=2 || o.Hud.BattleVisible)) {
                        lastEnemyX=1-lastEnemyX;reacquireSince=-1;SeekCombat(o,now);return;
                    }
                    // A stale offscreen target bar cannot keep this recovery alive forever.
                    ignoreTopUntil=now+10;lastEnemy=now-2;Change(Phase.LookAround,now);LookAround(o,now);return;
                }
                if(!o.Hud.BattleEnded && now-lastSpatial>.45 && (now-lastEnemy<=1.3 || now-lastSpatial<8 || battle.Active)) {
                    SeekCombat(o,now);return;
                }
                if(now-lastEnemy>1.3 || o.Hud.BattleEnded && !enemy){
                    if(settings.Heal){Change(Phase.Loot,now);Status="战斗结束，准备拾取或回血";NeedRest(o,now);return;}
                    if(now-lastNearbyScan>=12){Change(Phase.LookAround,now);LookAround(o,now);}
                    else {Change(Phase.Loot,now);Status="附近已扫视，准备拾取";}
                    return;
                }
                Attack(true);
                bool approach=o.Enemy!=null && o.Enemy.Y<.53 && Math.Abs(o.Enemy.X-.5)<.22 && (now-entered<5 || knownMonster);
                bool avoiding=NavigateCombat(o,now,settings.MoveToFind && approach,o.Enemy!=null?Aim(o.Enemy.X,600):0);
                if(!avoiding && knownMonster && o.Enemy!=null && Math.Abs(o.Enemy.X-.5)<.10 && !o.TopTarget && now-lastTab>=1.5)ProbeTarget(now);
                CombatCues(o,now);
                UseSkills(now);
                if(!avoiding)Status="战斗：持续普攻 / 12345R / Alt+1、Alt+2 / 提示 E 打断 / 就绪化形";return;
            }
            if(Phase==Phase.LookAround){LookAround(o,now);return;}
            if(Phase==Phase.Loot) {
                if(now-entered>=settings.LootSeconds)Change(Phase.Search,now);
                else {
                    if(Navigate(o,now,settings.MoveToFind && (o.Loot.HasValue || now-entered<1.15),o.Loot.HasValue?Aim(o.Loot.Value.X,360):0))return;
                    Status="拾取：短距离靠近掉落";return;
                }
            }
            if(Phase==Phase.ObserveTarget){ObserveTarget(o,now);return;}
            if(Phase==Phase.Approach){Approach(o,now);return;}
            if(settings.MoveToFind && (navigation.Recovering || navigation.Avoiding)) {Navigate(o,now,false,0);return;}
            search.Resume(now);
            var searchPlan=search.Step(now,settings.SearchWalkSeconds,settings.TurnStep,o.Navigation);
            SearchPatternStage=searchPlan.Stage.ToString();
            // Complete the settled direction's target probe before an appearance-only
            // candidate can suspend this leg for longer motion observation.
            if(searchPlan.Probe)ProbeTarget(now);
            if(settings.VisualSearch && settings.MoveToFind) {
                var candidate=Candidate(o,now,false);
                if(candidate!=null && (candidate.MotionConfirmed || now>=nextObservation && searchPlan.StationaryObservation && searchPlan.ProbeSent)){Change(candidate.MotionConfirmed?Phase.Approach:Phase.ObserveTarget,now);SelectedTarget=candidate;lastUnitSeen=now;if(Phase==Phase.Approach)Approach(o,now);else ObserveTarget(o,now);return;}
            }
            bool moving=settings.MoveToFind && searchPlan.Forward;
            if(Navigate(o,now,moving,searchPlan.SteeringSpeed))return;
            StationaryObservation=searchPlan.StationaryObservation;
            Status=moving?"探索第 "+searchPlan.LegIndex+" 段：连续前行（计划 "+searchPlan.WalkSeconds.ToString("0.0")+" 秒）":searchPlan.SteeringSpeed<0?"寻找怪物：向左查看新方向":searchPlan.SteeringSpeed>0?"寻找怪物：向右查看新方向":"寻找怪物：停稳观察与索敌";
            if(healthUnknown>=0)Status+="（血条未识别）";
        }
        private void UseSkills(double now) {
            if(now-lastSkill<settings.SkillInterval)return;
            int slot=skill++%(skills.Length+2);
            if(slot<skills.Length)input.Tap(skills[slot]);
            else {
                // The modifier must be released even if sending the digit fails
                // or foreground validation stops this input in the middle.
                input.Hold(Keys.Menu,true);
                try {input.Tap(slot==skills.Length?Keys.D1:Keys.D2);}
                finally {input.Hold(Keys.Menu,false);}
            }
            lastSkill=now;SkillAttemptCount++;
        }
        private void SeekCombat(Observation o,double now) {
            if(reacquireSince<0){reacquireSince=now;ReacquireCount++;lastSeekTab=-100;}
            double t=(now-reacquireSince)%6.6;
            int direction=lastEnemyX<.48?-1:1;
            double speed=t<1.1?direction*600:t<1.7?0:t<3.9?-direction*600:t<4.5?0:t<5.6?direction*600:0;
            input.Hold(Keys.W,false);input.Hold(Keys.A,false);input.Hold(Keys.S,false);input.Hold(Keys.D,false);
            Attack(true);Steer(speed);StationaryObservation=speed==0;
            bool settled=t>=1.4 && t<1.7 || t>=4.2 && t<4.5 || t>=5.9;
            if(settled && now-lastSeekTab>.7 && ProbeTarget(now))lastSeekTab=now;
            CombatCues(o,now);UseSkills(now);
            ReacquireStage=speed==0?"停稳索回战斗目标":speed<0?"向左找回战斗目标":"向右找回战斗目标";
            SearchPatternStage=ReacquireStage;Status="目标冲出视野：保持普攻与技能，"+ReacquireStage;
        }
        private void LookAround(Observation o,double now) {
            // Nearby monsters often remain to one side after an area attack. Scan once
            // before leaving this spot; ordinary appearance candidates cannot restart it.
            var moving=Candidate(o,now,false);
            if(settings.VisualSearch && settings.MoveToFind && moving!=null && moving.MotionConfirmed) {
                Change(Phase.Approach,now);SelectedTarget=moving;lastUnitSeen=now;Approach(o,now);return;
            }
            var plan=nearby.Step(now);
            input.Hold(Keys.W,false);input.Hold(Keys.S,false);input.Hold(Keys.A,false);input.Hold(Keys.D,false);Attack(false);
            Steer(plan.Steering);StationaryObservation=plan.StationaryObservation;SearchPatternStage=plan.Stage;
            if(plan.Done){Change(Phase.Loot,now);Status="左右未发现可确认目标，准备拾取后探索";return;}
            if(plan.Probe)ProbeTarget(now);
            Status="战后查看附近："+plan.Stage;
        }
        private void Rest(Observation o,double now,bool enemy) {
            if(enemy && o.Health>=0 && o.Health<restStartHealth-.025) {
                input.Tap(Keys.Escape);Change(Phase.Combat,now);lastEnemy=now;restRetryAfter=now+5;Status="调息时受到伤害，恢复战斗";return;
            }
            if(now-entered>35){input.Tap(Keys.Escape);throw new InvalidOperationException("调息未在 35 秒内完成，请检查调息位置标定。");}
            if(Phase==Phase.RestMenu) {
                if(now-entered>.75){input.Click(settings.RestX,settings.RestY);Change(Phase.Resting,now);Status="调息回血中";}
                return;
            }
            if(Phase==Phase.Resting) {
                if(o.Health>=settings.HealUntil){if(lastHealthy<0)lastHealthy=now;}else lastHealthy=-1;
                if(lastHealthy>=0 && now-lastHealthy>.6 && now-entered>2){input.Tap(Keys.Escape);Change(Phase.RestClose,now);Status="血量恢复，关闭动作栏";}
                return;
            }
            if(now-entered>.6){Change(Phase.Search,now);Status="回血完成，继续找怪";}
        }
    }
}
