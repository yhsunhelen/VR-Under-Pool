#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// Editor-only: fills the level 1 pool with guests for the recruitment tape's "public pool" footage.
    /// Kenney Blocky Characters (CC0): adults and children swimming, walking the deck, chatting at the deep end.
    /// </summary>
    public class FootageCrowd : MonoBehaviour
    {
        const string Root = "Assets/TMUC/ThirdParty/KenneyBlocky/";
        static readonly string[] Skins = { "a", "b", "c", "e", "f", "i", "k", "n", "q" };

        class Mover { public Transform t; public Vector3 a, b; public float speed; public bool toB = true; }
        class Bob { public Transform t; public float y, phase; }
        readonly List<Mover> movers = new List<Mover>();
        readonly List<Bob> bobs = new List<Bob>();
        System.Random rng;

        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        public static FootageCrowd Spawn()
        {
            var go = new GameObject("Footage Crowd");
            var c = go.AddComponent<FootageCrowd>();
            c.Populate();
            return c;
        }

        GameObject Person(float height, string clip, Vector3 pos, float yaw)
        {
            string skin = Skins[rng.Next(Skins.Length)];
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "character-" + skin + ".fbx");
            if (!prefab) { Debug.LogWarning("[TMUC] Kenney character missing: " + skin); return null; }
            var p = Instantiate(prefab, transform);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Textures/texture-" + skin + ".png");
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap", tex); mat.SetFloat("_Smoothness", 0.15f);
            foreach (var r in p.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
            // Scale to the requested height from the model's own bounds.
            p.transform.position = Vector3.zero; p.transform.rotation = Quaternion.identity; p.transform.localScale = Vector3.one;
            var b = new Bounds(p.transform.position, Vector3.zero);
            foreach (var r in p.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            float s = height / Mathf.Max(b.size.y, 0.01f);
            p.transform.localScale = Vector3.one * s;
            p.transform.SetPositionAndRotation(pos - Vector3.up * (b.min.y * s), Quaternion.Euler(0, yaw, 0));
            var anim = p.GetComponentInChildren<Animation>();
            if (anim)
            {
                // Take names can carry a prefix ("character-a|walk"): match the end of the name.
                string found = null;
                foreach (AnimationState st in anim) if (st.name == clip || st.name.EndsWith("|" + clip) || st.name.EndsWith(clip)) { found = st.name; break; }
                if (found != null)
                {
                    anim.wrapMode = WrapMode.Loop;
                    anim[found].wrapMode = WrapMode.Loop;
                    anim.Play(found);
                    anim[found].time = R(0, anim[found].length);
                    anim[found].speed = R(0.85f, 1.15f);
                }
            }
            return p;
        }

        void Walker(float h, string clip, Vector3 a, Vector3 b, float speed)
        {
            var start = Vector3.Lerp(a, b, R(0, 1));
            var p = Person(h, clip, start, 0);
            if (!p) return;
            var m = new Mover { t = p.transform, a = a, b = b, speed = speed, toB = rng.NextDouble() < 0.5 };
            m.t.rotation = Quaternion.LookRotation((m.toB ? b : a) - start);
            movers.Add(m);
        }

        void Populate()
        {
            rng = new System.Random(1999);
            // Swimmers: heads and shoulders above the water (surface about y = -0.15).
            for (int i = 0; i < 11; i++)
            {
                bool child = i % 3 == 0;
                float h = child ? R(1.05f, 1.3f) : R(1.6f, 1.85f);
                var pos = new Vector3(R(-3.2f, 2.3f), -0.15f - h * (child ? 0.68f : 0.74f), R(-5.5f, -19f));
                var p = Person(h, rng.NextDouble() < 0.3 ? "emote-yes" : "idle", pos, R(0, 360));
                if (p) bobs.Add(new Bob { t = p.transform, y = p.transform.position.y, phase = R(0, 6.3f) });
            }
            // The deck: adults strolling, children running.
            Walker(1.78f, "walk", new Vector3(4.6f, 0, -9f), new Vector3(4.6f, 0, -22f), 1.1f);
            Walker(1.66f, "walk", new Vector3(6.1f, 0, -10f), new Vector3(6.1f, 0, -21.5f), 1.0f);
            Walker(1.72f, "walk", new Vector3(5.3f, 0, -12f), new Vector3(5.3f, 0, -22.5f), 1.2f);
            Walker(1.15f, "sprint", new Vector3(4.0f, 0, -8.5f), new Vector3(4.0f, 0, -21f), 2.4f);
            Walker(1.08f, "sprint", new Vector3(3.8f, 0, -11f), new Vector3(3.8f, 0, -20f), 2.1f);
            Walker(1.75f, "walk", new Vector3(-5.6f, 0, -3f), new Vector3(-5.6f, 0, -21f), 1.05f);
            Walker(1.62f, "walk", new Vector3(-6.2f, 0, -6f), new Vector3(-6.2f, 0, -20f), 0.95f);
            Walker(1.2f, "sprint", new Vector3(-4.8f, 0, -5f), new Vector3(-4.8f, 0, -18f), 2.2f);
            // Groups chatting at the deep end and by the shallow end.
            foreach (var g in new[] { new Vector3(-1.5f, 0, -22.6f), new Vector3(2.0f, 0, -22.8f), new Vector3(-5.8f, 0, -22.5f) })
                for (int k = 0; k < 3; k++)
                {
                    var off = Quaternion.Euler(0, k * 120 + R(-20, 20), 0) * Vector3.forward * 0.55f;
                    Person(k == 2 && rng.NextDouble() < 0.5 ? 1.15f : R(1.6f, 1.82f), k == 0 ? "emote-yes" : "idle", g + off, Quaternion.LookRotation(-off).eulerAngles.y);
                }
            Person(1.12f, "emote-no", new Vector3(3.6f, 0, -6.5f), 250);
            Person(1.7f, "idle", new Vector3(4.2f, 0, -6.8f), 240);
        }

        void Update()
        {
            float dt = Time.deltaTime, t = Time.time;
            foreach (var m in movers)
            {
                var target = m.toB ? m.b : m.a;
                var d = target - m.t.position; d.y = 0;
                if (d.magnitude < 0.2f) { m.toB = !m.toB; continue; }
                var dir = d.normalized;
                m.t.position += dir * m.speed * dt;
                m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(dir), dt * 6f);
            }
            foreach (var b in bobs)
            {
                var p = b.t.position; p.y = b.y + Mathf.Sin(t * 1.3f + b.phase) * 0.05f; b.t.position = p;
                b.t.Rotate(0, Mathf.Sin(t * 0.4f + b.phase) * 8f * dt, 0);
            }
        }
    }
}
#endif
