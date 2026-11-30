using UnityEngine;
namespace FloodFill.ThreeD.Economy
{
    [CreateAssetMenu(menuName="Flood Fill/Economy Configuration")]
    public sealed class FloodEconomyConfig3D:ScriptableObject
    {
        public FloodEconomyValues3D values=new FloodEconomyValues3D();
        private static FloodEconomyConfig3D cached;
        public static FloodEconomyConfig3D Asset=>cached!=null?cached:cached=Resources.Load<FloodEconomyConfig3D>("FloodEconomy");
        public static FloodEconomyValues3D Values=>Asset!=null?Asset.values:defaults;
        private static readonly FloodEconomyValues3D defaults=new FloodEconomyValues3D();
    }
}
