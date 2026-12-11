using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>Player-only water contact, footsteps and depth-dependent sound. Does not call
    /// WaterRipples.Splash, so item/hand ripple history and object buoyancy are preserved.</summary>
    public class PlayerWaterInteraction : MonoBehaviour
    {
        public float strideLength = 0.55f;
        public float fullDepth = 1.2f;
        public float minimumWalkingSpeed = 0.08f;
        public float teleportDistance = 2.5f;
        WaterRipples water;
        Transform previousCamera;
        Vector3 previousPosition;
        float distanceSinceStep;
        float audioImmersion;
        bool wet, initialized;
        int slot, foot;
        Vector4 strengths;
        AudioSource steps, movement;
        AudioLowPassFilter stepFilter, movementFilter;
        AudioClip shallowClip, deepClip, entryClip;
        DesktopRig desktop;
        static readonly int StrengthsId = Shader.PropertyToID("_PlayerRippleStrengths");
        static readonly int[] RippleIds = {
            Shader.PropertyToID("_PlayerRipple0"), Shader.PropertyToID("_PlayerRipple1"),
            Shader.PropertyToID("_PlayerRipple2"), Shader.PropertyToID("_PlayerRipple3") };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "PoolHall_L1" && !FindAnyObjectByType<PlayerWaterInteraction>())
                new GameObject("Player Water Interaction").AddComponent<PlayerWaterInteraction>();
        }

        void Awake()
        {
            foreach (int id in RippleIds) Shader.SetGlobalVector(id, Vector4.zero);
            Shader.SetGlobalVector(StrengthsId, Vector4.zero);
            steps = NewAudio("Player Water Steps", out stepFilter);
            movement = NewAudio("Player Water Movement", out movementFilter);
            shallowClip = Resources.Load<AudioClip>("TMUCPlayerWater/Walk_Shallow");
            deepClip = Resources.Load<AudioClip>("TMUCPlayerWater/Walk_Deep");
            // Soft swell-in swish; the original Water_Enter has a hard transient that reads as an impact.
            entryClip = Resources.Load<AudioClip>("TMUCPlayerWater/Water_Enter_Soft");
            if (!entryClip) entryClip = Resources.Load<AudioClip>("TMUCPlayerWater/Water_Enter");
            movement.clip = Resources.Load<AudioClip>("TMUCPlayerWater/Wade_Loop");
            movement.loop = true;
            movement.volume = 0f;
            if (movement.clip) movement.Play();
            if (!shallowClip || !deepClip || !entryClip || !movement.clip)
                Debug.LogWarning("[TMUC] Some player water audio clips are missing.");
        }

        AudioSource NewAudio(string name, out AudioLowPassFilter filter)
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.minDistance = 1.5f;
            source.maxDistance = 10f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.dopplerLevel = 0f;
            filter = child.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = 6000f;
            return source;
        }

        void LateUpdate()
        {
            if (!water) water = FindFirstObjectByType<WaterRipples>();
            Camera camera = Camera.main;
            if (!water || !camera) { ResetContact(); return; }
            Vector3 head = camera.transform.position;
            var controller = camera.GetComponentInParent<CharacterController>();
            DesktopRig currentDesktop = camera.GetComponentInParent<DesktopRig>();
            if (desktop != currentDesktop)
            {
                if (desktop) desktop.waterMovementMultiplier = 1f;
                desktop = currentDesktop;
            }
            float feetY = head.y - 1.6f;
            if (controller && controller.enabled) feetY = controller.bounds.min.y;
            else
                foreach (var behaviour in camera.GetComponentsInParent<MonoBehaviour>())
                    if (behaviour && behaviour.GetType().Name == "XROrigin")
                        feetY = behaviour.transform.position.y;
            Bounds bounds = water.water;
            float surface = bounds.max.y;
            bool inside = head.x >= bounds.min.x && head.x <= bounds.max.x
                && head.z >= bounds.min.z && head.z <= bounds.max.z;
            float depth = inside ? Mathf.Max(0f, surface - feetY) : 0f;
            // Hysteresis prevents repeated splash sounds at the shoreline.
            bool nowWet = inside && depth > (wet ? 0.015f : 0.04f);
            Vector3 contact = new Vector3(head.x, surface + 0.01f, head.z);
            transform.position = contact;
            if (previousCamera != camera.transform || !initialized)
            {
                previousCamera = camera.transform;
                previousPosition = head;
                initialized = true;
                wet = nowWet;
                distanceSinceStep = 0f;
            }
            Vector3 delta = head - previousPosition;
            previousPosition = head;
            float horizontalDistance = new Vector2(delta.x, delta.z).magnitude;
            bool teleported = delta.magnitude > teleportDistance;
            float speed = teleported ? 0f : horizontalDistance / Mathf.Max(Time.deltaTime, 0.001f);
            float immersion = Mathf.Clamp01(depth / Mathf.Max(fullDepth, 0.01f));
            // Smooth the mix independently of contact/ripple detection so shoreline changes do not click.
            float blend = 1f - Mathf.Exp(-Time.deltaTime / 0.4f);
            audioImmersion = Mathf.Lerp(audioImmersion, immersion, blend);
            float headUnder = inside && head.y < surface ? 1f : 0f;
            float cutoff = headUnder > 0f ? 850f : Mathf.Lerp(6000f, 2400f, audioImmersion);
            stepFilter.cutoffFrequency = Mathf.Lerp(stepFilter.cutoffFrequency, cutoff, blend);
            movementFilter.cutoffFrequency = Mathf.Lerp(movementFilter.cutoffFrequency, cutoff, blend);
            movement.pitch = Mathf.Lerp(1f, 0.88f, audioImmersion);
            float targetVolume = nowWet && speed > minimumWalkingSpeed
                ? Mathf.Lerp(0.06f, 0.16f, audioImmersion) * Mathf.Clamp01(speed / 1.5f) : 0f;
            movement.volume = Mathf.Lerp(movement.volume, targetVolume, blend);
            if (targetVolume == 0f && movement.volume < .0005f) movement.volume = 0f;
            if (desktop) desktop.waterMovementMultiplier = nowWet ? Mathf.Lerp(0.9f, 0.5f, immersion) : 1f;

            if (nowWet != wet)
            {
                if (!teleported)
                {
                    Emit(contact, Mathf.Lerp(0.35f, 0.9f, immersion));
                    // Calm, not splashy: low level, near-natural pitch, a little variation so repeats don't stand out.
                    steps.pitch = (nowWet ? Mathf.Lerp(1f, 0.92f, audioImmersion) : 1.02f) + Random.Range(-0.015f, 0.015f);
                    if (entryClip) steps.PlayOneShot(entryClip, nowWet ? 0.14f : 0.08f);
                }
                distanceSinceStep = 0f;
            }
            wet = nowWet;
            if (!wet || teleported) { distanceSinceStep = 0f; return; }
            if (speed <= minimumWalkingSpeed) return;
            distanceSinceStep += horizontalDistance;
            if (distanceSinceStep < Mathf.Max(strideLength, 0.15f)) return;
            distanceSinceStep %= Mathf.Max(strideLength, 0.15f);
            foot = 1 - foot;
            Vector3 right = camera.transform.right;
            right.y = 0f;
            Vector3 at = contact + right.normalized * (foot == 0 ? -0.12f : 0.12f);
            at.x = Mathf.Clamp(at.x, bounds.min.x, bounds.max.x);
            at.z = Mathf.Clamp(at.z, bounds.min.z, bounds.max.z);
            Emit(at, Mathf.Lerp(0.25f, 0.8f, immersion) * Mathf.Clamp(speed, 0.4f, 1.4f));
            steps.pitch = Mathf.Lerp(1.02f, 0.9f, audioImmersion) + Random.Range(-0.02f, 0.02f);
            float volume = Mathf.Lerp(0.12f, 0.24f, audioImmersion) * Mathf.Clamp01(speed / 1.2f);
            if (shallowClip) steps.PlayOneShot(shallowClip, volume * (1f - audioImmersion));
            if (deepClip) steps.PlayOneShot(deepClip, volume * audioImmersion);
        }

        void Emit(Vector3 position, float strength)
        {
            Shader.SetGlobalVector(RippleIds[slot], new Vector4(position.x, position.y, position.z, Time.time));
            strengths[slot] = strength;
            Shader.SetGlobalVector(StrengthsId, strengths);
            slot = (slot + 1) % RippleIds.Length;
        }

        void ResetContact()
        {
            if (movement) movement.volume = 0f;
            if (desktop) desktop.waterMovementMultiplier = 1f;
            initialized = false;
            wet = false;
            audioImmersion = 0f;
        }

        void OnDisable()
        {
            ResetContact();
            foreach (int id in RippleIds) Shader.SetGlobalVector(id, Vector4.zero);
            Shader.SetGlobalVector(StrengthsId, Vector4.zero);
        }
    }
}
