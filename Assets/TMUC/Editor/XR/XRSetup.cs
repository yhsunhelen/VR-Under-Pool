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
            EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget perTarget);
            if (perTarget == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/XR")) AssetDatabase.CreateFolder("Assets", "XR");
                perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, perTarget, true);
            }

            foreach (var group in new[] { BuildTargetGroup.Standalone, BuildTargetGroup.Android })
            {
                if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
                if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
                var general = perTarget.SettingsForBuildTarget(group);
                general.InitManagerOnStart = true;
                bool ok = XRPackageMetadataStore.AssignLoader(general.Manager, OpenXRLoader, group);
                Debug.Log($"[TMUC] OpenXR loader for {group}: {(ok ? "assigned" : "already assigned or failed")}");

                UnityEditor.XR.OpenXR.Features.FeatureHelpers.RefreshFeatures(group);
                var oxr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
                if (oxr == null) { Debug.LogWarning($"[TMUC] No OpenXR settings for {group} yet"); continue; }
                foreach (var f in oxr.GetFeatures())
                {
                    string n = f.GetType().Name;
                    if (n == "OculusTouchControllerProfile" || n == "MetaXRFeature" || (group == BuildTargetGroup.Android && n == "MetaQuestFeature"))
                    {
                        f.enabled = true;
                        Debug.Log($"[TMUC] OpenXR feature on ({group}): {n}");
                    }
                }
                // Meta's data source requires Unity's hand tracking subsystem, even for controller builds.
                bool needsHands = System.Array.Exists(oxr.GetFeatures(),
                    f => f.enabled && f.GetType().Name == "MetaHandTrackingDataSourceFeature");
                if (needsHands)
                    foreach (var f in oxr.GetFeatures())
                        if (f.GetType().Name == "HandTracking")
                        {
                            f.enabled = true;
                            EditorUtility.SetDirty(f);
                        }
                EditorUtility.SetDirty(oxr);
            }

            // Quest 2: 64-bit IL2CPP, Android 12L (API 32) minimum, linear colour.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.GameActivity;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            AssetDatabase.SaveAssets();
        }
    }
}

