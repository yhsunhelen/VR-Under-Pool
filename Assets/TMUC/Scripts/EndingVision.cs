using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// The endings, seen through the goggles. In the bloom ending (belongings left behind) the dawn outside is a
    /// memory: through the goggles the player is still standing in the pool hall, ankle-deep at the shallow end.
    /// In the closed ending the goggles show nothing different any more: it is simply morning.
    /// </summary>
    public class EndingVision : MonoBehaviour
    {
        readonly List<Renderer> outside = new List<Renderer>();
        GameObject hall; TextMeshPro words; bool bloom; Material wall, water;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (!s.name.StartsWith("Ending_")) return;
            var go = new GameObject("Ending Vision"); SceneManager.MoveGameObjectToScene(go, s); go.AddComponent<EndingVision>().bloom = s.name == "Ending_Bloom";
        }

        System.Collections.IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(1.5f);   // the ending menu pauses time
            var cam = Camera.main; if (!cam) yield break;
            var rig = cam.transform.root;
            if (bloom)
            {
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (r.enabled && r.gameObject.scene == gameObject.scene && !r.transform.IsChildOf(rig) && !r.GetComponentInParent<PoolEntryMenu>()) outside.Add(r);
                hall = new GameObject("The pool hall, still");
                hall.transform.SetParent(transform, false);
                Vector3 c = cam.transform.position; c.y = cam.transform.position.y - 1.6f;
                hall.transform.position = c; hall.transform.rotation = Quaternion.LookRotation(TMUCUI.FlatForward(cam.transform));
                wall = new Material(Shader.Find("TMUC/TileRoom"));
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.name = "Tiles"; Destroy(box.GetComponent<Collider>());
                box.transform.SetParent(hall.transform, false); box.transform.localPosition = new Vector3(0, 3, -4); box.transform.localScale = new Vector3(14, 6, 26);
                box.GetComponent<MeshRenderer>().sharedMaterial = wall;
                water = new Material(Shader.Find("TMUC/MemoryWater")); water.SetFloat("_Invert", 0); water.SetColor("_Color", new Color(.2f, .65f, .75f, .55f));
                var pool = GameObject.CreatePrimitive(PrimitiveType.Quad); pool.name = "Water at the ankles"; Destroy(pool.GetComponent<Collider>());
                pool.transform.SetParent(hall.transform, false); pool.transform.localPosition = new Vector3(0, .12f, 3); pool.transform.localRotation = Quaternion.Euler(90, 0, 0);
                pool.transform.localScale = new Vector3(7, 16, 1); pool.GetComponent<MeshRenderer>().sharedMaterial = water;
                hall.SetActive(false);
            }
            words = TMUCUI.Text("Ending goggles line", transform, Vector3.zero, .7f, new Vector2(3, .3f));
            TMUCUI.Outline(words, .25f); TMUCUI.AlwaysOnTop(words);
            words.text = bloom ? "YOU NEVER LEFT THE POOL" : "THE GOGGLES SHOW ONLY MORNING NOW";
            words.color = bloom ? new Color(.85f, .55f, 1f, 0) : new Color(.85f, 1f, .95f, 0);
        }

        void Update()
        {
            float v = GogglesWorld.Weight; bool on = v > .5f;
            if (hall)
            {
                if (hall.activeSelf != on)
                {
                    hall.SetActive(on);
                    foreach (var r in outside) if (r) r.enabled = !on;
                }
            }
            var cam = Camera.main;
            if (words && cam)
            {
                words.alpha = v;
                words.transform.position = cam.transform.position + TMUCUI.FlatForward(cam.transform) * 2.2f + Vector3.up * .55f;
                words.transform.rotation = Quaternion.LookRotation(TMUCUI.FlatForward(cam.transform));
            }
        }
    }
}
