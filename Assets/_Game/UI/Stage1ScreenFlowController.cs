using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VakaOdasi.Core;
using VakaOdasi.Data;
using VakaOdasi.Interaction;
using VakaOdasi.Networking;
using VakaOdasi.Player;
using VakaOdasi.Room;
using VakaOdasi.Services;

namespace VakaOdasi.UI
{
    public sealed class Stage1ScreenFlowController : MonoBehaviour
    {
        [SerializeField] private AppCompositionRoot compositionRoot;
        [SerializeField] private RoomExplorationController explorationController;
        [SerializeField] private CharacterPreviewRig characterPreviewRig;
        [SerializeField] private RectTransform safeAreaRoot;

        private VakaOdasiNetworkClient networkClient;
        private readonly Stack<GameObject> modalStack = new Stack<GameObject>();

        private GameObject mainMenuPanel;
        private GameObject profilePanel;
        private GameObject createRoomPanel;
        private GameObject joinCodePanel;
        private GameObject publicRoomsPanel;
        private GameObject lobbyPreviewPanel;
        private GameObject hudPanel;
        private GameObject corkboardOverlayPanel;
        private GameObject settingsPausePanel;
        private GameObject reconnectPreviewPanel;
        private GameObject timeUpPreviewPanel;
        private GameObject leaveConfirmPanel;
        private GameObject commDrawerPanel;
        private GameObject skipTransitionBar;
        private GameObject devPreviewPanel;

        private CharacterSelectionPanel characterSelectionPanel;
        private DocumentInspectorPanel documentInspectorPanel;
        private TvPlayerPanel tvPlayerPanel;

        private UiLabel mainTitleText;
        private UiLabel mainSubtitleText;
        private UiInput profileNicknameInput;
        private Image profilePortraitImage;
        private UiLabel profileCharNameText;
        private UiLabel profileFeedbackText;

        private UiInput createServerUrlInput;
        private UiInput createPasswordInput;
        private GameObject createPasswordGroup;
        private bool createRoomIsPrivate;
        private bool createPasswordVisible;
        private int createMaxPlayers = 6;
        private int createDurationSeconds = 7200; // Varsayılan 2 saat (7200 sn)
        private UiLabel createMaxPlayersText;
        private UiLabel createDurationText;
        private UiLabel createVisibilityText;
        private UiLabel createStatusText;

        private UiInput joinServerUrlInput;
        private UiInput joinCodeInput;
        private UiInput joinPasswordInput;
        private UiLabel joinStatusText;

        private UiInput publicServerUrlInput;
        private bool publicRoomsJoinableOnly;
        private bool publicRoomsShowDevSamples;
        private Transform publicRoomsListContent;
        private UiLabel publicRoomsEmptyText;
        private List<PublicRoomListingDto> livePublicRooms = new List<PublicRoomListingDto>();

        private bool isLobbyInLiveNetworkMode;
        private bool lobbyLocalReady;
        private bool lobbySimulateBusyAndUnready = true;
        private Transform lobbySeatsContainer;
        private UiLabel lobbyBadgeText;
        private UiLabel lobbyFeedbackText;
        private Button lobbyStartOrExploreBtn;

        private UiLabel hudClockLabel;
        private UiLabel hudTeamLabel;
        private GameObject hudSilentNoticeBar;
        private UiLabel hudSilentNoticeLabel;
        private float hudSilentNoticeHideAt;
        private Button hudInteractButton;
        private UiLabel hudInteractLabel;
        private Button hudStandUpButton;
        private Button hudMouseLockButton;
        private Button hudThirdPersonButton;
        private VirtualThumbstick thumbstick;
        private LookTouchPad lookPad;

        private UiLabel reconnectStatusLabel;
        private UiLabel expiredHeaderTitleLabel;
        private UiLabel expiredReasonLabel;

        private UiLabel settingsQualityValue;
        private Button settingsReturnMenuButton;
        private GameObject settingsTitlePauseBadge;

        private Action pendingActionAfterConnect;
        private bool isUiBuilt;
        private static bool IsDevFeaturesEnabled => Application.isEditor || Debug.isDebugBuild;

        public void BindReferences(AppCompositionRoot root, RoomExplorationController exploration, CharacterPreviewRig rig, RectTransform safeRoot)
        {
            compositionRoot = root;
            explorationController = exploration;
            characterPreviewRig = rig;
            safeAreaRoot = safeRoot;
        }

        private void Start()
        {
            if (compositionRoot == null) compositionRoot = FindAnyObjectByType<AppCompositionRoot>();
            if (explorationController == null) explorationController = FindAnyObjectByType<RoomExplorationController>();
            if (characterPreviewRig == null) characterPreviewRig = FindAnyObjectByType<CharacterPreviewRig>();
            networkClient = explorationController != null && explorationController.NetworkClient != null
                ? explorationController.NetworkClient
                : FindAnyObjectByType<VakaOdasiNetworkClient>();

            if (compositionRoot != null) compositionRoot.InitializeIfNeeded();
            BuildAllUiIfNeeded();
            BindExplorationEvents();
            BindNetworkEvents();
            ShowMainMenu();
        }

        private void OnDestroy()
        {
            UnbindExplorationEvents();
            UnbindNetworkEvents();
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    HandleBackAction();
                }

                if (kb.eKey.wasPressedThisFrame && explorationController != null && explorationController.IsInExplorationMode && modalStack.Count == 0)
                {
                    explorationController.TriggerFocusedInteraction();
                }

                if (kb.spaceKey.wasPressedThisFrame && explorationController != null && explorationController.CameraDirector != null && explorationController.CameraDirector.IsTransitioning)
                {
                    explorationController.SkipIntroTransition();
                }

                if (kb.lKey.wasPressedThisFrame && explorationController != null && explorationController.IsInExplorationMode && modalStack.Count == 0 && !explorationController.IsInspectingDocument)
                {
                    ToggleMouseLookLock();
                }

                if (kb.vKey.wasPressedThisFrame && explorationController != null && explorationController.IsInExplorationMode && modalStack.Count == 0 && !explorationController.IsInspectingDocument)
                {
                    ToggleThirdPersonView();
                }
            }

