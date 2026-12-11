#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TMUC.EditorTools
{
    /// <summary>TMUC_ColourChecks/v3check.request: walks the goggles / water rules through every room and photographs both worlds.</summary>
    [InitializeOnLoad]
    static class V3Check
    {
        const string Dir = "TMUC_ColourChecks";
        static V3Check()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("TMUC.V3Check", false)) Runner.Begin(); };
        }
        static void Poll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string req = Dir + "/v3check.request"; if (!File.Exists(req)) return;
            SessionState.SetString("TMUC.V3Only", File.ReadAllText(req).Trim());
            File.Delete(req);
            EditorSceneManager.OpenScene("Assets/TMUC/Scenes/Corridor_00_Intro.unity");
            SessionState.SetBool("TMUC.V3Check", true); SessionState.SetBool("TMUC.PlayVR", false);
            EditorApplication.isPlaying = true;
        }
        class Runner : MonoBehaviour
        {
            public static void Begin() { var go = new GameObject("V3 check"); DontDestroyOnLoad(go); go.AddComponent<Runner>(); }
            string log = "";
            IEnumerator Start()
            {
                SessionState.SetBool("TMUC.V3Check", false);
                yield return new WaitForSecondsRealtime(3f);
                GameSession.Instance.Perform(0);
                yield return new WaitForSecondsRealtime(5f);
                if (IntroTape.Current) IntroTape.Current.Stop();
                log += "practice: ball=" + (GameObject.Find("Practice_Ball") != null) + " board=" + (GameObject.Find("Practice_Board") != null) + "\n";
                yield return new WaitForSecondsRealtime(2f);
                Shot("v3_00_corridor");
                Music();

                string only = SessionState.GetString("TMUC.V3Only", "go");
                if (only == "acquire")
                {
                    GameSession.Instance.Load("PoolHall_L1"); yield return new WaitForSecondsRealtime(5f);
                    var t = FindAnyObjectByType<ShiftTasks>();
                    foreach (var it in t.items) if (it.role != "grab_lost_item") it.done = true;
                    yield return new WaitForSecondsRealtime(2.2f); Shot("v3_acq_a");
                    yield return new WaitForSecondsRealtime(1.5f); Shot("v3_acq_b");
                    log += "owned after L1 complete: " + GogglesWorld.Owned + " lostFound=" + t.gogglesFound + "\n";
                    GameSession.Instance.Load("PoolHall_L3"); yield return new WaitForSecondsRealtime(5f);
                    GogglesWorld.SetWorn(true); yield return new WaitForSecondsRealtime(2f);
                    var sl = GameObject.Find("Lost_Slippers_Child");
                    if (sl) { var go = new GameObject("cam"); var c = go.AddComponent<Camera>(); c.enabled = false; c.fieldOfView = 70;
                        go.transform.position = sl.transform.position + new Vector3(2.5f, -2.2f, 4.5f); go.transform.LookAt(sl.transform.position + Vector3.down * 1.6f); Save(c, "v3_tiles"); Destroy(go); }
                    File.WriteAllText(Dir + "/v3check.txt", log); EditorApplication.isPlaying = false; yield break;
                }
                if (only != "go") { yield return Room(only, "v3_only_" + only, true); File.WriteAllText(Dir + "/v3check.txt", log); EditorApplication.isPlaying = false; yield break; }
                yield return Room("PoolHall_L1", "v3_10_l1", false);
                yield return Room("Corridor_01_Clean", "v3_20_c01", true);
                yield return Room("PoolHall_L2", "v3_30_l2", true);
                yield return Room("PoolHall_L3", "v3_40_l3", true);
                yield return Room("Ending_Bloom", "v3_50_bloom", true);
                File.WriteAllText(Dir + "/v3check.txt", log);
                EditorApplication.isPlaying = false;
            }
            IEnumerator Room(string scene, string tag, bool goggles)
            {
                GogglesWorld.SetWorn(false, true);
                GameSession.Instance.Load(scene);
                yield return new WaitForSecondsRealtime(5f);
                log += "== " + scene + " owned=" + GogglesWorld.Owned + " water=" + (WaterRule.Current ? "yes" : "no") + "\n";
                Items("off");
                Shot(tag + "_off"); Overview(tag + "_off_wide");
                if (!goggles) yield break;
                GogglesWorld.Owned = true; GogglesWorld.SetWorn(true);
                yield return new WaitForSecondsRealtime(3.5f);
                Items("on"); Music();
                var sec = GameObject.Find("Corridor Secrets");
                if (sec) { log += "secrets children=" + sec.transform.childCount; if (sec.transform.childCount > 0) { var c0 = sec.transform.GetChild(0); log += " first=" + c0.name + "@" + c0.position + " alpha=" + c0.GetComponent<Renderer>()?.sharedMaterial?.GetColor("_Color").a; } log += " weight=" + GogglesWorld.Weight + "\n"; }
                else if (scene.StartsWith("Corridor")) log += "secrets: NONE\n";
                Shot(tag + "_on"); Overview(tag + "_on_wide");
                GogglesWorld.SetWorn(false);
                yield return new WaitForSecondsRealtime(3f);
                Items("off again");
            }
            void Music()
            {
                var m = GameObject.Find("TMUC Music");
                if (m) log += "music: " + string.Join(", ", m.GetComponentsInChildren<AudioSource>().Where(s => s.isPlaying).Select(s => s.gameObject.name + "@" + s.volume.ToString("F2"))) + "\n";
            }
            void Items(string tag)
            {
                var tasks = FindAnyObjectByType<ShiftTasks>(); if (!tasks) return;
                foreach (var it in tasks.items.Where(i => i.body))
                    log += "  " + tag + " " + it.body.name + " p=" + it.body.worldCenterOfMass.ToString("F2") + " canTake=" + GameInteractionState.CanTake(it.body) + "\n";
            }
            void Overview(string name)
            {
                var flow = FindAnyObjectByType<AdditionalLevelRuntime>();
                var go = new GameObject("cam"); var c = go.AddComponent<Camera>(); c.enabled = false; c.fieldOfView = 75;
                bool pool = FindAnyObjectByType<ShiftTasks>();
                go.transform.position = pool ? new Vector3(5.2f, 2.2f, -2.5f) : Camera.main.transform.position + Vector3.up * .3f - Camera.main.transform.forward * .5f;
                go.transform.LookAt(pool ? new Vector3(-.5f, 0, -13f) : Camera.main.transform.position + Camera.main.transform.forward * 4);
                Save(c, name); Destroy(go);
            }
            void Shot(string name) { if (Camera.main) Save(Camera.main, name); }
            void Save(Camera cam, string name)
            {
                var rt = new RenderTexture(1024, 640, 24); var prev = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
                RenderTexture.active = rt; var tex = new Texture2D(1024, 640, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1024, 640), 0, 0); tex.Apply(); RenderTexture.active = null;
                File.WriteAllBytes(Dir + "/" + name + ".jpg", tex.EncodeToJPG(80)); rt.Release();
            }
        }
    }
}
#endif
