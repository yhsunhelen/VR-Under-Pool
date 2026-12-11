using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Oculus.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TMUC.EditorTools
{
    /// <summary>
    /// Adds the two grab-practice objects to Corridor_00_Intro: a ball on the bench (grab with the hand) and a
    /// kickboard further down the corridor (grab from a distance). Both use the same Meta interaction blocks as the
    /// pool equipment. TMUC_ColourChecks/practice.request or TMUC > Tutorial > Build grab practice.
    /// </summary>
    [InitializeOnLoad]
    static class PracticeBuilder
    {
        const string Dir = "TMUC_ColourChecks", ScenePath = "Assets/TMUC/Scenes/Corridor_00_Intro.unity";
        static bool busy;
        static PracticeBuilder() { EditorApplication.update += Poll; }
        static void Poll()
        {
            if (busy || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string req = Dir + "/practice.request"; if (!File.Exists(req)) return;
            File.Delete(req); Build();
        }
        static void Log(string s) { File.AppendAllText(Dir + "/practice.txt", s + "\n"); Debug.Log("[TMUC PRACTICE] " + s); }

        [MenuItem("TMUC/Tutorial/Build grab practice")]
        static async void Build()
        {
            busy = true;
            try
            {
                File.WriteAllText(Dir + "/practice.txt", "Grab practice " + DateTime.Now + "\n");
                string backup = "TMUC_ColourBackups/" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_practice"; Directory.CreateDirectory(backup);
                File.Copy(ScenePath, backup + "/Corridor_00_Intro.unity", true);
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
                foreach (var old in all.Where(t => t && t.name.StartsWith("Practice_")).ToList()) if (old) Object.DestroyImmediate(old.gameObject);
                var bench = all.FirstOrDefault(t => t && t.name == "Corr_Bench")?.GetComponent<Renderer>();
                var exit = all.FirstOrDefault(t => t && t.name == "Corridor_EndDoor")?.GetComponent<Renderer>();
                var start = all.FirstOrDefault(t => t && t.name == "PlayerStart_Intro");
                if (!bench || !exit || !start) throw new Exception("bench/exit/start not found");
                Physics.SyncTransforms();
                var root = new GameObject("Practice_Items"); SceneManager.MoveGameObjectToScene(root, scene);

                Vector3 ballAt = new Vector3(bench.bounds.center.x, bench.bounds.max.y + .13f, bench.bounds.center.z);
                var ball = Make(root.transform, "Practice_Ball", PrimitiveType.Sphere, ballAt, new Vector3(.22f, .22f, .22f), new Color(1f, .55f, .2f), .35f);
                // the kickboard lies on the floor between the bench and the exit door, out of arm's reach
                Vector3 mid = Vector3.Lerp(bench.bounds.center, exit.bounds.center, .5f);
                mid.y = 1.2f; if (!Physics.Raycast(mid, Vector3.down, out var floor, 3f)) throw new Exception("no floor for the far item");
                var board = Make(root.transform, "Practice_Board", PrimitiveType.Cube, floor.point + Vector3.up * .05f, new Vector3(.32f, .04f, .5f), new Color(.2f, .55f, .95f), .5f);
                foreach (var go in new[] { ball, board })
                {
                    await Install("Interactables/HandGrab", go);
                    await Install("Interactables/DistanceHandGrab", go);
                    var grabbable = go.GetComponent<Grabbable>(); var rb = go.GetComponent<Rigidbody>();
                    if (grabbable) { grabbable.InjectOptionalRigidbody(rb); grabbable.InjectOptionalKinematicWhileSelected(true); grabbable.InjectOptionalThrowWhenUnselected(true); }
                    foreach (var hand in go.GetComponentsInChildren<Oculus.Interaction.HandGrab.DistanceHandGrabInteractable>(true))
                    {
                        hand.transform.localPosition = Vector3.zero;
                        var provider = hand.GetComponent<MoveFromTargetAtAnchorProvider>() ?? hand.gameObject.AddComponent<MoveFromTargetAtAnchorProvider>();
                        hand.InjectOptionalMovementProvider(provider);
                        var controller = hand.GetComponent<DistanceGrabInteractable>();
                        if (controller) { controller.InjectOptionalGrabSource(hand.transform); controller.InjectOptionalMovementProvider(provider); }
                    }
                    Log(go.name + " at " + go.transform.position + " grabbable=" + (bool)grabbable + " remote=" + go.GetComponentsInChildren<DistanceGrabInteractable>(true).Length);
                }
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                Log("DONE");
            }
            catch (Exception e) { Log("FAIL " + e); Debug.LogException(e); }
            finally { busy = false; }
        }

        static GameObject Make(Transform parent, string name, PrimitiveType type, Vector3 at, Vector3 scale, Color color, float mass)
        {
            var go = GameObject.CreatePrimitive(type); go.name = name; go.transform.SetParent(parent, true);
            go.transform.position = at; go.transform.localScale = scale;
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); mat.SetColor("_BaseColor", color); mat.SetFloat("_Smoothness", .45f);
            Directory.CreateDirectory("Assets/TMUC/Environment/Practice");
            string path = "Assets/TMUC/Environment/Practice/Mat_" + name + ".mat";
            AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mat, path);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var rb = go.AddComponent<Rigidbody>(); rb.mass = mass; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            go.AddComponent<TMUCRole>().role = "grab_practice";
            go.AddComponent<PracticeItem>();
            return go;
        }

        static async Task Install(string path, GameObject target)
        {
            var method = typeof(EntryInteractionSetup).GetMethod("Install", BindingFlags.Static | BindingFlags.NonPublic);
            if (method == null) throw new Exception("Meta block installer not found");
            await (Task<System.Collections.Generic.List<GameObject>>)method.Invoke(null, new object[] { path, target });
        }
    }
}
