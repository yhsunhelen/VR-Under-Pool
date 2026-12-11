using UnityEngine;
using UnityEngine.InputSystem;

namespace TMUC
{
    /// <summary>
    /// Movement script for testing without a headset: WASD to walk, hold the right mouse button to look,
    /// Q/E to go down/up. Disables itself when an XR display is running, so it can stay in the scene.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class DesktopRig : MonoBehaviour
    {
        public Transform head;
        public float speed = 1.6f;
        public float lookSpeed = 0.15f;
        [HideInInspector] public float waterMovementMultiplier = 1f;

        CharacterController _cc;
        float _yaw, _pitch, _vy;
        public void SetLookDirection(Vector3 forward)
        {
            if(forward.sqrMagnitude<.001f)return;
            var angles=Quaternion.LookRotation(forward).eulerAngles;
            _yaw=angles.y;_pitch=Mathf.Clamp(Mathf.DeltaAngle(0,angles.x),-80,80);
            transform.rotation=Quaternion.Euler(0,_yaw,0);
            if(head)head.localRotation=Quaternion.Euler(_pitch,0,0);
        }

        void Start()
        {
            _cc = GetComponent<CharacterController>();
            _yaw = transform.eulerAngles.y;
            if (DesktopFallback.HeadsetTracked()) { enabled = false; return; }
        }

        void Update()
        {
            if (GameSession.Paused) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;
            if (mouse.rightButton.isPressed)
            {
                Vector2 d = mouse.delta.ReadValue() * lookSpeed;
                _yaw += d.x;
                _pitch = Mathf.Clamp(_pitch - d.y, -80f, 80f);
            }
            transform.rotation = Quaternion.Euler(0, _yaw, 0);
            if (head) head.localRotation = Quaternion.Euler(_pitch, 0, 0);

            Vector3 move = Vector3.zero;
            if (kb.wKey.isPressed) move += Vector3.forward;
            if (kb.sKey.isPressed) move += Vector3.back;
            if (kb.aKey.isPressed) move += Vector3.left;
            if (kb.dKey.isPressed) move += Vector3.right;
            move = transform.rotation * Vector3.ClampMagnitude(move, 1f) * speed * waterMovementMultiplier;
            _vy = _cc.isGrounded ? -0.5f : _vy + Physics.gravity.y * Time.deltaTime;
            move.y = _vy;
            _cc.Move(move * Time.deltaTime);
        }
    }
}
