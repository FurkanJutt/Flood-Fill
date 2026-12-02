using DG.Tweening;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace FloodFill.ThreeD
{
    // Keep touch targets stationary while fingers are down. Input remains with uGUI.
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodTouchInput3D")]
    public static class TouchInput
    {
        public static bool UsesTouch
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return Application.isMobilePlatform||Touchscreen.current!=null;
#else
                return Application.isMobilePlatform;
#endif
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ConfigureMobileFrameRate()
        {
            if(Application.isMobilePlatform)Application.targetFrameRate=60;
        }
        public static void PressFeedback(Transform target,float amount=.045f,float duration=.18f)
        {
            target.DOKill();
            var feedback=target.GetComponent<ButtonFeedback>();
            if(feedback==null)feedback=target.gameObject.AddComponent<ButtonFeedback>();
            feedback.Play(amount,duration);
        }
        public static void ShowFeedback(Transform target)
        {
            target.DOKill();
            var fade=target.GetComponent<CanvasGroup>();if(fade==null)fade=target.gameObject.AddComponent<CanvasGroup>();
            fade.DOKill();fade.alpha=.85f;fade.DOFade(1,.12f).SetUpdate(true);
        }
    }
}
