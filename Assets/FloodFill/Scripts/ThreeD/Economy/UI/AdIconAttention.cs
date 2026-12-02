using System.Collections;
using UnityEngine;
namespace FloodFill.ThreeD.Economy
{
    /// <summary>Attention cue for the visible ad icon, independent of ad-button availability.</summary>
    [DisallowMultipleComponent]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FloodFill.ThreeD.Economy", sourceAssembly: "Assembly-CSharp", sourceClassName: "FloodAdIconAttention3D")]
    public sealed class AdIconAttention:MonoBehaviour
    {
        [Min(0)] public float shakeAngle=8f;
        [Min(.05f)] public float shakeDuration=.28f;
        [Min(1)] public int shakesPerBurst=2;
        [Min(0)] public float pauseDuration=1f;
        [Range(0,.5f)] public float pulseAmount=.12f;
        private Coroutine loop;
        private Quaternion restingRotation;
        private Vector3 restingScale;
        private bool captured;
        private void OnEnable()
        {
            if(!Application.isPlaying)return;
            restingRotation=transform.localRotation;restingScale=transform.localScale;captured=true;
            loop=StartCoroutine(Animate());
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
                        float t=elapsed/duration,envelope=Mathf.Sin(t*Mathf.PI);
                        transform.localRotation=restingRotation*Quaternion.Euler(0,0,Mathf.Sin(t*Mathf.PI*2)*envelope*shakeAngle);
                        transform.localScale=restingScale*(1+envelope*pulseAmount);
                        yield return null;elapsed+=Time.unscaledDeltaTime;
                    }
                    Restore();
                }
                yield return new WaitForSecondsRealtime(Mathf.Max(0,pauseDuration));
            }
        }
        private void Restore()
        {if(!captured)return;transform.localRotation=restingRotation;transform.localScale=restingScale;}
        private void OnDisable()
        {
            if(loop!=null)StopCoroutine(loop);loop=null;Restore();captured=false;
        }
    }
}
