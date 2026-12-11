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
        [Min(.1f),Tooltip("Lesson 6: active play time without a committed move before a free next-move guide.")] public float solverGuidanceSeconds=5;
        public float handDuration=.7f, transitionDuration=.18f;
        public TutorialLesson[] lessons;
        [Tooltip("Optional semantic step text/ordering overrides. Empty nextStep preserves the approved teaching flow.")]
        public TutorialStepRule[] steps=Array.Empty<TutorialStepRule>();
        public string Instruction(int lesson,string id,string fallback)
        {foreach(var rule in steps)if((rule.lesson==0||rule.lesson==lesson)&&rule.id==id&&!string.IsNullOrWhiteSpace(rule.instruction))return rule.instruction;return fallback;}
        public string Next(int lesson,string id,string fallback)
        {foreach(var rule in steps)if((rule.lesson==0||rule.lesson==lesson)&&rule.id==id&&!string.IsNullOrWhiteSpace(rule.nextStep))return rule.nextStep;return fallback;}
        public static string[] StepIds(int level)=>level==1?new[]{"objective","choose","recolor","merge","moves","time","score","coverage","orbit","pan","zoom","reset-view","independent"}:level==4?new[]{"intro","merge-source","merge-destination","merge-confirm","independent"}:level==3?new[]{"intro","hint","hint-follow","independent"}:level==5?new[]{"intro","undo-move","undo","undo-wait","independent"}:level==6?new[]{"intro","solver-info","independent"}:new[]{"intro","power","independent"};
        public string DefaultInstruction(int level,string id)
        {
            var lesson=Lesson(level);
            switch(id)
            {
                case "objective":return "Make the entire connected board one color before moves run out. You can recolor any connected region.";
                case "choose":return "Choose the highlighted color.";
                case "recolor":return "Tap the highlighted region. Connected cubes of its original color change together.";
                case "merge":return "Choose "+TutorialLesson.ColorName(lesson.mergeColor)+", then tap this region. Matching face-neighbors merge into a larger group.";
                case "moves":return "Each normal recolor uses one move. Finish before this move limit.";
                case "time":return "Time Elapsed shows how long you have been playing this level. Finishing faster can help with time-based goals and achievements.";
                case "score":return "Merge separate regions to earn points. Merging more regions in one move earns extra points. Winning adds a bonus, with higher scores for harder levels and fewer moves.";
                case "coverage":return "The bar shows total coverage. To win, the whole board must also be connected in one color.";
                case "orbit":return "Drag with one finger to rotate the board. On desktop, use the left mouse button.";
                case "pan":return "Drag with two fingers to pan. On desktop, drag with the right or middle mouse button.";
                case "zoom":return "Pinch to zoom. On desktop, scroll the mouse wheel.";
                case "reset-view":return "Double-tap anywhere to reset the board’s position and zoom. On desktop, double-click.";
                case "intro":return lesson.introduction;
                case "power":return "FREE tutorial use: select "+"Color Blast"+", choose "+TutorialLesson.ColorName(lesson.color)+" and tap the highlighted cube.";
                case "merge-source":return "FREE tutorial use: select Color Merge, then choose "+TutorialLesson.ColorName(lesson.color)+" as the source. Every block of that color is affected, including disconnected groups and hidden sides.";
                case "merge-destination":return "Choose "+TutorialLesson.ColorName(lesson.mergeColor)+" as the destination. Both colors must exist; the source color will disappear.";
                case "merge-confirm":return "Confirm Color Merge. All matching blocks change together, using no move. Color Merge is available only once per attempt, even after Undo.";
                case "hint":return "Press Smart Hint for one FREE tutorial recommendation. Follow it yourself.";
                case "hint-follow":return "Choose the recommended color and tap the highlighted region. This hint does not play the move for you.";
                case "undo-move":return "Choose "+TutorialLesson.ColorName(lesson.color)+(definitionVersion>=2?", a color absent from this board, and tap this region. Then undo it.":" and tap this region. Then undo it.");
                case "undo":return "Press Undo (FREE). It returns the last action and move. It does not rewind time or refund spent power-ups. Only one action is kept.";
                case "undo-wait":return "Returning to the last view and restoring the board…";
                case "solver-info":return "Complete this tutorial to receive one free Auto Solver. Get more through eligible achievement rewards. It cannot be bought with coins or diamonds. Two completed rewarded ads from the Main Menu provide one Auto Solver.";
                default:return "Your turn! Merge regions and finish the board. Help appears if you pause for a while.";
            }
        }
        public TutorialLesson Lesson(int level)=>lessons[Mathf.Clamp(level-1,0,lessons.Length-1)];
        public NumberedLevelDefinition Definition(int level,Color[] palette)
        {
            var lesson=Lesson(level);int start=level==6&&definitionVersion>=4?0:60;var cells=new System.Collections.Generic.List<VoxelSaveData>();
            for(int logical=0;logical<64;logical++)if(lesson.colors[logical]>=0)cells.Add(new VoxelSaveData{x=logical%4,y=logical/4%4,z=logical/16,colorIndex=lesson.colors[logical],starting=logical==start});
            // Mark the complete initial component, as required by the existing restore contract.
            var seen=new System.Collections.Generic.HashSet<int>{start};var queue=new System.Collections.Generic.Queue<int>();queue.Enqueue(start);
            while(queue.Count>0){int i=queue.Dequeue();foreach(int j in Neighbors(i))if(lesson.colors[j]==lesson.colors[start]&&seen.Add(j))queue.Enqueue(j);}
            foreach(var v in cells){int i=v.x+4*(v.y+4*v.z);v.captured=seen.Contains(i);v.covered=v.captured;}
            var board=new VoxelBoardSaveData{width=4,height=4,depth=4,volumeMode=0,generationSeed=LevelProgression.Seed(0,0,level),currentPlayerColor=lesson.colors[start],voxels=cells.ToArray()};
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
