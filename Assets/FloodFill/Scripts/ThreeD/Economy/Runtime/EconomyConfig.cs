using UnityEngine;
namespace FloodFill.ThreeD.Economy
{
    [CreateAssetMenu(menuName="Flood Fill/Economy Configuration")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodEconomyConfig3D")]
    public sealed class EconomyConfig:ScriptableObject
    {
        public EconomyValues values=new EconomyValues();
        private static EconomyConfig cached;
        public static EconomyConfig Asset=>cached!=null?cached:cached=Resources.Load<EconomyConfig>("FloodEconomy");
        public static EconomyValues Values=>Asset!=null?Asset.values:defaults;
        private static readonly EconomyValues defaults=new EconomyValues();
    }
}
