using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// X. Chen's locker in every staff corridor: its door stands open by default and can be closed (and opened again)
    /// by clicking it, or pointing at / touching it and pulling the trigger. The door swings on its own hinge pivot.
    /// </summary>
    public class LockerDoor : MonoBehaviour
    {
        const string DoorName = "Corr_Locker_Chen_Door";
        Transform door; Collider hit; TextMeshPro label; AudioSource sfx;
        float openYaw, closedYaw, t = 1; bool open = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (!s.name.StartsWith("Corridor_")) return;
            foreach (var root in s.GetRootGameObjects())
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                    if (tr.name == DoorName) { tr.gameObject.AddComponent<LockerDoor>(); return; }
        }

        void Start()
        {
            door = transform;
            openYaw = door.localEulerAngles.y; closedYaw = 0;   // the model's pivot is the hinge; 0 lies flat on the locker front
            hit = GetComponent<Collider>();
            if (!hit) { var b = gameObject.AddComponent<BoxCollider>(); hit = b; }
            label = TMUCUI.Text("Locker prompt", null, Vector3.zero, .32f, new Vector2(1f, .2f));
            SceneManager.MoveGameObjectToScene(label.gameObject, gameObject.scene);
            TMUCUI.Outline(label, .3f); label.fontStyle = FontStyles.Bold; label.alpha = 0;
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 1; sfx.minDistance = .5f; sfx.maxDistance = 8; sfx.playOnAwake = false;
            sfx.clip = Clack();
        }

        void Update()
        {
            if (TitleScreen.Showing) return;
            var cam = Camera.main;
            if (TMUCPointer.Pressed(hit, 4f, out bool hovered))
            {
                open = !open; sfx.pitch = open ? 1.1f : .9f; sfx.Play();
            }
            t = Mathf.MoveTowards(t, open ? 1 : 0, Time.deltaTime / .45f);
            float e = t * t * (3 - 2 * t);
            var ang = door.localEulerAngles; ang.y = Mathf.LerpAngle(closedYaw, openYaw, e); door.localEulerAngles = ang;

            if (!cam) return;
            var b = hit.bounds;
            float near = Vector3.Distance(cam.transform.position, b.center);
            float want = hovered ? 1 : near < 2.4f ? .55f : 0;
            label.alpha = Mathf.MoveTowards(label.alpha, want, Time.deltaTime * 3);
            string how = TMUCUI.DesktopView ? "CLICK" : "TRIGGER";
            label.text = how + ":  " + (open ? "CLOSE THE LOCKER" : "OPEN THE LOCKER");
            label.color = new Color(hovered ? .6f : 1f, 1f, hovered ? .9f : 1f, label.alpha);
            label.transform.position = b.center + Vector3.up * (b.extents.y + .15f);
            var f = label.transform.position - cam.transform.position; f.y = 0;
            if (f.sqrMagnitude > .01f) label.transform.rotation = Quaternion.LookRotation(f);
        }

        static AudioClip clack;
        static AudioClip Clack()
        {
            if (clack) return clack;
            const int sr = 24000; var s = new float[sr / 3]; var rng = new System.Random(5);
            for (int i = 0; i < s.Length; i++)
            {
                float t = i / (float)sr;
                s[i] = (Mathf.Sin(2 * Mathf.PI * 180 * t) * Mathf.Exp(-t * 30) + ((float)rng.NextDouble() * 2 - 1) * Mathf.Exp(-t * 60) * .5f
                       + Mathf.Sin(2 * Mathf.PI * 520 * t) * Mathf.Exp(-t * 45) * .3f) * .6f;   // sheet-metal clack
            }
            clack = AudioClip.Create("Locker clack", s.Length, 1, sr, false); clack.SetData(s, 0);
            return clack;
        }
    }
}
