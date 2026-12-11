using UnityEngine;

namespace TMUC
{
    /// <summary>Grab-practice object in the first corridor: goes back to its spot if it falls out of the world or is lost.</summary>
    public class PracticeItem : MonoBehaviour
    {
        Vector3 home; Quaternion homeRot; Rigidbody body; float away;
        void Start() { home = transform.position; homeRot = transform.rotation; body = GetComponent<Rigidbody>(); }
        void Update()
        {
            if (!body || GameInteractionState.IsHeld(body)) { away = 0; return; }
            bool lost = transform.position.y < home.y - 1.5f || Vector3.Distance(transform.position, home) > 14;
            away = lost ? away + Time.deltaTime : 0;
            if (away > 1)
            {
                body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
                body.position = home; body.rotation = homeRot; away = 0;
                // say where it went, so it does not just seem to vanish
                Hints.Show(home + Vector3.up * .45f, "BACK IN ITS PLACE", "Things that get lost return to where they were", 3f);
            }
        }
    }
}
