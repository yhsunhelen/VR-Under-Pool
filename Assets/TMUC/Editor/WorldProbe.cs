#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TMUC.EditorTools
{
    /// <summary>TMUC_ColourChecks/world.request: dumps task items, water and distance-grab settings for the pools.</summary>
    [InitializeOnLoad]
    static class WorldProbe
    {
        const string Dir = "TMUC_ColourChecks";
        static WorldProbe() { EditorApplication.update += Poll; }
        static void Poll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string req = Dir + "/world.request"; if (!File.Exists(req)) return;
            File.Delete(req);
            var log = new System.Text.StringBuilder();
            foreach (var sc in new[] { "PoolHall_L1", "PoolHall_L2", "PoolHall_L3", "Ending_Closed", "Ending_Bloom" })
            {
                var scene = EditorSceneManager.OpenScene("Assets/TMUC/Scenes/" + sc + ".unity", OpenSceneMode.Single);
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
                log.AppendLine("=== " + sc);
                var tasks = Object.FindAnyObjectByType<ShiftTasks>();
                if (tasks)
                {
                    log.AppendLine("returnZone " + tasks.returnZone + " lostAndFound " + tasks.lostAndFound + " killY " + tasks.killY);
                    foreach (var s in tasks.sockets) if (s) log.AppendLine("socket " + s.name + " " + s.position);
                    foreach (var it in tasks.items)
                    {
                        if (!it.body) continue;
                        var lf = it.body.GetComponent<LevelFloat>();
                        log.AppendLine("item " + it.body.name + " role=" + it.role + " pos=" + it.body.position + " home=" + (it.home ? it.home.position.ToString() : "-")
                            + " kin=" + it.body.isKinematic + " grav=" + it.body.useGravity + " float=" + (lf ? lf.mode + " surf=" + lf.surface + " water=" + lf.water + " tether=" + (lf.tether ? lf.tether.name : "-") : "-")
                            + " comps=" + string.Join(",", it.body.GetComponents<MonoBehaviour>().Where(b => b).Select(b => b.GetType().Name)));
                    }
                }
                var flow = Object.FindAnyObjectByType<AdditionalLevelRuntime>();
                if (flow) log.AppendLine("flow next=" + flow.nextScene + " exit=" + flow.exitZone + " memWater=" + flow.memoryWater + " memBounds=" + flow.memoryBounds + " memSurf=" + flow.memorySurface + " spawn=" + flow.spawn);
                foreach (var t in all.Where(t => t.name.ToLower().Contains("water") || t.name.StartsWith("Lost_") || t.name.StartsWith("Home_")))
                {
                    var r = t.GetComponent<Renderer>();
                    log.AppendLine("obj " + t.name + " active=" + t.gameObject.activeInHierarchy + " pos=" + t.position + (r ? " bounds=" + r.bounds + " mat=" + (r.sharedMaterial ? r.sharedMaterial.name + "/" + r.sharedMaterial.shader.name : "-") : "")
                        + " comps=" + string.Join(",", t.GetComponents<Component>().Where(c => c).Select(c => c.GetType().Name)));
                }
                if (sc == "PoolHall_L1")
                {
                    foreach (var mb in all.SelectMany(t => t.GetComponents<MonoBehaviour>()).Where(b => b && (b.GetType().Name.Contains("DistanceHandGrabInteractor") || b.GetType().Name.Contains("DistanceGrabInteractor"))))
                    {
                        log.AppendLine("interactor " + mb.GetType().FullName + " on " + mb.name);
                        var so = new SerializedObject(mb); var p = so.GetIterator();
                        while (p.NextVisible(true)) if (p.depth < 4 && (p.propertyType == SerializedPropertyType.Float || p.propertyType == SerializedPropertyType.ObjectReference))
                            log.AppendLine("   " + p.propertyPath + " = " + (p.propertyType == SerializedPropertyType.Float ? p.floatValue.ToString() : (p.objectReferenceValue ? p.objectReferenceValue.name + " (" + p.objectReferenceValue.GetType().Name + ")" : "null")));
                    }
                    foreach (var mb in all.SelectMany(t => t.GetComponents<MonoBehaviour>()).Where(b => b && b.GetType().Name.Contains("Frustum")).Take(6))
                    {
                        log.AppendLine("frustum " + mb.GetType().FullName + " on " + mb.name + " parent " + (mb.transform.parent ? mb.transform.parent.name : "-"));
                        var so = new SerializedObject(mb); var p = so.GetIterator();
                        while (p.NextVisible(true)) if (p.propertyType == SerializedPropertyType.Float) log.AppendLine("   " + p.propertyPath + " = " + p.floatValue);
                    }
                }
            }
            File.WriteAllText(Dir + "/world.txt", log.ToString());
            EditorSceneManager.OpenScene("Assets/TMUC/Scenes/Corridor_00_Intro.unity", OpenSceneMode.Single);
        }
    }
}
#endif
