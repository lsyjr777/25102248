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
    [DefaultExecutionOrder(200)]   // after XRI has set the carry velocity, so the wall guard has the last word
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

        [Header("Carrying")]
        [Tooltip("들고 있는 동안에도 물리 충돌을 해서 벽·전시대·작업대를 뚫고 지나가지 않습니다.")]
        public bool solidWhileHeld = true;
        [Tooltip("손이 뼈에서 이 거리(m) 이상 멀어지면(예: 벽 너머로 손을 넣음) 뼈를 놓칩니다.")]
        public float breakDistance = 0.45f;
        [Tooltip("뼈가 절대 벗어날 수 없는 방 안쪽 공간 (벽 안쪽 면 기준).")]
        public Bounds roomInterior = new Bounds(new Vector3(0f, 1.7f, 0f), new Vector3(8.38f, 3.38f, 8.38f));

        [Header("Damage")]
        [Tooltip("표면에 남는 금 자국 최대 개수 (점수 감점은 계속 누적).")]
        public int maxCrackMarks = 4;

        public Stage stage { get; private set; }
        public bool canBrush { get { return rocks.Count == 0; } }
        public int cracks { get; private set; }

        XRGrabInteractable grab;
        Rigidbody body;
        ExcavationManager mgr;
        int crackMarks;
        static Material crackMat;

        void Awake()
        {
            stage = Stage.Rock;
            body = GetComponent<Rigidbody>();
            grab = GetComponent<XRGrabInteractable>();
            body.isKinematic = true;
            body.useGravity = false;
            if (grab != null)
            {
                grab.enabled = false;
                // Instantaneous grabs ignore physics, so a carried bone would pass straight through walls.
                if (solidWhileHeld) grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            }
        }

        void OnEnable()
        {
            // don't let the bone shove against (or get stuck on) the player's own body capsule while carried
            if (!solidWhileHeld) return;
            var mine = GetComponentsInChildren<Collider>();
            foreach (var cc in FindObjectsByType<CharacterController>())
                for (int i = 0; i < mine.Length; i++) Physics.IgnoreCollision(mine[i], cc, true);
        }

        public bool IsHeld { get { return grab != null && grab.isSelected; } }

        void FixedUpdate()
        {
            if (stage != Stage.Loose || body == null || body.isKinematic) return;
            SettleAfterGuardDrop();
            KeepInsideRoom();
            if (IsHeld && calmSteps == 0) DropIfHandTooFar();
        }

        /// <summary>Hard guarantee: no matter how hard the hand pulls, the bone never leaves the room.</summary>
        void KeepInsideRoom()
        {
            var col = GetComponent<Collider>();
            if (col == null) return;
            Bounds b = col.bounds;
            Vector3 push = Vector3.zero;
            if (b.min.x < roomInterior.min.x) push.x = roomInterior.min.x - b.min.x; else if (b.max.x > roomInterior.max.x) push.x = roomInterior.max.x - b.max.x;
            if (b.min.y < roomInterior.min.y) push.y = roomInterior.min.y - b.min.y; else if (b.max.y > roomInterior.max.y) push.y = roomInterior.max.y - b.max.y;
            if (b.min.z < roomInterior.min.z) push.z = roomInterior.min.z - b.min.z; else if (b.max.z > roomInterior.max.z) push.z = roomInterior.max.z - b.max.z;
            if (push != Vector3.zero)
            {
                body.position += push;
                transform.position += push;
                b.center += push;
            }

            // predictive: never let this step's velocity carry it past a wall (no visible poke-through)
            float dt = Time.fixedDeltaTime;
            Vector3 v = body.linearVelocity;
            v.x = Mathf.Clamp(v.x, (roomInterior.min.x - b.min.x) / dt, (roomInterior.max.x - b.max.x) / dt);
            v.y = Mathf.Min(v.y, (roomInterior.max.y - b.max.y) / dt);
            v.z = Mathf.Clamp(v.z, (roomInterior.min.z - b.min.z) / dt, (roomInterior.max.z - b.max.z) / dt);
            body.linearVelocity = v;
        }

        /// <summary>If the hand ends up far from the bone (e.g. reached through a wall), let go so they don't fight.</summary>
        void DropIfHandTooFar()
        {
            var interactor = grab.firstInteractorSelecting;
            if (interactor == null || interactor is UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor) return;
            Transform hand = interactor.GetAttachTransform(grab);
            Transform held = grab.GetAttachTransform(interactor);
            if (hand == null || held == null) return;
            if ((hand.position - held.position).sqrMagnitude < breakDistance * breakDistance) return;

            // just drop it where it is — no throw, no spring back off the wall.
            // XRI applies the throw a step later, so keep it off (and the bone still) for a few physics steps.
            if (calmSteps == 0) throwWas = grab.throwOnDetach;
            grab.throwOnDetach = false;
            calmSteps = 4;
            if (grab.interactionManager != null) grab.interactionManager.SelectExit(interactor, grab);
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        int calmSteps;
        bool throwWas = true;

        void SettleAfterGuardDrop()
        {
            if (calmSteps <= 0) return;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            if (--calmSteps == 0) grab.throwOnDetach = throwWas;
        }

        /// <summary>A hammer blow landed on the bone itself: it cracks (cosmetic mark + penalty).</summary>
        public void Crack(Vector3 point, Vector3 normal)
        {
            if (stage == Stage.Placed) return;
            cracks++;
            ExcavationSfx.Play(Sfx.BoneCrack, point);
            if (DustFx.Instance != null) DustFx.Instance.Burst(point, 0.4f, false);
            if (crackMarks < maxCrackMarks) { crackMarks++; AddCrackMark(point, normal); }
            StartCoroutine(Flinch());
            if (mgr != null) mgr.OnFossilCracked(this);
        }

        IEnumerator Flinch()
        {
            var rs = GetComponentsInChildren<MeshRenderer>();
            var mpb = new MaterialPropertyBlock();
            int id = Shader.PropertyToID("_BaseColor");
            Color hurt = new Color(0.85f, 0.35f, 0.25f);
            Color baseC = rs.Length > 0 && rs[0].sharedMaterial != null && rs[0].sharedMaterial.HasProperty(id) ? rs[0].sharedMaterial.GetColor(id) : Color.white;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
            {
                Color c = Color.Lerp(hurt, baseC, t * t);
                foreach (var r in rs) { if (r == null || r.gameObject.name == "Crack") continue; r.GetPropertyBlock(mpb); mpb.SetColor(id, c); r.SetPropertyBlock(mpb); }
                yield return null;
            }
            foreach (var r in rs) if (r != null && r.gameObject.name != "Crack") r.SetPropertyBlock(null);
        }

        /// <summary>Thin, branching dark crack lines laid onto the bone's surface around the impact.</summary>
        void AddCrackMark(Vector3 point, Vector3 normal)
        {
            var col = GetComponent<Collider>();
            if (crackMat == null)
            {
                var src = GetComponentInChildren<MeshRenderer>();
                if (src == null) return;
                crackMat = new Material(src.sharedMaterial) { name = "BoneCrack (runtime)" };
                if (crackMat.HasProperty("_BaseColor")) crackMat.SetColor("_BaseColor", new Color(0.16f, 0.1f, 0.06f));
                if (crackMat.HasProperty("_Smoothness")) crackMat.SetFloat("_Smoothness", 0f);
            }

            normal = normal.sqrMagnitude > 1e-6f ? normal.normalized : Vector3.up;
            Vector3 t1 = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 t2 = Vector3.Cross(normal, t1);

            var verts = new List<Vector3>(); var tris = new List<int>();
            int branches = Random.Range(3, 5);
            for (int b = 0; b < branches; b++)
            {
                float ang = b * Mathf.PI * 2f / branches + Random.Range(-0.4f, 0.4f);
                Vector3 p = point;
                float width = 0.0035f;
                int segs = Random.Range(4, 7);
                for (int s = 0; s < segs; s++)
                {
                    ang += Random.Range(-0.6f, 0.6f);
                    Vector3 dir = t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang);
                    Vector3 q = p + dir * Random.Range(0.008f, 0.016f);
                    q = OnSurface(col, q, normal);
                    Vector3 side = Vector3.Cross(normal, (q - p).normalized) * width * 0.5f;
                    float w2 = width * 0.75f;
                    Vector3 side2 = Vector3.Cross(normal, (q - p).normalized) * w2 * 0.5f;
                    int o = verts.Count;
                    Vector3 lift = normal * 0.0015f;
                    verts.Add(p - side + lift); verts.Add(p + side + lift); verts.Add(q + side2 + lift); verts.Add(q - side2 + lift);
                    tris.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3, o + 2, o + 1, o, o + 3, o + 2, o });   // double-sided
                    p = q; width = w2;
                    if (width < 0.0008f) break;
                }
            }

            var go = new GameObject("Crack");
            go.transform.SetParent(transform, false);
            var m = new Mesh { name = "Crack" };
            for (int i = 0; i < verts.Count; i++) verts[i] = transform.InverseTransformPoint(verts[i]);
            m.SetVertices(verts); m.SetTriangles(tris, 0); m.RecalculateNormals(); m.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>().sharedMaterial = crackMat;
        }

        static Vector3 OnSurface(Collider col, Vector3 p, Vector3 normal)
        {
            if (col == null) return p;
            if (col.Raycast(new Ray(p + normal * 0.03f, -normal), out RaycastHit hit, 0.08f)) return hit.point;
            return p;
        }

        void Start()
        {
            mgr = FindAnyObjectByType<ExcavationManager>();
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
            ExcavationSfx.Play(Sfx.Reveal, transform.position, 1f, 1f, revealClip);
            if (mgr != null) mgr.OnFossilFreed(this);
        }

        /// <summary>Raise the piece so it rests on the bed instead of intersecting it.</summary>
        void LiftClearOfBed()
        {
            var rs = GetComponentsInChildren<MeshRenderer>();
            if (rs.Length == 0) return;
            float minY = float.MaxValue;
            for (int i = 0; i < rs.Length; i++) minY = Mathf.Min(minY, rs[i].bounds.min.y);
            float lift = restSurfaceY - minY;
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
