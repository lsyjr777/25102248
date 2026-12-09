using System;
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
        [Tooltip("뼈를 전시대에 끼운 순간 그 자리에서 터지는 파티클 (자식 파티클 포함 전부 재생).")]
        public ParticleSystem placeFx;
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

        /// <summary>Total hammer cracks on bones this run.</summary>
        public int totalCracks { get; private set; }
        /// <summary>Time.time of the first rock struck (-1 until the dig starts).</summary>
        public float startTime { get; private set; } = -1f;
        /// <summary>Time.time when the last bone locked in (-1 until complete).</summary>
        public float completeTime { get; private set; } = -1f;
        public float elapsed
        {
            get
            {
                if (startTime < 0f) return 0f;
                return (completeTime >= 0f ? completeTime : Time.time) - startTime;
            }
        }

        public event Action<FossilPiece> Cracked;
        public event Action<FossilPiece> Placed;
        public event Action Completed;

        public static ExcavationManager Instance { get; private set; }

        readonly List<FossilPiece> pieces = new List<FossilPiece>();

        void Awake() { Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Starts the clock on the first real dig action.</summary>
        public void NotifyDigStarted()
        {
            if (startTime < 0f) startTime = Time.time;
        }

        public void OnFossilCracked(FossilPiece p)
        {
            totalCracks++;
            if (Cracked != null) Cracked(p);
        }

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
            ExcavationSfx.Play(Sfx.Place, p.transform.position, 1f, 1f, placeClip);
            PlayPlaceFx(p);

            int i = placedCount - 1;
            if (displayLights != null && i < displayLights.Length && displayLights[i] != null)
            {
                StartCoroutine(FadeLight(displayLights[i], litIntensity));
                ExcavationSfx.Play(Sfx.LightOn, displayLights[i].transform.position);
            }

            if (Placed != null) Placed(p);
            if (isComplete)
            {
                if (completeTime < 0f) completeTime = Time.time;
                StartCoroutine(Complete());
            }
        }

        void PlayPlaceFx(FossilPiece p)
        {
            Vector3 c = p.transform.position;
            var rs = p.GetComponentsInChildren<MeshRenderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                for (int k = 1; k < rs.Length; k++) b.Encapsulate(rs[k].bounds);
                c = b.center;
            }
            if (placeFx != null)
            {
                placeFx.transform.position = c;
                placeFx.Clear(true);
                placeFx.Play(true);
            }
            StartCoroutine(Punch(p.transform));
        }

        /// <summary>Small "click into place" bounce on the bone.</summary>
        IEnumerator Punch(Transform t)
        {
            Vector3 s0 = t.localScale;
            for (float k = 0f; k < 1f; k += Time.deltaTime / 0.35f)
            {
                if (t == null) yield break;
                t.localScale = s0 * (1f + 0.09f * Mathf.Sin(k * Mathf.PI) * (1f - k * 0.5f));
                yield return null;
            }
            if (t != null) t.localScale = s0;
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
            {
                StartCoroutine(FadeLight(completeSpot, completeSpotIntensity, completeSpotFadeSpeed));
                ExcavationSfx.Play(Sfx.SpotOn, completeSpot.transform.position);
            }
            ExcavationSfx.Play(Sfx.Complete, skeletonRoot != null ? skeletonRoot.position + Vector3.up : transform.position, 1f, 1f, completeClip);

            if (Completed != null) Completed();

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
