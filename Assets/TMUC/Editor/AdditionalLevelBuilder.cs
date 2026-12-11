using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using Object = UnityEngine.Object;

namespace TMUC
{
    public static class AdditionalLevelBuilder
    {
        const string Root="Assets/TMUC";
        const string SceneRoot=Root+"/Scenes";
        const string ModelRoot=Root+"/Models/Levels";
        const string TextureRoot=Root+"/Textures/Levels";
        const string MaterialRoot=Root+"/Materials/Levels";
        static string ReportRoot=>Path.GetFullPath("TMUC_LevelImport");
        [Serializable] class Def { public string name,tex,pbr; public float[] color,emit,tint; public float rough,metal,strength,transmission,alpha=1; public bool emit_tex; }
        [Serializable] class Table { public Def[] materials; }
        [Serializable] class Result { public string scene; public int objects,grabbables,missingScripts,missingMaterials; public float waterHeight; public string[] notes; }
        [Serializable] class Report { public Result[] scenes; }
        static Dictionary<string,Def> defs;
        static Dictionary<string,string> textures;
        static Material referenceWater;
        static readonly string[] Groups={"04_Corridor","02_Pool_Empty","03_Pool_Inverted","04_Corridor","04_Corridor","04_Corridor","05_Ending_Outside","05_Ending_Outside"};
        static readonly string[] Models={"Corridor_00_Intro","PoolHall_02_Empty","PoolHall_03_Inverted","Corridor_01_Clean","Corridor_02_Damp","Corridor_03_Overgrown","Ending_Closed","Ending_Bloom"};
        static readonly string[] Scenes={"Corridor_00_Intro","PoolHall_L2","PoolHall_L3","Corridor_01_Clean","Corridor_02_Damp","Corridor_03_Overgrown","Ending_Closed","Ending_Bloom"};
        static readonly string[] Next={"PoolHall_L1","Corridor_02_Damp","Corridor_03_Overgrown","PoolHall_L2","PoolHall_L3","Ending_Closed","",""};

        [MenuItem("TMUC/Build Additional Levels")]
        public static void Build()
        {
            if(EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before building levels.");
            Directory.CreateDirectory(ReportRoot);
            try
            {
                Directory.CreateDirectory(SceneRoot); Directory.CreateDirectory(MaterialRoot);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                defs=JsonUtility.FromJson<Table>(File.ReadAllText(Root+"/Documentation/Levels/Materials.json")).materials.ToDictionary(d=>d.name);
                textures=new Dictionary<string,string>();
                foreach(var path in Directory.GetFiles(TextureRoot,"*.png",SearchOption.AllDirectories))
                {
                    var p=path.Replace('\\','/'); textures[Path.GetFileName(p)]=p;
                    var ti=(TextureImporter)AssetImporter.GetAtPath(p);
                    bool normal=p.EndsWith("_N.png");
                    ti.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
                    ti.maxTextureSize=p.Contains("T_Sky_")?2048:1024;
                    ti.alphaIsTransparency=!normal; ti.SaveAndReimport();
                }
                referenceWater=AssetDatabase.FindAssets("t:Material",new[]{Root+"/Materials/Level1"})
                    .Select(g=>AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)))
                    .First(m=>m.shader && m.shader.name=="TMUC/Water");
                var reports=new List<Result>();
                for(int i=0;i<Models.Length;i++) reports.Add(BuildOne(i));
                string[] order={"Corridor_00_Intro","PoolHall_L1","Corridor_01_Clean","PoolHall_L2","Corridor_02_Damp","PoolHall_L3","Corridor_03_Overgrown","Ending_Closed","Ending_Bloom"};
                var scenePaths=order.Select(n=>SceneRoot+"/"+n+".unity").ToArray();
                EditorBuildSettings.scenes=scenePaths.Select(p=>new EditorBuildSettingsScene(p,true))
                    .Concat(EditorBuildSettings.scenes.Where(s=>!scenePaths.Contains(s.path))).ToArray();
                File.WriteAllText(ReportRoot+"/report.json",JsonUtility.ToJson(new Report{scenes=reports.ToArray()},true));
                AssetDatabase.SaveAssets();
                EditorSceneManager.OpenScene(SceneRoot+"/Corridor_00_Intro.unity");
                Debug.Log("[TMUC LEVELS] SUCCESS: generated and checked eight additional scenes.");
            }
            catch(Exception e){ File.WriteAllText(ReportRoot+"/error.txt",e.ToString()); Debug.LogException(e); if(Application.isBatchMode) EditorApplication.Exit(1); throw; }
        }

