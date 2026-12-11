using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TMUC
{
    /// <summary>
    /// Level 1: when the fourth lamp lights, the child's goggles rise out of wherever they are (the deck, the
    /// Lost &amp; Found box, the player's hand), fly to the player and become the goggles tool. Returning them counts as
    /// the first recovered memory either way.
    /// </summary>
    public class GogglesAcquire : MonoBehaviour
    {
        ShiftTasks tasks; bool done;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; Loaded(SceneManager.GetActiveScene(), LoadSceneMode.Single); }
        static void Loaded(Scene s, LoadSceneMode m)
        {
            if (s.name != "PoolHall_L1") return;
            var go = new GameObject("Goggles Acquire"); SceneManager.MoveGameObjectToScene(go, s); go.AddComponent<GogglesAcquire>();
        }

        void Update()
        {
            if (done) return;
            if (!tasks) { tasks = FindAnyObjectByType<ShiftTasks>(); return; }
            if (tasks.IsComplete) { done = true; StartCoroutine(Fly()); }
        }

        IEnumerator Fly()
        {
            yield return new WaitForSeconds(1.2f);   // let the PA chime and the door finish first
            var vision = FindAnyObjectByType<GogglesVision>(FindObjectsInactive.Include);
            Rigidbody body = vision ? vision.GetComponent<Rigidbody>() : null;
            if (body && DesktopObjectInteraction.HeldBody == body) DesktopObjectInteraction.ForceRelease();
            tasks.MarkLostItemFound();
            var cam = Camera.main;
            if (body && cam)
            {
                foreach (var c in body.GetComponentsInChildren<MonoBehaviour>(true)) if (c is Oculus.Interaction.IInteractableView) c.enabled = false;
                if (vision) vision.enabled = false;
                if (!body.gameObject.activeSelf) body.gameObject.SetActive(true);   // hidden during the level; it appears now and flies to you
                var oldVolume = GameObject.Find("Goggles Vision Volume"); if (oldVolume) oldVolume.SetActive(false);
                body.isKinematic = true;
                Vector3 from = body.position; Quaternion r0 = body.rotation;
                var spin = Quaternion.Euler(0, 360, 0);
                for (float t = 0; t < 1.6f; t += Time.deltaTime)
                {
                    float k = t / 1.6f, e = k * k * (3 - 2 * k);
                    Vector3 to = cam.transform.position + TMUCUI.FlatForward(cam.transform) * .55f + Vector3.down * .05f;
                    Vector3 p = Vector3.Lerp(from, to, e) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.2f;
                    body.transform.SetPositionAndRotation(p, Quaternion.Slerp(r0, Quaternion.LookRotation(-TMUCUI.FlatForward(cam.transform)), e) * Quaternion.Euler(0, k * 360, 0));
                    yield return null;
                }
                yield return new WaitForSeconds(.35f);
                body.gameObject.SetActive(false);
            }
            GogglesWorld.Owned = true;
            Shader.SetGlobalFloat("_TMUC_Vision", 0);
            var src = gameObject.AddComponent<AudioSource>(); src.spatialBlend = 0; src.PlayOneShot(TMUCUI.Chime(), .8f);
            string key = TMUCUI.DesktopView ? "Press F" : "Press X or A";
            if (cam) Hints.Show(cam.transform.position + TMUCUI.FlatForward(cam.transform) * 1.4f, "YOU HAVE THE CHILD'S GOGGLES",
                key + " to put them on, and again to take them off.\nThey show what the pool remembers.", 8f);
        }
    }
}
