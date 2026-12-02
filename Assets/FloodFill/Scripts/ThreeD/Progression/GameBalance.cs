using FloodFill.ThreeD.Solver;
using UnityEngine;
namespace FloodFill.ThreeD
{
    [CreateAssetMenu(menuName="Flood Fill/Game Balance")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodGameBalance3D")]
    public sealed class GameBalance:ScriptableObject
    {
        public GameBalanceValues values=new GameBalanceValues();
        private static GameBalance cached;
        public static GameBalance Asset=>cached!=null?cached:cached=Resources.Load<GameBalance>("FloodGameBalance");
        public static GameBalanceValues Snapshot()
        {
            var asset=Asset;
            if(asset==null||asset.values==null){Debug.LogError("FloodGameBalance configuration is missing. Using recommended balance values.");return new GameBalanceValues();}
            var errors=asset.values.Validate();if(errors.Count>0){Debug.LogError("Invalid game balance: "+string.Join("; ",errors));return new GameBalanceValues();}
            return asset.values.Clone();
        }
    }
}
