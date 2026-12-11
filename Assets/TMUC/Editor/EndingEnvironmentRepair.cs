using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    [InitializeOnLoad]
    public static class EndingEnvironmentRepair
    {
        const string Folder = "Assets/TMUC/Environment/EndingSurroundings";
        const string Request = "TMUC_DoorwayChecks/ending-repair.request";
        static EndingEnvironmentRepair() { EditorApplication.update += Check; }
        static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Request) || SceneManager.GetActiveScene().isDirty) return;
            try { File.Delete(Request); } catch(IOException) { return; }
            Repair();
        }
        [MenuItem("TMUC/Environment/Repair Exterior Ground and Horizon")]
        public static void Repair()
        {
            if(EditorApplication.isPlaying) return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var original=SceneManager.GetActiveScene().path;
            Directory.CreateDirectory(Folder);Directory.CreateDirectory("TMUC_ExteriorChecks");
            try
            {
                var terrain=MakeTerrain();
                AssetDatabase.CreateAsset(terrain,Folder+"/SurroundingTerrain.asset");
                foreach(string name in new[]{"Ending_Closed","Ending_Bloom"})
                {
                    var scene=EditorSceneManager.OpenScene("Assets/TMUC/Scenes/"+name+".unity");
                    Capture(name+"_Before",new Vector3(0,1.6f,-1),Quaternion.Euler(5,180,0));
                    var existing=GameObject.Find("Exterior Surroundings");if(existing)UnityEngine.Object.DestroyImmediate(existing);
                    var root=new GameObject("Exterior Surroundings");
                    var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Weathered surrounding ground"};
                    mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/TMUC/Textures/Levels/05_Ending_Outside/T_Ground_Gravel.png"));
                    mat.SetColor("_BaseColor",new Color(.58f,.60f,.55f));mat.SetFloat("_Smoothness",.08f);
                    AssetDatabase.CreateAsset(mat,Folder+"/Ground_"+name+".mat");
                    var ground=new GameObject("Continuous ground beyond site");ground.transform.SetParent(root.transform,false);
                    ground.AddComponent<MeshFilter>().sharedMesh=terrain;ground.AddComponent<MeshRenderer>().sharedMaterial=mat;ground.AddComponent<MeshCollider>().sharedMesh=terrain;
                    var soil=new Material(mat){name="Exposed earth behind broken pool wall"};soil.SetColor("_BaseColor",new Color(.34f,.30f,.25f));soil.SetTextureScale("_BaseMap",new Vector2(8,2));
                    AssetDatabase.CreateAsset(soil,Folder+"/ExcavatedEarth_"+name+".mat");
                    void Backing(string label,Vector3 center,Vector3 size)
                    {
                        var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=label;go.transform.SetParent(root.transform,false);go.transform.position=center;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=soil;
                    }
                    // Original site ground is a single surface: its cut-out needs earth behind the crumbling tiles.
                    Backing("Pool earth left",new Vector3(-3.72f,-.83f,-14),new Vector3(.12f,1.58f,16.56f));
                    Backing("Pool earth right",new Vector3(3.72f,-.83f,-14),new Vector3(.12f,1.58f,16.56f));
                    Backing("Pool earth far",new Vector3(0,-.83f,-22.22f),new Vector3(7.56f,1.58f,.12f));
                    Backing("Pool earth near",new Vector3(0,-.83f,-5.78f),new Vector3(7.56f,1.58f,.12f));
                    var horizon=GameObject.CreatePrimitive(PrimitiveType.Cube);horizon.name="Far ground under horizon";horizon.transform.SetParent(root.transform,false);
                    horizon.transform.position=new Vector3(0,-3.5f,0);horizon.transform.localScale=new Vector3(8000,1,8000);horizon.GetComponent<Renderer>().sharedMaterial=mat;
                    var city=GameObject.Find("Lot_DistantCity");
                    if(city)
                    {
                        var cityMat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Hazy distant architecture"};
                        cityMat.SetColor("_BaseColor",name=="Ending_Bloom"?new Color(.46f,.44f,.47f):new Color(.42f,.46f,.49f));cityMat.SetFloat("_Smoothness",.06f);
                        AssetDatabase.CreateAsset(cityMat,Folder+"/City_"+name+".mat");
                        city.GetComponent<Renderer>().sharedMaterials=city.GetComponent<Renderer>().sharedMaterials.Select(m=>cityMat).ToArray();
                    }
                    foreach(var renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
                    foreach(var m in renderer.sharedMaterials.Where(m=>m))
                    {
                        if(m.name=="MAT_Concrete" || m.name=="MAT_Ground_Gravel") {m.SetFloat("_Smoothness",.08f);EditorUtility.SetDirty(m);}
                    }
                    RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;RenderSettings.fogDensity=.009f;
                    RenderSettings.fogColor=name=="Ending_Bloom"?new Color(.55f,.52f,.57f):new Color(.52f,.57f,.61f);
                    if(RenderSettings.sun){RenderSettings.sun.shadows=LightShadows.Soft;RenderSettings.sun.shadowStrength=.7f;}
                    Physics.SyncTransforms();
                    int supported=0;
                    foreach(var p in new[]{new Vector3(45,10,0),new Vector3(-45,10,0),new Vector3(0,10,-65),new Vector3(0,10,35),new Vector3(140,30,-140)})
                    {if(Physics.Raycast(p,Vector3.down,100,~0,QueryTriggerInteraction.Ignore)) supported++;}
                    if(supported!=5)throw new Exception("Ground continuity validation failed in "+name);
                    int sealedSides=0;
                    foreach(var direction in new[]{Vector3.left,Vector3.right,Vector3.forward,Vector3.back})
                        if(Physics.Raycast(new Vector3(0,-.1f,-14),direction,50,~0,QueryTriggerInteraction.Ignore))sealedSides++;
                    if(sealedSides!=4)throw new Exception("Pool excavation is open on "+(4-sealedSides)+" sides");
                    EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
                    Capture(name+"_After",new Vector3(0,1.6f,-1),Quaternion.Euler(5,180,0));
                    Capture(name+"_Edge",new Vector3(18,1.6f,-14),Quaternion.Euler(8,90,0));
                    Capture(name+"_PoolWall",new Vector3(0,-.1f,-14),Quaternion.Euler(-5,90,0));
                    File.AppendAllText("TMUC_ExteriorChecks/checks.txt",name+": 5/5 ground continuity and 4/4 pool backing rays passed; terrain triangles="+terrain.triangles.Length/3+"\n");
                }
                DoorwayConnectionBuilder.RefreshEndingPreviews();
                File.WriteAllText("TMUC_ExteriorChecks/result.txt","PASS: both exterior endings saved, ground extended to fog horizon, doorway previews updated.\n");
            }
            catch(Exception e){File.WriteAllText("TMUC_ExteriorChecks/error.txt",e.ToString());Debug.LogException(e);}
            finally {if(!string.IsNullOrEmpty(original))EditorSceneManager.OpenScene(original);}
        }
        static Mesh MakeTerrain()
        {
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            void Patch(float xmin,float xmax,float zmin,float zmax)
            {
                int nx=Mathf.CeilToInt((xmax-xmin)/8),nz=Mathf.CeilToInt((zmax-zmin)/8),offset=vertices.Count;
                for(int j=0;j<=nz;j++)for(int i=0;i<=nx;i++)
                {
                    float x=Mathf.Lerp(xmin,xmax,(float)i/nx),z=Mathf.Lerp(zmin,zmax,(float)j/nz);
                    float distance=Mathf.Max(Mathf.Abs(x)-40,Mathf.Max(-60-z,z-30));
                    float near=.12f*Mathf.Sin(-x*.35f+1.3f)*Mathf.Sin(-z*.28f+.4f)+.06f*Mathf.Sin(-x*1.1f-z*.7f);
                    float hills=(Mathf.PerlinNoise(x*.008f+33,z*.008f+51)-.35f)*14f;
                    float y=Mathf.Lerp(near,Mathf.Max(-.4f,hills),Mathf.SmoothStep(0,1,Mathf.Max(0,distance)/60));
                    vertices.Add(new Vector3(x,y,z));uv.Add(new Vector2(x/5,z/5));
                }
                for(int j=0;j<nz;j++)for(int i=0;i<nx;i++){int a=offset+j*(nx+1)+i,b=a+nx+1;triangles.AddRange(new[]{a,b,a+1,a+1,b,b+1});}
            }
            Patch(-600,-40,-600,600);Patch(40,600,-600,600);Patch(-40,40,-600,-60);Patch(-40,40,30,600);
            var mesh=new Mesh{name="Ending surrounding terrain"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        static void Capture(string name,Vector3 p,Quaternion r)
        {
            var go=new GameObject("Exterior check camera");var cam=go.AddComponent<Camera>();cam.transform.SetPositionAndRotation(p,r);cam.fieldOfView=75;cam.farClipPlane=2000;
            var rt=new RenderTexture(960,600,24);var old=RenderTexture.active;cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
            var image=new Texture2D(960,600,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,960,600),0,0);image.Apply();File.WriteAllBytes("TMUC_ExteriorChecks/"+name+".png",image.EncodeToPNG());
            RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(image);UnityEngine.Object.DestroyImmediate(go);rt.Release();UnityEngine.Object.DestroyImmediate(rt);
        }
    }
}
