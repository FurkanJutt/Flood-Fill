using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Solver;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Tutorial;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.EditorTools
{
    // Uses the actual board, input controller, transaction journal, Undo and purchase authority.
    public static class PowerUpVerification
    {
        static int checks,stage,stock,moves,score,winSignals,regionsBeforeMerge;static double deadline,nextDiagnostic;
        static bool coldCase;static string root,originalDefinition;static GameManager game;static MobileUI ui;
        static VoxelBoardSaveData before;static int[] colorsBefore;
        static VoxelCell mergeSample,mergeLastSample;static bool sawMergeTransition,sawMergeStagger;static float authoredMergeDuration;
        static Color Displayed(VoxelCell cell)=>(Color)typeof(VoxelCell).GetField("displayedColor",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(cell);
        static void ObserveMerge()
        {
            if(mergeSample==null)return;
            var color=Displayed(mergeSample);var board=game.BoardManager;
            if(Vector4.Distance(color,board.PaletteColor(0))>.01f&&Vector4.Distance(color,board.PaletteColor(1))>.01f)sawMergeTransition=true;
            if(mergeLastSample!=null&&Vector4.Distance(color,Displayed(mergeLastSample))>.01f)sawMergeStagger=true;
        }
        static void Check(bool value,string message){checks++;if(!value)throw new Exception(message+" [stage "+stage+"]");}
        static bool Ready()=>game!=null&&game.CanInteract&&!game.IsUndoing&&Time.time>=game.BoardManager.VisualsSettledAt;
        static string NewRoot(string name){var p=Path.Combine(ProfilePaths.TestBase,name+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(p);return p;}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required");
            VerifyMigration();root=NewRoot("merge-live-");ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();SessionPersistence.ClearNumberedDefinitionCache();
            TutorialStartup.Store(new TutorialProfile{completed=true,migrated=true});
            EditorApplication.isPaused=false;EditorSceneManager.playModeStartScene=null;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+600;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        public static void ColdMergeUsedBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required");
            coldCase=true;root=File.ReadAllText("/tmp/FloodMergeUsedRoot.txt");ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();SessionPersistence.ClearNumberedDefinitionCache();
            EditorApplication.isPaused=false;EditorSceneManager.playModeStartScene=null;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+120;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void VerifyMigration()
        {
            var legacyRoot=NewRoot("merge-migration-");ProfilePaths.SetEditorTestRoot(legacyRoot);PowerUpInventory.ResetCacheForVerification();
            var economy=new EconomyData{initialized=true,profileId="keep-id",coins=1111,diamonds=22};
            economy.rewards.Add(new PendingReward{id="keep-claimed",claimed=true,contents=new RewardContents{powerUps=new[]{1,0,0,0,0}}});
            economy.rewards.Add(new PendingReward{id="keep-reward",name="Color Swap",description="Use Color Swap",contents=new RewardContents{powerUps=new[]{2,1,0,0,0}}});
            File.WriteAllText(PowerUpInventory.StorePath,"{\"version\":1,\"revision\":9,\"quantities\":[12,4,5,6],\"autoSolverInitialized\":true,\"autoSolvers\":7,\"economy\":"+JsonUtility.ToJson(economy)+"}");
            Check(PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==12,"Legacy slot-zero stock migrates 1:1 without a starter grant");
            var migrated=PowerUpInventory.ReadIsolatedTestProfile(legacyRoot);
            Check(migrated.economy.coins==1111&&migrated.economy.diamonds==22&&migrated.stock.SequenceEqual(new[]{12,4,5,6,7}),"Other inventory, independent solver stock and currency preserved");
            Check(migrated.economy.rewards[1].id=="keep-reward"&&migrated.economy.rewards[1].name=="Color Merge"&&migrated.economy.rewards[1].contents.powerUps.SequenceEqual(new[]{2,1,0,0,0}),"Pending rewards retain their resolved contents and identity");
            Check(migrated.economy.rewards[0].claimed&&migrated.economy.rewards[0].id=="keep-claimed","Claimed reward identities and states preserved");
            PowerUpInventory.ResetCacheForVerification();Check(PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==12,"Inventory migration is idempotent");
            var stats=JsonUtility.FromJson<AchievementStatistics>("{\"swapMerge3Uses\":19,\"powerUses\":[25,4,5,6]}");
            Check(stats.merge3Uses==19&&stats.powerUses[0]==25,"Legacy achievement counters deserialize through compatible storage fields");
            Check(JsonUtility.FromJson<AchievementLevelRecord>("{\"swapFinish\":true}").mergeFinish,"Legacy winning-Merge provenance preserved");
            var catalog=Resources.Load<AchievementSettings>("FloodAchievements").database.Load();var engine=new AchievementEngine(catalog,new AchievementSaveData());
            var usage=catalog.achievements.Single(d=>d.id=="ff3d.046");Check(usage.enabled,"Merge usage achievement is enabled now that its inventory is replenishable");
            for(int i=0;i<15;i++)
            {
                var action=new AchievementAttempt{id="merge-usage-"+i,key="merge-fixture-"+i,eligible=true,historyComplete=true,mode=0,difficulty=0,level=1,size=4,occupied=56,scoreVersion=2,lastAction=new AchievementAction{sequence=1,kind=0,direct=1,connected=10,merged=3}};
                engine.Commit(action,false,false);
            }
            Check(engine.Progress(usage,usage.tiers[0]).completed&&!engine.Progress(usage,usage.tiers[1]).completed&&engine.Statistics().powerUses[0]==15,"Successful Merge actions unlock the original 15-use tier without changing the 25-use next tier");
            var pool=new RewardContents{randomRegular=20};var resolved=EconomyRules.Resolve(pool,new[]{1,0,0,0},"existing-profile","existing-tier");
            Check(resolved.powerUps[0]==20&&resolved.powerUps[4]==0,"Regular random rewards use Merge in slot zero and exclude independent Auto Solver");
            var poor=new EconomyData{initialized=true,coins=199,diamonds=9};string reason;
            Check(!EconomyRules.Purchase(poor,new[]{0,0,0,0,0},EconomyService.Config,0,Currency.Coins,0,"insufficient-coins",out reason)&&!EconomyRules.Purchase(poor,new[]{0,0,0,0,0},EconomyService.Config,0,Currency.Diamonds,0,"insufficient-diamonds",out reason),"Insufficient Merge purchases are rejected");
            Check((int)PowerUpKind.ColorMerge==0&&(int)PowerUpKind.SmartHint==1&&(int)PowerUpKind.ColorBlast==2&&(int)PowerUpKind.Undo==3,"All numeric power/reward identities stay stable");
        }
        static void Fixture(bool terminal=false)
        {
            game.PowerUps.CancelActivePowerUp();var saved=game.CapturePowerUpCheckpoint().board;
            for(int i=0;i<saved.voxels.Length;i++){saved.voxels[i].colorIndex=i%(terminal?2:3);saved.voxels[i].captured=false;saved.voxels[i].covered=false;}
            var start=saved.voxels.First(v=>v.starting);start.captured=start.covered=true;saved.currentPlayerColor=start.colorIndex;
            Check(game.BoardManager.RestorePersistentState(saved,game.TutorialPalette),"Fixture keeps existing geometry");game.BoardManager.ResetPowerVisuals();
            if(game.CurrentAchievementAttempt!=null)typeof(GameManager).GetMethod("InitializeAchievementConnections",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(game,null);
        }
        static void Tick()
        {
            try
            {
                if(!Application.isPlaying)return;if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Timeout");
                game=UnityEngine.Object.FindAnyObjectByType<GameManager>();ui=UnityEngine.Object.FindAnyObjectByType<MobileUI>();
                if(EditorApplication.timeSinceStartup>=nextDiagnostic){nextDiagnostic=EditorApplication.timeSinceStartup+1;File.WriteAllText("/tmp/FloodMergeLiveState.txt","Stage "+stage+" paused "+EditorApplication.isPaused+" timeScale "+Time.timeScale+" game "+(game!=null)+" ready "+game?.IsReady+" ui "+(ui!=null)+" built "+ui?.IsBuilt+" loading "+game?.IsLoading+" state "+game?.State+" error "+game?.LoadingError);}
                EditorApplication.isPaused=false;
                if(game==null||ui==null||!ui.IsBuilt||!game.IsReady)return;
                var powers=game.PowerUps;var board=game.BoardManager;
                if(coldCase)
                {
                    if(stage==0){Check(game.ContinueSavedGame(),"Cold-process Continue opens saved Merge attempt");ui.EnterTutorialHUD();stage=1;return;}
                    if(!Ready())return;
                    Check(game.ColorMergeUsed&&game.PowerUpsUsed(PowerUpKind.ColorMerge)==1,"Cold process restores sticky use and statistics");
                    Check(PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==2&&powers.State==PowerUpState.Idle,"Cold resume neither refunds nor resumes a transient selection");
                    powers.Select(PowerUpKind.ColorMerge);Check(!powers.SelectedKind.HasValue&&!ui.GetComponentInChildren<EconomyUI>(true).IsOpen,"Cold resumed used Merge remains blocked without purchase popup");
                    File.WriteAllText("/tmp/FloodMergeColdVerification.txt","PASS: "+checks+" checks; a new Unity process resumed the saved post-Undo Merge limit and inventory.");EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);return;
                }
                if(!string.IsNullOrEmpty(game.LoadingError))throw new Exception(game.LoadingError);
                if(stage==0){Check(PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==3,"New players start with three Merge");ui.StartSelectedLevel(0,0,1);stage=1;return;}
                if(stage==1)
                {
                    if(!Ready())return;originalDefinition=File.ReadAllText(SessionPersistence.LevelPath(0,0,1));Fixture();
                    var bar=ui.GetComponentInChildren<PowerUpBar>(true);Check(bar.buttons[2].transform.GetSiblingIndex()<bar.buttons[1].transform.GetSiblingIndex()&&bar.buttons[1].transform.GetSiblingIndex()<bar.buttons[0].transform.GetSiblingIndex(),"Authored order is Blast, Hint, Merge with semantic arrays intact");
                    Check(bar.iconStates[0].normalSprite==powers.settings.colorMergeIcon&&powers.settings.colorMergeIcon!=null,"Supplied Merge sprite assigned to inspector/state system");
                    stock=PowerUpInventory.Quantity(PowerUpKind.ColorMerge);moves=game.MoveCount;score=game.Score;
                    powers.Select(PowerUpKind.ColorMerge);Check(powers.State==PowerUpState.MergeSource,"Source selection starts");
                    var camera=game.PowerUpCamera;var cameraBefore=camera.CapturePersistentState();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                    typeof(OrbitCameraController).GetMethod("Orbit",flags).Invoke(camera,new object[]{new Vector2(30,10)});typeof(OrbitCameraController).GetMethod("Pan",flags).Invoke(camera,new object[]{new Vector2(20,10)});typeof(OrbitCameraController).GetMethod("Zoom",flags).Invoke(camera,new object[]{-.25f});
                    var cameraAfter=camera.CapturePersistentState();Check(cameraAfter.yaw!=cameraBefore.yaw&&cameraAfter.targetPosition!=cameraBefore.targetPosition&&cameraAfter.distance!=cameraBefore.distance&&powers.State==PowerUpState.MergeSource,"Rotate, pan and zoom remain available during Merge selection");camera.RestorePersistentState(cameraBefore);
                    game.SelectColor(5);Check(powers.State==PowerUpState.MergeSource,"Absent source rejected");powers.CancelActivePowerUp();
                    powers.Select(PowerUpKind.ColorMerge);game.SelectColor(0);game.SelectColor(5);Check(powers.State==PowerUpState.MergeDestination,"Absent destination rejected");game.SelectColor(0);Check(powers.State==PowerUpState.MergeDestination,"Identical destination rejected");powers.CancelActivePowerUp();
                    powers.Select(PowerUpKind.ColorMerge);game.SelectColor(0);game.SelectColor(1);Check(powers.State==PowerUpState.MergeConfirmation&&game.IsGamePaused&&game.SelectedColorIndex==1,"Valid palette pair selects the destination and opens a paused confirmation");
                    ui.GetComponentsInChildren<UIActionBinding>(true).Single(b=>b.action==UIAction.CancelColorMerge).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    Check(!game.IsGamePaused&&!game.ColorMergeUsed&&PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==stock,"All cancellation stages are free, resume gameplay and do not spend the attempt use");
                    powers.Select(PowerUpKind.ColorMerge);powers.Select(PowerUpKind.ColorBlast);Check(powers.SelectedKind==PowerUpKind.ColorBlast,"Switching power safely cancels pending Merge");powers.CancelActivePowerUp();
                    before=game.CapturePowerUpCheckpoint().board;colorsBefore=board.ActiveCells.Select(c=>c.ColorIndex).ToArray();regionsBeforeMerge=board.ScoreRegionCount;
                    if(game.CurrentAchievementAttempt!=null){game.CurrentAchievementAttempt.eligible=true;game.CurrentAchievementAttempt.ineligibleReason=null;}
                    long uses=AchievementService.Instance.Engine.Statistics().powerUses[0];
                    authoredMergeDuration=powers.settings.colorMerge.animationDuration;powers.settings.colorMerge.animationDuration=.8f;
                    mergeSample=board.ActiveCells.First(c=>c.ColorIndex==0);mergeLastSample=board.ActiveCells.Last(c=>c.ColorIndex==0);sawMergeTransition=sawMergeStagger=false;
                    powers.Select(PowerUpKind.ColorMerge);game.SelectColor(0);game.SelectColor(1);
                    ui.GetComponentsInChildren<UIActionBinding>(true).Single(b=>b.action==UIAction.ConfirmColorMerge).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    Check(powers.IsExecuting&&game.ColorMergeUsed,"Actual authored confirmation button commits Merge");
                    Check(!ui.ColorMergeConfirmationHoldingPause&&!ui.GetComponentsInChildren<UIActionBinding>(true).Single(b=>b.action==UIAction.ConfirmColorMerge).gameObject.activeInHierarchy,"Confirmation closes before Merge presentation starts");
                    Check(board.MergeVisualsPending&&Displayed(mergeSample)==board.PaletteColor(0),"Logical Merge commits while source colors remain visible until the next frame");
                    System.Threading.Thread.Sleep(1000); // Simulate a transaction frame longer than the effect.
                    Check(Displayed(mergeSample)==board.PaletteColor(0)&&!game.CanInteract,"Slow commit frame cannot consume the deferred animation or unlock input");
                    Check(board.ActiveCells.Select((c,i)=>c.ColorIndex==(colorsBefore[i]==0?1:colorsBefore[i])).All(v=>v),"Every source cube on all faces/disconnected regions changes, with other colors untouched");
                    Check(!board.HasColor(0)&&board.HasColor(1)&&board.TotalVoxelCount==colorsBefore.Length,"Source eliminated without adding/removing cubes");
                    Check(game.MoveCount==moves&&game.Score==score,"Merge awards zero direct score and consumes zero moves");
                    Check(PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==stock-1&&game.ColorMergeUsed,"Exactly one inventory and one sticky attempt use consumed");
                    Check(AchievementService.Instance.Engine.Statistics().powerUses[0]==uses+1,"One successful Merge contributes one eligible achievement action");
                    Check(game.CurrentAchievementAttempt.lastAction.merged==regionsBeforeMerge-board.ScoreRegionCount&&game.CurrentAchievementAttempt.lastAction.rawMerged==regionsBeforeMerge-board.ScoreRegionCount,"Merge achievement region joins agree with the rebuilt graph across disconnected sources");
                    Check(!powers.ConfirmMerge()&&!game.CommitColorMerge(1,2,powers.settings),"Rapid/repeated confirmations cannot commit a second operation");
                    powers.Select(PowerUpKind.ColorMerge);Check(!ui.GetComponentInChildren<EconomyUI>(true).IsOpen,"Already-used Merge does not open purchase popup");
                    Check(board.TryCreateSolverSnapshot(out var snapshot)&&RegionGraph.TryBuild(snapshot,out var graph)&&graph.RegionCount==board.ScoreRegionCount,"Solver and score receive the rebuilt region graph");stage=2;return;
                }
                if(stage==2)
                {
                    ObserveMerge();if(!Ready())return;
                    Check(sawMergeTransition&&Displayed(mergeSample)==board.PaletteColor(1),"Merge visibly interpolates after a slow transaction and settles on the destination");
                    Check(!board.MergeVisualsPending,"Deferred Merge presentation finishes cleanly");
                    Check(sawMergeStagger&&Displayed(mergeLastSample)==board.PaletteColor(1),"Blocks transition at staggered times and input waits for the last block");
                    Check(board.LastRecolorAnimationDuration>powers.settings.colorMerge.animationDuration&&board.LastRecolorAnimationDuration<=powers.settings.colorMerge.animationDuration+powers.settings.mergeMaximumStaggerDuration+.001f,"Stagger duration is included in completion timing and bounded on large boards");
                    powers.settings.colorMerge.animationDuration=authoredMergeDuration;
                    Check(powers.TryUndo(),"Complete Merge is one Undo action");stage=3;return;
                }
                if(stage==3)
                {
                    if(!Ready())return;
                    Check(SessionPersistence.BoardHash(game.CapturePowerUpCheckpoint().board)==SessionPersistence.BoardHash(before),"Undo restores every original color/coverage in one operation");
                    Check(game.ColorMergeUsed&&PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==stock-1,"Undo never refunds Merge or resets its per-attempt use");
                    Check(SessionPersistence.TryLoad(out var saved)&&saved.powerUpAttempt.mergeUsed,"Session durably stores Merge restriction");
                    var cold=NewRoot("merge-cold-");foreach(string file in Directory.GetFiles(root,"*",SearchOption.AllDirectories)){string target=Path.Combine(cold,file.Substring(root.Length+1));Directory.CreateDirectory(Path.GetDirectoryName(target));File.Copy(file,target);}
                    File.WriteAllText("/tmp/FloodMergeUsedRoot.txt",cold);
                    Check(game.ContinueSavedGame(),"Ordinary Continue loads Merge/Undo checkpoint");ui.EnterTutorialHUD();stage=4;return;
                }
                if(stage==4)
                {
                    if(!Ready())return;Check(game.ColorMergeUsed,"Continue retains Merge restriction");
                    int uses=game.PowerUpsUsed(PowerUpKind.ColorMerge);int solverStock=AutoSolverInventory.Count;
                    for(int i=0;i<PowerUpSettings.KindCount;i++)
                    {
                        var kind=(PowerUpKind)i;
                        Check(PowerUpInventory.Add(kind,i%2==0?10:-PowerUpInventory.Quantity(kind)),"Mixed high/empty developer stock prepared");
                    }
                    ui.RefillDevelopmentPowerUps();
                    for(int i=0;i<PowerUpSettings.KindCount;i++)Check(PowerUpInventory.Quantity((PowerUpKind)i)==powers.settings.Definition((PowerUpKind)i).startingQuantity,"Development panel refill restores starting stock, including Undo, instead of capacity");
                    Check(!game.ColorMergeUsed&&game.PowerUpsUsed(PowerUpKind.ColorMerge)==uses,"Refill resets only Merge's use restriction and preserves actual usage statistics");
                    Check(AutoSolverInventory.Count==solverStock,"Regular power-up refill leaves independent solver stock unchanged");
                    Check(SessionPersistence.TryLoad(out var refilled)&&!refilled.powerUpAttempt.mergeUsed,"Reset Merge availability is saved");
                    Check(game.ContinueSavedGame(),"Continue reloads developer-refilled attempt");ui.EnterTutorialHUD();stage=40;return;
                }
                if(stage==40)
                {
                    if(!Ready())return;Check(!game.ColorMergeUsed&&powers.Available(PowerUpKind.ColorMerge),"Continue retains refilled Merge availability");
                    powers.Select(PowerUpKind.ColorMerge);game.SelectColor(0);game.SelectColor(1);
                    Check(powers.ConfirmMerge(),"Refill allows another actual Merge in the same attempt");stage=41;return;
                }
                if(stage==41)
                {
                    if(!Ready())return;Check(game.ColorMergeUsed,"Repeated Merge consumes the refreshed use restriction");
                    powers.RefillAll();Check(!game.ColorMergeUsed,"Inspector refill uses the same reset behavior");
                    stock=PowerUpInventory.Quantity(PowerUpKind.ColorMerge);
                    ui.ExecuteAuthoredAction(UIAction.Restart,0);stage=5;return;
                }
                if(stage==5)
                {
                    if(!Ready())return;Check(!game.ColorMergeUsed&&PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==stock,"A genuinely new attempt resets only the use restriction");
                    Check(File.ReadAllText(SessionPersistence.LevelPath(0,0,1))==originalDefinition,"Power actions and restart never regenerate/rebalance the level");
                    var fixture=PowerUpInventory.ReadIsolatedTestProfile(root);fixture.economy.coins=1000;fixture.economy.diamonds=50;
                    int stored=fixture.stock[0];fixture.stock[0]=0;
                    Check(PowerUpInventory.SaveIsolatedTestProfile(root,fixture.economy,fixture.stock,out _),"Isolated purchase balances set");
                    powers.Select(PowerUpKind.ColorMerge);var purchase=ui.GetComponentInChildren<EconomyUI>(true);
                    Check(purchase.IsOpen&&purchase.powerName.text=="Color Merge"&&purchase.coinPrice.text=="200"&&purchase.diamondPrice.text=="10","Zero stock opens the correct existing replenishment popup with Merge prices");
                    Check(!purchase.watchAd.interactable&&!game.ColorMergeUsed,"Watch Ad remains a placeholder and acquisition does not activate Merge");
                    purchase.CloseForNavigation();game.ResumeGame();fixture.stock[0]=stored;Check(PowerUpInventory.SaveIsolatedTestProfile(root,fixture.economy,fixture.stock,out _),"Stock restored without changing developer provenance");
                    foreach(var currency in new[]{Currency.Coins,Currency.Diamonds})
                    {
                        int n=PowerUpInventory.Quantity(PowerUpKind.ColorMerge);long coins=EconomyService.Coins,gems=EconomyService.Diamonds;
                        Check(EconomyService.CreatePurchaseOffer(game,0,out var token,out var revision,out _)&&EconomyService.Purchase(0,currency,revision,token,out _),"Merge purchase with "+currency);
                        Check(PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==n+1&&EconomyService.Coins==coins-(currency==Currency.Coins?200:0)&&EconomyService.Diamonds==gems-(currency==Currency.Diamonds?10:0),"Purchase spends configured price and adds exactly one");
                        Check(powers.SelectedKind==null&&!game.ColorMergeUsed,"Purchase never automatically activates Merge");
                    }
                    Check(EconomyService.Config.coinPrices[1]==80&&EconomyService.Config.coinPrices[2]==120&&EconomyService.Config.diamondPrices[1]==4&&EconomyService.Config.diamondPrices[2]==7,"Other power-up prices unchanged");
                    Fixture(true);stock=PowerUpInventory.Quantity(PowerUpKind.ColorMerge);
                    FloodFill.ThreeD.Audio.AudioSignals.ResultScheduled+=won=>{if(won)winSignals++;};
                    mergeSample=board.ActiveCells.First(c=>c.ColorIndex==0);mergeLastSample=board.ActiveCells.Last(c=>c.ColorIndex==0);sawMergeTransition=sawMergeStagger=false;
                    powers.settings.colorMerge.animationDuration=.8f;
                    powers.Select(PowerUpKind.ColorMerge);game.SelectColor(0);game.SelectColor(1);Check(powers.ConfirmMerge(),"Merge can commit the final two colors");
                    Check(board.MergeVisualsPending&&!game.IsResultReady,"Winning Merge waits for the deferred effect before results");stage=6;return;
                }
                if(stage==6)
                {
                    ObserveMerge();if(!game.IsResultReady)return;
                    Check(sawMergeTransition&&sawMergeStagger&&Displayed(mergeSample)==board.PaletteColor(1)&&Displayed(mergeLastSample)==board.PaletteColor(1),"Winning Merge completes every staggered block before victory results");
                    powers.settings.colorMerge.animationDuration=authoredMergeDuration;
                    Check(game.State==GameManager.GameState.Won&&winSignals==1,"Normal victory fires exactly once after transition");
                    Check(!game.EconomyAttempt.autoSolverUsed&&PowerUpInventory.Quantity(PowerUpKind.ColorMerge)==stock-1,"Regular assisted completion remains separate from Auto Solver");
                    VerifyGeometry(powers.settings);
                    game.ReturnToMenu();
                    Check(powers.RefillStartingPowerUps()&&!game.ColorMergeUsed,"Refill also succeeds from the menu after the finished session was removed");
                    File.WriteAllText("/tmp/FloodPowerUpVerification.txt","PASS: "+checks+" checks. Whole-color Merge, input/confirmation/cancel, inventory, once-per-attempt, Undo, Continue, restart, purchases, achievements, migration, victory and representative small/large mode/difficulty boards. No device build was run.");
                    EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodPowerUpVerification.txt","FAIL after "+checks+" at stage "+stage+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static void VerifyGeometry(PowerUpSettings settings)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/FloodFill/Prefabs/VoxelCell3D.prefab").GetComponent<VoxelCell>();
            foreach(var mode in new[]{VoxelBoardManager.VoxelVolumeMode.HollowCube,VoxelBoardManager.VoxelVolumeMode.Procedural,VoxelBoardManager.VoxelVolumeMode.Items})
            foreach(int size in new[]{4,20})foreach(int difficulty in new[]{0,1,2,3})
            {
                var root=new GameObject("Merge geometry fixture");var board=root.AddComponent<VoxelBoardManager>();var cells=new GameObject("Cells").transform;cells.SetParent(root.transform);
                board.Configure(cells,prefab,size,size,size,1,.01f,mode);board.NumberedLevelSeed=1313+difficulty*104729;
                Check(board.GenerateBoard(game.TutorialPalette),"Mode/size/difficulty fixture generates");
                int source=board.StartingVoxel.ColorIndex;int destination=board.ActiveCells.First(c=>c.ColorIndex!=source).ColorIndex;
                var prior=board.ActiveCells.Select(c=>c.ColorIndex).ToArray();Check(board.TryMergeColors(source,destination,settings),"Global Merge accepted in "+mode+" / "+size);
                Check(board.ActiveCells.Select((c,i)=>c.ColorIndex==(prior[i]==source?destination:prior[i])).All(v=>v),"Whole object recolored correctly");
                Check(board.TryCreateSolverSnapshot(out var snapshot)&&RegionGraph.TryBuild(snapshot,out var graph)&&graph.RegionCount==board.ScoreRegionCount,"Region count remains consistent");
                board.ClearPool();UnityEngine.Object.DestroyImmediate(root);
            }
        }
        public static void CompilePlayerRuntimeBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable project required");
            var options=new UnityEditor.Build.Player.ScriptCompilationSettings{group=BuildTargetGroup.Android,target=BuildTarget.Android,options=UnityEditor.Build.Player.ScriptCompilationOptions.None};
            Directory.CreateDirectory("/tmp/FloodMergePlayerScripts");var result=UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(options,"/tmp/FloodMergePlayerScripts");
            if(result.assemblies==null||result.assemblies.Count==0)throw new Exception("No Android script assemblies");
            File.WriteAllText("/tmp/FloodPowerUpPlayerCompilation.txt","PASS: Android production scripts compiled: "+result.assemblies.Count+" assemblies. Script compilation only; no APK/device validation.");
            EditorApplication.Exit(0);
        }
    }
}
