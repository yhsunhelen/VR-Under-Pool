using System;
using UnityEngine;
using UnityEngine.XR.Management;

namespace TMUC
{
    [DefaultExecutionOrder(-32000)]
    public class GameInputMode : MonoBehaviour
    {
        public Quaternion DesktopRotation { get; set; }
        public static bool WantsVR
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.SessionState.GetBool("TMUC.PlayVR",false);
#else
                return Application.platform==RuntimePlatform.Android || Array.Exists(Environment.GetCommandLineArgs(),a=>a=="-vr");
#endif
            }
        }
        void Awake()
        {
            DesktopRotation=transform.rotation;
            if(WantsVR && !DesktopFallback.ForceDesktopOverride)return;
            // Prevent the native Meta manager from initializing in a desktop session.
            foreach(var ovr in GetComponentsInChildren<OVRCameraRig>(true))ovr.gameObject.SetActive(false);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void InitializeVR()
        {
            if(!WantsVR)return;
            var settings=XRGeneralSettings.Instance;
            if(!settings || settings.InitManagerOnStart || !settings.Manager)return;
            var manager=settings.Manager;
            manager.InitializeLoaderSync();
            if(manager.activeLoader)manager.StartSubsystems();
            Application.quitting+=()=>{if(manager && manager.activeLoader){manager.StopSubsystems();manager.DeinitializeLoader();}};
        }
    }
}
