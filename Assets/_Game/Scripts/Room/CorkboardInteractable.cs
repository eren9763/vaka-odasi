using System;
using UnityEngine;
using VakaOdasi.Interaction;

namespace VakaOdasi.Room
{
    public sealed class CorkboardInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string interactableId = "office_corkboard";
        [SerializeField] private float maxInteractDistance = 3.0f;
        [SerializeField] private HighlightableSurface highlightable;

        public string InteractableId => interactableId;
        public string ActionPrompt => "Panoyu Yakından İncele";
        public float MaxInteractDistance => maxInteractDistance;
        public int FocusPriority => 2;
        public Transform FocusPoint => transform;
        public bool CanInteract => true;

        public event Action OnCorkboardFocusRequested;

        public void Configure(HighlightableSurface highlight)
        {
            highlightable = highlight;
        }

        private void Awake()
        {
            if (highlightable == null) highlightable = GetComponent<HighlightableSurface>();
        }

        public void SetHighlighted(bool highlighted)
        {
            if (highlightable != null) highlightable.SetHighlighted(highlighted);
        }

        public void Interact()
        {
            OnCorkboardFocusRequested?.Invoke();
        }
    }
}
