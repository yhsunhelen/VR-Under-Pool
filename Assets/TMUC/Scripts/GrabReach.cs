using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit;

namespace TMUC
{
    /// <summary>
    /// VR remote grab you can push and pull. While something is held from a distance, the object sits on the
    /// controller's ray; moving the hand forward or back moves it along the ray five times as far (plus the hand itself), so a small
    /// reach sends it across the pool and a small pull brings it in. Let go and it keeps a little of that motion.
    /// Objects grabbed up close (in the hand) are left to the normal hand grab.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public class GrabReach : MonoBehaviour
    {
        const float Gain = 5f, Near = .45f, Min = .35f, Max = 14f;
        class Hold { public Rigidbody body; public Transform ctl; public float d; public Vector3 lastHand, lastPos; public Transform space; public Vector3 vel; public XRGrabInteractable xr; public Vector3 target; public bool live; }
        readonly List<Hold> holds = new List<Hold>();
        readonly HashSet<Rigidbody> near = new HashSet<Rigidbody>();
        Rigidbody[] bodies = new Rigidbody[0]; float refresh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (!GameProgress.IsGameScene(s.name)) return;
            var go = new GameObject("Grab Reach"); SceneManager.MoveGameObjectToScene(go, s); go.AddComponent<GrabReach>();
        }

