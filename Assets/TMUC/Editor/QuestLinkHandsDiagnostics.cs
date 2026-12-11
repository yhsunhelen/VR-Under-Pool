using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Oculus.Interaction;
using Oculus.Interaction.Input;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;

namespace TMUC
{
    [InitializeOnLoad]
    public static class QuestLinkHandsDiagnostics
    {
        const string Root="TMUC_EntryChecks";
        static double next;
        static QuestLinkHandsDiagnostics(){EditorApplication.update+=Tick;}
        static string Path(Transform t)=>t.parent?Path(t.parent)+"/"+t.name:t.name;
        static void Tick()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup<next || !File.Exists(Root+"/hands-monitor.flag"))return;
            next=EditorApplication.timeSinceStartup+2;
            try {Report();}catch(Exception e){File.WriteAllText(Root+"/hands-report-error.txt",e.ToString());}
        }
        static void Report()
        {
            var lines=new List<string>{DateTime.Now.ToString("s")+" playing="+EditorApplication.isPlaying};
            if(EditorApplication.isPlaying)
            {
                lines.Add("OVR connected="+OVRInput.GetConnectedControllers()+" active="+OVRInput.GetActiveController());
                lines.Add("XR runtime="+OpenXRRuntime.name+" headsetTracked="+DesktopFallback.HeadsetTracked());
                foreach(var ext in OpenXRRuntime.GetAvailableExtensions().Where(x=>x.Contains("hand_")||x.Contains("controller")))lines.Add("EXT "+ext+" enabled="+OpenXRRuntime.IsExtensionEnabled(ext));
                var devices=new List<InputDevice>();InputDevices.GetDevices(devices);
                foreach(var d in devices){d.TryGetFeatureValue(CommonUsages.isTracked,out bool tracked);lines.Add("DEVICE "+d.name+" valid="+d.isValid+" tracked="+tracked+" "+d.characteristics);}
            }
            foreach(var b in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if(!b)continue;
                string type=b.GetType().Name;
                if(type=="XROrigin" || type.Contains("Locomotor")) lines.Add("ROOT "+type+" active="+b.isActiveAndEnabled+" local="+b.transform.localPosition+" world="+b.transform.position);
                if(b is IController c && EditorApplication.isPlaying)
                {
                    try{c.TryGetPose(out var pose);lines.Add("CONTROLLER "+Path(b.transform)+" type="+type+" active="+b.isActiveAndEnabled+" connected="+c.IsConnected+" poseValid="+c.IsPoseValid+" pos="+pose.position);}catch(Exception e){lines.Add("CONTROLLER "+type+" getter: "+e.Message);}
                }
                if(type.Contains("HandVisual")||type.Contains("ControllerVisual")||type.Contains("RayInteractor")||type.Contains("PokeInteractor")||type.Contains("ControllerHand")||type=="OVRManager"||type=="OVRCameraRig")
                    lines.Add("COMP "+type+" enabled="+b.enabled+" hierarchy="+b.gameObject.activeInHierarchy+" "+Path(b.transform));
            }
            foreach(var rig in UnityEngine.Object.FindObjectsByType<OVRCameraRig>(FindObjectsInactive.Include))
            {
                lines.Add("RIG parent="+Path(rig.transform)+" local="+rig.transform.localPosition+" world="+rig.transform.position+" eyesDisabled="+rig.disableEyeAnchorCameras);
                foreach(var r in rig.GetComponentsInChildren<Renderer>(true))
                    lines.Add("RENDER enabled="+r.enabled+" forceOff="+r.forceRenderingOff+" active="+r.gameObject.activeInHierarchy+" "+Path(r.transform));
            }
            File.WriteAllLines(Root+"/hands-state.txt",lines);
            var grabs=new List<string>{DateTime.Now.ToString("s")+" playing="+EditorApplication.isPlaying};
            if(EditorApplication.isPlaying)
                grabs.Add("GRIP L="+OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger,OVRInput.Controller.LTouch)+" R="+OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger,OVRInput.Controller.RTouch));
            foreach(var g in UnityEngine.Object.FindObjectsByType<Grabbable>(FindObjectsInactive.Include))
            {
                grabs.Add("ITEM "+g.name+" pos="+g.transform.position+" scale="+g.transform.lossyScale);
                foreach(var r in g.GetComponentsInChildren<Renderer>())grabs.Add(" MESH "+r.name+" center="+r.bounds.center+" size="+r.bounds.size);
                foreach(var col in g.GetComponentsInChildren<Collider>())grabs.Add(" COLLIDER "+col.name+" enabled="+col.enabled+" center="+col.bounds.center+" size="+col.bounds.size);
            }
            foreach(var b in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            {
                if(!b || !b.GetType().Name.Contains("Grab") || !b.GetType().Name.Contains("Interact"))continue;
                var type=b.GetType();
                string state="";
                if(EditorApplication.isPlaying)
                    foreach(string p in new[]{"State","Interactable","SelectedInteractable"})
                    {try{state+=" "+p+"="+type.GetProperty(p)?.GetValue(b);}catch{}}
                grabs.Add("GRAB "+Path(b.transform)+" type="+type.Name+" active="+b.isActiveAndEnabled+" world="+b.transform.position+state);
                var so=new SerializedObject(b);
                foreach(string field in new[]{"_grabTarget","_gripPoint","_pinchPoint","_hand","_rigidbody","_selector"})
                {
                    var p=so.FindProperty(field);
                    if(p!=null && p.propertyType==SerializedPropertyType.ObjectReference && p.objectReferenceValue is Component c)
                        grabs.Add(" REF "+field+" "+c.GetType().Name+" "+Path(c.transform)+" world="+c.transform.position);
                }
            }
            File.WriteAllLines(Root+"/grab-state.txt",grabs);
        }
    }
}

