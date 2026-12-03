using System;
using FloodFill.ThreeD.Goals;
using FloodFill.ThreeD.Solver;
using UnityEngine;
namespace FloodFill.ThreeD.Tutorial
{
    [Serializable] public sealed class TutorialLesson
    {
        public int level;
        public string title;
        [TextArea] public string introduction;
        [Tooltip("64 logical positions; -1 marks the hollow interior.")] public int[] colors;
        public int target=60, color=1, mergeColor=2;
        public static string ColorName(int color)=>new[]{"green","purple","yellow","orange","blue","cyan"}[Mathf.Clamp(color,0,5)];
        public int[] witnessRegions, witnessColors;
        public SecondaryGoalDefinition[] goals;
    }
    [Serializable] public sealed class TutorialStepRule
    {
        public int lesson; // 0 applies to all six lessons.
        public string id, nextStep;
        [TextArea] public string instruction;
    }
    [CreateAssetMenu(menuName="Flood Fill/Tutorial Configuration")]
    public sealed class TutorialConfiguration:ScriptableObject
    {
        public int definitionVersion=1;
        public float reminderSeconds=6, independentHintSeconds=15, guidanceCooldown=12, solverSuggestionSeconds=45;
        public float handDuration=.7f, transitionDuration=.18f;
        public TutorialLesson[] lessons;
        [Tooltip("Optional semantic step text/ordering overrides. Empty nextStep preserves the approved teaching flow.")]
        public TutorialStepRule[] steps=Array.Empty<TutorialStepRule>();
        public string Instruction(int lesson,string id,string fallback)
        {foreach(var rule in steps)if((rule.lesson==0||rule.lesson==lesson)&&rule.id==id&&!string.IsNullOrWhiteSpace(rule.instruction))return rule.instruction;return fallback;}
        public string Next(int lesson,string id,string fallback)
        {foreach(var rule in steps)if((rule.lesson==0||rule.lesson==lesson)&&rule.id==id&&!string.IsNullOrWhiteSpace(rule.nextStep))return rule.nextStep;return fallback;}
        public TutorialLesson Lesson(int level)=>lessons[Mathf.Clamp(level-1,0,lessons.Length-1)];
        public NumberedLevelDefinition Definition(int level,Color[] palette)
        {
            var lesson=Lesson(level);var cells=new System.Collections.Generic.List<VoxelSaveData>();
            for(int logical=0;logical<64;logical++)if(lesson.colors[logical]>=0)cells.Add(new VoxelSaveData{x=logical%4,y=logical/4%4,z=logical/16,colorIndex=lesson.colors[logical],starting=logical==60});
            // Mark the complete initial component, as required by the existing restore contract.
            var seen=new System.Collections.Generic.HashSet<int>{60};var queue=new System.Collections.Generic.Queue<int>();queue.Enqueue(60);
            while(queue.Count>0){int i=queue.Dequeue();foreach(int j in Neighbors(i))if(lesson.colors[j]==lesson.colors[60]&&seen.Add(j))queue.Enqueue(j);}
            foreach(var v in cells){int i=v.x+4*(v.y+4*v.z);v.captured=seen.Contains(i);v.covered=v.captured;}
            var board=new VoxelBoardSaveData{width=4,height=4,depth=4,volumeMode=0,generationSeed=LevelProgression.Seed(0,0,level),currentPlayerColor=lesson.colors[60],voxels=cells.ToArray()};
            var d=new NumberedLevelDefinition{id=SessionPersistence.LevelId(0,0,level),level=level,mode=0,difficulty=0,seed=board.generationSeed,board=board,palette=(Color[])palette.Clone(),goals=lesson.goals??Array.Empty<SecondaryGoalDefinition>(),witnessRegions=lesson.witnessRegions,witnessColors=lesson.witnessColors,progressionVersion=LevelProgression.Rules.configurationVersion,generationParameters="Authored tutorial v"+definitionVersion};
            if(!RegionGraph.TryBuild(d.Snapshot(),out var graph))throw new InvalidOperationException("Invalid teaching graph.");
            d.regionCount=graph.RegionCount;d.initialCaptured=seen.Count;
            d.budgetProfile=MoveBudgetCalculator.Calculate(d.witnessColors.Length,graph.RegionCount,false,new MoveSolverSettings{balance=GameBalance.Snapshot()});d.moveBudget=d.budgetProfile.GetMoves(Difficulty.Easy);
            var trace=SecondaryGoalGenerator.Trace(graph,d.witnessRegions,d.witnessColors,d.moveBudget,2048);
            foreach(var goal in d.goals)if(!SecondaryGoalGenerator.Demonstrated(goal,trace))throw new InvalidOperationException("Teaching goal has no witness.");
            d.boardHash=SessionPersistence.BoardHash(board);return d;
        }
        public static System.Collections.Generic.IEnumerable<int> Neighbors(int i)
        {
            int x=i%4,y=i/4%4,z=i/16;
            if(x>0)yield return i-1;if(x<3)yield return i+1;if(y>0)yield return i-4;if(y<3)yield return i+4;if(z>0)yield return i-16;if(z<3)yield return i+16;
        }
    }
}
