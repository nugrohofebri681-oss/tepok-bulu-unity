using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TepokBulu
{
    /// <summary>Keeps the frame rate up on weaker phones: lowers render scale first, then the crowd.</summary>
    public sealed class QualityTuner : MonoBehaviour
    {
        public int targetFrameRate = 60; public float minRenderScale = .65f; public ArenaLife arena; float sum; int frames; UniversalRenderPipelineAsset urp; float startScale;
        void Start() { Application.targetFrameRate = targetFrameRate; Screen.sleepTimeout = SleepTimeout.NeverSleep; urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (urp) startScale = urp.renderScale; }
        void OnDestroy() { if (urp) urp.renderScale = startScale; } // the asset is shared, so editor play sessions must not change it
        void Update()
        {
            sum += Time.unscaledDeltaTime; if (++frames < 90) return; float avg = sum / frames; sum = 0; frames = 0; if (avg < 1.25f / targetFrameRate) return;
            if (urp && urp.renderScale > minRenderScale) urp.renderScale = Mathf.Max(minRenderScale, urp.renderScale - .1f); else if (arena && arena.visibleCrowdGroups > 3) arena.SetCrowd(arena.visibleCrowdGroups - 2);
        }
    }
}