            UpdateLiveHudStatus();
        }

        private void UpdateLiveHudStatus()
        {
            if (hudSilentNoticeBar != null && hudSilentNoticeBar.activeSelf && Time.unscaledTime >= hudSilentNoticeHideAt)
            {
                hudSilentNoticeBar.SetActive(false);
            }

            if (hudPanel == null || !hudPanel.activeSelf) return;

            if (networkClient != null && networkClient.IsInRoom && networkClient.LatestSnapshot != null)
            {
                RoomStateSnapshotDto snap = networkClient.LatestSnapshot;
                if (snap.durationSeconds <= 0)
                {
                    hudClockLabel.text = "Serbest keşif";
                }
                else
                {
                    int rem = networkClient.DisplayRemainingSeconds;
                    int hrs = rem / 3600;
                    int mins = (rem % 3600) / 60;
                    int secs = rem % 60;
                    hudClockLabel.text = $"{hrs:00}:{mins:00}:{secs:00}";
                }
                hudTeamLabel.text = $"Ekip: {snap.members.Count}/{snap.maxPlayers} · Oda: {snap.roomCode}";
            }
            else
            {
                hudClockLabel.text = compositionRoot.Services.SessionClock.DisplayLabel;
                hudTeamLabel.text = "Ekip: 1/6 · Yerel";
            }
        }

        private void BindExplorationEvents()
        {
            if (explorationController == null) return;
            explorationController.OnFocusTargetChanged += HandleFocusTargetChanged;
            explorationController.OnDocumentInspectionOpened += HandleDocumentOpened;
            explorationController.OnDocumentInspectionClosed += HandleDocumentClosed;
            explorationController.OnCorkboardFocused += HandleCorkboardFocused;
            explorationController.OnCorkboardExited += HandleCorkboardExited;
            explorationController.OnTvFullscreenOpened += HandleTvOpened;
            explorationController.OnCameraModeChanged += HandleCameraModeChanged;
            explorationController.OnPlayerSeatedChanged += HandleSeatedChanged;
            explorationController.OnTransientRoomNotice += ShowHudSilentNotice;
        }

        private void UnbindExplorationEvents()
        {
            if (explorationController == null) return;
            explorationController.OnFocusTargetChanged -= HandleFocusTargetChanged;
            explorationController.OnDocumentInspectionOpened -= HandleDocumentOpened;
            explorationController.OnDocumentInspectionClosed -= HandleDocumentClosed;
            explorationController.OnCorkboardFocused -= HandleCorkboardFocused;
            explorationController.OnCorkboardExited -= HandleCorkboardExited;
            explorationController.OnTvFullscreenOpened -= HandleTvOpened;
            explorationController.OnCameraModeChanged -= HandleCameraModeChanged;
            explorationController.OnPlayerSeatedChanged -= HandleSeatedChanged;
            explorationController.OnTransientRoomNotice -= ShowHudSilentNotice;
        }

        private void BindNetworkEvents()
        {
            if (networkClient == null) return;
            networkClient.OnConnectedAndAuthenticated += HandleNetAuthenticated;
            networkClient.OnConnectionLost += HandleNetConnectionLost;
            networkClient.OnPublicRoomsReceived += HandleNetPublicRooms;
            networkClient.OnRoomJoinResult += HandleNetRoomJoinResult;
            networkClient.OnSelectCharacterResult += HandleNetSelectCharacterResult;
            networkClient.OnStartSessionResult += HandleNetStartSessionResult;
            networkClient.OnRoomSnapshotUpdated += HandleNetRoomSnapshot;
            networkClient.OnSessionTimeWarning += HandleNetTimeWarning;
            networkClient.OnSessionExpired += HandleNetSessionExpired;
        }

        private void UnbindNetworkEvents()
        {
            if (networkClient == null) return;
            networkClient.OnConnectedAndAuthenticated -= HandleNetAuthenticated;
            networkClient.OnConnectionLost -= HandleNetConnectionLost;
            networkClient.OnPublicRoomsReceived -= HandleNetPublicRooms;
            networkClient.OnRoomJoinResult -= HandleNetRoomJoinResult;
            networkClient.OnSelectCharacterResult -= HandleNetSelectCharacterResult;
            networkClient.OnStartSessionResult -= HandleNetStartSessionResult;
            networkClient.OnRoomSnapshotUpdated -= HandleNetRoomSnapshot;
            networkClient.OnSessionTimeWarning -= HandleNetTimeWarning;
            networkClient.OnSessionExpired -= HandleNetSessionExpired;
        }

        public void BuildAllUiIfNeeded()
        {
            if (isUiBuilt) return;
            if (safeAreaRoot == null)
            {
                safeAreaRoot = GetComponent<RectTransform>();
            }

            BuildMainMenu();
            BuildProfilePanel();
            BuildCreateRoomPanel();
            BuildJoinCodePanel();
            BuildPublicRoomsPanel();
            BuildLobbyPreviewPanel();
            BuildHudPanel();
            BuildCorkboardOverlay();
            BuildSettingsPausePanel();
            BuildReconnectAndTimeUpPanels();
            BuildLeaveConfirmPanel();

            characterSelectionPanel = gameObject.AddComponent<CharacterSelectionPanel>();
            characterSelectionPanel.BuildUi(safeAreaRoot, compositionRoot.Services.CharacterCatalog, characterPreviewRig);
            characterSelectionPanel.OnCharacterConfirmed += HandleCharacterConfirmed;
            characterSelectionPanel.OnCloseRequested += () => PopTopModal();

            documentInspectorPanel = gameObject.AddComponent<DocumentInspectorPanel>();
            documentInspectorPanel.BindServices(
                compositionRoot.Services.AnnotationStore,
                compositionRoot.Services.EvidenceService,
                compositionRoot.Services.SettingsStore);
            documentInspectorPanel.BuildUi(safeAreaRoot);
            documentInspectorPanel.OnReleaseRequested += () => explorationController?.ReleaseHeldDocument();

            tvPlayerPanel = gameObject.AddComponent<TvPlayerPanel>();
            tvPlayerPanel.BuildUi(safeAreaRoot);
            tvPlayerPanel.OnCloseRequested += CloseTvPlayer;

            if (IsDevFeaturesEnabled)
            {
                BuildDeveloperPreviewPanel();
            }

            isUiBuilt = true;
        }

        private void BuildMainMenu()
        {
            GameObject root = new GameObject("MainMenuPanel", typeof(RectTransform));
            root.transform.SetParent(safeAreaRoot, false);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            mainMenuPanel = root;

            RectTransform leftRail = UiFactory.CreatePanel(rt, "LeftRail", new Color(0.090f, 0.106f, 0.114f, 0.90f), new Vector2(0f, 0f), new Vector2(0.36f, 1f), Vector2.zero, Vector2.zero);
            VerticalLayoutGroup vlg = leftRail.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(36, 36, 48, 36);
            vlg.spacing = 16f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandHeight = false;

            string title = compositionRoot.Services.BrandConfig.GameTitle;
            string subtitle = compositionRoot.Services.BrandConfig.Subtitle;

            mainTitleText = UiFactory.CreateText(leftRail, "BrandTitle", title, 46f, ColorPalette.OffWhite, UiTextAlign.MiddleLeft, true);
            mainTitleText.gameObject.AddComponent<LayoutElement>().minHeight = 68f;

            mainSubtitleText = UiFactory.CreateText(leftRail, "BrandSubtitle", subtitle, 20f, ColorPalette.Brass, UiTextAlign.MiddleLeft);
            mainSubtitleText.gameObject.AddComponent<LayoutElement>().minHeight = 36f;

            RectTransform divider = UiFactory.CreatePanel(leftRail, "Divider", ColorPalette.BrassDim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            divider.gameObject.AddComponent<LayoutElement>().minHeight = 2f;

            UiFactory.CreateButton(leftRail, "ExploreRoomBtn", "Odayı Keşfet (Serbest)", ColorPalette.Brass, ColorPalette.Charcoal, StartOfflineExploration, 82f, 24f);
            UiFactory.CreateButton(leftRail, "CreateRoomBtn", "Oda Kur", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => OpenModal(createRoomPanel), 74f, 22f);
            UiFactory.CreateButton(leftRail, "JoinCodeBtn", "Kodla Katıl", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => OpenModal(joinCodePanel), 74f, 22f);
            UiFactory.CreateButton(leftRail, "PublicRoomsBtn", "Açık Odalar", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () =>
            {
                OpenModal(publicRoomsPanel);
                RequestLivePublicRooms();
            }, 74f, 22f);

            UiLabel stageFoot = UiFactory.CreateText(leftRail, "StageNote", "Aşama 3 · Otoriter Sunucu & Lobi + Serbest Keşif", 16f, ColorPalette.MutedOffWhite, UiTextAlign.BottomLeft);
            LayoutElement footLe = stageFoot.gameObject.AddComponent<LayoutElement>();
            footLe.flexibleHeight = 1f;
            footLe.minHeight = 32f;

            RectTransform cornerBar = UiFactory.CreatePanel(rt, "CornerActions", Color.clear, new Vector2(0.58f, 1f), new Vector2(1f, 1f), new Vector2(0f, -96f), new Vector2(-24f, -18f));
            HorizontalLayoutGroup cornerLayout = cornerBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            cornerLayout.spacing = 12f;
            cornerLayout.childAlignment = TextAnchor.MiddleRight;
            cornerLayout.childControlHeight = true;
            cornerLayout.childControlWidth = false;

            Button profBtn = UiFactory.CreateButton(cornerBar, "ProfileBtn", "Profil", ColorPalette.CharcoalPanel, ColorPalette.OffWhite, OpenProfile, 68f, 21f);
            profBtn.GetComponent<LayoutElement>().minWidth = 148f;

            Button setBtn = UiFactory.CreateButton(cornerBar, "SettingsBtn", "Ayarlar", ColorPalette.CharcoalPanel, ColorPalette.OffWhite, () => OpenSettings(false), 68f, 21f);
            setBtn.GetComponent<LayoutElement>().minWidth = 148f;

            if (IsDevFeaturesEnabled)
            {
                Button devBtn = UiFactory.CreateButton(cornerBar, "DevPreviewBtn", "Geliştirici", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => OpenModal(devPreviewPanel), 68f, 20f);
                devBtn.GetComponent<LayoutElement>().minWidth = 165f;
            }
        }

        private void BuildProfilePanel()
        {
            RectTransform panel = CreateModalFrame("ProfilePanel", "PROFİL · YEREL KAYIT", out Transform body);
            profilePanel = panel.gameObject;

            UiFactory.CreateText(body, "AuthNote", "Takma ad ve varsayılan karakter cihazda saklanır; odaya girişte sunucu ayrı oturum yetki jetonu üretir.", 19f, ColorPalette.MutedOffWhite).gameObject.AddComponent<LayoutElement>().minHeight = 36f;

            UiFactory.CreateText(body, "NickLabel", "Takma Ad", 21f, ColorPalette.Brass, UiTextAlign.MiddleLeft, true).gameObject.AddComponent<LayoutElement>().minHeight = 32f;
            profileNicknameInput = UiFactory.CreateInputField(body, "NicknameInput", "Takma adınızı girin...");
            profileNicknameInput.characterLimit = 20;

            GameObject charRow = new GameObject("CharPreviewRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            charRow.transform.SetParent(body, false);
            charRow.GetComponent<LayoutElement>().minHeight = 148f;
            HorizontalLayoutGroup hlg = charRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 20f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = true;

            GameObject pImgGo = new GameObject("Portrait", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            pImgGo.transform.SetParent(charRow.transform, false);
            pImgGo.GetComponent<LayoutElement>().minWidth = 136f;
            profilePortraitImage = pImgGo.GetComponent<Image>();
            profilePortraitImage.preserveAspect = true;

            profileCharNameText = UiFactory.CreateText(charRow.transform, "CharSummary", "Selin Kaya", 22f, ColorPalette.OffWhite, UiTextAlign.MiddleLeft);
            LayoutElement csLe = profileCharNameText.gameObject.AddComponent<LayoutElement>();
            csLe.minWidth = 360f;
            csLe.flexibleWidth = 1f;

            Button changeCharBtn = UiFactory.CreateButton(charRow.transform, "ChangeCharBtn", "Karakter Seç", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => OpenCharacterSelection(false), 70f, 21f);
            changeCharBtn.GetComponent<LayoutElement>().minWidth = 220f;

            profileFeedbackText = UiFactory.CreateText(body, "Feedback", string.Empty, 19f, ColorPalette.Brass);
            profileFeedbackText.gameObject.AddComponent<LayoutElement>().minHeight = 28f;
            UiFactory.CreateButton(body, "SaveProfileBtn", "Profili Kaydet", ColorPalette.Brass, ColorPalette.Charcoal, SaveProfile, 76f, 23f);

            profilePanel.SetActive(false);
        }

        private void BuildCreateRoomPanel()
        {
            RectTransform panel = CreateModalFrame("CreateRoomPanel", "ODA KUR · OTORİTER SUNUCU", out Transform body);
            createRoomPanel = panel.gameObject;

            createServerUrlInput = UiFactory.CreateInputField(body, "CreateServerUrl", "Sunucu WebSocket Adresi (örn. ws://127.0.0.1:7778)", 58f);
            createServerUrlInput.text = networkClient != null ? networkClient.ServerUrl : "ws://127.0.0.1:7778";

            GameObject visRow = new GameObject("VisibilityRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            visRow.transform.SetParent(body, false);
            visRow.GetComponent<LayoutElement>().minHeight = 64f;
            HorizontalLayoutGroup vHlg = visRow.GetComponent<HorizontalLayoutGroup>();
            vHlg.spacing = 14f;
            vHlg.childControlWidth = true;
            vHlg.childForceExpandWidth = true;

            UiFactory.CreateButton(visRow.transform, "PublicOpt", "Herkese Açık (Listelenir)", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => SetCreateVisibility(false), 62f, 20f);
            UiFactory.CreateButton(visRow.transform, "PrivateOpt", "Özel Oda (Şifreli · Gizli)", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => SetCreateVisibility(true), 62f, 20f);
            createVisibilityText = UiFactory.CreateText(body, "VisibilityStatus", "Oda türü: Herkese Açık (Genel listede görünür)", 19f, ColorPalette.OffWhite);
            createVisibilityText.gameObject.AddComponent<LayoutElement>().minHeight = 28f;

            GameObject pwdGroup = new GameObject("PasswordGroup", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            pwdGroup.transform.SetParent(body, false);
            pwdGroup.GetComponent<LayoutElement>().minHeight = 64f;
            HorizontalLayoutGroup pHlg = pwdGroup.GetComponent<HorizontalLayoutGroup>();
            pHlg.spacing = 12f;
            pHlg.childControlWidth = true;
            createPasswordGroup = pwdGroup;

            createPasswordInput = UiFactory.CreateInputField(pwdGroup.transform, "RoomPassword", "Özel oda şifresi (istemcilere dağıtılmaz)...", 62f, true);
            createPasswordInput.gameObject.GetComponent<LayoutElement>().flexibleWidth = 1f;
            Button togglePwdBtn = UiFactory.CreateButton(pwdGroup.transform, "TogglePwd", "Göster / Gizle", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, ToggleCreatePasswordVisibility, 62f, 18f);
            togglePwdBtn.GetComponent<LayoutElement>().minWidth = 180f;
            createPasswordGroup.SetActive(false);

            // Kapasite (2..6) ve Oturum Süresi (7200s / 10800s / Süresiz)
            GameObject capRow = new GameObject("CapacityAndDurationRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            capRow.transform.SetParent(body, false);
            capRow.GetComponent<LayoutElement>().minHeight = 64f;
            HorizontalLayoutGroup cHlg = capRow.GetComponent<HorizontalLayoutGroup>();
            cHlg.spacing = 12f;
            cHlg.childAlignment = TextAnchor.MiddleLeft;
            cHlg.childControlWidth = false;

            createMaxPlayersText = UiFactory.CreateText(capRow.transform, "CapLabel", "Oyuncu Sınırı: 6 kişi", 19f, ColorPalette.OffWhite, UiTextAlign.MiddleLeft);
            createMaxPlayersText.gameObject.AddComponent<LayoutElement>().minWidth = 220f;
            UiFactory.CreateButton(capRow.transform, "MinusCap", "−", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => ChangeCreateCapacity(-1), 58f, 24f).GetComponent<LayoutElement>().minWidth = 64f;
            UiFactory.CreateButton(capRow.transform, "PlusCap", "+", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => ChangeCreateCapacity(1), 58f, 24f).GetComponent<LayoutElement>().minWidth = 64f;

            createDurationText = UiFactory.CreateText(capRow.transform, "DurLabel", "Oturum Süresi: 2 Saat (7200 sn)", 19f, ColorPalette.Brass, UiTextAlign.MiddleLeft);
            createDurationText.gameObject.AddComponent<LayoutElement>().minWidth = 290f;
            Button cycleDur = UiFactory.CreateButton(capRow.transform, "CycleDur", "Süreyi Değiştir", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, CycleCreateDuration, 58f, 18f);
            cycleDur.GetComponent<LayoutElement>().minWidth = 175f;

            createStatusText = UiFactory.CreateText(body, "CreateStatus", "Bağımsız sunucu sürecine bağlanarak gerçek 6 kişilik oda kurar.", 18f, ColorPalette.MutedOffWhite);
            createStatusText.gameObject.AddComponent<LayoutElement>().minHeight = 28f;

            GameObject actionRow = new GameObject("ActionRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            actionRow.transform.SetParent(body, false);
            actionRow.GetComponent<LayoutElement>().minHeight = 72f;
            HorizontalLayoutGroup aHlg = actionRow.GetComponent<HorizontalLayoutGroup>();
            aHlg.spacing = 16f;
            aHlg.childControlWidth = true;
            aHlg.childForceExpandWidth = true;

            UiFactory.CreateButton(actionRow.transform, "LiveCreateBtn", "Sunucuda Oda Kur", ColorPalette.Brass, ColorPalette.Charcoal, CreateLiveRoomClicked, 70f, 22f);
            UiFactory.CreateButton(actionRow.transform, "PreviewLobbyBtn", "Yerel Önizleme (Çevrim Dışı)", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, OpenOfflineLobbyPreview, 70f, 19f);

            createRoomPanel.SetActive(false);
        }

        private void BuildJoinCodePanel()
        {
            RectTransform panel = CreateModalFrame("JoinCodePanel", "KODLA KATIL", out Transform body);
            joinCodePanel = panel.gameObject;

            joinServerUrlInput = UiFactory.CreateInputField(body, "JoinServerUrl", "Sunucu WebSocket Adresi (örn. ws://127.0.0.1:7778)", 58f);
            joinServerUrlInput.text = networkClient != null ? networkClient.ServerUrl : "ws://127.0.0.1:7778";

            joinCodeInput = UiFactory.CreateInputField(body, "RoomCodeInput", "Oda Numarası (6 karakter, örn. VK4829)", 66f);
            joinPasswordInput = UiFactory.CreateInputField(body, "RoomPasswordInput", "Özel Oda Şifresi (açık odada boş bırakın)", 66f, true);

            joinStatusText = UiFactory.CreateText(body, "JoinStatus", "Oda numarası tek başına yetki değildir; sunucu şifre ve deneme sınırı uygular.", 19f, ColorPalette.OffWhite);
            joinStatusText.gameObject.AddComponent<LayoutElement>().minHeight = 46f;

            UiFactory.CreateButton(body, "LiveJoinBtn", "Sunucuya Bağlan ve Odaya Katıl", ColorPalette.Brass, ColorPalette.Charcoal, JoinLiveRoomByCodeClicked, 70f, 22f);

            if (IsDevFeaturesEnabled)
            {
                GameObject devStatesRow = new GameObject("DevJoinStatesRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                devStatesRow.transform.SetParent(body, false);
                devStatesRow.GetComponent<LayoutElement>().minHeight = 58f;
                HorizontalLayoutGroup dHlg = devStatesRow.GetComponent<HorizontalLayoutGroup>();
                dHlg.spacing = 8f;
                dHlg.childControlWidth = true;
                dHlg.childForceExpandWidth = true;

                UiFactory.CreateButton(devStatesRow.transform, "StEmpty", "Önizle: Boş", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => ShowJoinPreviewState(JoinCodePreviewState.EmptyField), 54f, 16f);
                UiFactory.CreateButton(devStatesRow.transform, "StFmt", "Hatalı Biçim", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => ShowJoinPreviewState(JoinCodePreviewState.InvalidFormat), 54f, 16f);
                UiFactory.CreateButton(devStatesRow.transform, "StFull", "Dolu Oda", ColorPalette.WarningBurgundy, ColorPalette.OffWhite, () => ShowJoinPreviewState(JoinCodePreviewState.RoomFull), 54f, 16f);
                UiFactory.CreateButton(devStatesRow.transform, "StExp", "Süresi Dolmuş", ColorPalette.WarningBurgundy, ColorPalette.OffWhite, () => ShowJoinPreviewState(JoinCodePreviewState.RoomExpired), 54f, 16f);
                UiFactory.CreateButton(devStatesRow.transform, "StNet", "Ağ Hatası", ColorPalette.WarningBurgundy, ColorPalette.OffWhite, () => ShowJoinPreviewState(JoinCodePreviewState.ConnectionError), 54f, 16f);
            }

            joinCodePanel.SetActive(false);
        }

        private void BuildPublicRoomsPanel()
        {
            RectTransform panel = CreateModalFrame("PublicRoomsPanel", "AÇIK ODALAR (ÖZEL ODALAR GİZLİDİR)", out Transform body);
            publicRoomsPanel = panel.gameObject;

            GameObject topRow = new GameObject("ServerRefreshRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            topRow.transform.SetParent(body, false);
            topRow.GetComponent<LayoutElement>().minHeight = 62f;
            HorizontalLayoutGroup tHlg = topRow.GetComponent<HorizontalLayoutGroup>();
            tHlg.spacing = 12f;
            tHlg.childControlWidth = true;

            publicServerUrlInput = UiFactory.CreateInputField(topRow.transform, "PubServerUrl", "ws://127.0.0.1:7778", 58f);
            publicServerUrlInput.text = networkClient != null ? networkClient.ServerUrl : "ws://127.0.0.1:7778";
            publicServerUrlInput.gameObject.GetComponent<LayoutElement>().flexibleWidth = 1f;

            Button refreshBtn = UiFactory.CreateButton(topRow.transform, "RefreshRoomsBtn", "Sunucudan Yenile", ColorPalette.PalePetrol, ColorPalette.OffWhite, RequestLivePublicRooms, 58f, 19f);
            refreshBtn.GetComponent<LayoutElement>().minWidth = 220f;

            UiFactory.CreateToggleRow(body, "JoinableOnlyToggle", "Yalnızca katılınabilir odaları göster", false, v =>
            {
                publicRoomsJoinableOnly = v;
                RefreshPublicRoomsList();
            });

            if (IsDevFeaturesEnabled)
            {
                UiFactory.CreateToggleRow(body, "DevSampleRoomsToggle", "[Geliştirici] Arayüz örneği satırlarını göster", false, v =>
                {
                    publicRoomsShowDevSamples = v;
                    RefreshPublicRoomsList();
                });
            }

            publicRoomsEmptyText = UiFactory.CreateText(body, "EmptyRoomsNote", "Şu anda listelenecek açık oda bulunamadı.", 20f, ColorPalette.MutedOffWhite, UiTextAlign.Center);
            publicRoomsEmptyText.gameObject.AddComponent<LayoutElement>().minHeight = 52f;

            GameObject listGo = new GameObject("RoomsList", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            listGo.transform.SetParent(body, false);
            VerticalLayoutGroup lv = listGo.GetComponent<VerticalLayoutGroup>();
            lv.spacing = 10f;
            lv.childControlWidth = true;
            lv.childControlHeight = false;
            listGo.GetComponent<LayoutElement>().flexibleHeight = 1f;
            publicRoomsListContent = listGo.transform;

            publicRoomsPanel.SetActive(false);
        }

        private void BuildLobbyPreviewPanel()
        {
            RectTransform panel = CreateModalFrame("LobbyPreviewPanel", "BEKLEME ODASI", out Transform body);
            lobbyPreviewPanel = panel.gameObject;

            RectTransform badge = UiFactory.CreatePanel(body, "LobbyModeBadge", ColorPalette.PalePetrol, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            badge.gameObject.AddComponent<LayoutElement>().minHeight = 50f;
            lobbyBadgeText = UiFactory.CreateText(badge, "BadgeText", "YEREL ÖNİZLEME · Davet Kodu: YEREL-0000", 19f, ColorPalette.OffWhite, UiTextAlign.Center, true);
            lobbyBadgeText.rectTransform.anchorMin = Vector2.zero;
            lobbyBadgeText.rectTransform.anchorMax = Vector2.one;
            lobbyBadgeText.rectTransform.offsetMin = Vector2.zero;
            lobbyBadgeText.rectTransform.offsetMax = Vector2.zero;

            GameObject seatsGo = new GameObject("SeatsContainer", typeof(RectTransform), typeof(GridLayoutGroup), typeof(LayoutElement));
            seatsGo.transform.SetParent(body, false);
            seatsGo.GetComponent<LayoutElement>().minHeight = 248f;
            GridLayoutGroup grid = seatsGo.GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.cellSize = new Vector2(360f, 112f);
            grid.spacing = new Vector2(12f, 12f);
            lobbySeatsContainer = seatsGo.transform;

            lobbyFeedbackText = UiFactory.CreateText(body, "LobbyFeedback", "Tüm oyuncular hazır olmadan oturum başlatılamaz. Her oyuncu farklı karakter seçer.", 18f, ColorPalette.Brass);
            lobbyFeedbackText.gameObject.AddComponent<LayoutElement>().minHeight = 28f;

            GameObject bottomRow = new GameObject("LobbyActions", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            bottomRow.transform.SetParent(body, false);
            bottomRow.GetComponent<LayoutElement>().minHeight = 72f;
            HorizontalLayoutGroup bHlg = bottomRow.GetComponent<HorizontalLayoutGroup>();
            bHlg.spacing = 12f;
            bHlg.childControlWidth = true;
            bHlg.childForceExpandWidth = true;

            UiFactory.CreateButton(bottomRow.transform, "ReadyToggleBtn", "Hazır / Hazır Değil", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, ToggleLobbyReadyClicked, 68f, 19f);
            UiFactory.CreateButton(bottomRow.transform, "LobbyChangeCharBtn", "Karakteri Değiştir", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => OpenCharacterSelection(true), 68f, 19f);
            lobbyStartOrExploreBtn = UiFactory.CreateButton(bottomRow.transform, "LobbyStartBtn", "Soruşturmayı Başlat", ColorPalette.Brass, ColorPalette.Charcoal, LobbyPrimaryStartClicked, 68f, 21f);
            UiFactory.CreateButton(bottomRow.transform, "LobbyLeaveBtn", "Odadan Ayrıl", ColorPalette.WarningBurgundy, ColorPalette.OffWhite, LeaveLobbyClicked, 68f, 19f);

            lobbyPreviewPanel.SetActive(false);
        }

        private void BuildHudPanel()
        {
            GameObject root = new GameObject("ExplorationHudPanel", typeof(RectTransform));
            root.transform.SetParent(safeAreaRoot, false);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            hudPanel = root;

            GameObject lookGo = new GameObject("LookTouchArea", typeof(RectTransform), typeof(Image), typeof(LookTouchPad));
            lookGo.transform.SetParent(rt, false);
            RectTransform lookRt = lookGo.GetComponent<RectTransform>();
            lookRt.anchorMin = new Vector2(0.32f, 0f);
            lookRt.anchorMax = Vector2.one;
            lookRt.offsetMin = Vector2.zero;
            lookRt.offsetMax = Vector2.zero;
            Image lookImg = lookGo.GetComponent<Image>();
            lookImg.color = new Color(0f, 0f, 0f, 0f);
            lookPad = lookGo.GetComponent<LookTouchPad>();
            lookPad.OnLookDelta += d => explorationController?.PlayerMotor?.AddTouchLookDelta(d);
            lookPad.OnQuickTap += () => explorationController?.TriggerFocusedInteraction();

            UiFactory.CreatePanel(rt, "ReticleDot", new Color(0.937f, 0.906f, 0.835f, 0.65f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-4f, -4f), new Vector2(4f, 4f));

            RectTransform topStrip = UiFactory.CreatePanel(rt, "TopStatusStrip", new Color(0.090f, 0.106f, 0.114f, 0.82f), new Vector2(0.20f, 1f), new Vector2(0.52f, 1f), new Vector2(0f, -68f), new Vector2(0f, -12f));
            HorizontalLayoutGroup tHlg = topStrip.gameObject.AddComponent<HorizontalLayoutGroup>();
            tHlg.padding = new RectOffset(20, 20, 6, 6);
            tHlg.spacing = 20f;
            tHlg.childAlignment = TextAnchor.MiddleCenter;

            hudClockLabel = UiFactory.CreateText(topStrip, "ClockLabel", compositionRoot.Services.SessionClock.DisplayLabel, 20f, ColorPalette.Brass, UiTextAlign.Center, true);
            hudTeamLabel = UiFactory.CreateText(topStrip, "TeamLabel", "Ekip: 1/6 · Yerel", 19f, ColorPalette.OffWhite, UiTextAlign.Center);

            // Sessiz süre uyarıları (30 / 10 / 5 dk) ve "Bu belgeyi Deniz inceliyor" bildirimi için sakin üst şerit
            RectTransform noticeBar = UiFactory.CreatePanel(rt, "SilentNoticeBar", new Color(0.14f, 0.17f, 0.18f, 0.92f), new Vector2(0.24f, 1f), new Vector2(0.76f, 1f), new Vector2(0f, -126f), new Vector2(0f, -76f));
            hudSilentNoticeLabel = UiFactory.CreateText(noticeBar, "NoticeText", string.Empty, 19f, ColorPalette.Brass, UiTextAlign.Center, true);
            hudSilentNoticeLabel.rectTransform.anchorMin = Vector2.zero;
            hudSilentNoticeLabel.rectTransform.anchorMax = Vector2.one;
            hudSilentNoticeLabel.rectTransform.offsetMin = new Vector2(16f, 4f);
            hudSilentNoticeLabel.rectTransform.offsetMax = new Vector2(-16f, -4f);
            hudSilentNoticeBar = noticeBar.gameObject;
            hudSilentNoticeBar.SetActive(false);

            Button pauseBtn = UiFactory.CreateButton(rt, "PauseBtn", "Menü / Ayarlar", ColorPalette.CharcoalPanel, ColorPalette.OffWhite, () => OpenSettings(true), 60f, 18f);
            RectTransform pauseRt = pauseBtn.GetComponent<RectTransform>();
            pauseRt.anchorMin = new Vector2(1f, 1f);
            pauseRt.anchorMax = new Vector2(1f, 1f);
            pauseRt.sizeDelta = new Vector2(178f, 60f);
            pauseRt.anchoredPosition = new Vector2(-142f, -44f);

            Button commBtn = UiFactory.CreateButton(rt, "CommToggleBtn", "İletişim: Çevrim dışı", ColorPalette.CharcoalPanel, ColorPalette.MutedOffWhite, ToggleCommDrawer, 64f, 18f);
            RectTransform commRt = commBtn.GetComponent<RectTransform>();
            commRt.anchorMin = new Vector2(0f, 1f);
            commRt.anchorMax = new Vector2(0f, 1f);
            commRt.sizeDelta = new Vector2(240f, 64f);
            commRt.anchoredPosition = new Vector2(138f, -48f);

            RectTransform drawer = UiFactory.CreatePanel(rt, "OfflineCommDrawer", ColorPalette.CharcoalPanel, new Vector2(0f, 0.45f), new Vector2(0f, 0.85f), new Vector2(18f, 0f), new Vector2(360f, 0f));
            VerticalLayoutGroup dVlg = drawer.gameObject.AddComponent<VerticalLayoutGroup>();
            dVlg.padding = new RectOffset(20, 20, 20, 20);
            dVlg.spacing = 12f;
            UiFactory.CreateText(drawer, "CommHeader", "İLETİŞİM", 21f, ColorPalette.Brass, UiTextAlign.MiddleLeft, true).gameObject.AddComponent<LayoutElement>().minHeight = 32f;
            UiFactory.CreateText(drawer, "CommDesc", compositionRoot.Services.CommunicationService.OfflineNotice, 18f, ColorPalette.OffWhite).gameObject.AddComponent<LayoutElement>().minHeight = 72f;
            Button micDisabled = UiFactory.CreateButton(drawer, "MicDisabled", "Ses Kanalı (Sonraki Aşama)", ColorPalette.DisabledSurface, ColorPalette.DisabledText, null, 64f, 18f);
            micDisabled.interactable = false;
            commDrawerPanel = drawer.gameObject;
            commDrawerPanel.SetActive(false);

            RectTransform stickBg = UiFactory.CreatePanel(rt, "MoveThumbstickBg", new Color(0.090f, 0.106f, 0.114f, 0.68f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 36f), new Vector2(216f, 216f));
            RectTransform stickKnob = UiFactory.CreatePanel(stickBg, "ThumbstickKnob", ColorPalette.Brass, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-34f, -34f), new Vector2(34f, 34f));
            thumbstick = stickBg.gameObject.AddComponent<VirtualThumbstick>();
            thumbstick.Configure(stickBg, stickKnob, 64f);
            thumbstick.OnValueChanged += v => explorationController?.PlayerMotor?.SetTouchMoveInput(v);

            hudInteractButton = UiFactory.CreateButton(rt, "ContextInteractBtn", "Etkileş", ColorPalette.Brass, ColorPalette.Charcoal, () => explorationController?.TriggerFocusedInteraction(), 82f, 22f);
            RectTransform intRt = hudInteractButton.GetComponent<RectTransform>();
            intRt.anchorMin = new Vector2(1f, 0f);
            intRt.anchorMax = new Vector2(1f, 0f);
            intRt.sizeDelta = new Vector2(340f, 82f);
            intRt.anchoredPosition = new Vector2(-200f, 76f);
            hudInteractLabel = hudInteractButton.GetComponentInChildren<UiLabel>();
            hudInteractButton.gameObject.SetActive(false);

            hudStandUpButton = UiFactory.CreateButton(rt, "StandUpBtn", "Ayağa Kalk (Boşluk / C)", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => explorationController?.StandUpFromChair(), 68f, 19f);
            RectTransform standRt = hudStandUpButton.GetComponent<RectTransform>();
            standRt.anchorMin = new Vector2(0.5f, 0f);
            standRt.anchorMax = new Vector2(0.5f, 0f);
            standRt.sizeDelta = new Vector2(300f, 68f);
            standRt.anchoredPosition = new Vector2(0f, 66f);
            hudStandUpButton.gameObject.SetActive(false);

            hudMouseLockButton = UiFactory.CreateButton(rt, "MouseLookLockBtn", "Fare Bakışı (L)", ColorPalette.CharcoalPanel, ColorPalette.OffWhite, ToggleMouseLookLock, 60f, 17f);
            RectTransform mlRt = hudMouseLockButton.GetComponent<RectTransform>();
            mlRt.anchorMin = new Vector2(1f, 1f);
            mlRt.anchorMax = new Vector2(1f, 1f);
            mlRt.sizeDelta = new Vector2(174f, 60f);
            mlRt.anchoredPosition = new Vector2(-328f, -44f);

            hudThirdPersonButton = UiFactory.CreateButton(rt, "ThirdPersonVerifyBtn", "Dış Görünüm (V)", ColorPalette.CharcoalPanel, ColorPalette.Brass, ToggleThirdPersonView, 60f, 17f);
            RectTransform tpRt = hudThirdPersonButton.GetComponent<RectTransform>();
            tpRt.anchorMin = new Vector2(1f, 1f);
            tpRt.anchorMax = new Vector2(1f, 1f);
            tpRt.sizeDelta = new Vector2(178f, 60f);
            tpRt.anchoredPosition = new Vector2(-514f, -44f);

            RectTransform skipBar = UiFactory.CreatePanel(rt, "SkipTransitionBar", Color.clear, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-160f, 32f), new Vector2(160f, 108f));
            UiFactory.CreateButton(skipBar, "SkipBtn", "Geçişi Atla", ColorPalette.CharcoalPanel, ColorPalette.OffWhite, () => explorationController?.SkipIntroTransition(), 72f, 22f);
            skipTransitionBar = skipBar.gameObject;
            skipTransitionBar.SetActive(false);

            hudPanel.SetActive(false);
        }

        private void BuildCorkboardOverlay()
        {
            RectTransform bar = UiFactory.CreatePanel(safeAreaRoot, "CorkboardOverlay", new Color(0.090f, 0.106f, 0.114f, 0.88f), new Vector2(0.30f, 0f), new Vector2(0.70f, 0f), new Vector2(0f, 24f), new Vector2(0f, 104f));
            HorizontalLayoutGroup hlg = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(20, 20, 10, 10);
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleCenter;

            UiFactory.CreateText(bar, "BoardLabel", "Mantar Pano · Yakın İnceleme", 21f, ColorPalette.OffWhite, UiTextAlign.MiddleLeft, true);
            Button exitBtn = UiFactory.CreateButton(bar, "ExitBoardBtn", "Panodan Çık", ColorPalette.Brass, ColorPalette.Charcoal, () => explorationController?.ExitCorkboardFocus(), 64f, 20f);
            exitBtn.GetComponent<LayoutElement>().minWidth = 190f;

            corkboardOverlayPanel = bar.gameObject;
            corkboardOverlayPanel.SetActive(false);
        }

        private void BuildSettingsPausePanel()
        {
            RectTransform panel = CreateModalFrame("SettingsPausePanel", "AYARLAR VE DURAKLATMA", out Transform body);
            settingsPausePanel = panel.gameObject;

            UserSettingsData current = compositionRoot.Services.SettingsStore.Current;

            UiLabel pauseBadge = UiFactory.CreateText(body, "PauseBadge", "Değişiklikler cihazda saklanır. Canlı odada oturum saati sunucuda işlemeye devam eder.", 19f, ColorPalette.Brass);
            pauseBadge.gameObject.AddComponent<LayoutElement>().minHeight = 28f;
            settingsTitlePauseBadge = pauseBadge.gameObject;

            UiFactory.CreateToggleRow(body, "ReduceMotionToggle", "Hareket azaltma (geçişleri ve sallantıyı azalt)", current.ReduceMotion, v => UpdateSetting(s => s.ReduceMotion = v));
            UiFactory.CreateToggleRow(body, "DisableBobToggle", "Kamera yürüyüş sallantısını kapat", current.DisableCameraBob, v => UpdateSetting(s => s.DisableCameraBob = v));

            UiFactory.CreateSliderRow(body, "SensSlider", "Bakış Hassasiyeti", 0.35f, 2.5f, current.LookSensitivity, v => UpdateSetting(s => s.LookSensitivity = v), out _);
            UiFactory.CreateSliderRow(body, "MasterVolSlider", "Genel Ses", 0f, 1f, current.MasterVolume, v => UpdateSetting(s => s.MasterVolume = v), out _);
            UiFactory.CreateSliderRow(body, "AmbVolSlider", "Ortam Sesi (Yağmur / Havalandırma)", 0f, 1f, current.AmbientVolume, v => UpdateSetting(s => s.AmbientVolume = v), out _);
            UiFactory.CreateSliderRow(body, "TextScaleSlider", "Yazı Ölçeği", 0.85f, 1.35f, current.TextScale, v => UpdateSetting(s => s.TextScale = v), out _);

            GameObject qualRow = new GameObject("QualityRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            qualRow.transform.SetParent(body, false);
            qualRow.GetComponent<LayoutElement>().minHeight = 68f;
            HorizontalLayoutGroup qHlg = qualRow.GetComponent<HorizontalLayoutGroup>();
            qHlg.spacing = 12f;
            qHlg.childAlignment = TextAnchor.MiddleLeft;
            qHlg.childControlWidth = true;

            settingsQualityValue = UiFactory.CreateText(qualRow.transform, "QualLabel", $"Grafik Kalitesi: {GetQualityLabel(current.QualityTier)}", 20f, ColorPalette.OffWhite, UiTextAlign.MiddleLeft);
            UiFactory.CreateButton(qualRow.transform, "QualLow", "Düşük", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => SetQualityTier(GraphicsQualityTier.Low), 62f, 19f);
            UiFactory.CreateButton(qualRow.transform, "QualMed", "Orta", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => SetQualityTier(GraphicsQualityTier.Medium), 62f, 19f);
            UiFactory.CreateButton(qualRow.transform, "QualHigh", "Yüksek", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => SetQualityTier(GraphicsQualityTier.High), 62f, 19f);

            UiFactory.CreateText(body, "GlyphCheck", $"Türkçe Glif Doğrulama: {TurkishTextUtility.RequiredTurkishGlyphs}", 17f, ColorPalette.MutedOffWhite).gameObject.AddComponent<LayoutElement>().minHeight = 28f;

            settingsReturnMenuButton = UiFactory.CreateButton(body, "ReturnMainMenuBtn", "Odadan Ayrıl ve Ana Menüye Dön", ColorPalette.WarningBurgundy, ColorPalette.OffWhite, () => OpenModal(leaveConfirmPanel), 72f, 21f);
            settingsPausePanel.SetActive(false);
        }

        private void BuildReconnectAndTimeUpPanels()
        {
            RectTransform rec = CreateModalFrame("ReconnectPreviewPanel", "BAĞLANTI KESİLDİ · YENİDEN BAĞLANILIYOR", out Transform recBody);
            reconnectPreviewPanel = rec.gameObject;
            reconnectStatusLabel = UiFactory.CreateText(recBody, "RecText", "Sunucu bağlantısı kesildi. Elinizdeki belge 15 sn sonra güvenli yerine döner; koltuğunuz ve karakteriniz 120 sn boyunca korunur.", 21f, ColorPalette.OffWhite);
            reconnectStatusLabel.gameObject.AddComponent<LayoutElement>().minHeight = 110f;

            GameObject recBtns = new GameObject("RecButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            recBtns.transform.SetParent(recBody, false);
            recBtns.GetComponent<LayoutElement>().minHeight = 72f;
            HorizontalLayoutGroup rHlg = recBtns.GetComponent<HorizontalLayoutGroup>();
            rHlg.spacing = 14f;
            rHlg.childControlWidth = true;
            rHlg.childForceExpandWidth = true;

            UiFactory.CreateButton(recBtns.transform, "RetryReconnectBtn", "Yeniden Bağlan", ColorPalette.Brass, ColorPalette.Charcoal, () =>
            {
                if (networkClient != null && networkClient.CanReconnect)
                {
                    networkClient.ConnectToServer(compositionRoot.Services.SettingsStore.Current.Nickname);
                }
                else
                {
                    PopTopModal();
                }
            }, 68f, 21f);

            UiFactory.CreateButton(recBtns.transform, "LeaveOnDisconnectBtn", "Ana Menüye Dön", ColorPalette.WarningBurgundy, ColorPalette.OffWhite, ReturnToMainMenuConfirmed, 68f, 21f);
            reconnectPreviewPanel.SetActive(false);

            // Aşama 3: "Dosya düştü" süre sonu ekranı
            RectTransform tup = CreateModalFrame("TimeUpPreviewPanel", "DOSYA DÜŞTÜ", out Transform tupBody);
            timeUpPreviewPanel = tup.gameObject;
            expiredHeaderTitleLabel = UiFactory.CreateText(tupBody, "ExpiredHeadline", "Dosya düştü", 34f, ColorPalette.WarningBurgundy, UiTextAlign.MiddleLeft, true);
            expiredHeaderTitleLabel.gameObject.AddComponent<LayoutElement>().minHeight = 48f;
            expiredReasonLabel = UiFactory.CreateText(tupBody, "TupText", "Soruşturma için tanınan süre doldu. Sunucu yeni işlemleri reddetti, belge kilitlerini kapattı ve odayı listeden çıkardı.", 21f, ColorPalette.OffWhite);
            expiredReasonLabel.gameObject.AddComponent<LayoutElement>().minHeight = 110f;
            UiFactory.CreateButton(tupBody, "TupReturnMenu", "Ana Menüye Dön", ColorPalette.Brass, ColorPalette.Charcoal, ReturnToMainMenuConfirmed, 72f, 22f);
            timeUpPreviewPanel.SetActive(false);
        }

        private void BuildLeaveConfirmPanel()
        {
            RectTransform panel = CreateModalFrame("LeaveConfirmPanel", "ODADAN AYRILINSIN MI?", out Transform body);
            leaveConfirmPanel = panel.gameObject;
            UiFactory.CreateText(body, "ConfirmDesc", "Bilinçli ayrılmada elinizdeki belge, koltuğunuz ve karakteriniz derhal serbest bırakılır. Ana menüye dönmek istiyor musunuz?", 21f, ColorPalette.OffWhite).gameObject.AddComponent<LayoutElement>().minHeight = 64f;

            GameObject row = new GameObject("ConfirmRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(body, false);
            row.GetComponent<LayoutElement>().minHeight = 76f;
            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childControlWidth = true;
            hlg.childForceExpandWidth = true;

            UiFactory.CreateButton(row.transform, "CancelLeave", "Odada Kal", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => PopTopModal(), 72f, 22f);
            UiFactory.CreateButton(row.transform, "ConfirmLeave", "Ayrıl ve Ana Menüye Dön", ColorPalette.WarningBurgundy, ColorPalette.OffWhite, ReturnToMainMenuConfirmed, 72f, 22f);

            leaveConfirmPanel.SetActive(false);
        }

        private void BuildDeveloperPreviewPanel()
        {
            RectTransform panel = CreateModalFrame("DeveloperPreviewPanel", "GELİŞTİRİCİ ÖNİZLEME MENÜSÜ (ÜRETİME GİRMEZ)", out Transform body);
            devPreviewPanel = panel.gameObject;
            UiFactory.CreateText(body, "DevNote", "Bu menü yalnızca Editor veya Development Build derlemelerinde aktiftir.", 18f, ColorPalette.Brass).gameObject.AddComponent<LayoutElement>().minHeight = 36f;

            UiFactory.CreateButton(body, "DevOpenLobby", "Yerel Bekleme Odası Önizlemesi", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, OpenOfflineLobbyPreview, 62f, 19f);
            UiFactory.CreateButton(body, "DevOpenChar", "Karakter Seçimi (Dolu Karakter Testli)", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => OpenCharacterSelection(true), 62f, 19f);
            UiFactory.CreateButton(body, "DevOpenReconnect", "Yeniden Bağlanma Ekranı Önizlemesi", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => OpenModal(reconnectPreviewPanel), 62f, 19f);
            UiFactory.CreateButton(body, "DevOpenTimeUp", "Dosya Düştü (Süre Sonu) Ekranı Önizlemesi", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => OpenModal(timeUpPreviewPanel), 62f, 19f);
            UiFactory.CreateButton(body, "DevCycleTestActorChar", "Aşama 2: Test Dedektifi Karakterini Değiştir (12 Karakter)", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => explorationController?.RemoteTestActor?.NextCharacter(), 62f, 19f);
            UiFactory.CreateButton(body, "DevCycleTestActorPose", "Aşama 2: Test Dedektifi Animasyonunu Değiştir", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => explorationController?.RemoteTestActor?.CycleDemoPose(), 62f, 19f);
            UiFactory.CreateButton(body, "DevNewSessionNotes", "Yeni Oda Oturumu Başlat (Not İzolasyonu Testi)", ColorPalette.CharcoalElevated, ColorPalette.Brass, () =>
            {
                compositionRoot?.Services?.AnnotationStore?.StartNewSession($"session_{Guid.NewGuid():N}");
                PopTopModal();
            }, 62f, 18f);

            devPreviewPanel.SetActive(false);
        }

        private RectTransform CreateModalFrame(string name, string headerTitle, out Transform bodyContainer)
        {
            RectTransform overlay = UiFactory.CreatePanel(safeAreaRoot, name, new Color(0.05f, 0.06f, 0.07f, 0.88f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform card = UiFactory.CreatePanel(overlay, "Card", ColorPalette.Charcoal, new Vector2(0.09f, 0.06f), new Vector2(0.91f, 0.94f), Vector2.zero, Vector2.zero);

            RectTransform header = UiFactory.CreatePanel(card, "Header", ColorPalette.CharcoalElevated, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -76f), Vector2.zero);
            UiLabel title = UiFactory.CreateText(header, "Title", headerTitle, 24f, ColorPalette.OffWhite, UiTextAlign.MiddleLeft, true);
            title.rectTransform.anchorMin = Vector2.zero;
            title.rectTransform.anchorMax = Vector2.one;
            title.rectTransform.offsetMin = new Vector2(26f, 0f);
            title.rectTransform.offsetMax = new Vector2(-150f, 0f);

            Button closeBtn = UiFactory.CreateButton(header, "CloseBtn", "Kapat", ColorPalette.Charcoal, ColorPalette.OffWhite, () => PopTopModal(), 56f, 19f);
            RectTransform cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 0.5f);
            cRt.anchorMax = new Vector2(1f, 0.5f);
            cRt.sizeDelta = new Vector2(126f, 56f);
            cRt.anchoredPosition = new Vector2(-78f, 0f);

            GameObject bodyGo = new GameObject("Body", typeof(RectTransform), typeof(VerticalLayoutGroup));
            bodyGo.transform.SetParent(card, false);
            RectTransform bRt = bodyGo.GetComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = new Vector2(28f, 22f);
            bRt.offsetMax = new Vector2(-28f, -90f);

            VerticalLayoutGroup vlg = bodyGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandHeight = false;

            bodyContainer = bodyGo.transform;
            return overlay;
        }

        // === AŞAMA 3 CANLI AĞ İŞLEYİCİLERİ ===

        private void EnsureConnectedAndExecute(string serverUrl, Action onReady)
        {
            if (networkClient == null) return;
            networkClient.ServerUrl = serverUrl;

            if (networkClient.IsAuthenticated)
            {
                onReady?.Invoke();
                return;
            }

            pendingActionAfterConnect = onReady;
            networkClient.ConnectToServer(compositionRoot.Services.SettingsStore.Current.Nickname);
        }

        private void CreateLiveRoomClicked()
        {
            if (createRoomIsPrivate && string.IsNullOrWhiteSpace(createPasswordInput.text))
            {
                createStatusText.text = "Özel oda için şifre belirlemelisiniz.";
                createStatusText.color = ColorPalette.WarningBurgundy;
                return;
            }

            createStatusText.text = "Sunucuya bağlanılıyor ve oda oluşturuluyor...";
            createStatusText.color = ColorPalette.Brass;

            string pwd = createRoomIsPrivate ? createPasswordInput.text : string.Empty;
            string prefChar = compositionRoot.Services.SettingsStore.Current.SelectedCharacterId;

            EnsureConnectedAndExecute(createServerUrlInput.text, () =>
            {
                networkClient.RequestCreateRoom(!createRoomIsPrivate, pwd, createMaxPlayers, "stage3_protocol_check", createDurationSeconds, prefChar);
                createPasswordInput.text = string.Empty;
            });
        }

        private void JoinLiveRoomByCodeClicked()
        {
            JoinValidationResult localCheck = JoinCodeValidator.Validate(joinCodeInput.text, joinPasswordInput.text, false);
            if (!localCheck.IsValid)
            {
                joinStatusText.text = localCheck.Message;
                joinStatusText.color = ColorPalette.WarningBurgundy;
                return;
            }

            joinStatusText.text = "Sunucuya bağlanılıyor...";
            joinStatusText.color = ColorPalette.Brass;
            string code = joinCodeInput.text.Trim().ToUpperInvariant();
            string pwd = joinPasswordInput.text;
            string prefChar = compositionRoot.Services.SettingsStore.Current.SelectedCharacterId;

            EnsureConnectedAndExecute(joinServerUrlInput.text, () =>
            {
                networkClient.RequestJoinRoom(code, pwd, prefChar);
                joinPasswordInput.text = string.Empty;
            });
        }

        private void RequestLivePublicRooms()
        {
            if (networkClient == null)
            {
                RefreshPublicRoomsList();
                return;
            }

            publicRoomsEmptyText.text = "Açık odalar sunucudan sorgulanıyor...";
            publicRoomsEmptyText.gameObject.SetActive(true);
            EnsureConnectedAndExecute(publicServerUrlInput != null ? publicServerUrlInput.text : networkClient.ServerUrl, () =>
            {
                networkClient.RequestPublicRooms(publicRoomsJoinableOnly);
            });
        }

        private void HandleNetAuthenticated()
        {
            if (reconnectPreviewPanel != null && reconnectPreviewPanel.activeSelf)
            {
                PopTopModal();
            }

            Action act = pendingActionAfterConnect;
            pendingActionAfterConnect = null;
            act?.Invoke();
        }

        private void HandleNetConnectionLost(string reason)
        {
            pendingActionAfterConnect = null;
            if (createRoomPanel != null && createRoomPanel.activeSelf && createStatusText != null)
            {
                createStatusText.text = $"Sunucuya ulaşılamadı ({reason}). Bağımsız sunucu sürecinin çalıştığından emin olun.";
                createStatusText.color = ColorPalette.WarningBurgundy;
            }
            if (joinCodePanel != null && joinCodePanel.activeSelf && joinStatusText != null)
            {
                joinStatusText.text = $"Sunucuya ulaşılamadı ({reason}).";
                joinStatusText.color = ColorPalette.WarningBurgundy;
            }
            if (publicRoomsPanel != null && publicRoomsPanel.activeSelf && publicRoomsEmptyText != null)
            {
                publicRoomsEmptyText.text = $"Sunucuya ulaşılamadı ({reason}). Yerel keşif çevrim dışı kullanılabilir.";
                RefreshPublicRoomsList();
            }

            if (networkClient != null && networkClient.CanReconnect && explorationController != null && explorationController.IsInExplorationMode)
            {
                OpenModal(reconnectPreviewPanel);
            }
        }

        private void HandleNetPublicRooms(List<PublicRoomListingDto> rooms)
        {
            livePublicRooms = rooms ?? new List<PublicRoomListingDto>();
            publicRoomsEmptyText.text = "Şu anda katılınabilir açık oda yok.";
            RefreshPublicRoomsList();
        }

        private void HandleNetRoomJoinResult(RoomJoinResultPayload res)
        {
            if (res == null) return;
            if (!res.success)
            {
                string err = string.IsNullOrEmpty(res.genericErrorMessage) ? AuthoritativeRoomServerEngine.GenericJoinErrorMessage : res.genericErrorMessage;
                if (joinCodePanel != null && joinCodePanel.activeSelf)
                {
                    joinStatusText.text = err;
                    joinStatusText.color = ColorPalette.WarningBurgundy;
                }
                if (createRoomPanel != null && createRoomPanel.activeSelf)
                {
                    createStatusText.text = err;
                    createStatusText.color = ColorPalette.WarningBurgundy;
                }
                return;
            }

            isLobbyInLiveNetworkMode = true;
            if (res.snapshot != null && res.snapshot.phase == RoomLifecyclePhase.InProgress)
            {
                StartLiveRoomExploration();
            }
            else
            {
                ClearModals();
                RefreshLobbySeats();
                OpenModal(lobbyPreviewPanel);
            }
        }

        private void HandleNetSelectCharacterResult(SelectCharacterResultPayload res)
        {
            if (res == null) return;
            if (!res.success)
            {
                if (lobbyFeedbackText != null)
                {
                    lobbyFeedbackText.text = $"Karakter seçilemedi ({res.message}). Mevcut karakteriniz korundu.";
                    lobbyFeedbackText.color = ColorPalette.WarningBurgundy;
                }
            }
            else
            {
                UpdateSetting(s => s.SelectedCharacterId = res.committedCharacterId);
                RefreshProfileCharacterVisual(res.committedCharacterId);
                if (lobbyFeedbackText != null)
                {
                    lobbyFeedbackText.text = "Karakter seçimi sunucu tarafından onaylandı.";
                    lobbyFeedbackText.color = ColorPalette.Brass;
                }
            }
            RefreshLobbySeats();
        }

        private void HandleNetStartSessionResult(StartSessionResultPayload res)
        {
            if (res == null) return;
            if (!res.success && lobbyFeedbackText != null)
            {
                lobbyFeedbackText.text = res.message;
                lobbyFeedbackText.color = ColorPalette.WarningBurgundy;
            }
        }

        private void HandleNetRoomSnapshot(RoomStateSnapshotDto snap)
        {
            if (snap == null) return;

            if (snap.phase == RoomLifecyclePhase.InProgress && explorationController != null && !explorationController.IsInExplorationMode)
            {
                StartLiveRoomExploration();
                return;
            }

            if (lobbyPreviewPanel != null && lobbyPreviewPanel.activeSelf && isLobbyInLiveNetworkMode)
            {
                RefreshLobbySeats();
            }
        }

        private void HandleNetTimeWarning(SessionTimeWarningPayload warn)
        {
            if (warn == null) return;
            ShowHudSilentNotice(warn.silentNotice);
        }

        private void HandleNetSessionExpired(SessionExpiredPayload exp)
        {
            if (exp == null) return;
            ClearModals();
            if (expiredHeaderTitleLabel != null) expiredHeaderTitleLabel.text = string.IsNullOrEmpty(exp.title) ? "Dosya düştü" : exp.title;
            if (expiredReasonLabel != null)
            {
                string solNote = exp.revealSolution ? "\n\nÇözüm özeti gösterimi bu dava için açık." : "\n\nBu davada otomatik çözüm gösterimi kapalıdır.";
                expiredReasonLabel.text = exp.reason + solNote;
            }
            OpenModal(timeUpPreviewPanel);
        }

        private void ShowHudSilentNotice(string msg)
        {
            if (string.IsNullOrEmpty(msg) || hudSilentNoticeBar == null || hudSilentNoticeLabel == null) return;
            hudSilentNoticeLabel.text = msg;
            hudSilentNoticeBar.SetActive(true);
            hudSilentNoticeHideAt = Time.unscaledTime + 5.5f;
        }

        // === EKRAN AKIŞI METOTLARI ===

        private void ShowMainMenu()
        {
            ClearModals();
            if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
            if (hudPanel != null) hudPanel.SetActive(false);
            if (corkboardOverlayPanel != null) corkboardOverlayPanel.SetActive(false);
        }

        private void StartOfflineExploration()
        {
            if (networkClient != null && networkClient.IsInRoom)
            {
                networkClient.RequestLeaveRoomIntentional();
            }
            isLobbyInLiveNetworkMode = false;
            ClearModals();
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (hudPanel != null) hudPanel.SetActive(true);
            if (commDrawerPanel != null) commDrawerPanel.SetActive(false);
            explorationController?.EnterExploration();
        }

        private void StartLiveRoomExploration()
        {
            ClearModals();
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (hudPanel != null) hudPanel.SetActive(true);
            if (commDrawerPanel != null) commDrawerPanel.SetActive(false);
            explorationController?.EnterExploration();
        }

        private void ReturnToMainMenuConfirmed()
        {
            isLobbyInLiveNetworkMode = false;
            ClearModals();
            explorationController?.ExitToMainMenu();
            ShowMainMenu();
        }

        private void OpenModal(GameObject modal)
        {
            if (modal == null) return;
            if (modalStack.Count > 0 && modalStack.Peek() == modal) return;
            modal.SetActive(true);
            modal.transform.SetAsLastSibling();
            modalStack.Push(modal);
            if (explorationController != null && explorationController.IsInExplorationMode)
            {
                explorationController.SetExplorationControlsLocked(true);
            }
        }

        private void PopTopModal()
        {
            if (modalStack.Count == 0) return;
            GameObject top = modalStack.Pop();
            if (top != null) top.SetActive(false);

            if (modalStack.Count == 0 && explorationController != null && explorationController.IsInExplorationMode &&
                !explorationController.IsInspectingDocument && !explorationController.IsFocusingCorkboard)
            {
                explorationController.SetExplorationControlsLocked(false);
            }
        }

        private void ClearModals()
        {
            while (modalStack.Count > 0)
            {
                GameObject top = modalStack.Pop();
                if (top != null) top.SetActive(false);
            }
            if (characterSelectionPanel != null) characterSelectionPanel.Close();
            if (documentInspectorPanel != null) documentInspectorPanel.Close();
            if (tvPlayerPanel != null) tvPlayerPanel.Close();
        }

        private void HandleBackAction()
        {
            if (explorationController != null && explorationController.PlayerMotor != null && explorationController.PlayerMotor.IsDesktopCursorLocked)
            {
                explorationController.PlayerMotor.SetDesktopCursorLock(false);
                RefreshMouseLockLabel();
                return;
            }

            if (documentInspectorPanel != null && documentInspectorPanel.IsOpen)
            {
                documentInspectorPanel.FlushCurrentAnnotationsBeforeRelease();
                explorationController?.ReleaseHeldDocument();
                return;
            }

            if (tvPlayerPanel != null && tvPlayerPanel.IsOpen)
            {
                CloseTvPlayer();
                return;
            }

            if (explorationController != null && explorationController.IsFocusingCorkboard)
            {
                explorationController.ExitCorkboardFocus();
                return;
            }

            if (characterSelectionPanel != null && characterSelectionPanel.IsOpen)
            {
                characterSelectionPanel.Close();
                if (modalStack.Count > 0 && modalStack.Peek().name == "CharacterSelectionPanel")
                {
                    modalStack.Pop();
                }
                return;
            }

            if (modalStack.Count > 0)
            {
                if (modalStack.Peek() == lobbyPreviewPanel && isLobbyInLiveNetworkMode)
                {
                    LeaveLobbyClicked();
                    return;
                }
                PopTopModal();
                return;
            }

            if (commDrawerPanel != null && commDrawerPanel.activeSelf)
            {
                commDrawerPanel.SetActive(false);
                return;
            }

            if (explorationController != null && explorationController.IsInExplorationMode)
            {
                OpenSettings(true);
            }
        }

        private void OpenProfile()
        {
            UserSettingsData s = compositionRoot.Services.SettingsStore.Current;
            profileNicknameInput.text = s.Nickname;
            RefreshProfileCharacterVisual(s.SelectedCharacterId);
            profileFeedbackText.text = string.Empty;
            OpenModal(profilePanel);
        }

        private void RefreshProfileCharacterVisual(string characterId)
        {
            DetectiveCharacterDefinition def = compositionRoot.Services.CharacterCatalog.GetById(characterId);
            if (def == null) return;
            profileCharNameText.text = $"{def.DisplayName}\n{def.ArchetypeLabel}";
            if (def.PortraitSprite != null)
            {
                profilePortraitImage.sprite = def.PortraitSprite;
                profilePortraitImage.color = Color.white;
            }
            else
            {
                profilePortraitImage.sprite = UiFactory.GetSolidSprite();
                profilePortraitImage.color = def.PrimaryGarmentColor;
            }
        }

        private void SaveProfile()
        {
            UpdateSetting(s => s.Nickname = profileNicknameInput.text);
            profileFeedbackText.text = "Profil kaydedildi.";
        }

        private void OpenCharacterSelection(bool fromLobby)
        {
            UserSettingsData s = compositionRoot.Services.SettingsStore.Current;
            string currentCharId = s.SelectedCharacterId;
            var reserved = new Dictionary<string, string>();

            if (fromLobby && isLobbyInLiveNetworkMode && networkClient != null && networkClient.LatestSnapshot != null)
            {
                RoomStateSnapshotDto snap = networkClient.LatestSnapshot;
                for (int i = 0; i < snap.members.Count; i++)
                {
                    RoomMemberStateDto m = snap.members[i];
                    if (m.memberId == networkClient.LocalMemberId)
                    {
                        currentCharId = m.characterId;
                    }
                    else if (!string.IsNullOrEmpty(m.characterId))
                    {
                        reserved[m.characterId] = m.nickname;
                    }
                }
            }
            else if (fromLobby && lobbySimulateBusyAndUnready)
            {
                LobbySeatPreview[] seats = DeveloperPreviewData.CreateSampleLobbySeats(s.Nickname, s.SelectedCharacterId, true);
                for (int i = 0; i < seats.Length; i++)
                {
                    if (seats[i].IsOccupied && !seats[i].IsLocalPlayer && !string.IsNullOrEmpty(seats[i].CharacterId))
                    {
                        reserved[seats[i].CharacterId] = seats[i].Nickname;
                    }
                }
            }

            characterSelectionPanel.Open(currentCharId, reserved);
            GameObject panelGo = safeAreaRoot.Find("CharacterSelectionPanel")?.gameObject;
            if (panelGo != null)
            {
                panelGo.transform.SetAsLastSibling();
                modalStack.Push(panelGo);
            }
        }

        private void HandleCharacterConfirmed(string characterId)
        {
            if (modalStack.Count > 0 && modalStack.Peek().name == "CharacterSelectionPanel")
            {
                modalStack.Pop();
            }

            if (isLobbyInLiveNetworkMode && networkClient != null && networkClient.IsInRoom)
            {
                // Canlı odada sunucuya atomik karakter seçim isteği gönderilir; onaylanana kadar eski seçim sunucuda korunur
                networkClient.RequestSelectCharacter(characterId);
                return;
            }

            UpdateSetting(s => s.SelectedCharacterId = characterId);
            RefreshProfileCharacterVisual(characterId);
            RefreshLobbySeats();
        }

        private void SetCreateVisibility(bool isPrivate)
        {
            createRoomIsPrivate = isPrivate;
            createVisibilityText.text = isPrivate
                ? "Oda türü: Özel (Şifreli · Açık odalar aramasında görünmez)"
                : "Oda türü: Herkese Açık (Genel listede görünür)";
            createPasswordGroup.SetActive(isPrivate);
        }

        private void ToggleCreatePasswordVisibility()
        {
            createPasswordVisible = !createPasswordVisible;
            createPasswordInput.SetPasswordMode(!createPasswordVisible);
        }

        private void ChangeCreateCapacity(int delta)
        {
            createMaxPlayers = Mathf.Clamp(createMaxPlayers + delta, 2, 6);
            createMaxPlayersText.text = $"Oyuncu Sınırı: {createMaxPlayers} kişi";
        }

        private void CycleCreateDuration()
        {
            if (createDurationSeconds == 7200)
            {
                createDurationSeconds = 10800;
                createDurationText.text = "Oturum Süresi: 3 Saat (10800 sn)";
            }
            else if (createDurationSeconds == 10800)
            {
                createDurationSeconds = 0;
                createDurationText.text = "Oturum Süresi: Serbest Keşif (Süresiz)";
            }
            else
            {
                createDurationSeconds = 7200;
                createDurationText.text = "Oturum Süresi: 2 Saat (7200 sn)";
            }
        }

        private void ShowJoinPreviewState(JoinCodePreviewState state)
        {
            joinStatusText.text = $"[Önizleme] {JoinCodeValidator.GetPreviewStateMessage(state)}";
            joinStatusText.color = state == JoinCodePreviewState.None ? ColorPalette.Brass : ColorPalette.WarningBurgundy;
        }

        private void RefreshPublicRoomsList()
        {
            if (publicRoomsListContent == null) return;
            for (int i = publicRoomsListContent.childCount - 1; i >= 0; i--)
            {
                Destroy(publicRoomsListContent.GetChild(i).gameObject);
            }

            int shown = 0;

            // 1. Canlı sunucudan gelen açık odalar
            if (livePublicRooms != null)
            {
                for (int i = 0; i < livePublicRooms.Count; i++)
                {
                    PublicRoomListingDto r = livePublicRooms[i];
                    if (publicRoomsJoinableOnly && !r.isJoinable) continue;
                    shown++;
                    string capturedCode = r.roomCode;
                    CreatePublicRoomRowUi(
                        $"{r.caseTitle} [{r.roomCode}]",
                        r.language,
                        r.currentPlayers,
                        r.maxPlayers,
                        r.statusLabel,
                        r.isJoinable,
                        isSample: false,
                        onJoin: () =>
                        {
                            string prefChar = compositionRoot.Services.SettingsStore.Current.SelectedCharacterId;
                            networkClient?.RequestJoinRoom(capturedCode, string.Empty, prefChar);
                        });
                }
            }

            // 2. Geliştirici örnek satırları (açıksa)
            if (IsDevFeaturesEnabled && publicRoomsShowDevSamples)
            {
                PublicRoomSampleRow[] samples = DeveloperPreviewData.CreateSamplePublicRooms();
                for (int i = 0; i < samples.Length; i++)
                {
                    PublicRoomSampleRow s = samples[i];
                    if (publicRoomsJoinableOnly && !s.IsJoinable) continue;
                    shown++;
                    CreatePublicRoomRowUi(s.CaseLabel, s.Language, s.CurrentPlayers, s.MaxPlayers, s.StatusLabel, s.IsJoinable, isSample: true, onJoin: null);
                }
            }

            publicRoomsEmptyText.gameObject.SetActive(shown == 0);
        }

        private void CreatePublicRoomRowUi(string title, string lang, int cur, int max, string status, bool joinable, bool isSample, Action onJoin)
        {
            RectTransform rowRt = UiFactory.CreatePanel(publicRoomsListContent, "RoomRow", ColorPalette.CharcoalElevated, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            rowRt.gameObject.AddComponent<LayoutElement>().minHeight = 72f;
            HorizontalLayoutGroup hlg = rowRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(18, 18, 8, 8);
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleLeft;

            UiFactory.CreateText(rowRt, "Case", title, 18f, ColorPalette.OffWhite, UiTextAlign.MiddleLeft, true).gameObject.AddComponent<LayoutElement>().flexibleWidth = 2f;
            UiFactory.CreateText(rowRt, "Lang", $"Dil: {lang}", 17f, ColorPalette.MutedOffWhite, UiTextAlign.Center).gameObject.AddComponent<LayoutElement>().minWidth = 90f;
            UiFactory.CreateText(rowRt, "Cap", $"{cur}/{max}", 18f, ColorPalette.Brass, UiTextAlign.Center).gameObject.AddComponent<LayoutElement>().minWidth = 76f;
            UiFactory.CreateText(rowRt, "St", status, 17f, joinable ? ColorPalette.OffWhite : ColorPalette.WarningBurgundy, UiTextAlign.Center).gameObject.AddComponent<LayoutElement>().minWidth = 145f;

            string btnText = isSample ? "Örnek" : (joinable ? "Katıl" : "Dolu");
            Button joinBtn = UiFactory.CreateButton(rowRt, "JoinBtn", btnText, joinable && !isSample ? ColorPalette.Brass : ColorPalette.DisabledSurface, joinable && !isSample ? ColorPalette.Charcoal : ColorPalette.OffWhite, onJoin, 54f, 18f);
            joinBtn.interactable = joinable && !isSample;
            joinBtn.GetComponent<LayoutElement>().minWidth = 145f;
        }

        private void OpenOfflineLobbyPreview()
        {
            isLobbyInLiveNetworkMode = false;
            lobbyLocalReady = true;
            RefreshLobbySeats();
            OpenModal(lobbyPreviewPanel);
        }

        private void ToggleLobbyReadyClicked()
        {
            if (isLobbyInLiveNetworkMode && networkClient != null && networkClient.IsInRoom && networkClient.LatestSnapshot != null)
            {
                bool currentReady = false;
                for (int i = 0; i < networkClient.LatestSnapshot.members.Count; i++)
                {
                    if (networkClient.LatestSnapshot.members[i].memberId == networkClient.LocalMemberId)
                    {
                        currentReady = networkClient.LatestSnapshot.members[i].isReady;
                        break;
                    }
                }
                networkClient.RequestSetReady(!currentReady);
                return;
            }

            lobbyLocalReady = !lobbyLocalReady;
            RefreshLobbySeats();
        }

        private void LobbyPrimaryStartClicked()
        {
            if (isLobbyInLiveNetworkMode && networkClient != null && networkClient.IsInRoom)
            {
                networkClient.RequestStartSession();
                return;
            }

            StartOfflineExploration();
        }

        private void LeaveLobbyClicked()
        {
            if (isLobbyInLiveNetworkMode && networkClient != null && networkClient.IsInRoom)
            {
                networkClient.RequestLeaveRoomIntentional();
            }
            isLobbyInLiveNetworkMode = false;
            PopTopModal();
        }

        private void RefreshLobbySeats()
        {
            if (lobbySeatsContainer == null) return;
            for (int i = lobbySeatsContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(lobbySeatsContainer.GetChild(i).gameObject);
            }

            if (isLobbyInLiveNetworkMode && networkClient != null && networkClient.LatestSnapshot != null)
            {
                RoomStateSnapshotDto snap = networkClient.LatestSnapshot;
                string durTxt = snap.durationSeconds <= 0 ? "Serbest" : $"{snap.durationSeconds / 60} dk";
                string visTxt = snap.isPublic ? "Açık Oda" : "Özel Oda";
                lobbyBadgeText.text = $"CANLI ODA · Kod: {snap.roomCode} · {visTxt} · Süre: {durTxt} · Oyuncu: {snap.members.Count}/{snap.maxPlayers}";

                bool isLocalManager = snap.managerMemberId == networkClient.LocalMemberId;
                bool allReady = snap.members.Count > 0;
                for (int mIdx = 0; mIdx < snap.members.Count; mIdx++)
                {
                    if (!snap.members[mIdx].isReady || !snap.members[mIdx].isConnected) allReady = false;
                }

                if (lobbyStartOrExploreBtn != null)
                {
                    lobbyStartOrExploreBtn.interactable = isLocalManager && allReady;
                    UiLabel startLbl = lobbyStartOrExploreBtn.GetComponentInChildren<UiLabel>();
                    if (startLbl != null)
                    {
                        startLbl.text = isLocalManager
                            ? (allReady ? "Soruşturmayı Başlat" : "Herkesin Hazır Olması Bekleniyor")
                            : "Yöneticinin Başlatması Bekleniyor";
                    }
                }

                for (int seat = 0; seat < 6; seat++)
                {
                    RoomMemberStateDto occupant = null;
                    for (int k = 0; k < snap.members.Count; k++)
                    {
                        if (snap.members[k].seatIndex == seat) { occupant = snap.members[k]; break; }
                    }

                    bool lockedByCap = seat >= snap.maxPlayers;
                    Color bg = occupant != null ? ColorPalette.CharcoalElevated : new Color(0.11f, 0.13f, 0.14f, 0.65f);
                    RectTransform cell = UiFactory.CreatePanel(lobbySeatsContainer, $"LiveSeat_{seat}", bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                    VerticalLayoutGroup vlg = cell.gameObject.AddComponent<VerticalLayoutGroup>();
                    vlg.padding = new RectOffset(14, 14, 10, 10);
                    vlg.spacing = 4f;

                    if (occupant != null)
                    {
                        string tags = (occupant.memberId == networkClient.LocalMemberId ? " (Siz)" : "") + (occupant.isManager ? " [Yönetici]" : "");
                        UiFactory.CreateText(cell, "Name", occupant.nickname + tags, 18f, ColorPalette.OffWhite, UiTextAlign.MiddleLeft, true).gameObject.AddComponent<LayoutElement>().minHeight = 26f;

                        DetectiveCharacterDefinition def = compositionRoot.Services.CharacterCatalog.GetById(occupant.characterId);
                        string charName = def != null ? def.DisplayName : occupant.characterId;
                        UiFactory.CreateText(cell, "Char", charName, 16f, ColorPalette.MutedOffWhite).gameObject.AddComponent<LayoutElement>().minHeight = 22f;

                        string stTxt = !occupant.isConnected ? "Bağlantı koptu (120 sn korunuyor)" : (occupant.isReady ? "Hazır" : "Hazır Değil");
                        Color stCol = occupant.isConnected && occupant.isReady ? ColorPalette.Brass : ColorPalette.WarningBurgundy;
                        UiFactory.CreateText(cell, "Ready", stTxt, 15f, stCol, UiTextAlign.MiddleLeft, true).gameObject.AddComponent<LayoutElement>().minHeight = 22f;
                    }
                    else
                    {
                        string emptyTitle = lockedByCap ? $"Koltuk {seat + 1} · Kapalı" : $"Koltuk {seat + 1} · Boş";
                        UiFactory.CreateText(cell, "Empty", emptyTitle, 18f, ColorPalette.DisabledText, UiTextAlign.MiddleLeft, true).gameObject.AddComponent<LayoutElement>().minHeight = 26f;
                    }
                }
                return;
            }

            // Yerel Önizleme Modu
            lobbyBadgeText.text = "YEREL ÖNİZLEME · Davet Kodu: YEREL-0000 · Mikrofon: Çevrim dışı";
            if (lobbyStartOrExploreBtn != null)
            {
                lobbyStartOrExploreBtn.interactable = true;
                UiLabel startLbl = lobbyStartOrExploreBtn.GetComponentInChildren<UiLabel>();
                if (startLbl != null) startLbl.text = "Odayı Keşfet";
            }

            UserSettingsData s = compositionRoot.Services.SettingsStore.Current;
            LobbySeatPreview[] seats = DeveloperPreviewData.CreateSampleLobbySeats(s.Nickname, s.SelectedCharacterId, IsDevFeaturesEnabled && lobbySimulateBusyAndUnready);
            seats[0].IsReady = lobbyLocalReady;

            for (int i = 0; i < seats.Length; i++)
            {
                LobbySeatPreview seat = seats[i];
                Color bg = seat.IsOccupied ? ColorPalette.CharcoalElevated : new Color(0.11f, 0.13f, 0.14f, 0.65f);
                RectTransform cell = UiFactory.CreatePanel(lobbySeatsContainer, $"Seat_{i}", bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                VerticalLayoutGroup vlg = cell.gameObject.AddComponent<VerticalLayoutGroup>();
                vlg.padding = new RectOffset(14, 14, 10, 10);
                vlg.spacing = 4f;

                string seatTitle = seat.IsOccupied ? $"{seat.Nickname}{(seat.IsLocalPlayer ? " (Siz)" : "")}" : $"Koltuk {i + 1} · Boş";
                UiFactory.CreateText(cell, "SeatName", seatTitle, 19f, seat.IsOccupied ? ColorPalette.OffWhite : ColorPalette.MutedOffWhite, UiTextAlign.MiddleLeft, true).gameObject.AddComponent<LayoutElement>().minHeight = 28f;

                if (seat.IsOccupied)
                {
                    DetectiveCharacterDefinition def = compositionRoot.Services.CharacterCatalog.GetById(seat.CharacterId);
                    string charName = def != null ? def.DisplayName : seat.CharacterId;
                    string readyTxt = seat.IsReady ? "Hazır" : "Hazır Değil";
                    Color readyCol = seat.IsReady ? ColorPalette.Brass : ColorPalette.WarningBurgundy;
                    UiFactory.CreateText(cell, "SeatChar", $"{charName} · Mik: Çevrim dışı", 16f, ColorPalette.MutedOffWhite).gameObject.AddComponent<LayoutElement>().minHeight = 24f;
                    UiFactory.CreateText(cell, "SeatReady", $"Durum: {readyTxt}", 16f, readyCol, UiTextAlign.MiddleLeft, true).gameObject.AddComponent<LayoutElement>().minHeight = 24f;
                }
                else
                {
                    UiFactory.CreateText(cell, "EmptyHint", "Oyuncu bekleniyor", 16f, ColorPalette.DisabledText).gameObject.AddComponent<LayoutElement>().minHeight = 24f;
                }
            }
        }

        private void OpenSettings(bool fromExploration)
        {
            settingsTitlePauseBadge.SetActive(fromExploration);
            settingsReturnMenuButton.gameObject.SetActive(fromExploration);
            OpenModal(settingsPausePanel);
        }

        private void SetQualityTier(GraphicsQualityTier tier)
        {
            UpdateSetting(s => s.QualityTier = tier);
            if (settingsQualityValue != null)
            {
                settingsQualityValue.text = $"Grafik Kalitesi: {GetQualityLabel(tier)}";
            }
        }

        private static string GetQualityLabel(GraphicsQualityTier tier)
        {
            switch (tier)
            {
                case GraphicsQualityTier.Low: return "Düşük";
                case GraphicsQualityTier.High: return "Yüksek";
                default: return "Orta";
            }
        }

        private void UpdateSetting(Action<UserSettingsData> mutator)
        {
            UserSettingsData copy = JsonUtility.FromJson<UserSettingsData>(JsonUtility.ToJson(compositionRoot.Services.SettingsStore.Current));
            mutator(copy);
            compositionRoot.Services.SettingsStore.Save(copy);
        }

        private void ToggleCommDrawer()
        {
            if (commDrawerPanel != null)
            {
                commDrawerPanel.SetActive(!commDrawerPanel.activeSelf);
            }
        }

        private void HandleFocusTargetChanged(IInteractable target)
        {
            if (hudInteractButton == null) return;
            bool hasTarget = target != null && target.CanInteract;
            hudInteractButton.gameObject.SetActive(hasTarget);
            if (hasTarget && hudInteractLabel != null)
            {
                hudInteractLabel.text = target.ActionPrompt;
            }
        }

        private void HandleDocumentOpened(InspectableDocument doc)
        {
            if (hudPanel != null) hudPanel.SetActive(false);
            documentInspectorPanel?.Open(doc);
        }

        private void HandleDocumentClosed()
        {
            documentInspectorPanel?.Close();
            if (hudPanel != null && explorationController != null && explorationController.IsInExplorationMode)
            {
                hudPanel.SetActive(true);
            }
        }

        private void HandleCorkboardFocused()
        {
            if (hudPanel != null) hudPanel.SetActive(false);
            if (corkboardOverlayPanel != null) corkboardOverlayPanel.SetActive(true);
        }

        private void HandleCorkboardExited()
        {
            if (corkboardOverlayPanel != null) corkboardOverlayPanel.SetActive(false);
            if (hudPanel != null && explorationController != null && explorationController.IsInExplorationMode)
            {
                hudPanel.SetActive(true);
            }
        }

        private void HandleTvOpened(OfficeTvInteractable tv)
        {
            if (hudPanel != null) hudPanel.SetActive(false);
            tvPlayerPanel?.Open(tv);
        }

        private void CloseTvPlayer()
        {
            tvPlayerPanel?.Close();
            explorationController?.CloseTvFullscreen();
            if (hudPanel != null && explorationController != null && explorationController.IsInExplorationMode)
            {
                hudPanel.SetActive(true);
            }
        }

        private void HandleCameraModeChanged(CameraViewMode mode)
        {
            if (skipTransitionBar != null)
            {
                skipTransitionBar.SetActive(mode == CameraViewMode.TransitionToFirstPerson);
            }
            if (hudThirdPersonButton != null)
            {
                UiLabel lbl = hudThirdPersonButton.GetComponentInChildren<UiLabel>();
                if (lbl != null)
                {
                    lbl.text = mode == CameraViewMode.ThirdPersonSelfVerify ? "1. Şahıs (V)" : "Dış Görünüm (V)";
                }
            }
        }

        private void HandleSeatedChanged(bool seated)
        {
            if (hudStandUpButton != null)
            {
                hudStandUpButton.gameObject.SetActive(seated);
            }
        }

        private void ToggleMouseLookLock()
        {
            if (explorationController == null || explorationController.PlayerMotor == null) return;
            explorationController.PlayerMotor.ToggleDesktopCursorLock();
            RefreshMouseLockLabel();
        }

        private void RefreshMouseLockLabel()
        {
            if (hudMouseLockButton == null || explorationController == null || explorationController.PlayerMotor == null) return;
            UiLabel lbl = hudMouseLockButton.GetComponentInChildren<UiLabel>();
            if (lbl != null)
            {
                lbl.text = explorationController.PlayerMotor.IsDesktopCursorLocked ? "İmleç Aç (Esc)" : "Fare Bakışı (L)";
            }
        }

        private void ToggleThirdPersonView()
        {
            explorationController?.ToggleThirdPersonSelfVerification();
        }
    }
}
