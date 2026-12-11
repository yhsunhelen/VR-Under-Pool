#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TMUC.EditorTools
{
    /// <summary>
    /// TMUC_ColourChecks/flowcheck.request: boots like a player (title screen), starts a new shift, photographs the
    /// tape on the TV, the tutorial, the pool job board and the corridor posters. Writes flowcheck.txt + PNGs.
    /// </summary>
    [InitializeOnLoad]
    static class FlowCheck
    {
        const string Dir = "TMUC_ColourChecks";
        static FlowCheck()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("TMUC.FlowCheck", false)) Runner.Begin(); };
        }
        static void Poll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            string req = Dir + "/flowcheck.request"; if (!File.Exists(req)) return;
            File.Delete(req);
            EditorSceneManager.OpenScene("Assets/TMUC/Scenes/Corridor_00_Intro.unity");
            SessionState.SetBool("TMUC.FlowCheck", true);
            EditorApplication.isPlaying = true;
        }
        class Runner : MonoBehaviour
        {
            public static void Begin() { var go = new GameObject("Flow check"); DontDestroyOnLoad(go); go.AddComponent<Runner>(); }
            string log = "";
            IEnumerator Start()
            {
                SessionState.SetBool("TMUC.FlowCheck", false);
                yield return new WaitForSecondsRealtime(4f);
                log += "title showing: " + TitleScreen.Showing + "\n";
                Main("1_title");
                GameSession.Instance.Perform(0);
                yield return new WaitForSecondsRealtime(9f);
                var tape = IntroTape.Current;
                log += "tape: " + (tape ? "installed, playing=" + tape.Playing : "MISSING") + "\n";
                Main("2_corridor_tape"); TV("3_tv");
                if (tape) { tape.Replay(); yield return new WaitForSecondsRealtime(3f); log += "replays: " + IntroTape.Replays + " playing=" + tape.Playing + "\n"; tape.Stop(); }
                yield return new WaitForSecondsRealtime(2f);
                Main("4_tutorial");
                log += "objective: " + GameSession.Instance.ObjectiveText(false).Replace("\n", " | ") + "\n";
                PosterShots("5_posters_c00");
                GameSession.Instance.Load("PoolHall_L1");
                yield return new WaitForSecondsRealtime(5f);
                Main("6_l1_board");
                log += "board: " + (FindAnyObjectByType<ObjectiveBoard>() ? "yes" : "NO") + "\n";
                foreach (var sc in new[] { "Corridor_01_Clean", "Corridor_02_Damp", "Corridor_03_Overgrown" })
                {
                    GameSession.Instance.Load(sc);
                    yield return new WaitForSecondsRealtime(4f);
                    PosterShots("7_posters_" + sc);
                }
                File.WriteAllText(Dir + "/flowcheck.txt", log);
                EditorApplication.isPlaying = false;
            }
            void Main(string name)
            {
                var cam = Camera.main; if (!cam) { log += name + ": no camera\n"; return; }
                Save(cam, name);
            }
            void Save(Camera cam, string name)
            {
                var rt = new RenderTexture(1280, 800, 24); var prev = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
                RenderTexture.active = rt; var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply(); RenderTexture.active = null;
                File.WriteAllBytes(Dir + "/flow_" + name + ".jpg", tex.EncodeToJPG(85)); rt.Release();
                log += name + " saved\n";
            }
            Camera Temp(Vector3 pos, Vector3 look, float fov = 60)
            {
                var go = new GameObject("check cam"); var c = go.AddComponent<Camera>(); c.fieldOfView = fov; c.nearClipPlane = .02f; c.enabled = false;
                go.transform.position = pos; go.transform.LookAt(look); return c;
            }
            void TV(string name)
            {
                var tape = IntroTape.Current; if (!tape) return;
                var b = tape.transform.position; var cam = Camera.main;
                var dir = cam ? (cam.transform.position - b) : Vector3.back; dir.y = 0; dir = dir.normalized;
                var c = Temp(b + dir * 1.3f + Vector3.up * .15f, b, 55); Save(c, name); Destroy(c.gameObject);
            }
            void PosterShots(string name)
            {
                var root = GameObject.Find("Corridor Posters"); int i = 0;
                if (!root) { log += name + ": no posters\n"; return; }
                log += name + ": " + root.transform.childCount + " posters\n";
                foreach (Transform p in root.transform)
                {
                    var c = Temp(p.position - p.forward * 1.6f + Vector3.up * .05f, p.position, 60);
                    Save(c, name + "_" + (i++)); Destroy(c.gameObject);
                }
            }
        }
    }
}
#endif
