using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TMUC
{
    public static class UpgradeValidation
    {
        [MenuItem("TMUC/Validate Upgraded Pool Scene")]
        public static void Validate()
        {
            const string path = "Assets/TMUC/Scenes/PoolHall_L1.unity";
            if (!Application.unityVersion.StartsWith("6000.6."))
                throw new InvalidOperationException("Open this upgrade copy with Unity 6000.6.6f1.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            var scene = EditorSceneManager.OpenScene(path);
            int missing = 0;
            int objects = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var transform in root.GetComponentsInChildren<Transform>(true))
                {
                    objects++;
                    missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject);
                }
            if (missing != 0)
                throw new InvalidOperationException("Pool scene contains " + missing + " missing scripts.");
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            string report = "Unity: " + Application.unityVersion + "\nScene: " + path
                + "\nObjects: " + objects + "\nMissing scripts: " + missing
                + "\nScene opened and saved successfully. VR hardware and visual rendering require a separate play test.\n";
            File.WriteAllText("UpgradeValidation.txt", report);
            Debug.Log("[TMUC Upgrade] " + report);
        }
    }
}
