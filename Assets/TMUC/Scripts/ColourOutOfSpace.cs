using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// "The colour out of space": an oil-film colour that starts in the pool water and spreads through the
    /// building over the night. It drives two shaders through globals:
    ///   TMUC_Water      _TMUC_WaterColour   sheen on the water surface
    ///   TMUC/ColourFilm _TMUC_ColourSource / _TMUC_ColourAmount   film creeping over walls and floors
    ///                   (overlay children named "ColourFilm", baked by TMUC > Colour Out of Space)
    ///
    /// Progression: a barely-there shimmer in L1's water that grows during the shift; L2's remaining water
    /// is clearly tainted and the film leaks out of the basin; L3 is almost fully covered; in the corridors it
    /// seeps toward you from the next door; the Bloom ending keeps a trace in the ruined pool; Closed is clean.
    /// Every scene runs this (scenes without a preset reset the globals to 0, so nothing carries over).
    /// </summary>
    public class ColourOutOfSpace : MonoBehaviour
    {
        public const string FilmName = "ColourFilm";
        public const string MeteorName = "Colour_Meteorite";
        public const string MeteorLightName = "Colour_MeteorLight";

        public class Preset
        {
            public float water, waterEnd = -1f;        // water sheen at load, and after growSeconds (-1 = same)
            public float film;                         // film strength on surfaces (0 = none, nothing baked)
            public float radiusStart, radiusEnd;       // metres from the source
            public float growSeconds = 240f;
            public bool fromExit;                      // seep from the exit door instead of the pool water
            public Vector3 fallbackSource = new Vector3(0, 0, -12);
            // Look: glowing seam at the front, glitter, how ragged the front is (m), 0 = blotches .. 1 = one slick.
            public float seam = 1f, glitter = 1f, edgeNoise = 3f, sheet = 0f;
            public float maxHeight = 100f;             // film only up to this far above the source
        }

        public static readonly Dictionary<string, Preset> Presets = new Dictionary<string, Preset>
        {
            ["PoolHall_L1"] = new Preset { water = 0.12f, waterEnd = 0.3f, growSeconds = 480f },
            // Story: in L2 something has fallen into the drained pool (Colour_Meteorite, built by ColourInfestationBuilder).
            // The film spreads from it over the basin and in patches up the walls; growth surrounds it. Its pull is
            // what turns the pool upside down in L3 (inverted pool, items falling upward).
            ["PoolHall_L2"] = new Preset { water = 0.55f, film = 0.7f, radiusStart = 2f, radiusEnd = 6.5f, growSeconds = 300f,
                seam = 0.25f, glitter = 0.5f, edgeNoise = 1.5f, sheet = 0f, maxHeight = 2.2f, fallbackSource = new Vector3(0, -1.3f, -12) },
            ["Corridor_02_Damp"] = new Preset { film = 0.6f, radiusStart = 2f, radiusEnd = 6f, growSeconds = 120f, fromExit = true },
            ["PoolHall_L3"] = new Preset { water = 1f, film = 0.9f, radiusStart = 7f, radiusEnd = 20f, growSeconds = 240f },
            ["Corridor_03_Overgrown"] = new Preset { film = 1f, radiusStart = 6f, radiusEnd = 14f, growSeconds = 90f, fromExit = true },
            ["Ending_Bloom"] = new Preset { water = 0.7f, film = 0.7f, radiusStart = 4f, radiusEnd = 9f, growSeconds = 300f, fallbackSource = new Vector3(0, 0, -10) },
        };

        static readonly int SourceId = Shader.PropertyToID("_TMUC_ColourSource");
        static readonly int AmountId = Shader.PropertyToID("_TMUC_ColourAmount");
        static readonly int WaterId = Shader.PropertyToID("_TMUC_WaterColour");
        static readonly int StyleId = Shader.PropertyToID("_TMUC_ColourStyle");
        static readonly int HeightId = Shader.PropertyToID("_TMUC_ColourMaxHeight");

        public Preset preset;
        static ColourOutOfSpace current;
        Vector3 source;
        Light meteorLight;
        float meteorBase;
        float started;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single || !scene.IsValid()) Clear();
            if (!DreamAtmosphere.Enabled || !scene.IsValid() || !Presets.TryGetValue(scene.name, out var p)) return;
            if (scene.GetRootGameObjects().Any(g => g.GetComponentInChildren<ColourOutOfSpace>(true))) return;
            var go = new GameObject("Colour Out Of Space");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<ColourOutOfSpace>().preset = p;
        }

        public static void Clear()
        {
            Shader.SetGlobalVector(SourceId, Vector4.zero);
            Shader.SetGlobalFloat(AmountId, 0f);
            Shader.SetGlobalFloat(WaterId, 0f);
        }

        /// <summary>Where the colour seeps from: the pool water, or the exit door for corridors. Shared with the baker.</summary>
        public static Vector3 FindSource(Scene scene, Preset p)
        {
            var roots = scene.GetRootGameObjects();
            // L2: the stone that fell into the pool is the source.
            var meteor = roots.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == MeteorName);
            if (meteor) return meteor.position;
            if (p.fromExit)
            {
                var flow = roots.SelectMany(g => g.GetComponentsInChildren<AdditionalLevelRuntime>(true)).FirstOrDefault();
                if (flow && flow.threshold != Vector3.zero) return flow.threshold;
            }
            var water = roots.SelectMany(g => g.GetComponentsInChildren<TMUCRole>(true))
                .Where(r => r.role == "water" || r.role == "water_inverted")
                .Select(r => r.GetComponent<Renderer>()).FirstOrDefault(r => r);
            return water ? water.bounds.center : p.fallbackSource;
        }

        void Start()
        {
            if (preset == null) { enabled = false; return; }
            current = this;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var l in root.GetComponentsInChildren<Light>(true))
                if (l.name == MeteorLightName) { meteorLight = l; meteorBase = l.intensity; }
            source = FindSource(gameObject.scene, preset);
            started = Time.timeSinceLevelLoad;
            bool film = preset.film > 0;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.name == FilmName) r.enabled = film;
            Apply();
        }

        void Update()
        {
            // Presets are not serialized: after a script reload in Play mode, look ours up again.
            if (preset == null && !Presets.TryGetValue(gameObject.scene.name, out preset)) { enabled = false; return; }
            Apply();
            // The stone's light breathes with its veins.
            if (meteorLight) meteorLight.intensity = meteorBase * (0.7f + 0.3f * Mathf.Sin(Time.time * 0.9f));
        }

        void Apply()
        {
            // Grows over the time spent in the room (pauses with the menus), eased so it starts quickly.
            float k = Mathf.Clamp01((Time.timeSinceLevelLoad - started) / Mathf.Max(preset.growSeconds, 1f));
            k = 1f - (1f - k) * (1f - k);
            float radius = Mathf.Lerp(preset.radiusStart, preset.radiusEnd, k);
            float water = Mathf.Lerp(preset.water, preset.waterEnd >= 0 ? preset.waterEnd : preset.water, k);
            Shader.SetGlobalVector(SourceId, new Vector4(source.x, source.y, source.z, radius));
            Shader.SetGlobalFloat(AmountId, preset.film);
            Shader.SetGlobalFloat(WaterId, Mathf.Max(water, GogglesVision.Amount));   // the goggles show the colour in the water
            Shader.SetGlobalVector(StyleId, new Vector4(preset.seam, preset.glitter, preset.edgeNoise, preset.sheet));
            Shader.SetGlobalFloat(HeightId, preset.maxHeight);
        }

        void OnDestroy() { if (current == this) { current = null; Clear(); } }
    }
}
