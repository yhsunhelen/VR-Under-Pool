using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Meta.XR.BuildingBlocks;
using Meta.XR.BuildingBlocks.Editor;
using Oculus.Interaction;
using TMPro;
using Unity.XR.CoreUtils;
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
    public static class EntryInteractionSetup
    {
        const string Reports="TMUC_EntryChecks";
        const string ScenePath="Assets/TMUC/Scenes/PoolHall_L1.unity";
        const string AssetsPath="Assets/TMUC/Environment/EntryInteractions";
        const string Blocks="Packages/com.meta.xr.sdk.interaction.ovr/Editor/Blocks/";
        static bool busy;
        static EntryInteractionSetup(){EditorApplication.update+=Tick;Application.logMessageReceived+=RecordError;}
        static void RecordError(string message,string stack,LogType type)
        {
            if(!EditorApplication.isPlaying || (type!=LogType.Error && type!=LogType.Exception && type!=LogType.Assert))return;
            Directory.CreateDirectory(Reports);File.AppendAllText(Reports+"/play-errors.txt",message+"\n"+stack+"\n");
        }
        static async void Tick()
        {
            if(busy || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string request=Reports+"/run.request";
            if(!File.Exists(request)) return;
            string command;
            try{command=File.ReadAllText(request).Trim();File.Delete(request);}catch(IOException){return;}
            busy=true;
            try
            {
                Directory.CreateDirectory(Reports);
                if(command=="inspect") Inspect();
                else if(command=="apply" && !EditorApplication.isPlaying) await Apply();
                else if(command=="validate") Validate();
                else if(command=="playtest" && EditorApplication.isPlaying) PlayTest();
                else if(command=="capture" && !EditorApplication.isPlaying) Capture();
                else if(command=="refine" && !EditorApplication.isPlaying) Refine();
                else if(command=="grabfeel" && !EditorApplication.isPlaying) RefineGrabFeel();
                else if(command=="remoteplaytest" && EditorApplication.isPlaying) TestRemoteGrab();
                else if(command=="preview" && !EditorApplication.isPlaying)
                {
                    var origin=All<XROrigin>().Single();origin.CameraFloorOffsetObject.transform.localPosition=Vector3.up*1.6f;
                    EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());Capture();
                }
                else throw new Exception("Unsupported command or play state: "+command);
                File.WriteAllText(Reports+"/done.txt",command+" "+DateTime.Now.ToString("s"));
            }
            catch(Exception error){File.WriteAllText(Reports+"/error.txt",error.ToString());Debug.LogException(error);}
            finally{busy=false;}
        }
        static T[] All<T>() where T:Object => Object.FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None);
        static void Phase(string text){File.AppendAllText(Reports+"/progress.txt",text+"\n");}
        static void Inspect()
        {
            var lines=new List<string>{"Scene: "+SceneManager.GetActiveScene().path};
            foreach(var x in All<XROrigin>()) lines.Add("ORIGIN "+x.name+" "+x.transform.position+" cameraOffset "+x.CameraFloorOffsetObject.transform.localPosition+" tracking "+x.RequestedTrackingOriginMode);
            foreach(var x in All<Transform>().Where(x=>x.name.Contains("Goggles")||x.name.Contains("FloatBall")||x.name.Contains("PlayerStart")||x.name.Contains("Water_Surface")))lines.Add(x.name+" pos="+x.position+" scale="+x.lossyScale);
            lines.AddRange(All<Camera>().Select(x=>"CAM "+x.name+" "+x.enabled+" "+x.transform.position));
            lines.AddRange(All<BuildingBlock>().Select(x=>"BLOCK "+x.BlockId+" "+x.name));
            File.WriteAllLines(Reports+"/inspect.txt",lines);
        }
        static async Task<List<GameObject>> Install(string path,GameObject target=null)
        {
            var data=AssetDatabase.LoadAssetAtPath<BlockData>(Blocks+path+".asset");
            if(!data)throw new Exception("Missing official Building Block: "+path);
            // Use the vendor's default variants, including InteractableToHand distance grab.
            var selection=typeof(InterfaceBlockData).GetField("Selection",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            selection.GetType().GetMethod("SetupForSelection").Invoke(selection,new object[]{data});
            selection.GetType().GetProperty("Completed").SetValue(selection,true);
            var method=typeof(BlockData).GetMethod("InstallWithDependencies",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(GameObject)},null);
            if(method==null)throw new Exception("SDK install API changed");
            Phase("Installing "+path+" on "+(target?target.name:"scene"));
            return await (Task<List<GameObject>>)method.Invoke(data,new object[]{target});
        }
        [MenuItem("TMUC/Entry interactions/Build entrance menu")]
        static async void BuildMenu(){if(busy)return;busy=true;try{Directory.CreateDirectory(Reports);await Apply();}catch(Exception e){Debug.LogException(e);}finally{busy=false;}}
        static async Task Apply()
        {
            if(SceneManager.GetActiveScene().isDirty)throw new Exception("Save the current scene before running the entrance installer.");
            if(SceneManager.GetActiveScene().path==ScenePath && All<PoolEntryMenu>().Length>0)throw new Exception("Entrance already exists. Validate instead of installing twice.");
            // Always begin from the saved scene, so a cancelled SDK wizard is safely retryable.
            EditorSceneManager.OpenScene(ScenePath);
            if(All<PoolEntryMenu>().Length>0)throw new Exception("Entrance already exists. Validate instead of installing twice.");
            Directory.CreateDirectory(AssetsPath);AssetDatabase.Refresh();
            var origin=All<XROrigin>().Single();
            var existingCamera=origin.Camera;
            origin.RequestedTrackingOriginMode=XROrigin.TrackingOriginMode.Floor;
            origin.CameraFloorOffsetObject.transform.localPosition=Vector3.zero;
            await Install("Interactions/Interactions");
            var ovr=All<OVRCameraRig>().Single();
            ovr.transform.SetParent(origin.CameraFloorOffsetObject.transform,false);
            ovr.transform.localPosition=Vector3.zero;ovr.transform.localRotation=Quaternion.identity;
            ovr.disableEyeAnchorCameras=true;
            foreach(var camera in ovr.GetComponentsInChildren<Camera>(true)){camera.enabled=false;camera.tag="Untagged";}
            foreach(var listener in ovr.GetComponentsInChildren<AudioListener>(true))listener.enabled=false;
            existingCamera.enabled=true;existingCamera.tag="MainCamera";
            // Keep XRI movement and teleportation; Meta owns direct / distance object and UI interaction.
            foreach(var behaviour in origin.GetComponentsInChildren<MonoBehaviour>(true))
                if(behaviour.GetType().Namespace?.StartsWith("UnityEngine.XR.Interaction.Toolkit")==true &&
                   (behaviour.GetType().Name=="NearFarInteractor" || behaviour.GetType().Name=="XRPokeInteractor" || behaviour.GetType().Name=="XRGazeInteractor")) behaviour.enabled=false;
            foreach(var renderer in origin.GetComponentsInChildren<Renderer>(true))
                if(!renderer.transform.IsChildOf(ovr.transform) && !(renderer is LineRenderer)) renderer.enabled=false;
            foreach(var line in origin.GetComponentsInChildren<MonoBehaviour>(true))
                if(line.GetType().Name=="CurveVisualController")line.enabled=false;
            Phase("Meta rig integrated with existing XRI locomotion");

            string[] names={"Lost_Goggles_Child","Item_FloatBall","Item_Kickboard_A","Item_Kickboard_B","Item_SwimRing"};
            foreach(string name in names)
            {
                var target=All<Transform>().Single(x=>x.name==name).gameObject;
                await Install("Interactables/HandGrab",target);
                if(name=="Item_FloatBall") await Install("Interactables/DistanceHandGrab",target);
                foreach(var b in target.GetComponents<MonoBehaviour>())if(b.GetType().Name=="XRGrabInteractable")b.enabled=false;
                var grabbable=target.GetComponent<Grabbable>();
                grabbable.InjectOptionalRigidbody(target.GetComponent<Rigidbody>());
                grabbable.InjectOptionalKinematicWhileSelected(true);
                grabbable.InjectOptionalThrowWhenUnselected(true);
            }
            var root=new GameObject("Pool Entrance - Meta Interactions");
            var menu=root.AddComponent<PoolEntryMenu>();
            var forward=Vector3.ProjectOnPlane(origin.transform.forward,Vector3.up).normalized;
            var rotation=Quaternion.LookRotation(forward,Vector3.up);
            root.transform.SetPositionAndRotation(origin.transform.position+forward*1.65f+Vector3.up*1.46f,rotation);
            var panel=new GameObject("Entrance panel");panel.transform.SetParent(root.transform,false);menu.panel=panel;
            var dark=Material("Panel",new Color(.025f,.065f,.075f));
            var teal=Material("Button",new Color(.07f,.27f,.30f));
            var accent=Material("Accent",new Color(.24f,.76f,.72f));
            Box("Panel back",panel.transform,new Vector3(0,0,.04f),new Vector3(1.2f,1.12f,.045f),dark,false);
            Box("Header line",panel.transform,new Vector3(0,.40f,.007f),new Vector3(1.04f,.008f,.008f),accent,false);
            Text("Title",panel.transform,"THE MEMORY UNDER CHLORINE",new Vector3(0,.465f,-.005f),new Vector2(1.08f,.1f),.063f);
            Text("Subtitle",panel.transform,"POOL RECEPTION  /  INTERACTION CHECK-IN",new Vector3(0,.36f,-.005f),new Vector2(1.08f,.06f),.027f);
            string[] labels={"ENTER THE POOL","HOW TO PLAY","WATER SOUND  ON"};
            for(int i=0;i<3;i++)
            {
                var button=new GameObject("Entry button - "+labels[i]);button.transform.SetParent(panel.transform,false);button.transform.localPosition=new Vector3(0,.235f-i*.135f,-.008f);
                var box=button.AddComponent<BoxCollider>();box.size=new Vector3(1.04f,.105f,.024f);box.isTrigger=true;
                var component=button.AddComponent<EntryInteractionButton>();component.menu=menu;component.action=i;
                component.face=Box("Face",button.transform,Vector3.zero,new Vector3(1.04f,.105f,.024f),teal,false).GetComponent<Renderer>();
                component.label=Text("Label",button.transform,labels[i],new Vector3(0,0,-.016f),new Vector2(.98f,.09f),.044f);
                var pokeObjects=await Install("InteractableItems/Pokeable Item",button);
                var poke=button.GetComponentInChildren<PokeInteractable>(true);
                poke.transform.localPosition=new Vector3(0,0,-.014f);poke.transform.localRotation=Quaternion.identity;poke.transform.localScale=new Vector3(1.04f,.105f,.05f);
                // Keep the SDK's bounded plane and pressing thresholds; use the game's own button face.
                foreach(var visual in poke.GetComponentsInChildren<Renderer>(true))visual.enabled=false;
                await Install("InteractableItems/Pointable Item",button);
                var ray=button.GetComponentInChildren<RayInteractable>(true);
                foreach(var visual in ray.GetComponentsInChildren<Renderer>(true))visual.enabled=false;
                component.interactables=new MonoBehaviour[]{poke,ray};
                if(i==2)menu.soundButton=component;
            }
            menu.information=Text("Instructions",panel.transform,"Touch a button up close, or point and select from a distance.\nTry the goggles nearby and reach for the floating ball.",new Vector3(0,-.31f,-.008f),new Vector2(1.08f,.32f),.029f);
            menu.gatedGameplay=All<ShiftTasks>().Cast<Behaviour>().Concat(All<DoorSwing>()).Concat(All<AdditionalLevelRuntime>()).ToArray();
            menu.waterAmbience=All<GentleWaterAmbience>().Select(x=>x.GetComponent<AudioSource>()).ToArray();
            if(menu.waterAmbience.Length==0)throw new Exception("Water ambience source was not found");
            // Reposition existing items, retaining their task identity and respawn markers.
            var goggles=All<Transform>().Single(x=>x.name=="Lost_Goggles_Child");
            var tablePosition=origin.transform.position+forward*1.25f+origin.transform.right*.9f;
            var table=new GameObject("Reception grab practice table");table.transform.SetPositionAndRotation(tablePosition,rotation);
            Box("Tabletop",table.transform,new Vector3(0,.82f,0),new Vector3(.6f,.05f,.48f),dark,true);
            Box("Pedestal",table.transform,new Vector3(0,.4f,0),new Vector3(.12f,.8f,.12f),teal,true);
            goggles.position=tablePosition+Vector3.up*.90f;
            All<Transform>().Single(x=>x.name=="Home_Lost_Goggles_Child").position=goggles.position;
            Text("Grab instruction",table.transform,"GRAB THE GOGGLES\nBring your hand close + grip",new Vector3(0,1.08f,.16f),new Vector2(.7f,.16f),.032f);
            var ball=All<Transform>().Single(x=>x.name=="Item_FloatBall");
            ball.position=new Vector3(2.7f,.05f,-6.8f);
            All<Transform>().Single(x=>x.name=="Home_Item_FloatBall").position=ball.position;
            Phase("Demo items repositioned; original task and buoyancy components preserved");
            var scenes=EditorBuildSettings.scenes.ToList();
            scenes.RemoveAll(x=>x.path==ScenePath);scenes.Insert(0,new EditorBuildSettingsScene(ScenePath,true));EditorBuildSettings.scenes=scenes.ToArray();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
            Refine();Validate();Phase("Saved entrance scene and validated");
        }
        static void Refine()
        {
            var ovr=All<OVRCameraRig>().Single();
            var manager=ovr.GetComponent<OVRManager>();
            if(!ovr.GetComponent<MetaInteractionPreview>())ovr.gameObject.AddComponent<MetaInteractionPreview>();
            // Link does not expose XR_EXT_hand_joints_motion_range. Natural poses
            // keep controller-driven hands without requesting unsupported conformity.
            manager.controllerDrivenHandPosesType=OVRManager.ControllerDrivenHandPosesType.Natural;
            // XRI owns movement and collision. The comprehensive Meta prefab ships
            // a second gravity/locomotion stack, which otherwise moves this nested
            // tracking origin away from the camera (and eventually below the world).
            foreach(var child in ovr.GetComponentsInChildren<Transform>(true))
                if(child.name=="Locomotor" || child.name=="LocomotionControllerInteractorGroup" || child.name=="LocomotionHandInteractorGroup")
                    child.gameObject.SetActive(false);
            ovr.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            foreach(var visual in ovr.GetComponentsInChildren<RayInteractorRayVisual>(true))
            {
                visual.MaxRayVisualLength=3f;
                var raySettings=new SerializedObject(visual);
                raySettings.FindProperty("_hideWhenNoInteractable").boolValue=false;
                raySettings.ApplyModifiedPropertiesWithoutUndo();
            }
            var settings=new SerializedObject(manager);settings.FindProperty("_trackingOriginType").enumValueIndex=(int)OVRManager.TrackingOrigin.FloorLevel;settings.ApplyModifiedPropertiesWithoutUndo();
            var config=AssetDatabase.LoadAssetAtPath<OVRProjectConfig>("Assets/Oculus/OculusProjectConfig.asset");
            if(config){config.handTrackingSupport=OVRProjectConfig.HandTrackingSupport.ControllersAndHands;EditorUtility.SetDirty(config);}
            foreach(var button in All<EntryInteractionButton>())
            {
                foreach(var ray in button.GetComponentsInChildren<RayInteractable>(true))
                {
                    foreach(var renderer in ray.GetComponentsInChildren<Renderer>(true))renderer.enabled=false;
                    foreach(var debug in ray.GetComponentsInChildren<InteractableDebugVisual>(true))debug.gameObject.SetActive(false);
                }
            }
            var origin=All<XROrigin>().Single();origin.CameraFloorOffsetObject.transform.localPosition=Vector3.up*1.6f;
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
        }
        static void RefineGrabFeel()
        {
            var goggles=All<Grabbable>().Single(x=>x.name=="Lost_Goggles_Child");
            var bounds=goggles.GetComponent<Renderer>().bounds;
            var assist=goggles.transform.Find("Grab proximity volume");
            if(!assist){assist=new GameObject("Grab proximity volume").transform;assist.SetParent(goggles.transform,false);}
            assist.SetPositionAndRotation(bounds.center,Quaternion.identity);
            var box=assist.GetComponent<BoxCollider>();
            if(!box)box=assist.gameObject.AddComponent<BoxCollider>();
            box.isTrigger=true;
            box.size=new Vector3(bounds.size.x+.10f,Mathf.Max(.16f,bounds.size.y+.12f),bounds.size.z+.10f);
            // A separate trigger improves reach tolerance without changing the
            // thin physical mesh collider or the appearance of the goggles.
            foreach(var grab in goggles.GetComponentsInChildren<GrabInteractable>(true))
            {
                var so=new SerializedObject(grab);
                so.FindProperty("_useClosestPointAsGrabSource").boolValue=true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var ball=All<Grabbable>().Single(x=>x.name=="Item_FloatBall");
            foreach(var hand in ball.GetComponentsInChildren<Oculus.Interaction.HandGrab.DistanceHandGrabInteractable>(true))
            {
                // Preserve the initial distance, then steer using both hand
                // translation and orientation. Never pull the object to the hand.
                hand.transform.localPosition=Vector3.zero;
                var provider=hand.GetComponent<MoveFromTargetAtAnchorProvider>();
                if(!provider)provider=hand.gameObject.AddComponent<MoveFromTargetAtAnchorProvider>();
                hand.InjectOptionalMovementProvider(provider);
                var controller=hand.GetComponent<DistanceGrabInteractable>();
                if(controller){controller.InjectOptionalGrabSource(hand.transform);controller.InjectOptionalMovementProvider(provider);}
                var motion=provider.CreateMovement();
                var source=new Pose(new Vector3(2f,1f,6f),Quaternion.identity);
                var grip=new Pose(new Vector3(0f,1f,0f),Quaternion.Euler(0f,37f,0f));
                motion.StopAndSetPose(source);motion.MoveTo(grip);motion.Tick();
                Require(Vector3.Distance(motion.Pose.position,source.position)<.0001f,"remote grab must not pull or jump on selection");
                grip.position+=new Vector3(.2f,.1f,0f);motion.UpdateTarget(grip);motion.Tick();
                Require(Vector3.Distance(motion.Pose.position,source.position+new Vector3(.2f,.1f,0f))<.0001f,"remote grab must follow hand displacement one-to-one");
                float initialDistance=Vector3.Distance(source.position,new Vector3(0f,1f,0f));
                Vector3 beforeTurn=motion.Pose.position;
                grip.rotation=Quaternion.Euler(0f,47f,0f);motion.UpdateTarget(grip);motion.Tick();
                Require(Vector3.Distance(motion.Pose.position,beforeTurn)>.5f,"aiming must visibly steer the remote ball");
                Require(Mathf.Abs(Vector3.Distance(motion.Pose.position,grip.position)-initialDistance)<.0001f,"steering must preserve grab distance instead of pulling toward face");
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
            File.WriteAllText(Reports+"/grabfeel.txt","PASS: remote ball anchored at its original distance. No jump on selection; hand translation moves the ball; aiming 10 degrees visibly moves it while preserving distance. Goggles proximity trigger retained: "+box.size+". Physical colliders and release physics preserved.");
        }
        static void TestRemoteGrab()
        {
            var ball=All<Grabbable>().Single(x=>x.name=="Item_FloatBall");
            Require(ball.GrabPoints.Count==0,"release the ball before the remote integration check");
            var body=ball.GetComponent<Rigidbody>();
            var original=new Pose(ball.transform.position,ball.transform.rotation);
            var velocity=body.linearVelocity;var spin=body.angularVelocity;bool kinematic=body.isKinematic;
            const int pointer=987654321;
            try
            {
                var provider=ball.GetComponentInChildren<MoveFromTargetAtAnchorProvider>();
                var hand=ball.GetComponentInChildren<Oculus.Interaction.HandGrab.DistanceHandGrabInteractable>();
                var motion=provider.CreateMovement();
                var grip=new Pose(original.position+new Vector3(0,1,-3),Quaternion.identity);
                motion.StopAndSetPose(original);motion.MoveTo(grip);
                hand.PointableElement.ProcessPointerEvent(new PointerEvent(pointer,PointerEventType.Hover,motion.Pose,null));
                hand.PointableElement.ProcessPointerEvent(new PointerEvent(pointer,PointerEventType.Select,motion.Pose,null));
                Require(Vector3.Distance(ball.transform.position,original.position)<.001f,"actual ball must not jump when selected");
                var before=ball.transform.position;
                grip.rotation=Quaternion.Euler(-15,10,0);motion.UpdateTarget(grip);motion.Tick();
                hand.PointableElement.ProcessPointerEvent(new PointerEvent(pointer,PointerEventType.Move,motion.Pose,null));
                Require(Vector3.Distance(ball.transform.position,before)>.4f,"actual ball transform must move through Meta pointer/grabbable pipeline");
                Require(body.isKinematic,"grab must suspend buoyancy while selected");
                hand.PointableElement.ProcessPointerEvent(new PointerEvent(pointer,PointerEventType.Unselect,motion.Pose,null));
                Require(!body.isKinematic,"release must restore dynamic physics");
                File.WriteAllText(Reports+"/remote-integration.txt","PASS: actual scene ball selected without jump, moved >40 cm through Meta PointerEvent -> Grabbable -> transformer, suspended physics while held and restored dynamics on release. Ball state restored after test.");
            }
            finally
            {
                ball.ProcessPointerEvent(new PointerEvent(pointer,PointerEventType.Cancel,new Pose(ball.transform.position,ball.transform.rotation),null));
                ball.transform.SetPositionAndRotation(original.position,original.rotation);
                body.position=original.position;body.rotation=original.rotation;body.isKinematic=kinematic;
                if(!kinematic){body.linearVelocity=velocity;body.angularVelocity=spin;}
            }
        }
        static Material Material(string name,Color color)
        {
            string path=AssetsPath+"/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,path);}
            mat.SetColor("_BaseColor",color);mat.SetFloat("_Smoothness",.18f);return mat;
        }
        static GameObject Box(string name,Transform parent,Vector3 position,Vector3 scale,Material mat,bool collision)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=position;go.transform.localScale=scale;go.GetComponent<Renderer>().sharedMaterial=mat;
            if(!collision)Object.DestroyImmediate(go.GetComponent<Collider>());return go;
        }
        static TMP_Text Text(string name,Transform parent,string text,Vector3 position,Vector2 size,float fontSize)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.localPosition=position;
            var tmp=go.AddComponent<TextMeshPro>();tmp.font=TMP_Settings.defaultFontAsset;tmp.text=text;tmp.fontSize=fontSize*10;tmp.alignment=TextAlignmentOptions.Center;tmp.color=new Color(.87f,.96f,.95f);tmp.rectTransform.sizeDelta=size;tmp.textWrappingMode=TextWrappingModes.Normal;tmp.overflowMode=TextOverflowModes.Overflow;
            return tmp;
        }
        static void Require(bool condition,string text){if(!condition)throw new Exception("Entry validation: "+text);}
        static void Validate()
        {
            var menu=All<PoolEntryMenu>().Single();
            var buttons=menu.GetComponentsInChildren<EntryInteractionButton>(true);
            Require(buttons.Length==3,"three buttons required");
            foreach(var button in buttons){Require(button.interactables?.Length==2,"Poke and Ray missing");Require(button.GetComponentInChildren<PokeInteractable>(true),"Poke missing");Require(button.GetComponentInChildren<RayInteractable>(true),"Ray missing");}
            Require(All<Grabbable>().Length>=5,"five existing grab objects");
            Require(All<DistanceGrabInteractable>().Length>=1,"distance grab");
            Require(All<Camera>().Count(x=>x.enabled && x.gameObject.activeInHierarchy && x.CompareTag("MainCamera"))==1,"one main camera");
            var blocks=All<BuildingBlock>();
            string[] required={"81f55626-5fad-45e9-a1df-184f330da7ba","f8766c17-aaf8-4b55-9431-de8deea83842","3f1827c2-c682-46d8-999e-0954e37e833e","5838e892-31a4-4f65-a415-dc108aefa14c","76a013d1-7c16-4a60-9c1b-79b3691c0438"};
            foreach(var id in required)Require(blocks.Any(x=>x.BlockId==id),"official Building Block "+id);
            int missing=All<Transform>().Sum(x=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(x.gameObject));Require(missing==0,"missing scripts");
            File.WriteAllLines(Reports+"/validation.txt",new[]{"PASS: three buttons with Poke + Ray; five preserved grab objects; distance grab; one main camera; no missing scripts.","Official blocks: "+blocks.Length,"Scene: "+SceneManager.GetActiveScene().path}.Concat(blocks.Select(x=>x.BlockId+" "+x.name)));
        }
        static void PlayTest()
        {
            var menu=All<PoolEntryMenu>().Single();
            Require(!menu.Started,"fresh play session required");
            Require(menu.gatedGameplay.All(x=>!x || !x.enabled),"gameplay paused before start");
            Physics.SyncTransforms();
            foreach(var button in menu.GetComponentsInChildren<EntryInteractionButton>())
            {
                var ray=button.GetComponentInChildren<RayInteractable>();
                var from=button.transform.position-button.transform.forward*.5f;
                Require(ray.Raycast(new Ray(from,button.transform.forward),out var hit,1f,false),"ray hits actual button: "+button.name);
                Require(!ray.Raycast(new Ray(from+button.transform.right*1.2f,button.transform.forward),out hit,1f,false),"ray misses outside button bounds");
                var poke=button.GetComponentInChildren<PokeInteractable>();
                Require(poke.ClosestSurfacePatchHit(from,out hit),"poke surface reachable");
                Require(Vector3.Dot(hit.Normal,-button.transform.forward)>.99f,"poke surface faces the player");
            }
            menu.Perform(1);Require(menu.InstructionsVisible && menu.information.text.Contains("GRAB"),"instructions");
            menu.Perform(2);Require(!menu.SoundEnabled && menu.waterAmbience.All(x=>!x||x.mute),"mute water ambience");
            menu.Perform(2);Require(menu.SoundEnabled && menu.waterAmbience.All(x=>!x||!x.mute),"restore ambience");
            menu.Perform(0);Require(menu.Started && !menu.panel.activeSelf && menu.gatedGameplay.All(x=>!x||x.enabled),"start resumes gameplay");
            File.WriteAllText(Reports+"/playtest.txt","PASS: bounded Meta ray surfaces, forward-facing poke surfaces, instructions, water mute / unmute, gameplay gate, start. Hardware Poke / Ray / Grab / Distance Grab still require a Quest test.");
        }
        static void Capture()
        {
            var origin=All<XROrigin>().First();var camera=new GameObject("Entry preview camera").AddComponent<Camera>();
            var metaRenderers=All<OVRCameraRig>().SelectMany(x=>x.GetComponentsInChildren<Renderer>(true)).Where(x=>x.enabled).ToArray();
            foreach(var renderer in metaRenderers)renderer.enabled=false;
            camera.CopyFrom(origin.Camera);camera.enabled=false;camera.tag="Untagged";camera.transform.SetPositionAndRotation(origin.transform.position+Vector3.up*1.6f,origin.transform.rotation);camera.fieldOfView=65;camera.nearClipPlane=.03f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;camera.GetUniversalAdditionalCameraData().allowXRRendering=false;
            var target=new RenderTexture(1440,1000,24);target.Create();
            camera.targetTexture=target;
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};RenderPipeline.SubmitRenderRequest(camera,request);
            var old=RenderTexture.active;RenderTexture.active=target;var texture=new Texture2D(1440,1000,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1440,1000),0,0);texture.Apply();File.WriteAllBytes(Reports+"/entrance.png",texture.EncodeToPNG());RenderTexture.active=old;
            camera.targetTexture=null;Object.DestroyImmediate(texture);target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(camera.gameObject);
            foreach(var renderer in metaRenderers)if(renderer)renderer.enabled=true;
        }
    }
}

