using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Dino.Excavation
{
    /// <summary>Returns a dropped hammer or brush to its rest spot so it can never be lost.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ToolTether : MonoBehaviour
    {
        public float maxDistance = 3.5f;
        public float minHeight = -0.5f;
        public float idleReturnDelay = 20f;

        Vector3 homePos;
        Quaternion homeRot;
        Rigidbody body;
        XRGrabInteractable grab;
        float idleTimer;

        void Awake()
        {
            homePos = transform.position;
            homeRot = transform.rotation;
            body = GetComponent<Rigidbody>();
            grab = GetComponent<XRGrabInteractable>();
        }

        void Update()
        {
            bool held = grab != null && grab.isSelected;
            if (held) { idleTimer = 0f; return; }

            idleTimer += Time.deltaTime;
            bool lost = transform.position.y < minHeight
                     || Vector3.Distance(transform.position, homePos) > maxDistance
                     || idleTimer > idleReturnDelay;

            if (lost) ReturnHome();
        }

        public void ReturnHome()
        {
            idleTimer = 0f;
            if ((transform.position - homePos).sqrMagnitude > 0.0025f)
            {
                ExcavationSfx.Play(Sfx.ToolReturn, transform.position, 0.8f);
                ExcavationSfx.Play(Sfx.ToolReturn, homePos, 1f, 1.25f);
            }
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            transform.SetPositionAndRotation(homePos, homeRot);
        }
    }
}
