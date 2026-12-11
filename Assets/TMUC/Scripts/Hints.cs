using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>Short floating messages placed in the world next to the thing they are about (one at a time).</summary>
    public class Hints : MonoBehaviour
    {
        static Hints instance;
        TextMeshPro head, body; float until, shownAt; Vector3 at; Transform card;

        public static void Show(Vector3 position, string title, string line, float seconds = 3f)
        {
            if (!instance)
            {
                var go = new GameObject("Floating hint"); SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
                instance = go.AddComponent<Hints>();
                instance.head = TMUCUI.Text("Title", go.transform, new Vector3(0, .1f, 0), .86f, new Vector2(2.4f, .28f));
                instance.body = TMUCUI.Text("Line", go.transform, new Vector3(0, -.15f, 0), .6f, new Vector2(2.3f, .45f));
                instance.head.fontStyle = FontStyles.Bold;
                foreach (var t in new[] { instance.head, instance.body }) { TMUCUI.Outline(t, .25f); TMUCUI.AlwaysOnTop(t); }
                instance.card = TMUCUI.Card(go.transform, true);
            }
            instance.at = position; instance.until = Time.unscaledTime + seconds; instance.shownAt = Time.unscaledTime;
            instance.head.text = title; instance.body.text = line + "\n<size=65%><color=#9FD8D0>" + SkipKey + ": hide</color></size>";
        }

        public static void Dismiss() { if (instance) instance.until = Mathf.Min(instance.until, Time.unscaledTime + .3f); }
        /// <summary>The button that hides floating text: right stick click in VR, Space on the desktop.</summary>
        public static string SkipKey => TMUCUI.DesktopView ? "Space" : "Right stick click";
        void OnEnable() { HintSkip.Skipped += Dismiss; }
        void OnDisable() { HintSkip.Skipped -= Dismiss; }

        void Update()
        {
            var cam = Camera.main;
            float a = Mathf.Clamp01((Time.unscaledTime - shownAt) / .2f) * Mathf.Clamp01((until - Time.unscaledTime) / .5f);
            head.alpha = a; body.alpha = a * .9f;
            TMUCUI.FitCard(card, a, head, body);
            if (!cam || a <= 0) return;
            // keep it readable: never further than 3 m, always facing the player
            Vector3 eye = cam.transform.position, d = at - eye;
            Vector3 p = d.magnitude > 3f ? eye + d.normalized * 3f : at;
            transform.position = p;
            var f = p - eye; f.y = 0; if (f.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(f);
            transform.localScale = Vector3.one * Mathf.Clamp(Vector3.Distance(p, eye) / 2f, .5f, 1.4f);
        }
    }

    /// <summary>Watches the "hide this text" button and tells every floating text (hints, tutorial, pool hints) to step aside.</summary>
    public class HintSkip : MonoBehaviour
    {
        public static event System.Action Skipped;
        bool was;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install() { var go = new GameObject("TMUC Hint Skip"); DontDestroyOnLoad(go); go.AddComponent<HintSkip>(); }
        void Update()
        {
            bool down = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.RightHand).TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxisClick, out bool v) && v;
            bool key = UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.spaceKey.wasPressedThisFrame;
            if ((down && !was) || key) Skipped?.Invoke();
            was = down;
        }
    }
}
