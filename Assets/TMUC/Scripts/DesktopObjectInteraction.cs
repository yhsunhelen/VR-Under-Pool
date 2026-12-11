using UnityEngine;
using UnityEngine.InputSystem;

namespace TMUC
{
    // Desktop testing uses the same task objects and release checks as VR.
    public class DesktopObjectInteraction : MonoBehaviour
    {
        public static Rigidbody HeldBody { get; private set; }
        Camera view;
        float distance;
        bool wasKinematic;
        Quaternion rotation;
        Vector3 grabOffset;
        void Start() { view = GetComponentInChildren<Camera>(); }
        static bool pilot;
        /// <summary>Editor demo recording only: hold this body as if the mouse had grabbed it (until ForceRelease).</summary>
        public static void PilotHold(Rigidbody body)
        {
            var d = FindAnyObjectByType<DesktopObjectInteraction>(); if (!d || !body) return;
            d.Release(); HeldBody = body; pilot = true; d.wasKinematic = body.isKinematic;
            if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            body.isKinematic = true;
        }
        void Update()
        {
            if (pilot) return;   // the demo autopilot is holding something; ShiftTasks or the pilot lets go
            var mouse = Mouse.current;
            if (!view || mouse == null) return;
            if (GameSession.Paused || DesktopFallback.HeadsetTracked()) { Release(); return; }
            if (mouse.leftButton.wasPressedThisFrame && !HeldBody)
            {
                var ray = view.ScreenPointToRay(mouse.position.ReadValue());
                if (Physics.Raycast(ray, out var hit, 18f, ~0, QueryTriggerInteraction.Ignore))
                {
                    var body = hit.rigidbody;
                    var role = body ? body.GetComponent<TMUCRole>() : null;
                    if (body && role && role.role != null && role.role.StartsWith("grab_") && !GameInteractionState.IsHeld(body) && GameInteractionState.CanTake(body))
                    {
                        HeldBody = body; wasKinematic = body.isKinematic;
                        if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
                        body.isKinematic = true; rotation = body.rotation;
                        distance = hit.distance;
                        grabOffset = body.position - hit.point;
                    }
                }
            }
            if (HeldBody)
            {
                if (!mouse.leftButton.isPressed) { Release(); return; }
                distance = Mathf.Clamp(distance + mouse.scroll.ReadValue().y * .004f, .7f, 18f);
                var ray = view.ScreenPointToRay(mouse.position.ReadValue());
                HeldBody.MovePosition(ray.origin + ray.direction * distance + grabOffset);
                HeldBody.MoveRotation(rotation);
            }
        }
        /// <summary>Drops whatever is held (used when the stone snatches an item back).</summary>
        public static void ForceRelease() { var d = FindAnyObjectByType<DesktopObjectInteraction>(); if (d) d.Release(); }
        void Release()
        {
            pilot = false;
            if (!HeldBody) return;
            var body = HeldBody; HeldBody = null;
            // LevelFloat resumes its own tether/float logic after release.
            var floating = body.GetComponent<LevelFloat>();
            body.isKinematic = wasKinematic && !(floating && floating.enabled);
            if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        }
        void OnDisable() { Release(); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { HeldBody = null; pilot = false; }
    }
}
