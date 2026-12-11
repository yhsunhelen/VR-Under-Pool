using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// One rule for every pool: what is in the water cannot be taken. Something thrown into the water floats for a
    /// moment, sinks and turns up again where it belongs. Which water exists depends on the goggles:
    ///   L1  the real pool water (always there).
    ///   L2  the pool is full in the real world; through the goggles it is the dry, overgrown basin.
    ///   L3  the water hangs overhead and things fall up into it; through the goggles it is gone and they fall down.
    /// Level 1 also moves its equipment out of the water onto the deck at the start, so the rule reads from the first room.
    /// </summary>
    public class WaterRule : MonoBehaviour
    {
        enum Kind { Pool, Memory, Ceiling }
        public static WaterRule Current { get; private set; }
        Kind kind; Bounds rect; float surface; ShiftTasks tasks;
        readonly Dictionary<Rigidbody, State> state = new Dictionary<Rigidbody, State>();
        List<Renderer> waterRenderers = new List<Renderer>();
        readonly List<Renderer> dressing = new List<Renderer>();
        static readonly string[] Overgrowth = { "Moss", "Lichen", "Flower", "Growth", "Lattice", "StainFlora", "Salt", "Caustic", "Thread", "Hanging", "Mold", "Spore", "ColourFilm", "Film", "Vine", "Bloom" };
        GameObject memoryWater; AudioSource sfx; AudioClip splash, sink;

        class State { public Transform home; public bool moved, sinking; public float inWater; public MonoBehaviour[] interactables; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (!s.name.StartsWith("PoolHall_")) return;
            var go = new GameObject("Water Rule"); SceneManager.MoveGameObjectToScene(go, s); go.AddComponent<WaterRule>();
        }

        public bool Active => kind == Kind.Pool || !GogglesWorld.Worn;
        public string Where => kind == Kind.Ceiling ? "IT'S UP IN THE WATER" : "IT'S IN THE WATER";

        IEnumerator Start()
        {
            Current = this;
            GameInteractionState.Blocked = b => Current && Current.Blocks(b);
            yield return null;
            tasks = FindAnyObjectByType<ShiftTasks>();
            string scene = gameObject.scene.name;
            kind = scene == "PoolHall_L1" ? Kind.Pool : scene == "PoolHall_L2" ? Kind.Memory : Kind.Ceiling;
            var floats = FindObjectsByType<LevelFloat>(FindObjectsSortMode.None);
            var flow = FindAnyObjectByType<AdditionalLevelRuntime>();
            if (kind == Kind.Pool)
            {
                var w = FindObjectsByType<Renderer>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == "Water_Surface");
                if (w) { rect = w.bounds; surface = w.bounds.center.y; }
            }
            else if (kind == Kind.Memory)
            {
                var f = floats.FirstOrDefault(x => x.mode == LevelFloat.Mode.Memory);
                if (flow && flow.memoryWater) { rect = flow.memoryBounds; surface = flow.memorySurface; }
                else if (f) { rect = f.water; surface = f.surface; }
                LevelFloat.MemoryVisible = false;   // things lie on the floor: the water only hides them
                BuildMemoryWater();
                // the return area is on the basin floor: it reaches down to it
                if (tasks) { var z = tasks.returnZone; z.SetMinMax(new Vector3(z.min.x, z.min.y - 2.5f, z.min.z), z.max); tasks.returnZone = z; }
            }
            else
            {
                var f = floats.FirstOrDefault(x => x.mode == LevelFloat.Mode.Upward);
                if (f) { rect = f.water; surface = f.surface; }
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (r.gameObject.scene == gameObject.scene && Mathf.Abs(r.bounds.center.y - surface) < 1.2f
                        && ((r.name.ToLower().Contains("water") && r.bounds.size.x * r.bounds.size.z > 8) || r.name.Contains("OnWater")))
                        waterRenderers.AddRange(r.GetComponentsInChildren<Renderer>(true));   // with the baked colour film on it
                waterRenderers = waterRenderers.Distinct().ToList();
                // everything the colour grew in this room: through the goggles it is just the old pool hall
                var rig = Camera.main ? Camera.main.transform.root : null;
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                {
                    if (r.gameObject.scene != gameObject.scene || !r.enabled || waterRenderers.Contains(r) || (rig && r.transform.IsChildOf(rig)) || r.GetComponentInParent<Rigidbody>()) continue;
                    bool grown = r is ParticleSystemRenderer || Overgrowth.Any(w => r.name.Contains(w)) || r.sharedMaterials.Any(m => m && Overgrowth.Any(w => m.name.Contains(w)));
                    if (grown) dressing.Add(r);
                }
            }
            if (tasks)
                foreach (var it in tasks.items.Where(i => i.body))
                    state[it.body] = new State
                    {
                        home = it.home,
                        interactables = it.body.GetComponentsInChildren<MonoBehaviour>(true).Where(b => b is Oculus.Interaction.IInteractableView && b.enabled).ToArray()
                    };
            if (kind == Kind.Pool) MoveOutOfWater();
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 1; sfx.minDistance = 2; sfx.maxDistance = 25;
            splash = Clip(true); sink = Clip(false);
            Debug.Log("[TMUC] Water rule dressing " + dressing.Count + ": " + string.Join(", ", dressing.Take(25).Select(r => r.name)));
            Debug.Log("[TMUC] Water rule " + kind + ": surface " + surface.ToString("F2") + " rect " + rect + " water renderers " + waterRenderers.Count);
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            GameInteractionState.Locked.Clear();
            GameInteractionState.Blocked = null;
            LevelFloat.MemoryVisible = true; LevelFloat.UpwardEnabled = true;
        }

        bool OverRect(Vector3 p) => p.x > rect.min.x && p.x < rect.max.x && p.z > rect.min.z && p.z < rect.max.z;
        public bool InWater(Vector3 p)
        {
            if (!Active || rect.size.sqrMagnitude < .01f || !OverRect(p)) return false;
            return kind == Kind.Ceiling ? p.y > surface - .2f : p.y < surface + .12f;
        }
        public bool Blocks(Rigidbody b) => b && state.ContainsKey(b) && !GameInteractionState.IsHeld(b) && (GameInteractionState.Locked.Contains(b) || InWater(b.worldCenterOfMass)
            || (kind == Kind.Ceiling && b.TryGetComponent<LevelFloat>(out var lf) && !lf.Released));   // level 3: still on its rope until the goggles drop it

        void Update()
        {
            if (!tasks) return;
            if (kind == Kind.Ceiling)
            {
                if (LevelFloat.UpwardEnabled == GogglesWorld.Worn) GravityFlipped(GogglesWorld.Worn);
                LevelFloat.UpwardEnabled = !GogglesWorld.Worn;
                bool show = !GogglesWorld.Worn;
                foreach (var r in waterRenderers) if (r && r.enabled != show) r.enabled = show;
                foreach (var r in dressing) if (r && r.enabled != show) r.enabled = show;
            }
            if (memoryWater) memoryWater.SetActive(GogglesWorld.Weight < .98f);

            foreach (var it in tasks.items)
            {
                var b = it.body; if (!b || !state.TryGetValue(b, out var s)) continue;
                bool held = GameInteractionState.IsHeld(b);
                if (held) { s.moved = true; s.inWater = 0; }
                // VR: interactables off while the item is under the water
                bool allow = held || !Blocks(b);
                foreach (var c in s.interactables) if (c && c.enabled != allow && !held) c.enabled = allow;
                if (it.done || s.sinking || held || GameInteractionState.Locked.Contains(b)) continue;
                var p = b.worldCenterOfMass;
                // only its own drop-off counts: a kickboard left in the return floats (in the water) still sinks and comes back
                bool inZone = (it.role == "grab_return_zone" && tasks.returnZone.Contains(p)) || (it.role == "grab_lost_item" && tasks.lostAndFound.Contains(p));
                // thrown in, or (level 1) rolled in by itself: it floats a moment, sinks and comes back
                if ((s.moved || kind == Kind.Pool) && InWater(p) && !inZone) { s.inWater += Time.deltaTime; if (s.inWater > (s.moved ? 3f : 4f)) StartCoroutine(Sink(b, s)); }
                else s.inWater = 0;
            }
        }

        int flipsOn, flipsOff; float lastFlip = -10f;
        /// <summary>Level 3: putting the goggles on or off flips gravity for the pool's things; tell the player the first times.</summary>
        void GravityFlipped(bool worn)
        {
            if (Time.time < 1f) return;
            var cam = Camera.main; if (!cam) return;
            if (sfx && splash && Time.time - lastFlip > .5f) { sfx.transform.position = cam.transform.position + Vector3.up * 2f; sfx.PlayOneShot(splash, .35f); }
            lastFlip = Time.time;
            Vector3 at = cam.transform.position + TMUCUI.FlatForward(cam.transform) * 1.8f + Vector3.up * .25f;
            if (worn && flipsOn++ < 2) Hints.Show(at, "THE WATER IS GONE. EVERYTHING FALLS", "Through the goggles gravity is normal: pick things up from the floor", 4.5f);
            else if (!worn && flipsOff++ < 2) Hints.Show(at, "THE POOL PULLS UPWARD AGAIN", "Without the goggles, things fall up into the water", 4.5f);
        }

        IEnumerator Sink(Rigidbody b, State s)
        {
            s.sinking = true;
            if (sfx) { sfx.transform.position = b.position; sfx.PlayOneShot(sink, .8f); }
            bool kin = b.isKinematic; b.isKinematic = true;
            var lf = b.GetComponent<LevelFloat>(); bool lfOn = lf && lf.enabled; if (lf) lf.enabled = false;
            Vector3 from = b.position, dir = kind == Kind.Ceiling ? Vector3.up : Vector3.down;
            Vector3 scale = b.transform.localScale;
            for (float t = 0; t < 1.3f; t += Time.deltaTime)
            {
                float k = t / 1.3f;
                b.MovePosition(from + dir * (k * k * .9f));
                b.transform.localScale = scale * (1 - .7f * k);
                yield return null;
            }
            b.transform.localScale = scale;
            b.isKinematic = kin; if (lf) lf.enabled = lfOn;
            // Level 1: home is the spot on the deck, never the old tethered place in the water
            if (lf && kind == Kind.Pool && s.home) { lf.ReleaseTether(); b.position = s.home.position; b.rotation = s.home.rotation; }
            else if (lf) lf.ResetToHome();
            else if (s.home) { b.position = s.home.position; b.rotation = s.home.rotation; }
            if (!b.isKinematic) { b.linearVelocity = Vector3.zero; b.angularVelocity = Vector3.zero; }
            s.moved = false; s.inWater = 0; s.sinking = false;
            if (sfx) { sfx.transform.position = b.position; sfx.PlayOneShot(splash, .5f); }
            Hints.Show(b.position + Vector3.up * .5f, "IT CAME BACK", "Things that sink return to where they were", 2.5f);
        }

        /// <summary>Level 1: the equipment starts on the deck, never in the water.</summary>
        void MoveOutOfWater()
        {
            foreach (var it in tasks.items)
            {
                var b = it.body; if (!b) continue;
                var p = b.worldCenterOfMass;
                if (!OverRect(p) || p.y > surface + .6f) continue;
                // nearest pool edge, then 1.1 m out onto the deck
                float dxMin = p.x - rect.min.x, dxMax = rect.max.x - p.x, dzMin = p.z - rect.min.z, dzMax = rect.max.z - p.z;
                float m = Mathf.Min(dxMin, dxMax, dzMin, dzMax);
                Vector3 q = p;
                if (m == dxMin) q.x = rect.min.x - 1.1f; else if (m == dxMax) q.x = rect.max.x + 1.1f; else if (m == dzMin) q.z = rect.min.z - 1.1f; else q.z = rect.max.z + 1.1f;
                if (!Physics.Raycast(new Vector3(q.x, surface + 3, q.z), Vector3.down, out var hit, 6, ~0, QueryTriggerInteraction.Ignore)) continue;
                var lf = b.GetComponent<LevelFloat>();
                if (lf && lf.tether) { lf.ReleaseTether(); }
                var target = hit.point + Vector3.up * .2f;
                b.isKinematic = false; b.position = target; b.linearVelocity = Vector3.zero;
                if (it.home) { it.home.position = target; }
                if (state.TryGetValue(b, out var s)) s.moved = false;
                Debug.Log("[TMUC] Moved " + b.name + " out of the water to " + target);
            }
        }

        void BuildMemoryWater()
        {
            if (rect.size.sqrMagnitude < .01f) return;
            memoryWater = GameObject.CreatePrimitive(PrimitiveType.Quad); memoryWater.name = "Remembered water (real world)";
            Destroy(memoryWater.GetComponent<Collider>()); memoryWater.transform.SetParent(transform, false);
            memoryWater.transform.SetPositionAndRotation(new Vector3(rect.center.x, surface - .02f, rect.center.z), Quaternion.Euler(90, 0, 0));
            memoryWater.transform.localScale = new Vector3(rect.size.x, rect.size.z, 1);
            var mat = new Material(Shader.Find("TMUC/MemoryWater"));
            mat.SetFloat("_Invert", 1);   // visible without the goggles
            mat.SetColor("_Color", new Color(.18f, .55f, .66f, .62f));
            var r = memoryWater.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static AudioClip Clip(bool up)
        {
            const int sr = 24000; var s = new float[sr * 6 / 10]; var r = new System.Random(up ? 4 : 9);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)sr;
                float n = ((float)r.NextDouble() * 2 - 1) * Mathf.Exp(-t * (up ? 14 : 6)) * .5f;
                float glug = Mathf.Sin(2 * Mathf.PI * (up ? 300 + 500 * t : 420 - 300 * t) * t) * Mathf.Exp(-t * 7) * (up ? .4f : .7f);
                s[i] = (n + glug) * .7f;
            }
            var c = AudioClip.Create(up ? "Splash" : "Sink", s.Length, 1, sr, false); c.SetData(s, 0); return c;
        }
    }
}
