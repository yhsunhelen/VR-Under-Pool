using System.Collections.Generic;
using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// Feeds ripple rings to the TMUC/Water shader. Anything in <see cref="probes"/> (controllers, hands)
    /// splashes when it crosses the water surface and leaves a trail of small wake ripples while it moves
    /// under water; WaterBuoyancy calls Splash() when an item lands. The shader keeps the 8 most recent.
    /// </summary>
    public class WaterRipples : MonoBehaviour
    {
        public Bounds water;
        public List<Transform> probes = new List<Transform>();
        public AudioClip splashClip;
        [Tooltip("Metres a hand travels under water between wake ripples.")]
        public float wakeSpacing = 0.16f;
        [Tooltip("Hands slower than this (m/s) leave no wake.")]
        public float wakeMinSpeed = 0.15f;

        const int Count = 8;                                    // must match RIPPLE_COUNT in TMUC_Water.shader
        static readonly int RipplesId = Shader.PropertyToID("_TMUCRipples");
        static readonly int AmpId = Shader.PropertyToID("_TMUCRippleAmp");
        static WaterRipples _inst;

        readonly Vector4[] _ripples = new Vector4[Count];
        readonly float[] _amps = new float[Count];
        int _next;

        class ProbeState { public bool below; public Vector3 last; public float travelled; }
        readonly Dictionary<Transform, ProbeState> _state = new Dictionary<Transform, ProbeState>();

        void OnEnable()
        {
            _inst = this;
            System.Array.Clear(_ripples, 0, Count);
            System.Array.Clear(_amps, 0, Count);
            Push();
        }

        void Push()
        {
            Shader.SetGlobalVectorArray(RipplesId, _ripples);
            Shader.SetGlobalFloatArray(AmpId, _amps);
        }

        public static void Splash(Vector3 at) => Splash(at, 1f, true);

        /// <param name="strength">0.3 = a hand gliding through, 1 = an item dropped in.</param>
        public static void Splash(Vector3 at, float strength, bool sound)
        {
            if (_inst == null) return;
            _inst._ripples[_inst._next] = new Vector4(at.x, at.y, at.z, Time.time);
            _inst._amps[_inst._next] = strength;
            _inst._next = (_inst._next + 1) % Count;
            _inst.Push();
            if (sound && _inst.splashClip) AudioSource.PlayClipAtPoint(_inst.splashClip, at, 0.5f * Mathf.Clamp01(strength));
        }

        void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.001f);
            foreach (Transform p in probes)
            {
                if (p == null) continue;
                Vector3 pos = p.position;
                bool over = pos.x > water.min.x && pos.x < water.max.x && pos.z > water.min.z && pos.z < water.max.z;
                bool below = over && pos.y < water.max.y;
                Vector3 surfacePoint = new Vector3(pos.x, water.max.y, pos.z);

                if (!_state.TryGetValue(p, out var s))
                {
                    _state[p] = new ProbeState { below = below, last = pos };
                    continue;
                }
                Vector3 delta = pos - s.last;
                s.last = pos;

                // Crossing the surface: splash scaled by how fast the hand went in or out.
                if (s.below != below && over)
                    Splash(surfacePoint, Mathf.Clamp(Mathf.Abs(delta.y) / dt * 0.6f, 0.35f, 1.1f), true);
                s.below = below;

                // Moving under water (only near the surface, as a deep hand barely disturbs it): wake ripples.
                if (!below || water.max.y - pos.y > 0.35f) { s.travelled = 0f; continue; }
                float horizontal = new Vector2(delta.x, delta.z).magnitude;
                float speed = horizontal / dt;
                if (speed < wakeMinSpeed) continue;
                s.travelled += horizontal;
                if (s.travelled < wakeSpacing) continue;
                s.travelled = 0f;
                Splash(surfacePoint, Mathf.Clamp(speed * 0.35f, 0.15f, 0.6f), false);
            }
        }
    }
}
