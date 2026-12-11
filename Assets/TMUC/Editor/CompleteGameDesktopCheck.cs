using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;
namespace TMUC
{
    [InitializeOnLoad]
    public static class CompleteGameDesktopCheck
    {
        const string Folder="TMUC_CompleteGameChecks";
        const string Flag="TMUC.DesktopSmoke";
        static CompleteGameDesktopCheck(){EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Changed;}
        static void Tick()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(Folder+"/desktop.request"))return;
            File.Delete(Folder+"/desktop.request");File.WriteAllText(Folder+"/desktop.txt","Desktop input check\n");
            SessionState.SetBool("TMUC.PlayVR",false);SessionState.SetBool(Flag,true);
            EditorSceneManager.OpenScene("Assets/TMUC/Scenes/Corridor_00_Intro.unity");EditorApplication.isPlaying=true;
        }
        static void Changed(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Flag,false)){GameProgress.SaveEnabled=false;Run();}
        }
        static void Log(string s){File.AppendAllText(Folder+"/desktop.txt",s+"\n");}
        static void Check(bool condition,string message){if(!condition)throw new Exception(message);Log("PASS "+message);}
        static async Task Wait(int ms){await Task.Delay(ms);if(!EditorApplication.isPlaying)throw new Exception("Play stopped");}
        static async void Run()
        {
            Keyboard keyboard=null;Mouse mouse=null;
            try
            {
                await Wait(2600);
                var desktop=Object.FindAnyObjectByType<DesktopRig>();var camera=Camera.main;
                var origin=Object.FindObjectsByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single();
                Log("Intro: origin="+origin.transform.eulerAngles+" cached="+origin.GetComponent<GameInputMode>().DesktopRotation.eulerAngles+" desktop="+desktop.transform.eulerAngles+" headLocal="+camera.transform.localEulerAngles);
                Check(GameSession.Paused,"Start menu pauses game");Capture("Desktop_Start");
                mouse=InputSystem.AddDevice<Mouse>();keyboard=InputSystem.AddDevice<Keyboard>();
                var menu=Object.FindAnyObjectByType<PoolEntryMenu>();var button=menu.GetComponentsInChildren<EntryInteractionButton>().First(b=>b.action==0);
                var point=(Vector2)camera.WorldToScreenPoint(button.transform.position);
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point}.WithButton(MouseButton.Left));await Wait(150);
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point});await Wait(2300);
                Check(!GameSession.Paused,"Mouse clicks Start New Game");
                // Check keyboard movement on the intro's walkable corridor floor.
                desktop=Object.FindAnyObjectByType<DesktopRig>();camera=Camera.main;
                desktop.SetLookDirection(Vector3.back);var before=desktop.transform.position;
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));await Wait(650);InputSystem.QueueStateEvent(keyboard,new KeyboardState());await Wait(100);
                Check(Vector3.Distance(desktop.transform.position,before)>.25f,"W key moves desktop character");
                Capture("Desktop_Intro");
                GameSession.Instance.Load("PoolHall_L1");await Wait(3200);
                desktop=Object.FindAnyObjectByType<DesktopRig>();camera=Camera.main;
                var task=Object.FindAnyObjectByType<ShiftTasks>();var board=task.items.First(i=>i.role=="grab_kickboard");
                var cc=desktop.GetComponent<CharacterController>();cc.enabled=false;desktop.transform.position=new Vector3(board.body.position.x,0,board.body.position.z-2);cc.enabled=true;
                desktop.SetLookDirection(board.body.worldCenterOfMass-camera.transform.position);await Wait(100);
                point=(Vector2)camera.WorldToScreenPoint(board.body.worldCenterOfMass);
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point}.WithButton(MouseButton.Left));await Wait(150);
                Check(DesktopObjectInteraction.HeldBody==board.body,"Mouse selects the real board collider");
                var objectBefore=board.body.position;point+=new Vector2(160,120);
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point}.WithButton(MouseButton.Left));await Wait(250);
                Check(Vector3.Distance(board.body.position,objectBefore)>.15f,"Held mouse moves the selected object");
                InputSystem.QueueStateEvent(mouse,new MouseState{position=point});await Wait(150);
                Check(!DesktopObjectInteraction.HeldBody,"Mouse release releases the object");
                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.Escape));await Wait(100);InputSystem.QueueStateEvent(keyboard,new KeyboardState());await Wait(100);
                Check(GameSession.Paused,"Escape opens pause menu");Capture("Desktop_Pause");
                menu=Object.FindAnyObjectByType<PoolEntryMenu>();
                Check(menu.GetComponentsInChildren<EntryInteractionButton>().All(b=>{var p=camera.WorldToViewportPoint(b.transform.position);return p.z>0&&p.x>0&&p.x<1&&p.y>0&&p.y<1;}),"Pause buttons remain in view while looking down");
                Log("PASS COMPLETE: actual Input System keyboard and mouse events exercised menu, walking, object selection, movement, release and pause.");
            }
            catch(Exception e){Log("FAIL "+e);}
            finally
            {
                if(keyboard!=null)InputSystem.RemoveDevice(keyboard);if(mouse!=null)InputSystem.RemoveDevice(mouse);
                SessionState.SetBool(Flag,false);GameProgress.SaveEnabled=false;EditorApplication.isPlaying=false;
            }
        }
        static void Capture(string name)
        {
            var camera=Camera.main;var old=camera.targetTexture;var active=RenderTexture.active;var rt=new RenderTexture(1280,800,24);rt.Create();camera.targetTexture=rt;
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});RenderTexture.active=rt;
            var image=new Texture2D(1280,800,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,800),0,0);image.Apply();File.WriteAllBytes(Folder+"/"+name+".png",image.EncodeToPNG());
            camera.targetTexture=old;RenderTexture.active=active;Object.Destroy(image);rt.Release();Object.Destroy(rt);
        }
    }
}
