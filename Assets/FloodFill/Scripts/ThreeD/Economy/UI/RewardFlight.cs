using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD.Economy
{
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodRewardFlight3D")]
    public static class RewardFlight
    {
        public struct Item { public Sprite sprite; public string count; public Vector2 screen; public int kind; public RectTransform target; }
        public static List<Item> Capture(EconomyRewardCard[] cards)
        {
            var items=new List<Item>();
            for(int i=0;i<cards.Length;i++)
            {
                var card=cards[i];if(card==null||!card.gameObject.activeInHierarchy)continue;
                var canvas=card.GetComponentInParent<Canvas>().rootCanvas;
                items.Add(new Item{sprite=card.icon.sprite,count=card.quantity.text,kind=card.Kind>=0?card.Kind:i%7,screen=RectTransformUtility.WorldToScreenPoint(canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera,card.icon.transform.position)});
            }
            return items;
        }
        public static List<Item> Capture(Image icon,int kind,string count,RectTransform target)
        {
            var items=new List<Item>();if(icon==null||icon.sprite==null)return items;
            var canvas=icon.GetComponentInParent<Canvas>().rootCanvas;
            items.Add(new Item{sprite=icon.sprite,count=count,kind=kind,target=target,
                screen=RectTransformUtility.WorldToScreenPoint(canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera,icon.transform.position)});
            return items;
        }
        public static void Play(MobileUI owner,List<Item> items)
        {
            if(items.Count==0)return;
            var root=new GameObject("ClaimedRewardFlight",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32760;
            var scale=root.GetComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scale.referenceResolution=new Vector2(1080,1920);scale.matchWidthOrHeight=.5f;
            var rect=(RectTransform)root.transform;Canvas.ForceUpdateCanvases();
            var sequence=DOTween.Sequence().SetUpdate(true).SetLink(root);
            int index=0;
            foreach(var item in items)
            {
                var go=new GameObject("Reward"+item.kind,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));go.transform.SetParent(root.transform,false);
                var image=go.GetComponent<Image>();image.sprite=item.sprite;image.preserveAspect=true;image.raycastTarget=false;
                var r=(RectTransform)go.transform;r.sizeDelta=new Vector2(100,100);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,item.screen,null,out var start);r.anchoredPosition=start;r.localScale=Vector3.one*.6f;
                var target=item.target!=null?item.target:owner.EconomyCurrencyTarget(item.kind);Vector2 end;
                if(target!=null&&(item.kind<2||item.target!=null))
                {
                    var targetCanvas=target.GetComponentInParent<Canvas>().rootCanvas;
                    var screen=RectTransformUtility.WorldToScreenPoint(targetCanvas.renderMode==RenderMode.ScreenSpaceOverlay?null:targetCanvas.worldCamera,target.position);
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,screen,null,out end);
                }
                else end=new Vector2((item.kind-4)*85,-rect.rect.height*.5f-80);
                var label=new GameObject("Count",typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));label.transform.SetParent(r,false);
                var text=label.GetComponent<TextMeshProUGUI>();text.font=owner.GetComponentInChildren<EconomyUI>(true).visuals.font;text.text=item.count;text.fontSize=30;text.alignment=TextAlignmentOptions.Center;text.raycastTarget=false;
                var lr=(RectTransform)label.transform;lr.sizeDelta=new Vector2(180,45);lr.anchoredPosition=new Vector2(0,-65);
                float delay=index++*.08f;
                sequence.Insert(delay,r.DOScale(1.25f,.22f).SetEase(Ease.OutBack));
                sequence.Insert(delay,r.DOAnchorPos(start+Vector2.up*70,.22f).SetEase(Ease.OutQuad));
                sequence.Insert(delay+.25f,r.DOAnchorPos(end,.8f).SetEase(Ease.InOutCubic));
                sequence.Insert(delay+.75f,r.DOScale(.3f,.3f).SetEase(Ease.InQuad));
                sequence.Insert(delay+.9f,image.DOFade(0,.15f));sequence.Insert(delay+.9f,text.DOFade(0,.15f));
            }
            sequence.OnComplete(()=>Object.Destroy(root));
        }
    }
}
