using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// Movement script: the staff door swings open on its hinge (the object's pivot) once the shift's
    /// tasks are done. Flip the sign of openAngle if it opens into the wall.
    /// </summary>
    public class DoorSwing : MonoBehaviour
    {
        public float openAngle = -100f;
        public float seconds = 2.5f;
        public AudioSource creak;

        Quaternion _closed;
        float _t;
        bool _open;

        void Start() => _closed = transform.localRotation;

        public void Open()
        {
            if (_open) return;
            _open = true;
            if (creak) creak.Play();
        }

        void Update()
        {
            if (!_open || _t >= 1f) return;
            _t = Mathf.Min(1f, _t + Time.deltaTime / seconds);
            float eased = 1f - Mathf.Pow(1f - _t, 3f);        // fast start, slow settle
            transform.localRotation = _closed * Quaternion.AngleAxis(openAngle * eased, Vector3.up);
        }
    }
}
