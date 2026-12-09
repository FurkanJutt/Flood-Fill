using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD
{
    public class ScreenEntrance:MonoBehaviour
    {
        public Transform[] elements;
        [Min(.01f)] public float popDuration=.24f;
        [Min(0)] public float stagger=.065f;
        public bool topToBottom,collectOnOpen;
        [Tooltip("Direct children of this grid share an entrance slot for each row.")]
        public RectTransform rowGroup;
        protected virtual bool QuitFirst=>false;
        struct Entry {public Transform target;public Vector3 scale;}
        readonly List<Entry> active=new List<Entry>();
        Sequence animation;
        public bool IsAnimating=>animation!=null&&animation.IsActive();
        public void Play(Transform centerpiece=null)
        {
            Stop();if(!Application.isPlaying)return;
            Canvas.ForceUpdateCanvases();
            if(collectOnOpen){var collected=new List<Transform>();foreach(Transform child in transform)Collect(child,collected);elements=collected.ToArray();}
            var targets=(elements??new Transform[0]).Where(t=>t!=null&&t.gameObject.activeInHierarchy&&Visible(t)).ToList();
            if(centerpiece!=null&&centerpiece.gameObject.activeInHierarchy)targets.Add(centerpiece);
            targets=targets.Distinct().OrderBy(t=>QuitFirst&&IsQuit(t)?0:1).ThenBy(t=>topToBottom?-ScreenY(t):ScreenY(t)).ThenBy(ScreenX).ToList();
            animation=DOTween.Sequence().SetUpdate(true).SetLink(gameObject,LinkBehaviour.KillOnDisable);
            int index=0;
            var rows=new Dictionary<int,int>();
            foreach(var target in targets)
            {
                var entry=new Entry{target=target,scale=target.localScale};active.Add(entry);
                target.localScale=Vector3.zero;
                // Button press feedback kills tweens targeting its rectangle. Give the
                // entrance its own owner, so taps never leave a button partly scaled.
                int slot;
                if(rowGroup!=null&&target.parent==rowGroup&&target is RectTransform tile)
                {
                    int row=Mathf.RoundToInt(tile.anchoredPosition.y*100);
                    if(!rows.TryGetValue(row,out slot)){slot=index++;rows.Add(row,slot);}
                }
                else slot=index++;
                animation.Insert(slot*stagger,target.DOScale(entry.scale,popDuration).SetEase(Ease.OutBack).SetTarget(this));
            }
            animation.OnComplete(()=>{animation=null;Restore();});
        }
        static bool IsQuit(Transform target)=>target.GetComponent<UIActionBinding>()?.action==UIAction.Quit;
        static Vector2 Screen(Transform target)
        {
            if(target is RectTransform rect)
            {
                var canvas=target.GetComponentInParent<Canvas>().rootCanvas;
                return RectTransformUtility.WorldToScreenPoint(canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera,rect.TransformPoint(rect.rect.center));
            }
            return Camera.main!=null?(Vector2)Camera.main.WorldToScreenPoint(target.position):Vector2.zero;
        }
        static float ScreenY(Transform target)=>Screen(target).y;
        static float ScreenX(Transform target)=>Screen(target).x;
        void Restore(){foreach(var entry in active)if(entry.target!=null)entry.target.localScale=entry.scale;active.Clear();}
        public void Stop(){animation?.Kill();animation=null;Restore();}
        protected virtual void OnDisable()=>Stop();
        static void Collect(Transform target,List<Transform> collected)
        {
            if(!target.gameObject.activeInHierarchy)return;
            bool container=target.GetComponent<UIFit>()!=null||target.GetComponent<LayoutGroup>()!=null||
                target.GetComponent<ScrollRect>()!=null||target.GetComponent<RectMask2D>()!=null||target.GetComponent<Mask>()!=null;
            if(!container&&(target.GetComponent<Selectable>()!=null||target.GetComponent<Graphic>()!=null||target.name.EndsWith("Heading")))
            {collected.Add(target);return;}
            foreach(Transform child in target)Collect(child,collected);
        }
        static bool Visible(Transform target)
        {
            var clip=target.GetComponentInParent<RectMask2D>();
            if(clip==null||!(target is RectTransform rect))return true;
            var viewport=(RectTransform)clip.transform;
            var corners=new Vector3[4];rect.GetWorldCorners(corners);
            for(int i=0;i<4;i++)corners[i]=viewport.InverseTransformPoint(corners[i]);
            float minX=corners.Min(c=>c.x),maxX=corners.Max(c=>c.x),minY=corners.Min(c=>c.y),maxY=corners.Max(c=>c.y);
            return viewport.rect.Overlaps(Rect.MinMaxRect(minX,minY,maxX,maxY));
        }
    }
}
