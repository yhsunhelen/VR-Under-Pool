using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// Title screen shown when the game boots into Corridor_00_Intro and no shift is running. The corridor is
    /// hidden; the player floats in deep pool water (caustics overhead, an oil-film band at the horizon, rising
    /// bubbles) in front of the big title and the existing VR main menu. START NEW GAME reloads the corridor as a
    /// running shift, which plays the training tape.
    /// </summary>
    public class TitleScreen : MonoBehaviour
    {
        const string Scene = "Corridor_00_Intro";
        public static bool Showing { get; private set; }
        readonly List<Renderer> hidden = new List<Renderer>();
        readonly List<Light> dimmed = new List<Light>();
        Transform root, titleRoot; GameObject backdrop; PoolEntryMenu menu;
        TextMeshPro title, tagline, footer; AudioSource music; float age; Vector3 lastMenuPos;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Showing = false; }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            Showing = false;
            if (s.name != Scene || GameSession.SuppressMenusForChecks) return;
            var go = new GameObject("Title Screen"); SceneManager.MoveGameObjectToScene(go, s);
            go.AddComponent<TitleScreen>();
        }

        void Update()
        {
            var session = GameSession.Instance;
            if (!session || session.InRun) { if (Showing) Close(); if (session && session.InRun) Destroy(gameObject); return; }
            if (!menu) { menu = FindAnyObjectByType<PoolEntryMenu>(); if (!menu || !menu.isActiveAndEnabled) return; Build(); }
            if (!menu.gameObject.activeInHierarchy) return;
            age += Time.unscaledDeltaTime;
            var cam = Camera.main ? Camera.main.transform : null;
            if (cam && backdrop) backdrop.transform.position = cam.position;
            // the menu is re-placed whenever it opens: drop it a little and keep the title above it
            float s = menu.transform.localScale.x;
            if ((menu.transform.position - lastMenuPos).sqrMagnitude > 1e-6f)
            {
                menu.transform.position -= menu.transform.up * (.25f * s);
                lastMenuPos = menu.transform.position; Physics.SyncTransforms();
            }
            titleRoot.SetPositionAndRotation(menu.transform.position + menu.transform.up * (1.0f * s), menu.transform.rotation);
            titleRoot.localScale = Vector3.one * s;
            float flick = 1 - (Mathf.PerlinNoise(age * 3.1f, 0) > .82f ? .35f : 0) - .05f * Mathf.Sin(age * 1.3f);
            float fadeIn = Mathf.Clamp01(age / 2.5f);
            title.alpha = fadeIn * flick;
            tagline.alpha = Mathf.Clamp01((age - 1.2f) / 2f) * .85f;
            footer.alpha = Mathf.Clamp01((age - 2f) / 2f) * (.45f + .2f * Mathf.Sin(age * 2));
            if (music) music.volume = Mathf.Clamp01(age / 4f) * .35f;
        }

        void Build()
        {
            Showing = true;
            var cam = Camera.main ? Camera.main.transform : null;
            // hide the corridor so the title floats in its own space
            var rig = cam ? cam.root : null;   // keep hands, controllers and rays visible
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.enabled && r.gameObject.scene == gameObject.scene && !r.transform.IsChildOf(menu.transform) && !(rig && r.transform.IsChildOf(rig)))
                { r.enabled = false; hidden.Add(r); }
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.enabled && l.type != LightType.Directional && l.gameObject.scene == gameObject.scene) { l.enabled = false; dimmed.Add(l); }

            root = new GameObject("Title visuals").transform; root.SetParent(transform, false);
            backdrop = GameObject.CreatePrimitive(PrimitiveType.Sphere); backdrop.name = "Title backdrop";
            Destroy(backdrop.GetComponent<Collider>());
            backdrop.transform.SetParent(root, false); backdrop.transform.localScale = Vector3.one * 16;
            var br = backdrop.GetComponent<MeshRenderer>();
            br.sharedMaterial = new Material(Shader.Find("TMUC/TitleBackdrop")); br.sharedMaterial.SetFloat("_Film", .32f);
            br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (cam) backdrop.transform.position = cam.position;

            // a soft light so the menu panel stays readable with the corridor lights off
            var key = new GameObject("Title light").AddComponent<Light>(); key.transform.SetParent(root, false);
            key.type = LightType.Point; key.range = 6; key.intensity = 1.6f; key.color = new Color(.55f, .85f, .85f);
            if (cam) key.transform.position = cam.position + Vector3.up * .6f;

            titleRoot = new GameObject("Title").transform; titleRoot.SetParent(root, false);
            title = TMUCUI.Text("Game title", titleRoot, new Vector3(0, .02f, 0), .95f, new Vector2(3.2f, .5f));
            title.text = "THE MEMORY\n<size=120%>UNDER CHLORINE</size>";
            title.lineSpacing = -18; title.characterSpacing = 6; title.fontStyle = FontStyles.Bold;
            title.color = new Color(.88f, 1f, .97f);
            TMUCUI.Outline(title, .12f);
            tagline = TMUCUI.Text("Tagline", titleRoot, new Vector3(0, .24f, 0), .28f, new Vector2(3f, .2f));
            tagline.text = "DAWN AQUATIC CENTER   ·   NIGHT SHIFT   ·   OCT 29 1999";
            tagline.characterSpacing = 12; tagline.color = new Color(.6f, .95f, .9f);
            footer = TMUCUI.Text("Footer", titleRoot, new Vector3(0, -2.05f, 0), .26f, new Vector2(3f, .2f));
            footer.text = "VR: point and pull the trigger    ·    Desktop: click";
            footer.color = new Color(.8f, .9f, .9f);
            title.alpha = tagline.alpha = footer.alpha = 0;

            // bubbles rising past the player
            var bubbles = new GameObject("Title bubbles").AddComponent<ParticleSystem>();
            bubbles.transform.SetParent(root, false);
            if (cam) bubbles.transform.position = cam.position + Vector3.down * 2.5f;
            var main = bubbles.main; main.loop = true; main.startLifetime = 9; main.startSpeed = .25f; main.startSize = new ParticleSystem.MinMaxCurve(.015f, .05f);
            main.maxParticles = 160; main.useUnscaledTime = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(.75f, 1f, 1f, .5f);
            var em = bubbles.emission; em.rateOverTime = 16;
            var sh = bubbles.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(7, .2f, 7);
            var vel = bubbles.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.y = new ParticleSystem.MinMaxCurve(.2f, .45f); vel.x = new ParticleSystem.MinMaxCurve(-.04f, .04f); vel.z = new ParticleSystem.MinMaxCurve(-.04f, .04f);
            var col = bubbles.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(1, .8f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var pr = bubbles.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = TMUCUI.PanelMaterial(new Color(.8f, 1, 1, .55f), .06f, true, new Color(1, 1, 1, 1));
            bubbles.Play();

            // menu restyle
            var t = menu.panel.transform.Find("Title"); if (t && t.TryGetComponent<TMP_Text>(out var mt)) mt.text = "NIGHT SHIFT";
            var st = menu.panel.transform.Find("Subtitle"); if (st && st.TryGetComponent<TMP_Text>(out var sub)) sub.text = "Dawn Aquatic Center  ·  staff entrance";

            music = gameObject.AddComponent<AudioSource>();
            music.clip = TitleMusic(); music.loop = true; music.volume = 0; music.spatialBlend = 0; music.ignoreListenerPause = true;
            music.Play();
        }

        void Close()
        {
            Showing = false;
            foreach (var r in hidden) if (r) r.enabled = true;
            foreach (var l in dimmed) if (l) l.enabled = true;
            hidden.Clear(); dimmed.Clear();
            if (root) Destroy(root.gameObject);
            if (music) music.Stop();
        }
        void OnDestroy() { if (Showing) Close(); }

        static AudioClip titleClip;
        /// <summary>A slow underwater pad: two detuned minor chords, filtered noise like distant water, a far drip.</summary>
        static AudioClip TitleMusic()
        {
            if (titleClip) return titleClip;
            const int sr = 32000; const float len = 24; int n = (int)(sr * len);
            var s = new float[n]; var rng = new System.Random(29); float lp = 0, lp2 = 0;
            float[][] chords = { new[] { 110f, 130.81f, 164.81f, 220.5f }, new[] { 103.83f, 123.47f, 155.56f, 207.6f } };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr; float ph = t / len;
                float swap = .5f - .5f * Mathf.Cos(2 * Mathf.PI * ph);           // seamless loop between the two chords
                float v = 0;
                for (int k = 0; k < 4; k++)
                {
                    float f = Mathf.Lerp(chords[0][k], chords[1][k], swap);
                    v += Mathf.Sin(2 * Mathf.PI * f * t + Mathf.Sin(t * .3f + k)) * (k == 0 ? .5f : .22f);
                    v += Mathf.Sin(2 * Mathf.PI * f * 1.003f * t) * .12f;
                }
                v *= .5f + .25f * Mathf.Sin(2 * Mathf.PI * t / 6f);
                float noise = (float)rng.NextDouble() * 2 - 1; lp += (noise - lp) * .02f; lp2 += (lp - lp2) * .05f;
                v += lp2 * 3.5f * (.6f + .4f * Mathf.Sin(2 * Mathf.PI * t / 8f));
                float dt = (t % 7.3f); if (dt < .4f) v += Mathf.Sin(2 * Mathf.PI * (1300 - dt * 900) * dt) * Mathf.Exp(-dt * 14) * .25f;
                s[i] = v * .32f;
            }
            titleClip = AudioClip.Create("TMUC title music", n, 1, sr, false); titleClip.SetData(s, 0);
            return titleClip;
        }
    }
}
