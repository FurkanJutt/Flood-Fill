using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Solver;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    /// <summary>Runs only in an isolated /tmp project, using a unique test profile.</summary>
    public static class FloodCampaignVerification3D
    {
        private static int checks,stage,mode,undoCount;
        private static double deadline;
        private static FloodFillGameManager3D game;
        private static FloodFillMobileUI3D ui;
        private static FloodLevelSelection3D levels;
        private static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static string savedDefinition;
        private static FloodLevelRules3D Rules=>FloodLevelProgression3D.Rules;
        private static void Check(bool condition,string message){checks++;if(!condition)throw new Exception(message+" [stage "+stage+", mode "+mode+"]");}
        private static void Fresh(){FloodLevelProgression3D.ResetForDevelopment();}
        private static void Wins(int m,int d,int count){for(int l=1;l<=count;l++)FloodLevelProgression3D.Record(m,d,l,5,3);}
        private static object Field(string name)=>typeof(FloodFillMobileUI3D).GetField(name,Private).GetValue(ui);
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use isolated project.");
            string profile="FloodCampaign_"+Guid.NewGuid().ToString("N");PlayerSettings.companyName=profile;PlayerSettings.productName=profile;
            PlayerPrefs.DeleteAll();FloodLevelProgression3D.Reload();FloodAutoSolverInventory3D.Add(20);
            FloodCampaignSetup3D.Install();
            var setupPath="Assets/FloodFill/Prefabs/UI/GameSetup.prefab";
            var before=AssetDatabase.LoadAssetAtPath<GameObject>(setupPath).GetComponentsInChildren<FloodFillUIAction3D>(true).Where(a=>a.action==FloodFillUIAction.Size).Select(a=>((RectTransform)a.transform).anchoredPosition.x).ToArray();
            FloodCampaignSetup3D.Install();
            var after=AssetDatabase.LoadAssetAtPath<GameObject>(setupPath).GetComponentsInChildren<FloodFillUIAction3D>(true).Where(a=>a.action==FloodFillUIAction.Size).Select(a=>((RectTransform)a.transform).anchoredPosition.x).ToArray();
            Check(before.SequenceEqual(after),"Campaign prefab installer is idempotent");
            TestRules();Fresh();
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+360;
            EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static void TestRules()
        {
            for(int m=0;m<3;m++)for(int d=0;d<4;d++)for(int l=1;l<=100;l++)
                Check(FloodLevelProgression3D.Unlocked(m,d,l)==(d==0&&l==1),"Fresh campaign access");
            Check(!FloodLevelProgression3D.CustomUnlocked,"Fresh Custom locked");
            int[] boundaries={1,15,16,30,31,45,46,60,61,75,76,90,91,100};
            int[][] schedules={new[]{4,6,8,10,12},new[]{6,8,10,12,15},new[]{8,10,12,15,18},new[]{8,10,12,15,18,20}};
            for(int m=0;m<3;m++)for(int d=0;d<4;d++)foreach(int l in boundaries)
                Check(Rules.BoardSize(d,l)==schedules[d][Math.Min(schedules[d].Length-1,(l-1)/15)],"Board schedule boundary");
            Check(FloodLevelProgression3D.LevelLockMessage(0,0,2)=="Clear the previous level to unlock this level.","Sequential message");
            for(int d=1;d<4;d++)foreach(int l in new[]{1,20,100})Check(FloodLevelProgression3D.LevelLockMessage(0,d,l)==$"Clear 25 levels in {FloodLevelRules3D.DifficultyName(d-1)} mode to unlock this mode.","Difficulty message priority");
            for(int m=0;m<3;m++)
            {
                Fresh();
                for(int d=0;d<3;d++)
                {
                    Wins(m,d,24);Check(!FloodLevelProgression3D.DifficultyUnlocked(m,d+1),"24 not enough");
                    for(int repeat=0;repeat<5;repeat++)FloodLevelProgression3D.Record(m,d,1,4,3);
                    Check(FloodLevelProgression3D.Completed(m,d)==24&&!FloodLevelProgression3D.DifficultyUnlocked(m,d+1),"Replays do not advance unique counts");
                    FloodLevelProgression3D.Record(m,d,25,4,3);
                    Check(FloodLevelProgression3D.DifficultyUnlocked(m,d+1)&&FloodLevelProgression3D.Unlocked(m,d+1,1)&&!FloodLevelProgression3D.Unlocked(m,d+1,2),"25 unlocks only first level");
                    Check(FloodLevelProgression3D.Unlocked(m,d,26),"Next remains same category");
                    for(int other=0;other<3;other++)if(other!=m)Check(!FloodLevelProgression3D.DifficultyUnlocked(other,d+1),"Mode independence");
                }
            }
            Fresh();Wins(0,0,10);Wins(1,0,10);Wins(2,0,5);for(int m=0;m<3;m++)Check(!FloodLevelProgression3D.DifficultyUnlocked(m,1),"No mixed mode gate");
            Fresh();Wins(0,1,8);Wins(1,1,7);Check(!FloodLevelProgression3D.CustomUnlocked,"Custom cannot combine modes");
            Fresh();Wins(2,1,15);Check(!FloodLevelProgression3D.CustomUnlocked,"Coming soon Items not eligible for Custom");
            for(int m=0;m<2;m++)
            {
                Fresh();Wins(m,0,25);Wins(m,1,14);Check(!FloodLevelProgression3D.CustomUnlocked&&!FloodLevelProgression3D.CustomModeUnlocked(m),"14 Medium insufficient");
                Wins(m,1,15);Check(FloodLevelProgression3D.CustomUnlocked&&FloodLevelProgression3D.CustomModeUnlocked(m)&&!FloodLevelProgression3D.CustomModeUnlocked(1-m),"15 unlocks individual custom mode");
                Check(FloodLevelProgression3D.CustomDifficultyUnlocked(m,0)&&FloodLevelProgression3D.CustomDifficultyUnlocked(m,1)&&!FloodLevelProgression3D.CustomDifficultyUnlocked(m,2),"Custom Easy Medium only");
                Wins(m,1,25);Check(FloodLevelProgression3D.CustomDifficultyUnlocked(m,2)&&!FloodLevelProgression3D.CustomDifficultyUnlocked(m,3),"Custom Hard follows numbered");
                Wins(m,2,25);Check(FloodLevelProgression3D.CustomDifficultyUnlocked(m,3),"Custom Expert follows numbered");
            }
            for(int d=0;d<4;d++)foreach(int size in FloodLevelRules3D.SupportedSizes)Check(Rules.CustomSizeAllowed(d,size)==(size!=4||d==0),"Independent custom size collection");
            Check(FloodLevelProgression3D.CustomLockMessage(1,0,4)==null,"Custom Easy Four valid");
            var pending=FloodLevelProgression3D.PendingNotices();Check(pending.Count>0,"Unlock notices queued");
            foreach(var id in pending.Keys)FloodLevelProgression3D.NoticeShown(id);
            FloodLevelProgression3D.Reload();Check(FloodLevelProgression3D.PendingNotices().Count==0,"One-time notices persist");
            Rules.customRequiredCompletions=99;Rules.difficulties[3].requiredCompletions=99;FloodLevelProgression3D.Reload();
            Check(FloodLevelProgression3D.CustomUnlocked&&FloodLevelProgression3D.DifficultyUnlocked(1,3),"Permanent unlocks survive raised requirements");
            Rules.customRequiredCompletions=15;Rules.difficulties[3].requiredCompletions=25;
            // Simulate a pre-progression catalog without any new fields.
            string legacy="{\"version\":1,\"levels\":["+string.Join(",",Enumerable.Range(0,1200).Select(i=>i<25?"{\"completed\":true,\"stars\":2,\"bestMoves\":12,\"earnedGoalIds\":[\"legacy-goal\"]}":"null"))+"]}";
            PlayerPrefs.SetString("FloodFill3D.LevelCatalog.v1",legacy);FloodLevelProgression3D.Reload();
            Check(FloodLevelProgression3D.Completed(0,0)==25&&FloodLevelProgression3D.DifficultyUnlocked(0,1),"Legacy completion unlock migration");
            Check(FloodLevelProgression3D.Get(0,0,1).stars==2&&FloodLevelProgression3D.GoalEarned(0,0,1,"legacy-goal"),"Legacy stars and diamonds preserved");
            Check(!FloodLevelProgression3D.Unlocked(0,0,101),"No level 101");
            Fresh();Rules.levelsBeforeSizeIncrease=10;Check(Rules.BoardSize(0,11)==6,"Configurable general interval");
            Rules.difficulties[0].levelsPerIncrement=20;Check(Rules.BoardSize(0,20)==4&&Rules.BoardSize(0,21)==6,"Difficulty interval overrides general interval");
            Rules.levelsBeforeSizeIncrease=15;Rules.difficulties[0].levelsPerIncrement=0;
            Rules.difficulties[2].allowCustomSizeFour=true;Check(Rules.CustomSizeAllowed(2,4),"Inspector can explicitly enable four for another difficulty");Rules.difficulties[2].allowCustomSizeFour=false;
            Rules.restrictDifficulties=false;Check(FloodLevelProgression3D.Unlocked(0,3,1)&&!FloodLevelProgression3D.Unlocked(0,3,2),"Disabling difficulty gates preserves sequential access");Rules.restrictDifficulties=true;
            Rules.restrictCustomGames=false;Check(FloodLevelProgression3D.CustomUnlocked&&FloodLevelProgression3D.CustomModeUnlocked(0),"Custom restriction toggle");Rules.restrictCustomGames=true;
            Rules.levelsPerDifficulty=50;FloodLevelProgression3D.Reload();Check(FloodLevelProgression3D.ConfiguredPageCount==2&&!FloodLevelProgression3D.Unlocked(0,0,51),"Configured category length drives access and pagination");Rules.levelsPerDifficulty=100;Fresh();

        }
        private static void Capture(string name)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var canvas=ui.GetComponent<Canvas>();var oldMode=canvas.renderMode;var oldCamera=canvas.worldCamera;float oldDistance=canvas.planeDistance;
            var go=new GameObject("Campaign verification camera");var camera=go.AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=10;camera.cullingMask=1<<5;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.01f,.02f,.04f);
            var target=new RenderTexture(430,932,24);camera.targetTexture=target;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();
            foreach(var fit in ui.GetComponentsInChildren<FloodFillUIFit3D>())typeof(FloodFillUIFit3D).GetMethod("Fit",Private).Invoke(fit,null);
            Canvas.ForceUpdateCanvases();camera.Render();var oldTarget=RenderTexture.active;RenderTexture.active=target;
            var image=new Texture2D(430,932,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,430,932),0,0);image.Apply();File.WriteAllBytes("/tmp/FloodCampaign"+name+".png",image.EncodeToPNG());
            RenderTexture.active=oldTarget;canvas.renderMode=oldMode;canvas.worldCamera=oldCamera;canvas.planeDistance=oldDistance;camera.targetTexture=null;
            UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(image);target.Release();UnityEngine.Object.DestroyImmediate(target);
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Campaign play verification timeout");
                if(!Application.isPlaying)return;
                game=UnityEngine.Object.FindAnyObjectByType<FloodFillGameManager3D>();ui=UnityEngine.Object.FindAnyObjectByType<FloodFillMobileUI3D>();if(game==null||ui==null||!ui.IsBuilt)return;
                if(!string.IsNullOrEmpty(game.LoadingError))throw new Exception(game.LoadingError);
                levels=ui.GetComponentInChildren<FloodLevelSelection3D>(true);
                if(stage==0)
                {
                    foreach(var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<Transform>(true))Check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)==0,"No missing scene scripts");
                    ui.ExecuteAuthoredAction(FloodFillUIAction.Setup,0);Check(!((GameObject)Field("setup")).activeSelf,"Locked Custom stays on menu");
                    var notices=ui.GetComponentsInChildren<FloodAchievementNotifications>(true);Check(notices.Length==1,"One notification host");
                    Check(notices[0].panel.gameObject.activeSelf&&notices[0].body.text.Contains("Clear 15"),"Existing notification displays content message");
                    for(int i=0;i<20;i++)ui.ExecuteAuthoredAction(FloodFillUIAction.Setup,0);
                    Check(ui.GetComponentsInChildren<FloodAchievementNotifications>(true).Length==1,"Repeated locked taps reuse one notification");
                    notices[0].panel.alpha=1;Capture("LockedCustom");notices[0].DismissCurrent();
                    ui.OpenLevelSelection();
                    for(int m=0;m<3;m++)for(int d=0;d<4;d++)
                    {levels.Select(m,d);Check(levels.difficulties.All(b=>b.interactable),"All difficulty tabs clickable");for(int p=0;p<4;p++){levels.SetPage(p);Check(levels.Page==p&&levels.grid.gameObject.activeInHierarchy,"Every locked category page browsable");}}
                    levels.Select(0,1);levels.StartLevel(20);Check(!game.IsLoading&&!game.BoardManager.HasActiveBoard,"Locked UI never generates");
                    Check(notices[0].body.text=="Clear 25 levels in Easy mode to unlock this mode.","UI difficulty priority message");
                    notices[0].panel.alpha=1;Capture("LockedMedium");
                    Check(!game.StartNumberedLevel(0,1,1)&&!game.StartNumberedLevel(0,0,2)&&!game.StartNumberedLevel(0,0,101),"Manager blocks invalid numbered entries");
                    Check(!game.StartConfiguredGame(1,0,0),"Manager blocks Custom entry");
                    Check(!File.Exists(FloodFillSessionPersistence3D.SavePath),"Locked attempts preserve absent save");
                    ui.StartSelectedLevel(0,0,1);stage=1;return;
                }
                if(stage==1)
                {
                    if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    Check(game.SelectedBoardSize==4&&game.BoardManager.Width==4&&game.BoardManager.Height==4&&game.BoardManager.Depth==4,"Actual four-board dimensions");
                    Check(game.BoardManager.TotalVoxelCount>1&&game.LastSolverResult.SolutionValidated&&game.CurrentMoveBudget>=game.LastSolverResult.BestMoveCount,"Four board has validated budget and solution");
                    Check(game.ActiveLevelDefinition.progressionVersion==Rules.configurationVersion,"New definition version stamped");
                    if(mode==2)Check(game.ActiveLevelDefinition.itemIdentifier=="Orange","Meaningful low resolution item fallback recorded");
                    Check(game.SecondaryGoals!=null&&game.PowerUps!=null,"Goals and powerups initialized at four");
                    string before=File.ReadAllText(FloodFillSessionPersistence3D.SavePath);int count=FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.ColorSwap);
                    Check(!game.StartNumberedLevel(1,3,1)&&!game.StartConfiguredGame(1,7,3),"Blocked starts during active game");
                    Check(before==File.ReadAllText(FloodFillSessionPersistence3D.SavePath)&&game.NumberedMode==mode&&game.NumberedLevel==1&&FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.ColorSwap)==count,"Blocked entry preserves checkpoint, identity and inventory");
                    // Only this unique isolated profile opts into achievement verification; production batch exclusion stays intact.
                    game.CurrentAchievementAttempt.eligible=true;game.CurrentAchievementAttempt.ineligibleReason=null;
                    undoCount=FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.Undo);
                    if(game.LastSolverResult.BestMoveCount>1)
                    {
                        Check(FloodFillRegionGraph3D.TryBuild(game.ActiveLevelDefinition.Snapshot(),out var graph),"Four-board graph builds");
                        game.ExecuteHintMove(game.BoardManager.CellAtLogical(graph.RepresentativeLogicalIndices[game.LastSolverResult.BestRegionSequence[0]]),game.LastSolverResult.BestColorSequence[0]);
                        Check(game.MoveCount==1&&game.Score>0,"Four-board move and score accepted");stage=8;return;
                    }
                    ui.StartDevelopmentSolver();stage=2;return;
                }
                if(stage==8)
                {
                    if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    Check(game.PowerUps.TryUndo(),"Power-up Undo accepts move on four-board");stage=9;return;
                }
                if(stage==9)
                {
                    if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    Check(game.MoveCount==0&&game.Score==0&&FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.Undo)==undoCount-1,"Four-board Undo returns move and score, spending exactly one charge");
                    ui.StartDevelopmentSolver();stage=2;return;
                }
                if(stage==2)
                {
                    if(game.State==FloodFillGameManager3D.GameState.Lost)throw new Exception("Four-board solver lost");
                    if(game.State!=FloodFillGameManager3D.GameState.Won)return;
                    Check(FloodLevelProgression3D.Get(mode,0,1).completed&&game.BoardManager.IsFullyCaptured,"Actual four-board victory persists");
                    Check(FloodAchievementService.Instance.Engine.Level(AchievementEngine.NumberedKey(mode,0,1))?.size==4,"Actual size-four achievement record");
                    mode++;if(mode<3){ui.StartSelectedLevel(mode,0,1);stage=1;return;}
                    Wins(0,0,25);Wins(0,1,25);Wins(0,2,25);Wins(1,0,25);Wins(1,1,15);
                    ui.ExecuteAuthoredAction(FloodFillUIAction.Setup,0);Check(((GameObject)Field("setup")).activeSelf,"Unlocked Custom opens setup");
                    Check((int)Field("difficultyIndex")==0,"First Custom opens Easy");
                    var sizeButtons=(System.Collections.Generic.List<Button>)Field("sizeButtons");Check(sizeButtons.Count==8&&sizeButtons[7].GetComponentInChildren<TMP_Text>().text=="4","Eight authored size controls");
                    ui.ExecuteAuthoredAction(FloodFillUIAction.Mode,1);ui.ExecuteAuthoredAction(FloodFillUIAction.Difficulty,3);
                    Check((int)Field("difficultyIndex")==3,"Full Grid Expert valid");
                    ui.ExecuteAuthoredAction(FloodFillUIAction.Mode,0);Check((int)Field("difficultyIndex")<=1,"Switch mode falls back to valid difficulty");
                    int selected=(int)Field("difficultyIndex");ui.ExecuteAuthoredAction(FloodFillUIAction.Difficulty,3);Check((int)Field("difficultyIndex")==selected,"Locked difficulty preserves selection");
                    ui.ExecuteAuthoredAction(FloodFillUIAction.Difficulty,0);ui.ExecuteAuthoredAction(FloodFillUIAction.Size,7);Check((int)Field("sizeIndex")==7,"Custom Easy four selectable");
                    ui.ExecuteAuthoredAction(FloodFillUIAction.Difficulty,1);Check((int)Field("sizeIndex")!=7,"Changing difficulty replaces disallowed four");
                    Capture("CustomSetup");
                    ui.ExecuteAuthoredAction(FloodFillUIAction.Mode,2);Check(((TMP_Text)Field("fruitComingSoon")).gameObject.activeInHierarchy,"Custom Item remains coming soon");
                    Check(!game.StartConfiguredGame(2,0,0),"Custom Items cannot start");
                    // Generate an old-style saved definition at six, then restore under the new four schedule.
                    mode=0;Rules.difficulties[0].minimumSize=6;Rules.difficulties[0].orderedSizes=new[]{6,8,10,12};
                    ui.StartSelectedLevel(0,0,2);stage=3;return;
                }
                if(stage==3)
                {
                    if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    Check(game.SelectedBoardSize==6,"Legacy fixture generated at original dimensions");
                    savedDefinition=File.ReadAllText(FloodFillSessionPersistence3D.LevelPath(0,0,2));
                    Rules.difficulties[0].minimumSize=4;Rules.difficulties[0].orderedSizes=new[]{4,6,8,10,12};
                    Check(Rules.BoardSize(0,2)==4,"New schedule restored to four");
                    game.ReturnToMenu();Check(game.RefreshContinueAvailability()&&game.ContinueSavedGame(),"Existing unfinished session can Continue");stage=4;return;
                }
                if(stage==4)
                {
                    if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    Check(game.SelectedBoardSize==6&&game.BoardManager.Width==6,"Continue preserves old dimensions");
                    Check(File.ReadAllText(FloodFillSessionPersistence3D.LevelPath(0,0,2))==savedDefinition,"Continue leaves immutable definition unchanged");
                    ui.StartSelectedLevel(0,0,2);stage=5;return;
                }
                if(stage==5)
                {
                    if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    Check(game.SelectedBoardSize==6&&game.BoardManager.Width==6,"Replay metadata uses saved definition dimensions");
                    Check(File.ReadAllText(FloodFillSessionPersistence3D.LevelPath(0,0,2))==savedDefinition,"Replay preserves old board definition bytes");
                    game.ReturnToMenu();Check(FloodFillSessionPersistence3D.TryLoad(out var session)&&session.selectedBoardSize==6&&session.board.width==6,"Restored metadata produces valid Continue checkpoint");
                    Check(game.RefreshContinueAvailability(),"Replay remains resumable");
                    Rules.restrictDifficulties=false;
                    Check(game.StartConfiguredGame(0,0,3),"Fixture: custom Random Expert was permitted by previous rules");stage=6;return;
                }
                if(stage==6)
                {
                    if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    Rules.restrictDifficulties=true;
                    Check(!FloodLevelProgression3D.CustomDifficultyUnlocked(1,3),"Fixture is locked under new rules");
                    game.ReturnToMenu();Check(game.ContinueSavedGame(),"Valid unfinished legacy custom session bypasses new access gates");stage=7;return;
                }
                if(stage==7)
                {
                    if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    Check(game.SelectedBoardSize==6&&game.SelectedDifficulty==FloodFillDifficulty.Perfect,"Legacy locked custom Continue restores selections");
                    game.RestartCurrentGame();stage=10;return;
                }
                if(stage==10)
                {
                    if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    Check(game.SelectedDifficulty==FloodFillDifficulty.Perfect&&game.BoardManager.HasActiveBoard,"Trusted legacy custom restart stays available");
                    ui.ExecuteAuthoredAction(FloodFillUIAction.Setup,0);ui.ExecuteAuthoredAction(FloodFillUIAction.Mode,1);ui.ExecuteAuthoredAction(FloodFillUIAction.Difficulty,0);ui.ExecuteAuthoredAction(FloodFillUIAction.Size,7);ui.ExecuteAuthoredAction(FloodFillUIAction.StartGame,0);stage=11;return;
                }
                if(stage==11)
                {
                    if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    Check(game.NumberedLevel==0&&!game.IsCampaignGame&&game.SelectedBoardSize==4,"Custom Start accepts real four-board Easy configuration");
                    Check(game.LastSolverResult.BestMoveCount>1,"Failure fixture has multiple required moves");
                    Check(game.BoardManager.TryCreateSolverSnapshot(out var snapshot),"Custom four-board snapshot");
                    Check(FloodFillRegionGraph3D.TryBuild(snapshot,out var graph),"Custom four-board graph");
                    typeof(FloodFillGameManager3D).GetField("currentMoveBudget",Private).SetValue(game,1);
                    game.ExecuteHintMove(game.BoardManager.CellAtLogical(graph.RepresentativeLogicalIndices[game.LastSolverResult.BestRegionSequence[0]]),game.LastSolverResult.BestColorSequence[0]);
                    Check(game.State==FloodFillGameManager3D.GameState.Lost&&!game.BoardManager.IsFullyCaptured,"Four-board failure fires correctly with incomplete board");
                    ui.ExecuteAuthoredAction(FloodFillUIAction.Result,0);stage=12;return;
                }
                if(stage==12)
                {
                    if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    Check(game.NumberedLevel==0&&!game.IsCampaignGame&&game.SelectedBoardSize==4,"Custom Play Again preserves configured mode instead of entering legacy campaign");
                    Wins(2,0,24);Check(!FloodLevelProgression3D.DifficultyUnlocked(2,1),"Items still at 24 before real unlock victory");
                    ui.StartSelectedLevel(2,0,25);stage=13;return;
                }
                if(stage==13)
                {
                    if(!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    ui.StartDevelopmentSolver();stage=14;return;
                }
                if(stage==14)
                {
                    if(game.State==FloodFillGameManager3D.GameState.Lost)throw new Exception("Unlock fixture solver failed");
                    if(game.State!=FloodFillGameManager3D.GameState.Won)return;
                    Check(FloodLevelProgression3D.DifficultyUnlocked(2,1),"Real level-25 victory unlocks Medium");stage=15;return;
                }
                if(stage==15)
                {
                    var notification=ui.GetComponentInChildren<FloodAchievementNotifications>(true);
                    if(!notification.panel.gameObject.activeInHierarchy||notification.title.text!="CONTENT UNLOCKED"||notification.body.text!="Items — Medium Difficulty Unlocked!")return;
                    var victory=ui.GetComponentInChildren<FloodVictoryPopup3D>(true);
                    Check(!victory.gameObject.activeInHierarchy||!victory.IsAnimating,"Unlock notice waits for victory animations");
                    Check(notification.stars.All(star=>!star.gameObject.activeSelf)&&!notification.icon.gameObject.activeSelf,"Content notices do not present achievement rewards or stars");
                    Check(!FloodLevelProgression3D.PendingNotices().ContainsKey("difficulty:2:1"),"Shown unlock notice acknowledged durably");
                    notification.DismissCurrent();FloodLevelProgression3D.Reload();
                    Check(!FloodLevelProgression3D.PendingNotices().ContainsKey("difficulty:2:1"),"Actual unlock notice remains acknowledged after reload");
                    File.WriteAllText("/tmp/FloodCampaignVerification.txt","PASS: "+checks+" checks. Fresh campaign and all schedule boundaries; per-mode 24/25 and 14/15 gates; unique replay counts; persistence and legacy records; actual scene UI and generic notifications; locked start transaction protection; three generated four-voxel modes solved to victory using the runtime solver and recorded by achievements; four-board Undo; custom four-board failure and Play Again; trusted Continue and restart for a formerly allowed custom difficulty; Custom UI fallback and four-size selection; original six-size immutable board replay and Continue under new schedule; actual level-25 difficulty unlock notification deferred through victory and persisted.\n");
                    EditorApplication.update-=Tick;EditorApplication.Exit(0);
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodCampaignVerification.txt","FAIL after "+checks+" checks: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}
