using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// Original layered score that follows the story. Each place has a base loop; the pools add a second layer that
    /// grows with every lamp lit; putting on the goggles muffles the real world and brings in the goggles layer.
    /// Silent on the title screen (it has its own music) and while the training tape plays. Loops live in
    /// Resources/Music.
    /// </summary>
    public class MusicDirector : MonoBehaviour
    {
        static MusicDirector instance;
        class Layer { public AudioSource src; public float target; }
        readonly Dictionary<string, Layer> layers = new Dictionary<string, Layer>();
        readonly List<AudioLowPassFilter> muffles = new List<AudioLowPassFilter>(); string scene; ShiftTasks tasks;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install() { if (!instance) { var go = new GameObject("TMUC Music"); DontDestroyOnLoad(go); instance = go.AddComponent<MusicDirector>(); } }

        void Awake()
        {
            SceneManager.sceneLoaded += (s, m) => { scene = s.name; tasks = null; };
            scene = SceneManager.GetActiveScene().name;
            // the "real world" layers get muffled under the goggles (a filter only affects its own GameObject's source)
            foreach (var n in new[] { "Corridor", "L1_Base", "L1_Progress", "L2_Base", "L2_Progress", "L3_Base", "L3_Progress", "Ending_Closed", "Ending_Bloom" })
                Add(n, true);
            Add("Goggles", false);
        }

        void Add(string name, bool muffled)
        {
            var clip = Resources.Load<AudioClip>("Music/Music_" + name); if (!clip) return;
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>(); src.clip = clip; src.loop = true; src.volume = 0; src.spatialBlend = 0;
            src.playOnAwake = false; src.ignoreListenerPause = true; src.priority = 32;
            layers[name] = new Layer { src = src };
            if (muffled) { var f = go.AddComponent<AudioLowPassFilter>(); f.cutoffFrequency = 22000; muffles.Add(f); }
        }

        void Update()
        {
            foreach (var l in layers.Values) l.target = 0;
            bool title = TitleScreen.Showing;
            bool tape = IntroTape.Current && IntroTape.Current.Playing;
            bool run = GameSession.Instance && GameSession.Instance.InRun;
            float progress = 0;
            if (scene != null && scene.StartsWith("PoolHall_"))
            {
                if (!tasks) tasks = FindAnyObjectByType<ShiftTasks>();
                if (tasks && tasks.RequiredCount > 0) progress = tasks.CompletedCount / (float)tasks.RequiredCount;
            }
            if (!title && !tape && scene != null)
            {
                if (scene.StartsWith("Corridor_") && (run || scene != "Corridor_00_Intro")) Set("Corridor", scene == "Corridor_03_Overgrown" ? .55f : .42f);
                else if (scene == "PoolHall_L1") { Set("L1_Base", .5f); Set("L1_Progress", .15f + .45f * progress); }
                else if (scene == "PoolHall_L2") { Set("L2_Base", .55f); Set("L2_Progress", .1f + .5f * progress); }
                else if (scene == "PoolHall_L3") { Set("L3_Base", .6f); Set("L3_Progress", .1f + .5f * progress); }
                else if (scene == "Ending_Closed") Set("Ending_Closed", .6f);
                else if (scene == "Ending_Bloom") Set("Ending_Bloom", .6f);
            }
            float g = GogglesWorld.Weight;
            if (!title && !tape) Set("Goggles", .45f * g);
            foreach (var f in muffles) f.cutoffFrequency = Mathf.Lerp(22000, 900, g);
            foreach (var l in layers.Values)
            {
                float rate = (l.target > l.src.volume ? .35f : .5f) * Time.unscaledDeltaTime;   // ~3 s crossfades
                l.src.volume = Mathf.MoveTowards(l.src.volume, l.target, rate);
                if (l.src.volume > .001f && !l.src.isPlaying) l.src.Play();
                else if (l.src.volume <= .001f && l.src.isPlaying && l.target <= 0) l.src.Pause();
            }
        }

        void Set(string name, float v) { if (layers.TryGetValue(name, out var l)) l.target = v; }
    }
}