        static Result BuildOne(int index)
        {
            string name=Scenes[index], group=Groups[index], fbx=ModelRoot+"/"+group+"/"+Models[index]+".fbx";
            bool pool=name.StartsWith("PoolHall"), inverted=name=="PoolHall_L3", empty=name=="PoolHall_L2", ending=name.StartsWith("Ending");
            Debug.Log("[TMUC LEVELS] Building "+name);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if(!prefab) throw new Exception("Missing model: "+fbx);
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var model=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(model,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            model.transform.rotation=Quaternion.Euler(-90,0,0)*model.transform.rotation;
            var roles=model.GetComponentsInChildren<TMUCRole>(true);
            if(roles.Length<10) throw new Exception("Model roles missing: "+fbx);
            var names=model.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
            var mats=new Dictionary<string,Material>();
            foreach(var renderer in model.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>
                {
                    if(!m) throw new Exception("Missing source material on "+renderer.name);
                    if(!mats.TryGetValue(m.name,out var replacement)) mats[m.name]=replacement=MaterialFor(m,name);
                    return replacement;
                }).ToArray();
            }
            var waterRole=roles.FirstOrDefault(r=>r.role=="water" || r.role=="water_inverted" || r.role=="trigger_memory_water");
            Bounds water=waterRole?waterRole.GetComponent<Renderer>().bounds:new Bounds();
            if(waterRole && water.size.y>0.05f) throw new Exception("Water is not horizontal in "+name+": "+water);
            if(pool && (empty?Mathf.Abs(water.center.y+0.15f)>0.1f:Mathf.Abs(water.center.y-6.15f)>0.1f)) throw new Exception("Unexpected water height in "+name+": "+water.center.y);
            var runtime=new GameObject("Level Flow").AddComponent<AdditionalLevelRuntime>();
            runtime.nextScene=Next[index]; runtime.chooseEnding=name=="Corridor_03_Overgrown";
            ShiftTasks tasks=pool?new GameObject("ShiftTasks").AddComponent<ShiftTasks>():null;
            runtime.tasks=tasks;
            var indicators=new SortedDictionary<string,IndicatorPulse>();
            var returnRole=roles.FirstOrDefault(r=>r.role=="trigger_return_zone");
            Bounds returnZone=returnRole?returnRole.GetComponent<Renderer>().bounds:new Bounds();
            foreach(var r in roles)
            {
                string role=r.role??""; var go=r.gameObject; var rend=go.GetComponent<Renderer>();
                if(role.StartsWith("trigger_"))
                {
                    if(rend)
                    {
                        var bounds=rend.bounds;
                        if(tasks && role=="trigger_return_zone") tasks.returnZone=bounds;
                        if(tasks && role=="trigger_lost_and_found") tasks.lostAndFound=bounds;
                        if(role=="trigger_exit" || role=="trigger_corridor_end")
                        { runtime.hasExit=true; runtime.exitZone=bounds; runtime.exitZone.Expand(new Vector3(0.1f,3f,0.1f)); }
                        if(role=="trigger_memory_water") {runtime.memoryWater=true;runtime.memoryBounds=bounds;runtime.memorySurface=bounds.center.y;}
                        rend.enabled=false;
                    }
                    continue;
                }
                if(role=="teleport_area")
                { go.AddComponent<MeshCollider>(); go.AddComponent<TeleportationArea>(); if(rend)rend.enabled=false; continue; }
                if(role.StartsWith("grab_"))
                {
                    var rb=go.AddComponent<Rigidbody>(); rb.mass=role=="grab_lost_item"?0.1f:0.3f;
                    rb.interpolation=RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                    foreach(var mf in go.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>().convex=true;
                    var grab=go.AddComponent<XRGrabInteractable>(); grab.movementType=UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable.MovementType.Kinematic;
                    string taskRole=role=="grab_return_zone_gravity_up"?"grab_return_zone":role;
                    if(tasks) tasks.items.Add(new ShiftTasks.Item{body=rb,role=taskRole,home=names.TryGetValue("Home_"+go.name,out var home)?home:null});
                    if((empty && role=="grab_return_zone") || role=="grab_return_zone_gravity_up" || (inverted && go.name=="Item_Kickboard_A"))
                    {
                        var floater=go.AddComponent<LevelFloat>(); floater.mode=empty?LevelFloat.Mode.Memory:role=="grab_return_zone_gravity_up"?LevelFloat.Mode.Upward:LevelFloat.Mode.TetheredNormal;
                        floater.surface=water.center.y; floater.water=water; floater.returnZone=returnZone;
                        var tetherRole=roles.FirstOrDefault(x=>x.role=="tether_breakable_"+go.name); floater.tether=tetherRole?tetherRole.gameObject:null;
                        rb.useGravity=floater.mode==LevelFloat.Mode.TetheredNormal;
                    }
                    continue;
                }
                if(role=="xr_socket_kickboard" && tasks){tasks.sockets.Add(go.transform);continue;}
                if(role.StartsWith("indicator_light") && tasks && rend)
                {
                    var ip=go.AddComponent<IndicatorPulse>(); ip.offMaterial=rend.sharedMaterial;
                    ip.onMaterial=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Level1/MAT_Indicator_On.mat");
                    indicators[go.name]=ip; continue;
                }
                if(role.StartsWith("door_hinge"))
                {
                    if(go.GetComponent<MeshFilter>())go.AddComponent<MeshCollider>();
                    var door=go.AddComponent<DoorSwing>();
                    if(tasks) tasks.door=door; else runtime.corridorDoor=door;
                    continue;
                }
                if(role=="decor_float") go.AddComponent<FloatBob>();
                if(role=="water" || role=="water_inverted")
                {
                    var wm=new Material(referenceWater){name="Water_"+name};
                    if(inverted){wm.SetColor("_ShallowColor",new Color(0.45f,0.78f,0.78f,0.35f));wm.SetFloat("_SwellHeight",0.012f);}
                    AssetDatabase.CreateAsset(wm,MaterialRoot+"/Water_"+name+".mat");
                    rend.sharedMaterial=wm; rend.shadowCastingMode=ShadowCastingMode.Off;
                    continue;
                }
                if(role=="decal" || role=="decal_animated" || role=="growth_cards" || role=="exterior_cards" || role.StartsWith("tether"))
                {if(rend)rend.shadowCastingMode=ShadowCastingMode.Off;continue;}
                if(rend && go.GetComponent<MeshFilter>() && (role=="static" || role=="static_transparent" || role=="decor" || role=="decor_player_cart" || role=="kickboard_cabinet" || role=="lost_and_found_box" || go.name=="Growth_ChairMass"))
                    go.AddComponent<MeshCollider>();
            }
            if(tasks) {tasks.lights=indicators.Values.ToList(); tasks.socketRadius=0.35f;}
            Transform spawn=roles.FirstOrDefault(r=>r.role=="player_spawn")?.transform;
            Vector3 pos=spawn?spawn.position:new Vector3(0,0,-0.8f);
            runtime.spawn=pos;
            var rigPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Samples/XR Interaction Toolkit/3.7.0/Starter Assets/Prefabs/XR Origin (XR Rig).prefab");
            if(!rigPrefab)throw new Exception("XR rig missing");
            var rig=(GameObject)PrefabUtility.InstantiatePrefab(rigPrefab); rig.transform.SetPositionAndRotation(pos,Quaternion.Euler(0,180,0));
            if(waterRole && !empty)
            {
                var ripples=new GameObject("WaterRipples").AddComponent<WaterRipples>();ripples.water=water;
                ripples.probes=rig.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Left Controller" || t.name=="Right Controller").ToList();
                if(!inverted)new GameObject("Player Water Interaction").AddComponent<PlayerWaterInteraction>();
            }
            if(names.TryGetValue("Clock_HourHand",out var hh) && names.TryGetValue("Clock_MinuteHand",out var mh))
            {var clock=new GameObject("Clock Motion").AddComponent<ClockHands>();clock.hourHand=hh;clock.minuteHand=mh;clock.faceNormal=Vector3.forward;}
            foreach(var r in roles.Where(r=>r.role.StartsWith("audio_source")))
            {
                bool chime=r.role=="audio_source_pa";
                var audio=r.gameObject.AddComponent<AudioSource>(); audio.clip=AssetDatabase.LoadAssetAtPath<AudioClip>(Root+"/Audio/"+(chime?"A_PA_Chime.wav":"A_LightHum_Loop.wav"));
                audio.playOnAwake=!chime;audio.loop=!chime;audio.volume=chime?0.7f:0.15f;audio.spatialBlend=1;audio.minDistance=2;audio.maxDistance=25;audio.dopplerLevel=0;
                if(chime && tasks)tasks.paChime=audio;
            }
            Lighting(name,pool,ending,inverted);
            var look=new GameObject("Level Visuals").AddComponent<PoolHallLook>();look.exposure=inverted?0.3f:0.45f;
            var probe=new GameObject("Level Reflection").AddComponent<ReflectionProbe>();
            probe.transform.position=pool?new Vector3(0,2,-12):ending?new Vector3(0,2,-10):new Vector3(-2,1.5f,-3);
            probe.size=pool?new Vector3(15,9,26):ending?new Vector3(50,12,50):new Vector3(20,5,15);
            probe.boxProjection=true;probe.mode=ReflectionProbeMode.Baked;probe.resolution=128;probe.hdr=true;
            string scenePath=SceneRoot+"/"+name+".unity";
            EditorSceneManager.SaveScene(scene,scenePath);
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null)
            {
                Lightmapping.BakeReflectionProbe(probe,SceneRoot+"/"+name+"_Reflection.exr");
                EditorSceneManager.SaveScene(scene,scenePath);
                Screenshot(name,pool?new Vector3(4.6f,1.6f,-3):pos+Vector3.up*1.6f,pool?Quaternion.Euler(inverted?-15:5,-150,0):Quaternion.Euler(0,180,0));
            }
            var result=new Result{scene=scenePath,objects=model.GetComponentsInChildren<Transform>().Length,grabbables=model.GetComponentsInChildren<XRGrabInteractable>().Length,waterHeight=water.center.y,notes=new[]{"Quest hardware performance and full narrative interactions require playtesting."}};
            foreach(var t in model.GetComponentsInChildren<Transform>())result.missingScripts+=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
            result.missingMaterials=model.GetComponentsInChildren<Renderer>().Sum(r=>r.sharedMaterials.Count(m=>!m || !m.shader || m.shader.name=="Hidden/InternalErrorShader"));
            if(result.missingScripts>0 || result.missingMaterials>0)throw new Exception("Validation failed: "+name);
            return result;
        }

