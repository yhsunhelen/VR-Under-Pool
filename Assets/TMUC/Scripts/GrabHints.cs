using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// Explains a failed grab. When the player tries to take something that cannot be taken right now (VR: squeeze
    /// grip while pointing at it; desktop: click it), a short message appears next to it saying why and what helps.
    /// Also lengthens the headset's remote-grab reach (Meta ConicalFrustum max length 5 m -> 12 m).
    /// </summary>
    public class GrabHints : MonoBehaviour
    {
        bool lWas, rWas;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (!GameProgress.IsGameScene(s.name)) return;
            var go = new GameObject("Grab Hints"); SceneManager.MoveGameObjectToScene(go, s); go.AddComponent<GrabHints>();
            ExtendReach(s);
        }

        /// <summary>The remote grab cones on the rig were 5 m long: the pools are 16 m.</summary>
        static void ExtendReach(Scene s)
        {
            foreach (var root in s.GetRootGameObjects())
                foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!mb || mb.GetType().Name != "ConicalFrustum") continue;
                    var f = mb.GetType().GetField("_maxLength", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                    if (f != null && f.FieldType == typeof(float) && (float)f.GetValue(mb) < 12f) f.SetValue(mb, 12f);
                }
        }

        void Update()
        {
            if (GameSession.Paused) return;
            Rigidbody target = null; Vector3 at = default;
            if (TMUCUI.DesktopView)
            {
                var mouse = Mouse.current; var cam = Camera.main;
                if (mouse != null && cam && mouse.leftButton.wasPressedThisFrame && !DesktopObjectInteraction.HeldBody
                    && Physics.Raycast(cam.ScreenPointToRay(mouse.position.ReadValue()), out var h, 18f, ~0, QueryTriggerInteraction.Ignore))
                { target = h.rigidbody; at = h.point; }
            }
            else
            {
                bool Grip(UnityEngine.XR.XRNode n) => UnityEngine.XR.InputDevices.GetDeviceAtXRNode(n).TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out bool v) && v;
                bool l = Grip(UnityEngine.XR.XRNode.LeftHand), r = Grip(UnityEngine.XR.XRNode.RightHand);
                foreach (var (ctl, press) in new[] { (TMUCPointer.Left, l && !lWas), (TMUCPointer.Right, r && !rWas) })
                    if (press && ctl && Physics.SphereCast(ctl.position, .12f, ctl.forward, out var h, 14f, ~0, QueryTriggerInteraction.Ignore) && h.rigidbody)
                    { target = h.rigidbody; at = h.point; }
                lWas = l; rWas = r;
            }
            if (!target || GameInteractionState.IsHeld(target) || GameInteractionState.CanTake(target)) return;
            var role = target.GetComponent<TMUCRole>(); if (!role || role.role == null || !role.role.StartsWith("grab_")) return;
            string key = TMUCUI.DesktopView ? "F" : "X or A";
            if (GameInteractionState.Locked.Contains(target))
                Hints.Show(at, "OUT OF REACH", GogglesWorld.Owned ? "Put on the goggles (" + key + ") and look for a way up" : "Find another way", 2.5f);
            else if (WaterRule.Current && WaterRule.Current.InWater(target.worldCenterOfMass))
                Hints.Show(at, WaterRule.Current.Where, "What is in the water can't be taken." + (GogglesWorld.Owned ? "\nPut on the goggles (" + key + ")" : ""), 2.8f);
        }
    }
}
