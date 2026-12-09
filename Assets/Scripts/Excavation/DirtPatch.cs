using System.Collections.Generic;
using UnityEngine;

namespace Dino.Excavation
{
    /// <summary>
    /// A mound of loose sand packed around a fossil. It can only be brushed once the rock
    /// tiles directly above it are broken; each stroke flattens it until it is gone.
    /// </summary>
    public class DirtPatch : MonoBehaviour
    {
        [HideInInspector] public FossilPiece owner;

        [Header("Cleaning")]
        public float workNeeded = 0.3f;
        [Tooltip("다 털기 직전 남는 높이 비율. 너무 낮으면 바닥 모래와 구분이 안 됩니다.")]
        public float minHeight = 0.3f;

        [Header("Leftover visibility")]
        [Tooltip("쓸수록 이 색으로 짙어져, 조금 남은 모래도 바닥과 구분됩니다.")]
        public Color leftoverColor = new Color(0.34f, 0.2f, 0.1f);
        [Tooltip("남은 양이 이 비율 이하가 되면 은은하게 깜빡여 위치를 알려줍니다.")]
        [Range(0f, 1f)] public float hintBelow = 0.45f;
        public float hintPulseSpeed = 5f;
        [Range(0f, 1f)] public float hintPulseAmount = 0.35f;

        [Header("Covered by")]
        [Tooltip("이 모래 위를 덮고 있는 돌 타일. 전부 깨져야 붓질이 됩니다.")]
        public List<RockChunk> coveredBy = new List<RockChunk>();

        [Header("Feedback")]
        public ParticleSystem dustFx;
        public AudioClip sweepClip;

        float work;
        float nextSound;
        Vector3 baseScale;

        public bool IsExposed
        {
            get
            {
                for (int i = 0; i < coveredBy.Count; i++) if (coveredBy[i] != null) return false;
                return true;
            }
        }

        Renderer[] rends;
        MaterialPropertyBlock mpb;
        Color baseColor = new Color(0.6f, 0.44f, 0.27f);
        float remaining = 1f;
        float pulsePhase;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            baseScale = transform.localScale;
            box = GetComponent<BoxCollider>();
            rends = GetComponentsInChildren<Renderer>();
            mpb = new MaterialPropertyBlock();
            if (rends.Length > 0 && rends[0].sharedMaterial != null && rends[0].sharedMaterial.HasProperty(BaseColorId))
                baseColor = rends[0].sharedMaterial.GetColor(BaseColorId);
            pulsePhase = Random.Range(0f, Mathf.PI * 2f);
            enabled = false;                    // Update only runs while this patch is hinting
        }

        void Update() { ApplyColor(); }

        /// <summary>Darken toward <see cref="leftoverColor"/> as the mound wears down, and pulse once it is nearly gone.</summary>
        void ApplyColor()
        {
            if (rends == null || rends.Length == 0) return;
            float worn = 1f - remaining;
            Color c = Color.Lerp(baseColor, leftoverColor, Mathf.Sqrt(worn));   // darkens early, so the change is noticed
            if (remaining < hintBelow)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(Time.time * hintPulseSpeed + pulsePhase);
                c = Color.Lerp(c, leftoverColor * 0.6f, k * hintPulseAmount);
            }
            c.a = 1f;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                rends[i].GetPropertyBlock(mpb);
                mpb.SetColor(BaseColorId, c);
                rends[i].SetPropertyBlock(mpb);
            }
        }

        BoxCollider box;

        /// <summary>As the mound flattens, keep its trigger tall enough for the brush to still touch it.</summary>
        void KeepTriggerReachable()
        {
            if (box == null) return;
            float sy = Mathf.Max(1e-4f, transform.lossyScale.y);
            float h = Mathf.Max(1f, 0.045f / sy);
            box.size = new Vector3(box.size.x, h, box.size.z);
            box.center = new Vector3(box.center.x, h * 0.5f, box.center.z);
        }

        /// <summary>Called every physics frame the brush sweeps across this patch.</summary>
        public void Brush(float amount, Vector3 point)
        {
            if (!IsExposed) return;   // rock has to come off first

            work += amount;
            float f = Mathf.Clamp01(1f - work / workNeeded);
            // the mound slumps down and spreads thin rather than shrinking like a balloon
            transform.localScale = new Vector3(
                baseScale.x * Mathf.Lerp(0.75f, 1f, f),
                baseScale.y * Mathf.Lerp(minHeight, 1f, f),
                baseScale.z * Mathf.Lerp(0.75f, 1f, f));
            KeepTriggerReachable();

            remaining = f;
            ApplyColor();
            if (f < hintBelow && !enabled) enabled = true;   // keep pulsing even between strokes

            if (dustFx != null && !dustFx.isEmitting) dustFx.Play();
            if (Time.time > nextSound)
            {
                nextSound = Time.time + 0.22f;
                ExcavationSfx.Play(Sfx.Sweep, point, 1f, 1f, sweepClip);
            }

            if (work >= workNeeded)
            {
                ExcavationSfx.Play(Sfx.DirtClear, transform.position);
                if (DustFx.Instance != null) DustFx.Instance.Burst(transform.position + Vector3.up * 0.02f, 0.45f, false);
                if (owner != null) owner.NotifyDirtCleared(this);
                Destroy(gameObject);
            }
        }
    }
}
