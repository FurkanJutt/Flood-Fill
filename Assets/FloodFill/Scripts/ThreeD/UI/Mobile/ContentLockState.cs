using UnityEngine;
namespace FloodFill.ThreeD
{
    /// <summary>Visual state only: the Button continues receiving locked-content taps.</summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodContentLockState3D")]
    public sealed class ContentLockState:MonoBehaviour
    {
        public CanvasGroup visuals;
        public GameObject lockIcon;
        [Range(0,1)] public float normalAlpha=1,lockedAlpha=.55f;
        public void SetLocked(bool locked)
        {if(visuals!=null)visuals.alpha=locked?lockedAlpha:normalAlpha;if(lockIcon!=null)lockIcon.SetActive(locked);}
    }
}
