using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// Hangs framed botanical posters (Ernst Haeckel, Kunstformen der Natur, 1904, public domain) on the corridor
    /// walls. The posters age with the building: clean in the first corridors, water-stained in the damp one,
    /// soaked with the colour in the last. Spots are found by casting from the corridor's centre line to the walls,
    /// skipping doorways and anything already hanging there.
    /// </summary>
    public class CorridorPosters : MonoBehaviour
    {
        static readonly Dictionary<string, string[]> Sets = new Dictionary<string, string[]>
        {
            { "Corridor_00_Intro", new[] { "Poster_Ferns", "Poster_Orchids" } },
            { "Corridor_01_Clean", new[] { "Poster_Mosses", "Poster_Lichens", "Poster_Orchids" } },
            { "Corridor_02_Damp", new[] { "Poster_CupFungi", "Poster_Mosses_Damp", "Poster_Ferns" } },
            { "Corridor_03_Overgrown", new[] { "Poster_Mushrooms", "Poster_Lichens_Bloom", "Poster_CupFungi" } },
        };
        const float PW = .62f, PH = .93f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (!Sets.ContainsKey(s.name)) return;
            var go = new GameObject("Corridor Posters"); SceneManager.MoveGameObjectToScene(go, s); go.AddComponent<CorridorPosters>();
        }

        void Start()
        {
            Renderer shell = null;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.name == "Corr_Shell" && r.gameObject.scene == gameObject.scene) { shell = r; break; }
            if (!shell) { Debug.LogWarning("[TMUC] Posters: Corr_Shell not found in " + gameObject.scene.name); return; }
            var names = Sets[gameObject.scene.name];
            Bounds b = shell.bounds;
            bool alongZ = b.size.z >= b.size.x;
            Vector3 axis = alongZ ? Vector3.forward : Vector3.right, side = alongZ ? Vector3.right : Vector3.forward;
            float len = alongZ ? b.size.z : b.size.x, half = (alongZ ? b.size.x : b.size.z) * .5f;
            // floor height under the centre
            float floor = b.min.y;
            if (Physics.Raycast(b.center + Vector3.up * (b.extents.y - .2f), Vector3.down, out var fh, b.size.y, ~0, QueryTriggerInteraction.Ignore)) floor = fh.point.y;
            float y = floor + 1.55f;

            var blockers = new List<Bounds>();
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r == shell || r.gameObject.scene != gameObject.scene || !r.enabled) continue;
                var s = r.bounds.size; if (s.x > 3.5f || s.y > 3.5f || s.z > 3.5f || r.name.StartsWith("Nav_")) continue;
                blockers.Add(r.bounds);
            }
            var placed = new List<Bounds>(); int idx = 0;
            float[] ts = { .3f, .62f, .46f, .78f, .2f, .88f };
            int[] sides = { 1, -1 };
            foreach (float t in ts)
            {
                if (idx >= names.Length) break;
                foreach (int sd in sides)
                {
                    if (idx >= names.Length) break;
                    Vector3 origin = b.center - axis * (len * .5f) + axis * (len * t); origin.y = y;
                    Vector3 dir = side * sd;
                    if (!Physics.Raycast(origin, dir, out var h, half + .6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Vector3.Dot(h.normal, -dir) < .9f) continue;               // not a flat wall
                    // walls on both sides of the poster must be solid (no doorway)
                    bool solid = true;
                    foreach (float o in new[] { -PW * .6f, PW * .6f })
                        if (!Physics.Raycast(origin + axis * o, dir, out var h2, half + .6f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(h2.distance - h.distance) > .05f) solid = false;
                    if (!solid) continue;
                    var pb = new Bounds(h.point + h.normal * .05f, new Vector3(PW, PH, PW) * 1.05f);
                    var spaced = new Bounds(pb.center, pb.size + new Vector3(.7f, 0, .7f));
                    if (blockers.Exists(x => x.Intersects(pb)) || placed.Exists(x => x.Intersects(spaced))) continue;
                    if (Hang(names[idx], h.point, h.normal)) { placed.Add(pb); idx++; }
                }
            }
            Debug.Log("[TMUC] Posters: hung " + idx + " / " + names.Length + " in " + gameObject.scene.name);
        }

        static Shader lit;
        bool Hang(string tex, Vector3 at, Vector3 normal)
        {
            var art = Resources.Load<Texture2D>("Posters/" + tex);
            if (!art) { Debug.LogWarning("[TMUC] Poster texture missing: " + tex); return false; }
            if (!lit) lit = Shader.Find("Universal Render Pipeline/Lit");
            var root = new GameObject(tex).transform; root.SetParent(transform, false);
            root.SetPositionAndRotation(at + normal * .012f, Quaternion.LookRotation(-normal, Vector3.up));
            var frame = GameObject.CreatePrimitive(PrimitiveType.Cube); frame.name = "Frame"; Destroy(frame.GetComponent<Collider>());
            frame.transform.SetParent(root, false); frame.transform.localScale = new Vector3(PW + .05f, PH + .05f, .02f);
            var fm = new Material(lit); fm.SetColor("_BaseColor", new Color(.09f, .1f, .1f)); fm.SetFloat("_Smoothness", .45f);
            frame.GetComponent<MeshRenderer>().sharedMaterial = fm;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad); quad.name = "Print"; Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(root, false); quad.transform.localPosition = new Vector3(0, 0, -.0115f);
            quad.transform.localScale = new Vector3(PW, PH, 1);
            var pm = new Material(lit); pm.SetTexture("_BaseMap", art); pm.SetColor("_BaseColor", Color.white); pm.SetFloat("_Smoothness", .25f);
            // a faint self-light so the prints stay readable in the dim, overgrown corridors
            float glow = gameObject.scene.name == "Corridor_03_Overgrown" ? .42f : gameObject.scene.name == "Corridor_02_Damp" ? .2f : .1f;
            pm.EnableKeyword("_EMISSION"); pm.SetTexture("_EmissionMap", art); pm.SetColor("_EmissionColor", Color.white * glow);
            pm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            quad.GetComponent<MeshRenderer>().sharedMaterial = pm;
            // glass sheen
            var glass = GameObject.CreatePrimitive(PrimitiveType.Quad); glass.name = "Glass"; Destroy(glass.GetComponent<Collider>());
            glass.transform.SetParent(root, false); glass.transform.localPosition = new Vector3(0, 0, -.013f); glass.transform.localScale = new Vector3(PW, PH, 1);
            glass.GetComponent<MeshRenderer>().sharedMaterial = TMUCUI.PanelMaterial(new Color(.8f, .95f, 1f, .05f));
            return true;
        }
    }
}
