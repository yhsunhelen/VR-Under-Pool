using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Random = System.Random;

namespace TMUC
{
    /// <summary>
    /// Level 2 story beat: something fell into the drained pool. A glowing stone sits on the basin floor, and
    /// around it moss, small glowing mushrooms, lichen and mould spread out of the pool and up its walls,
    /// with moss curtains hanging over the edge. The colour film (ColourOutOfSpace) spreads from the stone.
    /// This is what later turns the pool upside down (L3).
    ///
    /// Everything is generated (meshes saved under Environment/ColourInfestation) and placed by raycasts with
    /// a fixed seed, so the result is the same every bake. Reuses the L3 moss / lichen / mould materials so the
    /// growth reads as the first stage of L3's overgrowth. Hides the broken white ripple quads and the pool flyer
    /// (deactivated, not deleted; "Remove" restores them). Scene is backed up first.
    /// Menu: TMUC > Colour Out of Space > Build L2 meteorite and growth. Also runs on TMUC_ColourChecks/infest.request.
    /// </summary>
    [InitializeOnLoad]
    public static class ColourInfestationBuilder
    {
        public const string RootName = "Colour_Infestation";
        public const string MeteorName = "Colour_Meteorite";
        public const string LightName = "Colour_MeteorLight";
        const string Scene = "Assets/TMUC/Scenes/PoolHall_L2.unity";
        const string Folder = "Assets/TMUC/Environment/ColourInfestation";
        const string Report = "TMUC_ColourChecks";
        static readonly string[] HideNames = { "MemoryWater_Ripples", "Flyer_PoolFloor" };
        // On the basin floor, deep half, clear of the item spots and the pearl corals.
        static readonly Vector3 MeteorXZ = new Vector3(1.5f, 0, -16.6f);

        static ColourInfestationBuilder() { EditorApplication.update += Tick; }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            string request = Report + "/infest.request";
            if (!File.Exists(request)) return;
            File.Delete(request);
            try { RepairDecalTextures(); Build(false); ColourFilmBaker.Bake(); }
            catch (Exception e) { Directory.CreateDirectory(Report); File.AppendAllText(Report + "/infest.txt", "FAIL " + e + "\n"); Debug.LogException(e); }
        }

