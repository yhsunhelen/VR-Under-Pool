using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

namespace TMUC
{
    /// <summary>
    /// The "dream" layer that grows as the pool decays: violet breathing fog, darker ambient, drifting iridescent
    /// haze, glowing spores, bioluminescent moss and lichen, purple accent lights and a colour grade.
    ///
    /// Strength follows the story: nothing in the intro, L1 and the clean corridor (so the change is felt),
    /// a faint hint in L2 and the damp corridor, full strength in the inverted pool and the overgrown corridor,
    /// and a soft pollen-and-lilac dawn in the Bloom ending. Ending_Closed stays grey on purpose.
    ///
    /// Installed automatically on scene load (no scene edits needed, so rebuilding scenes keeps it).
    /// Motion is slow (8–20 s cycles) with no flashing, and haze fades out within 2 m of the head for VR comfort.
    /// </summary>
    public class DreamAtmosphere : MonoBehaviour
    {
        /// <summary>Set false (e.g. from a check) to keep scenes as they were.</summary>
        public static bool Enabled = true;

        public class Preset
        {
            // Fog breathes between two colours.
            public Color fogA, fogB;
            public float fogDensity, fogBreath = 0.1f;
            // Ambient (null = keep the scene's).
            public Color? ambientSky, ambientEquator, ambientGround;
            public float ambientScale = 1f;   // darken whatever ambient the room has (also SkyTimeLapse's)
            // Existing room lights.
            public float lightScale = 1f, lightTint;
            public Color tint = new Color(0.6f, 0.55f, 1f);
            // Particles (counts are for PC; Quest uses about half).
            public int mist, veils, spores;
            public float radius = 10f, veilHeight = 3f;
            public Color mistColor = new Color(0.55f, 0.3f, 1f, 0.2f), veilColor = new Color(0.6f, 0.35f, 1f, 0.15f);
            public float iridescence = 0.7f, veins = 1f;
            public Color[] sporeColors = { new Color(0.75f, 0.45f, 1f), new Color(0.4f, 0.95f, 1f), new Color(1f, 0.85f, 0.45f) };
            // Moss and lichen glow (emission from their own albedo) and accent lights placed among them.
            public float mossGlow, iridBoost;
            public int accents;
            public float accentIntensity = 1.5f;
            // Grade.
            public Color colorFilter = Color.white;
            public float saturation;
            public Color? splitShadows, splitHighlights;
            public float splitBalance;
            public float bloom = -1f, chromatic;   // bloom < 0 keeps PoolHallLook's
            public Color bloomTint = new Color(0.85f, 0.65f, 1f);
        }

        static readonly Color Violet = new Color(0.62f, 0.32f, 1f), Magenta = new Color(1f, 0.38f, 0.85f), Cyan = new Color(0.35f, 0.9f, 1f);

