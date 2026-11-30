using System;
using UnityEngine;
namespace FloodFill.ThreeD
{
    /// <summary>Independent consumable API backed by the shared atomic inventory journal.</summary>
    public static class FloodAutoSolverInventory3D
    {
        private const string Key="FloodFill3D.AutoSolverCount.v1";
        public static int Count=>PowerUps.FloodPowerUpInventory3D.AutoSolverQuantity;
        public static event Action Changed;
        public static string LastError=>PowerUps.FloodPowerUpInventory3D.LastError;
        public static bool Add(int amount)=>PowerUps.FloodPowerUpInventory3D.ChangeAutoSolver(amount);
        public static bool TryUse()=>Count>0&&PowerUps.FloodPowerUpInventory3D.ChangeAutoSolver(-1);
        internal static void NotifyChanged()=>Changed?.Invoke();
    }
}
