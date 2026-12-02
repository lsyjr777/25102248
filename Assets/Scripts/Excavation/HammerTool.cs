using UnityEngine;

namespace Dino.Excavation
{
    /// <summary>
    /// Sits on the hammer head (trigger collider). A swing faster than minSpeed
    /// that touches a RockChunk lands one blow.
    /// </summary>
    public class HammerTool : MonoBehaviour
    {
        [Header("Swing")]
        public float minSpeed = 0.85f;
        public float cooldown = 0.28f;

        [Header("Feedback")]
        public ParticleSystem sparkFx;

        public float currentSpeed { get; private set; }

        float lastHitTime = -99f;
        Vector3 lastPos;

        void OnEnable() { lastPos = transform.position; }

        void FixedUpdate()
        {
            float dt = Mathf.Max(Time.fixedDeltaTime, 1e-5f);
            currentSpeed = (transform.position - lastPos).magnitude / dt;
            lastPos = transform.position;
        }

        void OnTriggerEnter(Collider other) { TryHit(other); }
        void OnTriggerStay(Collider other) { TryHit(other); }

        void TryHit(Collider other)
        {
            if (Time.time - lastHitTime < cooldown) return;
            if (currentSpeed < minSpeed) return;

            RockChunk rock = other.GetComponentInParent<RockChunk>();
            if (rock == null) return;

            lastHitTime = Time.time;
            Vector3 p = other.ClosestPoint(transform.position);
            if (sparkFx != null) { sparkFx.transform.position = p; sparkFx.Play(); }
            rock.Hit(p, currentSpeed);
        }
    }
}