        public static readonly Dictionary<string, Preset> Presets = new Dictionary<string, Preset>
        {
            // Hint: the pool is drying, something lilac lingers at floor level.
            // L2: the room dims; the light now comes from the stone in the pool and the roots it sends out.
            ["PoolHall_L2"] = new Preset
            {
                fogA = new Color(0.56f, 0.56f, 0.68f), fogB = new Color(0.62f, 0.54f, 0.72f), fogDensity = 0.02f,
                ambientScale = 0.72f, lightScale = 0.7f, lightTint = 0.3f, tint = new Color(0.72f, 0.8f, 1f),
                mist = 0, spores = 90, radius = 11f,   // no floor mist: it pooled in the drained basin
                mistColor = new Color(0.75f, 0.62f, 1f, 0.12f), iridescence = 0.5f, veins = 0.4f,
                sporeColors = new[] { new Color(0.85f, 0.5f, 1f), new Color(0.45f, 0.9f, 1f), new Color(1f, 0.55f, 0.85f) },
                mossGlow = 0.22f, iridBoost = 0.5f,
                colorFilter = new Color(0.98f, 0.97f, 1.03f), saturation = 6f,
                splitShadows = new Color(0.48f, 0.4f, 0.64f), splitHighlights = new Color(0.55f, 0.6f, 0.62f), splitBalance = -10f,
                bloom = 0.6f, bloomTint = new Color(0.9f, 0.6f, 1f),
            },
            ["Corridor_02_Damp"] = new Preset
            {
                fogA = new Color(0.55f, 0.58f, 0.66f), fogB = new Color(0.6f, 0.54f, 0.7f), fogDensity = 0.03f,
                lightTint = 0.2f, mist = 7, spores = 40, radius = 6f,
                mistColor = new Color(0.7f, 0.62f, 0.95f, 0.14f), iridescence = 0.5f, veins = 0.5f,
                mossGlow = 0.18f, iridBoost = 0.45f,
                colorFilter = new Color(0.99f, 0.98f, 1.03f), saturation = 2f,
            },
            // Full dream: the inverted pool.
            ["PoolHall_L3"] = new Preset
            {
                fogA = new Color(0.26f, 0.13f, 0.42f), fogB = new Color(0.12f, 0.2f, 0.38f), fogDensity = 0.036f, fogBreath = 0.15f,
                ambientSky = new Color(0.32f, 0.24f, 0.48f), ambientEquator = new Color(0.2f, 0.16f, 0.31f), ambientGround = new Color(0.1f, 0.12f, 0.13f),
                lightScale = 0.7f, lightTint = 0.5f, tint = new Color(0.55f, 0.6f, 1f),
                mist = 18, veils = 14, spores = 240, radius = 11f, veilHeight = 3.6f,
                mistColor = new Color(0.55f, 0.3f, 1f, 0.24f), veilColor = new Color(0.6f, 0.35f, 1f, 0.17f), iridescence = 0.8f, veins = 1.3f,
                mossGlow = 0.45f, iridBoost = 0.75f, accents = 4, accentIntensity = 1.6f,
                colorFilter = new Color(0.96f, 0.92f, 1.04f), saturation = 12f,
                splitShadows = new Color(0.45f, 0.28f, 0.75f), splitHighlights = new Color(0.45f, 0.82f, 0.8f), splitBalance = -15f,
                bloom = 0.9f, chromatic = 0.12f,
            },
            ["Corridor_03_Overgrown"] = new Preset
            {
                fogA = new Color(0.27f, 0.14f, 0.42f), fogB = new Color(0.14f, 0.2f, 0.36f), fogDensity = 0.055f, fogBreath = 0.15f,
                ambientSky = new Color(0.3f, 0.23f, 0.45f), ambientEquator = new Color(0.19f, 0.15f, 0.29f), ambientGround = new Color(0.1f, 0.11f, 0.12f),
                lightScale = 0.75f, lightTint = 0.5f, tint = new Color(0.6f, 0.55f, 1f),
                mist = 10, veils = 8, spores = 150, radius = 6f, veilHeight = 2.6f,
                mistColor = new Color(0.55f, 0.3f, 1f, 0.24f), veilColor = new Color(0.6f, 0.35f, 1f, 0.16f), iridescence = 0.8f, veins = 1.3f,
                mossGlow = 0.5f, iridBoost = 0.75f, accents = 3, accentIntensity = 1.3f,
                colorFilter = new Color(0.96f, 0.92f, 1.04f), saturation = 12f,
                splitShadows = new Color(0.45f, 0.28f, 0.75f), splitHighlights = new Color(0.45f, 0.82f, 0.8f), splitBalance = -15f,
                bloom = 0.9f, chromatic = 0.12f,
            },
            // Dawn after: lilac haze over the meadow, pollen in the air.
            ["Ending_Bloom"] = new Preset
            {
                fogA = new Color(0.64f, 0.52f, 0.72f), fogB = new Color(0.55f, 0.57f, 0.76f), fogDensity = 0.016f,
                mist = 22, veils = 10, spores = 280, radius = 16f, veilHeight = 4f,
                mistColor = new Color(0.8f, 0.62f, 1f, 0.15f), veilColor = new Color(0.78f, 0.58f, 1f, 0.11f), iridescence = 0.65f, veins = 0.7f,
                sporeColors = new[] { new Color(1f, 0.88f, 0.55f), new Color(0.8f, 0.6f, 1f), new Color(1f, 0.7f, 0.85f) },
                mossGlow = 0.2f, iridBoost = 0.6f,
                colorFilter = new Color(1f, 0.96f, 1.03f), saturation = 10f,
                splitShadows = new Color(0.5f, 0.35f, 0.72f), splitHighlights = new Color(1f, 0.8f, 0.68f),
                bloom = 0.7f, bloomTint = new Color(1f, 0.75f, 0.9f),
            },
        };

