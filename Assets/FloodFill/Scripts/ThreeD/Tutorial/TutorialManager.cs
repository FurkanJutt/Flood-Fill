using System;
using System.Collections;
using System.Collections.Generic;
using FloodFill.ThreeD.Goals;
using FloodFill.ThreeD.PowerUps;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace FloodFill.ThreeD.Tutorial
{
    /// <summary>Owns lessons only. All board actions still go through GameManager and its journal.</summary>
    public sealed class TutorialManager:MonoBehaviour
    {
        public static TutorialManager Instance {get;internal set;}
        public TutorialConfiguration configuration;
        private TutorialConfiguration activeConfiguration;
        private TutorialConfiguration Config=>activeConfiguration!=null?activeConfiguration:configuration;
        public TutorialLesson CurrentLesson=>Config.Lesson(State.level);
        private void SelectDefinitionVersion(int version)
        {activeConfiguration=version==1?Resources.Load<TutorialConfiguration>("FloodTutorialLegacy"):version==2?Resources.Load<TutorialConfiguration>("FloodTutorialV2"):version==3?Resources.Load<TutorialConfiguration>("FloodTutorialV3"):null;}
        public TutorialPresenter presenter;
        public GameManager game;
        public MobileUI ui;
        public TutorialState State=>game!=null?game.TutorialState:null;
        public bool Active=>State!=null&&(State.context==TutorialContext.Onboarding||State.context==TutorialContext.Practice);
        public bool Reading=>Active&&(State.step=="objective"||State.step=="intro"||State.step=="moves"||State.step=="time"||State.step=="score"||State.step=="coverage"||State.step=="solver-info");
        private float withoutProgress, idle, cooldown, struggle, gestureAmount, presentationUntil;
        public bool PresentationActive=>Active&&(game.BoardManager.MergeVisualsPending||Time.time<Mathf.Max(presentationUntil,game.BoardManager.VisualsSettledAt));
        private bool routed, ready, refreshing, recovery;
        private string displayed, focusStep, focusAttempt;
        private int focusTarget=-1, independentPromptFrame=-1;
        private readonly List<VoxelCell> region=new List<VoxelCell>();
        private Coroutine startup;
        private void Awake(){Instance=this;}
        private void Start(){startup=StartCoroutine(Route());}
        private IEnumerator Route()
        {
            if(game==null)game=FindAnyObjectByType<GameManager>();if(ui==null)ui=GetComponentInParent<MobileUI>();
            while(game==null||!game.IsReady||ui==null||!ui.IsBuilt)yield return null;
            yield return FloodFill.CloudSave.CloudSaveService.WaitForStartupDiscovery();
            var profile=TutorialStartup.Profile;
            if(profile==null)
            {
                profile=new TutorialProfile{completed=TutorialStartup.ExistingProfile,migrated=TutorialStartup.ExistingProfile};
                if(!TutorialStartup.Store(profile)){routed=true;yield break;} // Damaged stores follow existing recovery UI.
            }
            routed=true;
            if(profile.completed){game.TutorialState=null;yield break;}
            if(profile.curriculumVersion<3)
            {
                profile.pendingMergeLesson=profile.nextLevel>=5;profile.pendingBlastLesson=profile.nextLevel==3||profile.nextLevel==4;profile.curriculumVersion=3;
                if(!TutorialStartup.Store(profile))yield break;
            }
            bool loaded=SessionPersistence.TryLoad(out var saved);
            if(!loaded&&System.IO.File.Exists(SessionPersistence.SavePath))
            {Recovery("The tutorial save could not be read. Your files will be preserved. Restart this lesson?");yield break;}
            if(loaded&&saved.tutorial?.context==TutorialContext.Onboarding)
            {
                if(saved.tutorial.curriculumVersion<3&&saved.tutorial.level==4&&(saved.tutorial.consumedMask&(1<<(int)PowerUpKind.ColorBlast))!=0)
                {profile.pendingBlastLesson=false;TutorialStartup.Store(profile);}
                if(saved.tutorial.curriculumVersion<3&&(saved.tutorial.level==2||saved.tutorial.level==4))
                {
                    string backup=SessionPersistence.SavePath+".pre-color-merge.bak";
                    if(!System.IO.File.Exists(backup))System.IO.File.Copy(SessionPersistence.SavePath,backup);
                    Debug.Log("Color Merge migration: restarting only the incompatible power-up lesson; original checkpoint archived at "+backup);
                    if(saved.tutorial.level==4&&profile.pendingBlastLesson){profile.returnAfterBlast=4;TutorialStartup.Store(profile);Launch(2,TutorialContext.Onboarding);}
                    else Launch(saved.tutorial.level,TutorialContext.Onboarding);yield break;
                }
                if(saved.tutorial.level==4&&(saved.tutorial.step=="merge-destination"||saved.tutorial.step=="merge-confirm"))
                {saved.tutorial.step="merge-source";SessionPersistence.Save(saved);} // Color selection is transient; never resume a half-selected pair.
                game.TutorialState=saved.tutorial;SelectDefinitionVersion(saved.tutorial.definitionVersion);
                if(!ValidCheckpoint(saved))
                {Recovery("This tutorial version needs recovery. Your files will be preserved. Restart this lesson?");yield break;}
                if(saved.gameState==(int)GameManager.GameState.Playing && game.ContinueSavedGame())
                // Continue begins an asynchronous loading presentation. Update restores guidance
                // once the board and HUD are visible, rather than caching a hidden instruction.
                {ui.EnterTutorialHUD();ready=false;displayed=null;yield break;}
                if(saved.gameState==(int)GameManager.GameState.Won)
                {if(TryAdvanceCatchUp(saved.tutorial.level))yield break;int next=saved.tutorial.level+1;if(next>6){Finish();yield break;}Launch(next,TutorialContext.Onboarding);yield break;}
                if(saved.gameState==(int)GameManager.GameState.Lost){Launch(saved.tutorial.level,TutorialContext.Onboarding);yield break;}
            }
            Launch(Mathf.Clamp(profile.nextLevel,1,6),TutorialContext.Onboarding);
        }
        private bool ValidCheckpoint(SessionSaveData saved)
        {
            var state=saved.tutorial;
            if(state==null||state.version!=1||state.definitionVersion!=Config.definitionVersion||state.level<1||state.level>6||state.level!=saved.numberedLevel||saved.numberedMode!=0||saved.difficulty!=0||saved.board?.voxels?.Length!=56||string.IsNullOrEmpty(state.attemptId)||state.consumedMask<0||state.consumedMask>15)return false;
            string steps=state.level==1?";objective;choose;recolor;merge;moves;time;score;coverage;orbit;pan;zoom;reset-view;independent;":state.level==4?";intro;merge-source;merge-destination;merge-confirm;independent;":state.level==3?";intro;hint;hint-follow;independent;":state.level==5?";intro;undo-move;undo;undo-wait;independent;":state.level==6?";intro;solver-info;independent;":";intro;power;independent;";
            if(string.IsNullOrEmpty(state.step)||!steps.Contains(";"+state.step+";"))return false;
            if(state.step=="hint-follow"&&(!state.hintPresented||state.hintColor<0||state.hintColor>=game.PowerUpColorCount||state.hintTargets==null||state.hintTargets.Length==0||(state.consumedMask&2)==0))return false;
            if(state.step=="independent"&&state.level>=2&&state.level<=5&&(state.consumedMask&(1<<(int)TutorialPolicy.PowerForLesson(state.level)))==0)return false;
            return true;
        }
        private void Recovery(string message)
        {
            recovery=true;game.TutorialState=new TutorialState{context=TutorialContext.Onboarding,level=TutorialStartup.Profile?.nextLevel??1,step="recovery"};
            game.HoldTutorialRecovery();ui.EnterTutorialHUD();presenter.Show(message,true,null,false);presenter.acknowledge.GetComponentInChildren<TMP_Text>().text="RESTART LESSON";
        }
        public void Launch(int level,TutorialContext context)
        {
            if(context==TutorialContext.Practice&&Active&&State.context==TutorialContext.Onboarding)return;
            if(context==TutorialContext.Onboarding)
            {
                var p=TutorialStartup.Profile??new TutorialProfile();p.nextLevel=level;p.pendingTransition="launch:"+level;
                if(!TutorialStartup.Store(p))return;
            }
            activeConfiguration=null;
            // New lessons use the current curriculum; old compatible checkpoints select their own configuration on resume.
            ready=false;displayed=null;withoutProgress=idle=struggle=cooldown=0;
            game.TutorialState=new TutorialState{context=context,level=level,curriculumVersion=3,definitionVersion=Config.definitionVersion,attemptId=Guid.NewGuid().ToString("N"),introducedMask=TutorialPolicy.IntroducedMask(level),step=level==1?"objective":"intro"};
            game.StartTutorialLevel(level,game.TutorialState);ui.EnterTutorialHUD();
        }
        public NumberedLevelDefinition Definition()=>Config.Definition(State.level,game.TutorialPalette);
        public void PrepareRestart()
        {
            if(!Active)return;
            int level=State.level;var context=State.context;
            if(level==6)activeConfiguration=null; // A deliberate restart uses the current final lesson.
            game.TutorialState=new TutorialState{context=context,level=level,curriculumVersion=3,definitionVersion=Config.definitionVersion,attemptId=Guid.NewGuid().ToString("N"),introducedMask=TutorialPolicy.IntroducedMask(level),step=level==1?"objective":"intro"};
            ready=false;displayed=null;withoutProgress=idle=struggle=0;game.TutorialReading=true;
            if(context==TutorialContext.Practice)State.practiceStock=new[]{PowerUpInventory.Quantity(PowerUpKind.ColorMerge),PowerUpInventory.Quantity(PowerUpKind.SmartHint),PowerUpInventory.Quantity(PowerUpKind.ColorBlast),PowerUpInventory.Quantity(PowerUpKind.Undo)};
        }
        public bool Demonstration(PowerUpKind kind)
        {
            if(!Active||(State.consumedMask&(1<<(int)kind))!=0)return false;
            return State.level==TutorialPolicy.LessonFor(kind) && (State.step=="power"||State.step=="hint"||State.step=="undo"||State.step.StartsWith("merge-"));
        }
        public void MergeSelection(bool destinationSelected)
        {
            if(Active&&State.level==4&&State.step.StartsWith("merge-"))Advance(destinationSelected?"merge-confirm":"merge-destination");
        }
        public void MergeCancelled()
        {
            if(Active&&State.level==4&&State.step.StartsWith("merge-"))Advance("merge-source");
        }
        public void PracticeUse(PowerUpKind kind)
        {if(State?.context==TutorialContext.Practice&&!Demonstration(kind)&&State.practiceStock?.Length==4)State.practiceStock[(int)kind]=Math.Max(0,State.practiceStock[(int)kind]-1);}
        public bool AllowsPower(PowerUpKind kind)=>State.step=="independent"||Demonstration(kind);
        public bool AllowsColor(int color)
        {
            if(!Active||State.step=="independent")return true;
            if(State.step=="choose"||State.step=="recolor"||State.step=="undo-move")return color==Config.Lesson(State.level).color;
            if(State.step=="merge-source")return color==CurrentLesson.color;
            if(State.step=="merge-destination"||State.step=="merge-confirm")return color==CurrentLesson.mergeColor;
            if(State.step=="merge")return color==CurrentLesson.mergeColor;
            if(State.step=="power")return color==Config.Lesson(State.level).color;
            if(State.step=="hint-follow")return color==State.hintColor;
            return false;
        }
        public bool AllowsTarget(VoxelCell cell)
        {
            if(cell==null)return false;
            if(State.step=="independent")return true;
            int logical=game.BoardManager.LogicalIndex(cell);
            if(State.step=="hint-follow")return State.hintTargets!=null&&Array.IndexOf(State.hintTargets,logical)>=0;
            return (State.step=="recolor"||State.step=="merge"||State.step=="undo-move"||State.step=="power")&&logical==Config.Lesson(State.level).target;
        }
        public void Activity(bool refresh=false)
        {
            if(!Active)return;idle=0;if(refresh)displayed=null;
            if(State.step=="independent")
            {
                presenter.Hide();
                if(!State.independentPromptDismissed){State.independentPromptDismissed=true;game.CheckpointTutorial();}
                if(game.PowerUps!=null&&game.PowerUps.TutorialAdvisory&&!(State.level==6&&game.PowerUps.State==PowerUpState.HintDisplayed))game.PowerUps.CancelActivePowerUp();
            }
        }
        public void ColorSelected(int color)
        {if(Active&&State.step=="choose"&&color==Config.Lesson(State.level).color)Advance("recolor");}
        public void ActionCommitted(int kind,VoxelCell target,int color)
        {
            if(!Active)return;withoutProgress=0;
            if(State.step!="independent")presentationUntil=game.BoardManager.VisualsSettledAt;
            if(kind>=0&&Demonstration((PowerUpKind)kind))
            {
                State.consumedMask|=1<<kind;
                Advance(kind==3?"undo-wait":"independent",false);return;
            }
            if(kind!=-1){PracticeUse((PowerUpKind)kind);return;}
            if(State.step=="recolor")Advance("merge",false);
            else if(State.step=="merge")Advance("moves",false);
            else if(State.step=="undo-move")Advance("undo",false);
            else if(State.step=="hint-follow"&&color==State.hintColor&&State.hintTargets!=null&&Array.IndexOf(State.hintTargets,game.BoardManager.LogicalIndex(target))>=0)Advance("independent",false);
        }
        public void HintPresented(HintRecommendation hint)
        {
            if(!Active||State.step!="hint")return;
            State.hintPresented=true;State.hintColor=hint.color;State.hintTargets=(int[])hint.primary.Clone();State.consumedMask|=1<<1;
            Advance("hint-follow",false);
        }
        public void Gesture(string gesture,float amount=20)
        {
            if(!Active)return;Activity();if(State.step!=gesture)return;
            gestureAmount+=amount;if(gestureAmount<(gesture=="zoom"?.2f:35))return;gestureAmount=0;
            Advance(gesture=="orbit"?"pan":gesture=="pan"?"zoom":"reset-view");
        }
        public void CameraViewResetCompleted()
        {
            if(!Active||State.step!="reset-view")return;
            Activity();Advance("independent");
        }
        public void Acknowledge()
        {
            if(!Active)return;
            if(recovery)
            {
                try
                {
                    string suffix=".tutorial-recovery-"+DateTime.UtcNow.Ticks+".bak";
                    foreach(string file in new[]{SessionPersistence.SavePath,SessionPersistence.SavePath+".bak"})if(System.IO.File.Exists(file))System.IO.File.Move(file,file+suffix);
                    recovery=false;presenter.acknowledge.GetComponentInChildren<TMP_Text>().text="CONTINUE";Launch(State.level,TutorialContext.Onboarding);
                }
                catch(Exception e){presenter.Show("The save could not be archived: "+e.Message,true,null,false);}
                return;
            }
            Activity();
            switch(State.step)
            {
                case "objective":Advance("choose");break;
                case "intro":Advance(State.level==3?"hint":State.level==5?"undo-move":State.level==6?"solver-info":State.level==4?"merge-source":"power");break;
                case "moves":Advance("time");break;
                case "time":Advance("score");break;
                case "score":Advance("coverage");break;
                case "coverage":Advance("orbit");break;
                case "solver-info":Advance("independent");break;
            }
        }
        private void Advance(string next,bool save=true)
        {
            next=configuration.Next(State.level,State.step,next);
            State.completedSteps+=State.step+";";State.step=next;idle=0;displayed=null;
            game.TutorialReading=Reading;
            if(save)game.CheckpointTutorial();
        }
        public void Outcome(bool won)
        {
            if(!Active)return;game.TutorialReading=false;presenter.Hide();
            State.pendingTransition=won?State.level==6?"complete":"launch:"+(State.level+1):"restart:"+State.level;
        }
        public bool ResultAction()
        {
            if(!Active)return false;
            if(game.State!=GameManager.GameState.Won){ui.RestartTutorial();return true;}
            if(State.context==TutorialContext.Onboarding&&TryAdvanceCatchUp(State.level))return true;
            if(State.level<6)Launch(State.level+1,State.context);
            else if(State.context==TutorialContext.Practice)ExitPractice();else Finish(true);return true;
        }
        private bool TryAdvanceCatchUp(int completedLevel)
        {
            var profile=TutorialStartup.Profile;if(profile==null)return false;
            int next;
            if(completedLevel==2&&profile.pendingBlastLesson)
            {next=profile.returnAfterBlast>0?profile.returnAfterBlast:3;profile.pendingBlastLesson=false;profile.returnAfterBlast=0;}
            else if(completedLevel==3&&profile.pendingBlastLesson){profile.returnAfterBlast=4;next=2;}
            else if(completedLevel==4&&profile.pendingMergeLesson)
            {next=profile.returnAfterMerge>0?profile.returnAfterMerge:6;profile.pendingMergeLesson=false;profile.returnAfterMerge=0;}
            else if(completedLevel>=5&&profile.pendingMergeLesson){profile.returnAfterMerge=6;next=4;}
            else return false;
            if(TutorialStartup.Store(profile))Launch(next,TutorialContext.Onboarding);
            return true;
        }
        private bool CompleteOnboarding()
        {
            if(TutorialStartup.Profile?.pendingMergeLesson==true)
            {var p=TutorialStartup.Profile;p.returnAfterMerge=6;TutorialStartup.Store(p);Launch(4,TutorialContext.Onboarding);return false;}
            if(!TutorialStartup.CompleteWithSolverReward())return false;
            game.TutorialState=null;Release();return true;
        }
        private void Finish(bool startNextLevel=false)
        {
            if(!CompleteOnboarding())return;
            if(startNextLevel)ui.StartSelectedLevel(0,0,7);else ui.TutorialReturn(false);
        }
        public void ExitPractice()
        {
            if(!Active||State.context!=TutorialContext.Practice)return;
            game.PowerUps?.CancelActivePowerUp();Release();ui.TutorialReturn(true);game.TutorialState=null;game.RefreshPowerUpUI();
        }
        private void Release(){game.TutorialReading=false;presenter.Hide();displayed=null;game.RefreshPowerUpUI();}
        private void Update()
        {
            if(!routed||!Active||recovery)return;
            // The last onboarding win is a normal result screen, including all navigation.
            if(State.context==TutorialContext.Onboarding&&State.level==6&&game.State==GameManager.GameState.Won&&game.IsResultReady)
            {CompleteOnboarding();return;}
            bool playable=game.State==GameManager.GameState.Playing&&!game.IsLoading&&!game.BoardManager.IsStartAnimationPlaying;
            if(!playable){if(presenter.panel.activeSelf)presenter.Hide();displayed=null;return;}
            if(!ui.PowerUpGameplayVisible||game.IsGamePaused)
            {presenter.Hide();displayed=null;idle=0;return;}
            if(!ready){ready=true;game.CheckpointTutorial();}
            if(State.step=="undo-wait"&&!game.IsUndoing)Advance("independent");
            if(State.step=="independent"&&displayed=="independent"&&Time.frameCount>independentPromptFrame&&PointerPressed())Activity();
            Refresh();
            bool externalExclusion=!Application.isFocused&&!Application.isBatchMode||Reading||game.IsUndoing||Time.time<game.BoardManager.VisualsSettledAt||ui.TutorialSolverBusy||game.EconomyAttempt?.development==true||game.GoalsPanelOpen;
            if(externalExclusion&&game.PowerUps.TutorialAdvisory)game.PowerUps.CancelActivePowerUp();
            bool excluded=externalExclusion||game.PowerUps.State!=PowerUpState.Idle;
            if(excluded){idle=0;return;}
            idle+=Time.unscaledDeltaTime;struggle+=Time.unscaledDeltaTime;cooldown=Mathf.Max(0,cooldown-Time.unscaledDeltaTime);
            if(State.step!="independent")
            {if(idle>=configuration.reminderSeconds){presenter.Remind();idle=0;}return;}
            if(State.level==6)
            {
                // Looking around or selecting colors is not progress. A successful
                // board action resets this timer; reading, pauses and animations do not count.
                withoutProgress+=Time.unscaledDeltaTime;
                if(withoutProgress>=configuration.solverGuidanceSeconds)
                {withoutProgress=0;idle=0;game.PowerUps.ShowTutorialGuidance();return;}
                return;
            }
            if(idle>=configuration.independentHintSeconds&&cooldown<=0)
            {idle=0;cooldown=configuration.guidanceCooldown;game.PowerUps.ShowTutorialGuidance();}
        }
        private static bool PointerPressed()
        {
#if ENABLE_INPUT_SYSTEM
            if(Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame)return true;
            if(Touchscreen.current!=null)foreach(var touch in Touchscreen.current.touches)if(touch.press.wasPressedThisFrame)return true;
            return false;
#else
            if(Input.GetMouseButtonDown(0))return true;
            for(int i=0;i<Input.touchCount;i++)if(Input.GetTouch(i).phase==TouchPhase.Began)return true;
            return false;
#endif
        }
        private void Refresh()
        {
            if(refreshing)return;refreshing=true;
            try
            {
                game.TutorialReading=Reading;
                if(State.step=="independent"&&State.independentPromptDismissed){displayed=State.step;return;}
                if(displayed==State.step&&presenter.panel.activeInHierarchy)return;displayed=State.step;
                presenter.worldTarget=null;
                string text=Config.DefaultInstruction(State.level,State.step);RectTransform target=null;var lesson=Config.Lesson(State.level);
                switch(State.step)
                {
                    case "objective":break;
                    case "choose":target=ui.TutorialColorTarget(lesson.color);break;
                    case "recolor":Highlight(lesson.target);break;
                    case "merge":target=game.SelectedColorIndex==lesson.mergeColor?null:ui.TutorialColorTarget(lesson.mergeColor);Highlight(lesson.target);break;
                    case "moves":target=ui.TutorialMovesTarget;break;
                    case "time":target=ui.TutorialTimeTarget;break;
                    case "score":target=ui.TutorialScoreTarget;break;
                    case "coverage":target=ui.TutorialProgressTarget;break;
                    case "orbit":break;
                    case "pan":break;
                    case "zoom":break;
                    case "reset-view":break;
                    case "intro":if(State.level==6)target=ui.TutorialSolverTarget;else if(State.level>=2&&State.level<=5)target=ui.TutorialPowerTarget((int)TutorialPolicy.PowerForLesson(State.level));break;
                    case "power":target=game.PowerUps.SelectedKind!=TutorialPolicy.PowerForLesson(State.level)?ui.TutorialPowerTarget((int)TutorialPolicy.PowerForLesson(State.level)):game.PowerUps.TargetColor!=lesson.color?ui.TutorialColorTarget(lesson.color):null;Highlight(lesson.target);break;
                    case "merge-source":target=game.PowerUps.SelectedKind!=PowerUpKind.ColorMerge?ui.TutorialPowerTarget(0):ui.TutorialColorTarget(lesson.color);break;
                    case "merge-destination":target=ui.TutorialColorTarget(lesson.mergeColor);break;
                    case "merge-confirm":break;
                    case "hint":target=ui.TutorialPowerTarget(1);break;
                    case "hint-follow":target=game.SelectedColorIndex==State.hintColor?null:ui.TutorialColorTarget(State.hintColor);if(State.hintTargets?.Length>0){if(game.PowerUps.CurrentHint==null)Highlight(State.hintTargets[0]);else presenter.worldTarget=game.BoardManager.CellAtLogical(State.hintTargets[0])?.transform;}break;
                    case "undo-move":target=game.SelectedColorIndex==lesson.color?null:ui.TutorialColorTarget(lesson.color);Highlight(lesson.target);break;
                    case "undo":target=ui.TutorialPowerTarget(3);break;
                    case "undo-wait":break;
                    case "solver-info":target=ui.TutorialSolverTarget;break;
                    default:if(game.PowerUps.State==PowerUpState.Idle)game.PowerUps?.highlights?.Clear();break;
                }
                if(State.step=="independent")independentPromptFrame=Time.frameCount;
                bool powerIntroduction=State.step=="intro"&&State.level>=2&&State.level<=5;
                bool solverIntroduction=State.level==6&&(State.step=="intro"||State.step=="solver-info");
                presenter.Show(configuration.Instruction(State.level,State.step,text),Reading,target,State.context==TutorialContext.Practice,State.step=="moves"||State.step=="time"||State.step=="score"||State.step=="coverage"||powerIntroduction,powerIntroduction,solverIntroduction);
                game.RefreshPowerUpUI();
            }
            finally{refreshing=false;}
        }
        private void Highlight(int logical)
        {
            var cell=game.BoardManager.CellAtLogical(logical);if(cell==null||game.PowerUps?.highlights==null)return;
            region.Clear();region.Add(cell);game.PowerUps.highlights.Show(game.BoardManager,region,Color.cyan,null,Color.clear,2);
            if(focusAttempt!=State.attemptId||focusStep!=State.step||focusTarget!=logical)
            {
                focusAttempt=State.attemptId;focusStep=State.step;focusTarget=logical;
                if(game.PowerUpCamera.TryFindHintView(game.BoardManager,region,game.PowerUps.settings,out var view))game.PowerUpCamera.FocusHint(view,game.PowerUps.settings);
            }
            presenter.worldTarget=cell.transform;
        }
        #if UNITY_EDITOR
        public void LaunchForTesting(int level)
        {if(!ProfilePaths.IsIsolatedRoot(ProfilePaths.EditorTestRoot))throw new InvalidOperationException("Isolated profile required.");game.TutorialState=null;Launch(level,TutorialContext.Practice);}
#endif
        public void ForceReminder(){if(Active){idle=configuration.independentHintSeconds;withoutProgress=configuration.solverGuidanceSeconds;cooldown=0;displayed=null;}}
        private void OnDestroy(){if(Instance==this)Instance=null;}
    }
}
