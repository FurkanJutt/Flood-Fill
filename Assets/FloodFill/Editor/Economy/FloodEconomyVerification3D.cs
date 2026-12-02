using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Solver;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.EditorTools
{
    /// <summary>Explicit isolated play-mode verification, never the current player's profile.</summary>
    public static class FloodEconomyVerification3D
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static FloodFillMobileUI3D ui;
        private static FloodFillGameManager3D game;
        private static FloodEconomyUI3D view;
        private static FloodAchievementService service;
        private static string root,normalCatalog,firstRewardId,firstRewardContents,hiddenTier,definitionBytes,technicalActivation,claimMarkerFailurePath;
        private static int stage,checks,purchaseIndex,move,run=1;
        private static double deadline,waitUntil,elapsedBefore;
        private static long coinsBefore,diamondsBefore,expectedCoins,expectedDiamonds;
        private static int[] stockBefore,representatives;
        private static FloodFillSolverResult plan;
        private static bool cleanupWarning;
        private static readonly int[] Kinds={0,0,1,1,2,2,3};
        private static readonly FloodCurrency3D[] Currencies={FloodCurrency3D.Coins,FloodCurrency3D.Diamonds,FloodCurrency3D.Coins,FloodCurrency3D.Diamonds,FloodCurrency3D.Coins,FloodCurrency3D.Diamonds,FloodCurrency3D.Diamonds};
        private static void Check(bool ok,string label){checks++;if(!ok)throw new Exception(label+" [stage "+stage+"]");}
        private static bool Ready=>game!=null&&!game.IsLoading&&game.CanInteract&&Time.time>=game.BoardManager.VisualsSettledAt;
        private static Button AutoButton=>ui.GetComponentsInChildren<FloodFillUIAction3D>(true).Single(a=>a.action==FloodFillUIAction.PromptAutoSolver).GetComponent<Button>();
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use an isolated /tmp project copy.");
            normalCatalog=PlayerPrefs.GetString("FloodFill3D.LevelCatalog.v1","");
            VerifyLegacyMigration();
            root=Path.Combine(FloodProfilePaths3D.TestBase,"runtime-"+Guid.NewGuid().ToString("N"));FloodProfilePaths3D.SetEditorTestRoot(root);
            FloodPowerUpInventory3D.ResetCacheForVerification();FloodLevelProgression3D.Reload();
            File.WriteAllText("/tmp/FloodEconomyVerificationProfile.txt",root);
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");
            deadline=EditorApplication.timeSinceStartup+420;Application.logMessageReceived+=Log;EditorApplication.playModeStateChanged+=PlayState;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static void VerifyLegacyMigration()
        {
            string legacy=Path.Combine(FloodProfilePaths3D.TestBase,"migration-"+Guid.NewGuid().ToString("N"));FloodProfilePaths3D.SetEditorTestRoot(legacy);Directory.CreateDirectory(legacy);
            var catalog=new FloodLevelProgression3D.Catalog();catalog.levels[0]=new FloodLevelProgression3D.Result{completed=true,stars=2,bestMoves=8,earnedGoalIds=new[]{"legacy.goal"}};
            PlayerPrefs.SetString(FloodProfilePaths3D.Key("FloodFill3D.LevelCatalog.v1"),JsonUtility.ToJson(catalog));PlayerPrefs.SetInt(FloodProfilePaths3D.Key("FloodFill3D.AutoSolverCount.v1"),2);
            File.WriteAllText(Path.Combine(legacy,"power-up-inventory-v1.json"),"{\"version\":1,\"quantities\":[7,4,2,6],\"revision\":17}");
            FloodPowerUpInventory3D.ResetCacheForVerification();FloodLevelProgression3D.Reload();Check(FloodEconomyService3D.Ensure(),"Legacy wallet migration");
            var migrated=FloodPowerUpInventory3D.ReadIsolatedTestProfile(legacy);
            Check(migrated.stock.SequenceEqual(new[]{7,4,2,6,2}),"Existing regular and Auto Solver stock preserved");
            Check(migrated.economy.coins==200&&migrated.economy.diamonds==5,"Starting wallet once, no retroactive payouts");
            var baseline=migrated.economy.levels.Single(l=>l.id=="0_0_1");Check(baseline.first&&baseline.stars==2&&baseline.goals.Contains("legacy.goal"),"Legitimate historical reward baseline");
            string bytes=File.ReadAllText(Path.Combine(legacy,"power-up-inventory-v1.json"));FloodEconomyService3D.Ensure();FloodEconomyService3D.ReconcileProgressionRewards();Check(File.ReadAllText(Path.Combine(legacy,"power-up-inventory-v1.json"))==bytes,"Repeated migration does not write or grant again");
            Check(FloodEconomyRules3D.Level(migrated.economy,FloodEconomyService3D.Config,"0_0_1",0,3,new[]{"legacy.goal"},true,true,out _)&&migrated.economy.coins==205,"Legacy improvement earns only the new star");
        }
        private static void Log(string message,string trace,LogType type){if(message.Contains("not cleaned up when closing the scene"))cleanupWarning=true;}
        private static void SetFixture(long? coins=null,long? diamonds=null,int kind=-1,int quantity=0,bool allRegularFull=false)
        {
            var copy=FloodPowerUpInventory3D.ReadIsolatedTestProfile(root);
            if(coins.HasValue)copy.economy.coins=coins.Value;if(diamonds.HasValue)copy.economy.diamonds=diamonds.Value;
            if(allRegularFull)for(int i=0;i<4;i++)copy.stock[i]=FloodEconomyService3D.Config.maximumStock[i];
            if(kind>=0)copy.stock[kind]=quantity;
            Check(FloodPowerUpInventory3D.SaveIsolatedTestProfile(root,copy.economy,copy.stock,out var error),"Isolated fixture write: "+error);
        }
        private static void DismissAll()
        {int guard=0;while(view.rewardPopup.activeSelf&&guard++<300)view.closeReward.onClick.Invoke();Check(guard<300,"Reward queue terminates");}
        private static void GrantHiddenSolver(int number)
        {
            var catalog=JsonUtility.FromJson<AchievementCatalogData>(JsonUtility.ToJson(service.Engine.Catalog));
            var d=catalog.achievements.FirstOrDefault(a=>a.id=="test.hidden.economy");
            if(d==null){d=new AchievementDefinition{id="test.hidden.economy",name="Isolated Hidden Reward",description="Isolated verification fixture.",category="General Progression",iconKey="test.icon",hidden=true,metric=AchievementMetric.WinCount};catalog.achievements.Add(d);}
            var t=new AchievementTier{id="test.hidden.economy.t"+number,description="Completed isolated fixture.",target=number,useDefaultEconomyRewards=false,rewardDiamonds=2,guaranteedPowerUps=new[]{0,0,0,0,1}};d.tiers.Add(t);hiddenTier=t.id;
            service.Engine.Reload(catalog);service.Engine.Progress(d,t).completed=true;service.EconomyRewardsChanged();FloodEconomyService3D.ReconcileAchievements(service);
            var snapshot=FloodEconomyService3D.Reward(t.id);Check(snapshot!=null&&snapshot.hidden&&snapshot.contents.powerUps[4]==1&&snapshot.contents.randomRegular==0,"Configured hidden guaranteed solver snapshot");
            DismissAll();ui.OpenEconomyReward(t.id);Check(view.rewardPopup.activeSelf,"Hidden reward opens through claim UI");view.claim.onClick.Invoke();Check(FloodEconomyService3D.Reward(t.id).claimed,"Hidden reward explicitly claimed");DismissAll();
        }
        private static void CachePlan()
        {Check(game.BoardManager.TryCreateSolverSnapshot(out var snapshot)&&FloodFillRegionGraph3D.TryBuild(snapshot,out _),"Valid board snapshot");FloodFillRegionGraph3D.TryBuild(snapshot,out var graph);representatives=graph.RepresentativeLogicalIndices;plan=game.LastSolverResult;move=0;}
        private static void StartPlayer()
        {ui.ExecuteAuthoredAction(FloodFillUIAction.PromptAutoSolver,0);ui.ExecuteAuthoredAction(FloodFillUIAction.ConfirmAutoSolver,0);}
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Economy verification timed out at "+stage);
                if(!Application.isPlaying)return;
                ui=UnityEngine.Object.FindAnyObjectByType<FloodFillMobileUI3D>();game=UnityEngine.Object.FindAnyObjectByType<FloodFillGameManager3D>();if(ui==null||!ui.IsBuilt||game==null)return;
                service=FloodAchievementService.Instance;view=ui.GetComponentInChildren<FloodEconomyUI3D>(true);if(service==null||!service.Ready||view==null)return;
                if(!string.IsNullOrEmpty(game.LoadingError))throw new Exception(game.LoadingError);
                if(stage==0)
                {
                    Check(FloodProfilePaths3D.PersistentPath==root,"Runtime file profile isolated");Check(FloodEconomyService3D.Coins==200&&FloodEconomyService3D.Diamonds==5,"Fresh wallet 200/5");
                    Check(Enumerable.Range(0,4).All(i=>FloodPowerUpInventory3D.Quantity((FloodPowerUpKind)i)==3)&&FloodAutoSolverInventory3D.Count==0,"Fresh stock 3/3/3/3/0");
                    Check(ui.GetComponentsInChildren<FloodCurrencyDisplay3D>(true).Length==3,"Three authored currency displays; no gameplay wallet HUD");
                    Check(view.rewardCards.Length==7&&view.visuals.powerUps.All(s=>s!=null)&&view.visuals.coin!=null&&view.visuals.diamond!=null,"Authored UI and icon references");
                    Check(service.Engine.Catalog.achievements.All(d=>d.tiers.All(t=>t.useDefaultEconomyRewards)),"Existing catalog defaults deserialize correctly");
                    SetFixture(1000,100);ui.StartSelectedLevel(0,0,1);stage=1;return;
                }
                if(stage==1&&Ready)
                {
                    int kind=Kinds[purchaseIndex];FloodPowerUpInventory3D.Add((FloodPowerUpKind)kind,-FloodPowerUpInventory3D.Quantity((FloodPowerUpKind)kind));coinsBefore=FloodEconomyService3D.Coins;diamondsBefore=FloodEconomyService3D.Diamonds;elapsedBefore=game.ElapsedSeconds;
                    var board=game.CapturePowerUpCheckpoint();definitionBytes=FloodFillSessionPersistence3D.BoardHash(board.board);
                    if(kind<3)ui.GetComponentInChildren<FloodPowerUpBar3D>(true).buttons[kind].onClick.Invoke();else ui.GetComponentInChildren<FloodUndoButton3D>(true).GetComponent<Button>().onClick.Invoke();
                    Check(view.replenishment.activeSelf&&game.IsGamePaused&&!game.CanInteract&&!game.PowerUpCamera.UndoInputEnabled,"Zero-stock popup pauses timer, board and camera");
                    Check(kind!=3||!view.buyCoins.gameObject.activeSelf,"Undo coin option hidden");
                    view.watchAd.onClick.Invoke();Check(FloodEconomyService3D.Coins==coinsBefore&&FloodEconomyService3D.Diamonds==diamondsBefore&&FloodPowerUpInventory3D.Quantity((FloodPowerUpKind)kind)==0,"Ad placeholder grants nothing");
                    waitUntil=EditorApplication.timeSinceStartup+.15;stage=2;return;
                }
                if(stage==2&&EditorApplication.timeSinceStartup>=waitUntil)
                {
                    Check(Math.Abs(game.ElapsedSeconds-elapsedBefore)<.001,"Popup timer stays paused");
                    int kind=Kinds[purchaseIndex];var currency=Currencies[purchaseIndex];var button=currency==FloodCurrency3D.Coins?view.buyCoins:view.buyDiamonds;int price=(currency==FloodCurrency3D.Coins?FloodEconomyService3D.Config.coinPrices:FloodEconomyService3D.Config.diamondPrices)[kind];
                    button.onClick.Invoke();button.onClick.Invoke();
                    Check(!view.replenishment.activeSelf&&game.CanInteract&&!game.IsGamePaused,"Purchase closes and restores gameplay");
                    Check(FloodPowerUpInventory3D.Quantity((FloodPowerUpKind)kind)==1,"Rapid purchase grants exactly one");Check(FloodEconomyService3D.Coins==coinsBefore-(currency==FloodCurrency3D.Coins?price:0)&&FloodEconomyService3D.Diamonds==diamondsBefore-(currency==FloodCurrency3D.Diamonds?price:0),"Correct currency deducted once");
                    Check(game.MoveCount==0&&game.PowerUps.SelectedKind==null&&FloodFillSessionPersistence3D.BoardHash(game.CapturePowerUpCheckpoint().board)==definitionBytes,"Purchase does not activate power or change board");
                    if(++purchaseIndex<Kinds.Length){stage=1;return;}stage=3;return;
                }
                if(stage==3&&Ready)
                {
                    ui.ExecuteAuthoredAction(FloodFillUIAction.PromptAutoSolver,0);Check(view.replenishment.activeSelf&&!view.buyCoins.gameObject.activeSelf&&!view.buyDiamonds.gameObject.activeSelf&&!view.watchAd.interactable&&view.adProgress.text.Contains("0/2"),"Zero-stock Auto Solver popup has only disabled ad placeholder");view.closePurchase.onClick.Invoke();
                    SetFixture(kind:0,quantity:0);Check(view.OpenPurchase(0),"Open failure fixture");string temp=FloodPowerUpInventory3D.StorePath+".tmp";Directory.CreateDirectory(temp);coinsBefore=FloodEconomyService3D.Coins;
                    view.buyCoins.onClick.Invoke();Check(view.replenishment.activeSelf&&FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.ColorSwap)==0&&FloodEconomyService3D.Coins==coinsBefore,"Real persistence failure rolls back wallet and stock");Directory.Delete(temp);view.buyCoins.onClick.Invoke();Check(!view.replenishment.activeSelf&&FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.ColorSwap)==1,"Same offer can retry after failed save");
                    SetFixture(kind:0,quantity:99);Check(FloodEconomyService3D.CreatePurchaseOffer(game,0,out var token,out var rev,out _),"Capacity offer");coinsBefore=FloodEconomyService3D.Coins;Check(!FloodEconomyService3D.Purchase(0,FloodCurrency3D.Coins,rev,token,out _)&&FloodEconomyService3D.Coins==coinsBefore,"Full inventory cannot deduct currency");FloodEconomyService3D.CancelPurchaseOffer(token);
                    SetFixture(kind:0,quantity:0);Check(view.OpenPurchase(0),"Additional pause fixture");game.PauseGame();view.closePurchase.onClick.Invoke();Check(game.IsGamePaused,"Another pause reason is respected");game.ResumeGame();
                    SetFixture(2000,200,kind:0,quantity:3);ui.OpenLevelSelection();DismissAll();GrantHiddenSolver(1);coinsBefore=FloodEconomyService3D.Coins;diamondsBefore=FloodEconomyService3D.Diamonds;
                    ui.StartSelectedLevel(0,0,1);stage=4;return;
                }
                if(stage==4&&Ready&&AutoButton.interactable){StartPlayer();stage=5;return;}
                if(stage==5)
                {
                    if(game.State==FloodFillGameManager3D.GameState.Lost)throw new Exception("Player solver failed its valid plan.");
                    if(game.State!=FloodFillGameManager3D.GameState.Won)return;
                    Check(FloodAutoSolverInventory3D.Count==0&&game.EconomyAttempt.autoSolverUsed&&!game.EconomyAttempt.development,"One legitimate player solver consumed");
                    var progress=FloodLevelProgression3D.Get(0,0,1);Check(progress.completed&&progress.stars==1&&progress.bestMoves==0&&!progress.hasCompletionTime&&progress.earnedGoalIds==null,"Solver only completes/unlocks with one star; no performance/goals");
                    Check(FloodEconomyService3D.Coins==coinsBefore&&FloodEconomyService3D.Diamonds==diamondsBefore,"Solver gives no ordinary coins/diamonds");
                    var first=service.Engine.Catalog.achievements.Single(d=>d.id=="ff3d.001");var reward=FloodEconomyService3D.Reward(first.tiers[0].id);Check(service.Engine.Progress(first,first.tiers[0]).completed&&reward!=null,"Completion-only First Steps progresses from Auto Solver");
                    Check(reward.contents.coins==0&&reward.contents.diamonds==2&&reward.contents.powerUps.Take(4).Sum()==1&&reward.contents.powerUps[4]==0,"Default single-tier frozen rewards");firstRewardId=reward.id;firstRewardContents=JsonUtility.ToJson(reward.contents);
                    Check(!view.rewardPopup.activeSelf,"Reward popup deferred during gameplay/result");ui.OpenLevelSelection();DismissAll();ui.OpenEconomyReward(reward.tierId);Check(view.rewardPopup.activeSelf&&view.claim.GetComponentInChildren<TMPro.TMP_Text>().text=="Claim Rewards","Explicit claim popup");
                    view.closeReward.onClick.Invoke();Check(!FloodEconomyService3D.Rewards.Single(r=>r.id==firstRewardId).claimed&&JsonUtility.ToJson(FloodEconomyService3D.Rewards.Single(r=>r.id==firstRewardId).contents)==firstRewardContents,"Dismiss preserves exact unclaimed contents");DismissAll();
                    SetFixture(allRegularFull:true);ui.OpenEconomyReward(reward.tierId);coinsBefore=FloodEconomyService3D.Coins;diamondsBefore=FloodEconomyService3D.Diamonds;view.claim.onClick.Invoke();Check(view.rewardPopup.activeSelf&&!FloodEconomyService3D.Rewards.Single(r=>r.id==firstRewardId).claimed&&FloodEconomyService3D.Coins==coinsBefore&&FloodEconomyService3D.Diamonds==diamondsBefore,"Capacity blocks entire claim without losing rewards");
                    int selected=Array.FindIndex(reward.contents.powerUps,q=>q>0);SetFixture(kind:selected,quantity:98);view.claim.onClick.Invoke();Check(FloodEconomyService3D.Rewards.Single(r=>r.id==firstRewardId).claimed&&FloodPowerUpInventory3D.Quantity((FloodPowerUpKind)selected)==99&&FloodEconomyService3D.Diamonds==diamondsBefore+2,"Full frozen reward claimed atomically");
                    long claimedCoins=FloodEconomyService3D.Coins,claimedDiamonds=FloodEconomyService3D.Diamonds;Check(!FloodEconomyService3D.Claim(firstRewardId,out _)&&FloodEconomyService3D.Coins==claimedCoins&&FloodEconomyService3D.Diamonds==claimedDiamonds,"Repeated claim cannot duplicate payout");DismissAll();
                    coinsBefore=FloodEconomyService3D.Coins;diamondsBefore=FloodEconomyService3D.Diamonds;ui.StartSelectedLevel(0,0,1);stage=6;return;
                }
                if(stage==6&&Ready)
                {Check(game.EconomyEligible&&!game.EconomyAttempt.autoSolverUsed,"Restart resets solver policy");game.CurrentAchievementAttempt.eligible=true;CachePlan();definitionBytes=File.ReadAllText(FloodFillSessionPersistence3D.LevelPath(0,0,1));stage=7;return;}
                if(stage==7)
                {
                    if(game.State==FloodFillGameManager3D.GameState.Won)
                    {
                        var p=FloodLevelProgression3D.Get(0,0,1);Check(p.stars==3&&p.bestMoves>0&&!p.autoSolverOnly,"Later manual win establishes proper stars/performance");
                        Check(FloodEconomyService3D.Coins==coinsBefore+35&&FloodEconomyService3D.Diamonds==diamondsBefore+(p.earnedGoalIds?.Length??0),"Later manual win earns first eligible completion, all stars, and new goals");
                        Check(File.ReadAllText(FloodFillSessionPersistence3D.LevelPath(0,0,1))==definitionBytes,"Numbered definition/goals byte-identical on replay");
                        long coins=FloodEconomyService3D.Coins,diamonds=FloodEconomyService3D.Diamonds;FloodEconomyService3D.ReconcileProgressionRewards();Check(FloodEconomyService3D.Coins==coins&&FloodEconomyService3D.Diamonds==diamonds,"Repeated progression recovery cannot duplicate rewards");
                        ui.OpenLevelSelection();DismissAll();coinsBefore=FloodEconomyService3D.Coins;diamondsBefore=FloodEconomyService3D.Diamonds;ui.StartSelectedLevel(0,0,2);stage=8;return;
                    }
                    if(!Ready)return;Check(move<plan.BestMoveCount,"Manual plan length");game.ExecuteHintMove(game.BoardManager.CellAtLogical(representatives[plan.BestRegionSequence[move]]),plan.BestColorSequence[move]);move++;return;
                }
                if(stage==8&&Ready){stockBefore=FloodPowerUpInventory3D.ReadIsolatedTestProfile(root).stock;ui.StartDevelopmentSolver();stage=9;return;}
                if(stage==9)
                {
                    if(game.State!=FloodFillGameManager3D.GameState.Won)return;
                    Check(game.EconomyAttempt.development&&FloodEconomyService3D.Coins==coinsBefore&&FloodEconomyService3D.Diamonds==diamondsBefore,"Development solver does not farm currency");
                    Check(FloodPowerUpInventory3D.ReadIsolatedTestProfile(root).stock.SequenceEqual(stockBefore),"Development playback consumes/grants no player stock");
                    Check(FloodLevelProgression3D.Get(0,0,2).developmentOnly&&FloodLevelProgression3D.Get(0,0,2).bestMoves==game.MoveCount&&FloodLevelProgression3D.Get(0,0,2).stars==game.EarnedStars,"Development clear records full testing performance without automatic currency");
                    ui.OpenLevelSelection();DismissAll();GrantHiddenSolver(2);ui.StartSelectedLevel(0,0,3);stage=10;return;
                }
                if(stage==10&&Ready&&AutoButton.interactable){StartPlayer();stage=11;return;}
                if(stage==11&&game.MoveCount>0&&game.State==FloodFillGameManager3D.GameState.Playing)
                {
                    technicalActivation=game.EconomyAttempt.solverActivationId;
                    var target=game.BoardManager.ActiveCells[0];game.BoardManager.TryPowerRecolor(target,(target.ColorIndex+1)%game.BoardManager.PaletteCount,false,game.PowerUps.settings);stage=12;return;
                }
                if(stage==12&&Ready)
                {
                    Check(FloodAutoSolverInventory3D.Count==1&&game.EconomyAttempt.autoSolverUsed,"Technical playback failure refunds once without erasing assistance");Check(!FloodEconomyService3D.EndSolver(technicalActivation,true)&&FloodAutoSolverInventory3D.Count==1,"Technical refund idempotent");
                    Check(game.UndoLastMove(),"Undo after technical interruption");stage=13;return;
                }
                if(stage==13&&Ready)
                {
                    Check(game.EconomyAttempt.autoSolverUsed&&!game.EconomyEligible,"Undo cannot erase Auto Solver assistance");game.ReturnToMenu();Check(game.ContinueSavedGame(),"Continue assisted attempt");stage=14;return;
                }
                if(stage==14&&!game.IsLoading&&game.CanSolverStep)
                {Check(game.EconomyAttempt.autoSolverUsed,"Continue preserves solver policy");ui.StartSelectedLevel(0,0,3);stage=15;return;}
                if(stage==15&&Ready&&AutoButton.interactable){StartPlayer();stage=16;return;}
                if(stage==16&&game.MoveCount>0&&game.State==FloodFillGameManager3D.GameState.Playing)
                {
                    ui.StopDevelopmentSolver();Check(FloodAutoSolverInventory3D.Count==0,"Intentional stop does not refund");ui.StartSelectedLevel(0,0,3);stage=17;return;
                }
                if(stage==17&&Ready)
                {
                    SetFixture(kind:4,quantity:1);int budget=game.CurrentMoveBudget;typeof(FloodFillGameManager3D).GetField("currentMoveBudget",Private).SetValue(game,1);
                    typeof(FloodFillMobileUI3D).GetMethod("StartPlayerAutoSolver",Private).Invoke(ui,null);waitUntil=EditorApplication.timeSinceStartup+.9;expectedCoins=budget;stage=18;return;
                }
                if(stage==18&&EditorApplication.timeSinceStartup>=waitUntil)
                {
                    if((bool)typeof(FloodFillMobileUI3D).GetField("autoSolverPlaybackActive",Private).GetValue(ui))return;
                    Check(FloodAutoSolverInventory3D.Count==1&&!game.EconomyAttempt.autoSolverUsed,"No within-budget solution consumes nothing");typeof(FloodFillGameManager3D).GetField("currentMoveBudget",Private).SetValue(game,(int)expectedCoins);game.RefreshPowerUpUI();
                    ui.OpenLevelSelection();DismissAll();var pending=FloodEconomyService3D.Rewards.FirstOrDefault(r=>r.eligible&&!r.claimed&&!r.legacyClaimAmbiguous);
                    Check(pending!=null,"Pending reward available for claim recovery fixture");
                    // Free room for every possible frozen grant; explicit edits are confined to this test profile.
                    for(int k=0;k<4;k++)SetFixture(kind:k,quantity:0);
                    ui.OpenEconomyReward(pending.tierId);claimMarkerFailurePath=service.Persistence.Path+".tmp";Directory.CreateDirectory(claimMarkerFailurePath);view.claim.onClick.Invoke();
                    Check(FloodEconomyService3D.Rewards.Single(r=>r.id==pending.id).claimed,"Wallet claim durable even if achievement marker file cannot write");DismissAll();
                    expectedCoins=FloodEconomyService3D.Coins;expectedDiamonds=FloodEconomyService3D.Diamonds;stockBefore=FloodPowerUpInventory3D.ReadIsolatedTestProfile(root).stock;
                    stage=19;EditorApplication.ExitPlaymode();return;
                }
                if(stage==20)
                {
                    Check(FloodEconomyService3D.Coins==expectedCoins&&FloodEconomyService3D.Diamonds==expectedDiamonds,"Restart preserves wallet; no starting reward or duplicate claims");
                    Check(FloodPowerUpInventory3D.ReadIsolatedTestProfile(root).stock.SequenceEqual(stockBefore),"Restart preserves full inventory");
                    var frozen=FloodEconomyService3D.Rewards.Single(r=>r.id==firstRewardId);Check(frozen.claimed&&JsonUtility.ToJson(frozen.contents)==firstRewardContents,"Frozen random reward and claim survive restart");
                    foreach(var reward in FloodEconomyService3D.Rewards.Where(r=>r.claimed&&r.eligible&&!r.legacyClaimAmbiguous))Check(service.Engine.Data.tiers.Any(t=>t.tierId==reward.tierId&&t.claimedRewardIds.Contains("economy:"+reward.id)),"Claim markers reconciled from atomic wallet receipts");
                    Check(PlayerPrefs.GetString("FloodFill3D.LevelCatalog.v1","")==normalCatalog,"Normal player progression key unchanged by isolated tests");
                    stage=21;EditorApplication.ExitPlaymode();return;
                }
            }
            catch(Exception e){Fail(e);}
        }
        private static void PlayState(PlayModeStateChange state)
        {
            if(state!=PlayModeStateChange.EnteredEditMode)return;
            try
            {
                Check(!cleanupWarning,"No scene cleanup leak");
                if(stage==19)
                {
                    if(Directory.Exists(claimMarkerFailurePath))Directory.Delete(claimMarkerFailurePath);
                    FloodPowerUpInventory3D.ResetCacheForVerification();stage=20;run++;EditorApplication.delayCall+=()=>EditorApplication.EnterPlaymode();return;
                }
                if(stage==21)
                {
                    File.WriteAllText("/tmp/FloodEconomyVerification.txt","PASS: "+checks+" Unity economy assertions; isolated legacy/new wallet migration, seven real popup purchase paths, zero-stock solver popup, disabled advertisements, pause/input/camera/timer, actual write failure rollback/retry, capacity rejection, explicit hidden/default claims, pending persistence, reward capacity, player solver policy, First Steps completion credit, later manual rewards, developer isolation, technical refund, Undo/Continue flags, intentional-stop/no-solution behavior, repeat Play Mode and claim-marker recovery.\n");
                    Cleanup();EditorApplication.Exit(0);
                }
            }
            catch(Exception e){Fail(e);}
        }
        private static void Cleanup(){EditorApplication.update-=Tick;EditorApplication.playModeStateChanged-=PlayState;Application.logMessageReceived-=Log;}
        private static void Fail(Exception error){Debug.LogException(error);File.WriteAllText("/tmp/FloodEconomyVerification.txt","FAIL: "+error);Cleanup();EditorApplication.Exit(1);}
    }
}
