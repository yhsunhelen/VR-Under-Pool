using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using Unity.XR.CoreUtils;

namespace TMUC
{
    // Explicit, editor-only integration test. Simulated devices are removed on every exit.
    [InitializeOnLoad]
    public static class AssignmentNavigationCheck
    {
        const string Flag="TMUC.Assignment3Check", Folder="TMUC_Assignment3Checks";
        static int phase, index;
        static double ready, deadline;
        static XROrigin rig;
        static XRSimulatedController left,right;
        static XRSimulatedHMD head;
        static XRSimulatedControllerState ls,rs;
        static TeleportationAnchor[] anchors;
        static XRRayInteractor ray;
        static Vector3 start;
        static float yaw,pitch;
        static AssignmentNavigationCheck()
        {
            EditorApplication.update+=Tick;
            EditorApplication.playModeStateChanged+=s=>{if(s==PlayModeStateChange.ExitingPlayMode)CleanDevices();};
        }
        [MenuItem("TMUC/Assignment 3/Run Navigation Check")]
        public static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(AssignmentNavigationSetup.Demo);
            File.WriteAllText(Folder+"/playcheck.txt","Editor integration test with simulated XR input. Not a physical Quest test.\n");
            SessionState.SetBool(Flag,true);phase=0;EditorApplication.isPlaying=true;
        }
        static void Tick()
        {
            if(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && File.Exists(Folder+"/test.request"))
            {File.Delete(Folder+"/test.request");Run();return;}
            if(!SessionState.GetBool(Flag,false) || !EditorApplication.isPlaying || EditorApplication.isCompiling)return;
            try
            {
                if(phase==0)
                {
                    ready=EditorApplication.timeSinceStartup+3;deadline=ready+60;phase=1;return;
                }
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("Navigation test timed out in phase "+phase);
                if(EditorApplication.timeSinceStartup<ready)return;
                switch(phase)
                {
                    case 1:
                        if(DesktopFallback.HeadsetTracked())throw new Exception("Physical headset is tracked; use manual Quest test instead of simulated input.");
                        foreach(var fallback in UnityEngine.Object.FindObjectsByType<DesktopFallback>())UnityEngine.Object.DestroyImmediate(fallback.gameObject);
                        rig=UnityEngine.Object.FindObjectsByType<XROrigin>(FindObjectsInactive.Include).Single();rig.gameObject.SetActive(true);
                        anchors=UnityEngine.Object.FindObjectsByType<TeleportationAnchor>().OrderBy(a=>a.name).ToArray();
                        if(anchors.Length!=4)throw new Exception("Expected 4 anchors");
                        left=InputSystem.AddDevice<XRSimulatedController>();InputSystem.SetDeviceUsage(left,UnityEngine.InputSystem.CommonUsages.LeftHand);
                        right=InputSystem.AddDevice<XRSimulatedController>();InputSystem.SetDeviceUsage(right,UnityEngine.InputSystem.CommonUsages.RightHand);
                        head=InputSystem.AddDevice<XRSimulatedHMD>();
                        ls=new XRSimulatedControllerState{isTracked=true,trackingState=3,devicePosition=new Vector3(-.25f,1.2f,.3f),deviceRotation=Quaternion.identity};
                        rs=new XRSimulatedControllerState{isTracked=true,trackingState=3,devicePosition=new Vector3(.25f,1.2f,.3f),deviceRotation=Quaternion.identity};
                        InputSystem.QueueStateEvent(head,new XRSimulatedHMDState{isTracked=true,trackingState=3,devicePosition=new Vector3(0,1.7f,0),centerEyePosition=new Vector3(0,1.7f,0),deviceRotation=Quaternion.identity,centerEyeRotation=Quaternion.identity,leftEyeRotation=Quaternion.identity,rightEyeRotation=Quaternion.identity});
                        InputSystem.QueueStateEvent(left,ls);InputSystem.QueueStateEvent(right,rs);
                        Wait(2,.5);break;
                    case 2:
                        start=rig.transform.position;ls.primary2DAxis=new Vector2(0,.8f);InputSystem.QueueStateEvent(left,ls);Wait(3,1);break;
                    case 3:
                        float distance=Vector2.Distance(new Vector2(start.x,start.z),new Vector2(rig.transform.position.x,rig.transform.position.z));
                        if(distance<.35f)throw new Exception("Left stick failed to move XR Origin: "+distance);
                        Log("PASS left stick continuous movement: "+distance.ToString("F2")+" m");
                        ls.primary2DAxis=Vector2.zero;InputSystem.QueueStateEvent(left,ls);yaw=rig.transform.eulerAngles.y;
                        rs.primary2DAxis=new Vector2(.8f,0);InputSystem.QueueStateEvent(right,rs);Wait(4,1);break;
                    case 4:
                        float angle=Mathf.Abs(Mathf.DeltaAngle(yaw,rig.transform.eulerAngles.y));
                        if(angle<10)throw new Exception("Right stick continuous turn failed: "+angle);
                        Log("PASS right stick continuous turn: "+angle.ToString("F1")+" degrees");
                        rs.primary2DAxis=Vector2.zero;InputSystem.QueueStateEvent(right,rs);index=0;anchors[index].RequestTeleport();Wait(5,.5);break;
                    case 5:
                        var target=anchors[index].teleportAnchorTransform.position;
                        var camera=rig.Camera.transform.position;
                        if(Vector2.Distance(new Vector2(target.x,target.z),new Vector2(camera.x,camera.z))>.12f)throw new Exception("Teleport position incorrect: "+anchors[index].name);
                        if(Mathf.Abs(rig.transform.position.y-target.y)>.2f)throw new Exception("Teleport height incorrect: "+rig.transform.position);
                        Log("PASS "+anchors[index].name+" position and ground height");
                        index++;
                        if(index<anchors.Length){anchors[index].RequestTeleport();Wait(5,.5);break;}
                        // Aim at the same pad from 2 m away and test the real stick/release interaction path.
                        rig.transform.rotation=Quaternion.identity;
                        var cc=rig.GetComponent<CharacterController>();cc.enabled=false;
                        rig.MoveCameraToWorldLocation(new Vector3(target.x,rig.Camera.transform.position.y,target.z+2));cc.enabled=true;
                        ray=rig.GetComponentsInChildren<XRRayInteractor>(true).First(r=>r.name.Contains("Teleport") && r.handedness==UnityEngine.XR.Interaction.Toolkit.Interactors.InteractorHandedness.Right);
                        pitch=10;Aim();Wait(6,.15);break;
                    case 6:
                        if(ray.TryGetCurrent3DRaycastHit(out var hit) && hit.collider.GetComponent<TeleportationAnchor>()==anchors[3])
                        {Log("PASS right stick activates arc and hits teleport hotspot");rs.primary2DAxis=Vector2.zero;InputSystem.QueueStateEvent(right,rs);Wait(7,.5);break;}
                        pitch+=5;if(pitch>85)throw new Exception("Teleport arc could not target the hotspot; input or collision mask mismatch.");
                        Aim();Wait(6,.15);break;
                    case 7:
                        var destination=anchors[3].teleportAnchorTransform.position;
                        var p=rig.Camera.transform.position;
                        if(Vector2.Distance(new Vector2(p.x,p.z),new Vector2(destination.x,destination.z))>.12f)throw new Exception("Releasing right stick did not teleport.");
                        Log("PASS right stick release performs teleport through XR Interaction Manager");
                        Finish("PASS: movement, continuous turning, four safe destinations, arc targeting and release-to-teleport. Physical Quest Link test still required.");break;
                }
            }
            catch(Exception e){Finish("FAIL: "+e);}
        }
        static void Aim()
        {
            var parent=ray.transform.parent;
            // Controller sits directly under Camera Offset in the starter rig.
            var controller=rig.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Right Controller");
            var target=controller.parent.InverseTransformPoint(anchors[3].teleportAnchorTransform.position);
            var d=target-rs.devicePosition;d.y=0;
            rs.deviceRotation=Quaternion.LookRotation(d)*Quaternion.Euler(pitch,0,0);
            rs.primary2DAxis=Vector2.up;InputSystem.QueueStateEvent(right,rs);
        }
        static void Wait(int next,double seconds){phase=next;ready=EditorApplication.timeSinceStartup+seconds;}
        static void Log(string s){File.AppendAllText(Folder+"/playcheck.txt",s+"\n");}
        static void CleanDevices(){if(left!=null&&left.added)InputSystem.RemoveDevice(left);if(right!=null&&right.added)InputSystem.RemoveDevice(right);if(head!=null&&head.added)InputSystem.RemoveDevice(head);left=right=null;head=null;}
        static void Finish(string message){Log(message);CleanDevices();SessionState.SetBool(Flag,false);EditorApplication.isPlaying=false;Debug.Log("[TMUC Assignment3] "+message);}
    }
}
