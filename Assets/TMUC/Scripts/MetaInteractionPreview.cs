using UnityEngine;

namespace TMUC
{
    // The vendor rig's untracked hand meshes overlap the editor camera before Play.
    // Hide only their edit-time rendering; Meta retains full control during gameplay.
    [ExecuteAlways]
    [DefaultExecutionOrder(-10000)]
    public class MetaInteractionPreview : MonoBehaviour
    {
        Renderer[] renderers;
        bool lastPlaying;
        void OnEnable(){renderers=GetComponentsInChildren<Renderer>(true);Apply();}
        void Update(){if(lastPlaying!=Application.isPlaying)Apply();}
        void Apply()
        {
            lastPlaying=Application.isPlaying;
            // Seed the native shim before OVRManager enables controller-driven
            // hands; its default conforming range is unavailable on Quest Link.
            if(lastPlaying)OVRPlugin.SetControllerDrivenHandPosesAreNatural(true);
            if(renderers!=null)foreach(var item in renderers)if(item)item.forceRenderingOff=!lastPlaying;
        }
        void OnDisable(){if(renderers!=null)foreach(var item in renderers)if(item)item.forceRenderingOff=false;}
    }
}
