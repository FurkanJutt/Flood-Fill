using System;
using System.IO;
using System.Linq;
using FloodFill.ThreeD;
using FloodFill.ThreeD.PowerUps;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FloodFill.EditorTools
{
    public static class FloodUndoVerification3D
    {
        private static int stage,checks,firstScore,blastStock,targetLogical;
        private static double deadline;
        private static FloodFillMobileUI3D ui;
        private static FloodFillGameManager3D game;
        private static FloodFillSessionSaveData3D before;
        private static VoxelCell3D cell,originalCell;
        private static int color;
        private static void Check(bool value,string name){checks++;if(!value)throw new Exception(name);}
        public static void BeginBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new Exception("Use isolated project.");
            FloodUndoSetup3D.Install();
            var hud=AssetDatabase.LoadAssetAtPath<GameObject>(FloodUndoSetup3D.HudPath);
            var button=hud.GetComponentInChildren<FloodUndoButton3D>(true);
            Check(button.quantity!=null,"Undo quantity assigned");
            Check(button!=null&&button.transform.parent==button.powerUpRow.parent,"Undo outside row");
            var buttonRect=(RectTransform)button.transform;
            Check(buttonRect.anchoredPosition.x-buttonRect.rect.width*.5f>button.powerUpRow.anchoredPosition.x+button.powerUpRow.rect.width*.5f,"Undo separated to right of row");
            Check(buttonRect.anchoredPosition.x+buttonRect.rect.width*.5f<=((RectTransform)buttonRect.parent).rect.xMax,"Undo fits screen width");
            Check(button.GetComponentsInChildren<UnityEngine.UI.Image>().Any(i=>i.sprite!=null&&AssetDatabase.GetAssetPath(i.sprite).Contains("undo_icon")),"Supplied undo icon assigned");
            string profile="FloodUndoVerification_"+Guid.NewGuid().ToString("N");PlayerSettings.companyName=profile;PlayerSettings.productName=profile;
            EditorSettings.enterPlayModeOptionsEnabled=true;EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
            EditorSceneManager.OpenScene("Assets/FloodFill/Scenes/FloodFill3DDemo.unity");stage=0;deadline=EditorApplication.timeSinceStartup+150;
            EditorApplication.update+=Tick;EditorApplication.EnterPlaymode();
        }
        private static void SnapshotMove()
        {
            cell=game.BoardManager.ActiveCells.First(c=>game.BoardManager.ActiveCells.Any(n=>Mathf.Abs(n.X-c.X)+Mathf.Abs(n.Y-c.Y)+Mathf.Abs(n.Z-c.Z)==1&&n.ColorIndex!=c.ColorIndex));
            color=game.BoardManager.ActiveCells.First(n=>Mathf.Abs(n.X-cell.X)+Mathf.Abs(n.Y-cell.Y)+Mathf.Abs(n.Z-cell.Z)==1&&n.ColorIndex!=cell.ColorIndex).ColorIndex;
            game.SelectColor(color);before=JsonUtility.FromJson<FloodFillSessionSaveData3D>(JsonUtility.ToJson(game.CapturePowerUpCheckpoint()));originalCell=cell;targetLogical=game.BoardManager.LogicalIndex(cell);
        }
        private static void CompareRestored()
        {
            var now=game.CapturePowerUpCheckpoint();
            Check(game.MoveCount==before.moveCount,"Move returned");Check(game.Score==before.score,"Score restored");
            Check(FloodFillSessionPersistence3D.BoardHash(now.board)==FloodFillSessionPersistence3D.BoardHash(before.board),"All colors and capture/coverage flags restored");
            Check(JsonUtility.ToJson(now.secondaryGoalAttempt)==JsonUtility.ToJson(before.secondaryGoalAttempt),"Secondary goal state restored");
            Check(Mathf.Abs(Mathf.DeltaAngle(now.camera.yaw,before.camera.yaw))<.01f&&Mathf.Abs(now.camera.pitch-before.camera.pitch)<.01f,"Camera restored to last move");
            Check(cell!=null&&game.BoardManager.CellAtLogical(targetLogical)==originalCell,"Existing cells reused without rebuilding board");
            Check(game.ElapsedSeconds>=before.elapsedSeconds,"Elapsed time is not rewound");
            Check(!game.CanUndoLastMove,"Undo consumed once");
            Check(game.CurrentAchievementAttempt.assisted,"Undo is assistance for no-power-up achievements");
        }
        private static void CaptureHud()
        {
            var canvas=ui.GetComponent<Canvas>();var oldMode=canvas.renderMode;var oldCamera=canvas.worldCamera;
            var go=new GameObject("Undo verification camera");var camera=go.AddComponent<Camera>();camera.orthographic=true;camera.orthographicSize=10;camera.cullingMask=1<<5;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.01f,.02f,.04f);
            var target=new RenderTexture(430,932,24);camera.targetTexture=target;canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            Canvas.ForceUpdateCanvases();camera.Render();var oldTarget=RenderTexture.active;RenderTexture.active=target;
            var image=new Texture2D(430,932,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,430,932),0,0);image.Apply();File.WriteAllBytes("/tmp/FloodUndoHud.png",image.EncodeToPNG());
            RenderTexture.active=oldTarget;canvas.renderMode=oldMode;canvas.worldCamera=oldCamera;camera.targetTexture=null;
            UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(image);target.Release();UnityEngine.Object.DestroyImmediate(target);
        }
        private static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Undo verification timeout at stage "+stage);
                if(!Application.isPlaying)return;
                if(stage==0)
                {
                    ui=UnityEngine.Object.FindAnyObjectByType<FloodFillMobileUI3D>();game=UnityEngine.Object.FindAnyObjectByType<FloodFillGameManager3D>();if(ui==null||!ui.IsBuilt||game==null)return;
                    // Upgrade a real v1 three-slot inventory without resetting prior stock.
                    File.WriteAllText(FloodPowerUpInventory3D.StorePath,"{\"version\":1,\"quantities\":[2,1,0],\"revision\":17}");
                    FloodPowerUpInventory3D.ResetCacheForVerification();
                    var config=Resources.Load<FloodPowerUpSettings3D>("FloodPowerUps");FloodPowerUpInventory3D.Configure(config);
                    Check(FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.ColorSwap)==2&&FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.SmartHint)==1&&FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.ColorBlast)==0,"Existing inventory preserved");
                    Check(FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.Undo)==3&&FloodPowerUpInventory3D.Revision==17,"Undo starter stock appended once");
                    FloodPowerUpInventory3D.ResetCacheForVerification();FloodPowerUpInventory3D.Configure(config);
                    Check(FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.Undo)==3,"Migration reload stable");
                    FloodPowerUpInventory3D.Add(FloodPowerUpKind.ColorBlast,2);
                    FloodPowerUpInventory3D.Add(FloodPowerUpKind.Undo,-1);game.PowerUps.AddUndo();
                    Check(FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.Undo)==3,"FloodPowerUps Add Undo control");
                    ui.StartSelectedLevel(0,0,1);stage=1;
                }
                else if(stage==1)
                {
                    if(game.IsLoading||!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    Check(!game.CanUndoLastMove&&!game.UndoLastMove()&&FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.Undo)==3,"Invalid undo does not consume stock");game.CurrentAchievementAttempt.eligible=true;
                    SnapshotMove();game.ExecuteHintMove(cell,color);firstScore=game.Score;
                    Check(game.MoveCount==before.moveCount+1&&game.State==FloodFillGameManager3D.GameState.Playing,"Normal move accepted");stage=2;
                }
                else if(stage==2)
                {
                    if(Time.time<game.BoardManager.VisualsSettledAt)return;
                    if(Environment.GetCommandLineArgs().Contains("-floodUndoScreenshot"))CaptureHud();
                    Check(game.CapturePowerUpCheckpoint().hasUndoMove&&game.CapturePowerUpCheckpoint().undoMove!=null,"Undo checkpoint saved");
                    var rotated=game.PowerUpCamera.CapturePersistentState();rotated.yaw+=90;rotated.pitch+=12;game.PowerUpCamera.RestorePersistentState(rotated);
                    Check(game.UndoLastMove(),"Undo accepted");Check(!game.UndoLastMove(),"Double press ignored during undo");Check(FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.Undo)==2&&game.PowerUpsUsed(FloodPowerUpKind.Undo)==1,"One Undo consumed and usage tracked");stage=3;
                }
                else if(stage==3)
                {
                    if(game.IsUndoing)return;CompareRestored();
                    game.ExecuteHintMove(cell,color);Check(game.Score==firstScore,"Replay preserves score RNG state");stage=4;
                }
                else if(stage==4)
                {
                    if(Time.time<game.BoardManager.VisualsSettledAt)return;
                    game.ReturnToMenu();ui.ExecuteAuthoredAction(FloodFillUIAction.Continue,0);stage=5;
                }
                else if(stage==5)
                {
                    if(game.IsLoading||!game.CanInteract||Time.time<game.BoardManager.VisualsSettledAt)return;
                    Check(game.CanUndoLastMove,"Undo survives Continue");
                    cell=game.BoardManager.CellAtLogical(targetLogical);originalCell=cell;
                    Check(game.UndoLastMove(),"Continued move undone");stage=6;
                }
                else if(stage==6)
                {
                    if(game.IsUndoing)return;CompareRestored();SnapshotMove();
                    var settings=Resources.Load<FloodPowerUpSettings3D>("FloodPowerUps");blastStock=FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.ColorBlast);
                    Check(game.CommitPowerUpRecolor(FloodPowerUpKind.ColorBlast,cell,color,settings),"Paid Blast accepted");stage=7;
                }
                else if(stage==7)
                {
                    if(Time.time<game.BoardManager.VisualsSettledAt)return;
                    Check(game.UndoLastMove(),"Power-up board move undone");
                    game.SendMessage("OnApplicationPause",true);Check(!game.IsUndoing,"Pause finishes undo safely");
                    game.SendMessage("OnApplicationPause",false);CompareRestored();
                    Check(FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.ColorBlast)==blastStock-1,"Consumed power-up not duplicated/refunded");
                    Check(FloodFillSessionPersistence3D.TryLoad(out var saved)&&saved.moveCount==before.moveCount&&!saved.hasUndoMove,"Interrupted undo saved consistently");
                    Check(FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.Undo)==0&&game.PowerUpsUsed(FloodPowerUpKind.Undo)==3,"Three undos consumed exactly three charges");
                    Check(FloodFill.ThreeD.Achievements.FloodAchievementService.Instance.Engine.Statistics().powerUses[3]==3,"Undo achievement statistics tracked");
                    SnapshotMove();game.ExecuteHintMove(cell,color);stage=8;
                }
                else if(stage==8)
                {
                    if(Time.time<game.BoardManager.VisualsSettledAt)return;
                    int moves=game.MoveCount;
                    Check(!game.CanUndoLastMove&&!game.PowerUps.TryUndo()&&game.MoveCount==moves,"Zero inventory blocks Undo without refunding a move");
                    game.PowerUps.AddUndo();Check(game.CanUndoLastMove,"Add Undo enables a valid move");
                    var block=FloodPowerUpInventory3D.StorePath+".tmp";Directory.CreateDirectory(block);
                    try{Check(!game.PowerUps.TryUndo()&&game.MoveCount==moves&&FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.Undo)==1,"Failed inventory save preserves charge and board move");}
                    finally{Directory.Delete(block);}
                    Check(game.PowerUps.TryUndo(),"Power-up system invokes Undo");stage=9;
                }
                else if(stage==9)
                {
                    if(game.IsUndoing)return;
                    Check(FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.Undo)==0,"Final charge consumed");
                    FloodPowerUpInventory3D.ResetCacheForVerification();FloodPowerUpInventory3D.Configure(Resources.Load<FloodPowerUpSettings3D>("FloodPowerUps"));
                    Check(FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.Undo)==0,"Consumed stock persists on reload");
                    game.PowerUps.RefillAll();Check(FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.Undo)==3,"Refill includes Undo");
                    game.PowerUps.ClearInventory();Check(FloodPowerUpInventory3D.Quantity(FloodPowerUpKind.Undo)==0,"Clear inventory includes Undo");
                    File.WriteAllText("/tmp/FloodUndoVerification.txt","PASS: "+checks+" Undo assertions; normal and paid moves, refund, board/goal/score restoration, camera return, repeated press, Continue, pause interruption and inventory safety. Isolated profile; no physical device testing.");
                    EditorApplication.update-=Tick;EditorApplication.Exit(0);
                }
            }
            catch(Exception e){Debug.LogException(e);File.WriteAllText("/tmp/FloodUndoVerification.txt","FAIL at stage "+stage+": "+e);EditorApplication.update-=Tick;EditorApplication.Exit(1);}
        }
    }
}
