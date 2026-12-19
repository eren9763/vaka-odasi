using System;
using UnityEngine;
using VakaOdasi.Audio;
using VakaOdasi.Core;
using VakaOdasi.Data;
using VakaOdasi.Interaction;
using VakaOdasi.Networking;
using VakaOdasi.Player;

namespace VakaOdasi.Room
{
    public sealed class RoomExplorationController : MonoBehaviour
    {
        [SerializeField] private AppCompositionRoot compositionRoot;
        [SerializeField] private VakaOdasiNetworkClient networkClient;
        [SerializeField] private RemoteNetworkPlayersPresenter remotePlayersPresenter;
        [SerializeField] private FirstPersonMotor playerMotor;
        [SerializeField] private RoomCameraDirector cameraDirector;
        [SerializeField] private InteractionScanner interactionScanner;
        [SerializeField] private RoomAudioController audioController;
        [SerializeField] private Transform documentHoldAnchor;
        [SerializeField] private InspectableDocument[] documents;
        [SerializeField] private OfficeChairInteractable[] officeChairs;
        [SerializeField] private DeskDrawerInteractable deskDrawer;
        [SerializeField] private CorkboardInteractable corkboard;
        [SerializeField] private OfficeTvInteractable officeTv;
        [SerializeField] private RemoteDetectiveTestActor remoteTestActor;

        private InspectableDocument currentlyHeldDocument;
        private OfficeChairInteractable currentlyOccupiedChair;
        private DetectiveHumanoidRig localPlayerBodyRig;
        private bool isInExplorationMode;
        private bool awaitingServerEvidenceAck;
        private float nextPoseSendTime;

        public bool IsInExplorationMode => isInExplorationMode;
        public bool IsInspectingDocument => currentlyHeldDocument != null;
        public bool IsFocusingCorkboard => cameraDirector != null && cameraDirector.CurrentMode == CameraViewMode.CorkboardFocus;
        public bool IsThirdPersonVerify => cameraDirector != null && cameraDirector.CurrentMode == CameraViewMode.ThirdPersonSelfVerify;
        public bool IsPlayerSeated => playerMotor != null && playerMotor.IsSeated;
        public OfficeTvInteractable OfficeTv => officeTv;
        public RemoteDetectiveTestActor RemoteTestActor => remoteTestActor;
        public InteractionScanner InteractionScanner => interactionScanner;
        public RoomCameraDirector CameraDirector => cameraDirector;
        public FirstPersonMotor PlayerMotor => playerMotor;
        public VakaOdasiNetworkClient NetworkClient => networkClient;

        public event Action<InspectableDocument> OnDocumentInspectionOpened;
        public event Action OnDocumentInspectionClosed;
        public event Action OnCorkboardFocused;
        public event Action OnCorkboardExited;
        public event Action<OfficeTvInteractable> OnTvFullscreenOpened;
        public event Action<IInteractable> OnFocusTargetChanged;
        public event Action<CameraViewMode> OnCameraModeChanged;
        public event Action<bool> OnPlayerSeatedChanged;
        public event Action<string> OnTransientRoomNotice;

        public void BindReferences(
            AppCompositionRoot root,
            FirstPersonMotor motor,
            RoomCameraDirector director,
            InteractionScanner scanner,
            RoomAudioController audio,
            Transform holdAnchor,
            InspectableDocument[] docs,
            OfficeChairInteractable[] chairs,
            DeskDrawerInteractable drawer,
            CorkboardInteractable board,
            OfficeTvInteractable tv,
            RemoteDetectiveTestActor testActor,
            VakaOdasiNetworkClient netClient = null,
            RemoteNetworkPlayersPresenter netPlayers = null)
        {
            compositionRoot = root;
            playerMotor = motor;
            cameraDirector = director;
            interactionScanner = scanner;
            audioController = audio;
            documentHoldAnchor = holdAnchor;
            documents = docs;
            officeChairs = chairs;
            deskDrawer = drawer;
            corkboard = board;
            officeTv = tv;
            remoteTestActor = testActor;
            networkClient = netClient;
            remotePlayersPresenter = netPlayers;
        }

