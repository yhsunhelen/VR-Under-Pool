using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Video;

namespace TMUC.Recruitment.Editor
{
    public static class RecruitmentTVBuilder
    {
        const string Root = "Assets/TMUCRecruitment/";
        [MenuItem("TMUC/Recruitment/Create TV in Current Scene")]
        public static void Create()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Retro_Television.fbx");
            if (!model) { Debug.LogError("Copy the complete TMUCRecruitment folder into Assets first."); return; }
            var root = new GameObject("Recruitment Television");
            Undo.RegisterCreatedObjectUndo(root, "Create recruitment TV");
            var mesh = (GameObject)PrefabUtility.InstantiatePrefab(model);
            mesh.transform.SetParent(root.transform, false);
            var controller = root.AddComponent<RecruitmentTV>();
            var renderers = mesh.GetComponentsInChildren<Renderer>();
            controller.screen = renderers.FirstOrDefault(x => x.name.Contains("TV_CurvedScreen"));
            controller.powerIndicator = renderers.FirstOrDefault(x => x.name.Contains("TV_PowerLED"));
            controller.film = AssetDatabase.LoadAssetAtPath<VideoClip>(Root + "Recruitment_Screen.mp4");
            controller.reducedFlashFilm = AssetDatabase.LoadAssetAtPath<VideoClip>(Root + "Recruitment_Screen_ReducedFlash.mp4");
            controller.lightingTimeline = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "lighting_timeline.json");
            // Explicit simple materials avoid relying on imported Blender shader graphs.
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            foreach (var renderer in renderers)
            {
                if (renderer == controller.screen) continue;
                Color color = renderer.name.Contains("Walnut") ? new Color(.24f, .14f, .08f) : new Color(.045f, .055f, .05f);
                var mat = new Material(lit); mat.color = color; mat.name = renderer.name + "_Recruitment";
                string path = AssetDatabase.GenerateUniqueAssetPath(Root + mat.name + ".mat");
                AssetDatabase.CreateAsset(mat, path); renderer.sharedMaterial = mat;
            }
            var spillObject = new GameObject("TV Screen Spill");spillObject.transform.SetParent(root.transform, false);
            var spill = spillObject.AddComponent<Light>();spill.type = LightType.Point;
            spill.color = new Color(.60f, .85f, .77f);spill.range = 2;spill.intensity = 0;spill.shadows = LightShadows.None;
            if (controller.screen) spillObject.transform.position = controller.screen.bounds.center + Vector3.back * .15f;
            controller.screenSpill = spill;
            AssetDatabase.SaveAssets();Selection.activeGameObject = root;
            Debug.Log("Recruitment TV ready. Assign optional Room Lights and On Finished events in the Inspector.", root);
        }
    }
}
