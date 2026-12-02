using UnityEngine;

namespace Dino.Excavation
{
    /// <summary>Caked dirt over a fossil. Brush strokes shrink and fade it away.</summary>
    public class DirtPatch : MonoBehaviour
    {
        [HideInInspector] public FossilPiece owner;

        [Header("Cleaning")]
        public float workNeeded = 1.0f;
        public float minScale = 0.2f;

        [Header("Feedback")]
        public ParticleSystem dustFx;
        public AudioClip sweepClip;

        float work;
        float nextSound;
        Vector3 baseScale;
        Renderer[] rends;
        MaterialPropertyBlock mpb;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            baseScale = transform.localScale;
            rends = GetComponentsInChildren<Renderer>();
            mpb = new MaterialPropertyBlock();
        }

        /// <summary>Called every physics frame the brush sweeps across this patch.</summary>
        public void Brush(float amount, Vector3 point)
        {
            if (owner != null && !owner.canBrush) return;   // rocks have to come off first

            work += amount;
            float f = Mathf.Clamp01(1f - work / workNeeded);
            transform.localScale = baseScale * Mathf.Lerp(minScale, 1f, f);

            Color c = new Color(0.76f, 0.58f, 0.36f, Mathf.Clamp01(f * 1.25f));
            for (int i = 0; i < rends.Length; i++)
            {
                rends[i].GetPropertyBlock(mpb);
                mpb.SetColor(BaseColorId, c);
                rends[i].SetPropertyBlock(mpb);
            }

            if (dustFx != null && !dustFx.isEmitting) dustFx.Play();
            if (sweepClip != null && Time.time > nextSound)
            {
                nextSound = Time.time + 0.35f;
                AudioSource.PlayClipAtPoint(sweepClip, point, 0.35f);
            }

            if (work >= workNeeded)
            {
                if (owner != null) owner.NotifyDirtCleared(this);
                Destroy(gameObject);
            }
        }
    }
}
