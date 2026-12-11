#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TMUC.EditorTools
{
    /// <summary>TMUC_ColourChecks/l2check.request: new shift, jump to the empty pool, photograph it with and without the goggles.</summary>
    [InitializeOnLoad]
    static class L2Check
    {
        const string Dir = "TMUC_ColourChecks";
        static L2Check()
        {
            EditorApplication.update += Poll;
            EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("TMUC.L2Check", false)) Runner.Begin(); };
        }
        static void Poll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string req = Dir + "/l2check.request"; if (!File.Exists(req)) return;
            File.Delete(req);
            EditorSceneManager.OpenScene("Assets/TMUC/Scenes/Corridor_00_Intro.unity");
            SessionState.SetBool("TMUC.L2Check", true);
            EditorApplication.isPlaying = true;
        }
        class Runner : MonoBehaviour
        {
            public static void Begin() { var go = new GameObject("L2 check"); DontDestroyOnLoad(go); go.AddComponent<Runner>(); }
            string log = "";
            IEnumerator Start()
            {
                SessionState.SetBool("TMUC.L2Check", false);
                yield return new WaitForSecondsRealtime(3f);
                GameSession.Instance.Perform(0);
                yield return new WaitForSecondsRealtime(3f);
                GameSession.Instance.Load("PoolHall_L2");
                yield return new WaitForSecondsRealtime(5f);
                Items("dry");
                Shot("l2_a_dry_view", Camera.main);
                var stone = GameObject.Find("Colour_Meteorite");
                Deck("l2_b_dry_deck", stone);
                GogglesWorld.Owned = true; GogglesWorld.SetWorn(true);
                yield return new WaitForSecondsRealtime(4f);
                Items("vision");
                Shot("l2_c_vision_view", Camera.main);
                Deck("l2_d_vision_deck", stone);
                GogglesWorld.SetWorn(false);
                yield return new WaitForSecondsRealtime(3f);
                Items("after");
                File.WriteAllText(Dir + "/l2check.txt", log);
                EditorApplication.isPlaying = false;
            }
            void Items(string tag)
            {
                var tasks = FindAnyObjectByType<ShiftTasks>(); if (!tasks) { log += "no tasks\n"; return; }
                foreach (var it in tasks.items.Where(i => i.body))
                    log += tag + " " + it.body.name + " " + it.role + " y=" + it.body.worldCenterOfMass.y.ToString("F2") + " blocked=" + (GameInteractionState.Blocked != null && GameInteractionState.Blocked(it.body)) + "\n";
                log += tag + " returnZone=" + tasks.returnZone + "\n";
            }
            void Deck(string name, GameObject stone)
            {
                var go = new GameObject("cam"); var c = go.AddComponent<Camera>(); c.enabled = false; c.fieldOfView = 70;
                Vector3 target = stone ? stone.transform.position : Vector3.zero;
                go.transform.position = new Vector3(4.6f, 1.6f, -9f); go.transform.LookAt(target + Vector3.up * .2f);
                Shot(name, c); Destroy(go);
            }
            void Shot(string name, Camera cam)
            {
                if (!cam) return;
                var rt = new RenderTexture(1280, 800, 24); var prev = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
                RenderTexture.active = rt; var tex = new Texture2D(1280, 800, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); tex.Apply(); RenderTexture.active = null;
                File.WriteAllBytes(Dir + "/" + name + ".jpg", tex.EncodeToJPG(85)); rt.Release();
            }
        }
    }
}
#endif
