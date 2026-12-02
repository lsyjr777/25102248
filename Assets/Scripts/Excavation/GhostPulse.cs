using UnityEngine;

namespace Dino.Excavation
{
    /// <summary>Gentle breathing pulse on an empty socket's preview bone.</summary>
    public class GhostPulse : MonoBehaviour
    {
        public float speed = 1.8f;
        public float amount = 0.02f;

        Vector3 baseScale;
        float phase;

        void Awake()
        {
            baseScale = transform.localScale;
            phase = Random.Range(0f, Mathf.PI * 2f);
        }

        void Update()
        {
            transform.localScale = baseScale * (1f + amount * Mathf.Sin(Time.time * speed + phase));
        }
    }
}