        static Material MaterialFor(Material source,string scene)
        {
            string name=source.name;
            var existing=AssetDatabase.LoadAssetAtPath<Material>(Root+"/Materials/Level1/"+name+".mat");
            if(existing) return existing;
            string dir=MaterialRoot+"/"+scene;Directory.CreateDirectory(dir);
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};
            Color color=source.HasProperty("_Color")?source.color:Color.white;
            Texture baseMap=source.mainTexture;
            string texName="T_"+(name.StartsWith("MAT_")?name.Substring(4):name)+".png";
            if(defs.TryGetValue(name,out var d))
            {
                if(d.color!=null && d.color.Length>=3)color=new Color(d.color[0],d.color[1],d.color[2],1);
                m.SetFloat("_Smoothness",1-d.rough);m.SetFloat("_Metallic",d.metal);
                if(!string.IsNullOrEmpty(d.tex))texName=d.tex;
            }
            if(textures.TryGetValue(texName,out var path))baseMap=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(baseMap)color=Color.white;
            m.SetTexture("_BaseMap",baseMap);m.SetColor("_BaseColor",color);
            string normalName=Path.GetFileNameWithoutExtension(texName)+"_N.png";
            if(textures.TryGetValue(normalName,out var normal)) {m.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(normal));m.EnableKeyword("_NORMALMAP");}
            bool clip=name.Contains("Flower") || name.Contains("HangingMoss") || name.Contains("Lichen") || name.Contains("Silhouette") || name.Contains("Mold") || name.Contains("StainFlora");
            bool decal=name.Contains("Decal") || name.Contains("GhostRipple") || name.Contains("Caustics") || name.Contains("FloorMark");
            if(clip || decal)
            {m.SetFloat("_AlphaClip",1);m.SetFloat("_Cutoff",decal?0.05f:0.45f);m.EnableKeyword("_ALPHATEST_ON");m.SetFloat("_Cull",0);m.renderQueue=2450;}
            if(name.Contains("Glass"))
            {m.SetFloat("_Surface",1);m.SetFloat("_ZWrite",0);m.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);m.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");color.a=0.2f;m.SetColor("_BaseColor",color);m.renderQueue=3000;}
            bool emissive=(d!=null && d.strength>0) || name.Contains("Tube_On") || name.Contains("PoolLamp") || name.Contains("Flower");
            if(emissive)
            {var e=Color.white;if(d?.emit!=null && d.emit.Length>=3)e=new Color(d.emit[0],d.emit[1],d.emit[2]);m.SetColor("_EmissionColor",e*(d!=null?Mathf.Max(d.strength,0.3f):0.5f));if(baseMap)m.SetTexture("_EmissionMap",baseMap);m.EnableKeyword("_EMISSION");}
            AssetDatabase.CreateAsset(m,dir+"/"+name+".mat");return m;
        }

        static void Lighting(string name,bool pool,bool ending,bool inverted)
        {
            var sun=new GameObject("Level Sun").AddComponent<Light>();sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(25,110,0);sun.intensity=ending?1f:0.35f;sun.color=inverted?new Color(0.45f,0.7f,0.85f):new Color(0.85f,0.9f,1);sun.shadows=LightShadows.Soft;RenderSettings.sun=sun;
            RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=new Color(0.5f,0.55f,0.6f);RenderSettings.ambientEquatorColor=new Color(0.35f,0.4f,0.42f);RenderSettings.ambientGroundColor=new Color(0.2f,0.25f,0.27f);
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=ending?0.006f:0.012f;RenderSettings.fogColor=inverted?new Color(0.2f,0.35f,0.4f):new Color(0.65f,0.7f,0.73f);
            if(pool)foreach(float x in new[]{-3.5f,3.5f})foreach(float z in new[]{-5f,-12f,-19f})Point(new Vector3(x,4.8f,z),inverted?new Color(0.5f,0.85f,0.8f):new Color(1,0.96f,0.9f),inverted?2.2f:3.1f,12);
            else if(!ending){Point(new Vector3(0,2.5f,-2),Color.white,2,6);Point(new Vector3(-3,2.5f,-5.3f),Color.white,name.Contains("Overgrown")?0.8f:2,7);}
            string skyName=name=="PoolHall_L2"?"T_Sky_L2_Day.png":inverted?"T_Sky_L3_Underwater.png":ending?(name=="Ending_Bloom"?"T_Sky_Dawn_Rose.png":"T_Sky_Dawn_Grey.png"):"T_Sky_L1_Dusk.png";
            var sky=new Material(Shader.Find("Skybox/Panoramic"));sky.SetTexture("_MainTex",AssetDatabase.LoadAssetAtPath<Texture2D>(textures[skyName]));sky.SetFloat("_Mapping",1);sky.SetFloat("_Exposure",1);AssetDatabase.CreateAsset(sky,MaterialRoot+"/Sky_"+name+".mat");RenderSettings.skybox=sky;
            if(name=="PoolHall_L2")sun.gameObject.AddComponent<SkyTimeLapse>();
        }
        static void Point(Vector3 p,Color color,float intensity,float range){var l=new GameObject("Level Point Light").AddComponent<Light>();l.transform.position=p;l.type=LightType.Point;l.color=color;l.intensity=intensity;l.range=range;l.shadows=LightShadows.None;}
        static void Screenshot(string name,Vector3 pos,Quaternion rot)
        {
            var go=new GameObject("Preview Camera");var cam=go.AddComponent<Camera>();cam.transform.SetPositionAndRotation(pos,rot);cam.nearClipPlane=0.05f;cam.fieldOfView=75;cam.stereoTargetEye=StereoTargetEyeMask.None;
            var rt=new RenderTexture(960,600,24);cam.targetTexture=rt;cam.Render();var old=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(960,600,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,960,600),0,0);image.Apply();File.WriteAllBytes(ReportRoot+"/"+name+".png",image.EncodeToPNG());RenderTexture.active=old;Object.DestroyImmediate(image);Object.DestroyImmediate(go);rt.Release();Object.DestroyImmediate(rt);
        }
    }
}
