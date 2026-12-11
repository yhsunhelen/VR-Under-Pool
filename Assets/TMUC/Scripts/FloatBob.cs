using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// Movement script: an object floating on the pool drifts up and down and rocks gently.
    /// Used for the rubber duck. Turns itself off while a Rigidbody on it is not kinematic,
    /// so it never fights physics (for example while the player is holding the object).
    /// </summary>
    public class FloatBob : MonoBehaviour
    {
        public float bobHeight = 0.015f;
        public float bobSpeed = 1.1f;
        public float rockDegrees = 4f;
        public float driftRadius = 0.08f;
        public float driftSpeed = 0.07f;

        Vector3 _home;
        Quaternion _homeRot;
        float _phase;
        Rigidbody _rb;

        void Start()
        {
            _home = transform.position;
            _homeRot = transform.rotation;
            _phase = Random.value * 10f;
            _rb = GetComponent<Rigidbody>();
        }

        void Update()
        {
            if (_rb != null && !_rb.isKinematic) return;
            float t = Time.time + _phase;
            Vector3 drift = new Vector3(Mathf.Sin(t * driftSpeed * 6.28f), 0, Mathf.Cos(t * driftSpeed * 4.7f)) * driftRadius;
            transform.position = _home + drift + Vector3.up * (Mathf.Sin(t * bobSpeed * 6.28f) * bobHeight);
            transform.rotation = _homeRot * Quaternion.Euler(Mathf.Sin(t * bobSpeed * 3.1f) * rockDegrees,
                                                             t * 6f,
                                                             Mathf.Cos(t * bobSpeed * 2.3f) * rockDegrees);
        }
    }
}
