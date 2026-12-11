using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// Adds a thin "ColourFilm" overlay child (same mesh, TMUC/ColourFilm material) to the opaque room surfaces near
    /// where the colour spreads, in every scene that has a film preset in <see cref="ColourOutOfSpace.Presets"/>.
    /// Baked in the Editor (not at runtime) because static batching replaces meshes at load.
    /// Scenes are backed up to TMUC_ColourBackups/ first. Safe to run again: old films are removed.
    /// Re-run after rebuilding a scene with the TMUC builders.
    /// Also runs when TMUC_ColourChecks/bake.request exists (written by automation), reporting to bake.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class ColourFilmBaker
    {
        const string MaterialPath = "Assets/TMUC/Materials/FX_ColourFilm.mat";
        const string Report = "TMUC_ColourChecks";

        static ColourFilmBaker() { EditorApplication.update += Tick; }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            string request = Report + "/bake.request";
            if (!File.Exists(request)) return;
            File.Delete(request);
            try { Bake(); }
            catch (Exception e) { Directory.CreateDirectory(Report); File.AppendAllText(Report + "/bake.txt", "FAIL " + e + "\n"); Debug.LogException(e); }
        }

        [MenuItem("TMUC/Colour Out of Space/Bake film into scenes")]
        static void BakeFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Bake();
        }

        [MenuItem("TMUC/Colour Out of Space/Remove film from scenes")]
        static void RemoveFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Bake(remove: true);
        }

        public static void Bake(bool remove = false)
        {
            Directory.CreateDirectory(Report);
            File.WriteAllText(Report + "/bake.txt", (remove ? "Colour film removal " : "Colour film bake ") + DateTime.Now + "\n");
            var material = FilmMaterial();
            string previous = SceneManager.GetActiveScene().path;
            string backup = "TMUC_ColourBackups/" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            Directory.CreateDirectory(backup);

            foreach (var pair in ColourOutOfSpace.Presets.Where(p => p.Value.film > 0))
            {
                string path = "Assets/TMUC/Scenes/" + pair.Key + ".unity";
                if (!File.Exists(path)) { Log("SKIP missing " + path); continue; }
                File.Copy(path, backup + "/" + pair.Key + ".unity", true);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int removed = 0, added = 0, tris = 0;
                foreach (var old in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t && t.name == ColourOutOfSpace.FilmName).ToList())
                { UnityEngine.Object.DestroyImmediate(old.gameObject); removed++; }

                if (!remove)
                {
                    var preset = pair.Value;
                    var source = ColourOutOfSpace.FindSource(scene, preset);
                    float reach = preset.radiusEnd + 3f;
                    var renderers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)).ToList();
                    foreach (var r in renderers)
                    {
                        if (!Eligible(r, source, reach)) continue;
                        var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                        var go = new GameObject(ColourOutOfSpace.FilmName);
                        go.transform.SetParent(r.transform, false);
                        go.layer = r.gameObject.layer;
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterials = Enumerable.Repeat(material, mesh.subMeshCount).ToArray();
                        mr.shadowCastingMode = ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                        mr.lightProbeUsage = LightProbeUsage.Off;
                        mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                        mr.staticShadowCaster = false;
                        // Only batch films whose surface never moves (doors swing).
                        bool staticParent = (GameObjectUtility.GetStaticEditorFlags(r.gameObject) & StaticEditorFlags.BatchingStatic) != 0;
                        GameObjectUtility.SetStaticEditorFlags(go, staticParent ? StaticEditorFlags.BatchingStatic : 0);
                        added++;
                        for (int i = 0; i < mesh.subMeshCount; i++) tris += (int)mesh.GetIndexCount(i) / 3;
                    }
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Log((remove ? "REMOVED " : "BAKED ") + pair.Key + ": removed " + removed + ", added " + added + " films, " + tris + " triangles");
            }
            if (!string.IsNullOrEmpty(previous) && File.Exists(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
            Log("Backups: " + backup);
            Log("DONE");
        }

        static bool Eligible(MeshRenderer r, Vector3 source, float reach)
        {
            if (r.name == ColourOutOfSpace.FilmName || !r.enabled || !r.gameObject.activeInHierarchy) return false;
            for (var t = r.transform; t; t = t.parent) if (t.name == ColourInfestationBuilder.RootName) return false;   // no film on the growth itself
            var mf = r.GetComponent<MeshFilter>();
            if (!mf || !mf.sharedMesh || mf.sharedMesh.vertexCount == 0) return false;
            if (r.GetComponentInParent<Rigidbody>() || r.GetComponentInParent<Canvas>() || r.GetComponentInParent<Camera>()) return false;
            var role = r.GetComponentInParent<TMUCRole>();
            if (role && (role.role.StartsWith("grab") || role.role.StartsWith("trigger") || role.role.StartsWith("water") || role.role.StartsWith("tether"))) return false;
            var mats = r.sharedMaterials;
            if (mats.Length == 0 || mats.Any(m => !m || !m.shader)) return false;
            // Opaque only: transparent, alpha-clipped cards (flowers, moss curtains) and text would show as rectangles.
            if (mats.Any(m => m.renderQueue >= 2450 || m.shader.name.Contains("Water") || m.shader.name.StartsWith("TMUC/Dream") || m.shader.name.Contains("Text"))) return false;
            if (mats.Any(m => m.IsKeywordEnabled("_ALPHATEST_ON"))) return false;
            var b = r.bounds;
            return (b.ClosestPoint(source) - source).magnitude <= reach;
        }

        static Material FilmMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (m) return m;
            var shader = Shader.Find("TMUC/ColourFilm");
            if (!shader) throw new Exception("TMUC/ColourFilm shader not found (Assets/TMUC/Resources/TMUC_ColourFilm.shader)");
            m = new Material(shader) { name = "FX_ColourFilm", enableInstancing = true };
            AssetDatabase.CreateAsset(m, MaterialPath);
            AssetDatabase.SaveAssets();
            return m;
        }

        static void Log(string line) { File.AppendAllText(Report + "/bake.txt", line + "\n"); Debug.Log("[TMUC COLOUR] " + line); }
    }
}
