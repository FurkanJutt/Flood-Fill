using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Tutorial;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Economy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class TutorialRecoveryVerification
    {
        static int mode,checks,stage,readyFrame=-1;static double deadline,since;static string expected,root,catalog;static long coins;static int[] stock;static float hintDelay,cooldown;static bool ordinary;
        static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
        static void Begin(int selected)
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required.");mode=selected;
            if(selected>=4)
            {
                string name=selected==4?"legacy-color-swap":selected==5||selected==7?"legacy-undo":"merge-destination";
                string source=File.ReadAllText("/tmp/FloodTutorialStep-"+name+".txt");root=Path.Combine(ProfilePaths.TestBase,"merge-tutorial-recovery-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
                foreach(string file in Directory.GetFiles(source,"*",SearchOption.AllDirectories)){string target=Path.Combine(root,file.Substring(source.Length+1));Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(file,target);}
                ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();SessionPersistence.ClearNumberedDefinitionCache();
                PlayerPrefs.SetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"),File.ReadAllText("/tmp/FloodTutorialStepCatalog-"+name+".txt"));
                expected=File.ReadAllText(SessionPersistence.SavePath);var old=JsonUtility.FromJson<SessionSaveData>(expected);
                if(selected<=5||selected==7)
                {
                    if(selected==7)
                    {
                        var config=Resources.Load<TutorialConfiguration>("FloodTutorialV2");var definition=config.Definition(3,new[]{Color.green,Color.magenta,Color.yellow,new Color(1,.5f,0),Color.blue,Color.cyan});
                        old.numberedLevel=3;old.tutorial.level=3;old.tutorial.step="intro";old.tutorial.consumedMask=0;old.board=definition.board;old.currentMoveBudget=definition.moveBudget;old.moveCount=0;
                        old.secondaryGoalAttempt=new FloodFill.ThreeD.Goals.SecondaryGoalTracker(definition.id,definition.goals,definition.initialCaptured,definition.palette.Length).Attempt;
                        expected=JsonUtility.ToJson(old);
                    }
                    old.tutorial.curriculumVersion=0;old.tutorial.definitionVersion=2;File.WriteAllText(SessionPersistence.SavePath,JsonUtility.ToJson(old));TutorialStartup.Store(new TutorialProfile{initialized=true,nextLevel=old.tutorial.level,curriculumVersion=0});}
                coins=EconomyService.Coins;stock=Enumerable.Range(0,4).Select(i=>PowerUpInventory.Quantity((PowerUpKind)i)).ToArray();
            }
            else root=selected>=2?File.ReadAllText("/tmp/FloodTutorialStep-"+(selected==2?"time":"reset-view")+".txt"):selected==0?File.ReadAllText("/tmp/FloodTutorialColdFixture.txt"):Path.Combine(ProfilePaths.TestBase,"tutorial-migrate-"+Guid.NewGuid().ToString("N"));
            ProfilePaths.SetEditorTestRoot(root);Directory.CreateDirectory(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();SessionPersistence.ClearNumberedDefinitionCache();
            if(selected<4&&selected!=1)
            {
                PlayerPrefs.SetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"),File.ReadAllText(selected==0?"/tmp/FloodTutorialColdCatalog.txt":"/tmp/FloodTutorialStepCatalog-"+(selected==2?"time":"reset-view")+".txt"));expected=File.ReadAllText(SessionPersistence.SavePath);
                // Atomic session backup recovery should retain the last supported checkpoint.
                if(selected==0){File.Copy(SessionPersistence.SavePath,SessionPersistence.SavePath+".bak",true);File.WriteAllText(SessionPersistence.SavePath,"{broken");}
            }
            else if(selected==1)
            {
                var data=PowerUpInventory.ReadIsolatedTestProfile(root);data.economy.coins=1234;data.stock[0]=17;
                Check(PowerUpInventory.SaveIsolatedTestProfile(root,data.economy,data.stock,out _),"Legacy profile fixture");
                LevelProgression.Record(0,0,1,3,3);data.economy.levels.Add(new LevelRewardRecord{id="0_0_1",first=true,stars=3});PowerUpInventory.SaveIsolatedTestProfile(root,data.economy,data.stock,out _);catalog=PlayerPrefs.GetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"));
            }
            EditorApplication.isPaused=false;EditorSceneManager.playModeStartScene=null;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+120;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        public static void LegacyHintBatch()=>Begin(7);
        public static void LegacySwapBatch()=>Begin(4);
        public static void LegacyUndoBatch()=>Begin(5);
        public static void MergeSelectionBatch()=>Begin(6);
        public static void ColdBatch()=>Begin(0);
        public static void MigrationBatch()=>Begin(1);
        public static void ColdTimeBatch()=>Begin(2);
        public static void ColdResetViewBatch()=>Begin(3);
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Recovery/idle verification timeout stage "+stage);
                if(!Application.isPlaying)return;var t=TutorialManager.Instance;if(t==null||t.game==null||t.ui==null)return;var g=t.game;DG.Tweening.DOTween.CompleteAll();
                if(mode>=4)
                {
                    if(g.IsLoading||!g.CanInteract||Time.time<g.BoardManager.VisualsSettledAt||!t.ui.PowerUpGameplayVisible)return;
                    if(readyFrame<0){readyFrame=Time.frameCount;return;}if(Time.frameCount-readyFrame<2)return;
                    Check(coins==EconomyService.Coins&&stock.SequenceEqual(Enumerable.Range(0,4).Select(i=>PowerUpInventory.Quantity((PowerUpKind)i))),"Tutorial migration preserves wallet and all inventories");
                    if(mode==4)
                    {
                        Check(t.State.level==2&&t.State.step=="intro"&&t.CurrentLesson.title=="Color Blast"&&t.State.curriculumVersion==3,"Old Swap lesson restarts only its incompatible lesson as Blast");
                        Check(File.Exists(SessionPersistence.SavePath+".pre-color-merge.bak"),"Original incompatible checkpoint is archived, not deleted");
                        Check(TutorialPolicy.Visible(PowerUpKind.ColorBlast)&&!TutorialPolicy.Visible(PowerUpKind.ColorMerge),"Migrated lesson introduces the correct button");Finish("legacy-swap-to-blast");return;
                    }
                    if(mode==7)
                    {
                        if(stage==0)
                        {
                            var original=JsonUtility.FromJson<SessionSaveData>(expected);
                            Check(t.State.level==3&&TutorialStartup.Profile.pendingBlastLesson&&SessionPersistence.BoardHash(g.CapturePowerUpCheckpoint().board)==SessionPersistence.BoardHash(original.board),"Old Hint lesson retains its board while unlearned Blast is scheduled");
                            typeof(GameManager).GetField("<State>k__BackingField",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(g,GameManager.GameState.Won);t.ResultAction();readyFrame=-1;stage=1;return;
                        }
                        if(stage==1)
                        {
                            Check(t.State.level==2&&TutorialStartup.Profile.returnAfterBlast==4,"Old Hint completion routes through the missing Blast lesson");
                            typeof(GameManager).GetField("<State>k__BackingField",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(g,GameManager.GameState.Won);t.ResultAction();readyFrame=-1;stage=2;return;
                        }
                        Check(t.State.level==4&&!TutorialStartup.Profile.pendingBlastLesson&&t.CurrentLesson.title=="Color Merge","Blast catch-up proceeds to Merge without repeating Hint");Finish("compatible-hint-blast-catchup-merge");return;
                    }
                    if(mode==5)
                    {
                        if(stage==0)
                        {
                            var old=JsonUtility.FromJson<SessionSaveData>(expected);
                            Check(t.State.level==5&&SessionPersistence.BoardHash(g.CapturePowerUpCheckpoint().board)==SessionPersistence.BoardHash(old.board)&&g.MoveCount==old.moveCount,"Compatible old Undo lesson resumes its original board and moves");
                            Check(TutorialStartup.Profile.pendingMergeLesson&&!TutorialStartup.Profile.completed,"Unlearned Merge is scheduled without redoing completed onboarding");
                            typeof(GameManager).GetField("<State>k__BackingField",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(g,GameManager.GameState.Won);
                            t.ResultAction();readyFrame=-1;stage=1;return;
                        }
                        Check(t.State.level==4&&t.CurrentLesson.title=="Color Merge"&&TutorialStartup.Profile.returnAfterMerge==6,"Finishing the compatible lesson routes through Merge before the solver lesson");Finish("compatible-undo-then-merge-catchup");return;
                    }
                    var saved=JsonUtility.FromJson<SessionSaveData>(expected);
                    Check(t.State.level==4&&t.State.step=="merge-source"&&g.PowerUps.SourceColor==-1,"Cold resume cancels a transient half-selected Merge pair");
                    Check(SessionPersistence.BoardHash(g.CapturePowerUpCheckpoint().board)==SessionPersistence.BoardHash(saved.board)&&!g.ColorMergeUsed,"Cancelling transient selection preserves the board and unused limit");
                    g.PowerUps.Select(PowerUpKind.ColorMerge);g.SelectColor(t.CurrentLesson.color);g.SelectColor(t.CurrentLesson.mergeColor);Check(g.PowerUps.ConfirmMerge(),"Resumed guided Merge can still be completed");
                    Check(g.ColorMergeUsed&&stock.SequenceEqual(Enumerable.Range(0,4).Select(i=>PowerUpInventory.Quantity((PowerUpKind)i))),"Resumed demonstration is free but consumes its one attempt use");Finish("cold-merge-selection");return;
                }
                if(mode==1)
                {
                    if(TutorialStartup.Profile?.migrated!=true)return;
                    if(stage==0)
                    {
                        Check(!t.Active&&TutorialStartup.Profile.completed,"Existing profile migrates without forced onboarding");Check(EconomyService.Coins==1234&&PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==17,"Wallet and stock retained");Check(PlayerPrefs.GetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"))==catalog,"Legacy numbered progression retained");Check(!g.BoardManager.HasActiveBoard,"Migration opens menu rather than launching lesson");
                        t.ui.StartSelectedLevel(0,0,1);stage=1;return;
                    }
                    if(!g.CanInteract||Time.time<g.BoardManager.VisualsSettledAt)return;
                    if(stage==1){g.CurrentAchievementAttempt.eligible=true;g.CurrentAchievementAttempt.ineligibleReason=null;stock=new[]{PowerUpInventory.Quantity(PowerUpKind.SmartHint)};g.PowerUps.Select(PowerUpKind.SmartHint);stage=2;return;}
                    if(stage==2)
                    {
                        if(g.PowerUps.State!=PowerUpState.HintDisplayed)return;
                        Check(PowerUpInventory.Quantity(PowerUpKind.SmartHint)==stock[0]-1&&g.PowerUpsUsed(PowerUpKind.SmartHint)==1&&FloodFill.ThreeD.Achievements.AchievementService.Instance.Engine.Statistics().powerUses[1]==1,"Ordinary manually activated Smart Hint still consumes one stock and records paid use");
                        g.PowerUps.CancelActivePowerUp();hintDelay=t.configuration.independentHintSeconds;t.configuration.independentHintSeconds=.05f;since=EditorApplication.timeSinceStartup;stage=3;return;
                    }
                    if(stage==3&&EditorApplication.timeSinceStartup-since>.4)
                    {
                        Check(!t.Active&&g.PowerUps.State==PowerUpState.Idle,"Ordinary gameplay never starts an automatic inactivity hint");t.configuration.independentHintSeconds=hintDelay;
                        g.CheckpointTutorial();expected=File.ReadAllText(SessionPersistence.SavePath);t.ui.LaunchTutorialPractice(1);stage=4;return;
                    }
                    if(stage==4)
                    {
                        if(!t.Active)return;t.State.step="independent";t.ForceReminder();stage=5;return;
                    }
                    if(stage==5)
                    {
                        if(g.PowerUps.State!=PowerUpState.HintDisplayed)return;
                        Check(TutorialPolicy.Practice&&g.PowerUps.TutorialAdvisory,"Automatic inactivity guidance also runs in explicit How to Play practice");
                        t.ui.ExecuteAuthoredAction(UIAction.Menu,0);g.CheckpointTutorial();
                        Check(File.ReadAllText(SessionPersistence.SavePath)==expected,"Exiting an unfinished practice lesson and later lifecycle checkpoint preserves real Continue");Finish("migration-paid-hint-ordinary-idle-practice-exit");return;
                    }
                    return;
                }
                if(!g.CanInteract||Time.time<g.BoardManager.VisualsSettledAt||!t.ui.PowerUpGameplayVisible){readyFrame=-1;return;}
                // Startup restores the board before the routing coroutine has entered the HUD.
                // Check presentation after two actual gameplay frames, not the initial restore callback.
                if(readyFrame<0){readyFrame=Time.frameCount;return;}
                if(Time.frameCount-readyFrame<2)return;
                if(mode>=2){TickStep(t,g);return;}
                if(stage==0)
                {
                    var saved=JsonUtility.FromJson<SessionSaveData>(expected);
                    Check(t.Active&&t.State.level==2&&t.State.step=="independent"&&t.State.consumedMask==4,"Cold startup automatically resumes committed lesson/allowance");
                    Check(g.MoveCount==saved.moveCount&&SessionPersistence.BoardHash(g.CapturePowerUpCheckpoint().board)==SessionPersistence.BoardHash(saved.board),"Backup recovery restores exact logical board and moves");
                    Check(g.SecondaryGoals.Attempt.lastMove==saved.secondaryGoalAttempt.lastMove,"Goals restore with checkpoint");
                    Check(t.presenter.panel.activeInHierarchy&&t.presenter.group.alpha>.5f,"Cold resume restores visible tutorial instructions after loading");
                    Check(t.presenter.instruction.text==t.configuration.Instruction(t.State.level,t.State.step,t.configuration.DefaultInstruction(t.State.level,t.State.step)),"Cold resume shows the saved step instruction");
                    Check(TutorialStartup.Profile?.completed==false,"An unfinished resumed tutorial remains incomplete");
                    coins=EconomyService.Coins;stock=Enumerable.Range(0,4).Select(i=>PowerUpInventory.Quantity((PowerUpKind)i)).ToArray();
                    hintDelay=t.configuration.independentHintSeconds;cooldown=t.configuration.guidanceCooldown;t.configuration.independentHintSeconds=.1f;t.configuration.guidanceCooldown=.1f;
                    g.PauseGame();since=EditorApplication.timeSinceStartup;stage=1;return;
                }
                if(stage==1){return;}
                if(stage==2)
                {
                    if(g.PowerUps.State!=PowerUpState.HintDisplayed)return;
                    Check(g.PowerUps.TutorialAdvisory&&g.PowerUps.CurrentHint!=null,"Tutorial idle guidance uses neutral hint purpose");Check(g.MoveCount==0&&g.PowerUpsUsed(PowerUpKind.SmartHint)==0,"Idle advice executes no move and records no paid hint");Check(EconomyService.Coins==coins&&stock.SequenceEqual(Enumerable.Range(0,4).Select(i=>PowerUpInventory.Quantity((PowerUpKind)i))),"Idle advice consumes no permanent resources");
                    g.SelectColor(2);Check(g.PowerUps.State==PowerUpState.Idle,"Manual input cancels neutral advice");t.configuration.independentHintSeconds=hintDelay;t.configuration.guidanceCooldown=cooldown;
                    t.ResultAction(); // Playing uses same-level restart, so do not use for exit.
                    stage=3;return;
                }
                if(stage==3)
                {
                    // Verify mandatory reminder remains on its semantic action, without unrelated solver advice.
                    if(t.State.step!="intro")return;t.ForceReminder();Check(g.PowerUps.State==PowerUpState.Idle,"Mandatory reminder does not calculate unrelated hints");
                    Finish("cold-resume-idle");
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodTutorialRecovery"+mode+".txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static void TickStep(TutorialManager t,GameManager g)
        {
            if(g.IsLoading||!g.CanInteract||Time.time<g.BoardManager.VisualsSettledAt)return;
            var saved=JsonUtility.FromJson<SessionSaveData>(expected);
            string original=mode==2?"time":"reset-view";
            string expectedStep=stage<2?original:mode==2?"score":"independent";
            Check(t.Active&&t.State.context==TutorialContext.Onboarding&&t.State.level==1&&t.State.step==expectedStep,"Resume retains the correct mandatory tutorial step");
            Check(TutorialStartup.Profile?.completed==false,"Restart cannot mark unfinished onboarding complete");
            Check(g.MoveCount==saved.moveCount&&SessionPersistence.BoardHash(g.CapturePowerUpCheckpoint().board)==SessionPersistence.BoardHash(saved.board),"Resume preserves committed board and move count");
            Check(t.presenter.panel.activeInHierarchy&&t.presenter.group.alpha>.5f,"Resumed guidance remains visible after the loading presentation");
            Check(t.presenter.instruction.text==t.configuration.Instruction(1,expectedStep,t.configuration.DefaultInstruction(1,expectedStep)),"Resume renders the correct saved instruction text");
            Check(t.presenter.acknowledge.gameObject.activeSelf==t.Reading&&g.TutorialReading==t.Reading,"Reading acknowledgement and gameplay gate restore together");
            if(mode==2)Check(t.presenter.informationHighlight.gameObject.activeSelf&&!t.presenter.hand.gameObject.activeSelf,"Resumed HUD explanation restores its white highlight");
            if(stage==2)
            {
                Check(SessionPersistence.TryLoad(out var checkpoint)&&checkpoint.tutorial.step==expectedStep,"Advanced tutorial step remains durably resumable");
                Finish("cold-step-"+original+"-repeated-resume");return;
            }
            if(stage==1)
            {
                if(mode==2)t.Acknowledge();
                else
                {
                    var camera=g.PowerUpCamera;var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
                    for(int tap=0;tap<2;tap++)
                    {camera.GetType().GetMethod("BeginMouseTapCandidate",flags).Invoke(camera,new object[]{new Vector2(200,200),true});camera.GetType().GetMethod("CompleteMouseTapCandidate",flags).Invoke(camera,new object[]{new Vector2(200,200)});}
                    camera.GetType().GetMethod("UpdateZoomReset",flags).Invoke(camera,new object[]{1f});
                }
                Check(t.State.step==(mode==2?"score":"independent"),"Player action advances the resumed step normally");
            }
            Check(g.ContinueSavedGame(),"Repeated tutorial checkpoint reload succeeds");t.ui.EnterTutorialHUD();readyFrame=-1;stage++;
        }
        [InitializeOnLoadMethod]static void ObservePause(){EditorApplication.update+=PauseTick;}
        static void PauseTick()
        {
            if(!Application.isPlaying||mode!=0||stage!=1)return;var t=TutorialManager.Instance;if(t==null||EditorApplication.timeSinceStartup-since<.35)return;
            try{Check(t.game.PowerUps.State==PowerUpState.Idle,"Pause excludes inactivity hint requests");t.game.ResumeGame();t.ForceReminder();stage=2;}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
        }
        static void Finish(string label)
        {File.WriteAllText("/tmp/FloodTutorialRecovery"+mode+".txt","PASS: "+checks+" checks; "+label+".\n");EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);}
    }
}
