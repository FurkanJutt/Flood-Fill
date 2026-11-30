using FloodFill.ThreeD.Solver;
using UnityEngine;
namespace FloodFill.ThreeD
{
    [CreateAssetMenu(menuName="Flood Fill/Game Balance")]
    public sealed class FloodGameBalance3D:ScriptableObject
    {
        public FloodGameBalanceValues3D values=new FloodGameBalanceValues3D();
        private static FloodGameBalance3D cached;
        public static FloodGameBalance3D Asset=>cached!=null?cached:cached=Resources.Load<FloodGameBalance3D>("FloodGameBalance");
        public static FloodGameBalanceValues3D Snapshot()
        {
            var asset=Asset;
            if(asset==null||asset.values==null){Debug.LogError("FloodGameBalance configuration is missing. Using recommended balance values.");return new FloodGameBalanceValues3D();}
            var errors=asset.values.Validate();if(errors.Count>0){Debug.LogError("Invalid game balance: "+string.Join("; ",errors));return new FloodGameBalanceValues3D();}
            return asset.values.Clone();
        }
    }
}
