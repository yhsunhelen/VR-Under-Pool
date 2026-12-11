using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Oculus.Interaction;
using TMPro;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace TMUC
{
    [InitializeOnLoad]
    public static class CompleteGameBuilder
    {
        static bool busy;
        static CompleteGameBuilder() { EditorApplication.update += Tick; }
        static void Tick()
        {
            if(busy || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)return;
            string request=Report+"/run.request";
            if(!File.Exists(request))return;
            string command=File.ReadAllText(request).Trim();File.Delete(request);
            if(command=="prepare")Prepare();
            else if(command=="build")BuildWindows();
        }
        const string Root="Assets/TMUC/";
        const string Report="TMUC_CompleteGameChecks";
        const string RigPath=Root+"Resources/TMUCCompleteGameRig.prefab";
        static T[] All<T>() where T:Object => Object.FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None);
        static void Log(string text) { Directory.CreateDirectory(Report); File.AppendAllText(Report+"/prepare.txt",text+"\n"); Debug.Log("[TMUC COMPLETE] "+text); }
        public static async void Prepare()
        {
            busy=true;
            try
            {
                Directory.CreateDirectory(Report);File.WriteAllText(Report+"/prepare.txt","Preparing complete game\n");
                EditorSceneManager.OpenScene(Root+"Scenes/PoolHall_L1.unity");
                MakeMenu();
                var sourceRig=All<XROrigin>().Single();
                if(!sourceRig.GetComponent<GameInputMode>())sourceRig.gameObject.AddComponent<GameInputMode>();
                PrefabUtility.SaveAsPrefabAsset(sourceRig.gameObject,RigPath);
                foreach(string name in GameProgress.Scenes)
                {
                    EditorSceneManager.OpenScene(Root+"Scenes/"+name+".unity");
                    var origin=All<XROrigin>().Single();
                    if(!origin.GetComponent<GameInputMode>())origin.gameObject.AddComponent<GameInputMode>();
                    var position=origin.transform.position;var rotation=origin.transform.rotation;
                    if(name!="PoolHall_L1")
                    {
                        Object.DestroyImmediate(origin.gameObject);
                        var rig=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RigPath));
                        rig.transform.SetPositionAndRotation(position,rotation);origin=rig.GetComponent<XROrigin>();
                    }
                    foreach(var oldMenu in All<PoolEntryMenu>()) Object.DestroyImmediate(oldMenu.gameObject);
                    var tasks=All<ShiftTasks>().FirstOrDefault();
                    if(tasks)
                    {
                        tasks.socketRadius=.55f;
                        foreach(var item in tasks.items)
                        {
                            if(!item.body)throw new Exception(name+": missing task body");
                            var target=item.body.gameObject;
                            if(!target.GetComponent<Grabbable>()) await Install("Interactables/HandGrab",target);
                            if(!target.GetComponentInChildren<DistanceGrabInteractable>(true)) await Install("Interactables/DistanceHandGrab",target);
                            foreach(var component in target.GetComponents<MonoBehaviour>())if(component.GetType().Name=="XRGrabInteractable")component.enabled=false;
                            var grabbable=target.GetComponent<Grabbable>();
                            grabbable.InjectOptionalRigidbody(item.body);grabbable.InjectOptionalKinematicWhileSelected(true);grabbable.InjectOptionalThrowWhenUnselected(true);
                            foreach(var hand in target.GetComponentsInChildren<Oculus.Interaction.HandGrab.DistanceHandGrabInteractable>(true))
                            {
                                hand.transform.localPosition=Vector3.zero;
                                var provider=hand.GetComponent<MoveFromTargetAtAnchorProvider>() ?? hand.gameObject.AddComponent<MoveFromTargetAtAnchorProvider>();
                                hand.InjectOptionalMovementProvider(provider);
                                var controller=hand.GetComponent<DistanceGrabInteractable>();
                                if(controller){controller.InjectOptionalGrabSource(hand.transform);controller.InjectOptionalMovementProvider(provider);}
                            }
                        }
                        AddDestinations(tasks);
                    }
                    ValidateScene(name);
                    EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                    Log("Saved "+name+"; "+(tasks?tasks.RequiredCount:0)+" required items; "+All<DistanceGrabInteractable>().Length+" remote interactables");
                }
                var flow=AssetDatabase.LoadAssetAtPath<LevelFlowSettings>(Root+"Resources/TMUCLevelFlow.asset");flow.bypassTasks=false;EditorUtility.SetDirty(flow);
                EditorBuildSettings.scenes=GameProgress.Scenes.Select(s=>new EditorBuildSettingsScene(Root+"Scenes/"+s+".unity",true)).ToArray();
                PlayerSettings.productName="The Memory Under Chlorine";
                PlayerSettings.companyName="TMUC";
                PlayerSettings.runInBackground=true;
                PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=800;
                PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
                AssetDatabase.SaveAssets();
                EditorSceneManager.OpenScene(Root+"Scenes/Corridor_00_Intro.unity");
                Log("PREPARE PASS: 9 story scenes; puzzle locks enabled; consistent controller rig; main menu prefab ready.");
                if(Application.isBatchMode)EditorApplication.Exit(0);
            }
            catch(Exception e){Log("FAIL "+e);if(Application.isBatchMode)EditorApplication.Exit(1);else Debug.LogException(e);}
            finally{busy=false;}
        }
        static async Task Install(string path,GameObject target)
        {
            Directory.CreateDirectory("TMUC_EntryChecks");
            var method=typeof(EntryInteractionSetup).GetMethod("Install",BindingFlags.Static|BindingFlags.NonPublic);
            if(method==null)throw new Exception("Meta block installer not found");
            await (Task<System.Collections.Generic.List<GameObject>>)method.Invoke(null,new object[]{path,target});
        }
        static void MakeMenu()
        {
            var original=All<PoolEntryMenu>().FirstOrDefault();
            if(!original && AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Resources/TMUCCompleteGameMenu.prefab"))return;
            if(!original)throw new Exception("Original entrance menu or complete-game prefab is required");
            var clone=Object.Instantiate(original.gameObject);var menu=clone.GetComponent<PoolEntryMenu>();
            clone.name="TMUC Complete Game Menu";menu.fullGameMenu=true;menu.gatedGameplay=Array.Empty<Behaviour>();menu.waterAmbience=Array.Empty<AudioSource>();
            var panel=menu.panel.transform;var buttons=menu.GetComponentsInChildren<EntryInteractionButton>(true).OrderBy(b=>b.action).ToList();
            for(int action=3;action<6;action++)
            {
                var copy=Object.Instantiate(buttons[0].gameObject,panel).GetComponent<EntryInteractionButton>();copy.action=action;buttons.Add(copy);
            }
            string[] labels={"START NEW GAME","HOW TO PLAY","WATER SOUND  ON","CONTINUE SAVED GAME","RESTART THIS ROOM","QUIT"};
            for(int i=0;i<buttons.Count;i++)
            {
                var button=buttons[i];button.name="Game button "+i;button.menu=menu;button.label.text=labels[i];button.transform.localPosition=new Vector3(0,.60f-i*.135f,-.008f);
            }
            panel.Find("Panel back").localScale=new Vector3(1.3f,1.95f,.045f);
            panel.Find("Header line").localPosition=new Vector3(0,.81f,.007f);
            panel.Find("Title").localPosition=new Vector3(0,.88f,-.005f);
            var subtitle=panel.Find("Subtitle");subtitle.localPosition=new Vector3(0,.75f,-.005f);subtitle.GetComponent<TMP_Text>().text="A NIGHT SHIFT THROUGH THREE POOLS";
            menu.information.transform.localPosition=new Vector3(0,-.50f,-.008f);menu.information.rectTransform.sizeDelta=new Vector2(1.16f,.65f);menu.information.fontSize=.245f;
            PrefabUtility.SaveAsPrefabAsset(clone,Root+"Resources/TMUCCompleteGameMenu.prefab");Object.DestroyImmediate(clone);
            Log("Created start/pause/ending menu with saved-game and restart actions");
        }
        static void AddDestinations(ShiftTasks tasks)
        {
            var previous=GameObject.Find("Task destinations");if(previous)Object.DestroyImmediate(previous);
            var root=new GameObject("Task destinations");
            Marker(root.transform,"RETURN BOARDS",tasks.sockets.Where(s=>s).Aggregate(Vector3.zero,(p,s)=>p+s.position)/Mathf.Max(1,tasks.sockets.Count)+Vector3.up*.6f);
            Marker(root.transform,"RETURN FLOATS",tasks.returnZone.center+Vector3.up*.6f);
            Marker(root.transform,"LOST & FOUND\nOptional memory",tasks.lostAndFound.center+Vector3.up*.6f);
        }
        static void Marker(Transform parent,string words,Vector3 position)
        {
            var go=new GameObject(words);go.transform.SetParent(parent);go.transform.position=position;
            var text=go.AddComponent<TextMeshPro>();text.font=TMP_Settings.defaultFontAsset;text.fontSize=.42f;text.alignment=TextAlignmentOptions.Center;text.rectTransform.sizeDelta=new Vector2(2,.5f);text.color=new Color(.5f,1,.88f);text.text=words;go.AddComponent<TaskDestinationLabel>();
        }
        static void ValidateScene(string name)
        {
            if(All<OVRCameraRig>().Length!=1 || All<XROrigin>().Length!=1)throw new Exception(name+": inconsistent player rig");
            if(All<Camera>().Count(c=>c.enabled&&c.CompareTag("MainCamera")&&c.gameObject.activeInHierarchy)!=1)throw new Exception(name+": expected one main camera");
            var tasks=All<ShiftTasks>().FirstOrDefault();
            if(tasks)
            {
                if(tasks.RequiredCount!=4 || tasks.sockets.Count<2 || !tasks.door)throw new Exception(name+": invalid task configuration");
                foreach(var item in tasks.items)if(!item.body || !item.home || !item.body.GetComponentInChildren<DistanceGrabInteractable>(true))throw new Exception(name+": unreachable task item");
            }
            var flow=All<AdditionalLevelRuntime>().Single();
            if(flow.hasExit && (!flow.connectedDoorway || !flow.nextPreview))throw new Exception(name+": missing doorway continuation");
            int missing=All<Transform>().Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));if(missing>0)throw new Exception(name+": missing scripts "+missing);
        }
        public static void BuildWindows()
        {
            Directory.CreateDirectory(Report);
            try
            {
                var flow=Resources.Load<LevelFlowSettings>("TMUCLevelFlow");if(!flow || flow.bypassTasks)throw new Exception("Puzzle bypass is enabled");
                PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=800;PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[]{UnityEngine.Rendering.GraphicsDeviceType.Direct3D11});
                AssetDatabase.SaveAssets();
                string output=Path.GetFullPath("Builds/CompleteGame_20261202/TheMemoryUnderChlorine.exe");Directory.CreateDirectory(Path.GetDirectoryName(output));
                var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=GameProgress.Scenes.Select(s=>Root+"Scenes/"+s+".unity").ToArray(),target=BuildTarget.StandaloneWindows64,locationPathName=output,options=BuildOptions.None});
                File.WriteAllText(Report+"/build.txt",report.summary.result+"\nErrors: "+report.summary.totalErrors+"\nWarnings: "+report.summary.totalWarnings+"\n"+output);
                if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Player build failed");
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(output),"Start_Quest_Link.cmd"),"@echo off\r\nstart \"\" \"%~dp0TheMemoryUnderChlorine.exe\" -vr\r\n");
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(output),"HOW_TO_PLAY.txt"),
                    "THE MEMORY UNDER CHLORINE\r\n\r\nDouble-click TheMemoryUnderChlorine.exe for desktop play. Keep this entire folder together.\r\n"+
                    "WASD: walk. Hold right mouse: look. Aim and hold left mouse: remotely move equipment. Mouse wheel: change holding distance. Release left mouse: put down. Esc: pause / controls / restart room.\r\n\r\n"+
                    "Close three pools. In each room, return the two boards to separate cabinet slots and the ring and ball to RETURN FLOATS. Release each item in its destination. Four completed returns unlock the STAFF ONLY exit. Follow each corridor to the next pool.\r\n"+
                    "Optional memories: goggles in pool 1, a swim pass in pool 2, slippers in pool 3. Return each to LOST & FOUND before leaving the room. All three lead to the closed-shift ending; otherwise the pool blooms.\r\n\r\n"+
                    "Checkpoints are saved when entering a room. Continue Saved Game resumes that room with its objects reset, retaining memories from earlier rooms. Restart This Room resets only the current room.\r\n\r\n"+
                    "Quest Link: connect the headset first, then run Start_Quest_Link.cmd. Left stick moves, right stick turns. Hold grip and aim to steer remotely grabbed objects at their original distance. Trigger selects menu buttons. Left Menu pauses. Existing teleport controls remain available.\r\n"+
                    "Unity project: C:\\599\\My project. Scenes: Assets/TMUC/Scenes. Development bypass remains in Assets/TMUC/Resources/TMUCLevelFlow.asset and is OFF in this build.\r\n");
                if(Application.isBatchMode)EditorApplication.Exit(0);
            }
            catch(Exception e){File.WriteAllText(Report+"/build-error.txt",e.ToString());Debug.LogException(e);if(Application.isBatchMode)EditorApplication.Exit(1);}
        }
        [MenuItem("TMUC/Complete Game/Play on computer")]
        static void PlayDesktop(){UnityEditor.SessionState.SetBool("TMUC.PlayVR",false);if(!EditorApplication.isPlaying)EditorApplication.isPlaying=true;}
        [MenuItem("TMUC/Complete Game/Play with Quest Link")]
        static void PlayVR(){UnityEditor.SessionState.SetBool("TMUC.PlayVR",true);if(!EditorApplication.isPlaying)EditorApplication.isPlaying=true;}
    }
}
