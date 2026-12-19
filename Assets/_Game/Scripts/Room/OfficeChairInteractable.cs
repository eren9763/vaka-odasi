using System;
using UnityEngine;
using VakaOdasi.Interaction;

namespace VakaOdasi.Room
{
    public sealed class OfficeChairInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string chairId = "office_chair_01";
        [SerializeField] private string seatDisplayLabel = "Sandalye 1";
        [SerializeField] private Transform seatAnchor;
        [SerializeField] private Transform focusTargetAnchor;
        [SerializeField] private Transform standExitAnchor;
        [SerializeField] private float maxInteractDistance = 3.2f;
        [SerializeField] private HighlightableSurface highlightable;

        private bool isOccupiedByLocal;

        public string InteractableId => chairId;
        public string SeatDisplayLabel => seatDisplayLabel;
        public string ActionPrompt => isOccupiedByLocal ? "Ayağa Kalk" : $"Sandalyeye Otur ({seatDisplayLabel})";
        public float MaxInteractDistance => maxInteractDistance;
        public int FocusPriority => 2;
        public Transform FocusPoint => focusTargetAnchor != null ? focusTargetAnchor : (seatAnchor != null ? seatAnchor : transform);
        public bool CanInteract => !isOccupiedByLocal;
        public Transform SeatAnchor => seatAnchor != null ? seatAnchor : transform;
        public Vector3 StandExitWorldPosition => standExitAnchor != null ? standExitAnchor.position : (transform.position - transform.forward * 0.72f);

        public event Action<OfficeChairInteractable> OnSitRequested;

        public void Configure(string id, string label, Transform seat, Transform standExit, HighlightableSurface highlight, Transform focusAnchor = null)
        {
            chairId = id;
            seatDisplayLabel = label;
            seatAnchor = seat;
            standExitAnchor = standExit;
            highlightable = highlight;
            focusTargetAnchor = focusAnchor;
        }

        private void Awake()
        {
            if (highlightable == null) highlightable = GetComponent<HighlightableSurface>();
        }

        public void SetOccupiedByLocal(bool occupied)
        {
            isOccupiedByLocal = occupied;
            if (isOccupiedByLocal)
            {
                SetHighlighted(false);
            }
        }

        public void SetHighlighted(bool highlighted)
        {
            if (highlightable != null)
            {
                highlightable.SetHighlighted(highlighted && !isOccupiedByLocal);
            }
        }

        public void Interact()
        {
            if (!isOccupiedByLocal)
            {
                OnSitRequested?.Invoke(this);
            }
        }
    }
}
