#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// Editor-only: records scripted camera moves in Play mode, frame by frame at a fixed 24 fps, to JPG sequences.
    /// Used for the in-game footage of the recruitment tape (TMUC > Recruitment > Record footage). Not in builds.
    /// </summary>
    public class FootageRecorder : MonoBehaviour
    {
        [System.Serializable]
        public class Shot
        {
            public string slot, scene;
            public float seconds, fov = 58;
            public Vector3 from, to, lookFrom, lookTo;
            public bool crowd;
        }

        public List<Shot> shots = new List<Shot>();
        public string output;
        public int width = 768, height = 576, fps = 24;
        public System.Action<string> onDone;

        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            Time.captureFramerate = fps;
            var counters = new Dictionary<string, int>();
            var rt = new RenderTexture(width, height, 24) { antiAliasing = 4 };
            rt.Create();
            var img = new Texture2D(width, height, TextureFormat.RGB24, false);
            string log = "";
            foreach (var s in shots)
            {
                if (SceneManager.GetActiveScene().name != s.scene)
                {
                    SceneManager.LoadScene(s.scene);
                    crowdSpawned = false;
                    for (int i = 0; i < 70; i++) yield return null;            // ~3 s of game time: rooms settle, haze prewarms
                    yield return new WaitForSecondsRealtime(1.8f);           // GameSession prepares the room on real time
                    for (int i = 0; i < 4; i++) yield return null;
                }
                if (s.crowd && !crowdSpawned)
                {
                    FootageCrowd.Spawn();
                    crowdSpawned = true;
                    for (int i = 0; i < 12; i++) yield return null;
                }
                var cam = Rig();
                string dir = Path.Combine(output, s.slot);
                Directory.CreateDirectory(dir);
                if (!counters.ContainsKey(s.slot)) counters[s.slot] = 0;
                int frames = Mathf.RoundToInt(s.seconds * fps);
                for (int f = 0; f < frames; f++)
                {
                    HideHud();
                    float t = frames > 1 ? f / (float)(frames - 1) : 0;
                    t = t * t * (3 - 2 * t);
                    cam.transform.position = Vector3.Lerp(s.from, s.to, t);
                    cam.transform.LookAt(Vector3.Lerp(s.lookFrom, s.lookTo, t));
                    cam.fieldOfView = s.fov;
                    cam.targetTexture = rt;
                    RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                    var active = RenderTexture.active; RenderTexture.active = rt;
                    img.ReadPixels(new Rect(0, 0, width, height), 0, 0); img.Apply(false);
                    RenderTexture.active = active; cam.targetTexture = null;
                    File.WriteAllBytes(Path.Combine(dir, counters[s.slot].ToString("0000") + ".jpg"), img.EncodeToJPG(92));
                    counters[s.slot]++;
                    yield return null;
                }
                log += s.slot + " " + s.scene + " " + frames + " frames\n";
            }
            Time.captureFramerate = 0;
            rt.Release(); Destroy(img);
            onDone?.Invoke(log);
        }

        Camera rig;
        bool crowdSpawned;
        Camera Rig()
        {
            // Our own camera becomes Camera.main, so the haze, grading and goggles logic follow it.
            foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                if (c != rig && c.enabled && c.CompareTag("MainCamera")) { c.enabled = false; c.tag = "Untagged"; }
            if (!rig)
            {
                var go = new GameObject("Footage Camera");
                DontDestroyOnLoad(go);
                rig = go.AddComponent<Camera>();
                rig.nearClipPlane = 0.05f; rig.farClipPlane = 1000;
                var data = rig.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            }
            rig.tag = "MainCamera";
            rig.enabled = true;
            return rig;
        }

        static void HideHud()
        {
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == "Shift objective" || t.name == "Goggles Hint") t.gameObject.SetActive(false);
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.enabled = false;
        }
    }
}
#endif
