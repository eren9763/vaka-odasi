using System;
using UnityEngine;
using VakaOdasi.Interaction;

namespace VakaOdasi.Room
{
    public sealed class InspectableDocument : MonoBehaviour, IInteractable
    {
        [SerializeField] private string documentId = "test_doc_a";
        [SerializeField] private string documentTitle = "TEST BELGESİ A";
        [SerializeField] private string documentNumber = "DOC-TEST-001";
        [SerializeField] private string labelCode = "A";
        [SerializeField] private float maxInteractDistance = 2.6f;
        [SerializeField] private int focusPriority = 3;
        [SerializeField] private HighlightableSurface highlightable;
        [SerializeField] private Renderer paperRenderer;

        private Vector3 homePosition;
        private Quaternion homeRotation;
        private Transform homeParent;
        private bool isPickedUp;
        private string remoteHolderNickname = string.Empty;
        private Texture2D generatedTexture;

        public string InteractableId => documentId;
        public string DocumentTitle => documentTitle;
        public string DocumentNumber => documentNumber;
        public string LabelCode => labelCode;
        public string RemoteHolderNickname => remoteHolderNickname;
        public bool IsHeldByRemotePlayer => !string.IsNullOrEmpty(remoteHolderNickname);
        public string ActionPrompt => isPickedUp
            ? "Belgeyi Bırak"
            : (IsHeldByRemotePlayer ? $"Bu belgeyi {remoteHolderNickname} inceliyor" : $"İncele: {documentTitle}");
        public float MaxInteractDistance => maxInteractDistance;
        public int FocusPriority => focusPriority;
        public Transform FocusPoint => transform;
        public bool CanInteract => !isPickedUp;
        public Texture2D DocumentTexture => generatedTexture;

        public event Action<InspectableDocument> OnInspectRequested;

        public void Configure(string id, string title, string number, string code, Renderer rendererRef, HighlightableSurface highlight)
        {
            documentId = id;
            documentTitle = title;
            documentNumber = number;
            labelCode = code;
            paperRenderer = rendererRef;
            highlightable = highlight;
        }

        private void Awake()
        {
            homeParent = transform.parent;
            homePosition = transform.localPosition;
            homeRotation = transform.localRotation;

            if (highlightable == null)
            {
                highlightable = GetComponent<HighlightableSurface>();
            }

            if (paperRenderer == null)
            {
                paperRenderer = GetComponentInChildren<Renderer>();
            }

            EnsureDocumentTexture();
        }

        public void EnsureDocumentTexture()
        {
            if (generatedTexture != null)
            {
                return;
            }

            generatedTexture = ProceduralRoomTextures.CreateTestDocumentTexture(labelCode, documentNumber);
            if (paperRenderer != null)
            {
                Material mat = paperRenderer.material;
                if (mat != null)
                {
                    mat.mainTexture = generatedTexture;
                }
            }
        }

        public void SetHighlighted(bool highlighted)
        {
            if (highlightable != null)
            {
                highlightable.SetHighlighted(highlighted && !isPickedUp);
            }
        }

        public void Interact()
        {
            if (!isPickedUp)
            {
                OnInspectRequested?.Invoke(this);
            }
        }

        public void MoveToHoldAnchor(Transform holdAnchor)
        {
            isPickedUp = true;
            SetHighlighted(false);

            if (holdAnchor != null)
            {
                transform.SetParent(holdAnchor, false);
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
            }
        }

        public void ReturnToHome()
        {
            isPickedUp = false;
            transform.SetParent(homeParent, false);
            transform.localPosition = homePosition;
            transform.localRotation = homeRotation;
            if (paperRenderer != null)
            {
                paperRenderer.enabled = string.IsNullOrEmpty(remoteHolderNickname);
            }
        }

        public void SetRemoteHolderState(string holderNickname)
        {
            remoteHolderNickname = holderNickname ?? string.Empty;
            if (!isPickedUp && paperRenderer != null)
            {
                // Başka bir oyuncu belgeyi eline aldığında masadaki fiziksel kopyası gizlenir (o oyuncunun elinde görünür),
                // ancak collider yerinde kalır ki tıklayan kişi "Bu belgeyi Deniz inceliyor" mesajını görsün.
                paperRenderer.enabled = string.IsNullOrEmpty(remoteHolderNickname);
            }
        }
    }
}
