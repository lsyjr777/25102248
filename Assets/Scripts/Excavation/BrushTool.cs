using UnityEngine;

namespace Dino.Excavation
{
    /// <summary>Sits on the bristles (trigger collider). Sweeping over dirt clears it.</summary>
    public class BrushTool : MonoBehaviour
    {
        [Header("Sweep")]
        public float minSpeed = 0.10f;
        public float rate = 1.1f;
        public float maxSpeedBoost = 2f;

        public float currentSpeed { get; private set; }

        Vector3 lastPos;

        void OnEnable() { lastPos = transform.position; }

        void FixedUpdate()
        {
            float dt = Mathf.Max(Time.fixedDeltaTime, 1e-5f);
            currentSpeed = (transform.position - lastPos).magnitude / dt;
            lastPos = transform.position;
        }

        void OnTriggerStay(Collider other)
        {
            if (currentSpeed < minSpeed) return;
            DirtPatch d = other.GetComponentInParent<DirtPatch>();
            if (d == null) return;

            float boost = Mathf.Clamp(currentSpeed, 0f, maxSpeedBoost);
            d.Brush(rate * boost * Time.fixedDeltaTime, transform.position);
        }
    }
}
