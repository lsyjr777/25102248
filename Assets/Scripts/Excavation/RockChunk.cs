using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Dino.Excavation
{
    /// <summary>
    /// One tile of the rock matrix (화석을 감싼 암반층) embedded in the sand over a fossil.
    /// The first blow splits it into wedges radiating from the impact point; further blows
    /// widen the cracks, and the last one throws the wedges apart.
    /// </summary>
    public class RockChunk : MonoBehaviour
    {
        [HideInInspector] public FossilPiece owner;

        [Header("Durability")]
        public int hitsToBreak = 2;

        [Header("Cracking")]
        [Tooltip("한 번 맞았을 때 갈라지는 조각 수 범위.")]
        public int minPieces = 4;
        public int maxPieces = 6;
        [Tooltip("갈라진 틈 너비 (월드 m).")]
        public float crackGap = 0.007f;
        public float pieceLife = 0.35f;

        [Header("Debris")]
        public GameObject[] debrisPrefabs;
        public int debrisPerHit = 4;
        public float debrisLife = 4f;
        [Tooltip("파편에 이 타일과 같은 재질을 입힙니다.")]
        public bool tintDebris = true;

        [Header("Audio")]
        public AudioClip hitClip;
        public AudioClip breakClip;

        int hits;
        Renderer rend;
        readonly List<Transform> pieces = new List<Transform>();

        void Awake() { rend = GetComponentInChildren<Renderer>(); }

        public void Hit(Vector3 point, float power)
        {
            hits++;
            if (ExcavationManager.Instance != null) ExcavationManager.Instance.NotifyDigStarted();
            if (DustFx.Instance != null) DustFx.Instance.Burst(point, 0.35f, true);
            ExcavationSfx.Play(Sfx.RockHit, point, Mathf.Lerp(0.75f, 1f, Mathf.InverseLerp(0.85f, 3f, power)), 1f, hitClip);

            if (pieces.Count == 0) Crack(point);
            else WidenCracks();

            if (hits >= hitsToBreak) { Break(point); return; }

            SpawnDebris(point, Mathf.Max(2, debrisPerHit / 2));
            StopAllCoroutines();
            StartCoroutine(Shake());
        }

        // ------------------------------------------------------------- cracking

        void Crack(Vector3 worldPoint)
        {
            var mf = GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || rend == null) return;

            List<Vector2> hull = Outline(mf.sharedMesh, out float topY);
            if (hull.Count < 3) return;

            // impact point in local XZ, kept inside the slab
            Vector3 lp = transform.InverseTransformPoint(worldPoint);
            Vector2 c = Vector2.ClampMagnitude(new Vector2(lp.x, lp.z), 0.22f);

            int n = Random.Range(minPieces, maxPieces + 1);
            var cuts = new List<float>();
            float a0 = Random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < n; i++)
                cuts.Add(a0 + (i + Random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / n);

            Vector3 ls = transform.lossyScale;
            for (int i = 0; i < n; i++)
            {
                float from = cuts[i], to = i + 1 < n ? cuts[i + 1] : cuts[0] + Mathf.PI * 2f;
                var poly = Wedge(hull, c, from, to);
                if (poly.Count < 3) continue;

                Vector2 cen = Vector2.zero;
                foreach (var p in poly) cen += p;
                cen /= poly.Count;

                // shrink toward its own centre so a dark crack opens between neighbours
                float gx = crackGap / Mathf.Max(1e-4f, ls.x), gz = crackGap / Mathf.Max(1e-4f, ls.z);
                for (int k = 0; k < poly.Count; k++)
                {
                    Vector2 d = poly[k] - cen;
                    poly[k] = new Vector2(poly[k].x - Mathf.Sign(d.x) * Mathf.Min(Mathf.Abs(d.x), gx),
                                          poly[k].y - Mathf.Sign(d.y) * Mathf.Min(Mathf.Abs(d.y), gz));
                }

                var go = new GameObject("Shard");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(cen.x, 0f, cen.y);
                for (int k = 0; k < poly.Count; k++) poly[k] -= cen;
                go.AddComponent<MeshFilter>().sharedMesh = Prism(poly, topY * Random.Range(0.9f, 1.0f));
                go.AddComponent<MeshRenderer>().sharedMaterial = rend.sharedMaterial;

                // knocked slightly: sink toward the impact, tilt outward
                Vector3 outward = new Vector3(cen.x - c.x, 0f, cen.y - c.y).normalized;
                go.transform.localPosition += Vector3.down * Random.Range(0.02f, 0.06f);
                go.transform.localRotation = Quaternion.AngleAxis(Random.Range(3f, 7f), Vector3.Cross(Vector3.up, outward));
                pieces.Add(go.transform);
            }
            rend.enabled = false;
        }

        void WidenCracks()
        {
            foreach (var p in pieces)
            {
                if (p == null) continue;
                Vector3 o = p.localPosition; o.y = 0f;
                p.localPosition += o.normalized * 0.025f + Vector3.down * 0.03f;
                p.localRotation *= Quaternion.Euler(Random.Range(-3f, 3f), 0f, Random.Range(-3f, 3f));
            }
        }

        IEnumerator Shake()
        {
            Vector3 p = transform.localPosition;
            for (float t = 0f; t < 0.12f; t += Time.deltaTime)
            {
                transform.localPosition = p + Random.insideUnitSphere * 0.006f;
                yield return null;
            }
            transform.localPosition = p;
        }

        void Break(Vector3 point)
        {
            var col = GetComponent<Collider>();
            Vector3 c = col != null ? col.bounds.center : transform.position;
            if (DustFx.Instance != null) DustFx.Instance.Burst(c, 1.1f, true);
            ExcavationSfx.Play(Sfx.RockBreak, c, 1f, 1f, breakClip);
            SpawnDebris(point, debrisPerHit);

            // the wedges jolt apart, then crumble down into the sand (no physics: overlapping
            // shards from neighbouring tiles would otherwise blast each other away)
            foreach (var p in pieces)
            {
                if (p == null) continue;
                p.SetParent(transform.parent, true);
                Vector3 outDir = p.position - point; outDir.y = 0f;
                var fade = p.gameObject.AddComponent<ShrinkAndDie>();
                fade.delay = pieceLife * Random.Range(0.6f, 1.4f);
                fade.drift = outDir.normalized * Random.Range(0.03f, 0.07f) + Vector3.down * 0.05f;
                fade.tilt = Random.Range(10f, 25f);
            }
            pieces.Clear();

            if (owner != null) owner.NotifyRockCleared(this);
            Destroy(gameObject);
        }

        // ------------------------------------------------------------- geometry

        /// <summary>Convex outline of the slab's footprint (local XZ) and its typical top height.</summary>
        static List<Vector2> Outline(Mesh m, out float topY)
        {
            var v = m.vertices;
            var pts = new List<Vector2>(v.Length);
            float maxY = 0f;
            for (int i = 0; i < v.Length; i++) { pts.Add(new Vector2(v[i].x, v[i].z)); maxY = Mathf.Max(maxY, v[i].y); }
            topY = maxY * 0.94f;
            return ConvexHull(pts);
        }

        static List<Vector2> ConvexHull(List<Vector2> p)
        {
            p.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new List<Vector2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                for (int i = 0; i < p.Count; i++)
                {
                    Vector2 q = pass == 0 ? p[i] : p[p.Count - 1 - i];
                    while (h.Count >= start + 2 && Cross(h[h.Count - 2], h[h.Count - 1], q) <= 0f) h.RemoveAt(h.Count - 1);
                    h.Add(q);
                }
                h.RemoveAt(h.Count - 1);
            }
            return h;   // counter-clockwise
        }

        static float Cross(Vector2 o, Vector2 a, Vector2 b) { return (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x); }

        /// <summary>The part of the hull between two rays cast from c.</summary>
        static List<Vector2> Wedge(List<Vector2> hull, Vector2 c, float from, float to)
        {
            var poly = new List<Vector2> { c };
            int steps = Mathf.Max(2, Mathf.CeilToInt((to - from) / 0.25f));
            for (int s = 0; s <= steps; s++)
            {
                float a = Mathf.Lerp(from, to, s / (float)steps);
                if (RayHull(hull, c, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), out Vector2 hit)) poly.Add(hit);
            }
            return poly;
        }

        static bool RayHull(List<Vector2> hull, Vector2 o, Vector2 d, out Vector2 hit)
        {
            float best = float.MaxValue; hit = o;
            for (int i = 0; i < hull.Count; i++)
            {
                Vector2 a = hull[i], b = hull[(i + 1) % hull.Count], e = b - a;
                float den = d.x * e.y - d.y * e.x;
                if (Mathf.Abs(den) < 1e-6f) continue;
                Vector2 w = a - o;
                float t = (w.x * e.y - w.y * e.x) / den;
                float u = (w.x * d.y - w.y * d.x) / den;
                if (t > 0f && u >= 0f && u <= 1f && t < best) { best = t; hit = o + d * t; }
            }
            return best < float.MaxValue;
        }

        /// <summary>Flat-shaded prism: polygon top at height h (a touch bumpy), walls down to 0.</summary>
        static Mesh Prism(List<Vector2> poly, float h)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            int n = poly.Count;
            var top = new Vector3[n]; var bot = new Vector3[n];
            Vector2 cen = Vector2.zero; foreach (var p in poly) cen += p; cen /= n;
            for (int i = 0; i < n; i++)
            {
                top[i] = new Vector3(poly[i].x, h * Random.Range(0.9f, 1.0f), poly[i].y);
                bot[i] = new Vector3(poly[i].x * 1.02f, 0f, poly[i].y * 1.02f);
            }
            Vector3 apex = new Vector3(cen.x, h, cen.y);
            Vector3 inside = new Vector3(cen.x, h * 0.4f, cen.y);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Tri(v, t, apex, top[i], top[j], inside);
                Tri(v, t, top[i], bot[i], bot[j], inside);
                Tri(v, t, top[i], bot[j], top[j], inside);
            }
            var m = new Mesh { name = "Shard" };
            m.SetVertices(v); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        static void Tri(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - inside) < 0f) { var s = b; b = c; c = s; }
            int o = v.Count; v.Add(a); v.Add(b); v.Add(c); t.Add(o); t.Add(o + 1); t.Add(o + 2);
        }

        // ------------------------------------------------------------- debris

        void SpawnDebris(Vector3 point, int n)
        {
            if (debrisPrefabs == null || debrisPrefabs.Length == 0) return;
            Material mat = (tintDebris && rend != null) ? rend.sharedMaterial : null;
            for (int i = 0; i < n; i++)
            {
                GameObject pf = debrisPrefabs[Random.Range(0, debrisPrefabs.Length)];
                if (pf == null) continue;
                GameObject g = Instantiate(pf, point + Random.insideUnitSphere * 0.04f, Random.rotation);
                g.transform.localScale = pf.transform.localScale * Random.Range(0.3f, 0.7f);
                if (mat != null)
                {
                    var rs = g.GetComponentsInChildren<Renderer>();
                    for (int j = 0; j < rs.Length; j++) rs[j].sharedMaterial = mat;
                }
                Rigidbody rb = g.GetComponent<Rigidbody>();
                if (rb != null)
                    rb.linearVelocity = Vector3.up * Random.Range(0.9f, 1.9f) + Random.insideUnitSphere * 1.2f;
                Destroy(g, debrisLife);
            }
        }
    }

    /// <summary>A broken shard: jolts outward, then sinks, tips over and crumbles to nothing.</summary>
    public class ShrinkAndDie : MonoBehaviour
    {
        public float delay = 0.35f;
        public float duration = 0.7f;
        public Vector3 drift = Vector3.down * 0.05f;   // world-space travel over its whole life
        public float tilt = 15f;

        IEnumerator Start()
        {
            Vector3 axis = Vector3.Cross(Vector3.up, new Vector3(drift.x, 0f, drift.z));
            if (axis.sqrMagnitude < 1e-6f) axis = Random.onUnitSphere;
            axis.Normalize();

            // jolt
            Vector3 p0 = transform.position; Quaternion r0 = transform.rotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.1f)
            {
                float e = 1f - (1f - t) * (1f - t);
                transform.position = p0 + drift * 0.4f * e;
                transform.rotation = Quaternion.AngleAxis(tilt * 0.4f * e, axis) * r0;
                yield return null;
            }
            yield return new WaitForSeconds(delay);

            var r = GetComponent<Renderer>();
            if (DustFx.Instance != null && r != null) DustFx.Instance.Burst(r.bounds.center, 0.3f, true);
            ExcavationSfx.Play(Sfx.Crumble, r != null ? r.bounds.center : transform.position);

            // crumble
            p0 = transform.position; r0 = transform.rotation;
            Vector3 s0 = transform.localScale;
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                transform.position = p0 + drift * 0.6f * t;
                transform.rotation = Quaternion.AngleAxis(tilt * 0.6f * t, axis) * r0;
                transform.localScale = s0 * (1f - t * t);
                yield return null;
            }
            var mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name == "Shard") Destroy(mf.sharedMesh);
            Destroy(gameObject);
        }
    }
}
