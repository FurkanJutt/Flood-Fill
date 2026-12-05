using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;

namespace UPLGamz.SplashScreen
{
    /// <summary>Covers scene activation with an authored black curtain; never controls the video.</summary>
    [DisallowMultipleComponent]
    public sealed class SplashRevealTransition : MonoBehaviour
    {
        [SerializeField] private CanvasGroup overlay;
        [SerializeField, Range(0, 1)] private float fadeOutDuration = .15f;
        [FormerlySerializedAs("duration")]
        [SerializeField, Range(0, 1)] private float fadeInDuration = .25f;
        private bool covering, revealing;
        private Coroutine animation;
        public int CoveredFrame { get; private set; } = -1;
        public bool IsCovered => overlay != null && overlay.alpha >= .999f;

        public void Cover(Action covered, bool animate)
        {
            if (covering) return;
            covering = true;
            if (overlay == null) { covered?.Invoke(); return; }
            overlay.blocksRaycasts = true;
            animation = StartCoroutine(Fade(1, animate ? fadeOutDuration : 0, covered, true));
        }
        public void Reveal(Action completed)
        {
            if (revealing) return;
            revealing = true;
            if (overlay == null) { completed?.Invoke(); return; }
            animation = StartCoroutine(Fade(0, fadeInDuration, completed, false));
        }
        private IEnumerator Fade(float target, float seconds, Action completed, bool presentBlackFrame)
        {
            float from = overlay.alpha;
            double start = Time.realtimeSinceStartupAsDouble;
            while (seconds > 0 && Time.realtimeSinceStartupAsDouble - start < seconds)
            {
                float t = (float)((Time.realtimeSinceStartupAsDouble - start) / seconds);
                overlay.alpha = Mathf.Lerp(from, target, Mathf.SmoothStep(0, 1, t));
                yield return null;
            }
            overlay.alpha = target;
            // Give Unity a rendered opaque frame before allowing expensive Awake/OnEnable work.
            if (presentBlackFrame) { CoveredFrame = Time.frameCount; yield return null; }
            if (target == 0) overlay.blocksRaycasts = false;
            animation = null;
            completed?.Invoke();
        }
        private void OnDisable()
        {
            if (animation != null) { StopCoroutine(animation); animation = null; }
        }
    }
}
