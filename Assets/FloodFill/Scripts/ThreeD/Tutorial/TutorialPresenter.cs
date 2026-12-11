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
        [Header("HUD Information Highlight")]
        [Tooltip("Padding around the highlighted HUD control, in UI units.")]
        [Min(1)] public float informationHighlightWidth=12f;
        [Range(.5f,1)] public float informationHighlightMinimumAlpha=.85f;
        [Min(.1f)] public float informationHighlightPulseSeconds=.65f;
        private RectTransform target;
        public Image informationHighlight;
        private bool information,placeAboveTarget,placeBelowTarget;
        private Tween highlightTween;
        private readonly Vector3[] targetCorners=new Vector3[4];
        private void ReleaseInformation()
        {
            highlightTween?.Kill();highlightTween=null;
            if(informationHighlight!=null)informationHighlight.gameObject.SetActive(false);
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
        public void Show(string text,bool reading,RectTransform anchor,bool practice,bool informational=false,bool aboveTarget=false,bool belowTarget=false)
        {
            ReleaseInformation();information=informational;placeAboveTarget=aboveTarget;placeBelowTarget=belowTarget;
            if(information&&anchor!=null&&informationHighlight!=null)
            {
                informationHighlight.color=Color.white;informationHighlight.gameObject.SetActive(true);
                highlightTween=informationHighlight.DOFade(informationHighlightMinimumAlpha,informationHighlightPulseSeconds).SetLoops(-1,LoopType.Yoyo).SetUpdate(true);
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
            if(information&&target!=null&&informationHighlight!=null)
            {
                target.GetWorldCorners(targetCorners);
                var parent=(RectTransform)informationHighlight.transform.parent;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,RectTransformUtility.WorldToScreenPoint(uiCamera,targetCorners[0]),uiCamera,out var min);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,RectTransformUtility.WorldToScreenPoint(uiCamera,targetCorners[2]),uiCamera,out var max);
                informationHighlight.rectTransform.anchoredPosition=(min+max)*.5f;
                informationHighlight.rectTransform.sizeDelta=max-min+Vector2.one*informationHighlightWidth;
            }
            Vector2 screen;
            if(target!=null)screen=RectTransformUtility.WorldToScreenPoint(uiCamera,target.TransformPoint(target.rect.center));
            else if(worldTarget!=null&&Camera.main!=null)screen=Camera.main.WorldToScreenPoint(worldTarget.position);
            else return;
            if(RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)hand.parent,screen,uiCamera,out var local))
            {hand.gameObject.SetActive(!information);hand.anchoredPosition=local;
                if(target!=null)
                {
                    var card=(RectTransform)panel.transform;float half=card.rect.height*.5f;
                    var bounds=frame.rect;
                    if(placeBelowTarget&&frame.parent is RectTransform visibleArea)
                    {
                        // The fitted tutorial frame can be shorter than a tall phone's
                        // safe area. Clamp against the visible area, not that letterbox.
                        visibleArea.GetWorldCorners(targetCorners);
                        var min=frame.InverseTransformPoint(targetCorners[0]);
                        var max=frame.InverseTransformPoint(targetCorners[2]);
                        bounds=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
                    }
                    float y=local.y+(local.y<0?half+100:-half-100);
                    if(placeAboveTarget||placeBelowTarget)
                    {
                        target.GetWorldCorners(targetCorners);
                        var edge=placeBelowTarget?(targetCorners[0]+targetCorners[3])*.5f:(targetCorners[1]+targetCorners[2])*.5f;
                        var edgeScreen=RectTransformUtility.WorldToScreenPoint(uiCamera,edge);
                        RectTransformUtility.ScreenPointToLocalPointInRectangle(frame,edgeScreen,uiCamera,out var anchorEdge);
                        y=placeBelowTarget?anchorEdge.y-half-24:anchorEdge.y+half+24;
                    }
                    card.anchoredPosition=new Vector2(Mathf.Clamp(local.x,bounds.xMin+card.rect.width*.5f,bounds.xMax-card.rect.width*.5f),Mathf.Clamp(y,bounds.yMin+half,bounds.yMax-half));
                }}
        }
        private void OnDisable(){ReleaseInformation();group.DOKill();hand.DOKill();}
    }
}
