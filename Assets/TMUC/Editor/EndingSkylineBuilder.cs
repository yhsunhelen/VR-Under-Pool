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
    /// Makes the city around the two exterior endings read as a city: the existing grey boxes (Lot_DistantCity) get
    /// the TMUC/CityFacade material (floors, window grid, a few lit windows, height gradient), and a second, taller
    /// ring of towers further out adds depth behind them, half swallowed by the haze, with blinking roof beacons.
    /// Scenes are backed up to TMUC_ColourBackups first. Re-running replaces the previous skyline.
    /// Menu: TMUC > Colour Out of Space > Build ending skyline. Also runs on TMUC_ColourChecks/skyline.request.
    /// </summary>
    [InitializeOnLoad]
    public static class EndingSkylineBuilder
    {
        const string Folder = "Assets/TMUC/Environment/EndingSkyline";
        const string Report = "TMUC_ColourChecks";
        const string RootName = "Colour_FarSkyline";

        static EndingSkylineBuilder() { EditorApplication.update += Tick; }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            string request = Report + "/skyline.request";
            if (!File.Exists(request)) return;
            File.Delete(request);
            try { Build(); }
            catch (Exception e) { File.AppendAllText(Report + "/skyline.txt", "FAIL " + e + "\n"); Debug.LogException(e); }
        }

        [MenuItem("TMUC/Colour Out of Space/Build ending skyline")]
        static void Menu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(); }

        static void Log(string s) { Directory.CreateDirectory(Report); File.AppendAllText(Report + "/skyline.txt", s + "\n"); Debug.Log("[TMUC SKYLINE] " + s); }

        public static void Build()
        {
            Directory.CreateDirectory(Report); Directory.CreateDirectory(Folder);
            File.WriteAllText(Report + "/skyline.txt", "Ending skyline " + DateTime.Now + "\n");
            string previous = SceneManager.GetActiveScene().path;
            string backup = "TMUC_ColourBackups/" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_skyline";
            Directory.CreateDirectory(backup);
            var shader = Shader.Find("TMUC/CityFacade");
            if (!shader) throw new Exception("TMUC/CityFacade shader missing");

            foreach (var name in new[] { "Ending_Bloom", "Ending_Closed" })
            {
                string path = "Assets/TMUC/Scenes/" + name + ".unity";
                File.Copy(path, backup + "/" + name + ".unity", true);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                bool bloom = name == "Ending_Bloom";

                var mat = MaterialAsset("Mat_CityFacade_" + name, shader, m =>
                {
                    m.SetColor("_Wall", bloom ? new Color(0.40f, 0.37f, 0.45f) : new Color(0.37f, 0.40f, 0.44f));
                    m.SetColor("_WallTop", bloom ? new Color(0.66f, 0.57f, 0.68f) : new Color(0.56f, 0.59f, 0.63f));
                    m.SetColor("_Glass", bloom ? new Color(0.17f, 0.16f, 0.24f) : new Color(0.15f, 0.18f, 0.22f));
                    m.SetFloat("_LitFraction", bloom ? 0.1f : 0.05f);
                });
                var farMat = MaterialAsset("Mat_CityFacade_Far_" + name, shader, m =>
                {
                    m.SetColor("_Wall", bloom ? new Color(0.48f, 0.43f, 0.53f) : new Color(0.45f, 0.48f, 0.52f));
                    m.SetColor("_WallTop", bloom ? new Color(0.72f, 0.62f, 0.74f) : new Color(0.62f, 0.65f, 0.69f));
                    m.SetColor("_Glass", bloom ? new Color(0.24f, 0.22f, 0.3f) : new Color(0.22f, 0.25f, 0.29f));
                    m.SetFloat("_LitFraction", bloom ? 0.07f : 0.04f);
                    m.SetFloat("_FloorHeight", 3.8f); m.SetFloat("_BayWidth", 3.2f);
                });

                var city = GameObject.Find("Lot_DistantCity");
                Bounds near = new Bounds(Vector3.zero, Vector3.one * 120);
                if (city)
                {
                    var r = city.GetComponent<Renderer>();
                    r.sharedMaterials = r.sharedMaterials.Select(_ => mat).ToArray();
                    near = r.bounds;
                    Log(name + ": facade on Lot_DistantCity, bounds " + near.size);
                }
                else Log(name + ": Lot_DistantCity not found");

                var old = GameObject.Find(RootName); if (old) UnityEngine.Object.DestroyImmediate(old);
                var root = new GameObject(RootName);
                SceneManager.MoveGameObjectToScene(root, scene);
                var mesh = Towers(new Random(bloom ? 77 : 91), Mathf.Max(near.extents.x, near.extents.z) + 25f);
                mesh.name = "Mesh_FarSkyline_" + name;
                string meshPath = Folder + "/" + mesh.name + ".asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath)) AssetDatabase.DeleteAsset(meshPath);
                AssetDatabase.CreateAsset(mesh, meshPath);
                var go = new GameObject("Far towers"); go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = farMat; mr.shadowCastingMode = ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                {
                    Capture(name + "_Skyline_Front", new Vector3(0, 1.6f, -1), Quaternion.Euler(-2, 180, 0));
                    Capture(name + "_Skyline_Side", new Vector3(0, 1.6f, -10), Quaternion.Euler(-4, 90, 0));
                }
                Log(name + ": far towers " + mesh.vertexCount / 24 + " blocks");
            }
            AssetDatabase.SaveAssets();
            Log("Backup: " + backup);
            Log("DONE");
            if (!string.IsNullOrEmpty(previous) && File.Exists(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }

        static Material MaterialAsset(string name, Shader shader, Action<Material> setup)
        {
            string path = Folder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(shader) { name = name, enableInstancing = true }; AssetDatabase.CreateAsset(m, path); }
            m.shader = shader; setup(m); EditorUtility.SetDirty(m);
            return m;
        }

        // A ring of towers (some stepped) between inner and inner + 50 m.
        static Mesh Towers(Random rng, float inner)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            void Box(Vector3 c, Vector3 size, float yaw)
            {
                var q = Quaternion.Euler(0, yaw, 0);
                Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back, Vector3.up };
                foreach (var d in dirs)
                {
                    var up = d == Vector3.up ? Vector3.forward : Vector3.up;
                    var side = Vector3.Cross(up, d);
                    Vector3 half = size * 0.5f;
                    Vector3 centre = c + Vector3.Scale(d, half) + Vector3.up * half.y;
                    Vector3 a = Vector3.Scale(side, half), b = Vector3.Scale(up, half);
                    int i0 = v.Count;
                    foreach (var corner in new[] { -a - b, a - b, a + b, -a + b })
                    { v.Add(c + q * (centre - c + corner)); n.Add(q * d); }
                    t.AddRange(new[] { i0, i0 + 1, i0 + 2, i0, i0 + 2, i0 + 3 });
                }
            }
            int count = 46;
            for (int i = 0; i < count; i++)
            {
                float ang = i / (float)count * Mathf.PI * 2 + R(-0.04f, 0.04f);
                float rad = inner + R(0, 50);
                var c = new Vector3(Mathf.Cos(ang) * rad, -1f, Mathf.Sin(ang) * rad - 10f);
                float w = R(9, 20), d = R(9, 20), h = R(22, 70);
                float yaw = ang * Mathf.Rad2Deg + R(-8, 8);
                Box(c, new Vector3(w, h, d), yaw);
                if (rng.NextDouble() < 0.45) Box(c + Vector3.up * h, new Vector3(w * R(0.5f, 0.75f), R(6, 18), d * R(0.5f, 0.75f)), yaw);
            }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        static void Capture(string name, Vector3 eye, Quaternion rot)
        {
            var go = new GameObject("Skyline Capture") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(eye, rot);
            cam.fieldOfView = 70; cam.nearClipPlane = 0.05f; cam.farClipPlane = 1000;
            var rt = new RenderTexture(1280, 800, 24); rt.Create(); cam.targetTexture = rt;
            RenderPipeline.SubmitRenderRequest(cam, new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = rt });
            var active = RenderTexture.active; RenderTexture.active = rt;
            var img = new Texture2D(1280, 800, TextureFormat.RGB24, false); img.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); img.Apply();
            File.WriteAllBytes(Report + "/" + name + ".png", img.EncodeToPNG());
            RenderTexture.active = active; cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(img); rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
