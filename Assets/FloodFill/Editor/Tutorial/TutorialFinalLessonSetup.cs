using System;
using System.Linq;
using System.Threading;
using FloodFill.ThreeD;
using FloodFill.ThreeD.Tutorial;
using FloodFill.ThreeD.Solver;
using FloodFill.ThreeD.Goals;
using UnityEditor;
using UnityEngine;
namespace FloodFill.EditorTools
{
    public static class TutorialFinalLessonSetup
    {
        public static void ApplyBatch()
        {
            if(!Application.isBatchMode||!Application.dataPath.Contains("/tmp/"))throw new InvalidOperationException("Isolated authoring project required.");
            const string path="Assets/FloodFill/Resources/FloodTutorial.asset";
            var config=AssetDatabase.LoadAssetAtPath<TutorialConfiguration>(path);
            if(config.definitionVersion==3&&AssetDatabase.LoadAssetAtPath<TutorialConfiguration>("Assets/FloodFill/Resources/FloodTutorialV3.asset")==null)
                AssetDatabase.CopyAsset(path,"Assets/FloodFill/Resources/FloodTutorialV3.asset");
            if(config.definitionVersion<4)
            {
                var lesson=config.Lesson(6);lesson.colors=Enumerable.Repeat(-1,64).ToArray();
                var random=new System.Random(unchecked(LevelProgression.Seed(0,0,6)^0x5F3759DF));
                // Same full-grid shell, seed, color RNG and x/y/z traversal as a regular level.
                for(int x=0;x<4;x++)for(int y=0;y<4;y++)for(int z=0;z<4;z++)
                    if(x==0||x==3||y==0||y==3||z==0||z==3)lesson.colors[x+4*(y+4*z)]=random.Next(0,6);
                var positions=Enumerable.Range(0,64).Where(i=>lesson.colors[i]>=0).ToArray();
                var snapshot=new BoardSnapshot(4,4,4,6,positions,positions.Select(i=>(byte)lesson.colors[i]).ToArray(),Array.IndexOf(positions,0));
                if(!RegionGraph.TryBuild(snapshot,out var graph))throw new Exception("Regular final-lesson board is invalid.");
                var solution=MoveSolver.Solve(graph,new MoveSolverSettings{balance=GameBalance.Snapshot()},false);
                if(!solution.SolutionValidated||positions.Select(i=>lesson.colors[i]).Distinct().Count()!=6)throw new Exception("Final lesson must have all six colors and a validated solution.");
                lesson.target=0;lesson.color=lesson.colors[0];lesson.witnessColors=solution.BestColorSequence;lesson.witnessRegions=solution.BestRegionSequence;
                int budget=solution.BudgetProfile.GetMoves(Difficulty.Easy);
                var trace=SecondaryGoalGenerator.Trace(graph,lesson.witnessRegions,lesson.witnessColors,budget,2048);
                lesson.goals=SecondaryGoalGenerator.Generate(trace,budget,0,0,LevelProgression.Seed(0,0,6),Resources.Load<SecondaryGoalSettings>("FloodSecondaryGoals"),CancellationToken.None,out _);
                config.definitionVersion=4;
            }
            config.solverGuidanceSeconds=5;
            config.Definition(6,new[]{Color.green,Color.magenta,Color.yellow,new Color(1,.5f,0),Color.blue,Color.cyan});
            EditorUtility.SetDirty(config);AssetDatabase.SaveAssets();EditorApplication.Exit(0);
        }
    }
}
