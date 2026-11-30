using System;
using UnityEngine;
namespace FloodFill.ThreeD
{
    public sealed partial class VoxelBoardManager3D
    {
        private static readonly Vector3Int[] ScoreDirections={Vector3Int.left,Vector3Int.down,new Vector3Int(0,0,-1)};
        // Whole connected-region recolors only merge components; direct edits and Undo can split them.
        // Rebuild lazily after those edits, then reuse this union table for normal moves.
        private int[] scoreRegionParents;
        private int scoreRegionCount;
        private bool scoreRegionsDirty=true;
        public int ScoreRegionCount {get{if(scoreRegionsDirty)RebuildScoreRegions();return scoreRegionCount;}}
        private int ScoreRoot(int id)
        {int root=id;while(scoreRegionParents[root]!=root)root=scoreRegionParents[root];while(scoreRegionParents[id]!=id){int next=scoreRegionParents[id];scoreRegionParents[id]=root;id=next;}return root;}
        private void JoinScoreRegions(int a,int b)
        {int left=ScoreRoot(a),right=ScoreRoot(b);if(left==right)return;scoreRegionParents[Math.Max(left,right)]=Math.Min(left,right);scoreRegionCount--;}
        private void RebuildScoreRegions()
        {
            int volume=Width*Height*Depth;if(scoreRegionParents==null||scoreRegionParents.Length!=volume)scoreRegionParents=new int[volume];
            for(int i=0;i<volume;i++)scoreRegionParents[i]=-1;
            scoreRegionCount=allVoxels.Count;foreach(var cell in allVoxels){int id=LogicalIndex(cell);scoreRegionParents[id]=id;}
            foreach(var cell in allVoxels)
            {
                int id=LogicalIndex(cell);
                foreach(var d in ScoreDirections)
                {
                    var n=GetCell(cell.X+d.x,cell.Y+d.y,cell.Z+d.z);
                    if(n!=null&&n.ColorIndex==cell.ColorIndex)JoinScoreRegions(id,LogicalIndex(n));
                }
            }
            scoreRegionsDirty=false;
        }
        private void MergeScoringRegion()
        {
            if(scoreRegionsDirty||capturedVoxels.Count==0)return;
            int first=LogicalIndex(capturedVoxels[0]);foreach(var cell in capturedVoxels)JoinScoreRegions(first,LogicalIndex(cell));
        }
    }
}
