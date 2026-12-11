using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    [InitializeOnLoad]
    public static class DoorwayPlayCheck
    {
        const string Flag = "TMUC.DoorwayCheck";
        static string current, expected;
        static double ready, timeout;
        static int passes;
        static bool walking;
        static Vector3 expectedHead;
        static DoorwayPlayCheck() { EditorApplication.update += Tick; }

        [MenuItem("TMUC/Connections/Run Connectivity Play Check")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play first.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory("TMUC_DoorwayChecks");
            File.WriteAllText("TMUC_DoorwayChecks/playcheck.txt", "Starting collision and transition check\n");
            EditorSceneManager.OpenScene("Assets/TMUC/Scenes/Corridor_00_Intro.unity");
            DoorwayConnectionBuilder.EnableTest();
            SessionState.SetBool(Flag, true);
            current = expected = null; passes = 0; walking = false;
            EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && File.Exists("TMUC_DoorwayChecks/run.request"))
            {
                string request;
                try
                {
                    request = File.ReadAllText("TMUC_DoorwayChecks/run.request").Trim();
                    File.Delete("TMUC_DoorwayChecks/run.request");
                }
                catch (IOException) { return; } // The request writer may still have the file open; retry next update.
                SessionState.SetBool(Flag + ".closed", request == "closed");
                Run();
                return;
            }
            if (!SessionState.GetBool(Flag, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.isPaused) return;
            try
            {
                var scene = SceneManager.GetActiveScene();
                if (scene.name != current)
                {
                    if (expected != null)
                    {
                        if (scene.name != expected) throw new Exception("Expected " + expected + ", got " + scene.name);
                        passes++;
                        File.AppendAllText("TMUC_DoorwayChecks/playcheck.txt", "PASS " + current + " -> " + scene.name + "\n");
                    }
                    current = scene.name; walking = false; ready = EditorApplication.timeSinceStartup + 3.5; timeout = ready + 20;
                }
                if (EditorApplication.timeSinceStartup < ready) return;
                var flow = UnityEngine.Object.FindAnyObjectByType<AdditionalLevelRuntime>();
                var camera = Camera.main;
                if (!flow || !camera) throw new Exception("Missing flow or camera in " + current);
                if (flow.IsLoading) return;
                if (expected != null && !walking)
                {
                    Vector3 diff = camera.transform.position - expectedHead;
                    if (new Vector2(diff.x, diff.z).magnitude > 0.15f || Mathf.Abs(diff.y) > 0.25f)
                        throw new Exception("Arrival position discontinuity in " + current + ": " + diff);
                }
                if (!flow.hasExit)
                {
                    if (passes != 7) throw new Exception("Only crossed " + passes + " exits");
                    Finish("PASS: walked through all 7 doorways with CharacterController collision; zero tasks required; arrival positions preserved. Ended at " + current);
                    return;
                }
                var cc = camera.GetComponentInParent<CharacterController>();
                if (!cc) throw new Exception("No character controller");
                if (!walking)
                {
                    if (flow.tasks)
                    {
                        var settings = Resources.Load<LevelFlowSettings>("TMUCLevelFlow");
                        settings.bypassTasks = false;
                        bool correctlyBlocked = !flow.ExitUnlocked;
                        settings.bypassTasks = true;
                        if (!correctlyBlocked) throw new Exception("Restoring puzzle mode did not block incomplete tasks in " + current);
                        File.AppendAllText("TMUC_DoorwayChecks/playcheck.txt", "PASS puzzle gate restored in " + current + "\n");
                        if (SessionState.GetBool(Flag + ".closed", false))
                        {
                            // Exercise the ending branch as if all three optional lost items were returned.
                            typeof(ShiftTasks).GetProperty("gogglesFound").SetValue(flow.tasks, true);
                        }
                    }
                    if (!flow.ExitUnlocked) throw new Exception("Test mode failed to unlock " + current);
                    cc.enabled = false;
                    Vector3 target = flow.threshold - flow.exitForward * 0.9f + Vector3.up * 1.6f;
                    cc.transform.position += target - camera.transform.position;
                    cc.enabled = true;
                    Physics.SyncTransforms();
                    var view = camera.transform.rotation;
                    camera.transform.rotation = Quaternion.LookRotation(flow.exitForward);
                    Capture(camera, current);
                    camera.transform.rotation = view;
                    walking = true;
                    expected = flow.Destination;
                }
                if (EditorApplication.timeSinceStartup > timeout) throw new Exception("Doorway collision blocked traversal: " + current + " head=" + camera.transform.position);
                cc.Move(flow.exitForward * 0.035f + Vector3.down * 0.002f);
                Transform preview = flow.chooseEnding && expected == "Ending_Bloom" ? flow.alternatePreview : flow.nextPreview;
                expectedHead = preview.InverseTransformPoint(camera.transform.position);
            }
            catch (Exception e) { Finish("FAIL: " + e); }
        }
        static void Finish(string message)
        {
            SessionState.SetBool(Flag, false);
            File.AppendAllText("TMUC_DoorwayChecks/playcheck.txt", message + "\n");
            Debug.Log("[TMUC FLOW CHECK] " + message);
            EditorApplication.isPlaying = false;
        }
        static void Capture(Camera camera, string name)
        {
            var target = camera.targetTexture;
            var old = RenderTexture.active;
            var rt = new RenderTexture(960, 600, 24);
            camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
            var image = new Texture2D(960, 600, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 960, 600), 0, 0); image.Apply();
            File.WriteAllBytes("TMUC_DoorwayChecks/Play_" + name + ".png", image.EncodeToPNG());
            camera.targetTexture = target; RenderTexture.active = old;
            UnityEngine.Object.DestroyImmediate(image); rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
