using System;
using UnityEngine;
using VakaOdasi.Audio;
using VakaOdasi.Core;
using VakaOdasi.Interaction;
using VakaOdasi.Player;

namespace VakaOdasi.Room
{
    public sealed class RoomExplorationController : MonoBehaviour
    {
        [SerializeField] private AppCompositionRoot compositionRoot;
        [SerializeField] private FirstPersonMotor playerMotor;
        [SerializeField] private RoomCameraDirector cameraDirector;
        [SerializeField] private InteractionScanner interactionScanner;
        [SerializeField] private RoomAudioController audioController;
        [SerializeField] private Transform documentHoldAnchor;
        [SerializeField] private InspectableDocument[] documents;
        [SerializeField] private DeskDrawerInteractable deskDrawer;
        [SerializeField] private CorkboardInteractable corkboard;
        [SerializeField] private OfficeTvInteractable officeTv;

        private InspectableDocument currentlyHeldDocument;
        private bool isInExplorationMode;

        public bool IsInExplorationMode => isInExplorationMode;
        public bool IsInspectingDocument => currentlyHeldDocument != null;
        public bool IsFocusingCorkboard => cameraDirector != null && cameraDirector.CurrentMode == CameraViewMode.CorkboardFocus;
        public OfficeTvInteractable OfficeTv => officeTv;
        public InteractionScanner InteractionScanner => interactionScanner;
        public RoomCameraDirector CameraDirector => cameraDirector;
        public FirstPersonMotor PlayerMotor => playerMotor;

        public event Action<InspectableDocument> OnDocumentInspectionOpened;
        public event Action OnDocumentInspectionClosed;
        public event Action OnCorkboardFocused;
        public event Action OnCorkboardExited;
        public event Action<OfficeTvInteractable> OnTvFullscreenOpened;
        public event Action<IInteractable> OnFocusTargetChanged;
        public event Action<CameraViewMode> OnCameraModeChanged;

        public void BindReferences(
            AppCompositionRoot root,
            FirstPersonMotor motor,
            RoomCameraDirector director,
            InteractionScanner scanner,
            RoomAudioController audio,
            Transform holdAnchor,
            InspectableDocument[] docs,
            DeskDrawerInteractable drawer,
            CorkboardInteractable board,
            OfficeTvInteractable tv)
        {
            compositionRoot = root;
            playerMotor = motor;
            cameraDirector = director;
            interactionScanner = scanner;
            audioController = audio;
            documentHoldAnchor = holdAnchor;
            documents = docs;
            deskDrawer = drawer;
            corkboard = board;
            officeTv = tv;
        }

        private void Start()
        {
            if (compositionRoot == null) compositionRoot = FindFirstObjectByType<AppCompositionRoot>();
            if (compositionRoot != null) compositionRoot.InitializeIfNeeded();

            if (interactionScanner != null)
            {
                if (cameraDirector != null && cameraDirector.MainCamera != null)
                {
                    interactionScanner.ConfigureCamera(cameraDirector.MainCamera);
                }
                interactionScanner.OnTargetChanged += HandleTargetChanged;
                interactionScanner.IsScanningEnabled = false;
            }

            if (cameraDirector != null)
            {
                cameraDirector.OnModeChanged += HandleCameraModeChanged;
            }

            if (documents != null)
            {
                for (int i = 0; i < documents.Length; i++)
                {
                    if (documents[i] != null)
                    {
                        documents[i].OnInspectRequested += HandleDocumentInspectRequested;
                    }
                }
            }

            if (deskDrawer != null)
            {
                deskDrawer.OnDrawerToggled += _ => audioController?.PlayDrawerSound();
            }

            if (corkboard != null)
            {
                corkboard.OnCorkboardFocusRequested += EnterCorkboardFocus;
            }

            if (officeTv != null)
            {
                officeTv.OnPowerChanged += _ => audioController?.PlayTvSwitchSound();
                officeTv.OnOpenFullscreenRequested += () => OpenTvFullscreen();
            }
        }

