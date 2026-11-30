using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using FloodFill.ThreeD.Achievements;
using FloodFill.ThreeD.Goals;
using FloodFill.ThreeD.PowerUps;
using UnityEngine;

namespace FloodFill.ThreeD
{
    [Serializable]
    public sealed class FloodUndoMove3D
    {
        public VoxelBoardSaveData3D board;
        public OrbitCameraSaveData3D camera;
        public int moves,score,selectedColor,afterMoves,target;
        public SecondaryGoalAttempt goals;
        public FloodPowerUpAttempt3D powers;
        public AchievementAttempt achievements;
        public Solver.FloodScoreAttempt3D scoring;
        public UnityEngine.Random.State random;
    }
    public sealed partial class FloodFillGameManager3D
    {
        private FloodUndoMove3D undoMove,activeUndo;
        private Coroutine undoCoroutine;
        private bool undoInProgress,undoCameraInput;
        public bool IsUndoing=>undoInProgress;
        public bool CanUndoLastMove=>!undoInProgress&&CanInteract&&State==GameState.Playing&&Time.time>=boardManager.VisualsSettledAt&&
            undoMove!=null&&undoMove.afterMoves==MoveCount&&undoMove.board?.voxels!=null&&undoMove.board.voxels.Length>0&&undoMove.camera!=null&&PowerUps!=null&&PowerUps.settings!=null&&PowerUps.settings.enablePowerUpSystem&&
            (PowerUps.settings.allowPowerUpsInCustomGames||NumberedLevel>0)&&FloodPowerUpInventory3D.Available(FloodPowerUpKind.Undo);
        private static T CopyUndo<T>(T value) where T:class=>value==null?null:JsonUtility.FromJson<T>(JsonUtility.ToJson(value));
        private FloodUndoMove3D CaptureMoveUndo(VoxelCell3D target)
        {
            if(target==null||!boardManager.TryCapturePersistentState(out var board))return null;
            return new FloodUndoMove3D{board=board,camera=orbitCamera.CapturePersistentState(),moves=MoveCount,score=Score,
                selectedColor=SelectedColorIndex,target=boardManager.LogicalIndex(target),goals=CopyUndo(SecondaryGoals?.Attempt),
                scoring=CopyUndo(scoreAttempt),powers=CopyUndo(CapturePowerUpAttempt()),achievements=CopyUndo(achievementAttempt),random=UnityEngine.Random.state};
        }
        private void CommitMoveUndo(FloodUndoMove3D snapshot)
        {if(snapshot!=null){snapshot.afterMoves=MoveCount;undoMove=snapshot;}}
        public bool UndoLastMove()
        {
            if(!CanUndoLastMove)return false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(PowerUps.settings.Unlimited)MarkAchievementAttemptIneligible("Unlimited development inventory");
#endif
            PowerUps?.ui?.StopDevelopmentSolver();PowerUps?.CancelActivePowerUp();
            var snapshot=undoMove;
            if(!boardManager.CanRestoreUndo(snapshot.board))return false;
            var after=CapturePowerUpCheckpoint();if(after==null)return false;
            after.undoMove=null;after.hasUndoMove=false;after.board=snapshot.board;after.camera=snapshot.camera;
            after.moveCount=snapshot.moves;after.score=snapshot.score;after.scoring=CopyUndo(snapshot.scoring);
            if(after.scoring!=null)after.scoring.assisted=true;after.selectedColorIndex=snapshot.selectedColor;
            after.secondaryGoalAttempt=CopyUndo(snapshot.goals);
            after.powerUpAttempt=CopyUndo(snapshot.powers);
            // A consumed power-up or paid hint stays consumed when its board move is undone.
            if(after.powerUpAttempt==null)after.powerUpAttempt=new FloodPowerUpAttempt3D();
            after.powerUpAttempt.used=(int[])powerUpAttempt.used.Clone();
            if(PowerUps.settings.trackPowerUpUsage)after.powerUpAttempt.used[(int)FloodPowerUpKind.Undo]++;
            var restored=CopyUndo(snapshot.achievements);
            if(restored!=null&&achievementAttempt!=null)
            {
                // Global action receipts/unique capture credits are monotonic, so undo cannot farm them.
                restored.sequence=achievementAttempt.sequence;restored.lastAction=null;restored.pendingActions.Clear();
                restored.powerUses=(int[])achievementAttempt.powerUses.Clone();
                if(restored.powerUses.Length<FloodPowerUpSettings3D.KindCount)Array.Resize(ref restored.powerUses,FloodPowerUpSettings3D.KindCount);
                restored.powerUses[(int)FloodPowerUpKind.Undo]++;
                restored.powerMask=achievementAttempt.powerMask|(1<<(int)FloodPowerUpKind.Undo);
                restored.assisted=true;restored.historyComplete&=achievementAttempt.historyComplete;
                restored.eligible&=achievementAttempt.eligible;
                if(!restored.eligible)restored.ineligibleReason=achievementAttempt.ineligibleReason;
                restored.capturedBits=achievementAttempt.capturedBits;restored.connectionHistory=achievementAttempt.connectionHistory;
                restored.lastAction=new AchievementAction{sequence=++restored.sequence,kind=(int)FloodPowerUpKind.Undo,scoreAfter=after.score};
                QueueAchievementAction(restored);
                restored.hintPaid=false;restored.hintPrimary=Array.Empty<int>();restored.hintColor=-1;restored.hintRevision=-1;
            }
            after.achievementAttempt=restored;
            // Persist the entire restored checkpoint before playing cosmetics; failed writes leave gameplay unchanged.
            if(!FloodPowerUpInventory3D.Commit(FloodPowerUpKind.Undo,after))return false;
            undoMove=null;activeUndo=snapshot;undoInProgress=true;undoCameraInput=orbitCamera.UndoInputEnabled;
            MoveCount=after.moveCount;Score=after.score;RestoreScoreAttempt(after);SelectedColorIndex=after.selectedColorIndex;
            RestorePowerUpAttempt(after.powerUpAttempt);achievementAttempt=restored;RestoreAchievementConnections();
            if(ActiveLevelDefinition!=null)SecondaryGoals=new FloodSecondaryGoalTracker3D(ActiveLevelDefinition.id,ActiveLevelDefinition.goals,ActiveLevelDefinition.initialCaptured,colors.Length,after.secondaryGoalAttempt);
            LastSolverResult=null;UnityEngine.Random.state=snapshot.random;
            orbitCamera.SetInputEnabled(false);RefreshUI();
            undoCoroutine=StartCoroutine(PlayUndo());return true;
        }
        private IEnumerator PlayUndo()
        {
            yield return orbitCamera.ReturnToUndoView(activeUndo.camera,.35f);
            float duration=boardManager.RestoreUndoInPlace(activeUndo.board,activeUndo.target,true);
            yield return new WaitForSecondsRealtime(duration);
            activeUndo=null;undoInProgress=false;undoCoroutine=null;
            orbitCamera.SetInputEnabled(undoCameraInput);RefreshUI();SaveSession();
        }
        private void CompleteUndoImmediately()
        {
            if(!undoInProgress||activeUndo==null)return;
            if(undoCoroutine!=null)StopCoroutine(undoCoroutine);
            if(boardManager!=null)boardManager.RestoreUndoInPlace(activeUndo.board,activeUndo.target,false);
            if(orbitCamera!=null){orbitCamera.RestorePersistentState(activeUndo.camera);orbitCamera.SetInputEnabled(undoCameraInput);}
            activeUndo=null;undoInProgress=false;undoCoroutine=null;
        }
    }
    public sealed partial class OrbitCameraController3D
    {
        public bool UndoInputEnabled=>inputEnabled;
        public IEnumerator ReturnToUndoView(OrbitCameraSaveData3D saved,float duration)
        {
            var from=CapturePersistentState();float elapsed=0;
            while(elapsed<duration)
            {
                elapsed+=Time.unscaledDeltaTime;float t=Mathf.SmoothStep(0,1,Mathf.Clamp01(elapsed/duration));
                RestorePersistentState(new OrbitCameraSaveData3D{targetPosition=Vector3.Lerp(from.targetPosition,saved.targetPosition,t),
                    yaw=Mathf.LerpAngle(from.yaw,saved.yaw,t),pitch=Mathf.Lerp(from.pitch,saved.pitch,t),distance=Mathf.Lerp(from.distance,saved.distance,t),defaultDistance=saved.defaultDistance});
                yield return null;
            }
            RestorePersistentState(saved);
        }
    }
    public sealed partial class VoxelBoardManager3D
    {
        public bool CanRestoreUndo(VoxelBoardSaveData3D state)
        {
            if(state==null||state.width!=width||state.height!=height||state.depth!=depth||state.voxels==null||state.voxels.Length!=allVoxels.Count)return false;
            foreach(var v in state.voxels)if(v==null||v.x<0||v.x>=width||v.y<0||v.y>=height||v.z<0||v.z>=depth||GetCell(v.x,v.y,v.z)==null||v.colorIndex<0||v.colorIndex>=palette.Length)return false;
            return true;
        }
        public float RestoreUndoInPlace(VoxelBoardSaveData3D state,int target,bool animate)
        {
            if(!CanRestoreUndo(state))return 0;
            int tx=target%width,ty=target/width%height,tz=target/(width*height),maxDepth=0;
            foreach(var v in state.voxels)if(GetCell(v.x,v.y,v.z).ColorIndex!=v.colorIndex)maxDepth=Mathf.Max(maxDepth,Mathf.Abs(v.x-tx)+Mathf.Abs(v.y-ty)+Mathf.Abs(v.z-tz));
            capturedVoxels.Clear();coveredVoxels.Clear();float duration=0;
            foreach(var v in state.voxels)
            {
                var cell=GetCell(v.x,v.y,v.z);bool changed=cell.ColorIndex!=v.colorIndex;
                if(animate&&changed)
                {
                    int depth=Mathf.Abs(v.x-tx)+Mathf.Abs(v.y-ty)+Mathf.Abs(v.z-tz);
                    float delay=Mathf.Min(.4f,(maxDepth-depth)*waveStepDelay);
                    duration=Mathf.Max(duration,cell.AnimateUndoColor(v.colorIndex,palette[v.colorIndex],delay));
                }
                else cell.SetColor(v.colorIndex,palette[v.colorIndex]);
                cell.SetCaptured(v.captured,false);
                if(v.captured)capturedVoxels.Add(cell);
                if(v.covered||v.captured)coveredVoxels.Add(cell);
                if(v.starting)StartingVoxel=cell;
            }
            CurrentPlayerColor=state.currentPlayerColor;LastNewlyCapturedCount=0;
            LastRecolorAnimationDuration=duration;VisualsSettledAt=Time.time+duration;MarkPowerUpBoardChanged();
            return duration;
        }
    }
    public sealed partial class VoxelCell3D
    {
        public float AnimateUndoColor(int colorIndex,Color color,float delay)
        {
            EnsureRenderers();Color from=displayedColor;ColorIndex=colorIndex;
            colorWaveSequence?.Kill();if(visual!=null){visual.DOKill();visual.localScale=visualRestingScale;}
            // Retrace the forward settle/flash/anticipation phases in reverse order.
            var flash=Color.Lerp(from,Color.white,waveFlashBrightness);
            var dark=Color.Lerp(color,Color.black,waveAnticipationDarken);
            colorWaveSequence=DOTween.Sequence().SetUpdate(true).AppendInterval(delay);
            colorWaveSequence.Append(DOVirtual.Color(from,flash,waveSettleDuration,ApplyDisplayColor).SetEase(Ease.InSine));
            if(visual!=null)colorWaveSequence.Join(visual.DOScale(visualRestingScale*wavePopScale,waveSettleDuration).SetEase(Ease.InSine));
            colorWaveSequence.Append(DOVirtual.Color(flash,dark,waveFlashDuration,ApplyDisplayColor).SetEase(Ease.InCubic));
            if(visual!=null)colorWaveSequence.Join(visual.DOScale(visualRestingScale*waveAnticipationScale,waveFlashDuration).SetEase(Ease.InCubic));
            colorWaveSequence.Append(DOVirtual.Color(dark,color,waveAnticipationDuration,ApplyDisplayColor).SetEase(Ease.OutQuad));
            if(visual!=null)colorWaveSequence.Join(visual.DOScale(visualRestingScale,waveAnticipationDuration).SetEase(Ease.OutQuad));
            colorWaveSequence.OnComplete(()=>{ApplySteadyColor(color);colorWaveSequence=null;});
            return delay+waveSettleDuration+waveFlashDuration+waveAnticipationDuration;
        }
    }
}
