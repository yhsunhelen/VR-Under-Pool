using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// Movement script: the wall clock counts down the ten minutes from 21:50 to 22:00.
    /// The hands are modelled pointing at 21:50, so rotation is measured from there.
    /// timeScale 1 = real time (the clock reaches 22:00 after ten minutes of play).
    /// </summary>
    public class ClockHands : MonoBehaviour
    {
        public Transform hourHand;
        public Transform minuteHand;
        [Tooltip("World axis the hands turn around: the clock face normal, pointing into the room.")]
        public Vector3 faceNormal = Vector3.forward;
        public float timeScale = 1f;
        [Tooltip("Stop at 22:00 instead of running on.")]
        public bool stopAtClosing = true;
        [Tooltip("Flip if the hands run anticlockwise in the headset.")]
        public bool invert = false;

        Quaternion _hour0, _minute0;
        float _elapsedMinutes;

        public float MinutesLeft => Mathf.Max(0f, 10f - _elapsedMinutes);

        void Start()
        {
            if (hourHand) _hour0 = hourHand.rotation;
            if (minuteHand) _minute0 = minuteHand.rotation;
        }

        void Update()
        {
            _elapsedMinutes += Time.deltaTime * timeScale / 60f;
            if (stopAtClosing) _elapsedMinutes = Mathf.Min(_elapsedMinutes, 10f);
            // Seen from the front, clockwise is a positive turn about the face normal (Unity is left-handed).
            float sign = invert ? -1f : 1f;
            if (minuteHand) minuteHand.rotation = Quaternion.AngleAxis(sign * _elapsedMinutes * 6f, faceNormal) * _minute0;
            if (hourHand) hourHand.rotation = Quaternion.AngleAxis(sign * _elapsedMinutes * 0.5f, faceNormal) * _hour0;
        }
    }
}
