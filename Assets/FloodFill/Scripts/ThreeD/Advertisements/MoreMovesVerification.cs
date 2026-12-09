#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Audio;
using FloodFill.ThreeD.Economy;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Solver;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace FloodFill.ThreeD.Advertisements
{
    public static class MoreMovesVerification
    {
        static readonly Stack<IEnumerator> routines=new Stack<IEnumerator>();static double deadline;static int checks;
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        static double Now=>EditorApplication.timeSinceStartup;
        static object Get(object value,string name)=>value.GetType().GetField(name,Flags).GetValue(value);
        static AudioSource Source(AudioManager audio){var voice=Get(audio,"spreadVoice");return voice==null?null:(AudioSource)Get(voice,"Source");}
        static void UpdateWave(AudioManager audio)=>typeof(AudioManager).GetMethod("UpdateFlood",Flags).Invoke(audio,null);
        static void Check(bool value,string text){if(!value)throw new Exception(text);checks++;Debug.Log("[More Moves Verify] "+text);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable verification project required");
            typeof(AdvertisementVerification).GetMethod("Rules",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
            PlayerSettings.companyName="FloodFillVerification";PlayerSettings.productName="MoreMovesVerification";
            string profile=Path.Combine(ProfilePaths.TestBase,"more-moves-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(profile);ProfilePaths.SetEditorTestRoot(profile);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();EconomyService.Ensure();FloodFill.ThreeD.Tutorial.TutorialStartup.Store(new FloodFill.ThreeD.Tutorial.TutorialProfile{completed=true,migrated=true});
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;EditorSceneManager.playModeStartScene=null;EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");routines.Clear();routines.Push(Run());deadline=Now+120;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static void Tick()
        {
            try{if(Now>deadline)throw new Exception("More Moves verification timeout");if(!Application.isPlaying)return;EditorApplication.QueuePlayerLoopUpdate();while(routines.Count>0){var top=routines.Peek();if(!top.MoveNext()){routines.Pop();continue;}if(top.Current is IEnumerator nested){routines.Push(nested);continue;}return;}File.WriteAllText("/tmp/MoreMovesVerification.txt","PASS: "+checks+" checks. Actual loss, authored button, rewarded completion/cancellation/failure, duplicate callbacks, preserved board/moves, continued play, persisted recovery and legacy ledger migration.");EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);}
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/MoreMovesVerification.txt","FAIL after "+checks+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        static IEnumerator Wait(float seconds){double end=Now+seconds;while(Now<end)yield return null;}
        sealed class Consent:IConsentGateway
        {
            public bool CanRequest=>true;public bool PrivacyRequired=>false;public string Status=>"Verification";
            public void Update(AdvertisementConfiguration c,bool d,Action<string> done)=>done(null);
            public void Form(bool p,Action<string> done)=>done(null);public void Reset(){}
        }
        sealed class Provider:IAdvertisementProvider
        {
            public Handle shown;
            public void Initialize(Action done)=>done();
            public void Load(string unit,bool interstitial,Action<IAdvertisementHandle,string> done)=>done(new Handle(this),null);
        }
        sealed class Handle:IAdvertisementHandle
        {
            Provider owner;public Action earned;public Action<string> close;bool ready=true;
            public Handle(Provider p){owner=p;}public bool Ready=>ready;
            public void Show(Action e,Action<string> c){earned=e;close=c;owner.shown=this;ready=false;}public void Dispose(){ready=false;}
        }
        static IEnumerator Ready(AdvertisementService ads)
        {while(!ads.RewardAvailable(5,out _)){ads.PumpVerification();ads.AdvanceVerification(2);yield return null;}}
        static IEnumerator Lose(GameManager game)
        {
            while(!game.CanInteract)yield return null;
            // Batch attempts are deliberately excluded by production policy. This
            // isolated fixture opts in to verify post-revive achievement recovery.
            game.CurrentAchievementAttempt.eligible=true;game.CurrentAchievementAttempt.ineligibleReason=null;
            var absent=Enumerable.Range(0,game.PowerUpColorCount).Where(i=>!game.BoardManager.HasColor(i)).Take(2).ToArray();if(absent.Length!=2)absent=new[]{0,1};
            int i=0;while(game.State==GameManager.GameState.Playing){if(game.CanInteract){game.SelectColor(absent[i++%2]);typeof(GameManager).GetMethod("HandleVoxelClicked",Flags).Invoke(game,new object[]{game.BoardManager.StartingVoxel});}yield return null;}
            while(!game.IsResultReady)yield return null;
        }
        static IEnumerator Run()
        {
            MobileUI ui;GameManager game;while((ui=Object.FindAnyObjectByType<MobileUI>())==null||!ui.IsBuilt||(game=Object.FindAnyObjectByType<GameManager>())==null||!game.IsReady)yield return null;
            var ads=AdvertisementService.Instance;var config=Object.Instantiate(AdvertisementConfiguration.Asset);config.interstitialEnabled=false;var provider=new Provider();ads.ConfigureVerification(config,provider,new Consent());
            Check(config.android.productionRewarded[5]=="ca-app-pub-5975876824733810/7502439582","Supplied Android More Moves ad unit is configured");
            Check(config.Unit(RuntimePlatform.OSXEditor,false,5)==config.android.testRewarded,"Editor More Moves uses only official test ads");
            var audio=AudioManager.Instance;audio.SetSfxEnabled(true);audio.SetMasterVolume(.4f);audio.SetSfxVolume(.4f);
            int failures=audio.SoundStartCount(Sound.LevelFailed);
            ui.StartSelectedLevel(0,0,1);yield return Lose(game);yield return Wait(.4f);yield return Ready(ads);
            var button=ui.GetComponentInChildren<OutOfMovesPopup>(true).GetComponentsInChildren<UIActionBinding>(true).Single(b=>b.action==UIAction.WatchMoreMovesAdvertisement).GetComponent<UnityEngine.UI.Button>();
            Check(game.CanRewardMoreMoves&&button.interactable,"Authored Get More Moves button is wired and available on an actual loss");
            Check(audio.SoundStartCount(Sound.LevelFailed)==failures+1,"First loss plays its result sound exactly once");
            int levelStarts=audio.SoundStartCount(Sound.LevelStarted);
            int budget=game.CurrentMoveBudget,used=game.MoveCount,captured=game.BoardManager.CapturedVoxelCount;string attempt=game.EconomyAttempt.id;
            var cells=game.BoardManager.ActiveCells.ToArray();var colors=cells.Select(c=>c.ColorIndex).ToArray();
            button.onClick.Invoke();Check(ads.FullScreenActive&&provider.shown!=null,"Click opens rewarded placement through shared ad service");var cancel=provider.shown;
            button.onClick.Invoke();Check(provider.shown==cancel,"Rapid taps cannot open another ad");cancel.close(null);ads.PumpVerification();
            Check(!ads.FullScreenActive&&game.State==GameManager.GameState.Lost&&game.CurrentMoveBudget==budget,"Cancellation grants no moves and leaves result visible");
            yield return Ready(ads);button.onClick.Invoke();var failure=provider.shown;failure.close("Simulated display failure");ads.PumpVerification();
            Check(game.State==GameManager.GameState.Lost&&game.CurrentMoveBudget==budget,"Failed ad grants nothing");
            yield return Ready(ads);button.onClick.Invoke();var success=provider.shown;success.earned();success.earned();ads.PumpVerification();
            Check(AdvertisementLedger.Data.completed[5]==1,"Duplicate earned callbacks count one rewarded transaction");
            Check(SessionPersistence.TryLoad(out var saved)&&saved.currentMoveBudget==budget+5&&saved.gameState==(int)GameManager.GameState.Playing,"Earned moves are durably saved before the ad closes");
            Check(game.State==GameManager.GameState.Lost,"Game waits for native ad closure before resuming");
            success.close(null);ads.PumpVerification();yield return null;
            Check(game.State==GameManager.GameState.Playing&&game.CurrentMoveBudget==budget+5&&game.MoveCount==used,"Ad close resumes with exactly five extra moves and unchanged used moves");
            Check(game.EconomyAttempt.id==attempt&&game.BoardManager.CapturedVoxelCount==captured&&cells.SequenceEqual(game.BoardManager.ActiveCells)&&colors.SequenceEqual(cells.Select(c=>c.ColorIndex)),"Resume preserves attempt, every voxel object, board colors and capture progress");
            Check(!ui.GetComponentInChildren<OutOfMovesPopup>(true).gameObject.activeInHierarchy&&game.CanInteract,"Result closes and board accepts input again");
            Check(!(bool)Get(audio,"resultHandled")&&(float)Get(audio,"duckTarget")==1f,"Rewarded continuation rearms result audio and releases result music ducking");
            Check(audio.SoundStartCount(Sound.LevelStarted)==levelStarts,"Rewarded continuation does not replay level-start audio");
            Check(!game.ScoringAttempt.finalized&&game.ScoringAttempt.moveAllowance==budget+5,"Scoring is reopened with the new saved allowance");
            var receipt=FloodFill.ThreeD.Achievements.AchievementService.Instance.Engine.Data.receipts.Find(x=>x.attemptId==game.CurrentAchievementAttempt.id);
            Check(receipt!=null&&!receipt.terminal,"Achievement attempt is reopened so subsequent completion can count");
            Check((bool)typeof(GameManager).GetMethod("TryRestoreSavedSessionCore",Flags).Invoke(game,null),"Rewarded checkpoint restores successfully");
            Check((int)Get(game,"rewardedResumeCount")==1,"Used reward survives saved-session restoration");
            yield return Lose(game);yield return Wait(.4f);yield return Ready(ads);ui.RefreshAdvertisementsUI();
            Check(audio.SoundStartCount(Sound.LevelFailed)==failures+2,"Second loss after rewarded continuation plays its own sound (starts="+audio.SoundStartCount(Sound.LevelFailed)+", expected="+(failures+2)+", pending="+Get(audio,"resultPending")+")");
            ui.RefreshAdvertisementsUI();game.RefreshPowerUpUI();yield return Wait(.2f);
            Check(audio.SoundStartCount(Sound.LevelFailed)==failures+2,"Refreshing the second result never duplicates its sound");
            Check(game.MoveCount==used+5&&game.CurrentMoveBudget==budget+5,"All five granted moves can actually be played");
            Check(!game.CanRewardMoreMoves&&!button.interactable,"Second failure disables Get More Moves for the same attempt");
            var previous=provider.shown;button.onClick.Invoke();
            Check(provider.shown==previous&&!ads.FullScreenActive&&!ads.ShowRewarded(RewardPlacement.MoreMoves,ui),"UI and direct ad requests cannot bypass the one-use limit");
            Check(AdvertisementLedger.Begin(config,5,DateTime.UtcNow,game.EconomyAttempt.id)==null,"Reward reservation also rejects an already-revived attempt");
            Check(SessionPersistence.TryLoad(out saved)&&saved.currentMoveBudget==budget+5&&saved.rewardedResumeCount==1,"Blocked retries preserve the saved move allowance and usage");
            game.RestartCurrentGame();while(!game.CanInteract)yield return null;
            game.BoardManager.TryCreateSolverSnapshot(out var initial);RegionGraph.TryBuild(initial,out var initialGraph);var initialPlan=MoveSolver.Solve(initialGraph,new MoveSolverSettings(),true);
            for(int i=0;i<initialPlan.BestMoveCount-1;i++)
            {
                while(!game.CanInteract)yield return null;
                var cell=game.BoardManager.CellAtLogical(initialGraph.RepresentativeLogicalIndices[initialPlan.BestRegionSequence[i]]);
                game.SelectColor(initialPlan.BestColorSequence[i]);typeof(GameManager).GetMethod("HandleVoxelClicked",Flags).Invoke(game,new object[]{cell});yield return null;
            }
            yield return Lose(game);yield return Wait(.4f);yield return Ready(ads);ui.RefreshAdvertisementsUI();
            Check(game.CanRewardMoreMoves&&button.interactable,"Restart resets the reward entitlement and re-enables the button on failure");
            button.onClick.Invoke();success=provider.shown;success.close(null);ads.PumpVerification();success.earned();ads.PumpVerification();yield return null;
            Check(game.State==GameManager.GameState.Playing,"Fresh attempt rewards still handle earned callbacks arriving after ad closure");
            Check(game.BoardManager.TryCreateSolverSnapshot(out var snapshot),"Read resumed board for final completion check");
            RegionGraph.TryBuild(snapshot,out var graph);var solution=MoveSolver.Solve(graph,new MoveSolverSettings(),true);
            Check(solution.SolutionValidated&&solution.BestMoveCount<=game.CurrentMoveBudget-game.MoveCount,"Resumed level has a validated solution inside its remaining moves");
            int wins=audio.SoundStartCount(Sound.LevelCompleted);
            for(int i=0;i<solution.BestMoveCount;i++)
            {
                while(!game.CanInteract)yield return null;
                var cell=game.BoardManager.CellAtLogical(graph.RepresentativeLogicalIndices[solution.BestRegionSequence[i]]);
                game.SelectColor(solution.BestColorSequence[i]);typeof(GameManager).GetMethod("HandleVoxelClicked",Flags).Invoke(game,new object[]{cell});yield return null;
            }
            while(!game.IsResultReady)yield return null;
            yield return Wait(.2f);
            Check(audio.SoundStartCount(Sound.LevelCompleted)==wins+1,"Winning after a rewarded continuation also plays its result sound");
            Check(game.State==GameManager.GameState.Won&&game.BoardManager.IsFullyCaptured,"Revived attempt completes normally and displays victory");
            Check(LevelProgression.Get(game.NumberedMode,game.CurrentAchievementAttempt.difficulty,game.NumberedLevel).completed,"Revived win records level progression");
            Check(FloodFill.ThreeD.Achievements.AchievementService.Instance.Engine.Level(game.CurrentAchievementAttempt.key).completed,"Revived win records achievements: level="+game.NumberedLevel+" eligible="+game.CurrentAchievementAttempt.eligible+" reason="+game.CurrentAchievementAttempt.ineligibleReason);
            PowerUpInventory.TransactEconomy(s=>{s.advertisements.completed=new int[5];s.advertisements.total=0;return true;},out _);
            Check(AdvertisementLedger.Ensure(DateTime.UtcNow)&&AdvertisementLedger.Data.completed.Length==6,"Existing five-placement ad saves migrate safely");
            ads.DeveloperResetCounters(false);Check(AdvertisementLedger.Data.total==0&&AdvertisementLedger.Data.completed.All(n=>n==0),"Developer reset clears all six reward counters");
        }
    }
}
#endif
