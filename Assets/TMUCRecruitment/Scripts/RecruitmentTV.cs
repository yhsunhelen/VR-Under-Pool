using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Video;

namespace TMUC.Recruitment
{
    [RequireComponent(typeof(VideoPlayer), typeof(AudioSource))]
    public sealed class RecruitmentTV : MonoBehaviour
    {
        [Serializable] public sealed class Frame { public float time, brightness; public bool power; public string shot; }
        [Serializable] public sealed class Timeline { public int fps; public float duration; public Frame[] frames; }
        public Renderer screen;
        public Renderer powerIndicator;
        public Light screenSpill;
        public Light[] roomLights;
        public VideoClip film;
        public VideoClip reducedFlashFilm;
        public TextAsset lightingTimeline;
        public bool playOnStart = true;
        public bool reducedFlashes;
        [Range(0, 4)] public float spillIntensity = 1.5f;
        [Range(0, 1)] public float roomReaction = .08f;
        public UnityEvent onStarted = new UnityEvent();
        public UnityEvent onFinished = new UnityEvent();
        public UnityEvent onPlaybackError = new UnityEvent();
        VideoPlayer player;
        RenderTexture texture;
        Material screenMaterial, indicatorMaterial;
        Material originalScreen, originalIndicator;
        Timeline timeline;
        float[] roomBaseline;
        bool active, preparing;

        void Awake()
        {
            player = GetComponent<VideoPlayer>();
            player.playOnAwake = false; player.isLooping = false; player.waitForFirstFrame = true;
            player.skipOnDrop = true; player.renderMode = VideoRenderMode.RenderTexture;
            texture = new RenderTexture(768, 576, 0, RenderTextureFormat.ARGB32);
            texture.name = "Recruitment TV Runtime"; texture.Create(); ClearScreen();
            player.targetTexture = texture;
            var audioSource = GetComponent<AudioSource>();
            audioSource.playOnAwake = false; audioSource.spatialBlend = 1;
            audioSource.minDistance = .7f; audioSource.maxDistance = 12;
            audioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1; player.SetTargetAudioSource(0, audioSource);
            if (lightingTimeline) timeline = JsonUtility.FromJson<Timeline>(lightingTimeline.text);
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            if (screen && shader)
            {
                originalScreen = screen.sharedMaterial;
                screenMaterial = new Material(shader); screenMaterial.name = "Recruitment Screen Runtime";
                screenMaterial.mainTexture = texture;
                if (screenMaterial.HasProperty("_BaseMap")) screenMaterial.SetTexture("_BaseMap", texture);
                if (screenMaterial.HasProperty("_BaseColor")) screenMaterial.SetColor("_BaseColor", Color.white);
                screen.sharedMaterial = screenMaterial;
            }
            if (powerIndicator)
            {
                originalIndicator = powerIndicator.sharedMaterial;
                indicatorMaterial = new Material(originalIndicator);
                powerIndicator.sharedMaterial = indicatorMaterial;
            }
            roomBaseline = new float[roomLights == null ? 0 : roomLights.Length];
            for (int i = 0; i < roomBaseline.Length; i++) if (roomLights[i]) roomBaseline[i] = roomLights[i].intensity;
            player.prepareCompleted += Prepared; player.loopPointReached += Ended; player.errorReceived += Error;
            Power(false, 0);
        }
        void Start() { if (playOnStart) PlayRecruitment(); }
        public void PlayRecruitment()
        {
            if (active || preparing) return;
            var clip = reducedFlashes && reducedFlashFilm ? reducedFlashFilm : film;
            if (!clip || !screen) { Debug.LogError("RecruitmentTV needs a film and screen renderer.", this); onPlaybackError.Invoke(); return; }
            player.clip = clip; ClearScreen(); preparing = true; player.Prepare();
        }
        void Prepared(VideoPlayer source)
        {
            if (!preparing) return;
            preparing = false; active = true; source.Play(); onStarted.Invoke();
        }
        void Update()
        {
            if (!active || timeline == null || timeline.frames == null || timeline.frames.Length == 0) return;
            int index = Mathf.Clamp(Mathf.FloorToInt((float)player.time * timeline.fps), 0, timeline.frames.Length - 1);
            Frame frame = timeline.frames[index]; Power(frame.power, frame.brightness);
        }
        void Power(bool powered, float brightness)
        {
            float value = reducedFlashes ? Mathf.Min(brightness, .4f) : brightness;
            if (screenSpill) screenSpill.intensity = powered ? value * spillIntensity : 0;
            if (indicatorMaterial)
            {
                Color c = powered ? new Color(.08f, .65f, .25f) : Color.black;
                indicatorMaterial.color = c;
                indicatorMaterial.EnableKeyword("_EMISSION");
                if (indicatorMaterial.HasProperty("_EmissionColor")) indicatorMaterial.SetColor("_EmissionColor", c);
            }
            if (roomBaseline != null)
                for (int i = 0; i < roomBaseline.Length; i++) if (roomLights[i])
                    roomLights[i].intensity = roomBaseline[i] * (1 + (powered ? value * roomReaction : 0));
        }
        public void Skip() { if (active || preparing) Finish(true); }
        public void PowerOff()
        {
            if (preparing) { Finish(false); return; }
            if (!active) return;
            // Play the authored CRT shutdown instead of freezing the last frame.
            player.time = 60.5; player.Play();
        }
        public void TogglePower() { if (active || preparing) PowerOff(); else PlayRecruitment(); }
        public void Pause() { if (active) player.Pause(); }
        public void Resume() { if (active) player.Play(); }
        void Ended(VideoPlayer source) { Finish(true); }
        void Error(VideoPlayer source, string message)
        { Debug.LogError("Recruitment TV: " + message, this); Finish(false); onPlaybackError.Invoke(); }
        void Finish(bool notify)
        {
            active = preparing = false;
            if (player) player.Stop();
            ClearScreen(); Power(false, 0);
            if (notify) onFinished.Invoke();
        }
        void ClearScreen()
        {
            if (!texture) return;
            var previous = RenderTexture.active; RenderTexture.active = texture;
            GL.Clear(true, true, Color.black); RenderTexture.active = previous;
        }
        void OnDisable() { if (player) Finish(false); }
        void OnDestroy()
        {
            if (player) { player.prepareCompleted -= Prepared; player.loopPointReached -= Ended; player.errorReceived -= Error; }
            if (screen && originalScreen) screen.sharedMaterial = originalScreen;
            if (powerIndicator && originalIndicator) powerIndicator.sharedMaterial = originalIndicator;
            if (texture) { texture.Release(); Destroy(texture); }
            if (screenMaterial) Destroy(screenMaterial);
            if (indicatorMaterial) Destroy(indicatorMaterial);
        }
    }
}
