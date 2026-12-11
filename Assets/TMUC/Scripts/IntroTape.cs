using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace TMUC
{
    /// <summary>
    /// Plays the Dawn Aquatic Center recruitment tape on the training TV in Corridor_00_Intro once a run
    /// has started (START NEW GAME reloads the corridor). The screen spill light follows the tape's lighting
    /// timeline, and the tape pauses with the game menu. Clip and timeline live in Resources.
    /// Pointing a controller at the TV and pulling the trigger (or touching it, or clicking it on desktop)
    /// plays the tape again from the start.
    /// </summary>
    [RequireComponent(typeof(VideoPlayer), typeof(AudioSource))]
    public class IntroTape : MonoBehaviour
    {
        [Serializable] class Frame { public float time = 0, brightness = 0; public bool power = false; }
        [Serializable] class Timeline { public int fps = 24; public Frame[] frames = null; }

        const string Scene = "Corridor_00_Intro", ScreenName = "Intro_TrainingTV_Screen";
        public static IntroTape Current { get; private set; }
        public bool Finished { get; private set; }
        public bool Playing => started && !Finished;
        public static int Replays { get; private set; }
        BoxCollider hit; TextMeshPro prompt; LineRenderer pointer; bool hovered;
        Renderer screen; Material screenMat, original; RenderTexture rt;
        VideoPlayer player; AudioSource audioSource; Light spill; Timeline timeline;
        bool started, pausedByMenu;
        float delay = 1.6f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (s.name != Scene || Current) return;
            var clip = Resources.Load<VideoClip>("TMUC_RecruitmentTape");
            if (!clip) { Debug.LogWarning("[TMUC] Recruitment tape missing from Resources"); return; }
            GameObject screenGo = null;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.name == ScreenName) { screenGo = r.gameObject; break; }
            if (!screenGo) { Debug.LogWarning("[TMUC] " + ScreenName + " not found"); return; }
            var go = new GameObject("Recruitment Tape");
            go.transform.position = screenGo.GetComponent<Renderer>().bounds.center;
            SceneManager.MoveGameObjectToScene(go, s);
            var tape = go.AddComponent<IntroTape>();
            tape.screen = screenGo.GetComponent<Renderer>();
            tape.Setup(clip);
        }

        void Setup(VideoClip clip)
        {
            Current = this;
            rt = new RenderTexture(768, 576, 0, RenderTextureFormat.ARGB32) { name = "Recruitment Tape RT" }; rt.Create(); Clear();
            player = GetComponent<VideoPlayer>(); audioSource = GetComponent<AudioSource>();
            player.playOnAwake = false; player.isLooping = false; player.waitForFirstFrame = true; player.skipOnDrop = true;
            player.renderMode = VideoRenderMode.RenderTexture; player.targetTexture = rt; player.clip = clip;
            audioSource.playOnAwake = false; audioSource.spatialBlend = 1; audioSource.minDistance = 1.2f; audioSource.maxDistance = 16;
            audioSource.rolloffMode = AudioRolloffMode.Logarithmic; audioSource.volume = 1;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource; player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true); player.SetTargetAudioSource(0, audioSource);
            player.loopPointReached += _ => End();
            player.prepareCompleted += p => { if (!Finished) p.Play(); };
            player.errorReceived += (_, msg) => { Debug.LogError("[TMUC] Tape: " + msg); End(); };
            var json = Resources.Load<TextAsset>("TMUC_RecruitmentTape_light");
            if (json) timeline = JsonUtility.FromJson<Timeline>(json.text);
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            original = screen.sharedMaterial;
            screenMat = new Material(shader) { name = "Recruitment Tape Screen" };
            screenMat.mainTexture = rt;
            if (screenMat.HasProperty("_BaseMap")) screenMat.SetTexture("_BaseMap", rt);
            if (screenMat.HasProperty("_BaseColor")) screenMat.SetColor("_BaseColor", Color.white);
            screen.sharedMaterial = screenMat;
            var l = new GameObject("Tape Screen Spill"); l.transform.SetParent(transform, false);
            // push the spill light out of the screen, towards the corridor
            Vector3 n = screen.transform.forward; var cam = Camera.main;
            if (cam && Vector3.Dot(cam.transform.position - transform.position, n) < 0) n = -n;
            l.transform.position = transform.position + n * 0.35f;
            spill = l.AddComponent<Light>(); spill.type = LightType.Point; spill.range = 4.5f; spill.intensity = 0;
            spill.color = new Color(.62f, .86f, .8f); spill.shadows = LightShadows.None;

            // click / point target covering the screen
            var b = screen.bounds;
            var hg = new GameObject("TV replay target"); hg.transform.SetParent(transform, false); hg.transform.position = b.center;
            hit = hg.AddComponent<BoxCollider>(); hit.isTrigger = true; hit.size = b.size + Vector3.one * .06f;
            prompt = TMUCUI.Text("TV prompt", transform, Vector3.zero, .42f, new Vector2(1.3f, .3f));
            prompt.transform.position = b.center + Vector3.up * (b.extents.y + .16f) + n * .05f;
            TMUCUI.Outline(prompt, .32f); prompt.fontStyle = FontStyles.Bold; prompt.text = "";
            pointer = new GameObject("TV pointer").AddComponent<LineRenderer>(); pointer.transform.SetParent(transform, false);
            pointer.positionCount = 2; pointer.widthMultiplier = .006f; pointer.useWorldSpace = true; pointer.enabled = false;
            pointer.sharedMaterial = TMUCUI.PanelMaterial(new Color(.7f, 1f, .95f, .85f));
            Replays = 0;
        }

        public void Replay()
        {
            if (!player) return;
            Replays++; Finished = false; started = true; pausedByMenu = false;
            player.Stop(); Clear();
            player.Prepare();
            var src = GetComponent<AudioSource>(); if (src) src.PlayOneShot(TMUCUI.Chime(), .4f);
        }

        void Interaction()
        {
            hovered = false; pointer.enabled = false;
            if (GameSession.Paused || !hit) return;
            if (TMUCPointer.Pressed(hit, 8f, out hovered)) Replay();
            if (hovered && !TMUCUI.DesktopView)
                foreach (var ctl in new[] { TMUCPointer.Right, TMUCPointer.Left })
                    if (ctl && hit.Raycast(new Ray(ctl.position, ctl.forward), out var h, 8f))
                    { pointer.enabled = true; pointer.SetPosition(0, ctl.position); pointer.SetPosition(1, h.point); break; }
        }

        void Update()
        {
            var session = GameSession.Instance;
            bool inRun = session && session.InRun;
            if (inRun && !TitleScreen.Showing)
            {
                Interaction();
                if (prompt)
                {
                    var cam = Camera.main;
                    if (cam) { var f = prompt.transform.position - cam.transform.position; f.y = 0; if (f.sqrMagnitude > .01f) prompt.transform.rotation = Quaternion.LookRotation(f); }
                    bool vr = !TMUCUI.DesktopView;
                    string how = vr ? "POINT + TRIGGER" : "CLICK THE TV";
                    // nothing over the tape the first time it plays
                    prompt.text = Playing ? (Replays == 0 ? "" : "TRAINING TAPE  \u00b7  " + how + " TO RESTART") : how + " TO PLAY THE TAPE AGAIN";
                    prompt.color = hovered ? new Color(.55f, 1f, .9f) : new Color(.85f, 1f, .97f);
                    prompt.fontSize = hovered ? .47f : .42f;
                }
            }
            if (!started)
            {
                if (!inRun || GameSession.Paused || (session && session.IsLoading)) return;
                delay -= Time.unscaledDeltaTime; if (delay > 0) return;
                started = true; player.Prepare();
                return;
            }
            if (Finished) return;
            if (GameSession.Paused && player.isPlaying) { player.Pause(); pausedByMenu = true; }
            else if (!GameSession.Paused && pausedByMenu) { player.Play(); pausedByMenu = false; }
            if (timeline?.frames != null && timeline.frames.Length > 0 && player.isPrepared)
            {
                int i = Mathf.Clamp(Mathf.FloorToInt((float)player.time * timeline.fps), 0, timeline.frames.Length - 1);
                var f = timeline.frames[i];
                spill.intensity = f.power ? Mathf.Min(f.brightness, 1.1f) * 1.6f : 0;
            }
        }

        public void Stop() => End();
        void End() { Finished = true; if (player) player.Stop(); Clear(); if (spill) spill.intensity = 0; }
        void Clear() { if (!rt) return; var p = RenderTexture.active; RenderTexture.active = rt; GL.Clear(true, true, Color.black); RenderTexture.active = p; }
        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (screen && original) screen.sharedMaterial = original;
            if (rt) { rt.Release(); Destroy(rt); }
            if (screenMat) Destroy(screenMat);
        }
    }
}
