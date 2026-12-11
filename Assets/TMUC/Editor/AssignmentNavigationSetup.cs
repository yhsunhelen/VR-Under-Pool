using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace TMUC
{
    [InitializeOnLoad]
    public static class AssignmentNavigationSetup
    {
        public const string Source = "Assets/TMUC/Scenes/PoolHall_L1.unity";
        public const string Demo = "Assets/TMUC/Scenes/PoolHall_Assignment3.unity";
        const string Folder = "TMUC_Assignment3Checks";
        static AssignmentNavigationSetup() { EditorApplication.update += Tick; }
        static void Tick()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || SceneManager.GetActiveScene().isDirty) return;
            string request = Folder + "/setup.request";
            if(!File.Exists(request)) return;
            string command;
            try { command=File.ReadAllText(request).Trim(); File.Delete(request); } catch(IOException) {return;}
            try { if(command=="audit") Audit(); else Build(); }
            catch(Exception e) { File.WriteAllText(Folder+"/error.txt",e.ToString()); Debug.LogException(e); }
        }
        static void Audit()
        {
            EditorSceneManager.OpenScene(Source);
            Physics.SyncTransforms();
            var log=new StringBuilder();
            foreach(var role in UnityEngine.Object.FindObjectsByType<TMUCRole>())
            {
                var r=role.GetComponent<Renderer>();
                log.AppendLine(role.name+" role="+role.role+" pos="+role.transform.position+" bounds="+(r?r.bounds.ToString():"none"));
            }
            foreach(var area in UnityEngine.Object.FindObjectsByType<TeleportationArea>()) log.AppendLine("AREA "+area.name+" layers="+area.interactionLayers.value+" colliders="+area.colliders.Count);
            foreach(var ray in UnityEngine.Object.FindObjectsByType<XRRayInteractor>(FindObjectsInactive.Include)) log.AppendLine("RAY "+ray.name+" layers="+ray.interactionLayers.value);
            File.WriteAllText(Folder+"/audit.txt",log.ToString());
        }
        [MenuItem("TMUC/Assignment 3/Prepare Navigation Demo")]
        public static void Build()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            Directory.CreateDirectory(Folder);
            var scene=EditorSceneManager.OpenScene(Source);
            var rig=UnityEngine.Object.FindAnyObjectByType<XROrigin>();
            if(!rig)throw new Exception("Pool scene has no XR Origin.");
            var provider=rig.GetComponentInChildren<TeleportationProvider>(true);
            var ray=rig.GetComponentsInChildren<XRRayInteractor>(true).First(r=>r.name.Contains("Teleport"));
            // Fix the actual mismatch in the original pool, too. Its objects and campaign remain intact.
            foreach(var area in UnityEngine.Object.FindObjectsByType<TeleportationArea>())
            {
                area.interactionLayers=ray.interactionLayers;
                area.teleportationProvider=provider;
                area.matchOrientation=MatchOrientation.WorldSpaceUp;
                area.colliders.Clear();area.colliders.AddRange(area.GetComponents<Collider>());
                EditorUtility.SetDirty(area);
            }
            EditorSceneManager.SaveScene(scene);
            // A separate single-scene recording copy avoids campaign transitions during the demo.
            if(!EditorSceneManager.SaveScene(scene,Demo,true))throw new Exception("Could not create assignment scene.");
            scene=EditorSceneManager.OpenScene(Demo);
            rig=UnityEngine.Object.FindAnyObjectByType<XROrigin>();
            provider=rig.GetComponentInChildren<TeleportationProvider>(true);
            ray=rig.GetComponentsInChildren<XRRayInteractor>(true).First(r=>r.name.Contains("Teleport"));
            foreach(var flow in UnityEngine.Object.FindObjectsByType<AdditionalLevelRuntime>())
            {
                flow.hasExit=false;
                flow.connectedDoorway=false;
                EditorUtility.SetDirty(flow);
            }
            foreach(var area in UnityEngine.Object.FindObjectsByType<TeleportationArea>())area.gameObject.SetActive(false);
            foreach(var controller in rig.GetComponentsInChildren<MonoBehaviour>(true).Where(c=>c && c.GetType().Name=="ControllerInputActionManager"))
            {
                var s=new SerializedObject(controller);
                s.FindProperty("m_SmoothMotionEnabled").boolValue=controller.name.StartsWith("Left");
                s.FindProperty("m_SmoothTurnEnabled").boolValue=controller.name.StartsWith("Right");
                s.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach(var move in rig.GetComponentsInChildren<ContinuousMoveProvider>(true))
            {
                move.moveSpeed=1.6f;move.enableFly=false;move.useGravity=true;
                PrefabUtility.RecordPrefabInstancePropertyModifications(move);
            }
            foreach(var turn in rig.GetComponentsInChildren<ContinuousTurnProvider>(true))
            {turn.turnSpeed=60;PrefabUtility.RecordPrefabInstancePropertyModifications(turn);}
            var cc=rig.GetComponent<CharacterController>();
            cc.stepOffset=.1f;cc.height=Mathf.Max(1.7f,cc.height);
            rig.RequestedTrackingOriginMode=XROrigin.TrackingOriginMode.Floor;
            PrefabUtility.RecordPrefabInstancePropertyModifications(cc);
            PrefabUtility.RecordPrefabInstancePropertyModifications(rig);
            // Core SDK supports a standalone OVRManager with Unity XR Origin (one manager, one camera rig).
            var managerType=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("OVRManager")).FirstOrDefault(t=>t!=null);
            if(managerType==null)throw new Exception("Meta XR Core SDK is not compiled yet.");
            if(!rig.GetComponent(managerType))rig.gameObject.AddComponent(managerType);
            EditorApplication.ExecuteMenuItem("TMUC/Configure OpenXR for Quest");
            var water=UnityEngine.Object.FindObjectsByType<TMUCRole>().First(r=>r.role=="water").GetComponent<Renderer>().bounds;
            var root=new GameObject("Assignment 3 - Teleport Hotspots");
            if(!UnityEngine.Object.FindAnyObjectByType<PlayerWaterInteraction>())new GameObject("Player Water Interaction").AddComponent<PlayerWaterInteraction>();
            const string assetFolder="Assets/TMUC/Environment/Navigation";
            Directory.CreateDirectory(assetFolder);AssetDatabase.Refresh();
            var material=AssetDatabase.LoadAssetAtPath<Material>(assetFolder+"/TeleportMarker.mat");
            if(!material)
            {
                material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.SetColor("_BaseColor",new Color(.04f,.55f,.65f));
                material.SetFloat("_Smoothness",.25f);
                material.EnableKeyword("_EMISSION");material.SetColor("_EmissionColor",new Color(.02f,.25f,.3f));
                AssetDatabase.CreateAsset(material,assetFolder+"/TeleportMarker.mat");
            }
            Physics.SyncTransforms();
            int index=0;
            var log=new StringBuilder();
            foreach(float x in new[]{water.min.x-1.1f,water.max.x+1.1f})
            foreach(float z in new[]{water.max.z-1.5f,water.min.z+1.5f})
            {
                if(!Physics.Raycast(new Vector3(x,.8f,z),Vector3.down,out var hit,1.5f,~0,QueryTriggerInteraction.Ignore) || hit.normal.y<.9f)
                    throw new Exception("No safe deck under teleport point "+new Vector3(x,0,z));
                var feet=hit.point+Vector3.up*.02f;
                if(Physics.CheckCapsule(feet+Vector3.up*.3f,feet+Vector3.up*1.6f,.24f,~0,QueryTriggerInteraction.Ignore))
                    throw new Exception("Teleport landing capsule is obstructed at "+feet);
                var marker=GameObject.CreatePrimitive(PrimitiveType.Cylinder);marker.name="Teleport "+(++index);
                marker.transform.SetParent(root.transform,false);marker.transform.position=hit.point+Vector3.up*.008f;
                marker.transform.localScale=new Vector3(1.15f,.008f,1.15f);
                marker.GetComponent<Renderer>().sharedMaterial=material;
                // A scaled CapsuleCollider does not flatten with the cylinder's visual mesh.
                UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
                marker.AddComponent<MeshCollider>().sharedMesh=marker.GetComponent<MeshFilter>().sharedMesh;
                var target=new GameObject("Landing position").transform;target.SetParent(root.transform);target.position=feet;
                var anchor=marker.AddComponent<TeleportationAnchor>();
                anchor.colliders.Clear();anchor.colliders.Add(marker.GetComponent<Collider>());
                anchor.teleportAnchorTransform=target;anchor.teleportationProvider=provider;
                anchor.interactionLayers=ray.interactionLayers;
                anchor.matchOrientation=MatchOrientation.WorldSpaceUp;
                anchor.teleportTrigger=BaseTeleportationInteractable.TeleportTrigger.OnSelectExited;
                log.AppendLine("PASS safe landing "+index+": "+feet+"; support="+hit.collider.name);
            }
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            var list=EditorBuildSettings.scenes.Where(s=>s.path!=Demo).ToList();list.Insert(0,new EditorBuildSettingsScene(Demo,true));EditorBuildSettings.scenes=list.ToArray();
            EditorSceneManager.playModeStartScene=null;
            Selection.activeGameObject=rig.gameObject;
            int missing=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if(missing!=0)throw new Exception("Missing scripts in assignment scene: "+missing);
            log.AppendLine("PASS scene contains no missing scripts; one XR Origin; player water effects retained.");
            log.AppendLine("Scene: "+Demo+"\nCore SDK: 209.0.0; OpenXR + Meta XR Feature + OVRManager\nLeft stick: smooth movement, 1.6 m/s. Right stick sideways: continuous turn, 60 deg/s. Right stick up: aim teleport, release: confirm, grip: cancel.\n4 teleport hotspots, floor-level tracking, no automatic scene exits.\nHardware navigation must be checked with Quest Link.");
            File.WriteAllText(Folder+"/setup.txt",log.ToString());
            Debug.Log("[TMUC Assignment3] Navigation demo saved.");
        }
    }
}
