using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TMUC
{
    public static class DoorwayConnectionBuilder
    {
        const string Scenes = "Assets/TMUC/Scenes/";
        const string Previews = "Assets/TMUC/Prefabs/DoorwayViews/";
        const string SettingsPath = "Assets/TMUC/Resources/TMUCLevelFlow.asset";
        static readonly string[] Names = {"Corridor_00_Intro", "PoolHall_L1", "Corridor_01_Clean", "PoolHall_L2", "Corridor_02_Damp", "PoolHall_L3", "Corridor_03_Overgrown", "Ending_Closed", "Ending_Bloom"};
        static readonly string[] Next = {"PoolHall_L1", "Corridor_01_Clean", "PoolHall_L2", "Corridor_02_Damp", "PoolHall_L3", "Corridor_03_Overgrown", "Ending_Closed", "", ""};

        [MenuItem("TMUC/Connections/Enable Connectivity Test (Unlock All Doors)")]
        public static void EnableTest() { SetTest(true); }
        [MenuItem("TMUC/Connections/Restore Puzzle Mode")]
        public static void RestorePuzzle() { SetTest(false); }
        static void SetTest(bool value)
        {
            Directory.CreateDirectory("Assets/TMUC/Resources");
            var settings = AssetDatabase.LoadAssetAtPath<LevelFlowSettings>(SettingsPath);
            if (!settings) { settings = ScriptableObject.CreateInstance<LevelFlowSettings>(); AssetDatabase.CreateAsset(settings, SettingsPath); }
            settings.bypassTasks = value;
            EditorUtility.SetDirty(settings); AssetDatabase.SaveAssets();
            Debug.Log("[TMUC FLOW] " + (value ? "Connectivity test ON: doors and exits unlocked." : "Puzzle mode ON: task requirements restored. Restart Play to reset doors."));
        }

        [MenuItem("TMUC/Connections/Build Doorway Connections")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string original = SceneManager.GetActiveScene().path;
            Directory.CreateDirectory(Previews);
            Directory.CreateDirectory("TMUC_DoorwayChecks");
            try
            {
                // Pass one builds render/collision-only copies, so previews never start another XR rig or task controller.
                foreach (string name in Names.Skip(1)) BuildPreview(name);
                for (int i = 0; i < Names.Length; i++) PatchScene(Names[i], Next[i]);
                EnableTest();
                AssetDatabase.SaveAssets();
                EditorSceneManager.OpenScene(string.IsNullOrEmpty(original) ? Scenes + Names[0] + ".unity" : original);
                File.WriteAllText("TMUC_DoorwayChecks/result.txt", "PASS: 7 doorway connections, 8 destination previews, both ending branches. All scenes saved. Connectivity testing enabled.");
                Debug.Log("[TMUC FLOW] CONNECTIONS BUILT: all 7 exits now show the real next environment before crossing the threshold.");
            }
            catch (Exception e) { File.WriteAllText("TMUC_DoorwayChecks/error.txt", e.ToString()); Debug.LogException(e); throw; }
        }

        public static void RefreshEndingPreviews()
        {
            var original=SceneManager.GetActiveScene().path;
            BuildPreview("Ending_Closed");
            BuildPreview("Ending_Bloom");
            AssetDatabase.SaveAssets();
            if(!string.IsNullOrEmpty(original))EditorSceneManager.OpenScene(original);
        }

        public static void RefreshVegetationPreviews()
        {
            var original = SceneManager.GetActiveScene().path;
            BuildPreview("PoolHall_L3");
            BuildPreview("Ending_Bloom");
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(original)) EditorSceneManager.OpenScene(original);
        }

        static void BuildPreview(string name)
        {
            var scene = EditorSceneManager.OpenScene(Scenes + name + ".unity");
            var root = new GameObject("Doorway View - " + name);
            var renderers = scene.GetRootGameObjects().Where(g => g != root && !g.name.StartsWith("Doorway "))
                .SelectMany(g => g.GetComponentsInChildren<MeshRenderer>()).Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
            int count = 0;
            foreach (var renderer in renderers)
            {
                if (renderer.name == "Door_Entrance" || renderer.name == "Lot_Door" || renderer.GetComponentInParent<Camera>()) continue;
                if (renderer.transform.GetComponentsInParent<Transform>().Any(t => t.name.StartsWith("Doorway ") || t.name.StartsWith("XR Origin"))) continue;
                var source = renderer.GetComponent<MeshFilter>();
                if (!source || !source.sharedMesh) continue;
                var go = new GameObject(renderer.name);
                go.transform.SetParent(root.transform, false);
                go.transform.SetPositionAndRotation(renderer.transform.position, renderer.transform.rotation);
                go.transform.localScale = renderer.transform.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                var copy = go.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                copy.shadowCastingMode = renderer.shadowCastingMode;
                copy.receiveShadows = renderer.receiveShadows;
                var collider = renderer.GetComponent<MeshCollider>();
                if (collider && collider.enabled && !collider.isTrigger)
                    go.AddComponent<MeshCollider>().sharedMesh = collider.sharedMesh;
                count++;
            }
            foreach (var light in scene.GetRootGameObjects().Where(g => g != root && !g.name.StartsWith("Doorway ")).SelectMany(g => g.GetComponentsInChildren<Light>()).Where(l => l.type == LightType.Point && l.enabled))
            {
                var go = new GameObject("Preview Light"); go.transform.SetParent(root.transform, false); go.transform.position = light.transform.position;
                var copy = go.AddComponent<Light>(); copy.type = LightType.Point; copy.color = light.color; copy.intensity = light.intensity; copy.range = light.range; copy.shadows = LightShadows.None;
            }
            if (count < 10) throw new Exception("Incomplete preview: " + name);
            PrefabUtility.SaveAsPrefabAsset(root, Previews + name + ".prefab");
            Object.DestroyImmediate(root);
            Debug.Log("[TMUC FLOW] Preview " + name + ": " + count + " renderers");
        }

        static Vector3 Entry(string name) => name.StartsWith("PoolHall") ? new Vector3(4.8f, 0, 0) : Vector3.zero;

        static void PatchScene(string name, string next)
        {
            var scene = EditorSceneManager.OpenScene(Scenes + name + ".unity");
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name.StartsWith("Doorway ")).ToArray()) Object.DestroyImmediate(old);
            var runtime = Object.FindAnyObjectByType<AdditionalLevelRuntime>();
            if (!runtime) runtime = new GameObject("Level Flow").AddComponent<AdditionalLevelRuntime>();
            runtime.nextScene = next; runtime.hasExit = !string.IsNullOrEmpty(next);
            runtime.chooseEnding = name == "Corridor_03_Overgrown";
            runtime.tasks = Object.FindAnyObjectByType<ShiftTasks>();
            runtime.connectedDoorway = runtime.hasExit;
            bool pool = name.StartsWith("PoolHall");
            if (runtime.hasExit)
            {
                runtime.threshold = pool ? new Vector3(4.8f, 0, -24.2f) : new Vector3(-7.3f, 0, -5.9f);
                runtime.exitForward = pool ? Vector3.back : Vector3.left;
                runtime.nextPreview = Attach(next, runtime);
                runtime.alternatePreview = runtime.chooseEnding ? Attach("Ending_Bloom", runtime) : null;
                if (runtime.alternatePreview) runtime.alternatePreview.gameObject.SetActive(false);
                // Continuous floor across the two meshes' wall-thickness gap.
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Doorway Threshold";
                floor.transform.position = runtime.threshold + Vector3.down * 0.06f;
                floor.transform.rotation = Quaternion.LookRotation(runtime.exitForward);
                floor.transform.localScale = new Vector3(1.18f, 0.12f, 0.7f);
                floor.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/TMUC/Materials/Level1/MAT_Tile_Deck.mat") ?? runtime.nextPreview.GetComponentInChildren<Renderer>().sharedMaterial;
                RenderDoorCheck(runtime, name, false);
                if (runtime.alternatePreview) RenderDoorCheck(runtime, name + "_Bloom", true);
            }
            // Close the door behind the player after the coordinate-preserving hand-off.
            if (name.StartsWith("Corridor") && name != "Corridor_00_Intro")
            {
                var rear = GameObject.CreatePrimitive(PrimitiveType.Cube); rear.name = "Doorway Arrival Closure";
                rear.transform.position = new Vector3(0, 1.1f, 0.08f); rear.transform.localScale = new Vector3(1.2f, 2.2f, 0.08f);
                rear.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/TMUC/Materials/Level1/MAT_Door_Grey.mat");
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Could not save " + name);
        }

        static Transform Attach(string name, AdditionalLevelRuntime runtime)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Previews + name + ".prefab");
            if (!prefab) throw new Exception("Missing destination preview: " + name);
            var view = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            view.name = "Doorway " + name;
            Quaternion rotation = Quaternion.FromToRotation(Vector3.back, runtime.exitForward);
            view.transform.SetPositionAndRotation(runtime.threshold - rotation * Entry(name), rotation);
            if (Vector3.Distance(view.transform.TransformPoint(Entry(name)), runtime.threshold) > 0.001f) throw new Exception("Door alignment failed");
            return view.transform;
        }

        static void RenderDoorCheck(AdditionalLevelRuntime runtime, string filename, bool alternate)
        {
            runtime.nextPreview.gameObject.SetActive(!alternate);
            if(runtime.alternatePreview) runtime.alternatePreview.gameObject.SetActive(alternate);
            var doors = Object.FindObjectsByType<DoorSwing>();
            var states = doors.Select(d => d.gameObject.activeSelf).ToArray();
            foreach (var door in doors) door.gameObject.SetActive(false);
            var go = new GameObject("Door check camera"); var cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(runtime.threshold - runtime.exitForward * 1.0f + Vector3.up * 1.6f, Quaternion.LookRotation(runtime.exitForward));
            cam.stereoTargetEye = StereoTargetEyeMask.None; cam.nearClipPlane = 0.03f; cam.fieldOfView = 65;
            var rt = new RenderTexture(960, 600, 24); var old = RenderTexture.active;
            cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
            var image = new Texture2D(960, 600, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, 960, 600), 0, 0); image.Apply();
            File.WriteAllBytes("TMUC_DoorwayChecks/" + filename + ".png", image.EncodeToPNG());
            RenderTexture.active = old; Object.DestroyImmediate(image); Object.DestroyImmediate(go); rt.Release(); Object.DestroyImmediate(rt);
            for(int i=0;i<doors.Length;i++) doors[i].gameObject.SetActive(states[i]);
            runtime.nextPreview.gameObject.SetActive(true);
            if(runtime.alternatePreview) runtime.alternatePreview.gameObject.SetActive(false);
        }
    }
}
