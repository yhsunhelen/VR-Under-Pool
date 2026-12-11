using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// The staff punch clock in the first corridor. Point at it and pull the trigger (desktop: click) to clock in
    /// for the night shift: a heavy stamp, and a time card that pops up above it. Part of the tutorial, so the
    /// "point and press" gesture is learned on something simple before the memory tiles need it.
    /// </summary>
    public class PunchClock : MonoBehaviour
    {
        public static bool ClockedIn { get; private set; }
        Collider hit; TextMeshPro label, card; AudioSource sfx; float cardAt = -10;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { ClockedIn = false; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (s.name != "Corridor_00_Intro") return;
            ClockedIn = false;
            foreach (var root in s.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Intro_PunchClock") { t.gameObject.AddComponent<PunchClock>(); return; }
        }

        void Start()
        {
            var rends = GetComponentsInChildren<Renderer>(); if (rends.Length == 0) { enabled = false; return; }
            var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
            var go = new GameObject("Punch clock target"); go.transform.SetParent(transform, false); go.transform.position = b.center;
            var box = go.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = b.size + Vector3.one * .12f; hit = box;
            label = TMUCUI.Text("Punch clock prompt", null, b.center + Vector3.up * (b.extents.y + .14f), .34f, new Vector2(1f, .2f));
            SceneManager.MoveGameObjectToScene(label.gameObject, gameObject.scene);
            TMUCUI.Outline(label, .3f); label.fontStyle = FontStyles.Bold; label.alpha = 0;
            card = TMUCUI.Text("Time card", null, b.center + Vector3.up * (b.extents.y + .38f), .5f, new Vector2(1.2f, .4f));
            SceneManager.MoveGameObjectToScene(card.gameObject, gameObject.scene);
            TMUCUI.Outline(card, .3f); card.alpha = 0;
            card.text = "CLOCKED IN\n<size=70%>OCT 29  21:50   X. CHEN</size>";
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 1; sfx.minDistance = .6f; sfx.maxDistance = 10;
            sfx.clip = Stamp();
        }

        void Update()
        {
            if (!hit || TitleScreen.Showing || !(GameSession.Instance && GameSession.Instance.InRun)) return;
            bool pressed = TMUCPointer.Pressed(hit, 6f, out bool hovered);
            if (pressed) { ClockedIn = true; cardAt = Time.time; sfx.Play(); }
            var cam = Camera.main; if (!cam) return;
            float near = Vector3.Distance(cam.transform.position, hit.bounds.center);
            label.alpha = Mathf.MoveTowards(label.alpha, ClockedIn ? 0 : hovered ? 1 : near < 3f ? .6f : 0, Time.deltaTime * 3);
            label.text = (TMUCUI.DesktopView ? "CLICK" : "TRIGGER") + ":  CLOCK IN";
            label.color = new Color(hovered ? .6f : 1f, 1f, hovered ? .9f : 1f, label.alpha);
            float c = Time.time - cardAt;
            card.alpha = c < 4 ? Mathf.Clamp01(c * 4) * Mathf.Clamp01((4 - c) / .8f) : 0;
            card.transform.localScale = Vector3.one * (1 + .25f * Mathf.Exp(-c * 6));
            foreach (var t in new[] { label.transform, card.transform })
            { var f = t.position - cam.transform.position; f.y = 0; if (f.sqrMagnitude > .01f) t.rotation = Quaternion.LookRotation(f); }
        }

        static AudioClip Stamp()
        {
            const int sr = 24000; var s = new float[sr / 2]; var r = new System.Random(8);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)sr;
                float thunk = Mathf.Sin(2 * Mathf.PI * 95 * t) * Mathf.Exp(-t * 22);
                float clack = ((float)r.NextDouble() * 2 - 1) * Mathf.Exp(-t * 70) * .6f;
                float bell = t > .12f ? Mathf.Sin(2 * Mathf.PI * 1250 * (t - .12f)) * Mathf.Exp(-(t - .12f) * 14) * .25f : 0;   // the little bell of an old time clock
                s[i] = (thunk + clack + bell) * .8f;
            }
            var c = AudioClip.Create("Punch clock", s.Length, 1, sr, false); c.SetData(s, 0); return c;
        }
    }
}
