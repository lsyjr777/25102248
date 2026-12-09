using UnityEngine;

namespace Dino.Excavation
{
    /// <summary>
    /// Shared dust emitter. A soft cloud system plus a falling-grain system, both in world space,
    /// emitted on demand at any point (brush strokes, cleared sand, shattered rock).
    /// </summary>
    public class DustFx : MonoBehaviour
    {
        public static DustFx Instance { get; private set; }

        public ParticleSystem cloud;
        public ParticleSystem grains;

        [Header("Colors")]
        public Color sandColor = new Color(0.93f, 0.81f, 0.62f, 0.75f);
        public Color rockColor = new Color(0.78f, 0.70f, 0.60f, 0.8f);

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Small continuous puff while sweeping.</summary>
        public void Puff(Vector3 point, Vector3 sweepDir, int clouds, int grainCount)
        {
            Emit(cloud, point, sweepDir * 0.25f + Vector3.up * 0.18f, 0.12f, clouds, sandColor, 0.06f, 0.12f);
            Emit(grains, point, sweepDir * 0.6f + Vector3.up * 0.55f, 0.35f, grainCount, sandColor, 0.004f, 0.009f);
        }

        /// <summary>A bigger burst, e.g. when a sand mound is cleared or rock shatters.</summary>
        public void Burst(Vector3 point, float strength, bool rock)
        {
            Color c = rock ? rockColor : sandColor;
            Emit(cloud, point, Vector3.up * 0.35f, 0.30f * strength, Mathf.RoundToInt(12 * strength), c, 0.08f, 0.18f);
            Emit(grains, point, Vector3.up * 0.9f, 0.7f * strength, Mathf.RoundToInt(16 * strength), c, 0.005f, 0.012f);
        }

        static void Emit(ParticleSystem ps, Vector3 p, Vector3 vel, float spread, int n, Color c, float sizeMin, float sizeMax)
        {
            if (ps == null || n <= 0) return;
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                ep.position = p + Random.insideUnitSphere * 0.03f;
                ep.velocity = vel + Random.insideUnitSphere * spread;
                ep.startSize = Random.Range(sizeMin, sizeMax);
                Color ci = c * Random.Range(0.88f, 1.08f);
                ci.a = ps == Instance.grains ? 0.95f : c.a;
                ep.startColor = ci;
                ep.rotation = Random.Range(0f, 360f);
                ps.Emit(ep, 1);
            }
        }
    }
}
