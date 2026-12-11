using Oculus.Interaction;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace TMUC
{
    public static class GameInteractionState
    {
        /// <summary>Optional rule that makes some bodies impossible to pick up right now (level 2 memory items).</summary>
        public static System.Func<Rigidbody, bool> Blocked;
        /// <summary>Items that cannot be taken at all right now (e.g. the slippers before the memory tiles bring them down).</summary>
        public static readonly System.Collections.Generic.HashSet<Rigidbody> Locked = new System.Collections.Generic.HashSet<Rigidbody>();
        public static bool CanTake(Rigidbody b) => b && !Locked.Contains(b) && !(Blocked != null && Blocked(b));
        public static bool IsHeld(Rigidbody body)
        {
            if (!body) return false;
            var meta = body.GetComponent<Grabbable>();
            var xr = body.GetComponent<XRGrabInteractable>();
            return (meta && meta.GrabPoints.Count > 0) || (xr && xr.isSelected) || DesktopObjectInteraction.HeldBody == body;
        }
    }
}
