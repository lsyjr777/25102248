using UnityEngine;

namespace Dino.Excavation
{
    /// <summary>Sits on the bristles (trigger collider). Sweeping over dirt clears it and kicks up dust.</summary>
    public class BrushTool : MonoBehaviour
    {
        [Header("Sweep")]
        public float minSpeed = 0.10f;
        public float rate = 1.1f;
        public float maxSpeedBoost = 2f;

        [Header("Dust")]
        [Tooltip("초당 먼지 구름 파티클 수 (쓸기 속도에 비례).")]
        public float dustPerSecond = 22f;

        public float currentSpeed { get; private set; }

        Vector3 lastPos;
        Vector3 velocity;
        float dustAcc;
        int lastDustFrame = -1;

        void OnEnable() { lastPos = transform.position; }

        void FixedUpdate()
        {
            float dt = Mathf.Max(Time.fixedDeltaTime, 1e-5f);
            velocity = (transform.position - lastPos) / dt;
            currentSpeed = velocity.magnitude;
            lastPos = transform.position;
        }

        void OnTriggerStay(Collider other)
        {
            if (currentSpeed < minSpeed) return;
            DirtPatch d = other.GetComponentInParent<DirtPatch>();
            if (d == null || !d.IsExposed) return;

            float boost = Mathf.Clamp(currentSpeed, 0f, maxSpeedBoost);
            Vector3 contact = other.ClosestPoint(transform.position);
            d.Brush(rate * boost * Time.fixedDeltaTime, contact);
            EmitDust(contact, boost);
        }

        void EmitDust(Vector3 contact, float boost)
        {
            // one emission per physics step even when touching several mounds
            if (lastDustFrame == Time.frameCount || DustFx.Instance == null) return;
            lastDustFrame = Time.frameCount;

            dustAcc += dustPerSecond * boost * Time.fixedDeltaTime;
            int n = Mathf.FloorToInt(dustAcc);
            if (n <= 0) return;
            dustAcc -= n;

            Vector3 dir = velocity; dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.zero;
            DustFx.Instance.Puff(contact, dir, n, n * 2);
        }
    }
}
