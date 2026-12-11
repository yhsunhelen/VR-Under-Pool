using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// Cheap fake buoyancy: while the object's centre is under the water surface and inside the pool
    /// outline, push it up in proportion to depth and damp its motion, so dropped floats bob back up
    /// and settle. The water plane comes from the Water_Surface renderer bounds (set by the builder).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class WaterBuoyancy : MonoBehaviour
    {
        public Bounds water;                 // world bounds of the water surface (height = water.max.y)
        public float floatDepth = 0.04f;     // how far below the surface the centre rests
        public float spring = 30f;
        public float waterDrag = 3f;
        public float waterAngularDrag = 2f;

        Rigidbody _rb;
        float _airDrag, _airAngular;
        bool _wasIn;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _airDrag = _rb.linearDamping;
            _airAngular = _rb.angularDamping;
        }

        void FixedUpdate()
        {
            if (_rb.isKinematic) { _wasIn = false; return; }
            Vector3 c = _rb.worldCenterOfMass;
            float surface = water.max.y;
            bool inside = c.x > water.min.x && c.x < water.max.x && c.z > water.min.z && c.z < water.max.z;
            float depth = surface - floatDepth - c.y;
            bool inWater = inside && depth > -floatDepth;
            if (inWater)
            {
                // Spring towards the resting depth; gravity is cancelled so it does not sink.
                _rb.AddForce(-Physics.gravity * Mathf.Clamp01(depth / floatDepth + 1f) + Vector3.up * (depth * spring),
                             ForceMode.Acceleration);
                if (!_wasIn) WaterRipples.Splash(new Vector3(c.x, surface, c.z));
            }
            _rb.linearDamping = inWater ? waterDrag : _airDrag;
            _rb.angularDamping = inWater ? waterAngularDrag : _airAngular;
            _wasIn = inWater;
        }
    }
}
