using System;
using System.Collections;
using UnityEngine;

namespace UPLGamz.SplashScreen
{
    /// <summary>Only reveals the prepared game. Never controls video playback or scene loading.</summary>
    [DisallowMultipleComponent]
    public sealed class SplashRevealTransition : MonoBehaviour
    {
        [SerializeField] private CanvasGroup overlay;
        [SerializeField, Range(0, 1)] private float duration = .25f;
        private bool started;
        private Coroutine animation;

        public void Reveal(Action completed)
        {
            if (started) return;
            started = true;
            if (overlay == null || duration <= 0) { completed?.Invoke(); return; }
            animation = StartCoroutine(Animate(completed));
        }
        private IEnumerator Animate(Action completed)
        {
            overlay.alpha = 1;
            double start = Time.realtimeSinceStartupAsDouble;
            while (Time.realtimeSinceStartupAsDouble - start < duration)
            {
                float t = (float)((Time.realtimeSinceStartupAsDouble - start) / duration);
                overlay.alpha = 1 - Mathf.SmoothStep(0, 1, t);
                yield return null;
            }
            overlay.alpha = 0;
            overlay.blocksRaycasts = false;
            animation = null;
            completed?.Invoke();
        }
        private void OnDisable()
        {
            if (animation != null) { StopCoroutine(animation); animation = null; }
        }
    }
}
