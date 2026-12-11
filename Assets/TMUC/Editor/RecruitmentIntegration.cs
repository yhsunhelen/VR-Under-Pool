using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TMUC
{
    [InitializeOnLoad]
    public static class RecruitmentIntegration
    {
        public const string Folder="TMUC_RecruitmentChecks";
        static bool busy;
        static RecruitmentIntegration(){EditorApplication.update+=Tick;}
        static void Tick()
        {
            if(busy||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            string path=Folder+"/run.request";if(!File.Exists(path))return;
            string command=File.ReadAllText(path).Trim();File.Delete(path);busy=true;
            try{if(command=="inspect")Inspect();}
            catch(Exception e){File.WriteAllText(Folder+"/error.txt",e.ToString());Debug.LogException(e);}
            finally{busy=false;}
        }
        static void Inspect()
        {
            Directory.CreateDirectory(Folder);
            string previous=UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            using(var log=new StreamWriter(Folder+"/inspection.txt"))
            {
                foreach(string name in new[]{"Corridor_00_Intro","PoolHall_L1","PoolHall_L2","PoolHall_L3"})
                {
                    EditorSceneManager.OpenScene("Assets/TMUC/Scenes/"+name+".unity");
                    log.WriteLine(name);
                    var origin=Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();log.WriteLine("Origin "+origin.transform.position+" rotation "+origin.transform.eulerAngles);
                    foreach(var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t=>t.name.Contains("TrainingTV")||t.name.Contains("PunchClock")||t.name.Contains("Cabinet")))
                    {var r=t.GetComponent<Renderer>();log.WriteLine(t.name+" pos="+t.position+" rot="+t.eulerAngles+(r?" bounds="+r.bounds:""));}
                    var flow=Object.FindAnyObjectByType<AdditionalLevelRuntime>();log.WriteLine("Spawn "+flow.spawn+" exit "+flow.threshold);
                    if(name!="Corridor_00_Intro")
                    {
                        Capture(name+"_Wide",new Vector3(4.6f,1.65f,-3),Quaternion.Euler(name=="PoolHall_L3"?-15:5,-150,0));
                        Capture(name+"_Reverse",new Vector3(-4.6f,1.65f,-10),Quaternion.Euler(name=="PoolHall_L3"?-10:5,30,0));
                    }
                }
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/TMUCRecruitment/Retro_Television.fbx");
                var model=Object.Instantiate(prefab);foreach(var r in model.GetComponentsInChildren<Renderer>())log.WriteLine("TV "+r.name+" pos="+r.transform.position+" rot="+r.transform.eulerAngles+" bounds="+r.bounds);Object.DestroyImmediate(model);
            }
            EditorSceneManager.OpenScene(previous);Debug.Log("[TMUC RECRUITMENT] Inspection complete");
        }
        public static void Capture(string name,Vector3 position,Quaternion rotation)
        {
            var go=new GameObject("Temporary recruitment camera");var c=go.AddComponent<Camera>();c.transform.SetPositionAndRotation(position,rotation);c.fieldOfView=65;c.nearClipPlane=.03f;c.farClipPlane=180;c.clearFlags=CameraClearFlags.Skybox;
            var data=c.GetUniversalAdditionalCameraData();data.allowXRRendering=false;data.renderPostProcessing=true;
            var rt=new RenderTexture(1024,768,24);rt.Create();var previous=RenderTexture.active;c.targetTexture=rt;
            RenderPipeline.SubmitRenderRequest(c,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});RenderTexture.active=rt;
            var image=new Texture2D(1024,768,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1024,768),0,0);image.Apply();File.WriteAllBytes(Folder+"/"+name+".png",image.EncodeToPNG());
            RenderTexture.active=previous;Object.DestroyImmediate(image);Object.DestroyImmediate(go);rt.Release();Object.DestroyImmediate(rt);
        }
    }
}
