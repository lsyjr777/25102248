using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Dino.Excavation
{
    /// <summary>
    /// Play-mode showcase: drives the real hammer and brush (their own trigger logic does the work)
    /// to dig out one fossil, then carries it to its slot on the display stand.
    /// Add it to any GameObject while playing; nothing here is needed for the real game.
    /// </summary>
    public class ExcavationAutoDemo : MonoBehaviour
    {
        public string fossilName = "Fossil_Ribs";
        public float pace = 1f;

        Camera cam;
        Rigidbody hammer, brush;
        Vector3 hammerHeadOffset, brushTipOffset;

        public string status { get; private set; }

        void Start() { StartCoroutine(Run()); }

        IEnumerator Run()
        {
            FossilPiece fossil = null;
            foreach (var f in FindObjectsByType<FossilPiece>()) if (f.name == fossilName) fossil = f;
            if (fossil == null) { status = "no fossil"; yield break; }

            hammer = Prep("Prop_Hammer", "HeadTrigger", out hammerHeadOffset);
            brush = Prep("Prop_Brush", "BristleTrigger", out brushTipOffset);

            var camGo = new GameObject("DemoCam");
            cam = camGo.AddComponent<Camera>();
            cam.depth = 50; cam.fieldOfView = 55f; cam.nearClipPlane = 0.02f;
            Vector3 fc = fossil.transform.position; fc.y = 0.84f;
            cam.transform.position = fc + new Vector3(0.05f, 0.55f, 0.62f);
            cam.transform.LookAt(fc);

            // ---- 1. hammer: break every matrix tile over the fossil
            status = "hammer";
            Vector3 hammerHome = hammer.position;
            yield return Move(hammer, HeadTarget(fc + Vector3.up * 0.35f), 0.6f);
            while (fossil.rocks.Count > 0)
            {
                RockChunk tile = fossil.rocks[0];
                if (tile == null) { fossil.rocks.RemoveAt(0); continue; }
                Vector3 top = tile.GetComponent<Renderer>().bounds.center;
                top.y = tile.GetComponent<Renderer>().bounds.max.y;
                for (int swing = 0; swing < 4 && tile != null; swing++)
                {
                    yield return Move(hammer, HeadTarget(top + Vector3.up * 0.30f), 0.35f);
                    yield return Wait(0.12f);
                    yield return Move(hammer, HeadTarget(top + Vector3.up * 0.06f), 0.09f);  // the blow
                    yield return Wait(0.18f);
                }
            }
            yield return Move(hammer, HeadTarget(fc + new Vector3(-0.45f, 0.35f, 0.2f)), 0.5f);
            yield return Move(hammer, hammerHome, 0.6f);

            // ---- 2. brush: sweep the sand mounds away
            status = "brush";
            Vector3 brushHome = brush.position;
            yield return Move(brush, TipTarget(fc + Vector3.up * 0.15f), 0.6f);
            while (fossil.dirt.Count > 0)
            {
                DirtPatch d = Nearest(fossil.dirt, brush.position + brushTipOffset);
                if (d == null) { fossil.dirt.RemoveAll(x => x == null); continue; }
                Vector3 p = d.transform.position; p.y = 0.815f;
                yield return Move(brush, TipTarget(p + new Vector3(-0.07f, 0.01f, 0f)), 0.18f);
                for (int s = 0; s < 10 && d != null; s++)
                {
                    float dz = Random.Range(-0.03f, 0.03f);
                    yield return Move(brush, TipTarget(p + new Vector3(0.08f, 0f, dz)), 0.22f);
                    if (d == null) break;
                    yield return Move(brush, TipTarget(p + new Vector3(-0.08f, 0f, dz)), 0.22f);
                }
            }
            yield return Move(brush, TipTarget(fc + new Vector3(0.4f, 0.3f, 0.2f)), 0.4f);
            yield return Move(brush, brushHome, 0.6f);

            // ---- 3. the bone pops out (FossilPiece does that); admire it, then display it
            status = "revealed";
            yield return Wait(2.0f);

            FossilSocket slot = null;
            foreach (var s in FindObjectsByType<FossilSocket>()) if (s.accepts == fossil.id) slot = s;
            if (slot != null)
            {
                status = "display";
                var body = fossil.GetComponent<Rigidbody>();
                body.isKinematic = true; body.useGravity = false;
                Transform attach = slot.attachTransform != null ? slot.attachTransform : slot.transform;

                Vector3 c0 = cam.transform.position; Quaternion r0 = cam.transform.rotation;
                Vector3 c1 = attach.position + new Vector3(0.6f, 0.35f, 1.9f);
                Quaternion r1 = Quaternion.LookRotation(attach.position + Vector3.down * 0.1f - c1);
                Vector3 b0 = fossil.transform.position;
                Vector3 lift = b0 + Vector3.up * 0.45f;
                for (float t = 0f; t < 1f; t += Time.deltaTime / (2.4f * pace))
                {
                    float e = Mathf.SmoothStep(0f, 1f, t);
                    cam.transform.SetPositionAndRotation(Vector3.Lerp(c0, c1, e), Quaternion.Slerp(r0, r1, e));
                    Vector3 a = Vector3.Lerp(b0, lift, Mathf.Clamp01(t * 3f));
                    fossil.transform.position = Vector3.Lerp(a, attach.position + Vector3.up * 0.15f, Mathf.SmoothStep(0f, 1f, (t - 0.2f) / 0.8f));
                    yield return null;
                }
                if (slot.ghost != null) slot.ghost.SetActive(false);
                fossil.OnPlacedInSocket(attach);
                yield return Wait(2.5f);
            }
            status = "done";
        }

        // ---------------------------------------------------------------- helpers

        Rigidbody Prep(string toolName, string triggerName, out Vector3 tipOffset)
        {
            var go = GameObject.Find(toolName);
            var tether = go.GetComponent<ToolTether>(); if (tether != null) tether.enabled = false;
            var rb = go.GetComponent<Rigidbody>();
            rb.isKinematic = true; rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var trig = go.transform.Find(triggerName).GetComponent<Collider>();
            tipOffset = trig.bounds.center - go.transform.position;
            return rb;
        }

        Vector3 HeadTarget(Vector3 headPos) { return headPos - hammerHeadOffset; }
        Vector3 TipTarget(Vector3 tipPos) { return tipPos - brushTipOffset; }

        IEnumerator Move(Rigidbody rb, Vector3 to, float seconds)
        {
            Vector3 from = rb.position;
            float dur = Mathf.Max(0.02f, seconds * pace);
            for (float t = 0f; t < 1f; )
            {
                yield return new WaitForFixedUpdate();
                t += Time.fixedDeltaTime / dur;
                rb.MovePosition(Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t))));
            }
        }

        IEnumerator Wait(float s) { yield return new WaitForSeconds(s * pace); }

        static DirtPatch Nearest(List<DirtPatch> list, Vector3 p)
        {
            DirtPatch best = null; float bd = float.MaxValue;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) continue;
                float d = (list[i].transform.position - p).sqrMagnitude;
                if (d < bd) { bd = d; best = list[i]; }
            }
            return best;
        }
    }
}
