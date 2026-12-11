using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.OpenXR;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace TMUC
{
    [InitializeOnLoad]
    public static class BuildRepairCheck
    {
        const string Folder = "TMUC_BuildChecks";
        static BuildRepairCheck() { EditorApplication.update += Tick; }
        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
            string request = Folder + "/check.request";
            if (!File.Exists(request)) return;
            string command = File.ReadAllText(request).Trim();
            File.Delete(request);
            try { Run(command == "build"); }
            catch (Exception e) { File.WriteAllText(Folder + "/error.txt", e.ToString()); Debug.LogException(e); }
        }
        static void Run(bool build)
        {
            var lines = new List<string>();
            foreach (var group in new[] { BuildTargetGroup.Standalone, BuildTargetGroup.Android })
            {
                var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
                if (!settings) continue;
                var features = settings.GetFeatures();
                if (features.Any(f => f.enabled && f.GetType().Name == "MetaHandTrackingDataSourceFeature"))
                {
                    var hands = features.FirstOrDefault(f => f.GetType().Name == "HandTracking");
                    if (!hands) throw new Exception("HandTracking feature missing for " + group);
                    hands.enabled = true;
                    EditorUtility.SetDirty(hands);
                    EditorUtility.SetDirty(settings);
                    lines.Add(group + ": Hand Tracking Subsystem enabled.");
                }
                // Some Android validation rules consult the active platform rather than their argument.
                // Validate only the active target; retain the dependency fix on both platforms.
                if (group != BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget)) continue;
                var issues = new List<OpenXRFeature.ValidationRule>();
                OpenXRProjectValidation.GetCurrentValidationIssues(issues, group);
                lines.Add(group + ": " + issues.Count(i => i.error) + " blocking OpenXR validation errors.");
                foreach (var issue in issues) lines.Add((issue.error ? "ERROR: " : "WARNING: ") + issue.message);
                if (group == BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget) && issues.Any(i => i.error))
                    throw new Exception(string.Join("\n", lines));
            }
            AssetDatabase.SaveAssets();
            var target = EditorUserBuildSettings.activeBuildTarget;
            var last = BuildReport.GetLatestReport();
            lines.Add("Active target: " + target);
            if (last != null) lines.Add("Previous build output: " + last.summary.outputPath);
            File.WriteAllLines(Folder + "/validation.txt", lines);
            if (!build) return;
            if (target != BuildTarget.StandaloneWindows64) throw new Exception("Verification currently expects Windows64; actual target " + target);
            string output = Path.GetFullPath("Builds/Verified_20261114/TMUC.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllText(Folder + "/build.txt", "Building " + target + " to " + output);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                target = target,
                locationPathName = output,
                options = BuildOptions.None
            });
            lines.Add("Result: " + report.summary.result);
            lines.Add("Errors: " + report.summary.totalErrors + "; warnings: " + report.summary.totalWarnings);
            lines.Add("Output: " + report.summary.outputPath);
            foreach (var step in report.steps)
                foreach (var msg in step.messages)
                    if (msg.type == LogType.Error || msg.type == LogType.Exception) lines.Add(msg.content);
            File.WriteAllLines(Folder + "/build.txt", lines);
            Debug.Log("[TMUC Build Check] " + report.summary.result);
        }
    }
}