        private void Start()
        {
            if (compositionRoot == null) compositionRoot = FindAnyObjectByType<AppCompositionRoot>();
            if (networkClient == null) networkClient = FindAnyObjectByType<VakaOdasiNetworkClient>();
            if (remotePlayersPresenter == null) remotePlayersPresenter = FindAnyObjectByType<RemoteNetworkPlayersPresenter>();

            if (compositionRoot != null)
            {
                compositionRoot.InitializeIfNeeded();
                compositionRoot.OnSettingsApplied += HandleSettingsApplied;
                compositionRoot.Services.AnnotationStore.OnLocalOperationRecorded += HandleLocalAnnotationOpRecorded;
            }

            if (networkClient != null)
            {
                networkClient.OnEvidenceAcquireResult += HandleNetworkEvidenceAcquireResult;
                networkClient.OnSessionExpired += HandleNetworkSessionExpired;
                networkClient.OnRoomSnapshotUpdated += HandleNetworkSnapshotForHeldState;
            }

            if (remotePlayersPresenter != null && networkClient != null && compositionRoot != null)
            {
                remotePlayersPresenter.Configure(networkClient, compositionRoot.Services.CharacterCatalog, documents, remoteTestActor);
            }

            BuildOrRefreshLocalPlayerBody();

            if (playerMotor != null)
            {
                playerMotor.OnSeatedStateChanged += HandleMotorSeatedChanged;
            }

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

            if (officeChairs != null)
            {
                for (int i = 0; i < officeChairs.Length; i++)
                {
                    if (officeChairs[i] != null)
                    {
                        officeChairs[i].OnSitRequested += HandleChairSitRequested;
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
                officeTv.OnOpenFullscreenRequested += OpenTvFullscreen;
            }
        }

        private void Update()
        {
            UpdateLocalBodyAnimation();
            BroadcastNetworkPoseIfActive();
        }

        private void OnDestroy()
        {
            if (compositionRoot != null)
            {
                compositionRoot.OnSettingsApplied -= HandleSettingsApplied;
                if (compositionRoot.Services != null && compositionRoot.Services.AnnotationStore != null)
                {
                    compositionRoot.Services.AnnotationStore.OnLocalOperationRecorded -= HandleLocalAnnotationOpRecorded;
                }
            }

            if (networkClient != null)
            {
                networkClient.OnEvidenceAcquireResult -= HandleNetworkEvidenceAcquireResult;
                networkClient.OnSessionExpired -= HandleNetworkSessionExpired;
                networkClient.OnRoomSnapshotUpdated -= HandleNetworkSnapshotForHeldState;
            }

            if (playerMotor != null) playerMotor.OnSeatedStateChanged -= HandleMotorSeatedChanged;
            if (interactionScanner != null) interactionScanner.OnTargetChanged -= HandleTargetChanged;
            if (cameraDirector != null) cameraDirector.OnModeChanged -= HandleCameraModeChanged;

            if (documents != null)
            {
                for (int i = 0; i < documents.Length; i++)
                {
                    if (documents[i] != null) documents[i].OnInspectRequested -= HandleDocumentInspectRequested;
                }
            }

            if (officeChairs != null)
            {
                for (int i = 0; i < officeChairs.Length; i++)
                {
                    if (officeChairs[i] != null) officeChairs[i].OnSitRequested -= HandleChairSitRequested;
                }
            }

            if (corkboard != null) corkboard.OnCorkboardFocusRequested -= EnterCorkboardFocus;
        }

        private void BroadcastNetworkPoseIfActive()
        {
            if (!isInExplorationMode || networkClient == null || !networkClient.IsInRoom || !networkClient.IsAuthenticated || playerMotor == null)
            {
                return;
            }

            if (Time.unscaledTime < nextPoseSendTime) return;
            nextPoseSendTime = Time.unscaledTime + 0.07f; // ~14 Hz

            int anim = (int)ComputeCurrentLocalAnimState();
            networkClient.SendLocalPose(
                playerMotor.transform.position,
                playerMotor.transform.eulerAngles.y,
                anim,
                playerMotor.IsSeated ? playerMotor.ActiveChairId : string.Empty);
        }

        private DetectiveAnimState ComputeCurrentLocalAnimState()
        {
            if (currentlyHeldDocument != null) return DetectiveAnimState.Read;
            if (playerMotor != null && playerMotor.IsSeated) return DetectiveAnimState.Seated;
            if (playerMotor != null && playerMotor.CurrentSpeedNormalized > 0.1f) return DetectiveAnimState.Walk;
            return DetectiveAnimState.Idle;
        }

        private void HandleSettingsApplied(UserSettingsData settings)
        {
            BuildOrRefreshLocalPlayerBody();
        }

        private void BuildOrRefreshLocalPlayerBody()
        {
            if (playerMotor == null || compositionRoot == null) return;
            string charId = compositionRoot.Services.SettingsStore.Current.SelectedCharacterId;
            if (networkClient != null && networkClient.IsInRoom && networkClient.LatestSnapshot != null)
            {
                for (int i = 0; i < networkClient.LatestSnapshot.members.Count; i++)
                {
                    if (networkClient.LatestSnapshot.members[i].memberId == networkClient.LocalMemberId)
                    {
                        charId = networkClient.LatestSnapshot.members[i].characterId;
                        break;
                    }
                }
            }

            DetectiveCharacterDefinition def = compositionRoot.Services.CharacterCatalog.GetById(charId);
            if (def == null) return;

            if (localPlayerBodyRig == null)
            {
                localPlayerBodyRig = DetectiveHumanoidRig.BuildCharacter(playerMotor.transform, def);
                localPlayerBodyRig.transform.localPosition = Vector3.zero;
                localPlayerBodyRig.transform.localRotation = Quaternion.identity;
            }
            else if (localPlayerBodyRig.CharacterId != def.CharacterId)
            {
                localPlayerBodyRig.RebuildWithDefinition(def);
            }

            bool showSelfBody = cameraDirector != null && cameraDirector.CurrentMode == CameraViewMode.ThirdPersonSelfVerify;
            localPlayerBodyRig.gameObject.SetActive(showSelfBody);
        }

        private void UpdateLocalBodyAnimation()
        {
            if (localPlayerBodyRig == null || !localPlayerBodyRig.gameObject.activeSelf || playerMotor == null)
            {
                return;
            }

            if (currentlyHeldDocument != null)
            {
                if (localPlayerBodyRig.CurrentState != DetectiveAnimState.Read &&
                    localPlayerBodyRig.CurrentState != DetectiveAnimState.Hold &&
                    localPlayerBodyRig.CurrentState != DetectiveAnimState.PickUp)
                {
                    localPlayerBodyRig.SetHeldDocument(currentlyHeldDocument.DocumentTitle, true);
                }
                return;
            }

            if (playerMotor.IsSeated)
            {
                if (localPlayerBodyRig.CurrentState != DetectiveAnimState.Seated)
                {
                    localPlayerBodyRig.SetAnimState(DetectiveAnimState.Seated);
                }
                return;
            }

            DetectiveAnimState desired = playerMotor.CurrentSpeedNormalized > 0.1f ? DetectiveAnimState.Walk : DetectiveAnimState.Idle;
            if (localPlayerBodyRig.CurrentState != desired &&
                localPlayerBodyRig.CurrentState != DetectiveAnimState.Release)
            {
                localPlayerBodyRig.SetAnimState(desired);
            }
        }

        public void ToggleThirdPersonSelfVerification()
        {
            if (!isInExplorationMode || cameraDirector == null || playerMotor == null) return;
            cameraDirector.ToggleThirdPersonSelfVerify(playerMotor.transform);
            if (localPlayerBodyRig != null)
            {
                bool active = cameraDirector.CurrentMode == CameraViewMode.ThirdPersonSelfVerify;
                localPlayerBodyRig.gameObject.SetActive(active);
                if (active && currentlyHeldDocument != null)
                {
                    localPlayerBodyRig.PlayPickUp(currentlyHeldDocument.DocumentTitle, DetectiveAnimState.Read);
                }
            }
        }

        private void HandleChairSitRequested(OfficeChairInteractable chair)
        {
            if (chair == null || playerMotor == null) return;

            if (currentlyOccupiedChair != null && currentlyOccupiedChair != chair)
            {
                currentlyOccupiedChair.SetOccupiedByLocal(false);
            }

            currentlyOccupiedChair = chair;
            currentlyOccupiedChair.SetOccupiedByLocal(true);

            Transform seat = chair.SeatAnchor;
            playerMotor.SitOnChair(chair.InteractableId, seat.position, seat.rotation, chair.StandExitWorldPosition);
        }

        public void StandUpFromChair()
        {
            playerMotor?.StandUp();
        }

        private void HandleMotorSeatedChanged(bool seated)
        {
            if (!seated && currentlyOccupiedChair != null)
            {
                currentlyOccupiedChair.SetOccupiedByLocal(false);
                currentlyOccupiedChair = null;
            }
            OnPlayerSeatedChanged?.Invoke(seated);
        }

        public void EnterExploration()
        {
            isInExplorationMode = true;
            BuildOrRefreshLocalPlayerBody();
            cameraDirector?.EnterExploration();
        }

        public void SkipIntroTransition()
        {
            cameraDirector?.SkipTransition();
        }

        public void ExitToMainMenu()
        {
            ReleaseHeldDocument();
            awaitingServerEvidenceAck = false;
            if (networkClient != null && networkClient.IsInRoom)
            {
                networkClient.RequestLeaveRoomIntentional();
            }
            remotePlayersPresenter?.ClearAllRemoteAvatars();

            if (playerMotor != null && playerMotor.IsSeated)
            {
                playerMotor.StandUp();
            }
            isInExplorationMode = false;
            if (playerMotor != null) playerMotor.IsControlLocked = true;
            if (interactionScanner != null) interactionScanner.IsScanningEnabled = false;
            if (localPlayerBodyRig != null) localPlayerBodyRig.gameObject.SetActive(false);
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
            if (!isInExplorationMode || IsInspectingDocument || awaitingServerEvidenceAck) return;
            interactionScanner?.TriggerInteract();
        }

        private void HandleCameraModeChanged(CameraViewMode mode)
        {
            bool activeFreeRoam = (mode == CameraViewMode.FirstPersonExploration || mode == CameraViewMode.ThirdPersonSelfVerify) && !IsInspectingDocument;
            if (playerMotor != null) playerMotor.IsControlLocked = !activeFreeRoam;
            if (interactionScanner != null) interactionScanner.IsScanningEnabled = mode == CameraViewMode.FirstPersonExploration && !IsInspectingDocument;

            if (localPlayerBodyRig != null)
            {
                localPlayerBodyRig.gameObject.SetActive(mode == CameraViewMode.ThirdPersonSelfVerify);
            }

            OnCameraModeChanged?.Invoke(mode);
        }

        private void HandleTargetChanged(IInteractable target)
        {
            OnFocusTargetChanged?.Invoke(target);
        }

        private void HandleDocumentInspectRequested(InspectableDocument doc)
        {
            if (doc == null || compositionRoot == null || currentlyHeldDocument != null || awaitingServerEvidenceAck) return;

            // AŞAMA 3 CANLI ODA MODU: Belge istemcide doğrudan açılmaz; önce sunucu atomik kilidi beklenir!
            if (networkClient != null && networkClient.IsInRoom)
            {
                if (!networkClient.IsAuthenticated)
                {
                    OnTransientRoomNotice?.Invoke("Sunucu bağlantısı bekleniyor...");
                    return;
                }

                if (networkClient.LatestSnapshot != null && networkClient.LatestSnapshot.phase == RoomLifecyclePhase.Expired)
                {
                    OnTransientRoomNotice?.Invoke("Dosya düştü. Yeni işlem yapılamaz.");
                    return;
                }

                awaitingServerEvidenceAck = true;
                Vector3 pos = playerMotor != null ? playerMotor.transform.position : Vector3.zero;
                networkClient.RequestAcquireEvidence(doc.InteractableId, pos, hasClearLineOfSight: true);
                return;
            }

            // Çevrim dışı yerel keşif modu
            if (!compositionRoot.Services.EvidenceService.TryPickUp(doc.InteractableId))
            {
                return;
            }

            OpenApprovedDocumentLocally(doc);
        }

        private void HandleNetworkEvidenceAcquireResult(AcquireEvidenceResultPayload res)
        {
            awaitingServerEvidenceAck = false;
            if (res == null) return;

            if (!res.success)
            {
                // Örn: "Bu belgeyi Deniz inceliyor"
                OnTransientRoomNotice?.Invoke(string.IsNullOrEmpty(res.message) ? "Belge şu anda alınamıyor." : res.message);
                return;
            }

            InspectableDocument doc = FindDocumentById(res.evidenceId);
            if (doc == null) return;

            compositionRoot.Services.EvidenceService.TryPickUp(doc.InteractableId);
            compositionRoot.Services.AnnotationStore.StartNewSession(networkClient.ActiveRoomSessionId, networkClient.LocalMemberId);
            compositionRoot.Services.AnnotationStore.ImportServerOperationHistory(
                networkClient.ActiveRoomSessionId,
                doc.InteractableId,
                res.annotationHistory);

            OpenApprovedDocumentLocally(doc);
        }

        private void OpenApprovedDocumentLocally(InspectableDocument doc)
        {
            currentlyHeldDocument = doc;
            doc.MoveToHoldAnchor(documentHoldAnchor);
            localPlayerBodyRig?.PlayPickUp(doc.DocumentTitle, DetectiveAnimState.Read);
            audioController?.PlayPaperSound();
            SetExplorationControlsLocked(true);
            OnDocumentInspectionOpened?.Invoke(doc);
        }

        private void HandleLocalAnnotationOpRecorded(string evidenceId, AnnotationOperationRecord op)
        {
            if (networkClient != null && networkClient.IsInRoom && networkClient.IsAuthenticated && currentlyHeldDocument != null &&
                currentlyHeldDocument.InteractableId == evidenceId)
            {
                networkClient.SubmitAnnotationOperation(evidenceId, op);
            }
        }

        private void HandleNetworkSnapshotForHeldState(RoomStateSnapshotDto snap)
        {
            if (snap == null || currentlyHeldDocument == null || networkClient == null) return;

            // Sunucu kopma toleransı (15s) dolduğu veya süre bittiği için belgeyi geri aldıysa istemcide de güvenli yerine bırak
            for (int i = 0; i < snap.evidenceLocks.Count; i++)
            {
                EvidenceLockStateDto lk = snap.evidenceLocks[i];
                if (lk.evidenceId == currentlyHeldDocument.InteractableId &&
                    lk.holderMemberId != networkClient.LocalMemberId)
                {
                    ForceCloseHeldDocumentWithoutNetworkSend();
                    break;
                }
            }
        }

        private void HandleNetworkSessionExpired(SessionExpiredPayload exp)
        {
            ForceCloseHeldDocumentWithoutNetworkSend();
            SetExplorationControlsLocked(true);
        }

        private void ForceCloseHeldDocumentWithoutNetworkSend()
        {
            if (currentlyHeldDocument == null) return;
            InspectableDocument doc = currentlyHeldDocument;
            currentlyHeldDocument = null;
            doc.ReturnToHome();
            localPlayerBodyRig?.PlayRelease();
            compositionRoot?.Services?.EvidenceService?.TryRelease(doc.InteractableId);
            OnDocumentInspectionClosed?.Invoke();
        }

        public void ReleaseHeldDocument()
        {
            if (currentlyHeldDocument == null) return;

            InspectableDocument doc = currentlyHeldDocument;
            currentlyHeldDocument = null;
            doc.ReturnToHome();
            localPlayerBodyRig?.PlayRelease();
            compositionRoot?.Services?.EvidenceService?.TryRelease(doc.InteractableId);
            if (networkClient != null && networkClient.IsInRoom)
            {
                networkClient.RequestReleaseEvidence(doc.InteractableId);
            }
            audioController?.PlayPaperSound();
            OnDocumentInspectionClosed?.Invoke();

            if (isInExplorationMode && cameraDirector != null &&
                (cameraDirector.CurrentMode == CameraViewMode.FirstPersonExploration || cameraDirector.CurrentMode == CameraViewMode.ThirdPersonSelfVerify))
            {
                SetExplorationControlsLocked(false);
            }
        }

        private InspectableDocument FindDocumentById(string id)
        {
            if (documents == null || string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < documents.Length; i++)
            {
                if (documents[i] != null && documents[i].InteractableId == id) return documents[i];
            }
            return null;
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
