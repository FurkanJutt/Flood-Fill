using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Advertisements
{
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class SolverAdvertisementPromptMotion:MonoBehaviour
    {
        public RectTransform card;
        [Min(.01f)] public float openDuration=.24f,closeDuration=.26f;
        public bool IsClosing {get;private set;}
        CanvasGroup fade;Sequence animation;Vector3 restingScale;bool captured;
        Image hiddenIcon;bool iconWasEnabled;
        void OnEnable(){if(Application.isPlaying)Open();}
        public void Open()
        {
            if(card==null)return;
            animation?.Kill();RestoreIcon();IsClosing=false;
            fade=GetComponent<CanvasGroup>();
            if(!captured){restingScale=card.localScale;captured=true;}
            fade.interactable=true;fade.blocksRaycasts=true;fade.alpha=0;card.localScale=restingScale*.78f;
            animation=DOTween.Sequence().SetUpdate(true).SetLink(gameObject,LinkBehaviour.KillOnDisable)
                .Join(card.DOScale(restingScale,openDuration).SetEase(Ease.OutBack))
                .Join(fade.DOFade(1,openDuration*.8f)).OnComplete(()=>animation=null);
        }
        public void Close(Action completed,Image flyingIcon=null)
        {
            if(IsClosing)return;
            if(card==null){completed?.Invoke();return;}
            animation?.Kill();IsClosing=true;fade=GetComponent<CanvasGroup>();fade.interactable=false;
            if(flyingIcon!=null){hiddenIcon=flyingIcon;iconWasEnabled=flyingIcon.enabled;flyingIcon.enabled=false;}
            animation=DOTween.Sequence().SetUpdate(true).SetLink(gameObject,LinkBehaviour.KillOnDisable)
                // Keep the card visible while it collapses; an immediate fade masked the
                // old 22% shrink, making dismissal look like an abrupt disappearance.
                .Join(card.DOScale(restingScale*.02f,closeDuration).SetEase(Ease.InQuad))
                .Insert(closeDuration*.7f,fade.DOFade(0,closeDuration*.3f))
                .OnComplete(()=>{animation=null;completed?.Invoke();});
        }
        void RestoreIcon(){if(hiddenIcon!=null)hiddenIcon.enabled=iconWasEnabled;hiddenIcon=null;}
        void OnDisable()
        {
            animation?.Kill();animation=null;RestoreIcon();IsClosing=false;
            if(captured&&card!=null)card.localScale=restingScale;
            if(fade!=null){fade.alpha=1;fade.interactable=true;}
        }
    }
}
