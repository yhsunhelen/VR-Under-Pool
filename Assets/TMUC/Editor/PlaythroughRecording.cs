using System;
using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TMUC.EditorTools
{
    /// <summary>
    /// TMUC > Record Full Playthrough Video: opens the first scene, plays in desktop mode with the demo autopilot
    /// (DemoPilot) and records the Game view with game audio to Recordings/TMUC_Playthrough_*.mp4 (1920x1080, 30 fps).
    /// Also starts when TMUC_ColourChecks/playthrough.request appears (for remote runs).
    /// </summary>
    [InitializeOnLoad]
    static class PlaythroughRecording
    {
        const string Flag = "TMUC.Playthrough";
        static RecorderController controller;
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        static string Request => Path.Combine(Root, "TMUC_ColourChecks", "playthrough.request");
        public static string LastFile;

        static PlaythroughRecording()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        [MenuItem("TMUC/Record Full Playthrough Video")]
        static void Run()
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[TMUC] Stop Play first."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/TMUC/Scenes/Corridor_00_Intro.unity");
            SessionState.SetBool("TMUC.PlayVR", false);   // desktop view: the camera follows the autopilot
            SessionState.SetBool(Flag, true);
            EditorApplication.isPlaying = true;
        }

        static void Poll()
        {
            if (!EditorApplication.isPlaying && !EditorApplication.isCompiling && File.Exists(Request))
            {
                try { File.Delete(Request); } catch { }
                Run();
            }
            if (controller != null && EditorApplication.isPlaying && DemoPilot.Finished)
            {
                Stop();
                EditorApplication.isPlaying = false;
            }
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag, false))
            {
                SessionState.SetBool(Flag, false);
                StartRecorder();
                DemoPilot.Begin();
            }
            if (s == PlayModeStateChange.ExitingPlayMode && controller != null) Stop();
        }

        static void StartRecorder()
        {
            var dir = Path.Combine(Root, "Recordings"); Directory.CreateDirectory(dir);
            LastFile = Path.Combine(dir, "TMUC_Playthrough_" + DateTime.Now.ToString("yyyyMMdd_HHmm"));
            var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "TMUC Playthrough";
            movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings
            {
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High,
                Codec = CoreEncoderSettings.OutputCodec.MP4
            };
            movie.CaptureAudio = true;
            movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
            movie.OutputFile = LastFile;
            settings.AddRecorderSettings(movie);
            settings.SetRecordModeToManual();
            settings.FrameRate = 30;
            settings.CapFrameRate = true;
            controller = new RecorderController(settings);
            controller.PrepareRecording();
            controller.StartRecording();
            Debug.Log("[TMUC] Recording playthrough to " + LastFile + ".mp4");
        }

        static void Stop()
        {
            if (controller == null) return;
            try { controller.StopRecording(); } catch (Exception e) { Debug.LogException(e); }
            controller = null;
            Debug.Log("[TMUC] Playthrough recording saved: " + LastFile + ".mp4");
            try { File.AppendAllText(Path.Combine(Root, "TMUC_ColourChecks", "playthrough.txt"), "SAVED " + LastFile + ".mp4\n"); } catch { }
        }
    }
}
