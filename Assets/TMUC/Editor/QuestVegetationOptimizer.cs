using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace TMUC
{
    [InitializeOnLoad]
    public static class QuestVegetationOptimizer
    {
        const string Report = "TMUC_VegetationChecks";
        const string Output = "Assets/TMUC/Environment/QuestVegetation_v1";
        static readonly string[] Scenes = { "PoolHall_L3", "Ending_Bloom", "Ending_Closed" };
        static QuestVegetationOptimizer() { EditorApplication.update += Tick; }
        static void Tick()
        {
            if(Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || SceneManager.GetActiveScene().isDirty) return;
            string request=Report+"/run.request";
            if(File.Exists(request))
            {
                string command=File.ReadAllText(request).Trim(); File.Delete(request);
                try {if(command=="apply") Apply(); else if(command=="compare") Compare(); else Audit();}
                catch(Exception e){File.WriteAllText(Report+"/error.txt",e.ToString());Debug.LogException(e);}
                return;
            }
            request=Report+"/audit.request";
            if(!File.Exists(request))return;
            File.Delete(request);
            try { Audit(); } catch(Exception e) {File.WriteAllText(Report+"/error.txt",e.ToString());Debug.LogException(e);}
        }
        [Serializable] public class Row
        {
            public string path,mesh,asset,materials; public int vertices,triangles,parts,uvCount;
            public Vector3 center,size,scale; public bool readable;
        }
        [Serializable] public class Rows { public List<Row> meshes=new List<Row>(); }
        static string Hierarchy(Transform t) {return t.parent ? Hierarchy(t.parent)+"/"+t.name : t.name;}
        static bool Vegetation(MeshRenderer r) {return r.name.IndexOf("Growth",StringComparison.OrdinalIgnoreCase)>=0 || r.name.StartsWith("Bloom_") || r.sharedMaterials.Any(m=>m && (m.name.Contains("Moss")||m.name.Contains("Mold")||m.name.Contains("Meadow")||m.name.Contains("Lichen")));}
        struct Face {public int a,b,c,sub; public Face(int a,int b,int c,int sub){this.a=a;this.b=b;this.c=c;this.sub=sub;}}
        class Island {public List<Face> faces=new List<Face>();public Bounds bounds;}
        static List<Island> Islands(Mesh mesh,Transform transform)
        {
            var vertices=mesh.vertices;var parents=Enumerable.Range(0,vertices.Length).ToArray();
            int Root(int i){while(parents[i]!=i){parents[i]=parents[parents[i]];i=parents[i];}return i;}
            void Join(int a,int b){a=Root(a);b=Root(b);if(a!=b)parents[b]=a;}
            var welded=new Dictionary<Vector3Int,int>();
            for(int i=0;i<vertices.Length;i++)
            {var p=vertices[i];var key=new Vector3Int(Mathf.RoundToInt(p.x*10000),Mathf.RoundToInt(p.y*10000),Mathf.RoundToInt(p.z*10000));if(welded.TryGetValue(key,out int other))Join(i,other);else welded[key]=i;}
            var faces=new List<Face>();
            for(int s=0;s<mesh.subMeshCount;s++){var t=mesh.GetTriangles(s);for(int i=0;i<t.Length;i+=3){faces.Add(new Face(t[i],t[i+1],t[i+2],s));Join(t[i],t[i+1]);Join(t[i],t[i+2]);}}
            var islands=new Dictionary<int,Island>();
            foreach(var f in faces){int key=Root(f.a);if(!islands.TryGetValue(key,out var island)){island=new Island{bounds=new Bounds(transform.TransformPoint(vertices[f.a]),Vector3.zero)};islands[key]=island;}island.faces.Add(f);island.bounds.Encapsulate(transform.TransformPoint(vertices[f.a]));island.bounds.Encapsulate(transform.TransformPoint(vertices[f.b]));island.bounds.Encapsulate(transform.TransformPoint(vertices[f.c]));}
            return islands.Values.OrderBy(x=>x.bounds.center.x).ThenBy(x=>x.bounds.center.z).ThenBy(x=>x.bounds.center.y).ToList();
        }
        static Mesh Subset(Mesh source,IEnumerable<Face> faces,string name)
        {
            var verts=source.vertices;var normals=source.normals;var tangents=source.tangents;var uv=source.uv;var colors=source.colors;
            var v=new List<Vector3>();var n=new List<Vector3>();var tan=new List<Vector4>();var u=new List<Vector2>();var col=new List<Color>();
            var lookup=new Dictionary<int,int>();var tris=Enumerable.Range(0,source.subMeshCount).Select(i=>new List<int>()).ToArray();
            int Add(int old){if(lookup.TryGetValue(old,out int found))return found;int index=v.Count;lookup[old]=index;v.Add(verts[old]);if(normals.Length==verts.Length)n.Add(normals[old]);if(tangents.Length==verts.Length)tan.Add(tangents[old]);if(uv.Length==verts.Length)u.Add(uv[old]);if(colors.Length==verts.Length)col.Add(colors[old]);return index;}
            foreach(var f in faces){tris[f.sub].Add(Add(f.a));tris[f.sub].Add(Add(f.b));tris[f.sub].Add(Add(f.c));}
            var mesh=new Mesh{name=name,indexFormat=IndexFormat.UInt32};mesh.SetVertices(v);if(n.Count>0)mesh.SetNormals(n);if(tan.Count>0)mesh.SetTangents(tan);if(u.Count>0)mesh.SetUVs(0,u);if(col.Count>0)mesh.SetColors(col);mesh.subMeshCount=tris.Length;for(int i=0;i<tris.Length;i++)mesh.SetTriangles(tris[i],i);mesh.RecalculateBounds();return mesh;
        }
        static int Tris(Mesh m)=>Enumerable.Range(0,m.subMeshCount).Sum(i=>(int)m.GetIndexCount(i)/3);
        static bool OwnVegetation(MeshRenderer r)=>Vegetation(r)&&!Hierarchy(r.transform).StartsWith("Doorway ");
        static Dictionary<Material,Material> materials;
        static Dictionary<string,string> textures;
        static void ConfigureTexture(string path,bool alpha,bool normal=false)
        {
            var ti=(TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            ti.mipmapEnabled=true;ti.filterMode=FilterMode.Trilinear;ti.anisoLevel=4;ti.maxTextureSize=2048;
            ti.alphaIsTransparency=alpha;ti.mipMapsPreserveCoverage=alpha;ti.alphaTestReferenceValue=.4f;ti.textureCompression=TextureImporterCompression.CompressedHQ;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings{name="Android",overridden=true,maxTextureSize=2048,format=alpha?TextureImporterFormat.ASTC_4x4:TextureImporterFormat.ASTC_6x6,compressionQuality=100});
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings{name="Standalone",overridden=true,maxTextureSize=2048,format=normal?TextureImporterFormat.BC5:TextureImporterFormat.BC7,compressionQuality=100});
            ti.SaveAndReimport();
        }
        static Material OptimizedMaterial(Material original)
        {
            if(!original)return null;if(materials.TryGetValue(original,out var found))return found;
            string guid=AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(original));
            var mat=new Material(original){name=original.name+"_Quest_v1",enableInstancing=true};
            bool alpha=mat.HasProperty("_AlphaClip")&&mat.GetFloat("_AlphaClip")>.5f;
            foreach(var property in new[]{"_BaseMap","_BumpMap"})
            {
                if(!mat.HasProperty(property)||!mat.GetTexture(property))continue;
                string source=AssetDatabase.GetAssetPath(mat.GetTexture(property));if(string.IsNullOrEmpty(source))continue;
                if(!textures.TryGetValue(source,out var copy))
                {
                    copy=Output+"/Textures/"+Path.GetFileNameWithoutExtension(source)+"_"+AssetDatabase.AssetPathToGUID(source).Substring(0,8)+Path.GetExtension(source);
                    if(!AssetDatabase.CopyAsset(source,copy))throw new Exception("Cannot copy texture "+source);
                    ConfigureTexture(copy,alpha&&property=="_BaseMap",property=="_BumpMap");textures[source]=copy;
                }
                mat.SetTexture(property,AssetDatabase.LoadAssetAtPath<Texture2D>(copy));
                if(property=="_BaseMap"&&mat.HasProperty("_MainTex"))mat.SetTexture("_MainTex",mat.GetTexture(property));
            }
            if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.12f);
            if(mat.HasProperty("_BumpScale"))mat.SetFloat("_BumpScale",.6f);
            if(alpha){mat.SetFloat("_Cutoff",.4f);mat.SetFloat("_AlphaToMask",1f);}
            AssetDatabase.CreateAsset(mat,Output+"/Materials/"+original.name+"_"+guid.Substring(0,8)+".mat");materials[original]=mat;return mat;
        }
        public static void RunBatch()
        {
            try { Apply(); EditorApplication.Exit(0); }
            catch(Exception e) { File.WriteAllText(Report+"/error.txt",e.ToString()); Debug.LogException(e); EditorApplication.Exit(1); }
        }
        static void Apply()
        {
            if(AssetDatabase.IsValidFolder(Output))throw new Exception("QuestVegetation_v1 already exists; use another version instead of overwriting it.");
            Directory.CreateDirectory(Output+"/Meshes");Directory.CreateDirectory(Output+"/Materials");Directory.CreateDirectory(Output+"/Textures");AssetDatabase.Refresh();
            materials=new Dictionary<Material,Material>();textures=new Dictionary<string,string>();
            string original=SceneManager.GetActiveScene().path;var log=new List<string>();
            try
            {
                foreach(var name in new[]{"PoolHall_L3","Ending_Bloom"})
                {
                    var scene=EditorSceneManager.OpenScene("Assets/TMUC/Scenes/"+name+".unity");
                    Capture(name+"_Before",new Vector3(-5f,1.65f,-6f),new Vector3(3f,2f,-16f));
                    Capture(name+"_Before_Wall",new Vector3(-3f,1.65f,-12f),new Vector3(-6.9f,2.3f,-15f));
                    var renderers=UnityEngine.Object.FindObjectsByType<MeshRenderer>().Where(OwnVegetation).ToArray();
                    int before=renderers.Sum(r=>r.GetComponent<MeshFilter>()?Tris(r.GetComponent<MeshFilter>().sharedMesh):0);
                    foreach(var r in renderers)
                    {
                        var filter=r.GetComponent<MeshFilter>();if(!filter||!filter.sharedMesh)continue;
                        var mesh=filter.sharedMesh;
                        bool cards=r.sharedMaterials.Any(m=>m&&m.name.Contains("FlowerAtlas"));
                        bool lichen=(r.name=="Growth_Lichen"||r.name=="Growth_Lichen_Overhead"||r.name=="Bloom_Lichen");
                        if(lichen)BakeLichen(r,name,log);
                        else if(cards&&Tris(mesh)>300)
                        {
                            var islands=Islands(mesh,r.transform);
                            float keep=r.name.Contains("Meadow")?.40f:.25f;
                            var selected=new List<Face>();
                            for(int i=0;i<islands.Count;i++)if((i*0.61803398875)%1<keep)selected.AddRange(islands[i].faces);
                            if(selected.Count==0)selected.AddRange(islands[0].faces);
                            var sparse=Subset(mesh,selected,r.name+"_Retained3D_v1");AssetDatabase.CreateAsset(sparse,Output+"/Meshes/"+name+"_"+r.name+".asset");filter.sharedMesh=sparse;
                            r.shadowCastingMode=ShadowCastingMode.Off;
                            log.Add(name+"/"+r.name+": original "+Tris(mesh)+" -> "+Tris(sparse)+" triangles; retained entire cards, not broken triangles.");
                        }
                        r.sharedMaterials=r.sharedMaterials.Select(OptimizedMaterial).ToArray();
                    }
                    int after=UnityEngine.Object.FindObjectsByType<MeshRenderer>().Where(r=>OwnVegetation(r)||r.name.StartsWith("Baked Lichen")).Sum(r=>r.GetComponent<MeshFilter>()?Tris(r.GetComponent<MeshFilter>().sharedMesh):0);
                    log.Add(name+": vegetation triangles "+before+" -> "+after+" ("+(100f*(before-after)/before).ToString("F1")+"% fewer). Mounds, reef clusters, chair mass and hanging moss silhouettes retained.");
                    EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
                    Capture(name+"_After",new Vector3(-5f,1.65f,-6f),new Vector3(3f,2f,-16f));
                    Capture(name+"_After_Wall",new Vector3(-3f,1.65f,-12f),new Vector3(-6.9f,2.3f,-15f));
                    File.WriteAllLines(Report+"/optimization.txt",log);
                }
                DoorwayConnectionBuilder.RefreshVegetationPreviews();
                ValidateSavedScenes();
                File.WriteAllText(Report+"/apply.done","PASS: two scenes saved and doorway previews refreshed.");
            }
            finally {if(!string.IsNullOrEmpty(original))EditorSceneManager.OpenScene(original);}
        }
        static void Compare()
        {
            const string backup="C:/Users/sunyhg/Documents/Codex/2026-11-01/i/outputs/Backups/QuestVegetation_20261119/Assets/TMUC/Scenes/";
            const string temporary="Assets/TMUC/Environment/VegetationComparison_Temporary.unity";
            string original=SceneManager.GetActiveScene().path;
            bool asyncShaders=ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;
                foreach(var name in new[]{"PoolHall_L3","Ending_Bloom"})
                {
                    File.Copy(backup+name+".unity",temporary,true);AssetDatabase.ImportAsset(temporary);
                    EditorSceneManager.OpenScene(temporary);
                    Capture(name+"_Before",new Vector3(-5f,1.65f,-6f),new Vector3(3f,2f,-16f));
                    Capture(name+"_Before_Wall",new Vector3(-3f,1.65f,-12f),new Vector3(-6.9f,2.3f,-15f));
                    EditorSceneManager.OpenScene("Assets/TMUC/Scenes/"+name+".unity");
                    Capture(name+"_After",new Vector3(-5f,1.65f,-6f),new Vector3(3f,2f,-16f));
                    Capture(name+"_After_Wall",new Vector3(-3f,1.65f,-12f),new Vector3(-6.9f,2.3f,-15f));
                }
                File.WriteAllText(Report+"/comparison.done","Before and after captured with synchronous shaders and identical camera poses.");
            }
            finally
            {
                if(!string.IsNullOrEmpty(original))EditorSceneManager.OpenScene(original);
                AssetDatabase.DeleteAsset(temporary);ShaderUtil.allowAsyncCompilation=asyncShaders;
            }
        }
        static void ValidateSavedScenes()
        {
            var lines=new List<string>();
            foreach(var name in new[]{"PoolHall_L3","Ending_Bloom"})
            {
                var scene=EditorSceneManager.OpenScene("Assets/TMUC/Scenes/"+name+".unity");
                int missing=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
                if(missing!=0)throw new Exception(name+": missing scripts "+missing);
                int meshes=0,triangles=0,baked=0;
                foreach(var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>().Where(r=>OwnVegetation(r)||r.name.StartsWith("Baked Lichen")))
                {
                    var f=r.GetComponent<MeshFilter>();if(!f||!f.sharedMesh)throw new Exception("Missing mesh: "+r.name);
                    if(r.sharedMaterials.Any(m=>!m||!m.shader||!m.shader.isSupported))throw new Exception("Missing/unsupported material: "+r.name);
                    var m=f.sharedMesh;
                    if(m.uv.Length!=m.vertexCount)throw new Exception("Incomplete UVs: "+r.name);
                    foreach(var v in m.vertices)if(float.IsNaN(v.x)||float.IsInfinity(v.x)||float.IsNaN(v.y)||float.IsInfinity(v.y)||float.IsNaN(v.z)||float.IsInfinity(v.z))throw new Exception("Invalid mesh vertex: "+r.name);
                    meshes++;triangles+=Tris(m);if(r.name.StartsWith("Baked Lichen"))baked++;
                }
                lines.Add(name+": PASS; "+meshes+" vegetation renderers, "+triangles+" triangles, "+baked+" atlas batches, zero missing scripts/materials/meshes, valid UVs/vertices.");
            }
            File.WriteAllLines(Report+"/validation.txt",lines);
        }
        static void BakeLichen(MeshRenderer renderer,string scene,List<string> log)
        {
            var source=renderer.GetComponent<MeshFilter>().sharedMesh;var islands=Islands(source,renderer.transform);
            var keep=new List<Face>();var bake=new List<Island>();
            for(int i=0;i<islands.Count;i++)if(i%5==0)keep.AddRange(islands[i].faces);else bake.Add(islands[i]);
            var retained=Subset(source,keep,renderer.name+"_Retained3D_v1");
            AssetDatabase.CreateAsset(retained,Output+"/Meshes/"+scene+"_"+renderer.name+"_Retained.asset");
            renderer.GetComponent<MeshFilter>().sharedMesh=retained;
            const int cell=256,grid=8,atlasSize=2048;
            var unlit=renderer.sharedMaterials.Select(m=>{var n=new Material(Shader.Find("Universal Render Pipeline/Unlit"));if(m){n.SetTexture("_BaseMap",m.GetTexture("_BaseMap"));n.SetTextureScale("_BaseMap",m.GetTextureScale("_BaseMap"));n.SetTextureOffset("_BaseMap",m.GetTextureOffset("_BaseMap"));n.SetColor("_BaseColor",m.GetColor("_BaseColor"));}n.SetFloat("_Cull",0);return n;}).ToArray();
            var cameraGo=new GameObject("Lichen texture bake camera");var cam=cameraGo.AddComponent<Camera>();cam.enabled=false;cam.GetUniversalAdditionalCameraData().allowXRRendering=false;cam.orthographic=true;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.clear;cam.cullingMask=1<<30;cam.nearClipPlane=.01f;cam.farClipPlane=100;cam.allowHDR=false;cam.allowMSAA=false;
            var rt=new RenderTexture(cell,cell,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);rt.Create();cam.targetTexture=rt;
            var target=new GameObject("Lichen bake source");target.layer=30;var mf=target.AddComponent<MeshFilter>();target.AddComponent<MeshRenderer>().sharedMaterials=unlit;
            var oldRT=RenderTexture.active;
            try
            {
                for(int page=0;page*grid*grid<bake.Count;page++)
                {
                    var atlas=new Texture2D(atlasSize,atlasSize,TextureFormat.RGBA32,false);atlas.SetPixels32(new Color32[atlasSize*atlasSize]);
                    var vertices=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();
                    var batch=bake.Skip(page*grid*grid).Take(grid*grid).ToArray();
                    for(int index=0;index<batch.Length;index++)
                    {
                        var island=batch[index];var center=island.bounds.center;var extent=island.bounds.size;
                        Vector3 normal=extent.x<extent.y&&extent.x<extent.z?Vector3.right:extent.z<extent.y?Vector3.forward:Vector3.up;
                        Vector3 sum=Vector3.zero;var sourceVertices=source.vertices;
                        foreach(var f in island.faces){var a=renderer.transform.TransformPoint(sourceVertices[f.a]);var b=renderer.transform.TransformPoint(sourceVertices[f.b]);var c=renderer.transform.TransformPoint(sourceVertices[f.c]);sum+=Vector3.Cross(b-a,c-a);}
                        if(Vector3.Dot(normal,sum)<0)normal=-normal;
                        var up=Mathf.Abs(normal.y)>.5f?Vector3.forward:Vector3.up;
                        var rotation=Quaternion.LookRotation(-normal,up);var right=rotation*Vector3.right;up=rotation*Vector3.up;
                        float half=0,depth=0;
                        foreach(var f in island.faces)foreach(int id in new[]{f.a,f.b,f.c}){var d=renderer.transform.TransformPoint(sourceVertices[id])-center;half=Mathf.Max(half,Mathf.Abs(Vector3.Dot(d,right)),Mathf.Abs(Vector3.Dot(d,up)));depth=Mathf.Max(depth,Vector3.Dot(d,normal));}
                        half=Mathf.Max(.02f,half*1.035f);
                        var part=Subset(source,island.faces,"Bake fragment");mf.sharedMesh=part;target.transform.SetPositionAndRotation(renderer.transform.position,renderer.transform.rotation);target.transform.localScale=renderer.transform.lossyScale;
                        cam.transform.SetPositionAndRotation(center+normal*10f,rotation);cam.orthographicSize=half;cam.aspect=1;RenderPipeline.SubmitRenderRequest(cam,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
                        RenderTexture.active=rt;int px=index%grid*cell,py=index/grid*cell;atlas.ReadPixels(new Rect(0,0,cell,cell),px,py,false);UnityEngine.Object.DestroyImmediate(part);
                        int start=vertices.Count;var plane=center+normal*(depth+.002f);
                        vertices.Add(plane-right*half-up*half);vertices.Add(plane+right*half-up*half);vertices.Add(plane-right*half+up*half);vertices.Add(plane+right*half+up*half);
                        uv.Add(new Vector2((float)px/atlasSize,(float)py/atlasSize));uv.Add(new Vector2((float)(px+cell)/atlasSize,(float)py/atlasSize));uv.Add(new Vector2((float)px/atlasSize,(float)(py+cell)/atlasSize));uv.Add(new Vector2((float)(px+cell)/atlasSize,(float)(py+cell)/atlasSize));
                        indices.AddRange(new[]{start,start+2,start+1,start+2,start+3,start+1});
                    }
                    atlas.Apply();string label=scene+"_"+renderer.name+"_Atlas"+page;
                    string texturePath=Output+"/Textures/"+label+".png";File.WriteAllBytes(texturePath,atlas.EncodeToPNG());UnityEngine.Object.DestroyImmediate(atlas);AssetDatabase.ImportAsset(texturePath);ConfigureTexture(texturePath,true);
                    var mat=new Material(Shader.Find("Universal Render Pipeline/Simple Lit")){name=label,enableInstancing=true};mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));mat.SetColor("_BaseColor",Color.white);mat.SetFloat("_AlphaClip",1);mat.EnableKeyword("_ALPHATEST_ON");mat.SetFloat("_Cutoff",.4f);mat.SetFloat("_AlphaToMask",1);mat.SetFloat("_Cull",2);mat.SetFloat("_Smoothness",0);mat.SetColor("_SpecColor",Color.black);mat.SetOverrideTag("RenderType","TransparentCutout");mat.renderQueue=2450;
                    AssetDatabase.CreateAsset(mat,Output+"/Materials/"+label+".mat");
                    var mesh=new Mesh{name=label};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,Output+"/Meshes/"+label+".asset");
                    var go=new GameObject("Baked Lichen "+renderer.name+" "+page);go.AddComponent<MeshFilter>().sharedMesh=mesh;var mr=go.AddComponent<MeshRenderer>();mr.sharedMaterial=mat;mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=true;go.isStatic=true;
                }
            }
            finally{RenderTexture.active=oldRT;cam.targetTexture=null;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(cameraGo);UnityEngine.Object.DestroyImmediate(target);foreach(var m in unlit)UnityEngine.Object.DestroyImmediate(m);}
            log.Add(scene+"/"+renderer.name+": "+islands.Count+" patches; "+bake.Count+" baked to texture quads. Triangles "+Tris(source)+" -> "+(Tris(retained)+bake.Count*2)+"; about 20% original relief patches retained.");
        }
        static void Audit()
        {
            Directory.CreateDirectory(Report);
            string original=SceneManager.GetActiveScene().path;
            try { foreach(var name in Scenes)
            {
                var scene=EditorSceneManager.OpenScene("Assets/TMUC/Scenes/"+name+".unity");
                var rows=new Rows();
                foreach(var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
                {
                    var f=r.GetComponent<MeshFilter>(); if(!f || !f.sharedMesh)continue;
                    var m=f.sharedMesh;
                    rows.meshes.Add(new Row{path=Hierarchy(r.transform),mesh=m.name,asset=AssetDatabase.GetAssetPath(m),materials=string.Join(";",r.sharedMaterials.Select(x=>x?x.name:"NULL")),vertices=m.vertexCount,triangles=Enumerable.Range(0,m.subMeshCount).Sum(i=>(int)m.GetIndexCount(i)/3),parts=m.subMeshCount,center=r.bounds.center,size=r.bounds.size,scale=r.transform.lossyScale,readable=m.isReadable,uvCount=Vegetation(r)?m.uv.Length:0});
                }
                File.WriteAllText(Report+"/"+name+"_audit.json",JsonUtility.ToJson(rows,true));
                Capture(name+"_Before",new Vector3(-5f,1.65f,-6f),new Vector3(3f,2f,-16f));
                Capture(name+"_Before_Wall",new Vector3(-3f,1.65f,-12f),new Vector3(-6.9f,2.3f,-15f));
            }} finally {if(!string.IsNullOrEmpty(original))EditorSceneManager.OpenScene(original);}
            File.WriteAllText(Report+"/audit.done","Audit complete");
        }
        static void Capture(string label,Vector3 pos,Vector3 target)
        {
            var go=new GameObject("Vegetation comparison camera");var cam=go.AddComponent<Camera>();
            if(Camera.main)cam.CopyFrom(Camera.main);
            cam.enabled=false;cam.GetUniversalAdditionalCameraData().allowXRRendering=false;cam.fieldOfView=65;
            cam.transform.position=pos;cam.transform.LookAt(target);
            var rt=new RenderTexture(1280,720,24);rt.Create();cam.targetTexture=rt;RenderPipeline.SubmitRenderRequest(cam,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
            var old=RenderTexture.active;RenderTexture.active=rt;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,1280,720),0,0);image.Apply();
            File.WriteAllBytes(Report+"/"+label+".png",image.EncodeToPNG());RenderTexture.active=old;cam.targetTexture=null;
            UnityEngine.Object.DestroyImmediate(image);rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
