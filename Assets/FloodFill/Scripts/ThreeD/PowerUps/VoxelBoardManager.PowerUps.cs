using System;
using System.Collections;
using DG.Tweening;
using System.Collections.Generic;
using UnityEngine;
using FloodFill.ThreeD.PowerUps;
namespace FloodFill.ThreeD
{
    public sealed partial class VoxelBoardManager
    {
        public event Action PowerUpBoardChanged;
        public long PowerUpRevision {get;private set;}
        public float VisualsSettledAt {get;private set;}
        public Transform PowerUpBoardRoot=>boardRoot;
        public float PowerUpVoxelWidth=>voxelSize;
        public float PowerUpSpacing=>voxelSize+voxelGap;
        public IReadOnlyList<VoxelCell> ActiveCells=>allVoxels;
        public IReadOnlyList<VoxelCell> CapturedCells=>capturedVoxels;
        public Color PaletteColor(int color)=>palette[Mathf.Clamp(color,0,palette.Length-1)];
        public int PaletteCount=>palette.Length;
        public int LogicalIndex(VoxelCell cell)=>cell.X+width*(cell.Y+height*cell.Z);
        public VoxelCell CellAtLogical(int index)=>GetCell(index%width,index/width%height,index/(width*height));
        private readonly List<VoxelCell> powerEditCells=new List<VoxelCell>(7);
        private readonly Color[] powerOldColors=new Color[7];
        private void MarkPowerUpBoardChanged(bool mergedOnly=false){if(!mergedOnly)scoreRegionsDirty=true;PowerUpRevision++;PowerUpBoardChanged?.Invoke();}
        public bool IsValidPowerTarget(VoxelCell cell)=>cell!=null&&cell.gameObject.activeInHierarchy&&GetCell(cell.X,cell.Y,cell.Z)==cell;
        public int GetPowerTargets(VoxelCell center,bool blast,List<VoxelCell> output)
        {
            output.Clear();if(!IsValidPowerTarget(center))return 0;output.Add(center);
            if(blast)foreach(var d in Directions){var next=GetCell(center.X+d.x,center.Y+d.y,center.Z+d.z);if(next!=null)output.Add(next);}
            return output.Count;
        }
        private long colorPresenceRevision=-1;
        private bool[] presentColors;
        public bool HasColor(int color)
        {
            if(color<0||color>=palette.Length)return false;
            if(presentColors==null||presentColors.Length!=palette.Length){presentColors=new bool[palette.Length];colorPresenceRevision=-1;}
            if(colorPresenceRevision!=PowerUpRevision)
            {
                Array.Clear(presentColors,0,presentColors.Length);
                foreach(var cell in allVoxels)presentColors[cell.ColorIndex]=true;
                colorPresenceRevision=PowerUpRevision;
            }
            return presentColors[color];
        }
        private Coroutine mergeVisualRoutine;
        public bool MergeVisualsPending=>mergeVisualRoutine!=null;
        private IEnumerator RevealMergeColors(Color from,Color to,PowerUpDefinition definition,float duration,float blockDelay)
        {
            // Let the closed modal render and the transaction/save frame finish first.
            yield return null;
            for(int i=0;i<powerEditCells.Count;i++)
                powerEditCells[i].AnimatePowerVisual(from,to,duration,i*blockDelay,definition.animationEasing,definition.enableScalePop,definition.scalePopIntensity);
            VisualsSettledAt=Time.time+LastRecolorAnimationDuration;
            mergeVisualRoutine=null;
            if(winIntroSequence!=null)winIntroSequence.Play();
        }
        public bool TryMergeColors(int source,int destination,PowerUpSettings settings)
        {
            if(settings==null||source==destination||!HasColor(source)||!HasColor(destination))return false;
            powerEditCells.Clear();foreach(var cell in allVoxels)if(cell.ColorIndex==source)powerEditCells.Add(cell);
            var definition=settings.colorMerge;var from=palette[source];var to=palette[destination];
            // One logical operation, including disconnected/off-camera regions. Rebuild only once.
            foreach(var cell in powerEditCells){cell.SetMergeLogicalColor(destination);coveredVoxels.Add(cell);}
            LastRecolorAnimationDuration=0;RecalculateCapturedRegion(powerEditCells[0],false);
            float duration=Mathf.Max(.05f,definition.animationDuration);
            int intervals=powerEditCells.Count-1;
            float blockDelay=intervals>0?Mathf.Min(Mathf.Max(0,settings.mergeBlockDelay),Mathf.Max(0,settings.mergeMaximumStaggerDuration)/intervals):0;
            LastRecolorAnimationDuration=duration+intervals*blockDelay;
            VisualsSettledAt=Time.time+LastRecolorAnimationDuration;
            mergeVisualRoutine=StartCoroutine(RevealMergeColors(from,to,definition,duration,blockDelay));
            MarkPowerUpBoardChanged();return true;
        }
        public bool TryPowerRecolor(VoxelCell center,int color,bool blast,PowerUpSettings settings)
        {
            // This legacy call shape is kept for test/tool callers; false now means whole-color Merge.
            if(!blast)return IsValidPowerTarget(center)&&TryMergeColors(center.ColorIndex,color,settings);
            if(color<0||color>=palette.Length||GetPowerTargets(center,true,powerEditCells)==0)return false;
            bool changed=false;
            for(int i=0;i<powerEditCells.Count;i++){var c=powerEditCells[i];powerOldColors[i]=palette[c.ColorIndex];changed|=c.ColorIndex!=color;}
            if(!changed)return false;
            // First commit every logical color, then rebuild the active component once. Splits are not assumed away.
            for(int i=0;i<powerEditCells.Count;i++)if(powerEditCells[i].ColorIndex!=color)powerEditCells[i].SetColor(color,palette[color]);
            LastRecolorAnimationDuration=0;
            RecalculateCapturedRegion(center,false);
            var definition=settings.colorBlast;
            for(int i=0;i<powerEditCells.Count;i++)
            {
                if(powerOldColors[i]==palette[color])continue;
                float delay=i>0?settings.neighborWaveDelay:0;
                float duration=i==0?settings.centerCubeTransitionDuration:definition.animationDuration-settings.neighborWaveDelay;
                duration=Mathf.Max(.05f,duration);
                powerEditCells[i].AnimatePowerVisual(powerOldColors[i],palette[color],duration,delay,definition.animationEasing,definition.enableScalePop,definition.scalePopIntensity);
                LastRecolorAnimationDuration=Mathf.Max(LastRecolorAnimationDuration,delay+duration);
            }
            VisualsSettledAt=Time.time+LastRecolorAnimationDuration;
            MarkPowerUpBoardChanged();return true;
        }
        public void CollectRegion(VoxelCell origin,List<VoxelCell> output)
        {
            output.Clear();if(!IsValidPowerTarget(origin))return;
            var visited=new HashSet<VoxelCell>();visited.Add(origin);output.Add(origin);
            for(int head=0;head<output.Count;head++)foreach(var d in Directions)
            {var c=output[head];var n=GetCell(c.X+d.x,c.Y+d.y,c.Z+d.z);if(n!=null&&n.ColorIndex==origin.ColorIndex&&visited.Add(n))output.Add(n);}
        }
        public void PreviewPowerVisual(VoxelCell center,bool blast,PowerUpSettings settings)
        {
            if(!blast)
            {
                if(!IsValidPowerTarget(center))return;
                var defMerge=settings.colorMerge;foreach(var cell in allVoxels)if(cell.ColorIndex==center.ColorIndex)
                    cell.AnimatePowerPreview(palette[cell.ColorIndex],palette[(cell.ColorIndex+1)%palette.Length],defMerge.animationDuration,0,defMerge.animationEasing,defMerge.enableScalePop,defMerge.scalePopIntensity);
                return;
            }
            if(GetPowerTargets(center,true,powerEditCells)==0)return;
            var def=settings.colorBlast;
            for(int i=0;i<powerEditCells.Count;i++)
            {
                var c=powerEditCells[i];Color steady=palette[c.ColorIndex],preview=palette[(c.ColorIndex+1)%palette.Length];
                c.AnimatePowerPreview(steady,preview,def.animationDuration,blast&&i>0?settings.neighborWaveDelay:0,def.animationEasing,def.enableScalePop,def.scalePopIntensity);
            }
        }
        public void FinishPowerVisuals()
        {
            if(mergeVisualRoutine!=null){StopCoroutine(mergeVisualRoutine);mergeVisualRoutine=null;if(winIntroSequence!=null)winIntroSequence.Play();}
            VisualsSettledAt=Time.time;
        }
        public void ResetPowerVisuals(){foreach(var c in allVoxels)c.SetColor(c.ColorIndex,palette[c.ColorIndex]);FinishPowerVisuals();}
    }
    public sealed partial class VoxelCell
    {
        public void SetMergeLogicalColor(int colorIndex){ColorIndex=colorIndex;}
        public void AnimatePowerVisual(Color from,Color to,float duration,float delay,DG.Tweening.Ease easing,bool pop,float amount)
        {
            EnsureRenderers();colorWaveSequence?.Kill();
            if(visual!=null){visual.DOKill();visual.localScale=visualRestingScale;}
            ApplyDisplayColor(from);
            var sequence=DG.Tweening.DOTween.Sequence().AppendInterval(Mathf.Max(0,delay));
            sequence.Append(DG.Tweening.DOVirtual.Color(from,to,duration,ApplyDisplayColor).SetEase(easing));
            if(pop&&visual!=null)sequence.Join(visual.DOPunchScale(visualRestingScale*Mathf.Clamp(amount,0,.15f),duration,3,.5f));
            sequence.OnComplete(()=>{ApplySteadyColor(to);if(visual!=null)visual.localScale=visualRestingScale;colorWaveSequence=null;});
            colorWaveSequence=sequence;
        }
        public void AnimatePowerPreview(Color steady,Color preview,float duration,float delay,DG.Tweening.Ease easing,bool pop,float amount)
        {
            AnimatePowerVisual(steady,preview,duration*.5f,delay,easing,pop,amount);
            // Append a visual-only return; the logical ColorIndex never changes.
            colorWaveSequence.OnComplete(null).Append(DG.Tweening.DOVirtual.Color(preview,steady,duration*.5f,ApplyDisplayColor));
            colorWaveSequence.OnComplete(()=>{ApplySteadyColor(steady);if(visual!=null)visual.localScale=visualRestingScale;colorWaveSequence=null;});
        }
    }
}
