using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace TMUC
{
    /// <summary>
    /// Level 1: the child's lost goggles. Their lenses carry a faint oil-film sheen. Held up to the eyes (VR: within
    /// ~20 cm of the head; desktop: pulled close with the scroll wheel) the world takes on the colour: saturated
    /// magenta grade, a goggle-rim vignette, the pool water turns oily, a low hum, and a glowing after-image of the stone
    /// and roots that will be in the pool in level 2 appears on the pool floor. Lowering them fades it all out.
    /// Placed on Lost_Goggles_Child by TMUC > Colour Out of Space > Build L1 goggles vision.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class GogglesVision : MonoBehaviour
    {
        public Transform ghosts;          // after-image of the L2 stone and roots (TMUC/VisionGhost), hidden until used
        public AudioClip hum;
        [Tooltip("Head distance that counts as 'at the eyes' in a headset (m).")] public float headsetDistance = 0.22f;
        [Tooltip("Same on desktop, where held objects stay at least 0.7 m away.")] public float desktopDistance = 0.95f;

        static readonly int VisionId = Shader.PropertyToID("_TMUC_Vision");
        public static float Amount { get; private set; }
        public static bool Seen { get; private set; }

        Rigidbody body;
        float weight;
        Volume volume;
        VolumeProfile profile;
        AudioSource source;
        Material lens;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Amount = 0; Seen = false; }

        void Start()
        {
            body = GetComponent<Rigidbody>();
            if (ghosts) ghosts.gameObject.SetActive(false);
            Shader.SetGlobalFloat(VisionId, 0);

            // Oil-film lenses, so the goggles invite a closer look.
            var iridescent = Shader.Find("TMUC/Iridescent");
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i] || !mats[i].name.Contains("Lens") || !iridescent) continue;
                    if (!lens)
                    {
                        lens = new Material(iridescent) { name = "Goggles Lens (Colour)" };
                        lens.SetColor("_BaseColor", new Color(0.35f, 0.3f, 0.45f));
                        lens.SetFloat("_UseVertexColor", 0); lens.SetFloat("_Metallic", 1); lens.SetFloat("_Smoothness", 0.95f);
                        lens.SetFloat("_IridStrength", 0.85f); lens.SetFloat("_IridBands", 2f); lens.SetFloat("_HueDrift", 0.06f);
                        lens.SetColor("_EmissionColor", new Color(0.25f, 0.06f, 0.3f));
                    }
                    mats[i] = lens; changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }

            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.HideAndDontSave;
            var grade = profile.Add<ColorAdjustments>(true);
            grade.saturation.Override(45f); grade.contrast.Override(18f); grade.colorFilter.Override(new Color(1f, 0.72f, 1.12f));
            var vig = profile.Add<Vignette>(true);   // the goggle rim: part of the fiction, so also in the headset
            vig.intensity.Override(0.42f); vig.smoothness.Override(0.6f); vig.color.Override(new Color(0.12f, 0f, 0.18f));
            if (Application.platform != RuntimePlatform.Android)
            {
                var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(1.1f); bloom.threshold.Override(0.8f); bloom.tint.Override(new Color(1f, 0.55f, 1f));
                if (!XRSettings.isDeviceActive) profile.Add<ChromaticAberration>(true).intensity.Override(0.45f);
            }
            var vgo = new GameObject("Goggles Vision Volume");
            vgo.transform.SetParent(transform.parent, false);
            volume = vgo.AddComponent<Volume>();
            volume.isGlobal = true; volume.priority = 60; volume.weight = 0; volume.sharedProfile = profile;

            if (hum)
            {
                source = gameObject.AddComponent<AudioSource>();
                source.clip = hum; source.loop = true; source.spatialBlend = 0; source.pitch = 0.55f; source.volume = 0; source.playOnAwake = false;
            }

        }

        void Update()
        {
            var cam = Camera.main;
            if (!cam || !body) return;
            bool xr = XRSettings.isDeviceActive;
            bool held = GameInteractionState.IsHeld(body);
            Vector3 p = body.worldCenterOfMass, eye = cam.transform.position;
            float d = Vector3.Distance(p, eye);
            bool inFront = Vector3.Dot(cam.transform.forward, (p - eye).normalized) > 0.2f;
            bool raised = held && !GameSession.Paused && inFront && d < (xr ? headsetDistance : desktopDistance);

            weight = Mathf.MoveTowards(weight, raised ? 1f : 0f, Time.unscaledDeltaTime / (raised ? 0.9f : 0.5f));
            Amount = weight;
            if (volume) volume.weight = weight;
            Shader.SetGlobalFloat(VisionId, weight);
            if (ghosts) ghosts.gameObject.SetActive(weight > 0.01f);
            if (source)
            {
                source.volume = weight * 0.5f;
                if (weight > 0.01f && !source.isPlaying) source.Play();
                if (weight <= 0.01f && source.isPlaying) source.Stop();
            }
            if (weight > 0.95f && !Seen) { Seen = true; Debug.Log("[TMUC STORY] The goggles showed the colour in the pool."); }

        }

        void OnDestroy()
        {
            Amount = 0;
            Shader.SetGlobalFloat(VisionId, 0);
            if (profile) Destroy(profile);
            if (lens) Destroy(lens);
        }
    }
}
