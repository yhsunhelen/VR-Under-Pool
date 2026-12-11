using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// What the goggles show in the staff corridors: small wet footprints running to the next door, and a line
    /// written on the wall that is not there without them. Invisible until the goggles are on.
    /// </summary>
    public class CorridorSecrets : MonoBehaviour
    {
        static readonly Dictionary<string, string> Writing = new Dictionary<string, string>
        {
            { "Corridor_01_Clean", "I'M STILL IN THE WATER" },
            { "Corridor_02_Damp", "MOM, THE LIGHT WAS EVERY COLOUR" },
            { "Corridor_03_Overgrown", "DON'T LEAVE ME HERE" },
        };
        readonly List<Material> prints = new List<Material>(); TextMeshPro words; bool revealed;
        public static TileSequence Tiles { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (!Writing.ContainsKey(s.name)) return;
            var go = new GameObject("Corridor Secrets"); SceneManager.MoveGameObjectToScene(go, s); go.AddComponent<CorridorSecrets>();
        }

        System.Collections.IEnumerator Start()
        {
            yield return new WaitForSeconds(1.6f);   // after the rig has arrived
            var cam = Camera.main; if (!cam) yield break;
            // where the corridor leads: its end door (the exit zone is not set on every corridor)
            Renderer door = null;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.name == "Corridor_EndDoor" && r.gameObject.scene == gameObject.scene) door = r;
            var flow = FindAnyObjectByType<AdditionalLevelRuntime>();
            Vector3 target = door ? door.bounds.center : flow && flow.exitZone.size.sqrMagnitude > .01f ? flow.exitZone.center : cam.transform.position + TMUCUI.FlatForward(cam.transform) * 6;
            Vector3 a = cam.transform.position, b = target; a.y = b.y = 0;
            Debug.Log("[TMUC] Corridor secrets: footprints from " + a + " to " + b);
            var tex = Footprint();
            // walk the route like a child would: head for the door, turn away from walls
            var route = new List<Vector3>(); Vector3 pos = new Vector3(cam.transform.position.x, .35f, cam.transform.position.z);
            Vector3 goal = new Vector3(b.x, .35f, b.z), heading = TMUCUI.FlatForward(cam.transform);
            const float step = .42f;
            for (int n = 0; n < 60 && (goal - pos).magnitude > .8f; n++)
            {
                Vector3 want = (goal - pos).normalized; Vector3 dir = Vector3.zero;
                foreach (float ang in new[] { 0f, 25f, -25f, 50f, -50f, 75f, -75f, 100f, -100f })
                {
                    var d = Quaternion.AngleAxis(ang, Vector3.up) * Vector3.Slerp(heading, want, .5f).normalized;
                    if (!Physics.SphereCast(pos, .18f, d, out _, step + .35f, ~0, QueryTriggerInteraction.Ignore)) { dir = d; break; }
                }
                if (dir == Vector3.zero) break;
                heading = dir; pos += dir * step; route.Add(pos);
            }
            for (int i = 1; i < route.Count; i++)
            {
                Vector3 dir = (route[i] - route[i - 1]).normalized, side = Vector3.Cross(Vector3.up, dir);
                Vector3 p = route[i] + side * ((i % 2 == 0 ? 1 : -1) * .09f) + Vector3.up * 1.5f;
                if (!Physics.Raycast(p, Vector3.down, out var h, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var mat = TMUCUI.PanelMaterial(new Color(.75f, .45f, 1f, 0f), 0, false, null, 0, 2995);
                mat.SetTexture("_MainTex", tex);
                var q = TMUCUI.Quad("Footprint", transform, Vector3.zero, new Vector2(.14f, .3f), mat);
                q.transform.SetPositionAndRotation(h.point + h.normal * .006f, Quaternion.LookRotation(-h.normal, dir) * Quaternion.Euler(0, 0, i % 2 == 0 ? 6 : -6));
                if (i % 2 == 1) q.transform.localScale = new Vector3(-.14f, .3f, 1);   // left foot
                prints.Add(mat);
            }
            // the line on the wall the player faces when they arrive
            var eye = cam.transform.position; var fwd = TMUCUI.FlatForward(cam.transform);
            if (Physics.Raycast(new Vector3(eye.x, 1.75f, eye.z), fwd, out var w, 14f, ~0, QueryTriggerInteraction.Ignore))
            {
                words = TMUCUI.Text("Wall writing", transform, Vector3.zero, 2.2f, new Vector2(1.5f, 1.2f));   // the corridor is narrow: let it wrap down the wall
                words.transform.SetPositionAndRotation(w.point + w.normal * .02f, Quaternion.LookRotation(-w.normal));
                words.text = Writing[gameObject.scene.name]; words.fontStyle = FontStyles.Bold | FontStyles.Italic;
                words.characterSpacing = 6; words.color = new Color(.85f, .5f, 1f, 0);
            }
            // the first corridor: three memory tiles to practise on; completing them writes the line on the wall
            Tiles = null; revealed = gameObject.scene.name != "Corridor_01_Clean";
            if (!revealed && route.Count > 6)
            {
                var pts = new List<Vector3>();
                foreach (int k in new[] { 2, 4, 6 })
                {
                    var r0 = route[Mathf.Min(k, route.Count - 1)]; var side2 = Vector3.Cross(Vector3.up, (route[Mathf.Min(k + 1, route.Count - 1)] - route[k - 1]).normalized);
                    pts.Add(new Vector3(r0.x, 1.45f + (k == 4 ? .25f : 0), r0.z) + side2 * (k == 4 ? .3f : -.3f));
                }
                Tiles = TileSequence.Create(transform, "Practice tiles", pts, .42f);
                Tiles.onComplete = () => revealed = true;
            }
            else revealed = true;
            Debug.Log("[TMUC] Corridor secrets: " + prints.Count + " footprints, writing " + (words ? "yes" : "no"));
        }

        void Update()
        {
            float v = GogglesWorld.Weight;
            for (int i = 0; i < prints.Count; i++)
            {
                // the prints appear one after another, running ahead of the player
                float k = Mathf.Clamp01(v * (prints.Count + 4) / 4f - i * .25f);
                prints[i].SetColor("_Color", new Color(.8f, .5f, 1f, .95f * k * (.85f + .15f * Mathf.Sin(Time.time * 3 + i))));
            }
            if (words) words.alpha = (revealed ? v : 0) * (.8f + .2f * Mathf.PerlinNoise(Time.time * 2, 0));
        }

        static Texture2D footTex;
        static Texture2D Footprint()
        {
            if (footTex) return footTex;
            const int W = 32, H = 64; footTex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float u = (x + .5f) / W, v = (y + .5f) / H, a = 0;
                float sole = Mathf.Pow((u - .5f) / .3f, 2) + Mathf.Pow((v - .42f) / .38f, 2);   // sole and heel
                float waist = Mathf.Abs(v - .5f) < .1f ? .85f : 1f;
                if (sole < waist) a = 1;
                for (int t = 0; t < 5; t++)   // toes
                {
                    float tx = .3f + t * .1f, ty = .86f - Mathf.Abs(t - 1.2f) * .025f, r = t == 0 ? .075f : .055f;
                    if ((u - tx) * (u - tx) + (v - ty) * (v - ty) < r * r) a = 1;
                }
                px[y * W + x] = new Color(1, 1, 1, a);
            }
            footTex.SetPixels(px); footTex.Apply();
            return footTex;
        }
    }
}
