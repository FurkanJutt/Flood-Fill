using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Tutorial;
using FloodFill.ThreeD.PowerUps;
using FloodFill.ThreeD.Solver;
using FloodFill.ThreeD.Economy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace FloodFill.EditorTools
{
    /// <summary>Disposable-profile verification through actual manager, board, hint and power-up commits.</summary>
    public static class TutorialVerification
    {
        static int checks, stage, lastLevel, followCount, solverStock;static double deadline;static string root,baseline,ordinary;static long coins,diamonds;static int[] stock;
        static int finalGuidanceStage,finalHintStock;static double finalGuidanceStarted;
        static VoxelBoardSaveData beforeUndo;static TutorialManager t;static GameManager game;
        static void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Disposable /tmp project required.");
            root=Path.Combine(ProfilePaths.TestBase,"tutorial-live-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);ProfilePaths.SetEditorTestRoot(root);PowerUpInventory.ResetCacheForVerification();LevelProgression.ClearProfileCache();SessionPersistence.ClearNumberedDefinitionCache();
            EditorApplication.isPaused=false;EditorSceneManager.playModeStartScene=null;EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+240;EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        static bool Ready()=>game!=null&&(game.CanInteract||game.PowerUps.State==PowerUpState.MergeConfirmation&&game.PowerUps.ui.ColorMergeConfirmationHoldingPause)&&Time.time>=game.BoardManager.VisualsSettledAt&&!game.IsUndoing;
        static void Settle(){DG.Tweening.DOTween.CompleteAll();Physics.SyncTransforms();}
        static void SolveMove()
        {
            Check(game.BoardManager.TryCreateSolverSnapshot(out var snapshot)&&RegionGraph.TryBuild(snapshot,out _),"Live board produces graph");RegionGraph.TryBuild(snapshot,out var graph);
            var result=MoveSolver.Solve(graph,new MoveSolverSettings(),false);Check(result.SolutionValidated&&result.BestMoveCount<=game.CurrentMoveBudget-game.MoveCount,"Live post-teaching board has a fitting validated continuation");
            int logical=graph.RepresentativeLogicalIndices[result.BestRegionSequence[0]];int old=game.MoveCount;game.ExecuteHintMove(game.BoardManager.CellAtLogical(logical),result.BestColorSequence[0]);Check(game.MoveCount==old+1,"Actual normal move accepted");
        }
        static void ExportColdStep(string step)
        {
            string cold=Path.Combine(ProfilePaths.TestBase,"tutorial-step-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(cold);
            foreach(string file in Directory.GetFiles(root,"*",SearchOption.AllDirectories))
            {
                string destination=Path.Combine(cold,file.Substring(root.Length+1));
                Directory.CreateDirectory(Path.GetDirectoryName(destination));File.Copy(file,destination);
            }
            File.WriteAllText("/tmp/FloodTutorialStep-"+step+".txt",cold);
            File.WriteAllText("/tmp/FloodTutorialStepCatalog-"+step+".txt",PlayerPrefs.GetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1")));
        }
        static void VerifyLiveGoalCounter()
        {
            var view=t.ui.GetComponentInChildren<FloodFill.ThreeD.Goals.SecondaryGoalsUI>(true);
            var tracker=game.SecondaryGoals;var original=tracker.Attempt.progress;
            try
            {
                tracker.Attempt.progress=Array.ConvertAll(original,p=>new FloodFill.ThreeD.Goals.SecondaryGoalProgress());
                view.Refresh();Check(view.triggerLabel.text=="GOALS 0/3","Unreached goals start at zero");
                tracker.Attempt.progress[0].met=true;tracker.Attempt.progress[1].met=true;view.Refresh();
                Check(view.triggerLabel.text=="GOALS 2/3"&&view.rowDiamonds[0].sprite==view.filledDiamond&&view.rowDiamonds[1].sprite==view.filledDiamond,"Live goal count matches the two completed diamonds before winning");
                tracker.Attempt.progress[2].failed=true;view.Refresh();Check(view.triggerLabel.text=="GOALS 2/3","Failed goals do not increase the live counter");
                tracker.Attempt.progress[2].failed=false;tracker.Attempt.progress[2].met=true;view.Refresh();Check(view.triggerLabel.text=="GOALS 3/3","All reached goals update the live counter");
                Check(LevelProgression.SecondaryStars(0,0,1)==0,"Displaying live completion does not permanently award goals before a win");
            }
            finally{tracker.Attempt.progress=original;view.Refresh();}
        }
        static void VerifyResponsivePowerUpLayout(PowerUpBar bar)
        {
            var rect=(RectTransform)bar.transform;var originalSize=rect.sizeDelta;string originalStep=t.State.step;
            t.State.step="power";
            try
            {
                // Reproduce a device HUD enabling before its canvas/parent dimensions resolve.
                bar.gameObject.SetActive(false);rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,0);
                bar.gameObject.SetActive(true);bar.Refresh();
                foreach(float width in new[]{600f,850f,1000f})
                {
                    rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width);
                    UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rect);Canvas.ForceUpdateCanvases();bar.Refresh();
                    UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
                    Check(bar.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().enabled,"Layout stays enabled after zero-width initialization and resize");
                    foreach(var button in bar.buttons)
                    {var size=((RectTransform)button.transform).rect.size;Check(size.x>100&&size.y>50&&size.x<=width/3+2,"Every reserved power-up slot recovers usable geometry");}
                    Check(bar.buttons[2].GetComponent<CanvasGroup>().alpha>0,"Introduced Color Blast remains visible");
                    foreach(int i in new[]{0,1})
                    {var group=bar.buttons[i].GetComponent<CanvasGroup>();Check(group.alpha==0&&!group.blocksRaycasts&&!group.interactable&&!bar.buttons[i].interactable,"Unintroduced slots remain invisible and cannot intercept taps");}
                    Check(bar.names[2].rectTransform.rect.width>100,"Color Blast label does not collapse into vertical letters");
                    Check(bar.quantities[2].text=="FREE"&&bar.quantities[2].textWrappingMode==TMPro.TextWrappingModes.NoWrap&&bar.quantities[2].rectTransform.rect.width>=92,"FREE quantity retains a horizontal label");
                }
                rect.sizeDelta=originalSize;UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rect);bar.Refresh();
                typeof(TutorialManager).GetMethod("Refresh",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(t,null);
                CaptureMobilePowerLayout();
            }
            finally
            {
                t.State.step=originalStep;rect.sizeDelta=originalSize;
                UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(rect);bar.Refresh();
                typeof(TutorialManager).GetMethod("Refresh",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(t,null);
            }
        }
        static void CaptureMobilePowerLayout()
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var canvas=t.ui.GetComponent<Canvas>();var camera=Camera.main;
            var mode=canvas.renderMode;var worldCamera=canvas.worldCamera;float plane=canvas.planeDistance;
            var target=camera.targetTexture;int mask=camera.cullingMask;var active=RenderTexture.active;
            var output=new RenderTexture(1080,2400,24);var image=new Texture2D(1080,2400,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=output;camera.cullingMask|=1<<5;
                canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
                canvas.GetComponent<UnityEngine.UI.CanvasScaler>()?.SendMessage("Update");Canvas.ForceUpdateCanvases();
                foreach(var fit in t.ui.GetComponentsInChildren<UIFit>())fit.SendMessage("LateUpdate");
                Canvas.ForceUpdateCanvases();t.presenter.SendMessage("LateUpdate");camera.Render();RenderTexture.active=output;
                image.ReadPixels(new Rect(0,0,1080,2400),0,0);image.Apply();File.WriteAllBytes("/tmp/FloodTutorialMobilePowerButtons.png",image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active=active;camera.targetTexture=target;camera.cullingMask=mask;
                canvas.renderMode=mode;canvas.worldCamera=worldCamera;canvas.planeDistance=plane;
                output.Release();UnityEngine.Object.DestroyImmediate(output);UnityEngine.Object.DestroyImmediate(image);
                canvas.GetComponent<UnityEngine.UI.CanvasScaler>()?.SendMessage("Update");Canvas.ForceUpdateCanvases();
                foreach(var fit in t.ui.GetComponentsInChildren<UIFit>())fit.SendMessage("LateUpdate");Canvas.ForceUpdateCanvases();
            }
        }
        static int[] Stock()=>Enumerable.Range(0,4).Select(i=>PowerUpInventory.Quantity((PowerUpKind)i)).ToArray();
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Tutorial verification timed out at stage "+stage+", step "+t?.State?.step);
                if(!Application.isPlaying)return;t=TutorialManager.Instance;if(t==null||t.game==null||t.ui==null)return;game=t.game;Settle();
                if(stage==0)
                {
                    if(!t.Active||!Ready())return;
                    Check(!TutorialStartup.ExistingProfile&&t.State.context==TutorialContext.Onboarding&&game.NumberedLevel==1,"Fresh profile routes directly to onboarding level 1");
                    Check(EconomyService.Coins==EconomyService.Config.startingCoins,"Normal initial currency exactly once");
                    Check(!TutorialPolicy.Visible(PowerUpKind.ColorMerge)&&!TutorialPolicy.SolverVisible,"All powers hidden in level 1");
                    stock=Stock();coins=EconomyService.Coins;diamonds=EconomyService.Diamonds;stage=1;
                }
                if(stage==1)
                {
                    if(!t.Active&&!(game.NumberedLevel==6&&game.State==GameManager.GameState.Won))return;
                    if(game.State==GameManager.GameState.Won)
                    {
                        if(!game.IsResultReady)return;
                        if(game.NumberedLevel==6)
                        {
                            if(t.Active)return;
                            var result=t.ui.GetComponentInChildren<VictoryPopup>(true);
                            var buttons=result.GetComponentsInChildren<UIActionBinding>(true);
                            foreach(var action in new[]{UIAction.Result,UIAction.Restart,UIAction.ReturnToMenu,UIAction.Levels})
                            {
                                var binding=buttons.Single(b=>b.action==action);var group=binding.GetComponent<CanvasGroup>();
                                if(group!=null&&(group.alpha==0||!group.interactable||!group.blocksRaycasts))return;
                                Check(binding.gameObject.activeInHierarchy&&binding.GetComponent<UnityEngine.UI.Button>().interactable,"Final result exposes usable "+action+" button");
                            }
                            Check(TutorialStartup.Profile.completed&&game.TutorialState==null,"Final result completes onboarding before choosing navigation");
                        }
                        Check(Stock().SequenceEqual(stock),"Free demonstrations preserve permanent stock at level "+game.NumberedLevel);
                        Check(LevelProgression.Get(0,0,game.NumberedLevel).completed,"Real numbered completion recorded");
                        var engine=FloodFill.ThreeD.Achievements.AchievementService.Instance.Engine;
                        Check(game.CurrentAchievementAttempt==null&&engine.Data.levels.Count==0&&engine.Data.receipts.Count==0,"Tutorial wins create no achievement attempts, level records or action receipts");
                        Check(engine.Data.tiers.All(p=>!p.completed&&p.value==0),"Every achievement remains at zero throughout onboarding, including its final result");
                        var recovered=JsonUtility.FromJson<SessionSaveData>(JsonUtility.ToJson(game.CapturePowerUpCheckpoint()));
                        recovered.tutorial=new TutorialState{context=TutorialContext.Onboarding,level=game.NumberedLevel};
                        recovered.achievementAttempt=new FloodFill.ThreeD.Achievements.AchievementAttempt{id="legacy-tutorial-"+game.NumberedLevel,key="legacy-tutorial",eligible=true,level=game.NumberedLevel,mode=0,difficulty=0};
                        FloodFill.ThreeD.Achievements.AchievementService.RecoverCheckpoint(recovered);
                        Check(engine.Data.receipts.Count==0,"Legacy eligible tutorial checkpoints cannot bypass tracking lock");
                        Check(engine.Statistics().powerUses.All(n=>n==0)&&engine.Statistics().hintsFollowed==0,"Free demonstrations and advice cannot farm paid power or hint-following statistics");
                        long paidCoins=EconomyService.Coins,paidDiamonds=EconomyService.Diamonds;SessionPersistence.Save(game.CapturePowerUpCheckpoint());Check(EconomyService.Coins==paidCoins&&EconomyService.Diamonds==paidDiamonds,"Repeated outcome recovery pays no duplicate rewards");
                        Check(EconomyService.Coins>coins,"Eligible tutorial completion grants configured rewards");
                        Check(EconomyService.TryGetLevelReward(game.EconomyAttempt.id,out var earnedCoins,out var earnedDiamonds)&&earnedCoins==EconomyService.Coins-coins&&earnedDiamonds==EconomyService.Diamonds-diamonds,"Per-attempt reward receipt matches actual tutorial payout");
                        var popup=t.ui.GetComponentInChildren<VictoryPopup>(true);popup.Present(game);
                        Check(popup.coinReward.text=="+"+earnedCoins.ToString("N0")&&popup.gemReward.text=="+"+earnedDiamonds.ToString("N0"),"Victory currency texts match the committed receipt");
                        popup.Present(game);Check(EconomyService.Coins==paidCoins&&EconomyService.Diamonds==paidDiamonds,"Refreshing reward labels does not award again");
                        if(game.NumberedLevel==1)
                        {
                            var replay=JsonUtility.FromJson<SessionSaveData>(JsonUtility.ToJson(game.CapturePowerUpCheckpoint()));replay.economyAttempt.id="replay-no-improvement";
                            EconomyService.RecoverCheckpoint(replay);Check(EconomyService.TryGetLevelReward(replay.economyAttempt.id,out var replayCoins,out var replayDiamonds)&&replayCoins==0&&replayDiamonds==0,"A no-improvement replay records zero new rewards");
                            Check(EconomyService.Coins==paidCoins&&EconomyService.Diamonds==paidDiamonds,"Replay outcome does not duplicate wallet payout");
                            PowerUpInventory.ResetCacheForVerification();Check(EconomyService.TryGetLevelReward(game.EconomyAttempt.id,out var restoredCoins,out var restoredDiamonds)&&restoredCoins==earnedCoins&&restoredDiamonds==earnedDiamonds,"Payout receipt survives inventory reload");
                            popup.coinReward.text=popup.gemReward.text="stale";var notificationFixture=PowerUpInventory.ReadIsolatedTestProfile(root);
                            Check(PowerUpInventory.SaveIsolatedTestProfile(root,notificationFixture.economy,notificationFixture.stock,out _),"Economy refresh fixture commits");
                            Check(popup.coinReward.text=="+"+earnedCoins.ToString("N0")&&popup.gemReward.text=="+"+earnedDiamonds.ToString("N0"),"Visible victory labels refresh on economy changes");
                        }
                        coins=EconomyService.Coins;
                        if(game.NumberedLevel==6){Check(popup.primaryLabel.text=="NEXT LEVEL","Final onboarding result offers Next Level");t.ui.ExecuteAuthoredAction(UIAction.Result,0);}else t.ResultAction();return;
                    }
                    if(!Ready())return;
                    if(lastLevel!=t.State.level)
                    {
                        lastLevel=t.State.level;diamonds=EconomyService.Diamonds;
                        if(lastLevel==2)ExportColdStep("legacy-color-swap");
                        if(lastLevel==5)ExportColdStep("legacy-undo");
                        if(lastLevel==1)VerifyLiveGoalCounter();
                        var bar=t.ui.GetComponentInChildren<PowerUpBar>(true);
                        Check(bar.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().enabled,"Tutorial keeps responsive layout enabled");
                        foreach(var button in bar.buttons)if(button.gameObject.activeSelf)Check(((RectTransform)button.transform).rect.width>100&&((RectTransform)button.transform).rect.width<=((RectTransform)bar.transform).rect.width/3+2,"Power-up keeps a usable normal slot width");
                        if(lastLevel==2)VerifyResponsivePowerUpLayout(bar);
                        Check(game.CurrentAchievementAttempt==null,"Tutorial does not create an achievement attempt");
                        Check(game.BoardManager.TotalVoxelCount==56&&game.SelectedBoardSize==4,"Teaching board retains shell geometry");
                        if(lastLevel==6)
                        {
                            Check(game.BoardManager.TryCreateSolverSnapshot(out var normalSnapshot)&&normalSnapshot.Colors.Distinct().Count()==6,"Final tutorial uses all six normal level colors");
                            var expected=new System.Random(unchecked(LevelProgression.Seed(0,0,6)^0x5F3759DF));
                            for(int x=0;x<4;x++)for(int y=0;y<4;y++)for(int z=0;z<4;z++)if(x==0||x==3||y==0||y==3||z==0||z==3)
                                Check(t.CurrentLesson.colors[x+4*(y+4*z)]==expected.Next(0,6),"Final tutorial matches regular level seeded colors");
                            Check(t.configuration.Definition(6,game.TutorialPalette).board.voxels.Single(v=>v.starting).x==0,"Final tutorial uses the regular starting corner");
                        }
                        for(int kind=0;kind<4;kind++)Check(TutorialPolicy.Visible((PowerUpKind)kind)==(lastLevel>=TutorialPolicy.LessonFor((PowerUpKind)kind)),"Progressive control visibility "+lastLevel+"/"+kind);
                        // Exercise both stock boundaries without developer Add methods or real player data.
                        if(lastLevel==2||lastLevel==4)
                        {
                            var fixture=PowerUpInventory.ReadIsolatedTestProfile(root);for(int i=0;i<4;i++)fixture.stock[i]=lastLevel==2?0:EconomyService.Config.maximumStock[i];
                            Check(PowerUpInventory.SaveIsolatedTestProfile(root,fixture.economy,fixture.stock,out _),"Set isolated zero/max inventory fixture");stock=Stock();
                        }
                        int count=game.MoveCount;game.ExecuteHintMove(game.BoardManager.CellAtLogical(60),5);Check(game.MoveCount==count,"Unrelated mandatory action rejected");
                        t.ui.ExecuteAuthoredAction(UIAction.Home,0);Check(t.Active&&game.State==GameManager.GameState.Playing,"Home cannot skip onboarding");
                    }
                    switch(t.State.step)
                    {
                        case "objective":case "intro":case "moves":case "time":case "score":case "coverage":case "solver-info":
                            if(t.State.step=="moves"||t.State.step=="time"||t.State.step=="score"||t.State.step=="coverage")
                            {
                                var anchor=t.State.step=="moves"?t.ui.TutorialMovesTarget:t.State.step=="time"?t.ui.TutorialTimeTarget:t.State.step=="score"?t.ui.TutorialScoreTarget:t.ui.TutorialProgressTarget;
                                Check(anchor!=null,"HUD lesson has its own information target: "+t.State.step);
                                Check(SessionPersistence.TryLoad(out var infoCheckpoint)&&infoCheckpoint.tutorial.step==t.State.step&&(bool)typeof(TutorialManager).GetMethod("ValidCheckpoint",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(t,new object[]{infoCheckpoint}),"HUD lesson checkpoint can resume: "+t.State.step);
                                if(t.presenter.informationHighlight==null||!t.presenter.informationHighlight.gameObject.activeInHierarchy)return;
                                Check(!t.presenter.hand.gameObject.activeSelf,"HUD information uses no hand pointer");Check(t.presenter.informationHighlight.color.r==1&&t.presenter.informationHighlight.color.g==1&&t.presenter.informationHighlight.color.b==1&&!t.presenter.informationHighlight.fillCenter,"HUD information uses a single hollow white frame");
                            }
                            if(t.State.step=="intro"&&lastLevel>=2&&lastLevel<=5)
                            {
                                var powerTarget=t.ui.TutorialPowerTarget((int)TutorialPolicy.PowerForLesson(lastLevel));
                                if(!t.presenter.panel.activeInHierarchy||!t.presenter.informationHighlight.gameObject.activeInHierarchy)return;
                                Check(powerTarget!=null&&powerTarget.gameObject.activeInHierarchy,"Power-up introduction targets its visible button");
                                t.presenter.GetType().GetMethod("LateUpdate",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(t.presenter,null);
                                var promptCorners=new Vector3[4];var buttonCorners=new Vector3[4];
                                ((RectTransform)t.presenter.panel.transform).GetWorldCorners(promptCorners);powerTarget.GetWorldCorners(buttonCorners);
                                Check(promptCorners[0].y>buttonCorners[1].y,"Power-up introduction prompt sits above its button");
                                Check(!t.presenter.hand.gameObject.activeSelf&&t.presenter.informationHighlight.color.r==1&&t.presenter.informationHighlight.color.g==1&&t.presenter.informationHighlight.color.b==1&&t.presenter.informationHighlight.color.a>=.5f,"Introduced button uses the existing white highlight");
                            }
                            if(lastLevel==1&&t.State.step=="time")ExportColdStep("time");
                            if(lastLevel==6&&(t.State.step=="intro"||t.State.step=="solver-info"))
                            {
                                if(!t.presenter.panel.activeInHierarchy||(RectTransform)typeof(TutorialPresenter).GetField("target",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(t.presenter)!=t.ui.TutorialSolverTarget)return;
                                Canvas.ForceUpdateCanvases();t.presenter.SendMessage("LateUpdate");
                                var solverAnchor=t.ui.TutorialSolverTarget;var prompt=new Vector3[4];var button=new Vector3[4];
                                Check(solverAnchor!=null,"Auto Solver tutorial has its button anchor");
                                ((RectTransform)t.presenter.panel.transform).GetWorldCorners(prompt);solverAnchor.GetWorldCorners(button);
                                var frame=(RectTransform)t.presenter.hand.parent;
                                float gap=frame.InverseTransformPoint(button[0]).y-frame.InverseTransformPoint(prompt[1]).y;
                                Check(Mathf.Abs(gap-24)<1,"Auto Solver "+t.State.step+" prompt sits directly below the solver button with 24 UI units of spacing; gap="+gap+" frame="+frame.rect+" card="+((RectTransform)t.presenter.panel.transform).anchoredPosition+" scale="+t.presenter.panel.transform.localScale);
                            }
                            string readingStep=t.State.step;int readingMoves=game.MoveCount,readingScore=game.Score;
                            double elapsed=game.ElapsedSeconds;t.Acknowledge();Check(game.ElapsedSeconds>=elapsed,"Reading acknowledgement preserves timer");
                            if(readingStep=="moves"||readingStep=="time"||readingStep=="score")
                            {Check(t.State.step==(readingStep=="moves"?"time":readingStep=="time"?"score":"coverage"),"HUD explanations follow Moves, Time, Score, Coverage order");Check(game.MoveCount==readingMoves&&game.Score==readingScore,"HUD explanations do not consume moves or award score");}
                            return;
                        case "choose":game.SelectColor(t.configuration.Lesson(lastLevel).color);return;
                        case "recolor":game.ExecuteHintMove(game.BoardManager.CellAtLogical(60),1);return;
                        case "merge":game.ExecuteHintMove(game.BoardManager.CellAtLogical(60),2);return;
                        case "orbit":game.PowerUpCamera.GetType().GetMethod("Orbit",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(game.PowerUpCamera,new object[]{new Vector2(60,0)});return;
                        case "pan":game.PowerUpCamera.GetType().GetMethod("Pan",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(game.PowerUpCamera,new object[]{new Vector2(40,0)});return;
                        case "zoom":game.PowerUpCamera.GetType().GetMethod("Zoom",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(game.PowerUpCamera,new object[]{-1f});return;
                        case "reset-view":
                            ExportColdStep("reset-view");
                            var camera=game.PowerUpCamera;var flags=BindingFlags.NonPublic|BindingFlags.Instance;
                            Check(SessionPersistence.TryLoad(out var resetCheckpoint)&&resetCheckpoint.tutorial.step=="reset-view","Double-tap lesson is saved after zoom");
                            Check((bool)typeof(TutorialManager).GetMethod("ValidCheckpoint",flags).Invoke(t,new object[]{resetCheckpoint}),"Reset lesson is a supported resumable semantic step");
                            camera.ResetZoom();camera.GetType().GetMethod("UpdateZoomReset",flags).Invoke(camera,new object[]{1f});Check(t.State.step=="reset-view","Programmatic view reset cannot complete the double-tap lesson");
                            camera.GetType().GetMethod("Pan",flags).Invoke(camera,new object[]{new Vector2(60,35)});camera.GetType().GetMethod("Zoom",flags).Invoke(camera,new object[]{-.5f});
                            var moved=camera.CapturePersistentState();int movesBeforeReset=game.MoveCount;
                            var beginTap=camera.GetType().GetMethod("BeginMouseTapCandidate",flags);var endTap=camera.GetType().GetMethod("CompleteMouseTapCandidate",flags);
                            beginTap.Invoke(camera,new object[]{new Vector2(200,200),true});endTap.Invoke(camera,new object[]{new Vector2(200,200)});
                            Check(t.State.step=="reset-view"&&Vector3.Distance(camera.CapturePersistentState().targetPosition,moved.targetPosition)<.001f,"One tap does not reset the view or advance");
                            beginTap.Invoke(camera,new object[]{new Vector2(200,200),true});endTap.Invoke(camera,new object[]{new Vector2(200,200)});
                            Check(t.State.step=="reset-view","Double-tap waits for actual reset animation completion");
                            camera.GetType().GetMethod("UpdateZoomReset",flags).Invoke(camera,new object[]{1f});
                            var reset=camera.CapturePersistentState();var center=(Vector3)camera.GetType().GetField("framedBoundsCenter",flags).GetValue(camera);
                            Check(t.State.step=="independent"&&Vector3.Distance(reset.targetPosition,center)<.001f&&Mathf.Abs(reset.distance-reset.defaultDistance)<.001f,"Double-tap restores position and zoom before releasing independent play");
                            Check(game.MoveCount==movesBeforeReset,"View reset consumes no board move");return;
                        case "power":
                            var kind=TutorialPolicy.PowerForLesson(lastLevel);var target=game.BoardManager.CellAtLogical(t.configuration.Lesson(lastLevel).target);int oldMask=t.State.consumedMask;
                            Check(!game.CommitPowerUpRecolor(kind,target,target.ColorIndex,game.PowerUps.settings)&&t.State.consumedMask==oldMask,"Invalid free edit consumes no allowance");
                            game.PowerUps.Select(kind);game.PowerUps.CancelActivePowerUp();Check(t.State.consumedMask==oldMask,"Cancelled targeting preserves allowance");
                            game.PowerUps.Select(kind);game.SelectColor(t.CurrentLesson.color);game.ExecuteHintMove(target,t.CurrentLesson.color); // HandleCube commits real targeting path.
                            Check(t.State.step=="independent"&&(t.State.consumedMask&(1<<(int)kind))!=0,"Successful free edit advances atomically");return;
                        case "merge-source":
                            game.PowerUps.Select(PowerUpKind.ColorMerge);game.SelectColor(t.CurrentLesson.color);Check(t.State.step=="merge-destination","Tutorial selects Merge source");ExportColdStep("merge-destination");return;
                        case "merge-destination":game.SelectColor(t.CurrentLesson.mergeColor);Check(t.State.step=="merge-confirm","Tutorial selects Merge destination");return;
                        case "merge-confirm":
                            int normalMoves=game.MoveCount;Check(game.PowerUps.ConfirmMerge(),"Free tutorial Merge commits");Check(game.ColorMergeUsed&&game.MoveCount==normalMoves&&t.State.step=="independent","Free Merge counts toward per-attempt limit and advances without a move");return;
                        case "hint":if(game.PowerUps.State==PowerUpState.Idle)game.PowerUps.Select(PowerUpKind.SmartHint);return;
                        case "hint-follow":
                            if(game.PowerUps.State==PowerUpState.FocusingHint)return;
                            Check(t.State.hintPresented&&t.State.consumedMask==2,"Hint presentation durably consumes only tutorial allowance");
                            Check(game.PowerUpsUsed(PowerUpKind.SmartHint)==0,"Free hint has no paid usage count");
                            game.ExecuteHintMove(game.BoardManager.CellAtLogical(t.State.hintTargets[0]),t.State.hintColor);Check(t.State.step=="independent","Following actual hint completes lesson");return;
                        case "undo-move":beforeUndo=game.CapturePowerUpCheckpoint().board;Check(game.BoardManager.ActiveCells.All(c=>c.ColorIndex!=t.CurrentLesson.color),"Undo lesson chooses a color absent from the board");game.ExecuteHintMove(game.BoardManager.CellAtLogical(60),t.CurrentLesson.color);return;
                        case "undo":Check(game.PowerUps.TryUndo(),"Free Undo uses existing restoration");return;
                        case "undo-wait":return;
                        case "independent":
                            if(lastLevel==5&&beforeUndo!=null){Check(SessionPersistence.BoardHash(beforeUndo)==SessionPersistence.BoardHash(game.CapturePowerUpCheckpoint().board),"Undo restores exact logical state and moves");beforeUndo=null;}
                            if(lastLevel==6)Check(AutoSolverInventory.Count==0&&TutorialPolicy.SolverVisible,"Solver introduced at zero stock without a grant");
                            if(lastLevel==2&&followCount==0)
                            {
                                Check(SessionPersistence.TryLoad(out var saved)&&saved.tutorial.consumedMask==4&&saved.tutorial.step=="independent","Board, allowance and semantic step persisted together");
                                string cold=Path.Combine(ProfilePaths.TestBase,"tutorial-cold-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(cold);
                                foreach(string file in Directory.GetFiles(root))File.Copy(file,Path.Combine(cold,Path.GetFileName(file)));
                                Directory.CreateDirectory(Path.Combine(cold,"numbered-levels-v1"));foreach(string file in Directory.GetFiles(Path.Combine(root,"numbered-levels-v1")))File.Copy(file,Path.Combine(cold,"numbered-levels-v1",Path.GetFileName(file)));
                                File.WriteAllText("/tmp/FloodTutorialColdFixture.txt",cold);File.WriteAllText("/tmp/FloodTutorialColdCatalog.txt",PlayerPrefs.GetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1")));
                                Check(game.ContinueSavedGame(),"Committed tutorial checkpoint resumes");t.ui.EnterTutorialHUD();followCount++;return;
                            }
                            if(!t.State.independentPromptDismissed)
                            {
                                if(!t.presenter.panel.activeInHierarchy||t.presenter.instruction.text!=t.configuration.Instruction(lastLevel,"independent",t.configuration.DefaultInstruction(lastLevel,"independent")))return;
                                if(Time.frameCount<=(int)typeof(TutorialManager).GetField("independentPromptFrame",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(t))return;
                                int beforeMoves=game.MoveCount;
                                if(lastLevel%2==0)game.SelectColor((game.SelectedColorIndex+1)%game.PowerUpColorCount);
                                else t.Activity(); // Same generic activity path used by pointer/gesture input.
                                Check(t.State.independentPromptDismissed&&!t.presenter.panel.activeSelf,"Pointer/color input dismisses final prompt in lesson "+lastLevel);
                                typeof(TutorialManager).GetMethod("Refresh",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(t,null);
                                Check(!t.presenter.panel.activeSelf&&game.MoveCount==beforeMoves,"Refresh does not restore a dismissed prompt or consume a move");
                                Check(SessionPersistence.TryLoad(out var dismissed)&&dismissed.tutorial.independentPromptDismissed,"Final prompt dismissal is checkpointed");
                            }
                            if(lastLevel==6&&finalGuidanceStage<3)
                            {
                                var clock=typeof(TutorialManager).GetField("withoutProgress",BindingFlags.NonPublic|BindingFlags.Instance);
                                if(finalGuidanceStage==0){clock.SetValue(t,0f);finalGuidanceStarted=Time.realtimeSinceStartupAsDouble;finalHintStock=PowerUpInventory.Quantity(PowerUpKind.SmartHint);finalGuidanceStage=1;return;}
                                double waited=Time.realtimeSinceStartupAsDouble-finalGuidanceStarted;
                                if(waited<4){t.Activity();return;}
                                if(finalGuidanceStage==1){Check(game.PowerUps.State==PowerUpState.Idle,"Final tutorial does not guide before five seconds");finalGuidanceStage=2;}
                                if(game.PowerUps.State!=PowerUpState.HintDisplayed){if(waited>20)throw new Exception("Final tutorial failed to guide after five seconds without a move.");return;}
                                Check(waited>=5&&game.PowerUps.TutorialAdvisory&&game.PowerUps.CurrentHint!=null,"Five seconds without progress produces a free concrete next-move guide despite other activity");
                                Check(PowerUpInventory.Quantity(PowerUpKind.SmartHint)==finalHintStock,"Automatic guidance consumes no hint stock");
                                var recommendation=game.PowerUps.CurrentHint;game.SelectColor(recommendation.color);
                                Check(game.PowerUps.TutorialAdvisory&&game.PowerUps.CurrentHint==recommendation,"Choosing the suggested color preserves the guide");
                                int before=game.MoveCount;game.ExecuteHintMove(game.BoardManager.CellAtLogical(recommendation.targetLogical),recommendation.color);
                                Check(game.MoveCount==before+1&&(float)clock.GetValue(t)<.5f,"Following the guide remains a manual move and resets the progress timer");finalGuidanceStage=3;return;
                            }
                            SolveMove();return;
                    }
                    return;
                }
                // Stage 2 begins after the final onboarding action starts ordinary Level 7.
                if(stage==7)
                {
                    if(game.IsLoading)return;
                    var service=FloodFill.ThreeD.Achievements.AchievementService.Instance;
                    var first=service.Engine.Catalog.achievements.Single(d=>d.id=="ff3d.001");
                    if(game.State==GameManager.GameState.Won)
                    {
                        if(!game.IsResultReady)return;
                        Check(service.Engine.Progress(first,first.tiers[0]).completed,"First Steps unlocks on manual Level 7 completion");
                        Check(service.Engine.Data.levels.Count(r=>r.completed)==1&&service.Engine.Data.levels.Single(r=>r.completed).level==7,"Only post-tutorial Level 7 counts as an achievement completion");
                        t.ui.TutorialReturn(false);t.ui.StartSelectedLevel(0,0,1);stage=2;return;
                    }
                    if(!Ready())return;
                    Check(!service.Engine.Progress(first,first.tiers[0]).completed,"First Steps stays locked before the first ordinary win");
                    game.CurrentAchievementAttempt.eligible=true;game.CurrentAchievementAttempt.ineligibleReason=null;
                    SolveMove();return;
                }
                if(stage==2)
                {
                    if(game.IsLoading)return;
                    if(!Ready())return;
                    game.ExecuteHintMove(game.BoardManager.CellAtLogical(60),1);ordinary=File.ReadAllText(SessionPersistence.SavePath);baseline=PlayerPrefs.GetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"));coins=EconomyService.Coins;diamonds=EconomyService.Diamonds;stock=Stock();solverStock=AutoSolverInventory.Count;t.ui.LaunchTutorialPractice(4);stage=3;return;
                }
                if(stage==3&&game.State!=GameManager.GameState.Won)
                {
                    if(!Ready())return;
                    Check(t.Active&&TutorialPolicy.Practice,"How to Play launches explicit isolated practice context");
                    if(t.State.step=="intro"){t.Acknowledge();return;}
                    if(t.State.step=="merge-source"){game.PowerUps.Select(PowerUpKind.ColorMerge);game.SelectColor(t.CurrentLesson.color);return;}
                    if(t.State.step=="merge-destination"){game.SelectColor(t.CurrentLesson.mergeColor);return;}
                    if(t.State.step=="merge-confirm"){Check(game.PowerUps.ConfirmMerge(),"Practice demonstrates Color Merge for free");return;}
                    if(game.State!=GameManager.GameState.Won){SolveMove();return;}
                }
                if(stage==3&&game.State==GameManager.GameState.Won)
                {
                    var practicePopup=t.ui.GetComponentInChildren<VictoryPopup>(true);practicePopup.Present(game);Check(practicePopup.coinReward.text=="+0"&&practicePopup.gemReward.text=="+0","Practice popup does not advertise unawarded currency");
                    t.ExitPractice();Check(!TutorialPolicy.Active,"Practice releases overlay/input restrictions");Check(File.ReadAllText(SessionPersistence.SavePath)==ordinary,"Practice preserves ordinary Continue byte-for-byte");
                    Check(PlayerPrefs.GetString(ProfilePaths.Key("FloodFill3D.LevelCatalog.v1"))==baseline,"Practice grants no campaign progress");Check(EconomyService.Coins==coins&&EconomyService.Diamonds==diamonds&&Stock().SequenceEqual(stock)&&AutoSolverInventory.Count==solverStock,"Practice does not change currency or inventory");
                    Check(AutoSolverInventory.TryUse()&&AutoSolverInventory.Count==0,"Starter solver is consumable");
                    Check(TutorialStartup.CompleteWithSolverReward()&&AutoSolverInventory.Count==0,"Exhausted starter stock is not refilled by completion checks");
                    Check(game.ContinueSavedGame(),"Ordinary Continue remains loadable after practice");t.ui.EnterTutorialHUD();Check(!TutorialPolicy.Active,"Ordinary replay of lesson 1 does not enable tutorial");
                    // Force a genuine profile reload; startup evidence is captured before further initialization.
                    TutorialStartup.Capture();Check(TutorialStartup.ExistingProfile&&TutorialStartup.Profile.completed,"Completed onboarding is durable on next launch");
                    File.WriteAllText("/tmp/FloodTutorialVerification.txt","PASS: "+checks+" checks. Six actual teaching routes, real committed actions/Undo/hint, zero/max stock, rewards, invalid/cancelled actions, committed resume, practice isolation, ordinary Continue, explicit context and completion persistence.\n");EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();EditorApplication.delayCall+=()=>EditorApplication.Exit(0);
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodTutorialVerification.txt","FAIL after "+checks+" checks, stage "+stage+", level "+t?.State?.level+", step "+t?.State?.step+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        [InitializeOnLoadMethod] static void BindCompletionWatch(){EditorApplication.update+=Watch;}
        static void Watch()
        {
            if(!Application.isPlaying||stage!=1||t==null||t.Active||game.IsLoading||game.NumberedLevel!=7)return;
            Check(TutorialStartup.Profile?.completed==true,"Level 6 final action persists completion");
            Check(!TutorialPolicy.Active,"No idle guidance/input restrictions after tutorial");
            var normalBar=t.ui.GetComponentInChildren<PowerUpBar>(true);
            Check(normalBar.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().enabled,"Ordinary gameplay retains its authored responsive layout");
            foreach(var button in normalBar.buttons)
            {var group=button.GetComponent<CanvasGroup>();Check(group.alpha==1&&group.interactable&&group.blocksRaycasts,"Tutorial visibility ownership restores normal power-up groups");}
            Check(AutoSolverInventory.Count==1&&TutorialStartup.Profile.solverTutorialRewardGranted,"Final tutorial completion grants exactly one starter Auto Solver");
            Check(TutorialStartup.CompleteWithSolverReward()&&AutoSolverInventory.Count==1,"Repeated tutorial completion cannot grant another solver");
            PowerUpInventory.ResetCacheForVerification();
            Check(AutoSolverInventory.Count==1&&TutorialStartup.Profile.completed&&TutorialStartup.Profile.solverTutorialRewardGranted,"Starter solver and completion reload together from disk");
            var runtimeStore=typeof(PowerUpInventory).GetField("data",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
            Check((int)runtimeStore.GetType().GetField("developmentAutoSolvers").GetValue(runtimeStore)==0,"Tutorial solver is genuine player stock, not developer stock");
            Check(game.NumberedLevel==7&&game.State==GameManager.GameState.Playing&&game.TutorialState==null,"Final Next Level action starts ordinary Level 7 without tutorial restrictions");
            t.ui.TutorialReturn(false);
            var displays=t.ui.GetComponentsInChildren<CurrencyDisplay>(true).Where(d=>d.gameObject.activeInHierarchy).ToArray();
            Check(displays.Length>0&&displays.All(d=>d.coins.text==EconomyService.Coins.ToString("N0")&&d.diamonds.text==EconomyService.Diamonds.ToString("N0")),"Main Menu currency texts refresh to the earned tutorial balance");
            var service=FloodFill.ThreeD.Achievements.AchievementService.Instance;
            var historical=(System.Collections.Generic.IEnumerable<FloodFill.ThreeD.Achievements.AchievementLevelRecord>)typeof(FloodFill.ThreeD.Achievements.AchievementService).GetMethod("ReadHistoricalRecords",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(service,null);
            Check(!historical.Any(r=>r.completed),"Historical import excludes all teaching clears after onboarding completes");
            service.ReconcileDevelopmentCompletions();Check(service.Engine.Data.tiers.All(p=>!p.completed&&p.value==0),"Reconciliation cannot backfill tutorial achievements");
            t.ui.StartSelectedLevel(0,0,7);stage=7;
        }
    }
}
