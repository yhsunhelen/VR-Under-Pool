using System.Collections.Generic;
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
        int _lit;

        void Update()
        {
            foreach (Item it in items)
            {
                if (it.body == null) continue;
                Vector3 p = it.body.worldCenterOfMass;
                if (p.y < killY && it.home) Respawn(it);
                bool still = it.body.linearVelocity.sqrMagnitude < 0.01f;
                bool ok = false;
                switch (it.role)
                {
                    case "grab_kickboard":
                        foreach (Transform s in sockets) ok |= s && Vector3.Distance(s.position, p) < socketRadius;
                        break;
                    case "grab_return_zone":
                        ok = returnZone.Contains(p);
                        break;
                    case "grab_lost_item":
                        gogglesFound |= lostAndFound.Contains(p);
                        continue;
                }
                it.stillFor = ok && still ? it.stillFor + Time.deltaTime : 0f;
                if (!it.done && it.stillFor > 0.5f) { it.done = true; LightNext(); }
                // An item taken back out turns its light off again, so the count always matches.
                if (it.done && !ok) { it.done = false; LightPrev(); }
            }
        }

        void LightNext()
        {
            if (_lit < lights.Count) lights[_lit].SetLit(true);
            _lit++;
            if (_lit == lights.Count)
            {
                if (paChime) paChime.Play();
                if (door) door.Open();
            }
        }

        void LightPrev()
        {
            _lit--;
            if (_lit < lights.Count && _lit >= 0) lights[_lit].SetLit(false);
        }

        static void Respawn(Item it)
        {
            it.body.linearVelocity = Vector3.zero;
            it.body.angularVelocity = Vector3.zero;
            it.body.position = it.home.position;
            it.body.rotation = it.home.rotation;
        }
    }
}
