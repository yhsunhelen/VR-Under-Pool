using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// Level 3: the child's slippers hang high in the air, out of reach. Through the goggles a trail of glowing
    /// stepping tiles appears between the deck and the slippers, one tile at a time. Pointing at each tile in turn
    /// (VR: point + trigger, desktop: click) lights it; when the trail is complete the slippers walk down it, step by
    /// step, and land on the deck where they can be picked up.
    /// </summary>
    public class MemoryStairs : MonoBehaviour
    {
        const int Count = 6;
        readonly List<Transform> tiles = new List<Transform>();
        readonly List<Material> mats = new List<Material>();
        readonly List<BoxCollider> hits = new List<BoxCollider>();
        Rigidbody slippers; Vector3 high, low; int lit; bool done, walking; AudioSource sfx;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (s.name != "PoolHall_L3") return;
            var go = new GameObject("Memory Stairs"); SceneManager.MoveGameObjectToScene(go, s); go.AddComponent<MemoryStairs>();
        }

        IEnumerator Start()
        {
            yield return null;
            var tasks = FindAnyObjectByType<ShiftTasks>(); if (!tasks) yield break;
            foreach (var it in tasks.items) if (it.body && it.role == "grab_lost_item") slippers = it.body;
            if (!slippers) yield break;
            low = slippers.position + Vector3.up * .05f;
            // hang them up near the wall above where they were left
            high = low + new Vector3(-.6f, 3.6f, -2.6f);
            slippers.isKinematic = true; slippers.position = high; GameInteractionState.Locked.Add(slippers);
            var home = tasks.items.Find(i => i.body == slippers).home; if (home) home.position = low;
            for (int i = 0; i < Count; i++)
            {
                float k = (i + 1f) / (Count + 1f);
                Vector3 p = Vector3.Lerp(low + Vector3.up * .6f, high, k) + new Vector3(Mathf.Sin(k * Mathf.PI) * 1.1f, 0, 0);
                var mat = TMUCUI.PanelMaterial(new Color(.75f, .45f, 1f, 0), .06f, true, new Color(1, .85f, 1, 1), 0, 3005);
                var q = TMUCUI.Quad("Memory tile " + (i + 1), transform, Vector3.zero, new Vector2(.55f, .55f), mat);
                q.transform.position = p;
                var hit = q.AddComponent<BoxCollider>(); hit.isTrigger = true; hit.size = new Vector3(1.2f, 1.2f, .3f);
                tiles.Add(q.transform); mats.Add(mat); hits.Add(hit);
            }
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0; sfx.volume = .6f;
        }

        void Update()
        {
            if (!slippers || tiles.Count == 0) return;
            var cam = Camera.main;
            float v = GogglesWorld.Weight;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (cam) { var f = tiles[i].position - cam.transform.position; if (f.sqrMagnitude > .01f) tiles[i].rotation = Quaternion.LookRotation(f); }
                bool isLit = i < lit, next = i == lit && !done;
                float a = done ? 0 : v * (isLit ? .95f : next ? .55f + .35f * Mathf.Sin(Time.time * 5) : 0);
                mats[i].SetColor("_Color", isLit ? new Color(1f, .8f, 1f, a) : new Color(.75f, .45f, 1f, a));
                tiles[i].localScale = Vector3.one * .55f * (next ? 1 + .08f * Mathf.Sin(Time.time * 5) : 1);
                hits[i].enabled = v > .5f && next;
            }
            if (!done && lit < tiles.Count && v > .5f && TMUCPointer.Pressed(hits[lit], 14f, out _))
            {
                lit++; if (sfx) { sfx.pitch = .8f + lit * .12f; sfx.PlayOneShot(TMUCUI.Chime()); }
                if (lit == tiles.Count) { done = true; StartCoroutine(WalkDown()); }
            }
            if (!done && v > .5f && lit == 0 && cam && Vector3.Distance(cam.transform.position, low) < 7)
                Hints.Show(tiles[0].position, "A PATH ONLY THE GOGGLES SHOW", (TMUCUI.DesktopView ? "Click" : "Point at and pull the trigger on") + " each glowing tile in order", .3f);
        }

        IEnumerator WalkDown()
        {
            walking = true;
            var points = new List<Vector3> { high };
            for (int i = tiles.Count - 1; i >= 0; i--) points.Add(tiles[i].position);
            points.Add(low + Vector3.up * .3f);
            for (int s = 0; s < points.Count - 1; s++)
            {
                Vector3 a = points[s], b = points[s + 1];
                for (float t = 0; t < .45f; t += Time.deltaTime)
                {
                    float k = t / .45f;
                    slippers.MovePosition(Vector3.Lerp(a, b, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * .25f);   // little hops, like a child going down the steps
                    yield return null;
                }
                if (sfx) { sfx.pitch = 1.4f - s * .08f; sfx.PlayOneShot(TMUCUI.Chime(), .4f); }
            }
            slippers.isKinematic = false; walking = false; GameInteractionState.Locked.Remove(slippers);
            Hints.Show(low + Vector3.up * .5f, "THE SLIPPERS CAME DOWN", "Pick them up", 4f);
        }
    }
}
