using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace TMUC
{
    /// <summary>
    /// Turns on OpenXR for PC (Quest Link, play mode in the editor) and Android (Quest 2 builds), with the
    /// Oculus Touch controller profile and the Meta Quest feature, and sets the Android player options
    /// Quest needs. Kept in its own assembly so a change in the XR packages cannot break the scene builder.
    /// Same as ticking the boxes in Project Settings > XR Plug-in Management.
    /// </summary>
    public static class XRSetup
    {
        const string OpenXRLoader = "UnityEngine.XR.OpenXR.OpenXRLoader";

        [MenuItem("TMUC/Configure OpenXR for Quest")]
        public static void Configure()
        {
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget);
            if (perTarget == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/XR")) AssetDatabase.CreateFolder("Assets", "XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }

            foreach (var group in new[] { BuildTargetGroup.Standalone, BuildTargetGroup.Android })
            {
                if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
                if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
                var general = perTarget.SettingsForBuildTarget(group);
                general.InitManagerOnStart = true;
                bool ok = XRPackageMetadataStore.AssignLoader(general.AssignedSettings, OpenXRLoader, group);
                Debug.Log($"[TMUC] OpenXR loader for {group}: {(ok ? "assigned" : "already assigned or failed")}");

                UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(group);
                var oxr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
                if (oxr == null) { Debug.LogWarning($"[TMUC] No OpenXR settings for {group} yet"); continue; }
                foreach (var f in oxr.GetFeatures())
                {
                    string n = f.GetType().Name;
                    if (n == "OculusTouchControllerProfile" || (group == BuildTargetGroup.Android && n == "MetaQuestFeature"))
                    {
                        f.enabled = true;
                        Debug.Log($"[TMUC] OpenXR feature on ({group}): {n}");
                    }
                }
                EditorUtility.SetDirty(oxr);
            }

            // Quest 2: 64-bit IL2CPP, Android 12L (API 32) minimum, linear colour.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            AssetDatabase.SaveAssets();
        }
    }
}
