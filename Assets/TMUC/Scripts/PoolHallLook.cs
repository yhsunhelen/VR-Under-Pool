using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

namespace TMUC
{
    /// <summary>
    /// The pool hall's look: light values, ambient and haze (<see cref="ApplyLighting"/>, also called by
    /// SceneBuilder so the reflection probe is baked with them), plus a global post-processing volume,
    /// camera anti-aliasing and the water's refraction path. Scenes built before this existed get it
    /// added at runtime.
    /// </summary>
    [ExecuteAlways]
    public class PoolHallLook : MonoBehaviour
    {
        [Header("Grading")]
        public float exposure = 0.45f;
        [Range(-100, 100)] public float contrast = 12f;
        [Range(-100, 100)] public float saturation = -8f;
        [Range(-100, 100)] public float temperature = -5f;
        [Header("Desktop / PC only")]
        [Range(0, 2)] public float bloom = 0.35f;
        [Range(0, 1)] public float vignette = 0.2f;

        const string RefractionKeyword = "TMUC_WATER_REFRACTION";
        GameObject _volumeObject;
        VolumeProfile _profile;
        Camera _configured;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (SceneManager.GetActiveScene().name != "PoolHall_L1" || FindFirstObjectByType<PoolHallLook>()) return;
            ApplyLighting();
            new GameObject("PoolHallLook").AddComponent<PoolHallLook>();
        }

        /// <summary>Clean, slightly warm overhead light over a neutral fill; cool window light; light humid haze.</summary>
        public static void ApplyLighting()
        {
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.name.StartsWith("Point_CeilingPanel_"))
                {
                    l.color = new Color(1f, 0.955f, 0.9f);          // ~4500 K fluorescent, not yellow
                    l.intensity = 3.1f;
                    l.range = 12.5f;
                    l.shadowStrength = 0.7f;                        // soft overlapping shadows, no black pockets
                    l.shadowBias = 0.03f;
                    l.shadowNormalBias = 0.3f;
                }
                else if (l.name == "Directional_Dusk")
                {
                    l.color = new Color(0.62f, 0.74f, 1f);
                    l.intensity = 0.45f;
                    l.shadowStrength = 0.55f;
                }
            }

            // Neutral trilight fill instead of the blue dusk panorama: whites stay white, the floor picks up a
            // hint of the pool's teal bounce.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.65f, 0.68f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.60f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.34f, 0.40f, 0.41f);

            // Humid pool air: barely visible up close, softens the far end of the hall.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.012f;
            RenderSettings.fogColor = new Color(0.72f, 0.77f, 0.8f);
        }

        static bool Mobile => Application.platform == RuntimePlatform.Android;

        void OnEnable()
        {
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            bool refraction = urp && urp.supportsCameraDepthTexture && urp.supportsCameraOpaqueTexture;
            if (refraction) Shader.EnableKeyword(RefractionKeyword); else Shader.DisableKeyword(RefractionKeyword);
            BuildVolume();
            _configured = null;
        }

        void OnDisable()
        {
            Shader.DisableKeyword(RefractionKeyword);
            if (_volumeObject) DestroyImmediate(_volumeObject);
            if (_profile) DestroyImmediate(_profile);
        }

        void OnValidate() => ApplyGrading();

        void BuildVolume()
        {
            _profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _profile.hideFlags = HideFlags.HideAndDontSave;
            _profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            _profile.Add<ColorAdjustments>(true);
            _profile.Add<WhiteBalance>(true);
            // Lift the shadows a touch toward teal and keep highlights neutral: reads as clean tiled space.
            _profile.Add<ShadowsMidtonesHighlights>(true).shadows.Override(new Vector4(0.97f, 1.0f, 1.02f, 0.02f));
            if (!Mobile)
            {
                var b = _profile.Add<Bloom>(true);
                b.threshold.Override(1.1f);
                b.scatter.Override(0.6f);
                b.tint.Override(new Color(1f, 0.97f, 0.93f));
                _profile.Add<Vignette>(true).smoothness.Override(0.5f);
            }
            ApplyGrading();

            _volumeObject = new GameObject("PoolHall Post Volume") { hideFlags = HideFlags.HideAndDontSave };
            _volumeObject.transform.SetParent(transform, false);
            var volume = _volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            volume.sharedProfile = _profile;
        }

        void ApplyGrading()
        {
            if (!_profile) return;
            if (_profile.TryGet(out ColorAdjustments grade))
            {
                grade.postExposure.Override(exposure);
                grade.contrast.Override(contrast);
                grade.saturation.Override(saturation);
            }
            if (_profile.TryGet(out WhiteBalance wb)) wb.temperature.Override(temperature);
            if (_profile.TryGet(out Bloom b)) b.intensity.Override(bloom);
            // A vignette in a headset reads as tunnel vision, so desktop only.
            if (_profile.TryGet(out Vignette vig)) vig.intensity.Override(XRSettings.isDeviceActive ? 0f : vignette);
        }

        void LateUpdate()
        {
            if (!Application.isPlaying) return;
            // The desktop fallback swaps cameras at runtime (and XR starts late), so follow whichever is main.
            Camera cam = Camera.main;
            if (!cam || cam == _configured) return;
            _configured = cam;
            ApplyGrading();
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            if (!Mobile)
            {
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = AntialiasingQuality.High;
            }
        }
    }
}
