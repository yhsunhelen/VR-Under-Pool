using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// Level 1 closing tasks. Kickboards count when they rest near a cabinet socket; the swim ring and
    /// float ball count after staying still for 0.5 s inside the lane-rope return zone. Each one lights
    /// the next task light; with all four lit the PA chimes and the staff door opens. The lost goggles
    /// are tracked separately (lost and found box) and do not count towards the lights.
    /// Items that fall out of the world go back to their Home_ marker.
    /// </summary>
    public class ShiftTasks : MonoBehaviour
    {
        [System.Serializable]
        public class Item
        {
            public Rigidbody body;
            public string role;          // grab_kickboard, grab_return_zone or grab_lost_item
            public Transform home;
            [HideInInspector] public float stillFor;
            [HideInInspector] public bool done;
            [HideInInspector] public int socketIndex = -1;
        }

        public List<Item> items = new List<Item>();
        public Bounds returnZone;
        public Bounds lostAndFound;
        public List<Transform> sockets = new List<Transform>();
        public float socketRadius = 0.3f;
        public List<IndicatorPulse> lights = new List<IndicatorPulse>();
        public DoorSwing door;
        public AudioSource paChime;
        public float killY = -3f;

        public bool gogglesFound { get; private set; }

        /// <summary>One task per pool: picking up the child's lost item (goggles, swim pass, slippers) closes the
        /// whole pool. Every other piece of equipment then flies back to its place by itself.</summary>
        public static bool SingleTask = false;
        /// <summary>Each pool: pick up its four pieces of equipment and the child's lost item; each one flies back to its place
        /// by itself (no placing): equipment to its slot or float, the lost item to the Lost &amp; Found box.</summary>
        public static bool AutoReturn = true;
        public Item Key => items.FirstOrDefault(i => i.body && i.role == "grab_lost_item");
        public int RequiredCount => AutoReturn ? items.Count(i => i.body) : SingleTask && Key != null ? 1 : items.Count(i => i.body && (i.role == "grab_kickboard" || i.role == "grab_return_zone"));
        public int CompletedCount => AutoReturn ? items.Count(i => i.body && i.done) : SingleTask && Key != null ? (Key.done ? 1 : 0) : items.Count(i => i.body && i.role != "grab_lost_item" && i.done);
        public bool IsComplete => RequiredCount > 0 && CompletedCount == RequiredCount;
        bool completed;
        /// <summary>The lost item counts as returned (level 1: the goggles are handed to the player).</summary>
        public void MarkLostItemFound() { gogglesFound = true; }

        void Update()
        {
            if (GameSession.Paused) return;
            foreach (Item it in items)
            {
                if (it.body == null) continue;
                Vector3 p = it.body.worldCenterOfMass;
                if (p.y < killY && it.home) Respawn(it);
                if (it.done) continue;
                bool held = GameInteractionState.IsHeld(it.body);
                if (AutoReturn)
                {
                    if (held) { it.done = true; if (it.role == "grab_lost_item") gogglesFound = true; StartCoroutine(FlyHome(it)); Debug.Log("[TMUC TASK] Picked up " + it.body.name + " (" + CompletedCount + "/" + RequiredCount + ")"); }
                    continue;
                }
                if (SingleTask && Key != null)
                {
                    if (it.role != "grab_lost_item") continue;   // everything else is tidied up automatically
                    // level 2: the pass counts once it is lifted out of the (memory) water, so the stone can still snatch it on the way
                    bool lifted = gameObject.scene.name != "PoolHall_L2" || it.body.worldCenterOfMass.y > (it.home ? it.home.position.y : -1.3f) + .9f;
                    if (held && lifted) { it.done = true; gogglesFound = true; Debug.Log("[TMUC TASK] Found " + it.body.name + ": the pool closes"); }
                    continue;
                }
                bool still = !held && (it.body.isKinematic || it.body.linearVelocity.sqrMagnitude < .36f);
                bool ok = false;
                int candidate = -1;
                switch (it.role)
                {
                    case "grab_kickboard":
                        float nearest=socketRadius;
                        for(int i=0;i<sockets.Count;i++)
                            if(sockets[i] && Vector3.Distance(sockets[i].position,p)<nearest)
                            { nearest=Vector3.Distance(sockets[i].position,p); candidate=i; }
                        ok=candidate>=0 && !items.Any(other=>other!=it && other.done && other.socketIndex==candidate);
                        break;
                    case "grab_return_zone":
                        ok = returnZone.Contains(p);
                        break;
                    case "grab_lost_item":
                        // Small belongings can fall through the collection volume in under half a second.
                        // Accept them on release inside the box, while still rejecting held objects.
                        if(!held && lostAndFound.Contains(p)) { gogglesFound=true; it.done=true; Settle(it); }
                        continue;
                }
                it.stillFor = ok && still ? it.stillFor + Time.deltaTime : 0f;
                if (it.stillFor > 0.4f)
                {
                    it.done = true; it.socketIndex=candidate;
                    if(candidate >= 0) it.body.position += sockets[candidate].position - it.body.worldCenterOfMass;
                    Settle(it);
                    Debug.Log("[TMUC TASK] Returned " + it.body.name + " (" + CompletedCount + "/" + RequiredCount + ")");
                }
            }
            for(int i=0;i<lights.Count;i++) if(lights[i]) lights[i].SetLit(SingleTask && Key != null ? IsComplete : i<CompletedCount);
            if(IsComplete && !completed)
            {
                completed=true; if(paChime)paChime.Play(); if(door)door.Open();
                if (SingleTask && Key != null) StartCoroutine(CleanUp());
                if (AutoReturn)
                {
                    gogglesFound = true;
                    var cam = Camera.main;
                    if (cam) Hints.Show(cam.transform.position + TMUCUI.FlatForward(cam.transform) * 1.6f, "THE POOL IS CLEAN", "The STAFF ONLY door is open", 4f);
                }
            }
        }

        // The pool closes itself: the found item goes to the player (level 1's goggles have their own flight in GogglesAcquire),
        // and every other piece of equipment floats back to its cabinet slot or return float.
        System.Collections.IEnumerator CleanUp()
        {
            var key = Key; var cam = Camera.main;
            string scene = gameObject.scene.name;
            string what = scene == "PoolHall_L2" ? "SWIM PASS" : scene == "PoolHall_L3" ? "SLIPPERS" : "GOGGLES";
            if (cam) Hints.Show(cam.transform.position + TMUCUI.FlatForward(cam.transform) * 1.5f + Vector3.up * .1f, "YOU FOUND THE CHILD'S " + what,
                "The pool is closing itself. The STAFF ONLY door is open.", 5f);
            if (key != null && scene != "PoolHall_L1") StartCoroutine(Collect(key.body));

            var moves = new List<(Rigidbody body, Vector3 from, Vector3 to)>();
            int slot = 0, f = 0;
            foreach (var it in items)
            {
                if (!it.body || it.role == "grab_lost_item" || !it.body.gameObject.activeInHierarchy) continue;
                if (GameInteractionState.IsHeld(it.body)) { if (DesktopObjectInteraction.HeldBody == it.body) DesktopObjectInteraction.ForceRelease(); }
                Vector3 to;
                if (it.role == "grab_kickboard" && slot < sockets.Count && sockets[slot]) to = sockets[slot++].position;
                else { to = returnZone.center + new Vector3((f % 2 == 0 ? -.35f : .35f), .05f, (f / 2) * .4f - .2f); f++; }
                foreach (var c in it.body.GetComponentsInChildren<MonoBehaviour>(true)) if (c is Oculus.Interaction.IInteractableView) c.enabled = false;
                var lf = it.body.GetComponent<LevelFloat>(); if (lf) lf.enabled = false;
                it.body.isKinematic = true; it.done = true;
                moves.Add((it.body, it.body.position, to));
            }
            const float T = 2.2f;
            for (float t = 0; t < T; t += Time.deltaTime)
            {
                float k = t / T, e = k * k * (3 - 2 * k);
                foreach (var m in moves) if (m.body) m.body.transform.position = Vector3.Lerp(m.from, m.to, e) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.4f;
                yield return null;
            }
            foreach (var m in moves) if (m.body) { m.body.transform.position = m.to; m.body.position = m.to; }
        }

        System.Collections.IEnumerator Collect(Rigidbody body)
        {
            if (!body) yield break;
            if (DesktopObjectInteraction.HeldBody == body) DesktopObjectInteraction.ForceRelease();
            foreach (var c in body.GetComponentsInChildren<MonoBehaviour>(true)) if (c is Oculus.Interaction.IInteractableView) c.enabled = false;
            GameInteractionState.Locked.Add(body);
            yield return null;
            body.isKinematic = true;
            Vector3 from = body.position;
            for (float t = 0; t < 1.4f; t += Time.deltaTime)
            {
                var cam = Camera.main; if (!cam) break;
                float k = t / 1.4f, e = k * k * (3 - 2 * k);
                Vector3 to = cam.transform.position + TMUCUI.FlatForward(cam.transform) * .5f + Vector3.down * .1f;
                body.transform.position = Vector3.Lerp(from, to, e) + Vector3.up * Mathf.Sin(k * Mathf.PI) * .8f;
                yield return null;
            }
            body.gameObject.SetActive(false);
        }

        void Start()
        {
            // (nothing hidden: the child's item is one of the five things to pick up)
        }

        int flown;
        // Picked up: the item leaves the hand and floats back to its cabinet slot or return float.
        System.Collections.IEnumerator FlyHome(Item it)
        {
            var body = it.body;
            if (DesktopObjectInteraction.HeldBody == body) DesktopObjectInteraction.ForceRelease();
            foreach (var c in body.GetComponentsInChildren<MonoBehaviour>(true)) if (c is Oculus.Interaction.IInteractableView) c.enabled = false;
            GameInteractionState.Locked.Add(body);
            var lf = body.GetComponent<LevelFloat>(); if (lf) lf.enabled = false;
            yield return null;
            body.isKinematic = true;
            Vector3 to;
            int boardsDone = items.Count(i => i.body && i.role == "grab_kickboard" && i.done && i != it && i.socketIndex >= 0);
            if (it.role == "grab_lost_item") to = lostAndFound.center;
            else if (it.role == "grab_kickboard" && boardsDone < sockets.Count && sockets[boardsDone]) { to = sockets[boardsDone].position; it.socketIndex = boardsDone; }
            else { int f = flown++; to = returnZone.center + new Vector3(f % 2 == 0 ? -.35f : .35f, .05f, (f / 2) * .4f - .2f); }
            var sfx = gameObject.GetComponent<AudioSource>(); if (!sfx) sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0; sfx.PlayOneShot(TMUCUI.Chime(), .45f);
            Vector3 from = body.position; Quaternion r0 = body.rotation;
            const float T = 1.3f;
            for (float t = 0; t < T; t += Time.deltaTime)
            {
                float k = t / T, e = k * k * (3 - 2 * k);
                body.transform.position = Vector3.Lerp(from, to, e) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.2f;
                yield return null;
            }
            body.transform.position = to; body.position = to;
        }

        static void Settle(Item it)
        {
            if(!it.body.isKinematic) { it.body.linearVelocity=Vector3.zero; it.body.angularVelocity=Vector3.zero; }
            it.body.isKinematic=true;
            var floating=it.body.GetComponent<LevelFloat>(); if(floating)floating.enabled=false;
        }

        static void Respawn(Item it)
        {
            if(!it.body.isKinematic) { it.body.linearVelocity = Vector3.zero; it.body.angularVelocity = Vector3.zero; }
            it.body.position = it.home.position;
            it.body.rotation = it.home.rotation;
        }
    }
}
