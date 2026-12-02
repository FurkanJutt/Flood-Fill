using System;
using System.Threading;

namespace FloodFill.ThreeD.Solver
{
    // Compatibility facade: runtime and Editor callers share exactly the same engine.
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Solver", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodFillMoveSolver3D")]
    public static class MoveSolver
    {
        public static SolverResult SolveGuaranteedFallback(RegionGraph graph, MoveSolverSettings settings, CancellationToken cancellationToken = default)
            => SolveCore(graph, settings, false, cancellationToken, true);
        public static SolverResult Solve(RegionGraph graph, MoveSolverSettings settings,
            bool useDevelopmentBudget, CancellationToken cancellationToken = default)
            => SolveCore(graph, settings, useDevelopmentBudget, cancellationToken, false);
        private static SolverResult SolveCore(RegionGraph graph, MoveSolverSettings settings,
            bool development, CancellationToken token, bool fallback)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));
            settings ??= new MoveSolverSettings();
            SolverResult result = new Solver(graph, settings.CreateRuntimeSettings(development), token).Run(fallback);
            result.BudgetProfile = MoveBudgetCalculator.Calculate(result.BestMoveCount, graph.RegionCount, result.IsProvenOptimal, settings);
            return result;
        }
    }
}
