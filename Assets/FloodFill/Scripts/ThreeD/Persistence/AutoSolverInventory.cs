using System;
using UnityEngine;
namespace FloodFill.ThreeD
{
    /// <summary>Independent consumable API backed by the shared atomic inventory journal.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodAutoSolverInventory3D")]
    public static class AutoSolverInventory
    {
        private const string Key="FloodFill3D.AutoSolverCount.v1";
        public static int Count=>PowerUps.PowerUpInventory.AutoSolverQuantity;
        public static event Action Changed;
        public static string LastError=>PowerUps.PowerUpInventory.LastError;
        public static bool Add(int amount)=>PowerUps.PowerUpInventory.ChangeAutoSolver(amount);
        public static bool TryUse()=>Count>0&&PowerUps.PowerUpInventory.ChangeAutoSolver(-1);
        internal static void NotifyChanged()=>Changed?.Invoke();
    }
}
