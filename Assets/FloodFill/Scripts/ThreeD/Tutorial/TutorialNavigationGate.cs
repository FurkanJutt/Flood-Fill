using UnityEngine;
namespace FloodFill.ThreeD.Tutorial
{
    /// <summary>Scoped presentation ownership for navigation that cannot bypass initial onboarding.</summary>
    [RequireComponent(typeof(UIActionBinding))]
    public sealed class TutorialNavigationGate:MonoBehaviour
    {
        CanvasGroup group;bool owns;float alpha;bool raycasts,interactable;
        void Awake(){group=GetComponent<CanvasGroup>();if(group==null)group=gameObject.AddComponent<CanvasGroup>();}
        void LateUpdate()
        {
            bool blocked=TutorialPolicy.Active&&TutorialPolicy.Owner.State.context==TutorialContext.Onboarding;
            if(blocked&&!owns){alpha=group.alpha;raycasts=group.blocksRaycasts;interactable=group.interactable;owns=true;}
            if(blocked){group.alpha=0;group.blocksRaycasts=group.interactable=false;}
            else if(owns){group.alpha=alpha;group.blocksRaycasts=raycasts;group.interactable=interactable;owns=false;}
        }
        void OnDisable(){if(owns&&group!=null){group.alpha=alpha;group.blocksRaycasts=raycasts;group.interactable=interactable;owns=false;}}
    }
}
