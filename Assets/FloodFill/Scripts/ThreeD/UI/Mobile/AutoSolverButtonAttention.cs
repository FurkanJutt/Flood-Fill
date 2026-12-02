using System.Collections;
using UnityEngine;
using UnityEngine.UI;
namespace FloodFill.ThreeD
{
    /// <summary>Rotation-only attention cue; click feedback remains free to animate scale.</summary>
    [RequireComponent(typeof(Button))]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodAutoSolverButtonAttention3D")]
    public sealed class AutoSolverButtonAttention:MonoBehaviour
    {
        [Min(0)] public float shakeAngle=8f;
        [Min(.05f)] public float shakeDuration=.28f;
        [Min(1)] public int shakesPerBurst=2;
        [Min(0)] public float pauseDuration=1f;
        private Coroutine animationLoop;
        private Button button;
        private Quaternion restingRotation;
        private bool hasRestingRotation;
        private bool owned;
        private void OnEnable()
        {
            if(!Application.isPlaying)return;
            button=GetComponent<Button>();
            restingRotation=transform.localRotation;hasRestingRotation=true;
            AutoSolverInventory.Changed+=OwnershipChanged;OwnershipChanged();
            RefreshAttention();
        }
        private void OwnershipChanged(){owned=AutoSolverInventory.Count>0;RefreshAttention();}
        private void LateUpdate()=>RefreshAttention();
        private void RefreshAttention()
        {
            if(!Application.isPlaying||!hasRestingRotation)return;
            if(button!=null&&button.isActiveAndEnabled&&button.IsInteractable()&&owned)
            {if(animationLoop==null)animationLoop=StartCoroutine(Animate());}
            else StopAnimation();
        }
        private void StopAnimation()
        {
            if(animationLoop==null)return;
            StopCoroutine(animationLoop);animationLoop=null;
            transform.localRotation=restingRotation;
        }
        private IEnumerator Animate()
        {
            while(true)
            {
                for(int shake=0;shake<Mathf.Max(1,shakesPerBurst);shake++)
                {
                    float elapsed=0,duration=Mathf.Max(.05f,shakeDuration);
                    while(elapsed<duration)
                    {
                        float t=elapsed/duration;
                        float angle=Mathf.Sin(t*Mathf.PI*2)*Mathf.Sin(t*Mathf.PI)*shakeAngle;
                        transform.localRotation=restingRotation*Quaternion.Euler(0,0,angle);
                        yield return null;
                        elapsed+=Time.unscaledDeltaTime;
                    }
                    transform.localRotation=restingRotation;
                }
                yield return new WaitForSecondsRealtime(Mathf.Max(0,pauseDuration));
            }
        }
        private void OnDisable()
        {
            AutoSolverInventory.Changed-=OwnershipChanged;
            StopAnimation();
            if(hasRestingRotation)transform.localRotation=restingRotation;
            hasRestingRotation=false;
        }
    }
}
