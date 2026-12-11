using System.Collections.Generic;
using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// Feeds ripple rings to the TMUC/Water shader. Anything in <see cref="probes"/> (controllers, hands)
    /// makes a ripple when it crosses the water surface; WaterBuoyancy calls Splash() when an item lands.
    /// The shader keeps the four most recent ripples.
    /// </summary>
    public class WaterRipples : MonoBehaviour
    {
        public Bounds water;
        public List<Transform> probes = new List<Transform>();
        public AudioClip splashClip;

        static WaterRipples _inst;
        static readonly int[] Ids =
        {
            Shader.PropertyToID("_RippleA"), Shader.PropertyToID("_RippleB"),
            Shader.PropertyToID("_RippleC"), Shader.PropertyToID("_RippleD"),
        };
        int _next;
        readonly Dictionary<Transform, bool> _below = new Dictionary<Transform, bool>();

        void OnEnable()
        {
            _inst = this;
            foreach (int id in Ids) Shader.SetGlobalVector(id, Vector4.zero);
        }

        public static void Splash(Vector3 at)
        {
            if (_inst == null) return;
            Shader.SetGlobalVector(Ids[_inst._next], new Vector4(at.x, at.y, at.z, Time.time));
            _inst._next = (_inst._next + 1) % Ids.Length;
            if (_inst.splashClip) AudioSource.PlayClipAtPoint(_inst.splashClip, at, 0.5f);
        }

        void Update()
        {
            foreach (Transform p in probes)
            {
                if (p == null) continue;
                Vector3 pos = p.position;
                bool over = pos.x > water.min.x && pos.x < water.max.x && pos.z > water.min.z && pos.z < water.max.z;
                bool below = over && pos.y < water.max.y;
                if (_below.TryGetValue(p, out bool was) && was != below && over) Splash(new Vector3(pos.x, water.max.y, pos.z));
                _below[p] = below;
            }
        }
    }
}
