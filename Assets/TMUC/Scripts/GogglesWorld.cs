using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// The child's goggles as a tool. Received when the first pool is closed; from then on X or A (VR) / F
    /// (desktop) puts them on and takes them off. With them on the player sees the other side of the pool:
    /// water that is remembered disappears, hidden marks appear, the ending shows where you really are.
    /// Owns the shared look: a goggle-rim vignette, a cool grade, the _TMUC_Vision global for shaders and a small
    /// "GOGGLES ON" tag at the bottom of the view.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class GogglesWorld : MonoBehaviour
    {
        public static GogglesWorld Instance { get; private set; }
        public static bool Owned { get; set; }
        public static bool Worn { get; private set; }
        public static float Weight { get; private set; }
        public static int Toggles { get; private set; }
        static readonly int VisionId = Shader.PropertyToID("_TMUC_Vision");
        Volume volume; VolumeProfile profile; AudioSource sfx; AudioClip onClip, offClip; TextMeshPro tag; bool xWas, aWas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Instance = null; Owned = false; Worn = false; Weight = 0; Toggles = 0; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install() { if (!Instance) { var go = new GameObject("TMUC Goggles"); DontDestroyOnLoad(go); go.AddComponent<GogglesWorld>(); } }

        void Awake()
        {
            Instance = this;
            SceneManager.sceneLoaded += Loaded;
            profile = ScriptableObject.CreateInstance<VolumeProfile>(); profile.hideFlags = HideFlags.HideAndDontSave;
            var grade = profile.Add<ColorAdjustments>(true);
            grade.saturation.Override(30f); grade.contrast.Override(14f); grade.colorFilter.Override(new Color(.86f, 1f, 1.12f));
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(.42f); vig.smoothness.Override(.55f); vig.color.Override(new Color(0, .06f, .12f));
            volume = gameObject.AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 65; volume.weight = 0; volume.sharedProfile = profile;
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0; sfx.ignoreListenerPause = true; sfx.volume = .55f;
            onClip = Snap(true); offClip = Snap(false);
        }
        void OnDestroy() { SceneManager.sceneLoaded -= Loaded; if (profile) Destroy(profile); }

        void Loaded(Scene s, LoadSceneMode m)
        {
            // A new shift starts without them; any room after the first pool means they were already received.
            int i = System.Array.IndexOf(GameProgress.Scenes, s.name), first = System.Array.IndexOf(GameProgress.Scenes, "Corridor_01_Clean");
            if (s.name == "Corridor_00_Intro" || s.name == "PoolHall_L1") { Owned = false; SetWorn(false, true); }
            else if (i >= first) Owned = true;
            tag = null;
        }

        public static void SetWorn(bool on, bool silent = false)
        {
            if (Worn == on) return;
            Worn = on; Toggles++;
            if (!silent && Instance && Instance.sfx) Instance.sfx.PlayOneShot(on ? Instance.onClip : Instance.offClip);
        }

        bool Pressed()
        {
            if (TMUCUI.DesktopView) return Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
            bool B(UnityEngine.XR.XRNode n) => UnityEngine.XR.InputDevices.GetDeviceAtXRNode(n).TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool v) && v;
            bool x = B(UnityEngine.XR.XRNode.LeftHand), a = B(UnityEngine.XR.XRNode.RightHand);
            bool p = (x && !xWas) || (a && !aWas); xWas = x; aWas = a; return p;
        }

        void Update()
        {
            string scene = SceneManager.GetActiveScene().name;
            bool ending = scene.StartsWith("Ending_");
            bool allowed = Owned && !TitleScreen.Showing && (!GameSession.Paused || ending);
            if (allowed && Pressed()) SetWorn(!Worn);
            if (!Owned && Worn) SetWorn(false, true);
            Weight = Mathf.MoveTowards(Weight, Worn ? 1 : 0, Time.unscaledDeltaTime / (Worn ? .35f : .25f));
            volume.weight = Weight;
            // level 1 drives _TMUC_Vision itself while the goggles are still a loose object (GogglesVision)
            if (Owned || Weight > 0) Shader.SetGlobalFloat(VisionId, Weight);
            Tag();
        }

        void Tag()
        {
            var cam = Camera.main; if (!cam) return;
            if (!tag)
            {
                tag = TMUCUI.Text("Goggles tag", cam.transform, new Vector3(0, -.36f, 1.2f), .26f, new Vector2(1, .1f));
                TMUCUI.Outline(tag, .3f); TMUCUI.AlwaysOnTop(tag); tag.alpha = 0;
            }
            string key = TMUCUI.DesktopView ? "F" : "X / A";
            tag.text = "GOGGLES ON   <size=80%>(" + key + " to take off)</size>";
            tag.color = new Color(.65f, 1f, .95f, Weight * .85f);
        }

        static AudioClip Snap(bool on)
        {
            const int sr = 24000; var s = new float[sr * 2 / 5]; var r = new System.Random(on ? 1 : 2);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)sr;
                float rubber = Mathf.Sin(2 * Mathf.PI * (on ? 260 : 200) * t) * Mathf.Exp(-t * 35);
                float suction = ((float)r.NextDouble() * 2 - 1) * Mathf.Exp(-t * 18) * .3f;
                float bloop = Mathf.Sin(2 * Mathf.PI * (on ? 500 - 300 * t : 300 + 400 * t) * t) * Mathf.Exp(-t * 9) * .5f;   // going under / coming up
                s[i] = (rubber + suction + bloop) * .7f;
            }
            var c = AudioClip.Create(on ? "Goggles on" : "Goggles off", s.Length, 1, sr, false); c.SetData(s, 0); return c;
        }
    }
}
