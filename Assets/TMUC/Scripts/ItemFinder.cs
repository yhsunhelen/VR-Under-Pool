using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// A quiet helper for players who are stuck: B on the right controller (desktop: G) makes every item still to be
    /// returned glow for a few seconds: a pulsing halo that shows through walls and a soft light on the item.
    /// Deliberately not mentioned in any hint.
    /// </summary>
    public class ItemFinder : MonoBehaviour
    {
        const float Duration = 5f;
        readonly List<(Rigidbody body, Transform halo, Material mat, Light light)> marks = new List<(Rigidbody, Transform, Material, Light)>();
        float until; bool bWas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (!GameProgress.IsGameScene(s.name)) return;
            var go = new GameObject("Item Finder"); SceneManager.MoveGameObjectToScene(go, s); go.AddComponent<ItemFinder>();
        }

        bool Pressed()
        {
            if (TMUCUI.DesktopView) return Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame;
            bool b = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.RightHand).TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out bool v) && v;
            bool p = b && !bWas; bWas = b; return p;
        }

        void Update()
        {
            if (!GameSession.Paused && Pressed()) Show();
            float left = until - Time.unscaledTime;
            var cam = Camera.main;
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var (body, halo, mat, light) = marks[i];
                bool alive = left > 0 && body && body.gameObject.activeInHierarchy;
                if (!alive) { if (halo) Destroy(halo.gameObject); if (light) Destroy(light.gameObject); marks.RemoveAt(i); continue; }
                float pulse = .6f + .4f * Mathf.Sin(Time.unscaledTime * 6 + i);
                float fade = Mathf.Clamp01(left / .8f) * Mathf.Clamp01((Duration - left) / .25f);
                halo.position = body.worldCenterOfMass;
                if (cam) { halo.rotation = Quaternion.LookRotation(halo.position - cam.transform.position); float d = Vector3.Distance(cam.transform.position, halo.position); halo.localScale = Vector3.one * Mathf.Clamp(d * .07f, .35f, 1.2f); }
                mat.SetColor("_Color", new Color(1f, .9f, .55f, .8f * pulse * fade));
                light.transform.position = body.worldCenterOfMass + Vector3.up * .3f; light.intensity = 2.5f * pulse * fade;
            }
        }

        void Show()
        {
            until = Time.unscaledTime + Duration;
            if (marks.Count > 0) return;
            var targets = new List<Rigidbody>();
            var tasks = FindAnyObjectByType<ShiftTasks>();
            if (tasks) foreach (var it in tasks.items) if (it.body && !it.done && it.body.gameObject.activeInHierarchy && (ShiftTasks.AutoReturn ? true : (!ShiftTasks.SingleTask || tasks.Key == null || it.role == "grab_lost_item"))) targets.Add(it.body);
            foreach (var p in FindObjectsByType<PracticeItem>(FindObjectsSortMode.None)) if (p.TryGetComponent<Rigidbody>(out var rb)) targets.Add(rb);
            foreach (var b in targets)
            {
                var mat = TMUCUI.PanelMaterial(new Color(1f, .9f, .55f, 0), .08f, true, Color.white, 0, 3150);
                mat.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always);   // seen through walls
                var halo = TMUCUI.Quad("Finder halo", transform, Vector3.zero, Vector2.one, mat).transform;
                var l = new GameObject("Finder light").AddComponent<Light>(); l.transform.SetParent(transform, false);
                l.type = LightType.Point; l.range = 2.2f; l.color = new Color(1f, .85f, .55f); l.shadows = LightShadows.None;
                marks.Add((b, halo, mat, l));
            }
        }
    }
}
