using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Dino.Excavation
{
    public enum Sfx
    {
        RockHit, RockBreak, Crumble, Swing,
        Sweep, DirtClear, Reveal,
        Grab, Release, BoneDrop, ToolDrop, ToolReturn,
        SocketHover, Place, LightOn, SpotOn, Complete,
        BoneCrack, GradeStamp, Tick
    }

    /// <summary>
    /// Central sound player for the dig site: a small pool of 3D voices, per-sound volume / pitch
    /// variation / rate limit, room ambience, and automatic grab / release / drop / socket sounds.
    /// Scripts call <see cref="Play"/>; a clip assigned on the calling component still wins.
    /// </summary>
    public class ExcavationSfx : MonoBehaviour
    {
        [Serializable]
        public class Entry
        {
            public Sfx id;
            public AudioClip[] clips;
            [Range(0f, 1f)] public float volume = 1f;
            public float pitch = 1f;
            [Tooltip("재생할 때마다 ± 이만큼 피치를 흔들어 반복감을 줄입니다.")]
            public float pitchJitter = 0.05f;
            [Tooltip("같은 소리가 이 간격(초)보다 촘촘하면 건너뜁니다.")]
            public float minInterval = 0.03f;
            [Range(0f, 1f)] public float spatial = 1f;
            [NonSerialized] public float lastTime = -99f;
            [NonSerialized] public int lastIndex = -1;
        }

        public static ExcavationSfx Instance { get; private set; }

        public Entry[] entries = new Entry[0];

        [Header("Ambience")]
        public AudioClip ambience;
        [Range(0f, 1f)] public float ambienceVolume = 0.25f;

        [Header("Voices")]
        public int voices = 20;
        public float minDistance = 0.7f;
        public float maxDistance = 16f;

        AudioSource[] pool;
        int next;
        Entry[] byId;

        void Awake()
        {
            Instance = this;
            byId = new Entry[Enum.GetValues(typeof(Sfx)).Length];
            foreach (var e in entries) if (e != null) byId[(int)e.id] = e;

            pool = new AudioSource[Mathf.Max(4, voices)];
            for (int i = 0; i < pool.Length; i++)
            {
                var go = new GameObject("Voice" + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.rolloffMode = AudioRolloffMode.Logarithmic;
                s.minDistance = minDistance;
                s.maxDistance = maxDistance;
                s.dopplerLevel = 0f;
                pool[i] = s;
            }

            if (ambience != null)
            {
                var a = gameObject.AddComponent<AudioSource>();
                a.clip = ambience;
                a.loop = true;
                a.volume = ambienceVolume;
                a.spatialBlend = 0f;
                a.playOnAwake = false;
                a.Play();
            }
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            foreach (var g in FindObjectsByType<XRGrabInteractable>())
            {
                bool isFossil = g.GetComponent<FossilPiece>() != null;
                var grab = g;
                grab.selectEntered.AddListener(a => OnGrab(grab, a));
                grab.selectExited.AddListener(a => OnRelease(grab, a));

                var impact = grab.GetComponent<ImpactSfx>();
                if (impact == null) impact = grab.gameObject.AddComponent<ImpactSfx>();
                impact.sound = isFossil ? Sfx.BoneDrop : Sfx.ToolDrop;
            }

            foreach (var s in FindObjectsByType<FossilSocket>())
            {
                var sock = s;
                sock.hoverEntered.AddListener(a => { if (!sock.filled) Play(Sfx.SocketHover, sock.transform.position); });
            }
        }

        static bool BySocket(BaseInteractionEventArgs a) { return a.interactorObject is XRSocketInteractor; }

        void OnGrab(XRGrabInteractable g, SelectEnterEventArgs a)
        {
            if (BySocket(a)) return;                      // snapping into the stand has its own sound
            Play(Sfx.Grab, g.transform.position);
        }

        void OnRelease(XRGrabInteractable g, SelectExitEventArgs a)
        {
            if (BySocket(a) || a.isCanceled) return;
            var p = g.GetComponent<FossilPiece>();
            if (p != null && p.stage == FossilPiece.Stage.Placed) return;
            Play(Sfx.Release, g.transform.position);
        }

        /// <summary>Plays a sound at a world position. <paramref name="overrideClip"/> (if set) replaces the library clip.</summary>
        public static void Play(Sfx id, Vector3 position, float volumeScale = 1f, float pitchScale = 1f, AudioClip overrideClip = null)
        {
            var self = Instance;
            if (self == null)
            {
                if (overrideClip != null) AudioSource.PlayClipAtPoint(overrideClip, position, volumeScale);
                return;
            }
            self.PlayInternal(id, position, volumeScale, pitchScale, overrideClip);
        }

        void PlayInternal(Sfx id, Vector3 position, float volumeScale, float pitchScale, AudioClip overrideClip)
        {
            Entry e = byId[(int)id];
            float now = Time.unscaledTime;
            if (e != null)
            {
                if (now - e.lastTime < e.minInterval) return;
                e.lastTime = now;
            }

            AudioClip clip = overrideClip;
            if (clip == null && e != null && e.clips != null && e.clips.Length > 0)
            {
                int i = UnityEngine.Random.Range(0, e.clips.Length);
                if (e.clips.Length > 1 && i == e.lastIndex) i = (i + 1) % e.clips.Length;   // avoid back-to-back repeats
                e.lastIndex = i;
                clip = e.clips[i];
            }
            if (clip == null) return;

            AudioSource s = pool[next];
            for (int k = 0; k < pool.Length && pool[next].isPlaying; k++) { next = (next + 1) % pool.Length; s = pool[next]; }
            next = (next + 1) % pool.Length;

            float vol = (e != null ? e.volume : 1f) * volumeScale;
            float jitter = e != null ? e.pitchJitter : 0f;
            s.transform.position = position;
            s.spatialBlend = e != null ? e.spatial : 1f;
            s.pitch = (e != null ? e.pitch : 1f) * pitchScale * (1f + UnityEngine.Random.Range(-jitter, jitter));
            s.clip = clip;
            s.volume = Mathf.Clamp01(vol);
            s.Play();
        }
    }

    /// <summary>Knock / thud when a loose bone or tool hits something hard enough.</summary>
    public class ImpactSfx : MonoBehaviour
    {
        public Sfx sound = Sfx.ToolDrop;
        public float minSpeed = 0.35f;
        public float fullSpeed = 2.5f;
        public float cooldown = 0.12f;

        Rigidbody body;
        float last = -99f;

        void Awake() { body = GetComponent<Rigidbody>(); }

        void OnCollisionEnter(Collision c)
        {
            if (body != null && body.isKinematic) return;
            float v = c.relativeVelocity.magnitude;
            if (v < minSpeed || Time.time - last < cooldown) return;
            last = Time.time;
            float k = Mathf.InverseLerp(minSpeed, fullSpeed, v);
            Vector3 p = c.contactCount > 0 ? c.GetContact(0).point : transform.position;
            ExcavationSfx.Play(sound, p, Mathf.Lerp(0.15f, 1f, k), Mathf.Lerp(1.06f, 0.94f, k));
        }
    }
}
