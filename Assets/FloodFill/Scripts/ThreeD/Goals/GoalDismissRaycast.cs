using UnityEngine;
namespace FloodFill.ThreeD.Goals
{
    // Transparent only to the dismissal tap; never a permanent full-screen input blocker.
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Goals", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodGoalDismissRaycast3D")]
    public sealed class GoalDismissRaycast : MonoBehaviour, ICanvasRaycastFilter
    {
        public bool IsRaycastLocationValid(Vector2 position,Camera eventCamera)=>SecondaryGoalsUI.ConsumedPointerThisFrame;
    }
}
