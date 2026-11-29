using UnityEngine;
namespace FloodFill.ThreeD
{
    /// <summary>Visual state only: the Button continues receiving locked-content taps.</summary>
    public sealed class FloodContentLockState3D:MonoBehaviour
    {
        public CanvasGroup visuals;
        public GameObject lockIcon;
        [Range(0,1)] public float normalAlpha=1,lockedAlpha=.55f;
        public void SetLocked(bool locked)
        {if(visuals!=null)visuals.alpha=locked?lockedAlpha:normalAlpha;if(lockIcon!=null)lockIcon.SetActive(locked);}
    }
}