        [MenuItem("TMUC/Colour Out of Space/Build L2 meteorite and growth")]
        static void BuildMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { RepairDecalTextures(); Build(false); ColourFilmBaker.Bake(); } }

        /// <summary>
        /// Some decal materials were generated without their texture (MAT_Decal_StainFlora_A looked for
        /// T_Decal_StainFlora_A, the file is T_StainFlora_A), so they rendered as white rectangles.
        /// Links each texture-less MAT_* material to T_&lt;name without MAT_ / Decal_&gt; when that texture exists.
        /// </summary>
        [MenuItem("TMUC/Colour Out of Space/Repair missing decal textures")]
        public static void RepairDecalTextures()
        {
            Directory.CreateDirectory(Report);
            var textures = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/TMUC" }).Select(AssetDatabase.GUIDToAssetPath)
                .GroupBy(p => Path.GetFileNameWithoutExtension(p)).ToDictionary(g => g.Key, g => g.First());
            int fixedCount = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/TMUC/Materials" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m || !m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap") || !m.name.StartsWith("MAT_")) continue;
                string bare = m.name.Substring(4);
                string[] candidates = { "T_" + bare, "T_" + (bare.StartsWith("Decal_") ? bare.Substring(6) : bare) };
                var hit = candidates.Select(c => textures.TryGetValue(c, out var tp) ? tp : null).FirstOrDefault(x => x != null);
                if (hit == null) continue;
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(hit));
                m.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(m);
                File.AppendAllText(Report + "/repair.txt", "texture repaired: " + path + " <- " + hit + "\n");
                fixedCount++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[TMUC INFEST] repaired decal textures: " + fixedCount);
        }

        [MenuItem("TMUC/Colour Out of Space/Remove L2 meteorite and growth")]
        static void RemoveMenu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { Build(true); ColourFilmBaker.Bake(); } }

        static void Log(string s) { Directory.CreateDirectory(Report); File.AppendAllText(Report + "/infest.txt", s + "\n"); Debug.Log("[TMUC INFEST] " + s); }

        public static void Build(bool remove)
        {
            Directory.CreateDirectory(Report);
            File.WriteAllText(Report + "/infest.txt", "L2 infestation " + (remove ? "removal " : "build ") + DateTime.Now + "\n");
            string previous = SceneManager.GetActiveScene().path;
            string backup = "TMUC_ColourBackups/" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_infest";
            Directory.CreateDirectory(backup);
            File.Copy(Scene, backup + "/PoolHall_L2.unity", true);

            var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            foreach (var old in all.Where(t => t && t.name == RootName).ToList()) UnityEngine.Object.DestroyImmediate(old.gameObject);
            foreach (var old in all.Where(t => t && t.name == "Colour_ItemLight").ToList()) UnityEngine.Object.DestroyImmediate(old.gameObject);
            foreach (var t in all.Where(t => t && HideNames.Contains(t.name))) t.gameObject.SetActive(remove);
            // The teleport areas were drawn as pale rectangles on the basin floor; keep their colliders, hide the mesh.
            foreach (var t in all.Where(t => t && t.name.StartsWith("Nav_TeleportArea")))
                foreach (var r in t.GetComponents<MeshRenderer>()) r.enabled = remove;

            if (!remove)
            {
                var root = new GameObject(RootName);
                SceneManager.MoveGameObjectToScene(root, scene);
                Physics.SyncTransforms();
                Populate(root.transform);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (!remove && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                var m = GameObject.Find(MeteorName);
                if (m)
                {
                    Capture("L2_Meteor_FromDeck", new Vector3(4.6f, 1.6f, -12.4f), m.transform.position + Vector3.up * 0.3f);
                    Capture("L2_Meteor_FromShallow", new Vector3(0.2f, 1.6f, -3.5f), m.transform.position);
                }
            }
            Log("Backup: " + backup);
            Log("DONE");
            if (!string.IsNullOrEmpty(previous) && previous != Scene && File.Exists(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }

        static void Capture(string name, Vector3 eye, Vector3 target)
        {
            // Edit-mode preview with the L2 colour film at full spread and the scene's fog (no runtime haze).
            var p = ColourOutOfSpace.Presets["PoolHall_L2"];
            var src = ColourOutOfSpace.FindSource(SceneManager.GetActiveScene(), p);
            Shader.SetGlobalVector("_TMUC_ColourSource", new Vector4(src.x, src.y, src.z, p.radiusEnd));
            Shader.SetGlobalFloat("_TMUC_ColourAmount", p.film);
            Shader.SetGlobalVector("_TMUC_ColourStyle", new Vector4(p.seam, p.glitter, p.edgeNoise, p.sheet));
            Shader.SetGlobalFloat("_TMUC_ColourMaxHeight", p.maxHeight);
            var go = new GameObject("Infest Capture") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.transform.position = eye; cam.transform.LookAt(target);
            cam.fieldOfView = 70; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200;
            var rt = new RenderTexture(1280, 800, 24); rt.Create(); cam.targetTexture = rt;
            RenderPipeline.SubmitRenderRequest(cam, new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = rt });
            var active = RenderTexture.active; RenderTexture.active = rt;
            var img = new Texture2D(1280, 800, TextureFormat.RGB24, false); img.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); img.Apply();
            File.WriteAllBytes(Report + "/" + name + ".png", img.EncodeToPNG());
            RenderTexture.active = active; cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(img); rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(go);
            ColourOutOfSpace.Clear();
            Log("captured " + name);
        }

        // ------------------------------------------------------------------ placement

        static Random rng;
        static List<Vector3> items = new List<Vector3>();
        static bool NearItem(Vector3 p, float r = 1.0f) => items.Any(i => new Vector2(i.x - p.x, i.z - p.z).sqrMagnitude < r * r);
        static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        static void Populate(Transform root)
        {
            rng = new Random(2026);
            Directory.CreateDirectory(Folder);
            // Task items must stay easy to find: keep a clear patch of tile around each one and its home.
            items = SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name.StartsWith("Item_") || t.name.StartsWith("Lost_") || t.name.StartsWith("Home_Item_") || t.name.StartsWith("Home_Lost_"))
                .Select(t => t.position).ToList();
            var rock = SaveMesh(RockMesh(), "Mesh_Meteorite");
            var moss = Enumerable.Range(0, 3).Select(i => SaveMesh(MossMesh(i), "Mesh_MossClump_" + i)).ToArray();
            var shroom = Enumerable.Range(0, 2).Select(i => SaveMesh(MushroomMesh(i), "Mesh_Mushroom_" + i)).ToArray();
            var disc = SaveMesh(DiscMesh(-1), "Mesh_Disc");
            // Lichen textures are 2x2 atlases of islands: one disc mesh per island.
            var lichenDiscs = Enumerable.Range(0, 4).Select(i => SaveMesh(DiscMesh(i), "Mesh_LichenDisc_" + i)).ToArray();
            var card = SaveMesh(CardMesh(), "Mesh_HangingCard");

            var meteorMat = SaveMaterial("Mat_Meteorite", () => new Material(Shader.Find("TMUC/Meteorite")));
            var capMat = SaveMaterial("Mat_Mushroom_Cap", () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", new Color(0.85f, 0.45f, 0.9f)); m.SetFloat("_Smoothness", 0.55f);
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.9f, 0.3f, 1.0f) * 0.9f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; return m;
            });
            var capMatB = SaveMaterial("Mat_Mushroom_Cap_Cyan", () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", new Color(0.45f, 0.85f, 0.9f)); m.SetFloat("_Smoothness", 0.55f);
                m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.3f, 0.9f, 1.0f) * 0.7f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; return m;
            });
            var stemMat = SaveMaterial("Mat_Mushroom_Stem", () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", new Color(0.86f, 0.82f, 0.9f)); m.SetFloat("_Smoothness", 0.2f); return m;
            });
            var mossMat = Find("MAT_Moss_L3", "PoolHall_L3");
            var hangMat = Find("MAT_HangingMoss_L3", "PoolHall_L3");
            var lichens = new[] { "Teal", "Pink", "Slate", "Ochre" }.Select(c => Find("MAT_Lichen_L3_" + c, "PoolHall_L3")).Where(m => m).ToArray();
            var molds = new[] { "MAT_Decal_Mold_A", "MAT_Decal_Mold_B", "MAT_Decal_Mold_C" }.Select(n => Find(n, null)).Where(m => m).ToArray();
            Log("materials: moss=" + (mossMat ? mossMat.name : "MISSING") + " hang=" + (hangMat ? hangMat.name : "MISSING") + " lichen=" + lichens.Length + " mould=" + molds.Length);

            // --- the stone
            if (!Down(MeteorXZ + Vector3.up * 3f, 6f, out var floor)) throw new Exception("No pool floor under meteorite position");
            Vector3 M = floor.point;
            var meteor = Place(root, MeteorName, rock, new[] { meteorMat }, M + Vector3.down * 0.18f,
                Quaternion.Euler(R(-12, 12), R(0, 360), R(-12, 12)), new Vector3(0.95f, 0.72f, 0.85f));
            var mc = meteor.AddComponent<MeshCollider>(); mc.sharedMesh = rock; mc.convex = true;
            var light = new GameObject(LightName).AddComponent<Light>();
            light.transform.SetParent(root, false); light.transform.position = M + Vector3.up * 0.9f;
            light.type = LightType.Point; light.color = new Color(1f, 0.38f, 0.9f); light.intensity = 3.2f; light.range = 8f; light.shadows = LightShadows.None;
            int count = 1;

            // --- roots: glowing purple tendrils crawl out of the stone over the floor, up the basin walls, across the
            // deck and up the hall walls. Everything else grows along them, so the growth always has a source.
            var rootMat = SaveMaterial("Mat_ColourRoot", () =>
            {
                var m = new Material(Shader.Find("TMUC/Meteorite"));
                m.SetColor("_BaseColor", new Color(0.2f, 0.09f, 0.3f)); m.SetFloat("_Smoothness", 0.55f);
                m.SetFloat("_FilmStrength", 0.9f); m.SetColor("_VeinColor", new Color(1.5f, 0.55f, 2.4f));
                m.SetFloat("_VeinScale", 4.5f); m.SetFloat("_VeinSharpness", 8f); m.SetFloat("_PulseSpeed", 1.3f); return m;
            });
            var roots = new List<List<(Vector3 p, Vector3 n, bool edge)>>();
            int main = 8;   // a few thick roots: the growth stays in the basin, nothing climbs out onto the deck
            for (int i = 0; i < main; i++)
            {
                float a = i / (float)main * Mathf.PI * 2 + R(-0.2f, 0.2f);
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var start = M + dir * 0.55f + Vector3.up * 0.05f;
                if (!Cast(start + Vector3.up * 0.4f, Vector3.down, 1f, out var s0)) continue;
                float length = R(3.5f, 7.5f);
                Crawl(s0.point, s0.normal, dir, length, 0.18f, roots, 1);
            }
            var tube = new List<CombineInstance>();
            foreach (var path in roots.Where(r => r.Count > 2)) tube.Add(new CombineInstance { mesh = Tube(path), transform = Matrix4x4.identity });
            var rootMesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            rootMesh.CombineMeshes(tube.ToArray(), true, true);
            foreach (var c in tube) UnityEngine.Object.DestroyImmediate(c.mesh);
            rootMesh = SaveMesh(rootMesh, "Mesh_ColourRoots");
            var rootGo = Place(root, "Colour_Roots", rootMesh, new[] { rootMat }, Vector3.zero, Quaternion.identity, Vector3.one);
            rootGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Log("roots: " + roots.Count + " paths, " + rootMesh.vertexCount + " verts");

            // --- a low moss cushion around the stone itself
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2 + R(-0.2f, 0.2f), r = R(0.8f, 1.2f);
                if (Ground(M, a, r, out var h) && !NearItem(h.point)) { Moss(root, moss, mossMat, h, R(0.2f, 0.34f)); count++; }
            }

            // --- growth along the roots: moss and mushrooms on floors, lichen beside them on walls,
            // moss curtains where a root climbs over the pool edge, small lights at the tips that reach the walls.
            int curtains = 0, lights = 0;
            Color[] tipColours = { new Color(0.75f, 0.35f, 1f), new Color(1f, 0.4f, 0.85f), new Color(0.35f, 0.85f, 1f) };
            foreach (var path in roots)
            {
                for (int k = 2; k < path.Count; k++)
                {
                    var (p, n, edge) = path[k];
                    if (NearItem(p)) continue;
                    float fromStone = (p - M).magnitude;
                    float near = Mathf.Clamp01(1f - fromStone / 10f);
                    var side = Vector3.Cross(n, (path[k].p - path[k - 1].p).normalized).normalized * (rng.NextDouble() < 0.5 ? 1 : -1);
                    bool onFloor = n.y > 0.6f;
                    if (edge && hangMat && curtains < 0)   // no hanging moss cards: they read as floating rags
                    {
                        var wallN = path[k - 1].n; wallN.y = 0;
                        if (wallN.sqrMagnitude > 0.1f)
                        {
                            wallN.Normalize();
                            var top = new Vector3(p.x, -0.02f, p.z) + wallN * 0.04f;
                            for (int c = 0; c < 2; c++)
                            {
                                var off = Vector3.Cross(Vector3.up, wallN) * R(-0.5f, 0.5f);
                                var go = Place(root, "MossCurtain", card, new[] { hangMat }, top + off,
                                    Quaternion.LookRotation(-wallN, Vector3.up), new Vector3(R(0.4f, 0.75f), R(0.5f, 1.05f), 1));
                                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                                curtains++; count++;
                            }
                        }
                    }
                    if (onFloor && p.y < -0.4f)   // only on the basin floor, never on the deck
                    {
                        if (rng.NextDouble() < 0.18 + 0.3 * near && Cast(p + side * R(0.12f, 0.3f) + n * 0.4f, -n, 0.8f, out var h))
                        { Moss(root, moss, mossMat, h, Mathf.Lerp(0.1f, 0.24f, near) * R(0.7f, 1.2f)); count++; }
                        if (rng.NextDouble() < 0.03 + 0.08 * near)
                        {
                            int nCluster = rng.Next(1, 4);
                            for (int c = 0; c < nCluster; c++)
                            {
                                if (!Cast(p + side * R(0.1f, 0.28f) + (path[k].p - path[k - 1].p).normalized * R(-0.12f, 0.12f) + n * 0.4f, -n, 0.8f, out var hm)) continue;
                                float sz = Mathf.Lerp(0.07f, 0.2f, near) * R(0.6f, 1.2f);
                                Place(root, "Mushroom", shroom[rng.Next(shroom.Length)], new[] { stemMat, rng.NextDouble() < 0.7 ? capMat : capMatB }, hm.point,
                                    Quaternion.FromToRotation(Vector3.up, hm.normal) * Quaternion.Euler(R(-8, 8), R(0, 360), R(-8, 8)), Vector3.one * sz);
                                count++;
                            }
                        }
                    }
                    else if (!onFloor && p.y < -0.2f && lichens.Length > 0 && rng.NextDouble() < 0.4 && Cast(p + side * R(0.12f, 0.35f) + n * 0.3f, -n, 0.6f, out var hw))
                    {
                        Patch(root, lichenDiscs[rng.Next(4)], lichens[rng.Next(lichens.Length)], hw, R(0.18f, 0.45f), false);
                        count++;
                    }
                }
                // Tip light where a root has climbed a hall wall (above the deck).
                var tip = path[path.Count - 1];
                if (lights < 0 && tip.p.y > 0.8f && tip.n.y < 0.5f)   // roots no longer reach the hall walls
                {
                    var tl = new GameObject("Colour_RootLight").AddComponent<Light>();
                    tl.transform.SetParent(root, false); tl.transform.position = tip.p + tip.n * 0.4f;
                    tl.type = LightType.Point; tl.color = tipColours[lights % 3]; tl.intensity = 1.1f; tl.range = 3.2f; tl.shadows = LightShadows.None;
                    lights++;
                }
            }

            // --- a small cool light on the items lying on the basin floor, so they read against the purple
            foreach (var t in SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                         .Where(t => (t.name.StartsWith("Item_") || t.name.StartsWith("Lost_")) && t.position.y < -0.6f).ToList())
            {
                foreach (var old in t.GetComponentsInChildren<Light>(true).Where(l => l.name == "Colour_ItemLight").ToList()) UnityEngine.Object.DestroyImmediate(old.gameObject);
                var il = new GameObject("Colour_ItemLight").AddComponent<Light>();
                il.transform.SetParent(t, false); il.transform.localPosition = Vector3.zero; il.transform.position = t.position + Vector3.up * 0.55f;
                il.type = LightType.Point; il.color = new Color(0.85f, 0.95f, 1f); il.intensity = 0.9f; il.range = 1.8f; il.shadows = LightShadows.None;
                Log("item light on " + t.name);
            }

            // --- hide the old, unrelated decay decals (white branching stains, random mould) in this room only;
            // keep the waterline ring, streaks and puddle.
            var hidden = SaveMaterial("Mat_HiddenDecal", () =>
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", 1f); m.EnableKeyword("_ALPHATEST_ON"); m.SetColor("_BaseColor", new Color(0, 0, 0, 0)); return m;
            });
            foreach (var r in root.parent == null ? SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)) : Enumerable.Empty<MeshRenderer>())
            {
                if (r.name != "Decals_Decay") continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] && (mats[i].name.Contains("StainFlora") || mats[i].name.Contains("Mold") || mats[i].name.Contains("LatticeCrust"))) mats[i] = hidden;
                r.sharedMaterials = mats;
            }

            // --- the trees outside the windows: dark backlit silhouettes instead of pale cut-outs
            foreach (var r in SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)).Where(r => r.name == "Exterior_Silhouettes"))
            {
                var src = r.sharedMaterial;
                if (!src) continue;
                var dark = SaveMaterial("Mat_L2_WindowSilhouettes_Dark", () =>
                {
                    var m = new Material(src);
                    m.SetColor("_BaseColor", new Color(0.13f, 0.15f, 0.2f, 1));
                    m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black);
                    m.SetFloat("_Smoothness", 0); return m;
                });
                r.sharedMaterial = dark;
            }
            // --- steamed-up, frosted windows: the outside becomes soft shapes and light, not cut-outs
            foreach (var r in SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)).Where(r => r.name == "Arch_WindowGlass"))
            {
                var src = r.sharedMaterial;
                if (!src) continue;
                var frosted = SaveMaterial("Mat_L2_WindowGlass_Frosted", () =>
                {
                    var m = new Material(src);
                    m.SetColor("_BaseColor", new Color(0.8f, 0.82f, 0.9f, 0.78f));
                    m.SetFloat("_Smoothness", 0.3f);
                    return m;
                });
                r.sharedMaterial = frosted;
            }
            Log("tip lights: " + lights + ", curtains: " + curtains);
            Log("meteorite at " + M + ", placed " + count + " pieces");
        }

        static bool Down(Vector3 from, float dist, out RaycastHit hit)
        {
            foreach (var h in Physics.RaycastAll(from, Vector3.down, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (h.collider.attachedRigidbody || h.collider.name.StartsWith("Colour_") || h.collider.name.StartsWith("Nav_")) continue;
                hit = h;
                return h.normal.y > 0.65f && h.point.y < 0.2f;   // floor, ramp or deck; not chair seats or cabinet tops
            }
            hit = default;
            return false;
        }

        static bool Ground(Vector3 centre, float angle, float radius, out RaycastHit hit)
        {
            var p = centre + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
            return Down(new Vector3(p.x, 3f, p.z), 6f, out hit);
        }

        static void Moss(Transform root, Mesh[] meshes, Material mat, RaycastHit h, float size)
        {
            if (!mat) return;
            Place(root, "MossClump", meshes[rng.Next(meshes.Length)], new[] { mat }, h.point + h.normal * -0.02f,
                Quaternion.FromToRotation(Vector3.up, h.normal) * Quaternion.Euler(0, R(0, 360), 0),
                new Vector3(size * R(0.9f, 1.6f), size * R(0.22f, 0.42f), size * R(0.9f, 1.6f)));
        }

        static void Patch(Transform root, Mesh disc, Material mat, RaycastHit h, float size, bool mould)
        {
            var go = Place(root, mould ? "Mould" : "Lichen", disc, new[] { mat }, h.point + h.normal * 0.012f,
                Quaternion.LookRotation(h.normal) * Quaternion.Euler(0, 0, R(0, 360)), new Vector3(size, size, 1));
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static GameObject Place(Transform root, string name, Mesh mesh, Material[] mats, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        static Material Find(string name, string folderHint)
        {
            var guids = AssetDatabase.FindAssets(name + " t:Material", new[] { "Assets/TMUC" });
            var paths = guids.Select(AssetDatabase.GUIDToAssetPath).Where(p => Path.GetFileNameWithoutExtension(p).StartsWith(name))
                .Where(p => { var m = AssetDatabase.LoadAssetAtPath<Material>(p); return m && (!m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap")); }).ToList();
            var best = paths.FirstOrDefault(p => folderHint != null && p.Contains(folderHint)) ?? paths.FirstOrDefault();
            return best != null ? AssetDatabase.LoadAssetAtPath<Material>(best) : null;
        }

        static Material SaveMaterial(string name, Func<Material> make)
        {
            string path = Folder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            m = make(); m.name = name; m.enableInstancing = true;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = Folder + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            mesh.name = name;
            mesh.RecalculateBounds();
            if (existing) { existing.Clear(); EditorUtility.CopySerialized(mesh, existing); UnityEngine.Object.DestroyImmediate(mesh); return existing; }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // ------------------------------------------------------------------ roots

        static bool Cast(Vector3 from, Vector3 dir, float dist, out RaycastHit hit)
        {
            foreach (var h in Physics.RaycastAll(from, dir, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (h.collider.attachedRigidbody || h.collider.name.StartsWith("Colour_") || h.collider.name.StartsWith("Nav_")) continue;
                hit = h; return true;
            }
            hit = default; return false;
        }

        /// <summary>Walks a root over the surfaces: follows floors, climbs walls it runs into, wraps over edges.</summary>
        static void Crawl(Vector3 p, Vector3 n, Vector3 d, float length, float radius, List<List<(Vector3 p, Vector3 n, bool edge)>> into, int depth)
        {
            const float step = 0.22f;
            var path = new List<(Vector3, Vector3, bool)> { (p, n, false) };
            into.Add(path);
            float travelled = 0, seed = R(0, 100);
            d = Vector3.ProjectOnPlane(d, n).normalized;
            while (travelled < length && path.Count < 160)
            {
                // Wander gently around the surface normal; on walls, keep heading upward.
                float wander = path.Any(x => x.Item3) && n.y > 0.6f ? 30f : 70f;   // after climbing out of the pool, head for the walls
                d = Quaternion.AngleAxis((Mathf.PerlinNoise(seed, travelled * 0.7f) - 0.5f) * wander, n) * d;
                if (n.y < 0.5f) d = Vector3.Slerp(d, Vector3.ProjectOnPlane(Vector3.up, n).normalized, 0.25f);
                d = Vector3.ProjectOnPlane(d, n).normalized;
                foreach (var it in items)
                {
                    var away = Vector3.ProjectOnPlane(p - it, n); away.y = n.y > 0.6f ? 0 : away.y;
                    if (away.sqrMagnitude < 1.3f * 1.3f && away.sqrMagnitude > 1e-4f) d = Vector3.Slerp(d, away.normalized, 0.6f).normalized;
                }
                bool edge = false;
                if (Cast(p + n * 0.04f, d, step, out var wall) && Vector3.Angle(wall.normal, n) > 40f)
                {
                    // Ran into a wall: climb it.
                    p = wall.point; n = wall.normal;
                    d = Vector3.ProjectOnPlane(Vector3.up, n).normalized;
                }
                else
                {
                    var q = p + d * step;
                    if (Cast(q + n * 0.25f, -n, 0.6f, out var on)) { p = on.point; n = on.normal; }
                    else if (Cast(q - n * 0.15f, -d, step * 1.5f, out var over))
                    {
                        // Wrapped over an edge (e.g. the pool coping onto the deck).
                        var oldN = n; p = over.point; n = over.normal; d = -oldN; edge = true;
                    }
                    else break;
                }
                if (p.y > -0.15f || edge) break;                                   // stop at the coping: never over the edge
                if ((p - path[path.Count - 1].Item1).magnitude > step * 2.2f) break; // a jump would draw a floating ribbon
                path.Add((p, n, edge));
                travelled += step;
                if (depth < 2 && rng.NextDouble() < 0.07)
                {
                    var bd = Quaternion.AngleAxis(R(35, 70) * (rng.NextDouble() < 0.5 ? 1 : -1), n) * d;
                    Crawl(p, n, bd, (length - travelled) * R(0.3f, 0.6f), radius * 0.6f, into, depth + 1);
                }
            }
            rootRadius[path] = radius;
        }

        static readonly Dictionary<object, float> rootRadius = new Dictionary<object, float>();

        static Mesh Tube(List<(Vector3 p, Vector3 n, bool edge)> path)
        {
            float r0 = rootRadius.TryGetValue(path, out var rr) ? rr : 0.1f;
            const int sides = 7;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i < path.Count; i++)
            {
                var a = path[Mathf.Max(i - 1, 0)].p; var b = path[Mathf.Min(i + 1, path.Count - 1)].p;
                var T = (b - a).sqrMagnitude > 1e-6f ? (b - a).normalized : Vector3.forward;
                var N = Vector3.ProjectOnPlane(path[i].n, T).normalized; if (N.sqrMagnitude < 0.5f) N = Vector3.up;
                var B = Vector3.Cross(T, N);
                float k = i / (float)(path.Count - 1);
                float r = r0 * Mathf.Pow(1 - k, 0.8f) + 0.01f;
                var c = path[i].p + path[i].n * r * 0.6f;
                for (int s = 0; s <= sides; s++)
                {
                    float ang = s / (float)sides * Mathf.PI * 2;
                    v.Add(c + (N * Mathf.Cos(ang) + B * Mathf.Sin(ang)) * r * (1 + 0.15f * Mathf.Sin(i * 1.7f + s)));
                    uv.Add(new Vector2(s / (float)sides, k * 4));
                }
            }
            for (int i = 0; i < path.Count - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int a = i * (sides + 1) + s, b = a + sides + 1;
                t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals();
            return m;
        }

        // ------------------------------------------------------------------ meshes

        static float N3(Vector3 p, float seed)
        {
            return (Mathf.PerlinNoise(p.x + seed, p.y + p.z * 0.7f) + Mathf.PerlinNoise(p.y + p.z + seed * 1.7f, p.x * 0.8f + 3.1f) +
                    Mathf.PerlinNoise(p.z + p.x * 0.6f + seed * 0.3f, p.y + 9.2f)) / 3f;
        }

        static Mesh Sphere(int lon, int lat, float latEnd, Func<Vector3, Vector3> shape, float uvScale)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int j = 0; j <= lat; j++)
            {
                float phi = Mathf.Lerp(0, latEnd, j / (float)lat);          // 0 = top
                for (int i = 0; i <= lon; i++)
                {
                    float th = i / (float)lon * Mathf.PI * 2;
                    var d = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th));
                    v.Add(shape(d)); uv.Add(new Vector2(i / (float)lon, j / (float)lat) * uvScale);
                }
            }
            for (int j = 0; j < lat; j++)
            for (int i = 0; i < lon; i++)
            {
                int a = j * (lon + 1) + i, b = a + lon + 1;
                tri.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
            var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            // Close the seam for smooth normals: weld by position before recalculating.
            m.RecalculateNormals(); m.RecalculateTangents();
            return m;
        }

        static Mesh RockMesh() => Sphere(28, 18, Mathf.PI, d =>
        {
            float n = N3(d * 2.2f, 3f) * 0.55f + N3(d * 5f, 11f) * 0.25f;
            float facet = Mathf.Round(N3(d * 1.3f, 7f) * 4f) / 4f * 0.18f;   // a few broken flat faces
            return d * (0.75f + n * 0.6f + facet);
        }, 1f);

        static Mesh MossMesh(int variant) => Sphere(14, 6, Mathf.PI * 0.62f, d =>
        {
            float n = N3(d * 3f, variant * 5f) * 0.5f + N3(d * 7f, variant * 9f + 2f) * 0.2f;
            var p = d * (0.8f + n);
            p.y = Mathf.Max(p.y, -0.15f) * 0.9f;
            return p;
        }, 2f);

        static Mesh MushroomMesh(int variant)
        {
            // Submesh 0: stem (cylinder). Submesh 1: cap (dome + flat underside).
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var stem = new List<int>(); var cap = new List<int>();
            int sides = 8; float sr = variant == 0 ? 0.09f : 0.06f, sh = variant == 0 ? 0.55f : 0.8f;
            for (int j = 0; j <= 1; j++) for (int i = 0; i <= sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2, bend = j * (variant == 0 ? 0.04f : 0.1f);
                v.Add(new Vector3(Mathf.Cos(a) * sr * (j == 0 ? 1.3f : 1f) + bend, j * sh, Mathf.Sin(a) * sr * (j == 0 ? 1.3f : 1f)));
                uv.Add(new Vector2(i / (float)sides, j));
            }
            for (int i = 0; i < sides; i++) { int a = i, b = i + sides + 1; stem.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); }
            int baseIdx = v.Count; int lat = 4; float cr = variant == 0 ? 0.42f : 0.3f, ch = variant == 0 ? 0.22f : 0.26f;
            Vector3 top = new Vector3(variant == 0 ? 0.04f : 0.1f, sh, 0);
            for (int j = 0; j <= lat; j++) for (int i = 0; i <= sides * 2; i++)
            {
                float phi = j / (float)lat * Mathf.PI * 0.5f, a = i / (float)(sides * 2) * Mathf.PI * 2;
                v.Add(top + new Vector3(Mathf.Sin(phi) * Mathf.Cos(a) * cr, Mathf.Cos(phi) * ch - 0.02f, Mathf.Sin(phi) * Mathf.Sin(a) * cr));
                uv.Add(new Vector2(i / (float)(sides * 2), j / (float)lat));
            }
            int row = sides * 2 + 1;
            for (int j = 0; j < lat; j++) for (int i = 0; i < sides * 2; i++)
            { int a = baseIdx + j * row + i, b = a + row; cap.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b }); }
            int centre = v.Count; v.Add(top + Vector3.down * 0.03f); uv.Add(new Vector2(0.5f, 1));
            int rim = baseIdx + lat * row;
            for (int i = 0; i < sides * 2; i++) cap.AddRange(new[] { centre, rim + i + 1, rim + i });
            var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.subMeshCount = 2;
            m.SetTriangles(stem, 0); m.SetTriangles(cap, 1);
            m.RecalculateNormals(); m.RecalculateTangents();
            return m;
        }

        static Mesh DiscMesh(int cell)
        {
            float su = cell < 0 ? 1f : 0.5f, ou = cell < 0 ? 0f : (cell % 2) * 0.5f, ov = cell < 0 ? 0f : (cell / 2) * 0.5f;
            // Unit disc in XY facing +Z (radius 0.5), UV 0..1 so a lichen island / mould spot fills it.
            var v = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { new Vector2(ou + 0.5f * su, ov + 0.5f * su) }; var t = new List<int>();
            int n = 12;
            for (int i = 0; i <= n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2;
                v.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 0.5f);
                uv.Add(new Vector2(ou + (0.5f + Mathf.Cos(a) * 0.5f) * su, ov + (0.5f + Mathf.Sin(a) * 0.5f) * su));
            }
            for (int i = 1; i <= n; i++) t.AddRange(new[] { 0, i, i + 1 });
            var m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.SetNormals(Enumerable.Repeat(Vector3.forward, v.Count).ToList()); m.RecalculateTangents();
            return m;
        }

        static Mesh CardMesh()
        {
            // 1 m wide, hangs 1 m down from its pivot (top edge), facing -Z toward the viewer.
            var m = new Mesh();
            m.SetVertices(new List<Vector3> { new Vector3(-0.5f, 0, 0), new Vector3(0.5f, 0, 0), new Vector3(-0.5f, -1, 0), new Vector3(0.5f, -1, 0) });
            m.SetUVs(0, new List<Vector2> { new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 0), new Vector2(1, 0) });
            m.SetTriangles(new[] { 0, 1, 2, 1, 3, 2 }, 0);
            m.SetNormals(Enumerable.Repeat(Vector3.back, 4).ToList()); m.RecalculateTangents();
            return m;
        }
    }
}
