using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// One of the four task lights above the staff door. Off until SetLit(true); then it swaps to the
    /// emissive "on" material, turns on its point light and pulses briefly before settling.
    /// </summary>
    public class IndicatorPulse : MonoBehaviour
    {
        public Material offMaterial;
        public Material onMaterial;
        public Light glow;
        public float glowIntensity = 0.6f;
        public float pulseSeconds = 1.2f;

        Renderer _r;
        float _litAt = -1f;

        public bool IsLit => _litAt >= 0f;

        void Awake()
        {
            _r = GetComponent<Renderer>();
            Apply(false);
        }

        public void SetLit(bool lit)
        {
            if (lit == IsLit) return;
            _litAt = lit ? Time.time : -1f;
            Apply(lit);
        }

        void Apply(bool lit)
        {
            if (_r && offMaterial && onMaterial) _r.sharedMaterial = lit ? onMaterial : offMaterial;
            if (glow) { glow.enabled = lit; glow.intensity = glowIntensity; }
        }

        void Update()
        {
            if (!IsLit || !glow) return;
            float t = (Time.time - _litAt) / pulseSeconds;
            glow.intensity = glowIntensity * (t < 1f ? 1f + 2f * Mathf.Sin(t * Mathf.PI * 3f) * (1f - t) : 1f);
        }
    }
}
