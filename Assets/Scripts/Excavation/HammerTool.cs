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

        [Tooltip("이 속도(m/s)를 넘는 순간 휘두르는 바람 소리.")]
        public float swingSpeed = 1.8f;

        float lastHitTime = -99f;
        float lastSwingTime = -99f;
        Vector3 lastPos;

        void OnEnable() { lastPos = transform.position; }

        void FixedUpdate()
        {
            float dt = Mathf.Max(Time.fixedDeltaTime, 1e-5f);
            float prev = currentSpeed;
            currentSpeed = (transform.position - lastPos).magnitude / dt;
            lastPos = transform.position;

            // whoosh as a swing crosses into a real blow
            if (currentSpeed >= swingSpeed && prev < swingSpeed && Time.time - lastSwingTime > 0.35f)
            {
                lastSwingTime = Time.time;
                ExcavationSfx.Play(Sfx.Swing, transform.position, Mathf.InverseLerp(swingSpeed, swingSpeed * 2.5f, currentSpeed) * 0.6f + 0.4f);
            }
        }

        void OnTriggerEnter(Collider other) { TryHit(other); }
        void OnTriggerStay(Collider other) { TryHit(other); }

        void TryHit(Collider other)
        {
            if (Time.time - lastHitTime < cooldown) return;
            if (currentSpeed < minSpeed) return;

            RockChunk rock = other.GetComponentInParent<RockChunk>();
            if (rock != null)
            {
                lastHitTime = lastRockHitTime = Time.time;
                Vector3 p = other.ClosestPoint(transform.position);
                if (sparkFx != null) { sparkFx.transform.position = p; sparkFx.Play(); }
                rock.Hit(p, currentSpeed);
                return;
            }

            // a blow that lands on the bone itself cracks it — near bones, use the brush
            FossilPiece bone = other.GetComponentInParent<FossilPiece>();
            if (bone == null || !damagesBones) return;
            if (bone.stage == FossilPiece.Stage.Placed || bone.IsHeld) return;
            if (currentSpeed < boneCrackSpeed) return;
            if (Time.time - lastRockHitTime < rockFollowThroughGrace) return;   // the same swing that just broke a rock

            Vector3 from = transform.position + Vector3.up * 0.12f;
            Vector3 n = Vector3.up, hitP = other.ClosestPoint(transform.position);
            if (other.Raycast(new Ray(from, (other.bounds.center - from).normalized), out RaycastHit h, 0.6f)) { hitP = h.point; n = h.normal; }
            if (RockInTheWay(hitP)) return;                                      // rock still covering this spot takes the blow

            lastHitTime = Time.time;
            bone.Crack(hitP, n);
        }

        [Header("Bone damage")]
        [Tooltip("망치로 뼈를 직접 치면 금이 갑니다.")]
        public bool damagesBones = true;
        [Tooltip("이 속도 이상으로 뼈를 쳐야 금이 갑니다.")]
        public float boneCrackSpeed = 1.0f;
        [Tooltip("바위를 깬 직후 같은 스윙이 뼈에 닿아도 봐주는 시간(초).")]
        public float rockFollowThroughGrace = 0.5f;

        float lastRockHitTime = -99f;
        readonly Collider[] overlap = new Collider[16];

        [Tooltip("뼈를 친 지점에서 이 반경(m) 안에 바위가 남아 있으면 바위가 충격을 막아줍니다.")]
        public float rockShieldRadius = 0.05f;

        /// <summary>Only a rock right at (or just above) the struck spot shields the bone — not one the long hammer head merely brushes.</summary>
        bool RockInTheWay(Vector3 bonePoint)
        {
            int n = Physics.OverlapSphereNonAlloc(bonePoint + Vector3.up * 0.03f, rockShieldRadius, overlap, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++) if (overlap[i] != null && overlap[i].GetComponentInParent<RockChunk>() != null) return true;
            return false;
        }
    }
}
