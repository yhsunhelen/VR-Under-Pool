using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// Level 2, the pool that is still full in the real world. Its water hides the floats on the basin floor, and
    /// what is in the water cannot be taken (WaterRule). Through the goggles the pool is dry and overgrown and the
    /// floats can be picked up. The stone at the bottom wants everything back: carrying any item into its reach
    /// makes the roots snatch it out of the player's grip and throw it down beside the stone.
    /// </summary>
    public class MemoryPool : MonoBehaviour
    {
        const string Scene = "PoolHall_L2";
        const float Reach = 2.0f, Warn = 3.4f;
        public static float Weight => GogglesWorld.Weight;

        readonly Dictionary<Rigidbody, MonoBehaviour[]> interactables = new Dictionary<Rigidbody, MonoBehaviour[]>();
        readonly Dictionary<Rigidbody, float> lastDistance = new Dictionary<Rigidbody, float>();
        readonly Dictionary<Rigidbody, float> lockedUntil = new Dictionary<Rigidbody, float>();
        ShiftTasks tasks; Transform meteor; Light danger; AudioSource sfx; AudioClip snatchClip;
        Transform hintRoot; TextMeshPro hintHead, hintBody;
        bool usedVision, grabbedMemory; float usedTime, hintTimer, snatchedAt = -10;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (s.name != Scene) return;
            var go = new GameObject("Memory Pool"); SceneManager.MoveGameObjectToScene(go, s); go.AddComponent<MemoryPool>();
        }

        IEnumerator Start()
        {
            yield return null;
            tasks = FindAnyObjectByType<ShiftTasks>();
            if (tasks)
                foreach (var it in tasks.items)
                    if (it.body)
                        interactables[it.body] = it.body.GetComponentsInChildren<MonoBehaviour>(true)
                            .Where(b => b is Oculus.Interaction.IInteractableView && b.enabled).ToArray();
            var m = GameObject.Find(ColourNames.Meteorite); if (m) meteor = m.transform;

            BuildAudio(); BuildHint();
            if (meteor)
            {
                danger = new GameObject("Stone danger glow").AddComponent<Light>(); danger.transform.SetParent(transform, false);
                danger.transform.position = meteor.position + Vector3.up * .9f;
                danger.type = LightType.Point; danger.color = new Color(1f, .25f, .75f); danger.range = 5.5f; danger.intensity = 0; danger.shadows = LightShadows.None;
            }
            Debug.Log("[TMUC] Memory pool: stone " + (meteor ? "found" : "MISSING"));
        }

        void Update()
        {
            if (GogglesWorld.Weight > .9f) { usedTime += Time.deltaTime; if (usedTime > .8f) usedVision = true; }
            if (tasks) foreach (var it in tasks.items) if (it.body && GameInteractionState.IsHeld(it.body) && (it.role == "grab_return_zone" || it.role == "grab_lost_item")) grabbedMemory = true;
            Stone();
            Hint();
        }

        void Stone()
        {
            if (!meteor || tasks == null) return;
            float closest = 99;
            foreach (var it in tasks.items)
            {
                var body = it.body; if (!body || it.done) continue;
                var d3 = body.worldCenterOfMass - meteor.position; d3.y = 0; float d = d3.magnitude;
                bool held = GameInteractionState.IsHeld(body);
                float last = lastDistance.TryGetValue(body, out var l) ? l : 99; lastDistance[body] = d;
                if (!held) continue;
                closest = Mathf.Min(closest, d);
                if (d < Reach && last >= Reach && Time.time - snatchedAt > .5f) StartCoroutine(Snatch(body));
            }
            float warn = Mathf.Clamp01((Warn - closest) / (Warn - Reach));
            float flash = Mathf.Clamp01(1 - (Time.time - snatchedAt) / .8f);
            if (danger) danger.intensity = warn * 3.5f * (.8f + .2f * Mathf.Sin(Time.time * 18)) + flash * 9;
            warning = warn > .05f;
        }
        bool warning;

        IEnumerator Snatch(Rigidbody body)
        {
            snatchedAt = Time.time; hintTimer = 0;
            lockedUntil[body] = Time.time + .7f;
            if (interactables.TryGetValue(body, out var list)) foreach (var b in list) if (b) b.enabled = false;
            StartCoroutine(Unlock(list));
            if (DesktopObjectInteraction.HeldBody == body) DesktopObjectInteraction.ForceRelease();
            if (sfx && snatchClip) sfx.PlayOneShot(snatchClip, .9f);
            yield return new WaitForFixedUpdate();
            // thrown down beside the stone, on the side it came from
            var from = body.worldCenterOfMass - meteor.position; from.y = 0;
            var land = meteor.position + (from.sqrMagnitude > .01f ? from.normalized : Vector3.forward) * 1.25f + Vector3.up * .25f;
            body.isKinematic = false;
            const float T = .75f;
            body.linearVelocity = (land - body.worldCenterOfMass) / T - .5f * Physics.gravity * T;
            body.angularVelocity = Random.insideUnitSphere * 6;
            Debug.Log("[TMUC] The stone snatched " + body.name);
        }

        IEnumerator Unlock(MonoBehaviour[] list)
        {
            yield return new WaitForSeconds(.7f);
            if (list != null) foreach (var b in list) if (b) b.enabled = true;
        }

        void BuildAudio()
        {
            const int sr = 24000; System.Random rng;

            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0; sfx.playOnAwake = false;
            var c = new float[sr * 9 / 10]; rng = new System.Random(3);
            for (int i = 0; i < c.Length; i++)
            {
                float t = i / (float)sr;
                float crack = ((float)rng.NextDouble() * 2 - 1) * (rng.NextDouble() < .25 ? 1 : 0) * Mathf.Exp(-t * 7);
                float thump = Mathf.Sin(2 * Mathf.PI * (70 - 40 * t) * t) * Mathf.Exp(-t * 5);
                float wet = Mathf.Sin(2 * Mathf.PI * (300 + 900 * Mathf.Exp(-t * 9)) * t) * Mathf.Exp(-t * 12) * .4f;
                c[i] = (crack * .5f + thump * .9f + wet) * .7f;
            }
            snatchClip = AudioClip.Create("Stone snatch", c.Length, 1, sr, false); snatchClip.SetData(c, 0);
        }

        Transform hintCard; float mutedUntil;
        void OnEnable() { HintSkip.Skipped += Mute; }
        void OnDisable() { HintSkip.Skipped -= Mute; }
        void Mute() { mutedUntil = Time.time + 25f; }
        void BuildHint()
        {
            hintRoot = new GameObject("Memory hint").transform; hintRoot.SetParent(transform, false);
            hintHead = TMUCUI.Text("Head", hintRoot, new Vector3(0, .09f, 0), .76f, new Vector2(2.2f, .26f));
            hintBody = TMUCUI.Text("Body", hintRoot, new Vector3(0, -.15f, 0), .56f, new Vector2(1.9f, .42f));
            hintCard = TMUCUI.Card(hintRoot, true);
            hintHead.fontStyle = FontStyles.Bold;
            foreach (var t in new[] { hintHead, hintBody }) { TMUCUI.Outline(t, .22f); TMUCUI.AlwaysOnTop(t); t.alpha = 0; }
        }

        void Hint()
        {
            var cam = Camera.main; if (!cam || !hintRoot) return;
            bool vr = !TMUCUI.DesktopView;
            string key = vr ? "Press X or A" : "Press F";
            string head = null, body = null;
            hintTimer += Time.deltaTime;
            if (Time.time - snatchedAt < 3) { head = "THE STONE TOOK IT BACK"; body = "Carry things around the stone, never past it"; }
            else if (warning) { head = "THE STONE WANTS IT BACK"; body = "Keep away from the stone"; }
            else if (!usedVision && hintTimer > 2) { head = "THE FLOATS ARE UNDER THE WATER"; body = "What is in the water can't be taken.\n" + key + " to put on the goggles"; }
            else if (usedVision && !grabbedMemory && Weight > .5f) { head = "THROUGH THE GOGGLES THE POOL IS DRY"; body = "Grab them now.\nTake the goggles off and the water comes back."; }
            if (Time.time < mutedUntil && Time.time - snatchedAt >= 3 && !warning) head = null;   // hidden by the player for a while (danger warnings still show)
            float target = head != null && !GameSession.Paused ? 1 : 0;
            hintHead.alpha = Mathf.MoveTowards(hintHead.alpha, target, Time.deltaTime * 3); hintBody.alpha = hintHead.alpha;
            if (head != null) { hintHead.text = head; hintBody.text = body + "\n<size=65%><color=#9FD8D0>" + Hints.SkipKey + ": hide</color></size>"; }
            TMUCUI.FitCard(hintCard, hintHead.alpha, hintHead, hintBody);
            var f = TMUCUI.FlatForward(cam.transform);
            var pos = cam.transform.position + f * 1.3f + Vector3.down * .32f;   // below the job board, in front of the hands
            float k = 1 - Mathf.Exp(-Time.deltaTime * 3);
            hintRoot.position = hintRoot.position == Vector3.zero ? pos : Vector3.Lerp(hintRoot.position, pos, k);
            var look = hintRoot.position - cam.transform.position; look.y = 0;
            if (look.sqrMagnitude > .01f) hintRoot.rotation = Quaternion.LookRotation(look);
        }


    }

    static class ColourNames { public const string Meteorite = "Colour_Meteorite"; }
}
