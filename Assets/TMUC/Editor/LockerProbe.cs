#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TMUC.EditorTools
{
    /// <summary>TMUC_ColourChecks/locker.request: logs locker door geometry in the corridors and renders closing candidates.</summary>
    [InitializeOnLoad]
    static class LockerProbe
    {
        const string Dir = "TMUC_ColourChecks";
        static LockerProbe() { EditorApplication.update += Poll; }
        static void Poll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string req = Dir + "/locker.request"; if (!File.Exists(req)) return;
            File.Delete(req);
            string log = "";
            foreach (var sc in new[] { "Corridor_00_Intro", "Corridor_01_Clean", "Corridor_02_Damp", "Corridor_03_Overgrown" })
            {
                var scene = EditorSceneManager.OpenScene("Assets/TMUC/Scenes/" + sc + ".unity", OpenSceneMode.Single);
                var rs = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).ToList();
                foreach (var r in rs.Where(r => r.name.Contains("Locker") || r.name.Contains("Door")))
                {
                    var mf = r.GetComponent<MeshFilter>();
                    log += sc + " " + r.name + " active=" + r.gameObject.activeInHierarchy + " bounds=" + r.bounds + " pos=" + r.transform.position + " rot=" + r.transform.rotation.eulerAngles + " scale=" + r.transform.lossyScale
                        + " mesh=" + (mf && mf.sharedMesh ? mf.sharedMesh.bounds.ToString() : "-") + " colliders=" + r.GetComponents<Collider>().Length + "\n";
                }
                if (sc == "Corridor_00_Intro")
                {
                    var door = rs.FirstOrDefault(r => r.name == "Corr_Locker_Chen_Door");
                    var lockers = rs.FirstOrDefault(r => r.name == "Corr_Lockers");
                    if (door && lockers)
                    {
                        var b = door.bounds; var L = lockers.bounds;
                        var cands = new[] { new Vector3(b.min.x, 0, b.min.z), new Vector3(b.min.x, 0, b.max.z), new Vector3(b.max.x, 0, b.min.z), new Vector3(b.max.x, 0, b.max.z) };
                        var hinge = cands.OrderBy(c => L.SqrDistance(new Vector3(c.x, b.center.y, c.z))).First(); hinge.y = b.center.y;
                        log += "hinge " + hinge + "\n";
                        var cam = new GameObject("probe cam").AddComponent<Camera>(); cam.enabled = false; cam.fieldOfView = 70;
                        Vector3 outward = (b.center - L.center); outward.y = 0; outward.Normalize();
                        cam.transform.position = hinge + outward * 2.6f + Vector3.up * .3f; cam.transform.LookAt(hinge);
                        foreach (int a in new[] { 0, 90, -90 })
                        {
                            var q = Quaternion.AngleAxis(a, Vector3.up);
                            var t = door.transform; var p0 = t.position; var r0 = t.rotation;
                            t.SetPositionAndRotation(hinge + q * (p0 - hinge), q * r0);
                            var rt = new RenderTexture(960, 640, 24); cam.targetTexture = rt; cam.Render();
                            RenderTexture.active = rt; var tex = new Texture2D(960, 640, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 960, 640), 0, 0); tex.Apply(); RenderTexture.active = null;
                            File.WriteAllBytes(Dir + "/locker_" + a + ".jpg", tex.EncodeToJPG(85)); rt.Release();
                            log += "angle " + a + " bounds " + door.bounds + "\n";
                            t.SetPositionAndRotation(p0, r0);
                        }
                        Object.DestroyImmediate(cam.gameObject);
                    }
                }
            }
            File.WriteAllText(Dir + "/locker.txt", log);
            EditorSceneManager.OpenScene("Assets/TMUC/Scenes/Corridor_00_Intro.unity", OpenSceneMode.Single);
        }
    }
}
#endif
