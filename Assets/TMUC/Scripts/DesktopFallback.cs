using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;
using UnityEngine.Rendering.Universal;

namespace TMUC
{
    // Runtime-only fallback: the saved scene and XR rig remain unchanged.
    public class DesktopFallback : MonoBehaviour
    {
        public static bool ForceDesktopOverride;
        // The PC release opens in desktop mode; launch with -vr for Quest Link.
        public static bool ForceDesktop => ForceDesktopOverride || !GameInputMode.WantsVR;
        GameObject xrRoot;
        GameObject desktop;

        public static bool HeadsetTracked()
        {
            if (ForceDesktop) return false;
            var device = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            return device.isValid && device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && tracked;
        }

        static bool XRDisplayRunning()
        {
            if (ForceDesktop) return false;
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            return displays.Exists(display => display.running);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!scene.path.StartsWith("Assets/TMUC/Scenes/") || FindAnyObjectByType<DesktopFallback>()) return;
            new GameObject("Desktop Fallback Manager").AddComponent<DesktopFallback>();
        }

        IEnumerator Start()
        {
            // Allow OpenXR to initialize before choosing desktop mode.
            yield return new WaitForSecondsRealtime(1f);
            if (HeadsetTracked() || XRDisplayRunning() || FindFirstObjectByType<DesktopRig>() != null) yield break;
            Camera source = Camera.main;
            if (!source) yield break;
            foreach (var behaviour in source.GetComponentsInParent<MonoBehaviour>())
                if (behaviour && behaviour.GetType().Name == "XROrigin")
                    xrRoot = behaviour.gameObject;
            if (!xrRoot) yield break;

            desktop = new GameObject("Desktop Player (WASD)");
            var inputMode=xrRoot.GetComponent<GameInputMode>();
            desktop.transform.SetPositionAndRotation(xrRoot.transform.position,
                inputMode ? inputMode.DesktopRotation : Quaternion.Euler(0f, xrRoot.transform.eulerAngles.y, 0f));
            var controller = desktop.AddComponent<CharacterController>();
            controller.height = 1.7f;
            controller.radius = 0.25f;
            controller.center = Vector3.up * 0.9f;
            var camera = new GameObject("Desktop Camera").AddComponent<Camera>();
            camera.CopyFrom(source);
            camera.transform.SetParent(desktop.transform, false);
            camera.transform.localPosition = Vector3.up * 1.6f;
            camera.tag = "MainCamera";
            camera.nearClipPlane = 0.05f;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.gameObject.AddComponent<AudioListener>();
            // Preserve the URP camera options without depending on URP-specific APIs.
            foreach (var component in source.GetComponents<MonoBehaviour>())
                if (component && component.GetType().Name == "UniversalAdditionalCameraData")
                {
                    var copy = camera.gameObject.AddComponent(component.GetType());
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(component), copy);
                }
            camera.GetUniversalAdditionalCameraData().allowXRRendering=false;
            camera.ResetProjectionMatrix();camera.ResetWorldToCameraMatrix();camera.ResetCullingMatrix();
            xrRoot.SetActive(false);
            var desktopRig=desktop.AddComponent<DesktopRig>();desktopRig.head = camera.transform;
            desktopRig.SetLookDirection((inputMode ? inputMode.DesktopRotation : xrRoot.transform.rotation)*Vector3.forward);
            Debug.Log("[TMUC] Desktop controls enabled: WASD, hold right mouse to look. Connect Quest Link before Play for VR.");
        }

        void Update()
        {
            if (!desktop || (!HeadsetTracked() && !XRDisplayRunning())) return;
            RestoreXR();
            desktop.SetActive(false);
            Destroy(desktop);
        }

        void RestoreXR()
        {
            if (!xrRoot || xrRoot.activeSelf) return;
            // Before tracking starts XRI may shrink the capsule to its minimum.
            // Restore valid dimensions before activating PhysX again; an oversized
            // step offset prevents the native controller from being created.
            var controller = xrRoot.GetComponent<CharacterController>();
            bool wasEnabled = controller && controller.enabled;
            if (controller)
            {
                controller.enabled = false;
                controller.stepOffset = 0f;
                controller.height = Mathf.Max(controller.height, 0.6f, controller.radius * 2f);
                controller.stepOffset = 0.1f;
                var center = controller.center;
                center.y = controller.height * 0.5f + controller.skinWidth;
                controller.center = center;
            }
            xrRoot.SetActive(true);
            if (controller) controller.enabled = wasEnabled;
        }

        void OnDestroy()
        {
            if (desktop) Destroy(desktop);
            RestoreXR();
        }
    }
}
