using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Dino.Excavation
{
    /// <summary>
    /// A slot on the display stand. Accepts exactly one fossil group, then locks it in place.
    /// </summary>
    public class FossilSocket : XRSocketInteractor
    {
        [Header("Fossil slot")]
        public FossilId accepts;

        [Tooltip("Translucent preview of the bone that belongs here.")]
        public GameObject ghost;

        public bool filled { get; private set; }

        bool Matches(IXRInteractable interactable)
        {
            if (filled || interactable == null || interactable.transform == null) return false;
            FossilPiece p = interactable.transform.GetComponentInParent<FossilPiece>();
            return p != null && p.id == accepts && p.stage != FossilPiece.Stage.Placed;
        }

        public override bool CanHover(IXRHoverInteractable interactable)
        {
            return base.CanHover(interactable) && Matches(interactable);
        }

        public override bool CanSelect(IXRSelectInteractable interactable)
        {
            return base.CanSelect(interactable) && Matches(interactable);
        }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            if (args.interactableObject == null || args.interactableObject.transform == null) return;

            FossilPiece p = args.interactableObject.transform.GetComponentInParent<FossilPiece>();
            if (p == null || p.id != accepts) return;

            filled = true;
            if (ghost != null) ghost.SetActive(false);
            p.OnPlacedInSocket(attachTransform != null ? attachTransform : transform);
        }
    }
}
