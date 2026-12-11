using System;
using System.Collections.Generic;
using UnityEngine;

namespace TMUC
{
    /// <summary>
    /// Glowing memory tiles that only exist through the goggles. The next tile pulses; pointing at it and pulling
    /// the trigger (desktop: click) lights it and reveals the one after. When all are lit, onComplete runs.
    /// Used in the first staff corridor as practice and in level 3 for the slippers.
    /// </summary>
    public class TileSequence : MonoBehaviour
    {
        public Action onComplete;
        public bool Done { get; private set; }
        public int Lit { get; private set; }
        readonly List<Transform> tiles = new List<Transform>();
        readonly List<Material> mats = new List<Material>();
        readonly List<BoxCollider> hits = new List<BoxCollider>();
        AudioSource sfx; float baseSize = .5f;

        public static TileSequence Create(Transform parent, string name, IList<Vector3> points, float size = .5f)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var seq = go.AddComponent<TileSequence>(); seq.baseSize = size;
            for (int i = 0; i < points.Count; i++)
            {
                var mat = TMUCUI.PanelMaterial(new Color(.75f, .45f, 1f, 0), .06f, true, new Color(1, .85f, 1, 1), 0, 3005);
                var q = TMUCUI.Quad("Memory tile " + (i + 1), go.transform, Vector3.zero, new Vector2(size, size), mat);
                q.transform.position = points[i];
                var hit = q.AddComponent<BoxCollider>(); hit.isTrigger = true; hit.size = new Vector3(1.3f, 1.3f, .3f);
                seq.tiles.Add(q.transform); seq.mats.Add(mat); seq.hits.Add(hit);
            }
            seq.sfx = go.AddComponent<AudioSource>(); seq.sfx.spatialBlend = 0; seq.sfx.volume = .6f;
            return seq;
        }

        public Vector3 Next => Lit < tiles.Count ? tiles[Lit].position : tiles[tiles.Count - 1].position;
        public Vector3 TilePosition(int i) => tiles[i].position;
        public int Count => tiles.Count;

        void Update()
        {
            var cam = Camera.main;
            float v = GogglesWorld.Weight;
            for (int i = 0; i < tiles.Count; i++)
            {
                if (cam) { var f = tiles[i].position - cam.transform.position; if (f.sqrMagnitude > .01f) tiles[i].rotation = Quaternion.LookRotation(f); }
                bool isLit = i < Lit, next = i == Lit && !Done;
                float a = Done ? v * .35f : v * (isLit ? .95f : next ? .55f + .35f * Mathf.Sin(Time.time * 5) : 0);
                mats[i].SetColor("_Color", isLit ? new Color(1f, .8f, 1f, a) : new Color(.75f, .45f, 1f, a));
                float s = next ? 1 + .1f * Mathf.Sin(Time.time * 5) : 1;
                tiles[i].localScale = new Vector3(baseSize * s, baseSize * s, 1);
                hits[i].enabled = v > .5f && next;
            }
            if (!Done && Lit < tiles.Count && v > .5f && TMUCPointer.Pressed(hits[Lit], 14f, out _))
            {
                Lit++; if (sfx) { sfx.pitch = .8f + Lit * .12f; sfx.PlayOneShot(TMUCUI.Chime()); }
                if (Lit == tiles.Count) { Done = true; onComplete?.Invoke(); }
            }
        }
    }
}
