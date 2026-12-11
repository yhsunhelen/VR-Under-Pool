using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Oculus.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace TMUC
{
    [InitializeOnLoad]
    public static class CompleteGamePlayCheck
    {
        const string Folder="TMUC_CompleteGameChecks";
        const string Flag="TMUC.CompleteGameCheck";
        static bool running;
        static string failure;
        static CompleteGamePlayCheck() { EditorApplication.update+=Tick;EditorApplication.playModeStateChanged+=Changed; }
        static void Tick()
        {
            if(EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)return;
            string request=Folder+"/test.request";
            if(!File.Exists(request))return;
            File.Delete(request);Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/playcheck.txt","Complete campaign integration check\n");
            EditorSceneManager.OpenScene("Assets/TMUC/Scenes/Corridor_00_Intro.unity");
            SessionState.SetBool("TMUC.PlayVR",false);SessionState.SetBool(Flag,true);EditorApplication.isPlaying=true;
        }
        static void Changed(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag,false))
            {
                DesktopFallback.ForceDesktopOverride=true;
                GameProgress.SaveEnabled=false;
                Run();
            }
            if(state==PlayModeStateChange.EnteredEditMode){running=false;DesktopFallback.ForceDesktopOverride=false;}
        }
        static void Log(string message) { File.AppendAllText(Folder+"/playcheck.txt",message+"\n");Debug.Log("[TMUC COMPLETE CHECK] "+message); }
        static void Require(bool condition,string message) { if(!condition)throw new Exception(message); }
        static async Task Wait(float seconds) { await Task.Delay((int)(seconds*1000));if(!EditorApplication.isPlaying)throw new Exception("Play stopped during test"); }
        static async Task Until(Func<bool> condition,string label,float timeout=25)
        {
            var start=EditorApplication.timeSinceStartup;
            while(!condition()) { if(EditorApplication.timeSinceStartup-start>timeout)throw new Exception("Timeout: "+label);await Wait(.1f); }
        }
        static void Error(string message,string stack,LogType type)
        {
            if(type==LogType.Exception && stack.Contains("TMUC."))failure=message+"\n"+stack;
        }
        static async void Run()
        {
            if(running)return;running=true;failure=null;Application.logMessageReceived+=Error;
            try
            {
                await Wait(3);
                Require(!LevelFlowSettings.Testing,"Puzzle locks must be enabled throughout test");
                Require(Object.FindAnyObjectByType<DesktopRig>(),"Desktop fallback missing");
                Require(GameSession.Paused,"Start menu must pause gameplay");
                Require(Object.FindAnyObjectByType<PoolEntryMenu>(),"Start menu missing");
                Log("Camera "+Camera.main.name+" pos="+Camera.main.transform.position+" forward="+Camera.main.transform.forward+" near/far="+Camera.main.nearClipPlane+"/"+Camera.main.farClipPlane);
                Capture("01_StartMenu");
                GameSession.Instance.Perform(1);Capture("02_Controls");GameSession.Instance.Perform(1);
                GameProgress.SavePathOverride=Path.GetFullPath(Folder+"/test-checkpoint.json");GameProgress.SaveEnabled=true;
                GameProgress.NewGame();GameProgress.RecordRoom("PoolHall_L1",true);GameProgress.RecordRoom("PoolHall_L1",true);GameProgress.Checkpoint("PoolHall_L2");
                Require(GameProgress.HasCheckpoint && GameProgress.Continue() && GameProgress.RecoveredCount==1 && GameProgress.Current.checkpoint=="PoolHall_L2","Checkpoint roundtrip or dedup failed");
                GameProgress.Checkpoint("Ending_Closed");Require(!GameProgress.HasCheckpoint,"Finished game must not offer a stale continue");
                GameProgress.SaveEnabled=false;GameProgress.NewGame();
                Log("PASS start menu, desktop fallback, saved checkpoint roundtrip and recovered-item deduplication");
                await StartNew();
                await Campaign(false);
                Require(GameSession.Paused,"Ending must show its menu");Capture("Ending_Bloom");
                await StartNew();
                await Campaign(true);
                Require(GameProgress.RecoveredCount==3,"All three optional memories must be recorded");Capture("Ending_Closed");
                Require(failure==null,"Runtime exception: "+failure);
                Log("PASS COMPLETE: both endings, 14 real doorway crossings, all 24 required item returns, all 3 optional returns, release-only validation, unique board slots, pause/resume and restart.");
            }
            catch(Exception e){Log("FAIL "+e);}
            finally
            {
                Application.logMessageReceived-=Error;SessionState.SetBool(Flag,false);running=false;
                GameProgress.SaveEnabled=false;GameSession.SuppressMenusForChecks=false;Time.timeScale=1;
                if(EditorApplication.isPlaying)EditorApplication.isPlaying=false;
            }
        }
        static async Task StartNew()
        {
            var old=SceneManager.GetActiveScene();
            GameSession.Instance.Perform(0);
            await Until(()=>SceneManager.GetActiveScene()!=old && !GameSession.Instance.IsLoading,"start new game");
            await Wait(2);
            Require(SceneManager.GetActiveScene().name=="Corridor_00_Intro" && !GameSession.Paused,"New game did not start at intro");
        }
        static async Task Campaign(bool optional)
        {
            int crossings=0;
            while(!SceneManager.GetActiveScene().name.StartsWith("Ending_"))
            {
                string scene=SceneManager.GetActiveScene().name;
                var flow=Object.FindAnyObjectByType<AdditionalLevelRuntime>();
                Require(flow && flow.hasExit,"Missing exit "+scene);
                if(flow.tasks)
                {
                    Require(!flow.ExitUnlocked,"Incomplete tasks unlocked "+scene);
                    if(scene=="PoolHall_L1" && !optional)
                    {
                        GameSession.Instance.OpenMenu();Require(GameSession.Paused && Time.timeScale==0,"Pause failed");
                        GameSession.Instance.Perform(0);Require(!GameSession.Paused,"Resume failed");
                        GameSession.Instance.OpenMenu();var old=SceneManager.GetActiveScene();GameSession.Instance.Perform(4);
                        await Until(()=>SceneManager.GetActiveScene()!=old && !GameSession.Instance.IsLoading,"restart room");await Wait(2);
                        flow=Object.FindAnyObjectByType<AdditionalLevelRuntime>();Require(flow.tasks.CompletedCount==0 && !flow.ExitUnlocked,"Restart did not reset task state");Log("PASS pause, resume and room restart");
                    }
                    await Solve(flow.tasks,optional);
                    Require(flow.ExitUnlocked,"Completed tasks failed to unlock "+scene);
                    await Wait(2.7f);
                }
                await Cross(flow);crossings++;
                Require(crossings<=7,"Campaign loop detected");
            }
            Require(crossings==7,"Expected seven doorway transitions");
            Require(SceneManager.GetActiveScene().name==(optional?"Ending_Closed":"Ending_Bloom"),"Wrong ending branch");
            Log("PASS campaign ending "+SceneManager.GetActiveScene().name+"; puzzle mode; "+crossings+" doorways");
        }
        static async Task Solve(ShiftTasks tasks,bool optional)
        {
            string scene=tasks.gameObject.scene.name;
            var boards=tasks.items.Where(i=>i.role=="grab_kickboard").ToArray();
            Require(boards.Length==2,"Two boards required");
            foreach(var item in tasks.items)
            {
                Require(item.body.GetComponent<TMUCRole>(),"Desktop grab role missing on "+item.body.name);
                var grabbable=item.body.GetComponent<Grabbable>();var hand=item.body.GetComponentInChildren<Oculus.Interaction.HandGrab.DistanceHandGrabInteractable>();
                Require(grabbable && hand,"Meta remote grab missing "+item.body.name);
                var provider=hand.GetComponent<MoveFromTargetAtAnchorProvider>();Require(provider,"Stable distance provider missing");
                var original=new Pose(item.body.position,item.body.rotation);var motion=provider.CreateMovement();var grip=new Pose(original.position+new Vector3(0,1,-3),Quaternion.identity);
                motion.StopAndSetPose(original);motion.MoveTo(grip);const int pointer=987654321;
                hand.PointableElement.ProcessPointerEvent(new PointerEvent(pointer,PointerEventType.Hover,motion.Pose,null));
                hand.PointableElement.ProcessPointerEvent(new PointerEvent(pointer,PointerEventType.Select,motion.Pose,null));
                Require(GameInteractionState.IsHeld(item.body),"Meta hold was not recognized for "+item.body.name);
                Require(Vector3.Distance(item.body.position,original.position)<.02f,"Object jumped on remote selection");
                grip.rotation=Quaternion.Euler(-15,10,0);motion.UpdateTarget(grip);motion.Tick();
                hand.PointableElement.ProcessPointerEvent(new PointerEvent(pointer,PointerEventType.Move,motion.Pose,null));
                Require(Vector3.Distance(item.body.transform.position,original.position)>.3f,"Remote object failed to follow aim: "+item.body.name+" distance="+Vector3.Distance(item.body.transform.position,original.position));
                Physics.SyncTransforms();
                // An object held inside its target must not count as a completed task.
                Vector3 target=item.role=="grab_kickboard"?tasks.sockets[item==boards[0]?0:1].position:item.role=="grab_lost_item"?tasks.lostAndFound.center:tasks.returnZone.center;
                item.body.position+=target-item.body.worldCenterOfMass;Physics.SyncTransforms();await Wait(.7f);
                Require(!item.done,"Held object incorrectly counted "+item.body.name);
                hand.PointableElement.ProcessPointerEvent(new PointerEvent(pointer,PointerEventType.Unselect,new Pose(item.body.position,item.body.rotation),null));
                Require(!GameInteractionState.IsHeld(item.body),"Release failed "+item.body.name);
                // Keep test objects stationary while testing task predicates; production uses actual physics.
                hand.PointableElement.ProcessPointerEvent(new PointerEvent(pointer,PointerEventType.Unhover,new Pose(item.body.position,item.body.rotation),null));
                item.body.isKinematic=true;item.body.transform.SetPositionAndRotation(original.position,original.rotation);item.body.position=original.position;item.body.rotation=original.rotation;Physics.SyncTransforms();
                Log("Grab checked "+item.body.name+" reset="+item.body.worldCenterOfMass+" done="+item.done);
            }
            if(!optional)
            {
                Place(boards[0],tasks.sockets[0].position);Place(boards[1],tasks.sockets[0].position);await Wait(.8f);
                Require(boards.Count(i=>i.done)==1,"Shared socket test failed: completed boards="+boards.Count(i=>i.done)+" total="+tasks.CompletedCount);
                var pending=boards.First(i=>!i.done);Place(pending,tasks.sockets[1].position);await Wait(.8f);
                foreach(var item in tasks.items.Where(i=>i.role=="grab_return_zone"))Place(item,tasks.returnZone.center);
            }
            else
            {
                foreach(var item in tasks.items)
                {
                    var target=item.role=="grab_kickboard"?tasks.sockets[item==boards[0]?0:1].position:item.role=="grab_lost_item"?tasks.lostAndFound.center:tasks.returnZone.center;
                    Place(item,target);item.body.isKinematic=false;item.body.linearVelocity=Vector3.zero;item.body.angularVelocity=Vector3.zero;
                }
            }
            await Wait(2);
            Require(tasks.IsComplete && tasks.CompletedCount==4,"Task completion failed "+scene+" count="+tasks.CompletedCount);
            Require(tasks.gogglesFound==optional,"Optional task branch wrong "+scene);
            Capture(scene+(optional?"_AllReturned":"_RequiredReturned"));
            Log("PASS "+scene+": five stable Meta remote grabs, held-object rejection, separate board slots, four returned items; optional="+optional);
        }
        static void Place(ShiftTasks.Item item,Vector3 position)
        {
            item.body.isKinematic=true;var target=item.body.position+position-item.body.worldCenterOfMass;item.body.transform.position=target;item.body.position=target;Physics.SyncTransforms();
        }
        static async Task Cross(AdditionalLevelRuntime flow)
        {
            string scene=SceneManager.GetActiveScene().name;string next=flow.Destination;var camera=Camera.main;
            var cc=camera.GetComponentInParent<CharacterController>();Require(cc,"Missing desktop character controller");
            cc.enabled=false;cc.transform.position+=flow.threshold-flow.exitForward*.9f+Vector3.up*1.6f-camera.transform.position;cc.enabled=true;
            var desktop=cc.GetComponent<DesktopRig>();desktop.enabled=false;camera.transform.rotation=Quaternion.LookRotation(flow.exitForward);Physics.SyncTransforms();
            Capture("Door_"+scene);
            var deadline=EditorApplication.timeSinceStartup+15;
            while(SceneManager.GetActiveScene().name==scene)
            {
                Require(EditorApplication.timeSinceStartup<deadline,"Collision blocked doorway "+scene+" head="+camera.transform.position);
                if(cc && flow && !flow.IsLoading)cc.Move(flow.exitForward*.045f+Vector3.down*.002f);
                await Wait(.04f);
            }
            Require(SceneManager.GetActiveScene().name==next,"Unexpected destination from "+scene);await Wait(2);
            Log("PASS walked "+scene+" -> "+next);
        }
        static void Capture(string name)
        {
            var camera=Camera.main;if(!camera)return;
            var old=camera.targetTexture;var active=RenderTexture.active;var rt=new RenderTexture(1280,800,24);
            rt.Create();camera.targetTexture=rt;
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});RenderTexture.active=rt;
            var image=new Texture2D(1280,800,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,800),0,0);image.Apply();
            File.WriteAllBytes(Folder+"/"+name+".png",image.EncodeToPNG());camera.targetTexture=old;RenderTexture.active=active;
            Object.Destroy(image);rt.Release();Object.Destroy(rt);
        }
    }
}
