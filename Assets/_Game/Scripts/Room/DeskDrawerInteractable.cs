using System;
using UnityEngine;
using VakaOdasi.Interaction;

namespace VakaOdasi.Room
{
    public sealed class DeskDrawerInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string interactableId = "desk_drawer_01";
        [SerializeField] private Transform slidingTray;
        [SerializeField] private Vector3 openLocalOffset = new Vector3(0f, 0f, 0.42f);
        [SerializeField] private float slideSpeed = 5.5f;
        [SerializeField] private float maxInteractDistance = 2.5f;
        [SerializeField] private HighlightableSurface highlightable;

        private Vector3 closedLocalPos;
        private bool isOpen;

        public string InteractableId => interactableId;
        public string ActionPrompt => isOpen ? "Çekmeceyi Kapat" : "Çekmeceyi Aç";
        public float MaxInteractDistance => maxInteractDistance;
        public int FocusPriority => 2;
        public Transform FocusPoint => slidingTray != null ? slidingTray : transform;
        public bool CanInteract => true;
        public bool IsOpen => isOpen;

        public event Action<bool> OnDrawerToggled;

        public void Configure(Transform tray, Vector3 offset, HighlightableSurface highlight)
        {
            slidingTray = tray;
            openLocalOffset = offset;
            highlightable = highlight;
            if (slidingTray != null)
            {
                closedLocalPos = slidingTray.localPosition;
            }
        }

        private void Awake()
        {
            if (slidingTray == null) slidingTray = transform;
            closedLocalPos = slidingTray.localPosition;
            if (highlightable == null) highlightable = GetComponent<HighlightableSurface>();
        }

        private void Update()
        {
            if (slidingTray == null) return;
            Vector3 target = isOpen ? closedLocalPos + openLocalOffset : closedLocalPos;
            slidingTray.localPosition = Vector3.Lerp(slidingTray.localPosition, target, Time.deltaTime * slideSpeed);
        }

        public void SetHighlighted(bool highlighted)
        {
            if (highlightable != null)
            {
                highlightable.SetHighlighted(highlighted);
            }
        }

        public void Interact()
        {
            isOpen = !isOpen;
            OnDrawerToggled?.Invoke(isOpen);
        }
    }
}
