using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Dino.Excavation
{
    /// <summary>
    /// One buried fossil group. Progresses 바위 제거 -> 흙 세척 -> 집을 수 있음 -> 전시대 고정.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class FossilPiece : MonoBehaviour
    {
        public enum Stage { Rock, Dirt, Loose, Placed }

        [Header("Identity")]
        public FossilId id;
        public string displayName = "";

        [Header("Covering")]
        public List<RockChunk> rocks = new List<RockChunk>();
        public List<DirtPatch> dirt = new List<DirtPatch>();

        [Header("Feedback")]
        public ParticleSystem revealFx;
        [Header("Release")]
        [Tooltip("흙을 다 털어낸 순간, 뼈 바닥이 이 높이(월드 Y)보다 아래면 위로 띄워 모래와 겹치지 않게 합니다.")]
        public float restSurfaceY = 0.80f;

        public AudioClip revealClip;

        public Stage stage { get; private set; }
        public bool canBrush { get { return rocks.Count == 0; } }

        XRGrabInteractable grab;
        Rigidbody body;
        ExcavationManager mgr;

        void Awake()
        {
            stage = Stage.Rock;
            body = GetComponent<Rigidbody>();
            grab = GetComponent<XRGrabInteractable>();
            body.isKinematic = true;
            body.useGravity = false;
            if (grab != null) grab.enabled = false;
        }

        void Start()
        {
            mgr = FindFirstObjectByType<ExcavationManager>();
            if (mgr != null) mgr.Register(this);

            for (int i = 0; i < rocks.Count; i++) if (rocks[i] != null) rocks[i].owner = this;
            for (int i = 0; i < dirt.Count; i++) if (dirt[i] != null) dirt[i].owner = this;
            Refresh();
        }

        public void NotifyRockCleared(RockChunk r) { rocks.Remove(r); Refresh(); }
        public void NotifyDirtCleared(DirtPatch d) { dirt.Remove(d); Refresh(); }

        void Refresh()
        {
            rocks.RemoveAll(x => x == null);
            dirt.RemoveAll(x => x == null);
            if (stage == Stage.Placed) return;

            if (rocks.Count > 0) { stage = Stage.Rock; return; }
            if (dirt.Count > 0) { stage = Stage.Dirt; return; }
            if (stage == Stage.Loose) return;

            // fully exposed: pop it clear of the sand, then hand it to the player
            stage = Stage.Loose;
            LiftClearOfBed();
            if (grab != null) grab.enabled = true;
            body.isKinematic = false;
            body.useGravity = true;
            if (revealFx != null) revealFx.Play();
            if (revealClip != null) AudioSource.PlayClipAtPoint(revealClip, transform.position, 0.85f);
            if (mgr != null) mgr.OnFossilFreed(this);
        }

        /// <summary>Raise the piece so it rests on the bed instead of intersecting it.</summary>
        void LiftClearOfBed()
        {
            var r = GetComponent<Renderer>();
            if (r == null) return;
            float lift = restSurfaceY - r.bounds.min.y;
            if (lift > 0f) transform.position += Vector3.up * (lift + 0.015f);
        }

        /// <summary>Called by FossilSocket the moment the piece snaps into its slot.</summary>
        public void OnPlacedInSocket(Transform attach)
        {
            if (stage == Stage.Placed) return;
            stage = Stage.Placed;
            StartCoroutine(LockIn(attach));
        }

        IEnumerator LockIn(Transform attach)
        {
            yield return null;                       // let XRI finish its select pass
            if (grab != null) grab.enabled = false;
            body.isKinematic = true;
            body.useGravity = false;

            var cols = GetComponentsInChildren<Collider>();
            for (int i = 0; i < cols.Length; i++) cols[i].enabled = false;

            transform.SetParent(attach, true);
            Vector3 p0 = transform.localPosition;
            Quaternion r0 = transform.localRotation;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime * 7f;
                transform.localPosition = Vector3.Lerp(p0, Vector3.zero, t);
                transform.localRotation = Quaternion.Slerp(r0, Quaternion.identity, t);
                yield return null;
            }
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
            if (mgr != null) mgr.OnFossilPlaced(this);
        }
    }
}
