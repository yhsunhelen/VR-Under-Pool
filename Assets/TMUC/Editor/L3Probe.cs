#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TMUC.EditorTools
{
    [InitializeOnLoad]
    static class L3Probe
    {
        static L3Probe() { EditorApplication.update += Poll; }
        static void Poll()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string req = "TMUC_ColourChecks/l3list.request"; if (!File.Exists(req)) return;
            File.Delete(req);
            var scene = EditorSceneManager.OpenScene("Assets/TMUC/Scenes/PoolHall_L3.unity", OpenSceneMode.Single);
            var sb = new System.Text.StringBuilder();
            foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)))
                sb.AppendLine(r.name + " | parent=" + (r.transform.parent ? r.transform.parent.name : "-") + " | " + string.Join(",", r.sharedMaterials.Where(m => m).Select(m => m.name)) + " | c=" + r.bounds.center.ToString("F1") + " s=" + r.bounds.size.ToString("F1") + " | " + r.GetType().Name);
            foreach (var l in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(true)))
                sb.AppendLine("LIGHT " + l.name + " " + l.type + " " + l.intensity + " " + l.color);
            File.WriteAllText("TMUC_ColourChecks/l3list.txt", sb.ToString());
            EditorSceneManager.OpenScene("Assets/TMUC/Scenes/Corridor_00_Intro.unity", OpenSceneMode.Single);
        }
    }
}
#endif