        private void OnDestroy()
        {
            if (interactionScanner != null) interactionScanner.OnTargetChanged -= HandleTargetChanged;
            if (cameraDirector != null) cameraDirector.OnModeChanged -= HandleCameraModeChanged;

            if (documents != null)
            {
                for (int i = 0; i < documents.Length; i++)
                {
                    if (documents[i] != null) documents[i].OnInspectRequested -= HandleDocumentInspectRequested;
                }
            }

            if (corkboard != null) corkboard.OnCorkboardFocusRequested -= EnterCorkboardFocus;
        }

        public void EnterExploration()
        {
            isInExplorationMode = true;
            cameraDirector?.EnterExploration();
        }

        public void SkipIntroTransition()
        {
            cameraDirector?.SkipTransition();
        }

        public void ExitToMainMenu()
        {
            ReleaseHeldDocument();
            isInExplorationMode = false;
            if (playerMotor != null) playerMotor.IsControlLocked = true;
            if (interactionScanner != null) interactionScanner.IsScanningEnabled = false;
            cameraDirector?.SnapToMenu();
        }

        public void SetExplorationControlsLocked(bool locked)
        {
            if (!isInExplorationMode) return;
            if (playerMotor != null) playerMotor.IsControlLocked = locked;
            if (interactionScanner != null) interactionScanner.IsScanningEnabled = !locked;
        }

        public void TriggerFocusedInteraction()
        {
            if (!isInExplorationMode || IsInspectingDocument) return;
            interactionScanner?.TriggerInteract();
        }

        private void HandleCameraModeChanged(CameraViewMode mode)
        {
            bool activeFreeRoam = mode == CameraViewMode.FirstPersonExploration && !IsInspectingDocument;
            if (playerMotor != null) playerMotor.IsControlLocked = !activeFreeRoam;
            if (interactionScanner != null) interactionScanner.IsScanningEnabled = activeFreeRoam;
            OnCameraModeChanged?.Invoke(mode);
        }

        private void HandleTargetChanged(IInteractable target)
        {
            OnFocusTargetChanged?.Invoke(target);
        }

        private void HandleDocumentInspectRequested(InspectableDocument doc)
        {
            if (doc == null || compositionRoot == null) return;
            if (!compositionRoot.Services.EvidenceService.TryPickUp(doc.InteractableId))
            {
                return;
            }

            currentlyHeldDocument = doc;
            doc.MoveToHoldAnchor(documentHoldAnchor);
            audioController?.PlayPaperSound();
            SetExplorationControlsLocked(true);
            OnDocumentInspectionOpened?.Invoke(doc);
        }

        public void ReleaseHeldDocument()
        {
            if (currentlyHeldDocument == null) return;

            InspectableDocument doc = currentlyHeldDocument;
            currentlyHeldDocument = null;
            doc.ReturnToHome();
            compositionRoot?.Services?.EvidenceService?.TryRelease(doc.InteractableId);
            audioController?.PlayPaperSound();
            OnDocumentInspectionClosed?.Invoke();

            if (isInExplorationMode && cameraDirector != null && cameraDirector.CurrentMode == CameraViewMode.FirstPersonExploration)
            {
                SetExplorationControlsLocked(false);
            }
        }

        public void EnterCorkboardFocus()
        {
            if (!isInExplorationMode) return;
            SetExplorationControlsLocked(true);
            cameraDirector?.FocusCorkboard();
            OnCorkboardFocused?.Invoke();
        }

        public void ExitCorkboardFocus()
        {
            if (!IsFocusingCorkboard) return;
            cameraDirector?.ReturnToFirstPerson();
            OnCorkboardExited?.Invoke();
        }

        public void OpenTvFullscreen()
        {
            if (officeTv == null) return;
            SetExplorationControlsLocked(true);
            OnTvFullscreenOpened?.Invoke(officeTv);
        }

        public void CloseTvFullscreen()
        {
            if (isInExplorationMode)
            {
                SetExplorationControlsLocked(false);
            }
        }
    }
}
