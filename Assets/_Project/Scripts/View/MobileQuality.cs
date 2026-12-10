using DeadFrequency.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DeadFrequency.View
{
    /// <summary>
    /// Phone performance profile, applied at startup and whenever the graphics settings change:
    /// 60 fps (30 with Battery saver; Android defaults to 30), no screen dimming during play, and two
    /// render tiers. Only touches the render pipeline asset on a real device, never in the editor.
    /// </summary>
    public static class MobileQuality
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => Apply();

        public static void Apply()
        {
            if (!PlatformInfo.IsMobileDevice) return;

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = GameSettings.BatterySaver ? 30 : 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            // Up to ~90 animated zombies: two bone influences per vertex is plenty for these low-poly models.
            QualitySettings.skinWeights = SkinWeights.TwoBones;

            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                bool high = GameSettings.HighGraphics;
                urp.renderScale = high ? 1f : 0.75f;
                urp.msaaSampleCount = 1;
                urp.shadowCascadeCount = 1;
                urp.shadowDistance = high ? 35f : 0f; // 0 turns real-time shadows off
            }
        }
    }
}
