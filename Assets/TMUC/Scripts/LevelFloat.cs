using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace TMUC
{
    [RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
    public class LevelFloat : MonoBehaviour
    {
        public enum Mode { Memory, Upward, TetheredNormal }
        public Mode mode;
        public float surface;
        public Bounds water, returnZone;
        public GameObject tether;
        /// <summary>Level 2: memory items only float in the remembered water while the player looks through the goggles (see MemoryPool).</summary>
        public static bool MemoryVisible = true;
        /// <summary>Level 3: the upside-down pull only exists without the goggles; with them on things fall normally.</summary>
        public static bool UpwardEnabled = true;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { MemoryVisible = true; UpwardEnabled = true; }
        /// <summary>Unhooks a tethered item for good (used when level 1 moves its equipment onto the deck).</summary>
        /// <summary>Back to its starting place, hanging on its tether again if it had one.</summary>
        public void ResetToHome() { released = false; stranded = 0; transform.SetPositionAndRotation(home, homeRotation); if (tether) { tether.SetActive(true); body.isKinematic = true; } else { body.linearVelocity = Vector3.zero; } }
        public void ReleaseTether() { released = true; if (tether) tether.SetActive(false); if (body) body.isKinematic = false; else GetComponent<Rigidbody>().isKinematic = false; }
        Rigidbody body;
        XRGrabInteractable grab;
        Vector3 home;
        Quaternion homeRotation;
        bool released;
        public bool Released => released || !tether;
        float stranded;

        void Awake()
        {
            body = GetComponent<Rigidbody>(); grab = GetComponent<XRGrabInteractable>();
            home = transform.position; homeRotation=transform.rotation;
            body.useGravity = mode == Mode.TetheredNormal;
            body.isKinematic = tether != null;
        }

        void FixedUpdate()
        {
            bool held=GameInteractionState.IsHeld(body);
            if (mode==Mode.Memory && !MemoryVisible && tether && !released) { released=true; tether.SetActive(false); body.isKinematic=false; }
            // Level 3: the goggles switch gravity. Through them the hanging water is gone, so whatever it held drops at once.
            if (!UpwardEnabled && tether && !released && mode != Mode.Memory)
            { ReleaseTether(); body.angularVelocity = Random.insideUnitSphere * 2f; }
            if (tether && !released)
            {
                if (held && Vector3.Distance(transform.position,home) > 0.3f)
                { released=true; tether.SetActive(false); }
                else { if (!held) body.isKinematic=true; return; }
            }
            if (held) { stranded=0; return; }
            if (body.isKinematic && released) body.isKinematic=false;
            if (body.isKinematic) return;
            var p=body.worldCenterOfMass;
            bool overPool=p.x>water.min.x && p.x<water.max.x && p.z>water.min.z && p.z<water.max.z;
            if (mode==Mode.Memory)
            {
                bool lift=overPool && MemoryVisible;   // without the goggles the water is gone: things lie on the dry floor
                body.AddForce(lift ? Vector3.up*((surface-p.y)*25f-body.linearVelocity.y*7f) : Physics.gravity, ForceMode.Acceleration);
                body.linearDamping=lift ? 3f : .2f;
            }
            else if(mode==Mode.Upward)
            {
                // Upward gravity only affects these two items, never the player's rig.
                if(!UpwardEnabled)
                {
                    body.AddForce(Physics.gravity,ForceMode.Acceleration); body.linearDamping=.1f; stranded=0;
                    if(p.y < -3f){ body.position=home; body.rotation=homeRotation; body.linearVelocity=Vector3.zero; }
                    return;
                }
                float gap=surface-0.08f-p.y;
                body.AddForce(Vector3.up*Mathf.Clamp(gap*25f-body.linearVelocity.y*7f,-15f,9.81f),ForceMode.Acceleration);
                body.linearDamping=gap<0.2f ? 3f : 0.5f;
                stranded = gap < 0.25f && !returnZone.Contains(p) ? stranded+Time.fixedDeltaTime : 0f;
                if(stranded>5f || p.y>surface+2f || p.y < -3f)
                {
                    body.position=home; body.rotation=homeRotation; body.linearVelocity=Vector3.zero; body.angularVelocity=Vector3.zero;
                    stranded=0; released=false; if(tether){tether.SetActive(true);body.isKinematic=true;}
                }
            }
        }
    }
}
