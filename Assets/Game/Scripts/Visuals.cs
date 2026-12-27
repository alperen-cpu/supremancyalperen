using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game
{
    /// <summary>What the player chose about the picture. Kept on the device, not in the save.</summary>
    public static class Visuals
    {
        const string QualityKey = "goruntu", RateKey = "kare", EffectsKey = "efektler", NightKey = "gece", ShakeKey = "titreme";
        static readonly float[] scales = { .65f, .82f, 1 };
        static readonly int[] smoothing = { 1, 2, 4 };

        static int quality = -1, effects, night, shake;
        static RenderPipelineAsset original;
        static UniversalRenderPipelineAsset own;

        /// <summary>0 to 2, the best.</summary>
        public static int Quality { get => quality; set { Keep(QualityKey, quality = value); Apply(); } }
        /// <summary>Pictures a second.</summary>
        public static int Rate { get => PlayerPrefs.GetInt(RateKey, 60); set { Keep(RateKey, value); Apply(); } }
        /// <summary>All of the smoke, earth and sparks, or half.</summary>
        public static bool FullEffects { get => effects == 1; set => Keep(EffectsKey, effects = value ? 1 : 0); }
        public static bool Night { get => night == 1; set => Keep(NightKey, night = value ? 1 : 0); }
        public static bool Shake { get => shake == 1; set => Keep(ShakeKey, shake = value ? 1 : 0); }

        static void Keep(string key, int value) => PlayerPrefs.SetInt(key, value);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Load()
        {
            quality = Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, 2), 0, 2);
            effects = PlayerPrefs.GetInt(EffectsKey, 1);
            night = PlayerPrefs.GetInt(NightKey, 1);
            shake = PlayerPrefs.GetInt(ShakeKey, 1);
            own = null;
            original = QualitySettings.renderPipeline;
            Application.quitting -= Restore;
            Application.quitting += Restore;
            Apply();
        }

        /// <summary>The project's own settings stay as they are; only a copy is changed.</summary>
        static void Apply()
        {
            Application.targetFrameRate = Application.isMobilePlatform || Rate < 60 ? Rate : -1;
            if (!own && quality == 2) return;
            if (!own)
            {
                if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset asset) return;
                own = Object.Instantiate(asset);
                own.hideFlags = HideFlags.HideAndDontSave;
                QualitySettings.renderPipeline = own;
            }
            own.renderScale = scales[quality];
            own.msaaSampleCount = smoothing[quality];
        }

        static void Restore()
        {
            if (own) QualitySettings.renderPipeline = original;
        }
    }
}
