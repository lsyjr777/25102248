using System.Collections;
using UnityEngine;

namespace Dino.Excavation
{
    /// <summary>A rock covering a fossil. Shrinks and cracks apart under hammer blows.</summary>
    public class RockChunk : MonoBehaviour
    {
        [HideInInspector] public FossilPiece owner;

        [Header("Durability")]
        public int hitsToBreak = 3;

        [Header("Debris")]
        public GameObject[] debrisPrefabs;
        public int debrisPerHit = 4;
        public float debrisLife = 4f;

        [Header("Audio")]
        public AudioClip hitClip;
        public AudioClip breakClip;

        int hits;
        Vector3 baseScale;

        void Awake() { baseScale = transform.localScale; }

        public void Hit(Vector3 point, float power)
        {
            hits++;
            SpawnDebris(point, Mathf.Max(2, debrisPerHit));
            if (hitClip != null) AudioSource.PlayClipAtPoint(hitClip, point, 0.7f);

            if (hits >= hitsToBreak) { Break(point); return; }

            transform.localScale = baseScale * Mathf.Max(0.4f, 1f - 0.24f * hits);
            StopAllCoroutines();
            StartCoroutine(Shake());
        }

        IEnumerator Shake()
        {
            Vector3 p = transform.localPosition;
            for (float t = 0f; t < 0.12f; t += Time.deltaTime)
            {
                transform.localPosition = p + Random.insideUnitSphere * 0.012f;
                yield return null;
            }
            transform.localPosition = p;
        }

        void Break(Vector3 point)
        {
            SpawnDebris(point, debrisPerHit * 2);
            if (breakClip != null) AudioSource.PlayClipAtPoint(breakClip, transform.position, 0.9f);
            if (owner != null) owner.NotifyRockCleared(this);
            Destroy(gameObject);
        }

        void SpawnDebris(Vector3 point, int n)
        {
            if (debrisPrefabs == null || debrisPrefabs.Length == 0) return;
            for (int i = 0; i < n; i++)
            {
                GameObject pf = debrisPrefabs[Random.Range(0, debrisPrefabs.Length)];
                if (pf == null) continue;
                GameObject g = Instantiate(pf, point + Random.insideUnitSphere * 0.05f, Random.rotation);
                g.transform.localScale = pf.transform.localScale * Random.Range(0.55f, 1.15f);
                Rigidbody rb = g.GetComponent<Rigidbody>();
                if (rb != null)
                    rb.linearVelocity = Vector3.up * Random.Range(0.9f, 1.9f) + Random.insideUnitSphere * 1.5f;
                Destroy(g, debrisLife);
            }
        }
    }
}
