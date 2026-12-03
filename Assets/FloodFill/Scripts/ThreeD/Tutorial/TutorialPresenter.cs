using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Tutorial
{
    /// <summary>Animates authored sprite Images; creates no textures, meshes or generated graphics.</summary>
    public sealed class TutorialPresenter:MonoBehaviour
    {
        public GameObject panel;
        public TMP_Text instruction;
        public Button acknowledge,exit;
        public RectTransform hand;
        public CanvasGroup group;
        public Transform worldTarget;
        private RectTransform target;
        private Outline informationOutline;
        private bool outlineWasEnabled, information;
        private Color outlineColor;
        private Vector2 outlineDistance;
        private Tween highlightTween;
        private void ReleaseInformation()
        {
            highlightTween?.Kill();highlightTween=null;
            if(informationOutline!=null){informationOutline.effectColor=outlineColor;informationOutline.effectDistance=outlineDistance;informationOutline.enabled=outlineWasEnabled;}
            informationOutline=null;
        }
        private Vector3 resting;
        private Canvas canvas;
        private Image background;
        private RectTransform frame;
        private void Awake()
        {
            background=panel.GetComponent<Image>();canvas=GetComponentInParent<Canvas>();frame=(RectTransform)hand.parent;
            acknowledge.onClick.AddListener(()=>TutorialManager.Instance?.Acknowledge());
            exit.onClick.AddListener(()=>TutorialManager.Instance?.ExitPractice());resting=hand.localScale;
        }
        public void Show(string text,bool reading,RectTransform anchor,bool practice,bool informational=false)
        {
            ReleaseInformation();information=informational;
            if(information&&anchor!=null)
            {
                informationOutline=anchor.GetComponent<Outline>();
                if(informationOutline!=null)
                {
                    outlineWasEnabled=informationOutline.enabled;outlineColor=informationOutline.effectColor;outlineDistance=informationOutline.effectDistance;
                    informationOutline.enabled=true;informationOutline.effectDistance=new Vector2(4,-4);informationOutline.effectColor=Color.white;
                    highlightTween=DOTween.To(()=>informationOutline.effectColor,c=>{if(informationOutline!=null)informationOutline.effectColor=c;},new Color(1,1,1,.45f),.7f).SetLoops(-1,LoopType.Yoyo).SetUpdate(true);
                }
            }
            instruction.text=text;if(background!=null)background.raycastTarget=reading;target=anchor;
            acknowledge.gameObject.SetActive(reading);exit.gameObject.SetActive(practice);
            panel.SetActive(true);group.DOKill();group.alpha=.6f;group.DOFade(1,TutorialManager.Instance!=null?TutorialManager.Instance.configuration.transitionDuration:.18f).SetUpdate(true);
            hand.gameObject.SetActive(!information&&(anchor!=null||worldTarget!=null));hand.DOKill();hand.localScale=resting;
            if(!information&&(anchor!=null||worldTarget!=null))hand.DOScale(resting*1.1f,TutorialManager.Instance!=null?TutorialManager.Instance.configuration.handDuration:.7f).SetLoops(-1,LoopType.Yoyo).SetUpdate(true);
        }
        public void Remind(){if(panel.activeSelf){group.DOKill();group.DOFade(.65f,.2f).SetLoops(2,LoopType.Yoyo).SetUpdate(true);}}
        public void Hide(){ReleaseInformation();panel.SetActive(false);hand.DOKill();hand.gameObject.SetActive(false);target=null;worldTarget=null;}
        private void LateUpdate()
        {
            if(!panel.activeInHierarchy)return;
            Camera uiCamera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            Vector2 screen;
            if(target!=null)screen=RectTransformUtility.WorldToScreenPoint(uiCamera,target.TransformPoint(target.rect.center));
            else if(worldTarget!=null&&Camera.main!=null)screen=Camera.main.WorldToScreenPoint(worldTarget.position);
            else return;
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)hand.parent,screen,uiCamera,out var local))
            {hand.gameObject.SetActive(!information);hand.anchoredPosition=local;
                if(target!=null)
                {
                    var card=(RectTransform)panel.transform;float half=card.rect.height*.5f;
                    var bounds=frame.rect;float y=local.y+(local.y<0?half+100:-half-100);
                    card.anchoredPosition=new Vector2(Mathf.Clamp(local.x,bounds.xMin+card.rect.width*.5f,bounds.xMax-card.rect.width*.5f),Mathf.Clamp(y,bounds.yMin+half,bounds.yMax-half));
                }}
        }
        private void OnDisable(){ReleaseInformation();group.DOKill();hand.DOKill();}
    }
}
