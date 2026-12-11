using System;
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
    /// Level 1: puts the GogglesVision component on Lost_Goggles_Child and adds a hidden after-image of the L2 stone
    /// and roots (copied from PoolHall_L2, same coordinates; the building is shared) that only the goggles reveal.
    /// Build L2 first (TMUC > Colour Out of Space > Build L2 meteorite and growth). L1 is backed up first.
    /// Menu: TMUC > Colour Out of Space > Build L1 goggles vision. Also runs on TMUC_ColourChecks/vision.request.
    /// </summary>
    [InitializeOnLoad]
    public static class GogglesVisionBuilder
    {
        const string Report = "TMUC_ColourChecks";
        const string L1 = "Assets/TMUC/Scenes/PoolHall_L1.unity";
        const string L2 = "Assets/TMUC/Scenes/PoolHall_L2.unity";
        const string RootName = "Colour_Vision";

        static GogglesVisionBuilder() { EditorApplication.update += Tick; }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            string request = Report + "/vision.request";
            if (!File.Exists(request)) return;
            File.Delete(request);
            try { Build(); }
            catch (Exception e) { File.AppendAllText(Report + "/vision.txt", "FAIL " + e + "\n"); Debug.LogException(e); }
        }

        [MenuItem("TMUC/Colour Out of Space/Build L1 goggles vision")]
        static void Menu() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build(); }

        static void Log(string s) { Directory.CreateDirectory(Report); File.AppendAllText(Report + "/vision.txt", s + "\n"); Debug.Log("[TMUC VISION] " + s); }

        public static void Build()
        {
            Directory.CreateDirectory(Report);
            File.WriteAllText(Report + "/vision.txt", "L1 goggles vision " + DateTime.Now + "\n");
            string previous = SceneManager.GetActiveScene().path;

            // Read the stone and roots from L2.
            EditorSceneManager.OpenScene(L2, OpenSceneMode.Single);
            var meteor = GameObject.Find(ColourInfestationBuilder.MeteorName);
            var rootsGo = GameObject.Find("Colour_Roots");
            if (!meteor || !rootsGo) throw new Exception("Build the L2 meteorite and growth first");
            var mMesh = meteor.GetComponent<MeshFilter>().sharedMesh;
            var mPos = meteor.transform.position; var mRot = meteor.transform.rotation; var mScale = meteor.transform.lossyScale;
            var rMesh = rootsGo.GetComponent<MeshFilter>().sharedMesh;

            string backup = "TMUC_ColourBackups/" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_vision";
            Directory.CreateDirectory(backup);
            File.Copy(L1, backup + "/PoolHall_L1.unity", true);
            var scene = EditorSceneManager.OpenScene(L1, OpenSceneMode.Single);

            var shader = Shader.Find("TMUC/VisionGhost");
            if (!shader) throw new Exception("TMUC/VisionGhost shader missing");
            string matPath = "Assets/TMUC/Environment/ColourInfestation/Mat_VisionGhost.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(shader) { name = "Mat_VisionGhost" }; AssetDatabase.CreateAsset(mat, matPath); }

            var old = GameObject.Find(RootName); if (old) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            void Ghost(string name, Mesh mesh, Vector3 pos, Quaternion rot, Vector3 scale)
            {
                var go = new GameObject(name); go.transform.SetParent(root.transform, false);
                go.transform.SetPositionAndRotation(pos, rot); go.transform.localScale = scale;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            }
            Ghost("Vision Stone", mMesh, mPos, mRot, mScale);
            Ghost("Vision Roots", rMesh, Vector3.zero, Quaternion.identity, Vector3.one);
            root.SetActive(false);

            var goggles = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Lost_Goggles_Child");
            if (!goggles) throw new Exception("Lost_Goggles_Child not found in L1");
            var vision = goggles.GetComponent<GogglesVision>();
            if (!vision) vision = goggles.gameObject.AddComponent<GogglesVision>();
            vision.ghosts = root.transform;
            vision.hum = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/TMUC/Audio/A_LightHum_Loop.wav");
            EditorUtility.SetDirty(vision);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Log("vision on " + goggles.name + ", stone at " + mPos + ", backup " + backup);

            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                root.SetActive(true);
                Shader.SetGlobalFloat("_TMUC_Vision", 1f); Shader.SetGlobalFloat("_TMUC_WaterColour", 1f);
                Capture("L1_GogglesVision_Preview", new Vector3(4.6f, 1.6f, -10.5f), mPos);
                Shader.SetGlobalFloat("_TMUC_Vision", 0f); Shader.SetGlobalFloat("_TMUC_WaterColour", 0f);
                root.SetActive(false);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Log("DONE");
            if (!string.IsNullOrEmpty(previous) && previous != L1 && File.Exists(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        }

        static void Capture(string name, Vector3 eye, Vector3 target)
        {
            var go = new GameObject("Vision Capture") { hideFlags = HideFlags.HideAndDontSave };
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
        }
    }
}