        static readonly string[] GlowTokens = { "Moss", "Lichen", "GrowthCrust" };

        public Preset preset;

        readonly List<Material> owned = new List<Material>();
        readonly List<Texture> ownedTextures = new List<Texture>();
        readonly List<(Material mat, Color baseColor)> glowing = new List<(Material, Color)>();
        readonly List<(Light light, float baseIntensity, float phase)> accentLights = new List<(Light, float, float)>();
        Transform follow;
        float floorY = float.NaN;
        VolumeProfile profile;
        float baseDensity;

        static bool Mobile => Application.platform == RuntimePlatform.Android;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!Enabled || !scene.IsValid() || !Presets.TryGetValue(scene.name, out var p)) return;
            if (scene.GetRootGameObjects().Any(g => g.GetComponentInChildren<DreamAtmosphere>(true))) return;
            var go = new GameObject("Dream Atmosphere");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<DreamAtmosphere>().preset = p;
        }

        void Start()
        {
            if (preset == null) { enabled = false; return; }
            ApplyFogAndAmbient();
            RetuneLights();
            var mossy = GlowMoss();
            PlaceAccentLights(mossy);
            BuildParticles();
            BuildVolume();
        }

        // ---------- Fog, ambient, existing lights ----------

        bool timeLapse;

        void ApplyFogAndAmbient()
        {
            timeLapse = gameObject.scene.GetRootGameObjects().Any(g => g.GetComponentInChildren<SkyTimeLapse>(true));
            if (!Mathf.Approximately(preset.ambientScale, 1f))
            {
                RenderSettings.ambientEquatorColor *= preset.ambientScale;
                RenderSettings.ambientGroundColor *= preset.ambientScale;
                if (!timeLapse) RenderSettings.ambientSkyColor *= preset.ambientScale;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = preset.fogA;
            RenderSettings.fogDensity = baseDensity = preset.fogDensity;
            if (preset.ambientSky.HasValue)
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = preset.ambientSky.Value;
                RenderSettings.ambientEquatorColor = preset.ambientEquator ?? preset.ambientSky.Value * 0.6f;
                RenderSettings.ambientGroundColor = preset.ambientGround ?? preset.ambientSky.Value * 0.3f;
            }
        }

        void RetuneLights()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var l in root.GetComponentsInChildren<Light>(true))
            {
                // Only the room lighting; task indicator lights keep their meaning.
                bool roomPoint = l.type == LightType.Point && (l.name == "Level Point Light" || l.name.StartsWith("Point_CeilingPanel_"));
                bool sun = l.type == LightType.Directional;
                if (!roomPoint && !sun) continue;
                l.intensity *= preset.lightScale;
                l.color = Color.Lerp(l.color, preset.tint, preset.lightTint);
            }
        }

        // ---------- Moss / lichen glow ----------

        List<Bounds> GlowMoss()
        {
            var clones = new Dictionary<Material, Material>();
            var spots = new List<Bounds>();
            foreach (var root in gameObject.scene.GetRootGameObjects())
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                bool changed = false, mossy = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (!m || !m.shader) continue;
                    if (!clones.TryGetValue(m, out var clone))
                    {
                        clone = MakeVariant(m);
                        clones[m] = clone;
                    }
                    if (!clone) continue;
                    mats[i] = clone;
                    changed = true;
                    if (IsGlowCandidate(m)) mossy = true;
                }
                if (changed) r.sharedMaterials = mats;
                if (mossy && r.enabled && r.gameObject.activeInHierarchy) spots.Add(r.bounds);
            }
            return spots;
        }

        static bool IsLit(Material m) => m.shader.name == "Universal Render Pipeline/Lit" || m.shader.name == "Universal Render Pipeline/Simple Lit";
        static bool IsGlowCandidate(Material m) => IsLit(m) && GlowTokens.Any(t => m.name.Contains(t)) && m.HasProperty("_EmissionColor");

        Material MakeVariant(Material m)
        {
            if (preset.mossGlow > 0 && IsGlowCandidate(m))
            {
                var g = new Material(m) { name = m.name + " (Dream Glow)" };
                var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                if (tex && g.HasProperty("_EmissionMap")) g.SetTexture("_EmissionMap", tex);
                // Glow in the moss's own colour, nudged toward violet so it reads as part of the dream.
                var c = Color.Lerp(Color.white, Violet, 0.25f) * preset.mossGlow;
                if (!tex && m.HasProperty("_BaseColor")) c *= m.GetColor("_BaseColor");
                g.EnableKeyword("_EMISSION");
                g.SetColor("_EmissionColor", c);
                owned.Add(g);
                glowing.Add((g, c));
                return g;
            }
            if (preset.iridBoost > 0 && m.shader.name == "TMUC/Iridescent")
            {
                var g = new Material(m) { name = m.name + " (Dream)" };
                g.SetFloat("_IridStrength", Mathf.Max(m.GetFloat("_IridStrength"), preset.iridBoost));
                g.SetFloat("_HueDrift", Mathf.Max(m.GetFloat("_HueDrift"), 0.04f));
                owned.Add(g);
                return g;
            }
            return null;
        }

        void PlaceAccentLights(List<Bounds> spots)
        {
            int count = Mobile ? Mathf.Min(preset.accents, 2) : preset.accents;
            var candidates = spots.Where(b => b.size.magnitude > 0.3f && b.size.magnitude < 6f).Select(b => b.center).ToList();
            if (count <= 0 || candidates.Count == 0) return;
            // Spread them out: farthest-point sampling over the moss clusters.
            var chosen = new List<Vector3> { candidates[0] };
            while (chosen.Count < count && chosen.Count < candidates.Count)
                chosen.Add(candidates.OrderByDescending(c => chosen.Min(x => (x - c).sqrMagnitude)).First());
            Color[] palette = { Violet, Magenta, Cyan };
            for (int i = 0; i < chosen.Count; i++)
            {
                var l = new GameObject("Dream Accent Light").AddComponent<Light>();
                l.transform.SetParent(transform, false);
                l.transform.position = chosen[i];
                l.type = LightType.Point;
                l.color = palette[i % palette.Length];
                l.range = 4.5f;
                l.intensity = preset.accentIntensity;
                l.shadows = LightShadows.None;
                accentLights.Add((l, preset.accentIntensity, i * 1.7f));
            }
        }

        // ---------- Particles ----------

        void BuildParticles()
        {
            float scale = Mobile ? 0.5f : 1f;
            var shader = Resources.Load<Shader>("TMUC_DreamHaze");
            if (!shader) shader = Shader.Find("TMUC/DreamHaze");
            if (!shader) { Debug.LogWarning("[TMUC] DreamHaze shader missing; atmosphere particles skipped."); return; }
            var haze = MakeHazeTexture(128);
            var dot = MakeDotTexture(32);

            if (preset.mist > 0)
            {
                var m = HazeMaterial(shader, haze, preset.mistColor, preset.iridescence * 0.8f, preset.veins, 0f);
                var ps = Emitter("Dream Ground Mist", m, Mathf.CeilToInt(preset.mist * scale), new Vector2(14, 22), new Vector2(3f, 6f),
                    new Vector3(preset.radius * 2, 0.5f, preset.radius * 2), 0.3f, 0.06f, 0.02f);
                var r = ps.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            }
            if (preset.veils > 0)
            {
                var m = HazeMaterial(shader, haze, preset.veilColor, preset.iridescence, preset.veins, 0f);
                var ps = Emitter("Dream Veils", m, Mathf.CeilToInt(preset.veils * scale), new Vector2(16, 26), new Vector2(2.5f, 5f),
                    new Vector3(preset.radius * 2, preset.veilHeight, preset.radius * 2), 0.4f + preset.veilHeight * 0.5f, 0.08f, 0.03f);
                var r = ps.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.alignment = ParticleSystemRenderSpace.Facing;   // faces the head, not the view plane: steadier in VR
            }
            if (preset.spores > 0)
            {
                var m = HazeMaterial(shader, dot, Color.white * 2.2f, 0.35f, 0f, 1f);
                m.SetFloat("_NoiseAmount", 0f);
                m.SetVector("_NearFade", new Vector4(0.15f, 0.6f, 0, 0));
                var ps = Emitter("Dream Spores", m, Mathf.CeilToInt(preset.spores * scale), new Vector2(8, 14), new Vector2(0.015f, 0.045f),
                    new Vector3(preset.radius * 1.6f, 3f, preset.radius * 1.6f), 1.6f, 0.05f, 0.06f);
                var main = ps.main;
                main.startColor = new ParticleSystem.MinMaxGradient(Palette(preset.sporeColors)) { mode = ParticleSystemGradientMode.RandomColor };
                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = 0.12f;
                noise.frequency = 0.35f;
                noise.scrollSpeed = 0.1f;
                noise.quality = ParticleSystemNoiseQuality.Low;
                var rot = ps.rotationOverLifetime;
                rot.enabled = false;
                // Gentle twinkle.
                var col = ps.colorOverLifetime;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0.4f, 0.45f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
                col.color = g;
            }
        }

        static Gradient Palette(Color[] colors)
        {
            var g = new Gradient { mode = GradientMode.Fixed };
            var keys = new GradientColorKey[colors.Length];
            for (int i = 0; i < colors.Length; i++) keys[i] = new GradientColorKey(colors[i], (i + 1f) / colors.Length);
            g.SetKeys(keys, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            return g;
        }

        Material HazeMaterial(Shader shader, Texture tex, Color color, float irid, float veins, float additive)
        {
            var m = new Material(shader) { name = "Dream Haze" };
            m.SetTexture("_MainTex", tex);
            m.SetColor("_Color", color);
            m.SetFloat("_IridStrength", irid);
            m.SetFloat("_VeinStrength", veins);
            m.SetColor("_VeinColor", new Color(0.7f, 0.5f, 1.4f) * 0.6f);
            m.SetFloat("_Additive", additive);
            m.SetVector("_NearFade", new Vector4(0.6f, 2.2f, 0, 0));
            owned.Add(m);
            return m;
        }

        ParticleSystem Emitter(string name, Material material, int count, Vector2 life, Vector2 size, Vector3 box, float centreY, float drift, float rise)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = life.y;   // prewarm then fills a whole lifetime
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.useUnscaledTime = true;   // keeps drifting behind the pause/ending menus
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = count;

            var emission = ps.emission;
            emission.rateOverTime = count / ((life.x + life.y) * 0.5f);

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            shape.position = new Vector3(0, centreY, 0);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-drift, drift);
            vel.y = new ParticleSystem.MinMaxCurve(-rise * 0.3f, rise);
            vel.z = new ParticleSystem.MinMaxCurve(-drift, drift);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
            col.color = fade;

            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.8f, 1, 1.25f));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.minParticleSize = 0f;
            r.maxParticleSize = 4f;   // large sheets must not shrink when the player walks into them

            go.transform.position = AnchorPosition();
            ps.Play();
            return ps;
        }

        // ---------- Grade ----------

        void BuildVolume()
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.HideAndDontSave;
            var grade = profile.Add<ColorAdjustments>(true);
            grade.colorFilter.Override(preset.colorFilter);
            grade.saturation.Override(preset.saturation);
            if (preset.splitShadows.HasValue || preset.splitHighlights.HasValue)
            {
                var split = profile.Add<SplitToning>(true);
                split.shadows.Override(preset.splitShadows ?? Color.grey);
                split.highlights.Override(preset.splitHighlights ?? Color.grey);
                split.balance.Override(preset.splitBalance);
            }
            if (!Mobile)
            {
                if (preset.bloom >= 0)
                {
                    var b = profile.Add<Bloom>(true);
                    b.intensity.Override(preset.bloom);
                    b.threshold.Override(0.85f);
                    b.scatter.Override(0.7f);
                    b.tint.Override(preset.bloomTint);
                }
                // Colour fringing reads as "dreamy" on a monitor but as blur in a headset.
                if (preset.chromatic > 0 && !XRSettings.isDeviceActive)
                    profile.Add<ChromaticAberration>(true).intensity.Override(preset.chromatic);
            }
            var go = new GameObject("Dream Grade Volume");
            go.transform.SetParent(transform, false);
            var v = go.AddComponent<Volume>();
            v.isGlobal = true;
            v.priority = 20;   // above PoolHallLook (10); only the settings above are overridden
            v.sharedProfile = profile;
        }

        // ---------- Per frame ----------

        Vector3 AnchorPosition()
        {
            var cam = Camera.main;
            if (cam) follow = cam.transform;
            if (!follow) return transform.position;
            var p = follow.position;
            float floor = p.y - 1.6f;
            if (Physics.Raycast(p, Vector3.down, out var hit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) floor = hit.point.y;
            floorY = float.IsNaN(floorY) ? floor : Mathf.Lerp(floorY, floor, 0.1f);
            return new Vector3(p.x, floorY, p.z);
        }

        void Update()
        {
            // Presets are not serialized: after a script reload in Play mode, look ours up again.
            if (preset == null && !Presets.TryGetValue(gameObject.scene.name, out preset)) { enabled = false; return; }
            float t = Time.unscaledTime;

            // Slow breathing fog (about 13 s), colour and density drift together.
            float breath = 0.5f + 0.5f * Mathf.Sin(t * 0.48f);
            RenderSettings.fogColor = Color.Lerp(preset.fogA, preset.fogB, breath);
            RenderSettings.fogDensity = baseDensity * (1f + preset.fogBreath * (breath - 0.5f));

            // Moss pulses very gently, like it is breathing too (about 9 s, offset from the fog).
            float pulse = 0.78f + 0.22f * Mathf.Sin(t * 0.7f + 1.3f);
            foreach (var (mat, c) in glowing) if (mat) mat.SetColor("_EmissionColor", c * pulse);

            foreach (var (l, baseIntensity, phase) in accentLights)
                if (l) l.intensity = baseIntensity * (0.75f + 0.25f * Mathf.Sin(t * 0.55f + phase));

            // Emitters follow the player so the air is full wherever they walk (old particles stay put).
            var anchor = AnchorPosition();
            foreach (Transform child in transform)
                if (child.GetComponent<ParticleSystem>()) child.position = anchor;
        }

        // SkyTimeLapse rewrites the sky ambient every Update; scale it after.
        void LateUpdate()
        {
            if (preset != null && timeLapse && !Mathf.Approximately(preset.ambientScale, 1f))
                RenderSettings.ambientSkyColor *= preset.ambientScale;
        }

        void OnDestroy()
        {
            foreach (var m in owned) if (m) Destroy(m);
            foreach (var tex in ownedTextures) if (tex) Destroy(tex);
            if (profile) Destroy(profile);
        }

        // ---------- Procedural textures (no extra assets) ----------

        Texture2D MakeHazeTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true) { name = "Dream Haze Noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float a = Fbm(u, v, 4, 11), b = Fbm(u, v, 3, 47);
                float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
                float s = Mathf.Clamp01((1f - r) / 0.85f);
                float mask = s * s * (3f - 2f * s);
                px[y * size + x] = new Color32((byte)(a * 255), (byte)(b * 255), 255, (byte)(mask * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            ownedTextures.Add(tex);
            return tex;
        }

        Texture2D MakeDotTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, true) { name = "Dream Spore", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size - 0.5f, v = (y + 0.5f) / size - 0.5f;
                float r = Mathf.Clamp01(Mathf.Sqrt(u * u + v * v) * 2f);
                float a = Mathf.Pow(1f - r, 2.2f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            ownedTextures.Add(tex);
            return tex;
        }

        // Tileable value-noise fBm in [0,1].
        static float Fbm(float u, float v, int basePeriod, int seed)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            int period = basePeriod;
            for (int o = 0; o < 4; o++)
            {
                sum += amp * ValueNoise(u * period, v * period, period, seed + o * 101);
                norm += amp;
                amp *= 0.5f;
                period *= 2;
            }
            return Mathf.Clamp01(sum / norm);
        }

        static float ValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            int xa = Mod(x0, period), xb = Mod(x0 + 1, period), ya = Mod(y0, period), yb = Mod(y0 + 1, period);
            float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed), c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static int Mod(int a, int m) => ((a % m) + m) % m;

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }
    }
}