        static readonly List<string> log = new List<string>(); static float lastNoGrip;
        static void Log(string line)
        {
            Debug.Log("[TMUC] Grab reach: " + line);
#if UNITY_EDITOR
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(Application.dataPath, "../TMUC_ColourChecks/grabreach.txt"), System.DateTime.Now.ToString("HH:mm:ss ") + line + "\n"); } catch { }
#endif
        }

        // The Meta rig moves grabbed things again just before rendering (its controller poses update in onBeforeRender),
        // which would undo the push/pull. Re-apply our position last: re-subscribing every frame keeps this callback at the end.
        void OnDisable() { Application.onBeforeRender -= BeforeRender; foreach (var h in holds) if (h.xr) h.xr.trackPosition = true; }
        void BeforeRender()
        {
            foreach (var h in holds)
                if (h.live && h.body) { h.body.transform.position = h.target; h.body.position = h.target; }
        }

        static readonly RaycastHit[] hits = new RaycastHit[16];
        static float WallDistance(Transform ctl, Rigidbody body)
        {
            Transform rig = Camera.main ? Camera.main.transform.root : null;
            int n = Physics.SphereCastNonAlloc(ctl.position, .12f, ctl.forward, hits, Max, ~0, QueryTriggerInteraction.Ignore);
            float best = Max;
            for (int i = 0; i < n; i++)
            {
                var col = hits[i].collider; if (!col) continue;
                if (col.attachedRigidbody == body || (rig && col.transform.IsChildOf(rig))) continue;
                if (col.attachedRigidbody && !col.attachedRigidbody.isKinematic) continue;   // loose items do not stop it
                if (hits[i].distance > 0 && hits[i].distance < best) best = hits[i].distance;
            }
            float r = 0; foreach (var c in body.GetComponentsInChildren<Collider>()) if (!c.isTrigger) r = Mathf.Max(r, c.bounds.extents.magnitude);
            return best - Mathf.Min(r, .5f) - .05f;
        }

        // Link does not always report gripButton; the analog grip value is reliable
        static bool Grip(UnityEngine.XR.XRNode n)
        {
            var dev = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(n);
            return (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.grip, out float g) && g > .45f)
                || (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.gripButton, out bool v) && v);
        }

        // Anything held is made kinematic so physics (floor, roots, other items) cannot shove it around in the hand;
        // on release it gets back its own setting plus the hand's motion.
        class Carry { public bool wasKinematic; public Vector3 last, vel; }
        readonly Dictionary<Rigidbody, Carry> carried = new Dictionary<Rigidbody, Carry>();
        void Steady()
        {
            foreach (var b in bodies)
            {
                if (!b) continue;
                bool held = GameInteractionState.IsHeld(b);
                if (held)
                {
                    if (!carried.TryGetValue(b, out var c)) { c = new Carry { wasKinematic = b.isKinematic, last = b.position }; carried[b] = c; }
                    var xr = b.GetComponent<XRGrabInteractable>();
                    bool xrVelocity = xr && xr.isSelected && xr.movementType == XRBaseInteractable.MovementType.VelocityTracking && !holds.Exists(h => h.body == b);
                    if (!b.isKinematic && !xrVelocity) { b.linearVelocity = Vector3.zero; b.angularVelocity = Vector3.zero; b.isKinematic = true; }
                    c.vel = Vector3.Lerp(c.vel, (b.position - c.last) / Mathf.Max(Time.deltaTime, 1e-3f), .35f); c.last = b.position;
                }
                else if (carried.TryGetValue(b, out var was))
                {
                    var c = was; carried.Remove(b);
                    var lf = b.GetComponent<LevelFloat>();
                    // tethered items that never left their hook stay hanging (LevelFloat decides); everything else is loose again
                    // Once let go, a thing falls: only an item still on its tether (LevelFloat) stays hanging. Its kinematic flag at
                    // pick-up time cannot be trusted, since the Meta grab already set it kinematic on the frame it was grabbed.
                    b.isKinematic = lf && !lf.Released;
                    if (!b.isKinematic) b.linearVelocity = Vector3.ClampMagnitude(c.vel, 4f);
                }
            }
        }

        void LateUpdate()
        {
            if (TMUCUI.DesktopView) return;   // desktop has its own scroll-wheel distance
            Application.onBeforeRender -= BeforeRender; Application.onBeforeRender += BeforeRender;
            if ((refresh -= Time.unscaledDeltaTime) <= 0)
            {
                refresh = 1;
                // every grabbable body, practice items included (no role needed)
                var list = new HashSet<Rigidbody>();
                foreach (var g in FindObjectsByType<Oculus.Interaction.Grabbable>(FindObjectsSortMode.None)) if (g.TryGetComponent<Rigidbody>(out var b)) list.Add(b);
                foreach (var g in FindObjectsByType<XRGrabInteractable>(FindObjectsSortMode.None)) if (g.TryGetComponent<Rigidbody>(out var b)) list.Add(b);
                bodies = new Rigidbody[list.Count]; list.CopyTo(bodies);
            }
            Steady();
            // new holds
            foreach (var b in bodies)
            {
                if (!b) continue;
                bool held = GameInteractionState.IsHeld(b);
                if (!held) { near.Remove(b); continue; }
                if (near.Contains(b) || holds.Exists(h => h.body == b)) continue;
                Transform best = null; float bestDot = -2;
                bool anyGrip = Grip(UnityEngine.XR.XRNode.RightHand) || Grip(UnityEngine.XR.XRNode.LeftHand);   // if neither reports, pick the hand pointing at it
                foreach (var (ctl, node) in new[] { (TMUCPointer.Right, UnityEngine.XR.XRNode.RightHand), (TMUCPointer.Left, UnityEngine.XR.XRNode.LeftHand) })
                {
                    if (!ctl || (anyGrip && !Grip(node))) continue;
                    float dot = Vector3.Dot(ctl.forward, (b.worldCenterOfMass - ctl.position).normalized);
                    if (dot > bestDot) { bestDot = dot; best = ctl; }
                }
                if (!best) { if (Time.time - lastNoGrip > 2) { lastNoGrip = Time.time; Log(b.name + " is held but no controller reports grip (L " + (TMUCPointer.Left ? TMUCPointer.Left.name : "none") + ", R " + (TMUCPointer.Right ? TMUCPointer.Right.name : "none") + ")"); } continue; }
                float d = Vector3.Distance(best.position, b.worldCenterOfMass);
                if (d < Near) { near.Add(b); Log(b.name + " held in the hand (" + d.ToString("F2") + " m): normal grab"); continue; }
                // XRI would keep snapping the object back onto its own 1:1 ray attach point after LateUpdate, so take position over
                var xr = b.GetComponent<XRGrabInteractable>(); if (xr) xr.trackPosition = false;
                holds.Add(new Hold { body = b, ctl = best, d = d, space = best.parent, lastHand = best.parent ? best.parent.InverseTransformPoint(best.position) : best.position, lastPos = b.position, xr = xr });
                Log(b.name + " held at " + d.ToString("F2") + " m by " + best.name + (xr ? " (XRI)" : "") + (b.GetComponent<Oculus.Interaction.Grabbable>() ? " (ISDK)" : ""));
            }
            // drive held objects along the ray
            for (int i = holds.Count - 1; i >= 0; i--)
            {
                var h = holds[i];
                if (!h.body || !h.ctl || !GameInteractionState.IsHeld(h.body))
                {
                    if (h.xr) h.xr.trackPosition = true;
                    holds.RemoveAt(i); continue;
                }
                // hand motion is measured inside the rig, so walking with the stick (which moves the whole rig) never pushes or pulls the item
                Vector3 local = h.space ? h.space.InverseTransformPoint(h.ctl.position) : h.ctl.position;
                Vector3 moved = h.space ? h.space.TransformVector(local - h.lastHand) : local - h.lastHand;
                float along = Vector3.Dot(moved, h.ctl.forward);
                h.lastHand = local;
                h.d = Mathf.Clamp(h.d + along * Gain, Min, Max);
                // never push it through a wall or the floor: stop just in front of the first thing on the ray
                float wall = WallDistance(h.ctl, h.body);
                if (h.d > wall) h.d = Mathf.Max(Min, wall);
                Vector3 offset = h.body.position - h.body.worldCenterOfMass;
                Vector3 target = h.ctl.position + h.ctl.forward * h.d + offset;
                h.vel = Vector3.Lerp(h.vel, (target - h.lastPos) / Mathf.Max(Time.deltaTime, 1e-3f), .3f);
                h.lastPos = target;
                h.target = target; h.live = true;
                h.body.transform.position = target; h.body.position = target;
            }
        }
    }
}
