using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FloodFill.ThreeD.Audio;
using FloodFill.ThreeD.Solver;
using NaughtyAttributes;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace FloodFill.ThreeD.PowerUps
{
    [DisallowMultipleComponent]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.PowerUps", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodPowerUps3D")]
    public sealed class PowerUpController : MonoBehaviour
    {
        public PowerUpSettings settings;
        public GameManager game;
        public MobileUI ui;
        public PowerUpHighlight highlights;
        public PowerUpState State {get;private set;}
        [ShowNativeProperty] public bool ColorMergeUsedThisAttempt=>game!=null&&game.ColorMergeUsed;
        public bool IsExecuting=>State==PowerUpState.Executing;
        public bool IsMerging=>State==PowerUpState.MergeSource||State==PowerUpState.MergeDestination||State==PowerUpState.MergeConfirmation;
        public bool IsTargeting=>IsMerging||State==PowerUpState.BlastTargeting;
        public int SourceColor {get;private set;}=-1;
        public static string ColorName(int color)=>ColorNames[Mathf.Clamp(color,0,ColorNames.Length-1)];
        public bool PaletteAllowed(int color)=>!IsMerging||State!=PowerUpState.MergeConfirmation&&board!=null&&board.HasColor(color)&&Tutorial.TutorialPolicy.AllowColor(color)&&(State!=PowerUpState.MergeDestination||color!=SourceColor);
        public int TargetColor {get;private set;}=-1;
        public VoxelCell Target {get;private set;}
        public PowerUpKind? SelectedKind {get;private set;}
        public HintRecommendation CurrentHint {get;private set;}
        public event Action Changed;
        public bool TutorialAdvisory {get;private set;}
        public bool Ready=>settings!=null&&settings.enablePowerUpSystem&&game!=null&&game.CanInteract&&Time.time>=game.BoardManager.VisualsSettledAt&&(settings.allowPowerUpsInCustomGames||game.NumberedLevel>0)&&ui!=null&&ui.PowerUpGameplayVisible;
        public bool CanSelect=>!(IsExecuting&&SelectedKind==PowerUpKind.ColorMerge)&&settings!=null&&settings.enablePowerUpSystem&&game!=null&&game.CanChooseColor&&(IsExecuting||Time.time>=game.BoardManager.VisualsSettledAt)&&(settings.allowPowerUpsInCustomGames||game.NumberedLevel>0)&&ui!=null&&ui.PowerUpGameplayVisible;
        private VoxelBoardManager board;
        private OrbitCameraController cameraRig;
        private CancellationTokenSource hintCancellation;
        private Task<HintResult> hintTask;
        private long hintRevision;
        private int request;
        private HintPlan cache;
        private HintResult hintResult;
        private int hintCandidate;
        private VoxelCell representative;
        private HintView hintView;
        private bool hintPaid,freeHint,focusInterrupted,committing,lastReady;
        private float executeAfter=-1,finishAt;
        private readonly List<VoxelCell> primary=new List<VoxelCell>(),secondary=new List<VoxelCell>(),directTargets=new List<VoxelCell>(7);
        private static readonly string[] ColorNames={"green","purple","yellow","orange","blue","cyan"};
        private void Awake()
        {
            if(game==null)game=GetComponent<GameManager>();
            if(settings==null)settings=Resources.Load<PowerUpSettings>("FloodPowerUps");
            if(settings==null)settings=ScriptableObject.CreateInstance<PowerUpSettings>();
            PowerUpInventory.Configure(settings);
        }
        private void Start()
        {
            if(game==null)return;
            board=game.BoardManager;cameraRig=game.PowerUpCamera;
            if(ui==null)ui=FindAnyObjectByType<MobileUI>();
            if(highlights==null)
            {
                var root=new GameObject("PowerUpHighlights",typeof(MeshFilter),typeof(MeshRenderer),typeof(PowerUpHighlight));root.transform.SetParent(board.PowerUpBoardRoot,false);highlights=root.GetComponent<PowerUpHighlight>();
            }
            highlights.Initialize(settings.outlineMaterial);
            BindEvents();Refresh();
        }
        private void OnDestroy()
        {
            UnbindEvents();CancelActivePowerUp();
        }
        private void OnEnable()
        {
            if(!Application.isPlaying)return;
            if(game==null)game=GetComponent<GameManager>();
            if(game==null)return;board=game.BoardManager;cameraRig=game.PowerUpCamera;
            if(settings==null||board==null||cameraRig==null)return;
            PowerUpInventory.Configure(settings);if(highlights!=null)highlights.Initialize(settings.outlineMaterial);BindEvents();CancelActivePowerUp();
        }
        private void BindEvents()
        {
            UnbindEvents();if(board!=null)board.PowerUpBoardChanged+=OnBoardChanged;if(game!=null)game.UIChanged+=OnGameChanged;
            if(cameraRig!=null)cameraRig.HintFocusInterrupted+=OnManualFocusInterrupt;PowerUpInventory.Changed+=Refresh;
        }
        private void UnbindEvents()
        {
            if(board!=null)board.PowerUpBoardChanged-=OnBoardChanged;if(game!=null)game.UIChanged-=OnGameChanged;
            if(cameraRig!=null)cameraRig.HintFocusInterrupted-=OnManualFocusInterrupt;PowerUpInventory.Changed-=Refresh;
        }
        private void OnDisable(){UnbindEvents();CancelActivePowerUp();}
        public bool Available(PowerUpKind kind)=>(kind!=PowerUpKind.ColorMerge||game!=null&&!game.ColorMergeUsed)&&settings!=null&&settings.Definition(kind).enabled&&Tutorial.TutorialPolicy.AllowPower(kind)&&Tutorial.TutorialPolicy.Stock(kind)&&(kind==PowerUpKind.Undo?game!=null&&game.CanUndoLastMove:kind==PowerUpKind.ColorMerge||kind==PowerUpKind.SmartHint||game!=null&&settings.Definition(kind).moveCost<=game.CurrentMoveBudget-game.MoveCount);
        private void Trace(string text){if(settings!=null&&settings.debugLogging)Debug.Log("[Power-Ups] "+text,this);}
        private void Sound(AudioClip clip)=>AudioManager.Instance?.PlayPowerUpClip(clip);
        private void Refresh(){Changed?.Invoke();}
        private void Message(string text){ui?.SetPowerUpInstruction(text);}
        public bool TryUndo()
        {
            Tutorial.TutorialPolicy.Activity();if(!Tutorial.TutorialPolicy.AllowPower(PowerUpKind.Undo))return false;
            if(game!=null&&CanSelect&&!Tutorial.TutorialPolicy.Free(PowerUpKind.Undo)&&!settings.Unlimited&&PowerUpInventory.Quantity(PowerUpKind.Undo)==0){ui?.OpenEconomyReplenishment(3);return false;}
            if(game==null||!game.UndoLastMove())return false;
            Sound(settings.Definition(PowerUpKind.Undo).activationSound);Refresh();return true;
        }
        [Button("Use Undo")] public void UseUndo(){if(Application.isPlaying)TryUndo();}
        public void Select(PowerUpKind kind)
        {
            Tutorial.TutorialPolicy.Activity();if(!Tutorial.TutorialPolicy.AllowPower(kind))return;
            if(kind==PowerUpKind.Undo){TryUndo();return;}
            if(kind==PowerUpKind.ColorMerge&&game!=null&&game.ColorMergeUsed){Message("Color Merge has already been used this attempt.");Sound(settings.unavailableSound);return;}
            if(CanSelect&&!Tutorial.TutorialPolicy.Free(kind)&&!settings.Unlimited&&PowerUpInventory.Quantity(kind)==0){ui?.OpenEconomyReplenishment((int)kind);return;}
            if(SelectedKind==kind){CancelActivePowerUp();return;}
            if(!CanSelect||!Available(kind)){Sound(settings.unavailableSound);return;}
            CancelActivePowerUp();SelectedKind=kind;TargetColor=-1;SourceColor=-1;Trace("Selected "+kind);
            if(kind==PowerUpKind.SmartHint){BeginHint(false);return;}
            State=kind==PowerUpKind.ColorMerge?PowerUpState.MergeSource:PowerUpState.BlastTargeting;
            game.RefreshPowerUpUI();Sound(settings.selectionSound);Message(kind==PowerUpKind.ColorMerge?"Select the color you want to replace.":"Select a block and a blast color.");Refresh();
        }
        public bool HandlePalette(int color)
        {
            if(!IsTargeting)return false;
            if(Goals.SecondaryGoalsUI.ConsumedPointerThisFrame)return true;
            if(!Ready||color<0||color>=game.PowerUpColorCount)return true;
            if(IsMerging)
            {
                if(!PaletteAllowed(color)){Sound(settings.invalidActionSound);return true;}
                if(State==PowerUpState.MergeSource)
                {
                    SourceColor=color;State=PowerUpState.MergeDestination;Message("Select the color you want to merge into.");
                    Tutorial.TutorialPolicy.Owner?.MergeSelection(false);
                }
                else if(State==PowerUpState.MergeDestination)
                {
                    TargetColor=color;game.SelectPowerUpColor(color);State=PowerUpState.MergeConfirmation;
                    Tutorial.TutorialPolicy.Owner?.MergeSelection(true);
                    ui?.OpenColorMergeConfirmation(SourceColor,TargetColor);
                }
                ui?.SetMergePaletteSelection(SourceColor,TargetColor);game.RefreshPowerUpUI();Refresh();return true;
            }
            TargetColor=color;game.SelectPowerUpColor(color);Refresh();
            if(Target!=null)ExecuteTarget();return true;
        }
        public bool HandleCube(VoxelCell cell)
        {
            if(!IsTargeting)return false;
            if(IsMerging)return true;
            if(Goals.SecondaryGoalsUI.ConsumedPointerThisFrame)return true;
            if(!Ready||!board.IsValidPowerTarget(cell)){Sound(settings.invalidActionSound);return true;}
            Target=cell;primary.Clear();secondary.Clear();primary.Add(cell);
            board.GetPowerTargets(cell,State==PowerUpState.BlastTargeting,directTargets);
            for(int i=1;i<directTargets.Count;i++)secondary.Add(directTargets[i]);
            var def=settings.Definition(SelectedKind.Value);var tint=def.highlightColor;tint.a*=def.highlightIntensity;
            highlights.Show(board,primary,tint,secondary,settings.neighborHighlightColor,settings.highlightPulseSpeed);
            if(TargetColor>=0)ExecuteTarget();return true;
        }
        public bool ConfirmMerge()
        {
            if(committing||State!=PowerUpState.MergeConfirmation)return false;
            ui?.CloseColorMergeConfirmation();
            if(!Ready||!Available(PowerUpKind.ColorMerge)){CancelActivePowerUp();return false;}
            bool success;committing=true;cache=null;
            try{success=game.CommitColorMerge(SourceColor,TargetColor,settings);}finally{committing=false;}
            if(!success){CancelActivePowerUp();Message("The merge could not be completed. No Color Merge was used.");return false;}
            ui?.CloseColorMergeConfirmation();ui?.SetMergePaletteSelection(-1,-1);SourceColor=TargetColor=-1;
            State=PowerUpState.Executing;finishAt=Time.time+board.LastRecolorAnimationDuration;
            Sound(settings.colorMerge.activationSound);Message("Color Merge");game.RefreshPowerUpUI();Refresh();return true;
        }
        private void ExecuteTarget()
        {
            if(!Ready||!SelectedKind.HasValue)return;
            var kind=SelectedKind.Value;bool success;
            committing=true;cache=null;
            try{success=game.CommitPowerUpRecolor(kind,Target,TargetColor,settings);}
            finally{committing=false;}
            if(!success){Sound(settings.invalidActionSound);Message(string.IsNullOrEmpty(PowerUpInventory.LastError)?"Choose a different color or a valid target.":PowerUpInventory.LastError);Refresh();return;}
            Trace("Committed "+kind+" at board revision "+board.PowerUpRevision);Sound(settings.Definition(kind).activationSound);ui?.SetPowerUpPaletteHint(-1);
            Target=null;TargetColor=-1;State=PowerUpState.Executing;finishAt=Time.time+board.LastRecolorAnimationDuration;
            Message("Color Blast");game.RefreshPowerUpUI();Refresh();
        }
        private void OnBoardChanged()
        {
            if(committing)return;
            CancelActivePowerUp();
        }
        private void OnGameChanged()
        {
            if(!committing&&!IsExecuting&&!game.CanInteract&&!(State==PowerUpState.MergeConfirmation&&ui!=null&&ui.ColorMergeConfirmationHoldingPause))CancelActivePowerUp();
            Refresh();
        }
        private void OnManualFocusInterrupt(){focusInterrupted=true;executeAfter=-1;}
        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if(Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame&&State!=PowerUpState.Idle)CancelActivePowerUp();
#endif
            if(board==null)return;
            bool ready=Ready;if(lastReady!=ready){lastReady=ready;Refresh();}
            if(IsExecuting&&(SelectedKind==PowerUpKind.ColorMerge?!board.MergeVisualsPending&&Time.time>=board.VisualsSettledAt:Time.time>=finishAt)){highlights.Clear();State=PowerUpState.Idle;SelectedKind=null;ui?.RestorePowerUpInstruction();game.RefreshPowerUpUI();Refresh();}
            if(hintTask!=null&&hintTask.IsCompleted)ReceiveHint();
            if(State==PowerUpState.FocusingHint&&!cameraRig.IsHintFocusMoving)RevealHint();
            if(State==PowerUpState.HintDisplayed&&!hintPaid&&!freeHint&&cameraRig.IsHintSelectable(representative))PayForHint();
            if(executeAfter>=0&&Time.unscaledTime>=executeAfter)
            {
                executeAfter=-1;
                if(State==PowerUpState.HintDisplayed&&hintRevision==board.PowerUpRevision&&Ready&&cameraRig.IsHintSelectable(representative))
                {var cell=representative;int color=CurrentHint.color;CancelActivePowerUp();game.ExecuteHintMove(cell,color);}
            }
        }
        public void ShowTutorialGuidance()
        {
            if(!Tutorial.TutorialPolicy.Active||!Ready||State!=PowerUpState.Idle)return;
            BeginHint(false,true);
        }
        private void BeginHint(bool development,bool advisory=false)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(development)game.MarkAchievementAttemptIneligible("Free development hint preview");
