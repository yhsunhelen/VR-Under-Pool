using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    [InitializeOnLoad]
    public static class PoolEnclosureAudit
    {
        const string Request = "TMUC_DoorwayChecks/enclosure.request";
        static PoolEnclosureAudit() { EditorApplication.update += CheckRequest; }
        static void CheckRequest()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request)) return;
            if (SceneManager.GetActiveScene().isDirty) return;
            File.Delete(Request);
            string original = SceneManager.GetActiveScene().path;
            string output = "TMUC_EnclosureAudit";
            Directory.CreateDirectory(output);
            try
            {
                EditorSceneManager.OpenScene("Assets/TMUC/Scenes/PoolHall_L3.unity");
                Physics.SyncTransforms();
                var report = new StringBuilder();
                int missing = 0, count = 0;
                for(float x=-6.5f;x<=6.5f;x+=0.5f)
                for(float z=-23.5f;z<=-0.5f;z+=0.5f)
                {
                    count++;
                    if(!Physics.Raycast(new Vector3(x,1.6f,z),Vector3.up,out var hit,12f,~0,QueryTriggerInteraction.Ignore))
                    { missing++; report.AppendLine("Roof gap: "+new Vector3(x,1.6f,z)); }
                }
                report.Insert(0,"Upward rays without solid roof: "+missing+" / "+count+"\n");
                foreach(var renderer in Object.FindObjectsByType<MeshRenderer>())
                    if(renderer.name.StartsWith("Arch_") || renderer.name.Contains("Water_Surface")) report.AppendLine(renderer.name+" "+renderer.bounds);
                File.WriteAllText(output+"/geometry.txt",report.ToString());
                Capture(output+"/L3_Up.png",new Vector3(0,1.6f,-12),Quaternion.Euler(-85,0,0));
                Capture(output+"/L3_Windows.png",new Vector3(0,1.6f,-12),Quaternion.Euler(-25,-90,0));
                Capture(output+"/L3_Entrance.png",new Vector3(4.8f,1.6f,-3),Quaternion.Euler(-15,180,0));
            }
            finally { if(!string.IsNullOrEmpty(original))EditorSceneManager.OpenScene(original); }
        }
        static void Capture(string path,Vector3 position,Quaternion rotation)
        {
            var go=new GameObject("Audit Camera"); var cam=go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(position,rotation); cam.fieldOfView=80;cam.nearClipPlane=.03f;
            var rt=new RenderTexture(960,600,24);var old=RenderTexture.active;cam.targetTexture=rt;
            cam.Render();RenderTexture.active=rt;var image=new Texture2D(960,600,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,960,600),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());
            RenderTexture.active=old;Object.DestroyImmediate(image);Object.DestroyImmediate(go);rt.Release();Object.DestroyImmediate(rt);
        }
    }
}
