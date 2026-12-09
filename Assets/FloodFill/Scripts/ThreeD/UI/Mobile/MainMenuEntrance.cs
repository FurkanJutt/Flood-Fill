using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD
{
    public sealed class MainMenuEntrance:MonoBehaviour
    {
        public Transform[] elements;
        [Min(.01f)] public float popDuration=.24f;
        [Min(0)] public float stagger=.065f;
        struct Entry {public Transform target;public Vector3 scale;}
        readonly List<Entry> active=new List<Entry>();
        Sequence animation;
        public bool IsAnimating=>animation!=null&&animation.IsActive();
        public void Play(Transform centerpiece=null)
        {
            Stop();if(!Application.isPlaying)return;
            Canvas.ForceUpdateCanvases();
            var targets=(elements??new Transform[0]).Where(t=>t!=null&&t.gameObject.activeInHierarchy).ToList();
            if(centerpiece!=null&&centerpiece.gameObject.activeInHierarchy)targets.Add(centerpiece);
            targets=targets.Distinct().OrderBy(t=>IsQuit(t)?0:1).ThenBy(ScreenY).ThenBy(ScreenX).ToList();
            animation=DOTween.Sequence().SetUpdate(true).SetLink(gameObject,LinkBehaviour.KillOnDisable);
            int index=0;
            foreach(var target in targets)
            {
                var entry=new Entry{target=target,scale=target.localScale};active.Add(entry);
                target.localScale=Vector3.zero;
                // Button press feedback kills tweens targeting its rectangle. Give the
                // entrance its own owner, so taps never leave a button partly scaled.
                animation.Insert(index++*stagger,target.DOScale(entry.scale,popDuration).SetEase(Ease.OutBack).SetTarget(this));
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
        void OnDisable()=>Stop();
    }
}
