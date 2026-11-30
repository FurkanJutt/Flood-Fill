using System;
using System.IO;
using System.Linq;
using System.Reflection;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Solver;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FloodFill.EditorTools
{
    // Explicit batch entry points; never run against the working project's player profile.
    public static class FloodGameBalanceVerification3D
    {
        private const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        private static FloodFillGameManager3D game;
        private static int stage,checks,fixture,move,customMode;
        private static double deadline;
        private static FloodFillSessionSaveData3D saved;
        private static FloodFillSolverResult plan;
        private static int[] representatives;
        private static string definitionsBefore;
        private static void Check(bool condition,string name){checks++;if(!condition)throw new Exception(name);}
        private static void Isolated(){if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use an isolated /tmp project.");}
        private static T Copy<T>(T value)=>JsonUtility.FromJson<T>(JsonUtility.ToJson(value));
        private static FloodFillRegionGraph3D Graph(VoxelBoardManager3D board)
        {Check(board.TryCreateSolverSnapshot(out var snapshot)&&FloodFillRegionGraph3D.TryBuild(snapshot,out _),"Graph valid");FloodFillRegionGraph3D.TryBuild(snapshot,out var graph);return graph;}
        private static string DefinitionBytes()=>string.Join("|",Directory.GetFiles(Application.persistentDataPath,"*.json",SearchOption.AllDirectories).Where(p=>p.Contains("numbered-levels")).OrderBy(p=>p).Select(p=>File.ReadAllText(p)));
        private static bool Ready()=>game!=null&&!game.IsLoading&&game.CanInteract&&Time.time>=game.BoardManager.VisualsSettledAt;
        public static void BeginBatch()
        {
            Isolated();string profile="FloodBalanceVerification_"+Guid.NewGuid().ToString("N");PlayerSettings.companyName=profile;PlayerSettings.productName=profile;
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");deadline=EditorApplication.timeSinceStartup+600;
            EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Balance verification timeout at "+stage+" fixture "+fixture);
                if(!Application.isPlaying)return;
                game=UnityEngine.Object.FindAnyObjectByType<FloodFillGameManager3D>();
                if(game==null)return;
                if(!string.IsNullOrEmpty(game.LoadingError))throw new Exception(game.LoadingError);
                if(stage==0)
                {
                    FloodLevelProgression3D.Rules.restrictDifficulties=false;
                    Check(game.StartNumberedLevel(0,0,1),"Start real level");stage=1;return;
                }
                if(stage==1&&Ready())
                {
                    var board=game.BoardManager;Check(game.ScoreFormulaVersion==2&&game.Score==0,"Fresh version 2");
                    var graph=Graph(board);Check(board.ScoreRegionCount==graph.RegionCount,"Initial actual regions");
                    Check(game.CurrentMoveBudget==FloodGameBalanceMath3D.Allowances(game.ScoringAttempt.referenceSolution,graph.RegionCount,game.ScoringAttempt.balance)[0],"Runtime allowance");
                    FloodPowerUpInventory3D.Add(FloodPowerUpKind.SmartHint,1);int hintMoves=game.MoveCount,hintScore=game.Score;
                    Check(game.CommitHintUse(Resources.Load<FloodPowerUpSettings3D>("FloodPowerUps")),"Hint transaction accepted");Check(game.MoveCount==hintMoves&&game.Score==hintScore&&game.ScoringAttempt.assisted,"Hint assistance without points or normal move cost");
                    saved=Copy(game.CapturePowerUpCheckpoint());plan=game.LastSolverResult;representatives=graph.RepresentativeLogicalIndices;
                    definitionsBefore=DefinitionBytes();int before=board.ScoreRegionCount;
                    game.ExecuteHintMove(board.CellAtLogical(representatives[plan.BestRegionSequence[0]]),plan.BestColorSequence[0]);
                    int after=Graph(board).RegionCount;Check(board.ScoreRegionCount==after,"Incremental count matches independent graph");
                    Check(game.Score==FloodGameBalanceMath3D.MovePoints(before-after,game.ScoringAttempt.balance),"Normal actual-region score");
                    stage=2;return;
                }
                if(stage==2&&Ready())
                {
                    FloodPowerUpInventory3D.Add(FloodPowerUpKind.Undo,2);Check(game.UndoLastMove(),"Undo accepted");stage=3;return;
                }
                if(stage==3&&Ready())
                {
                    Check(game.MoveCount==0&&game.Score==0&&game.ScoringAttempt.lowestRegionCount==saved.scoring.lowestRegionCount,"Undo restores scoring and moves");
                    Check(game.ScoringAttempt.assisted,"Undo assistance persists");
                    saved=Copy(game.CapturePowerUpCheckpoint());game.ReturnToMenu();
                    // Change live asset values only in this isolated runtime. Continue must use the frozen copy.
                    FloodGameBalance3D.Asset.values.victoryBonus=900;
                    Check(game.ContinueSavedGame(),"Continue accepted");stage=4;return;
                }
                if(stage==4&&Ready())
                {
                    Check(game.CurrentMoveBudget==saved.currentMoveBudget&&game.ScoringAttempt.balance.victoryBonus==500&&game.ScoringAttempt.assisted,"Continue frozen config/budget/assistance");
                    Check(game.ScoringAttempt.lowestRegionCount==saved.scoring.lowestRegionCount,"Continue lowest preserved");
                    game.ReturnToMenu();saved=Copy(saved);saved.scoring=null;saved.score=123;saved.currentMoveBudget=31;saved.moveBudgetProfile.balanceSnapshot=null;
                    FloodFillSessionPersistence3D.Save(saved);Check(game.ContinueSavedGame(),"Legacy Continue accepted");stage=5;return;
                }
                if(stage==5&&Ready())
                {
                    Check(game.ScoreFormulaVersion==1&&game.Score==123&&game.CurrentMoveBudget==31,"Legacy score and original allowance preserved");
                    FloodGameBalance3D.Asset.values=new FloodGameBalanceValues3D();game.RestartCurrentGame();stage=6;return;
                }
                if(stage==6&&Ready())
                {
                    Check(game.ScoreFormulaVersion==2&&game.Score==0&&!game.ScoringAttempt.assisted,"Restart fresh version 2 state");
                    Check(DefinitionBytes()==definitionsBefore,"Restart leaves persisted definitions byte-for-byte unchanged");
                    plan=game.LastSolverResult;representatives=Graph(game.BoardManager).RepresentativeLogicalIndices;move=0;stage=7;return;
                }
                if(stage==7)
                {
                    if(game.State==FloodFillGameManager3D.GameState.Won)
                    {
                        var state=game.ScoringAttempt;int expected=FloodGameBalanceMath3D.FinalScore(state.accumulated,true,state.difficulty,game.MoveCount,state.referenceSolution,state.moveAllowance,state.balance);
                        Check(game.Score==expected&&state.finalized&&game.EarnedStars==3,"Successful score/bonus/stars");
                        int score=game.Score;typeof(FloodFillGameManager3D).GetMethod("ScheduleResult",Private).Invoke(game,new object[]{FloodFillGameManager3D.GameState.Won});Check(game.Score==score,"Repeated result cannot award bonus twice");
                        FloodLevelProgression3D.Record(0,0,1,game.MoveCount,1);Check(FloodLevelProgression3D.Get(0,0,1).stars==3,"Best stars never downgraded");
                        fixture=1;Check(game.StartNumberedLevel(fixture/4,fixture%4,1),"Next difficulty/mode fixture");stage=8;return;
                    }
                    if(game.State==FloodFillGameManager3D.GameState.Lost)throw new Exception("Validated plan exceeded allowance.");
                    if(!Ready())return;
                    Check(move<plan.BestMoveCount,"Plan length");int before=game.BoardManager.ScoreRegionCount;
                    game.ExecuteHintMove(game.BoardManager.CellAtLogical(representatives[plan.BestRegionSequence[move]]),plan.BestColorSequence[move]);move++;
                    Check(game.BoardManager.ScoreRegionCount==Graph(game.BoardManager).RegionCount,"Live scoring count matches independent graph");return;
                }
                if(stage==8&&Ready())
                {
                    Check(game.ScoringAttempt.referenceSolution>0&&game.CurrentMoveBudget>game.ScoringAttempt.referenceSolution,"All mode/difficulty new budgets");
                    Check(game.ScoringAttempt.initialRegionCount==Graph(game.BoardManager).RegionCount,"Mode/difficulty initial region count");
                    if(++fixture<12){Check(game.StartNumberedLevel(fixture/4,fixture%4,1),"Start mode/difficulty fixture");return;}
                    stage=10;return;
                }
                if(stage==10&&Ready())
                {
                    game.ReturnToMenu();var fixtureSave=Copy(game.CapturePowerUpCheckpoint());
                    for(int i=0;i<fixtureSave.board.voxels.Length;i++){var v=fixtureSave.board.voxels[i];v.colorIndex=i==fixtureSave.board.voxels.Length-1?1:0;v.captured=i!=fixtureSave.board.voxels.Length-1;v.covered=v.captured;}
                    fixtureSave.board.currentPlayerColor=0;fixtureSave.moveCount=0;fixtureSave.score=0;fixtureSave.currentMoveBudget=10;fixtureSave.selectedColorIndex=0;fixtureSave.hasUndoMove=false;
                    fixtureSave.scoring.initialRegionCount=fixtureSave.scoring.lowestRegionCount=2;fixtureSave.scoring.referenceSolution=1;fixtureSave.scoring.moveAllowance=10;fixtureSave.scoring.accumulated=0;fixtureSave.scoring.finalized=false;
                    FloodFillSessionPersistence3D.Save(fixtureSave);Check(game.ContinueSavedGame(),"Near-finished direct power fixture");stage=11;return;
                }
                if(stage==11&&Ready())
                {
                    var target=game.BoardManager.ActiveCells.First(c=>c.ColorIndex==1);FloodPowerUpInventory3D.Add(FloodPowerUpKind.ColorSwap,1);
                    Check(game.CommitPowerUpRecolor(FloodPowerUpKind.ColorSwap,target,0,Resources.Load<FloodPowerUpSettings3D>("FloodPowerUps")),"Direct winning power committed");
                    Check(game.State==FloodFillGameManager3D.GameState.Won&&game.MoveCount==0&&game.ScoringAttempt.accumulated==0&&game.ScoringAttempt.assisted,"Direct win gives no move points or normal move cost");
                    var sc=game.ScoringAttempt;Check(game.Score==FloodGameBalanceMath3D.FinalScore(0,true,sc.difficulty,0,1,10,sc.balance),"Direct win completion bonus once");
                    Check(game.StartNumberedLevel(0,0,1),"Failed-attempt fixture");stage=12;return;
                }
                if(stage==12&&Ready())
                {
                    var board=game.BoardManager;var graph=Graph(board);var p=game.LastSolverResult;game.ExecuteHintMove(board.CellAtLogical(graph.RepresentativeLogicalIndices[p.BestRegionSequence[0]]),p.BestColorSequence[0]);
                    int accumulatedScore=game.Score;string recordBytes=PlayerPrefs.GetString("FloodFill3D.LevelCatalog.v1");
                    typeof(FloodFillGameManager3D).GetMethod("ScheduleResult",Private).Invoke(game,new object[]{FloodFillGameManager3D.GameState.Lost});
                    Check(game.Score==accumulatedScore&&game.EarnedStars==0,"Failure keeps accumulated score with no bonus/stars");Check(PlayerPrefs.GetString("FloodFill3D.LevelCatalog.v1")==recordBytes,"Failure cannot replace successful records");stage=13;return;
                }
                if(stage==13)
                {
                    FloodLevelProgression3D.Rules.restrictCustomGames=false;customMode=0;Check(game.StartConfiguredGame(customMode,0,0),"Start custom random game");stage=14;return;
                }
                if(stage==14&&Ready())
                {
                    Check(game.NumberedLevel==0&&game.ScoreFormulaVersion==2,"Custom version 2 attempt");plan=game.LastSolverResult;representatives=Graph(game.BoardManager).RepresentativeLogicalIndices;move=0;stage=15;return;
                }
                if(stage==15)
                {
                    if(game.State==FloodFillGameManager3D.GameState.Won)
                    {
                        Check(game.EarnedStars==3&&game.ScoringAttempt.finalized,"Custom validated plan stars and score");Check(PlayerPrefs.GetString("FloodFill3D.LevelCatalog.v1").Contains("custom:"+game.ScoringAttempt.puzzleKey),"Custom score record persisted");
                        if(++customMode<2){Check(game.StartConfiguredGame(customMode,0,0),"Start custom full grid game");stage=14;return;}stage=9;return;
                    }
                    if(game.State==FloodFillGameManager3D.GameState.Lost)throw new Exception("Custom validated plan lost.");if(!Ready())return;
                    Check(move<plan.BestMoveCount,"Custom plan length");game.ExecuteHintMove(game.BoardManager.CellAtLogical(representatives[plan.BestRegionSequence[move]]),plan.BestColorSequence[move]);move++;return;
                }
                if(stage==9)
                {
                    var board=game.BoardManager;var colors=Enumerable.Range(0,board.PaletteCount).Select(board.PaletteColor).ToArray();var settings=Resources.Load<FloodPowerUpSettings3D>("FloodPowerUps");
                    foreach(int size in new[]{4,6,8,10,12,14,16,18,20})foreach(VoxelBoardManager3D.VoxelVolumeMode mode in Enum.GetValues(typeof(VoxelBoardManager3D.VoxelVolumeMode)))
                    {
                        board.SetDimensions(size);board.SetVolumeMode(mode);Check(board.GenerateBoard(colors),"Generate representative board");Check(board.ScoreRegionCount==Graph(board).RegionCount,"Generated region count");
                        for(int i=0;i<4;i++)
                        {
                            var c=board.ActiveCells[(i*37)%board.ActiveCells.Count];board.RecolorConnectedRegion(c,(c.ColorIndex+1)%board.PaletteCount);Check(board.ScoreRegionCount==Graph(board).RegionCount,"Normal DSU after separate-area move");
                            board.TryPowerRecolor(c,(c.ColorIndex+1)%board.PaletteCount,i%2==0,settings);Check(board.ScoreRegionCount==Graph(board).RegionCount,"Swap/blast split rebuild matches graph");
                        }
                    }
                    File.WriteAllText("/tmp/FloodGameBalanceVerification.txt","PASS: "+checks+" Unity assertions. Real numbered gameplay, scoring, Undo, Continue frozen configuration, legacy checkpoint, restart, immutable definition bytes, bonus idempotence, permanent stars, both available custom modes completed, hint assistance, direct power-up win, failure score/record protection, all 12 mode/difficulty initial allowances, independent graph comparisons on every supported size 4 through 20 and normal/swap/blast changes. Isolated profile only.\n");
                    EditorApplication.update-=Tick;EditorApplication.Exit(0);
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodGameBalanceVerification.txt","FAIL: "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
        public static void CompilePlayersBatch()
        {
            Isolated();ValidateEditorBatch();foreach(var target in new[]{BuildTarget.Android,BuildTarget.iOS})
            {
                string output="/tmp/FloodBalancePlayerScripts/"+target;Directory.CreateDirectory(output);
                var settings=new UnityEditor.Build.Player.ScriptCompilationSettings{group=BuildPipeline.GetBuildTargetGroup(target),target=target,options=UnityEditor.Build.Player.ScriptCompilationOptions.None};
                var result=UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(settings,output);
                if(result.assemblies==null||result.assemblies.Count==0)throw new Exception(target+" scripts did not compile.");
                File.AppendAllText("/tmp/FloodBalancePlayerCompilation.txt","PASS: "+target+" production player scripts compiled ("+result.assemblies.Count+" assemblies). No device build/test.\n");
            }
        }
        public static void ValidateEditorBatch()
        {
            Isolated();var asset=FloodGameBalance3D.Asset;
            if(asset==null||AssetDatabase.GetAssetPath(asset)!="Assets/FloodFill/Resources/FloodGameBalance.asset")throw new Exception("Missing authoritative Resources balance assignment.");
            string original=JsonUtility.ToJson(asset);
            string Fingerprint()=>Directory.Exists(Application.persistentDataPath)?string.Join("|",Directory.GetFiles(Application.persistentDataPath,"*",SearchOption.AllDirectories).OrderBy(p=>p).Select(p=>p+":"+Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(p))))):"";
            string before=Fingerprint();
            try
            {
                Undo.RecordObject(asset,"Verify balance authoring Undo");asset.values.pointsPerRegion=23;Undo.FlushUndoRecordObjects();
                if(FloodGameBalance3D.Snapshot().pointsPerRegion!=23)throw new Exception("Gameplay snapshot does not use edited authoring asset.");
                Undo.PerformUndo();if(JsonUtility.ToJson(asset)!=original)throw new Exception("Balance authoring Undo failed.");
                for(int s=1;s<=40;s++)for(int r=79;r<=400;r+=17)
                {
                    var b=asset.values;var a=FloodGameBalanceMath3D.Allowances(s,r,b);
                    for(int d=0;d<4;d++){FloodGameBalanceMath3D.Stars(true,s,s,a[d],b);FloodGameBalanceMath3D.FinalScore(1200,true,d,s,s,a[d],b);}
                }
                if(Fingerprint()!=before)throw new Exception("Preview calculation touched player files.");
                var window=EditorWindow.GetWindow<FloodGameBalanceWindow3D>();if(window.minSize.x<900)throw new Exception("Balance window cannot display comparison rows.");window.Close();
                File.WriteAllText("/tmp/FloodBalanceEditorVerification.txt","PASS: authoritative Resources asset assigned; gameplay snapshot follows asset edits; Unity Undo restores authoring values; preview calculations leave isolated player files byte-identical; editor window opens. Visual mouse interaction was not tested.\n");
            }
            finally{JsonUtility.FromJsonOverwrite(original,asset);EditorUtility.ClearDirty(asset);}
        }
    }
}
