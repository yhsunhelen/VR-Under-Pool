using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// Records the four footage slots of the recruitment tape from the game itself (Play mode, 24 fps, 768x576 JPG):
    ///   public_pool          13.0 s  L1, the clean pool at its best
    ///   equipment_views       8.0 s  L1 kickboard cabinet, lane rope, the staff corridor
    ///   overgrown_pool        7.5 s  L2, the stone in the drained pool and a lost belonging
    ///   fully_overgrown_pool 10.5 s  L3, the inverted, overgrown hall
    /// Output: TMUC_Footage/&lt;slot&gt;/0000.jpg ... Menu: TMUC > Recruitment > Record footage, or TMUC_ColourChecks/footage.request.
    /// </summary>
    [InitializeOnLoad]
    public static class RecruitmentFootageCapture
    {
        const string Flag = "TMUC.FootageCapture";
        const string Output = "TMUC_Footage";
        const string Report = "TMUC_ColourChecks";

        static RecruitmentFootageCapture()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += Changed;
        }

        static void Tick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            string request = Report + "/footage.request";
            if (File.Exists(request)) { File.Delete(request); Start(); return; }
            string crowd = Report + "/footage_crowd.request";
            if (File.Exists(crowd)) { File.Delete(crowd); StartCrowd(); }
        }

        [MenuItem("TMUC/Recruitment/Record public pool with crowd")]
        static void StartCrowd() { SessionState.SetBool("TMUC.FootageCrowd", true); Begin(Output + "_Crowd"); }

        [MenuItem("TMUC/Recruitment/Record footage")]
        static void Start() { SessionState.SetBool("TMUC.FootageCrowd", false); Begin(Output); }

        static void Begin(string output)
        {
            if (EditorApplication.isPlaying) return;
            SessionState.SetString("TMUC.FootageOut", output);
            if (Directory.Exists(output)) Directory.Delete(output, true);
            Directory.CreateDirectory(output); Directory.CreateDirectory(Report);
            File.WriteAllText(Report + "/footage.txt", "Recording footage " + System.DateTime.Now + "\n");
            EditorSceneManager.OpenScene("Assets/TMUC/Scenes/PoolHall_L1.unity");
            SessionState.SetBool("TMUC.PlayVR", false);
            SessionState.SetBool(Flag, true);
            EditorApplication.isPlaying = true;
        }

        static void Changed(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Flag, false)) return;
            SessionState.SetBool(Flag, false);
            GameSession.SuppressMenusForChecks = true;
            DesktopFallback.ForceDesktopOverride = true;
            GameProgress.SaveEnabled = false;
            var rec = new GameObject("Footage Recorder").AddComponent<FootageRecorder>();
            rec.output = Path.GetFullPath(SessionState.GetString("TMUC.FootageOut", Output));
            rec.shots = Shots();
            if (SessionState.GetBool("TMUC.FootageCrowd", false))
            {
                rec.shots = rec.shots.FindAll(x => x.slot == "public_pool");
                foreach (var x in rec.shots) x.crowd = true;
            }
            rec.onDone = log =>
            {
                File.AppendAllText(Report + "/footage.txt", log + "DONE\n");
                DesktopFallback.ForceDesktopOverride = false;
                EditorApplication.isPlaying = false;
            };
        }

        static FootageRecorder.Shot S(string slot, string scene, float sec, Vector3 a, Vector3 b, Vector3 la, Vector3 lb, float fov = 58)
            => new FootageRecorder.Shot { slot = slot, scene = scene, seconds = sec, from = a, to = b, lookFrom = la, lookTo = lb, fov = fov };

        static List<FootageRecorder.Shot> Shots() => new List<FootageRecorder.Shot>
        {
            // The pool at its best: a slow walk along the deck, then low over the water toward the shallow end.
            S("public_pool", "PoolHall_L1", 6.5f, new Vector3(5.6f, 1.75f, -1.8f), new Vector3(5.6f, 1.6f, -6.5f), new Vector3(-1f, -0.6f, -12f), new Vector3(-1.5f, -0.4f, -16f)),
            S("public_pool", "PoolHall_L1", 6.5f, new Vector3(-5.6f, 0.7f, -21f), new Vector3(-5.6f, 0.7f, -15.5f), new Vector3(0.5f, -0.1f, -9f), new Vector3(1f, -0.1f, -4f), 60),
            // Duties: the kickboard cabinet, the lane rope, the staff corridor.
            S("equipment_views", "PoolHall_L1", 2.7f, new Vector3(3.8f, 1.3f, -10f), new Vector3(4.2f, 1.3f, -9.4f), new Vector3(7f, 0.4f, -8.3f), new Vector3(7f, 0.4f, -8.3f), 50),
            S("equipment_views", "PoolHall_L1", 2.6f, new Vector3(2.6f, 0.9f, -4.8f), new Vector3(2.2f, 0.9f, -5.4f), new Vector3(-1f, -0.1f, -8f), new Vector3(-1f, -0.1f, -8.5f), 55),
            S("equipment_views", "Corridor_01_Clean", 2.7f, new Vector3(0f, 1.6f, -0.6f), new Vector3(0f, 1.6f, -2.2f), new Vector3(0f, 1.55f, -6f), new Vector3(0f, 1.55f, -6f), 60),
            // Lost belongings / early overgrowth: the stone, then the 1999 swim pass beside it.
            S("overgrown_pool", "PoolHall_L2", 4f, new Vector3(4.8f, 1.5f, -12f), new Vector3(4f, 1f, -14f), new Vector3(1.5f, -1f, -16.6f), new Vector3(1.5f, -1f, -16.6f), 55),
            S("overgrown_pool", "PoolHall_L2", 3.5f, new Vector3(-0.2f, -0.4f, -16.2f), new Vector3(-0.6f, -0.5f, -17.2f), new Vector3(-2.05f, -1.25f, -18.65f), new Vector3(-2.05f, -1.25f, -18.65f), 50),
            // Complete overgrowth: drifting into the inverted hall, then looking up at the pool on the ceiling.
            S("fully_overgrown_pool", "PoolHall_L3", 6f, new Vector3(4.6f, 1.6f, -2.5f), new Vector3(3.2f, 1.7f, -7f), new Vector3(-1f, 2.2f, -14f), new Vector3(-1.5f, 3.5f, -16f), 60),
            S("fully_overgrown_pool", "PoolHall_L3", 4.5f, new Vector3(0f, 1.3f, -10f), new Vector3(0f, 1.2f, -12.5f), new Vector3(0f, 6f, -13f), new Vector3(0.5f, 6f, -17f), 62),
        };
    }
}
