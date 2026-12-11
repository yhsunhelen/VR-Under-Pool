using UnityEngine;

namespace TMUC
{
    public class DoorSwing : MonoBehaviour
    {
        public float openAngle = -100f;
        public float seconds = 2.5f;
        public AudioSource creak;
        Quaternion closed;
        float progress;
        bool opened;
        void Awake() { closed = transform.localRotation; }
        void Start() { if (LevelFlowSettings.Testing) Open(); }
        public void Open()
        {
            if (opened) return;
            opened = true;
            if (creak) creak.Play();
        }
        void Update()
        {
            if (!opened || progress >= 1f) return;
            progress = Mathf.Min(1f, progress + Time.deltaTime / Mathf.Max(0.01f, seconds));
            float eased = 1f - Mathf.Pow(1f - progress, 3f);
            // Imported FBX objects use Z-up locally. Swing around the world vertical.
            Vector3 axis = transform.parent ? transform.parent.InverseTransformDirection(Vector3.up) : Vector3.up;
            transform.localRotation = Quaternion.AngleAxis(openAngle * eased, axis) * closed;
        }
    }
}
