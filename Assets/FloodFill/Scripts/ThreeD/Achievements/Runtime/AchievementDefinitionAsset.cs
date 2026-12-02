using UnityEngine;
namespace FloodFill.ThreeD.Achievements
{
    [CreateAssetMenu(menuName="Flood Fill/Achievements/Definition")]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Achievements", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodAchievementDefinition")]
    public sealed class AchievementDefinitionAsset:ScriptableObject
    {
        public AchievementDefinition definition=new AchievementDefinition();
        public Sprite icon;
    }
}
