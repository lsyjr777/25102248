using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Dino.Excavation
{
    /// <summary>Tracks dig progress and lights the display as the skeleton comes together.</summary>
    public class ExcavationManager : MonoBehaviour
    {
        [Header("Display lighting")]
        public Light[] displayLights;
        public float litIntensity = 14f;
        public float fadeSpeed = 1.5f;

        [Header("Completion")]
        public ParticleSystem completeFx;
        public AudioClip placeClip;
        public AudioClip completeClip;
        public Transform skeletonRoot;

        [Header("Completion spotlight")]
        [Tooltip("공룡 위 스포트라이트. 시작 시 꺼져 있다가 완성 파티클과 동시에 켜집니다.")]
        public Light completeSpot;
        public float completeSpotIntensity = 40f;
        public float completeSpotFadeSpeed = 4f;

        public int placedCount { get; private set; }
        public int freedCount { get; private set; }
        public int totalPieces { get { return pieces.Count; } }
        public bool isComplete { get { return totalPieces > 0 && placedCount >= totalPieces; } }

        readonly List<FossilPiece> pieces = new List<FossilPiece>();

        void Start()
        {
            for (int i = 0; i < displayLights.Length; i++)
                if (displayLights[i] != null) displayLights[i].intensity = 0f;

            if (completeSpot != null)
            {
                completeSpot.intensity = 0f;
                completeSpot.enabled = true;
            }
        }

        public void Register(FossilPiece p)
        {
            if (p != null && !pieces.Contains(p)) pieces.Add(p);
        }

        public void OnFossilFreed(FossilPiece p)
        {
            freedCount++;
        }

        public void OnFossilPlaced(FossilPiece p)
        {
            placedCount++;
            if (placeClip != null) AudioSource.PlayClipAtPoint(placeClip, p.transform.position, 0.8f);

            int i = placedCount - 1;
            if (displayLights != null && i < displayLights.Length && displayLights[i] != null)
                StartCoroutine(FadeLight(displayLights[i], litIntensity));

            if (isComplete) StartCoroutine(Complete());
        }

        IEnumerator FadeLight(Light l, float target)
        {
            return FadeLight(l, target, fadeSpeed);
        }

        IEnumerator FadeLight(Light l, float target, float speed)
        {
            float from = l.intensity;
            for (float t = 0f; t < 1f; t += Time.deltaTime * speed)
            {
                l.intensity = Mathf.Lerp(from, target, t);
                yield return null;
            }
            l.intensity = target;
        }

        IEnumerator Complete()
        {
            yield return new WaitForSeconds(0.5f);

            if (completeFx != null) completeFx.Play();
            if (completeSpot != null)
                StartCoroutine(FadeLight(completeSpot, completeSpotIntensity, completeSpotFadeSpeed));
            if (completeClip != null) AudioSource.PlayClipAtPoint(completeClip, transform.position, 1f);

            for (int i = 0; i < displayLights.Length; i++)
                if (displayLights[i] != null) StartCoroutine(FadeLight(displayLights[i], litIntensity * 1.5f));

            // a small celebratory bounce on the finished skeleton
            if (skeletonRoot != null)
            {
                Vector3 s0 = skeletonRoot.localScale;
                for (float t = 0f; t < 1f; t += Time.deltaTime * 1.8f)
                {
                    float k = 1f + 0.05f * Mathf.Sin(t * Mathf.PI * 2f) * (1f - t);
                    skeletonRoot.localScale = s0 * k;
                    yield return null;
                }
                skeletonRoot.localScale = s0;
            }
        }
    }
}
