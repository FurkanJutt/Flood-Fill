using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD
{
    [RequireComponent(typeof(CanvasGroup))]
    public class PromptMotion:MonoBehaviour
    {
        public RectTransform card;
        [Min(.01f)] public float openDuration=.24f,closeDuration=.26f;
        [Min(.01f)] public float backdropFadeDuration=.075f;
        [Tooltip("Optional buttons that pop in after the panel finishes opening, in this order.")]
        public Transform[] buttonElements;
        [Serializable] public class ComponentGroup
        {
            public string label;
            public Transform[] elements;
        }
        [Tooltip("Related labels and controls pop in together, before the buttons.")]
        public ComponentGroup[] componentGroups;
        [Min(.01f)] public float buttonPopDuration=.16f;
        [Min(0)] public float buttonStagger=.035f;
        public bool IsClosing {get;private set;}
        CanvasGroup fade;UIFit fitted;Sequence animation;Vector3 restingScale;bool captured;
        Image hiddenIcon;bool iconWasEnabled;
        readonly Dictionary<Transform,Vector3> buttonScales=new Dictionary<Transform,Vector3>();
        protected virtual void OnEnable(){if(Application.isPlaying)Open();}
        public void Open()
        {
            if(card==null)return;
            animation?.Kill();RestoreButtons();RestoreIcon();IsClosing=false;
            fade=GetComponent<CanvasGroup>();
            fitted=card.GetComponent<UIFit>();
            if(!captured){restingScale=card.localScale;captured=true;}
            fade.interactable=true;fade.blocksRaycasts=true;fade.alpha=0;SetPanelScale(.78f);
            animation=DOTween.Sequence().SetUpdate(true).SetLink(gameObject,LinkBehaviour.KillOnDisable)
                .Join(ScalePanel(1,openDuration,Ease.OutBack))
                .Join(fade.DOFade(1,openDuration*.8f));
            int index=0;
            foreach(var group in componentGroups??Array.Empty<ComponentGroup>())
            {
                if(group==null)continue;
                bool added=false;
                foreach(var element in group.elements??Array.Empty<Transform>())
                    added|=AddElement(element,openDuration+index*buttonStagger);
                if(added)index++;
            }
            foreach(var button in buttonElements??Array.Empty<Transform>())
            {
                if(AddElement(button,openDuration+index*buttonStagger))index++;
            }
            animation.OnComplete(()=>{animation=null;RestoreButtons();});
        }
        bool AddElement(Transform element,float start)
        {
            if(element==null||!element.gameObject.activeInHierarchy||buttonScales.ContainsKey(element))return false;
            var scale=element.localScale;buttonScales.Add(element,scale);element.localScale=Vector3.zero;
            animation.Insert(start,element.DOScale(scale,buttonPopDuration).SetEase(Ease.OutBack).SetTarget(this));
            return true;
        }
        public void FinishOpening(){if(!IsClosing)animation?.Complete(true);}
        public void Close(Action completed,Image flyingIcon=null)
        {
            if(IsClosing)return;
            if(card==null){completed?.Invoke();return;}
            animation?.Kill();RestoreButtons();IsClosing=true;fade=GetComponent<CanvasGroup>();fade.interactable=false;
            if(flyingIcon!=null){hiddenIcon=flyingIcon;iconWasEnabled=flyingIcon.enabled;flyingIcon.enabled=false;}
            animation=DOTween.Sequence().SetUpdate(true).SetLink(gameObject,LinkBehaviour.KillOnDisable)
                // The full-screen shade stays at its original size and opacity until
                // the panel is fully collapsed, then fades away quickly.
                .Append(ScalePanel(0,closeDuration,Ease.InQuad))
                .Append(fade.DOFade(0,backdropFadeDuration))
                .OnComplete(()=>{animation=null;completed?.Invoke();});
        }
        void SetPanelScale(float scale)
        {
            if(fitted!=null)fitted.SetPresentationScale(scale);else card.localScale=restingScale*scale;
        }
        Tween ScalePanel(float scale,float duration,Ease ease)
        {
            if(fitted!=null)return DOTween.To(()=>fitted.PresentationScale,fitted.SetPresentationScale,scale,duration).SetEase(ease).SetTarget(card);
            return card.DOScale(restingScale*scale,duration).SetEase(ease);
        }
        void RestoreIcon(){if(hiddenIcon!=null)hiddenIcon.enabled=iconWasEnabled;hiddenIcon=null;}
        void RestoreButtons(){foreach(var pair in buttonScales)if(pair.Key!=null)pair.Key.localScale=pair.Value;buttonScales.Clear();}
        protected virtual void OnDisable()
        {
            animation?.Kill();animation=null;RestoreButtons();RestoreIcon();IsClosing=false;
            if(captured&&card!=null)SetPanelScale(1);
            if(fade!=null){fade.alpha=1;fade.interactable=true;}
        }
    }
}