#endif
            if(!Ready||!board.TryCreateSolverSnapshot(out var snapshot))return;
            TutorialAdvisory=advisory;freeHint=development||advisory;SelectedKind=PowerUpKind.SmartHint;State=PowerUpState.Calculating;hintRevision=board.PowerUpRevision;
            var captured=new int[board.CapturedCells.Count];for(int i=0;i<captured.Length;i++)captured[i]=board.LogicalIndex(board.CapturedCells[i]);
            int target=Mathf.Clamp(settings.calculationTimeBudgetMs,50,settings.maximumSearchBudgetMs);
            if(settings.enableExtendedSearch)target=settings.maximumSearchBudgetMs;
            int maximum=Mathf.Max(target,settings.maximumSearchBudgetMs);
            var options=new MoveSolverSettings {greedySearchTimeBudgetMs=Mathf.Max(10,target*2/5),beamSearchTimeBudgetMs=Mathf.Max(10,target/2),runtimeExactSearchTimeBudgetMs=Mathf.Max(5,target/10),exactMaxExpandedStates=settings.maximumSearchStates,maximumSearchMemoryMegabytes=settings.searchMemoryMegabytes};
            hintCancellation=new CancellationTokenSource();var userToken=hintCancellation.Token;var existing=cache;request++;
            hintTask=Task.Run(()=>
            {
                using(var bounded=CancellationTokenSource.CreateLinkedTokenSource(userToken))
                {
                    bounded.CancelAfter(maximum);
                    try{return HintService.Calculate(snapshot,captured,options,existing,bounded.Token);}
                    catch(OperationCanceledException){if(userToken.IsCancellationRequested)return null;return HintService.LegalFallback(snapshot,captured,userToken);}
                }
            });
            Sound(settings.hintActivationSound!=null?settings.hintActivationSound:settings.smartHint.activationSound);
            Message("Calculating a best-known move…");Refresh();
        }
        private void ReceiveHint()
        {
            var task=hintTask;hintTask=null;bool cancelled=hintCancellation==null||hintCancellation.IsCancellationRequested;
            hintCancellation?.Dispose();hintCancellation=null;
            if(cancelled||State!=PowerUpState.Calculating||hintRevision!=board.PowerUpRevision||!Ready)return;
            if(task.IsFaulted||task.IsCanceled||task.Result==null){CancelActivePowerUp();Message("No useful hint was found. No hint was used.");return;}
            hintResult=task.Result;hintCandidate=0;
            if(!PrepareHintView()){CancelActivePowerUp();Message("No selectable hint was found. No hint was used.");}
        }
        private bool PrepareHintView()
        {
            while(hintResult!=null&&hintCandidate<hintResult.recommendations.Count)
            {
                var candidate=hintResult.recommendations[hintCandidate++];
                if(Tutorial.TutorialPolicy.Owner!=null&&Tutorial.TutorialPolicy.Owner.Demonstration(PowerUpKind.SmartHint)&&(!candidate.winningContinuation||candidate.solutionLength>game.CurrentMoveBudget-game.MoveCount))continue;
                primary.Clear();secondary.Clear();
                foreach(int logical in candidate.primary){var c=board.CellAtLogical(logical);if(c!=null)primary.Add(c);}
                if(!cameraRig.TryFindHintView(board,primary,settings,out hintView))continue;
                CurrentHint=candidate;representative=hintView.representative;hintPaid=false;focusInterrupted=false;
                if(settings.previewConnectedNeighboringRegions)foreach(int logical in candidate.merging){var c=board.CellAtLogical(logical);if(c!=null)secondary.Add(c);}
                Color tint=settings.regionHighlightColor;tint.a*=settings.regionHighlightIntensity;Color merge=board.PaletteColor(candidate.color);merge.a=.35f;
                highlights.Show(board,primary,tint,secondary,merge,settings.highlightPulseSpeed);
                ui?.SetPowerUpPaletteHint(settings.highlightRecommendedPaletteColor?candidate.color:-1);
                State=PowerUpState.FocusingHint;Message("Revealing the recommended region…");cameraRig.FocusHint(hintView,settings);Refresh();return true;
            }
            return false;
        }
        private void RevealHint()
        {
            if(hintRevision!=board.PowerUpRevision||!Ready){CancelActivePowerUp();return;}
            if(!cameraRig.IsHintSelectable(representative)&&!focusInterrupted)
            {if(!PrepareHintView()){CancelActivePowerUp();Message("The recommended cube could not be revealed. No hint was used.");}return;}
            State=PowerUpState.HintDisplayed;
            string color=ColorNames[Mathf.Clamp(CurrentHint.color,0,ColorNames.Length-1)];
            string route=CurrentHint.winningContinuation?$" Best-known finish: {CurrentHint.solutionLength} moves; {Mathf.Max(0,game.CurrentMoveBudget-game.MoveCount)} left.":" Legal progress hint; a winning continuation was not verified.";
            Message($"Change the highlighted region to {color}. {CurrentHint.expectedCaptured} connected (+{CurrentHint.expectedNew} new)."+route);
            if(cameraRig.IsHintSelectable(representative))PayForHint();Refresh();
        }
        private void PayForHint()
        {
            if(hintPaid)return;
            if(!freeHint&&!game.CommitHintUse(settings)){CancelActivePowerUp();Message("The hint could not be saved. No hint was used.");return;}
            Trace("Displayed hint: "+CurrentHint.expectedCaptured+" connected; validated continuation="+CurrentHint.winningContinuation);hintPaid=true;cache=CurrentHint.plan;Sound(settings.hintRevealedSound);
            if(!freeHint&&!Tutorial.TutorialPolicy.Active&&settings.autoExecuteRecommendedMove&&!focusInterrupted)executeAfter=Time.unscaledTime+settings.automaticExecutionPreviewDuration;
            Refresh();
        }
        [Button("Cancel Active Power-Up")]
        public void CancelActivePowerUp()
        {
            bool active=State!=PowerUpState.Idle;bool executing=IsExecuting;bool merging=IsMerging;request++;
            hintCancellation?.Cancel();hintCancellation?.Dispose();hintCancellation=null;
            // Observe faults of an obsolete worker without keeping it attached to the UI.
            if(hintTask!=null){var obsolete=hintTask;_ = obsolete.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);hintTask=null;}
            if(IsExecuting&&SelectedKind==PowerUpKind.ColorMerge&&board!=null)board.ResetPowerVisuals();
            if(IsExecuting&&board!=null)foreach(var cell in directTargets)if(board.IsValidPowerTarget(cell))cell.SetColor(cell.ColorIndex,board.PaletteColor(cell.ColorIndex));
            State=PowerUpState.Idle;SelectedKind=null;Target=null;TargetColor=-1;SourceColor=-1;ui?.CloseColorMergeConfirmation();CurrentHint=null;representative=null;hintResult=null;executeAfter=-1;hintPaid=false;freeHint=false;TutorialAdvisory=false;
            if(cameraRig!=null)cameraRig.CancelHintFocus();highlights?.Clear();ui?.SetPowerUpPaletteHint(-1);ui?.RestorePowerUpInstruction();
            if(executing&&board!=null)board.FinishPowerVisuals();
            if(active&&game!=null&&ui!=null&&ui.PowerUpGameplayVisible)game.RefreshPowerUpUI();
            if(merging&&!committing)Tutorial.TutorialPolicy.Owner?.MergeCancelled();
            if(active&&settings!=null)Sound(settings.cancellationSound);Refresh();
        }
        [Button("Add Color Merge")] public void AddColorMerge(){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Achievements.AchievementService.MarkDevelopment("Development inventory operation");
#endif
if(Application.isPlaying)PowerUpInventory.Add(PowerUpKind.ColorMerge,1);}
        [Button("Add Smart Hint")] public void AddSmartHint(){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Achievements.AchievementService.MarkDevelopment("Development inventory operation");
#endif
if(Application.isPlaying)PowerUpInventory.Add(PowerUpKind.SmartHint,1);}
        [Button("Add Color Blast")] public void AddColorBlast(){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Achievements.AchievementService.MarkDevelopment("Development inventory operation");
#endif
if(Application.isPlaying)PowerUpInventory.Add(PowerUpKind.ColorBlast,1);}
        [Button("Add Undo")] public void AddUndo(){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Achievements.AchievementService.MarkDevelopment("Development inventory operation");
#endif
if(Application.isPlaying)PowerUpInventory.Add(PowerUpKind.Undo,1);}
        [Button("Refill All Power-Ups")] public void RefillAll(){RefillStartingPowerUps();}
        public bool RefillStartingPowerUps()
        {
            if(!Application.isPlaying||settings==null)return false;
            game?.MarkDevelopmentEconomy();
            bool saved=true;
            for(int i=0;i<PowerUpSettings.KindCount;i++)
            {
                var kind=(PowerUpKind)i;
                int target=Mathf.Max(0,settings.Definition(kind).startingQuantity);
                saved&=PowerUpInventory.Add(kind,target-PowerUpInventory.Quantity(kind));
            }
            if(saved&&game!=null)saved=game.ResetDevelopmentColorMergeUse();
            game?.RefreshPowerUpUI();Refresh();return saved;
        }
        [Button("Clear Power-Up Inventory")] public void ClearInventory(){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Achievements.AchievementService.MarkDevelopment("Development inventory operation");
#endif
if(!Application.isPlaying)return;for(int i=0;i<PowerUpSettings.KindCount;i++){var k=(PowerUpKind)i;PowerUpInventory.Add(k,-PowerUpInventory.Quantity(k));}}
        [Button("Calculate Smart Hint")] public void CalculateHintPreview(){if(Application.isPlaying&&Ready){CancelActivePowerUp();BeginHint(true);}}
        [Button("Preview Smart Hint Camera")] public void PreviewHintCamera(){if(Application.isPlaying&&CurrentHint!=null&&cameraRig.TryFindHintView(board,primary,settings,out var view))cameraRig.FocusHint(view,settings);}
        [Button("Preview Color Merge")] public void PreviewMerge(){Preview(false);}
        [Button("Preview Color Blast")] public void PreviewBlast(){Preview(true);}
        private void Preview(bool blast){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            game?.MarkAchievementAttemptIneligible("Development visual preview");
#endif
if(!Application.isPlaying||!Ready)return;CancelActivePowerUp();board.PreviewPowerVisual(board.StartingVoxel,blast,settings);}
        [Button("Reload Power-Up Settings")]
        public void ReloadSettings(){if(!Application.isPlaying)return;CancelActivePowerUp();PowerUpInventory.Configure(settings);highlights?.Initialize(settings.outlineMaterial);Refresh();}
        [Button("Reset Visual States")]
        public void ResetVisualStates(){if(!Application.isPlaying)return;CancelActivePowerUp();board?.ResetPowerVisuals();}
    }
}
