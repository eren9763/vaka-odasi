using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VakaOdasi.Core;
using VakaOdasi.Data;
using VakaOdasi.Interaction;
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

        private readonly Stack<GameObject> modalStack = new Stack<GameObject>();

        // Ana ekranlar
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

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private GameObject devPreviewPanel;
#endif

        private CharacterSelectionPanel characterSelectionPanel;
        private DocumentInspectorPanel documentInspectorPanel;
        private TvPlayerPanel tvPlayerPanel;

        // Dinamik UI referansları
        private TextMeshProUGUI mainTitleText;
        private TextMeshProUGUI mainSubtitleText;
        private TMP_InputField profileNicknameInput;
        private Image profilePortraitImage;
        private TextMeshProUGUI profileCharNameText;
        private TextMeshProUGUI profileFeedbackText;

        private TMP_InputField createPasswordInput;
        private GameObject createPasswordGroup;
        private bool createRoomIsPrivate;
        private bool createPasswordVisible;
        private int createMaxPlayers = 6;
        private TextMeshProUGUI createMaxPlayersText;
        private TextMeshProUGUI createVisibilityText;

        private TMP_InputField joinCodeInput;
        private TMP_InputField joinPasswordInput;
        private TextMeshProUGUI joinStatusText;

        private bool publicRoomsJoinableOnly;
        private bool publicRoomsShowDevSamples;
        private Transform publicRoomsListContent;
        private TextMeshProUGUI publicRoomsEmptyText;

        private bool lobbyLocalReady = true;
        private bool lobbySimulateBusyAndUnready = true;
        private Transform lobbySeatsContainer;

        private TextMeshProUGUI hudClockLabel;
        private TextMeshProUGUI hudTeamLabel;
        private Button hudInteractButton;
        private TextMeshProUGUI hudInteractLabel;
        private VirtualThumbstick thumbstick;
        private LookTouchPad lookPad;

        private TextMeshProUGUI settingsQualityValue;
        private Button settingsReturnMenuButton;
        private GameObject settingsTitlePauseBadge;

        private bool isUiBuilt;

        public void BindReferences(AppCompositionRoot root, RoomExplorationController exploration, CharacterPreviewRig rig, RectTransform safeRoot)
        {
            compositionRoot = root;
            explorationController = exploration;
            characterPreviewRig = rig;
            safeAreaRoot = safeRoot;
        }

        private void Start()
        {
            if (compositionRoot == null) compositionRoot = FindFirstObjectByType<AppCompositionRoot>();
            if (explorationController == null) explorationController = FindFirstObjectByType<RoomExplorationController>();
            if (characterPreviewRig == null) characterPreviewRig = FindFirstObjectByType<CharacterPreviewRig>();

            if (compositionRoot != null) compositionRoot.InitializeIfNeeded();
            BuildAllUiIfNeeded();
            BindExplorationEvents();
            ShowMainMenu();
        }

        private void OnDestroy()
        {
            UnbindExplorationEvents();
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                // Android geri tuşu Unity Input System'de Escape olarak gelir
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
            documentInspectorPanel.BuildUi(safeAreaRoot);
            documentInspectorPanel.OnReleaseRequested += () => explorationController?.ReleaseHeldDocument();

            tvPlayerPanel = gameObject.AddComponent<TvPlayerPanel>();
            tvPlayerPanel.BuildUi(safeAreaRoot);
            tvPlayerPanel.OnCloseRequested += CloseTvPlayer;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            BuildDeveloperPreviewPanel();
#endif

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

            // Sol koyu sade şerit (sağ tarafta 3D büro kesintisiz görünür)
            RectTransform leftRail = UiFactory.CreatePanel(rt, "LeftRail", new Color(0.090f, 0.106f, 0.114f, 0.90f), new Vector2(0f, 0f), new Vector2(0.36f, 1f), Vector2.zero, Vector2.zero);
            VerticalLayoutGroup vlg = leftRail.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(36, 36, 48, 36);
            vlg.spacing = 16f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandHeight = false;

            string title = compositionRoot.Services.BrandConfig.GameTitle;
            string subtitle = compositionRoot.Services.BrandConfig.Subtitle;

            mainTitleText = UiFactory.CreateText(leftRail, "BrandTitle", title, 48f, ColorPalette.OffWhite, TextAlignmentOptions.Left, FontStyles.Bold);
            mainTitleText.gameObject.AddComponent<LayoutElement>().minHeight = 68f;

            mainSubtitleText = UiFactory.CreateText(leftRail, "BrandSubtitle", subtitle, 20f, ColorPalette.Brass, TextAlignmentOptions.Left);
            mainSubtitleText.gameObject.AddComponent<LayoutElement>().minHeight = 36f;

            // İnce ayırıcı çizgi
            RectTransform divider = UiFactory.CreatePanel(leftRail, "Divider", ColorPalette.BrassDim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            divider.gameObject.AddComponent<LayoutElement>().minHeight = 2f;

            // Ana eylem: Odayı Keşfet
            UiFactory.CreateButton(leftRail, "ExploreRoomBtn", "Odayı Keşfet", ColorPalette.Brass, ColorPalette.Charcoal, StartRoomExploration, 84f, 26f);
            UiFactory.CreateButton(leftRail, "CreateRoomBtn", "Oda Kur", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => OpenModal(createRoomPanel), 74f, 23f);
            UiFactory.CreateButton(leftRail, "JoinCodeBtn", "Kodla Katıl", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => OpenModal(joinCodePanel), 74f, 23f);
            UiFactory.CreateButton(leftRail, "PublicRoomsBtn", "Açık Odalar", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => { RefreshPublicRoomsList(); OpenModal(publicRoomsPanel); }, 74f, 23f);

            TextMeshProUGUI stageFoot = UiFactory.CreateText(leftRail, "StageNote", $"{compositionRoot.Services.BrandConfig.StageLabel} · Çevrim dışı yerel keşif", 16f, ColorPalette.MutedOffWhite, TextAlignmentOptions.BottomLeft);
            LayoutElement footLe = stageFoot.gameObject.AddComponent<LayoutElement>();
            footLe.flexibleHeight = 1f;
            footLe.minHeight = 32f;

            // Sağ üst köşe: Profil, Ayarlar ve (sadece dev derlemede) Geliştirici
            RectTransform cornerBar = UiFactory.CreatePanel(rt, "CornerActions", Color.clear, new Vector2(0.62f, 1f), new Vector2(1f, 1f), new Vector2(0f, -96f), new Vector2(-24f, -18f));
            HorizontalLayoutGroup cornerLayout = cornerBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            cornerLayout.spacing = 12f;
            cornerLayout.childAlignment = TextAnchor.MiddleRight;
            cornerLayout.childControlHeight = true;
            cornerLayout.childControlWidth = false;

            Button profBtn = UiFactory.CreateButton(cornerBar, "ProfileBtn", "Profil", ColorPalette.CharcoalPanel, ColorPalette.OffWhite, OpenProfile, 68f, 21f);
            profBtn.GetComponent<LayoutElement>().minWidth = 148f;

            Button setBtn = UiFactory.CreateButton(cornerBar, "SettingsBtn", "Ayarlar", ColorPalette.CharcoalPanel, ColorPalette.OffWhite, () => OpenSettings(false), 68f, 21f);
            setBtn.GetComponent<LayoutElement>().minWidth = 148f;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Button devBtn = UiFactory.CreateButton(cornerBar, "DevPreviewBtn", "Geliştirici", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => OpenModal(devPreviewPanel), 68f, 20f);
            devBtn.GetComponent<LayoutElement>().minWidth = 165f;
#endif
        }

        private void BuildProfilePanel()
        {
            RectTransform panel = CreateModalFrame("ProfilePanel", "PROFİL · YEREL KAYIT", out Transform body);
            profilePanel = panel.gameObject;

            UiFactory.CreateText(body, "AuthNote", "Takma ad ve karakter seçimi yalnızca bu cihazda saklanır. Gerçek kimlik doğrulaması değildir.", 19f, ColorPalette.MutedOffWhite);

            UiFactory.CreateText(body, "NickLabel", "Takma Ad", 21f, ColorPalette.Brass, TextAlignmentOptions.Left, FontStyles.Bold);
            profileNicknameInput = UiFactory.CreateInputField(body, "NicknameInput", "Takma adınızı girin...");
            profileNicknameInput.characterLimit = 20;

            // Seçili karakter özeti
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

            profileCharNameText = UiFactory.CreateText(charRow.transform, "CharSummary", "Selin Kaya", 22f, ColorPalette.OffWhite, TextAlignmentOptions.MidlineLeft);
            LayoutElement csLe = profileCharNameText.gameObject.AddComponent<LayoutElement>();
            csLe.minWidth = 360f;
            csLe.flexibleWidth = 1f;

            Button changeCharBtn = UiFactory.CreateButton(charRow.transform, "ChangeCharBtn", "Karakter Seç", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => OpenCharacterSelection(false), 70f, 21f);
            changeCharBtn.GetComponent<LayoutElement>().minWidth = 220f;

            profileFeedbackText = UiFactory.CreateText(body, "Feedback", string.Empty, 19f, ColorPalette.Brass);
            UiFactory.CreateButton(body, "SaveProfileBtn", "Yerel Profili Kaydet", ColorPalette.Brass, ColorPalette.Charcoal, SaveProfile, 76f, 23f);

            profilePanel.SetActive(false);
        }

        private void BuildCreateRoomPanel()
        {
            RectTransform panel = CreateModalFrame("CreateRoomPanel", "ODA KUR", out Transform body);
            createRoomPanel = panel.gameObject;

            UiFactory.CreateText(body, "OfflineBanner", "Aşama 1 yerel prototipte gerçek oda kurma kapalıdır. Tasarımı incelemek için Bekleme Odası Önizlemesini açabilirsiniz.", 19f, ColorPalette.Brass);

            // Herkese açık / Özel seçimi
            GameObject visRow = new GameObject("VisibilityRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            visRow.transform.SetParent(body, false);
            visRow.GetComponent<LayoutElement>().minHeight = 72f;
            HorizontalLayoutGroup vHlg = visRow.GetComponent<HorizontalLayoutGroup>();
            vHlg.spacing = 14f;
            vHlg.childControlWidth = true;
            vHlg.childForceExpandWidth = true;

            UiFactory.CreateButton(visRow.transform, "PublicOpt", "Herkese Açık", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => SetCreateVisibility(false), 68f, 21f);
            UiFactory.CreateButton(visRow.transform, "PrivateOpt", "Özel Oda (Şifreli)", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => SetCreateVisibility(true), 68f, 21f);
            createVisibilityText = UiFactory.CreateText(body, "VisibilityStatus", "Oda türü: Herkese Açık", 20f, ColorPalette.OffWhite);

            // Özel oda şifre alanı + göster/gizle
            GameObject pwdGroup = new GameObject("PasswordGroup", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            pwdGroup.transform.SetParent(body, false);
            pwdGroup.GetComponent<LayoutElement>().minHeight = 72f;
            HorizontalLayoutGroup pHlg = pwdGroup.GetComponent<HorizontalLayoutGroup>();
            pHlg.spacing = 12f;
            pHlg.childControlWidth = true;
            createPasswordGroup = pwdGroup;

            createPasswordInput = UiFactory.CreateInputField(pwdGroup.transform, "RoomPassword", "Özel oda şifresi...", 70f, TMP_InputField.ContentType.Password);
            createPasswordInput.gameObject.GetComponent<LayoutElement>().flexibleWidth = 1f;
            Button togglePwdBtn = UiFactory.CreateButton(pwdGroup.transform, "TogglePwd", "Göster / Gizle", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, ToggleCreatePasswordVisibility, 70f, 19f);
            togglePwdBtn.GetComponent<LayoutElement>().minWidth = 190f;
            createPasswordGroup.SetActive(false);

            // Oyuncu sınırı (en çok 6)
            GameObject capRow = new GameObject("CapacityRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            capRow.transform.SetParent(body, false);
            capRow.GetComponent<LayoutElement>().minHeight = 70f;
            HorizontalLayoutGroup cHlg = capRow.GetComponent<HorizontalLayoutGroup>();
            cHlg.spacing = 14f;
            cHlg.childAlignment = TextAnchor.MiddleLeft;
            cHlg.childControlWidth = false;

            createMaxPlayersText = UiFactory.CreateText(capRow.transform, "CapLabel", "Oyuncu Sınırı: 6 kişi (En çok 6)", 21f, ColorPalette.OffWhite, TextAlignmentOptions.MidlineLeft);
            createMaxPlayersText.gameObject.AddComponent<LayoutElement>().minWidth = 360f;
            Button minusCap = UiFactory.CreateButton(capRow.transform, "MinusCap", "−", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => ChangeCreateCapacity(-1), 64f, 26f);
            minusCap.GetComponent<LayoutElement>().minWidth = 76f;
            Button plusCap = UiFactory.CreateButton(capRow.transform, "PlusCap", "+", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => ChangeCreateCapacity(1), 64f, 26f);
            plusCap.GetComponent<LayoutElement>().minWidth = 76f;

            // Dava seçimi ve süre bilgisi (boş katalog)
            string emptyCatalogMsg = compositionRoot.Services.EntitlementService.EmptyCatalogMessage;
            UiFactory.CreateText(body, "CaseSelectionInfo", $"Dava Seçimi: {emptyCatalogMsg}   |   Tahmini Süre: —", 21f, ColorPalette.WarningBurgundy, TextAlignmentOptions.Left, FontStyles.Bold);

            // Gerçek oda kurma devre dışı + ayrı Bekleme Odası Önizleme eylemi
            GameObject actionRow = new GameObject("ActionRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            actionRow.transform.SetParent(body, false);
            actionRow.GetComponent<LayoutElement>().minHeight = 78f;
            HorizontalLayoutGroup aHlg = actionRow.GetComponent<HorizontalLayoutGroup>();
            aHlg.spacing = 16f;
            aHlg.childControlWidth = true;
            aHlg.childForceExpandWidth = true;

            Button disabledCreate = UiFactory.CreateButton(actionRow.transform, "DisabledCreateBtn", "Odayı Kur (Çevrim Dışı)", ColorPalette.DisabledSurface, ColorPalette.DisabledText, null, 74f, 22f);
            disabledCreate.interactable = false;

            UiFactory.CreateButton(actionRow.transform, "PreviewLobbyBtn", "Bekleme Odasını Önizle", ColorPalette.Brass, ColorPalette.Charcoal, OpenLobbyPreview, 74f, 22f);

            createRoomPanel.SetActive(false);
        }

        private void BuildJoinCodePanel()
        {
            RectTransform panel = CreateModalFrame("JoinCodePanel", "KODLA KATIL", out Transform body);
            joinCodePanel = panel.gameObject;

            UiFactory.CreateText(body, "JoinNote", "Oda numarası ve şifre ayrı alanlardadır. Aşama 1'de canlı ağ isteği gönderilmez.", 19f, ColorPalette.MutedOffWhite);

            joinCodeInput = UiFactory.CreateInputField(body, "RoomCodeInput", "Oda Numarası (örn. VK4829)");
            joinPasswordInput = UiFactory.CreateInputField(body, "RoomPasswordInput", "Oda Şifresi (varsa)", 72f, TMP_InputField.ContentType.Password);

            joinStatusText = UiFactory.CreateText(body, "JoinStatus", "Durum: Yerel doğrulama hazır (canlı istek kapalı).", 20f, ColorPalette.OffWhite);
            joinStatusText.gameObject.AddComponent<LayoutElement>().minHeight = 52f;

            UiFactory.CreateButton(body, "ValidateJoinBtn", "Biçimi Doğrula (Canlı İstek Göndermez)", ColorPalette.Brass, ColorPalette.Charcoal, ValidateJoinInput, 74f, 22f);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            UiFactory.CreateText(body, "DevJoinStatesTitle", "Geliştirici Durum Önizlemesi:", 19f, ColorPalette.Brass, TextAlignmentOptions.Left, FontStyles.Bold);
            GameObject devStatesRow = new GameObject("DevJoinStatesRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            devStatesRow.transform.SetParent(body, false);
            devStatesRow.GetComponent<LayoutElement>().minHeight = 68f;
            HorizontalLayoutGroup dHlg = devStatesRow.GetComponent<HorizontalLayoutGroup>();
            dHlg.spacing = 8f;
            dHlg.childControlWidth = true;
            dHlg.childForceExpandWidth = true;

            UiFactory.CreateButton(devStatesRow.transform, "StEmpty", "Boş", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => ShowJoinPreviewState(JoinCodePreviewState.EmptyField), 64f, 18f);
            UiFactory.CreateButton(devStatesRow.transform, "StFmt", "Hatalı Biçim", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => ShowJoinPreviewState(JoinCodePreviewState.InvalidFormat), 64f, 18f);
            UiFactory.CreateButton(devStatesRow.transform, "StFull", "Dolu Oda", ColorPalette.WarningBurgundy, ColorPalette.OffWhite, () => ShowJoinPreviewState(JoinCodePreviewState.RoomFull), 64f, 18f);
            UiFactory.CreateButton(devStatesRow.transform, "StExp", "Süresi Dolmuş", ColorPalette.WarningBurgundy, ColorPalette.OffWhite, () => ShowJoinPreviewState(JoinCodePreviewState.RoomExpired), 64f, 18f);
            UiFactory.CreateButton(devStatesRow.transform, "StNet", "Bağlantı Sorunu", ColorPalette.WarningBurgundy, ColorPalette.OffWhite, () => ShowJoinPreviewState(JoinCodePreviewState.ConnectionError), 64f, 18f);
#endif

            joinCodePanel.SetActive(false);
        }

        private void BuildPublicRoomsPanel()
        {
            RectTransform panel = CreateModalFrame("PublicRoomsPanel", "AÇIK ODALAR", out Transform body);
            publicRoomsPanel = panel.gameObject;

            UiFactory.CreateToggleRow(body, "JoinableOnlyToggle", "Yalnızca katılınabilir odaları göster", false, v =>
            {
                publicRoomsJoinableOnly = v;
                RefreshPublicRoomsList();
            });

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            UiFactory.CreateToggleRow(body, "DevSampleRoomsToggle", "[Geliştirici] Arayüz örneği satırlarını göster (kurgusal)", false, v =>
            {
                publicRoomsShowDevSamples = v;
                RefreshPublicRoomsList();
            });
#endif

            publicRoomsEmptyText = UiFactory.CreateText(body, "EmptyRoomsNote", "Şu anda katılınabilir açık oda yok. (Çevrim içi servis Aşama 1'de kapalıdır.)", 21f, ColorPalette.MutedOffWhite, TextAlignmentOptions.Center);
            publicRoomsEmptyText.gameObject.AddComponent<LayoutElement>().minHeight = 64f;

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
            RectTransform panel = CreateModalFrame("LobbyPreviewPanel", "BEKLEME ODASI · YEREL ÖNİZLEME", out Transform body);
            lobbyPreviewPanel = panel.gameObject;

            // Sürekli görünür Yerel önizleme etiketi
            RectTransform badge = UiFactory.CreatePanel(body, "LocalPreviewBadge", ColorPalette.PalePetrol, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            badge.gameObject.AddComponent<LayoutElement>().minHeight = 52f;
            TextMeshProUGUI badgeText = UiFactory.CreateText(badge, "BadgeText", "YEREL ÖNİZLEME · Davet Kodu: YEREL-0000 · Mikrofon: Çevrim dışı (izin istenmez)", 19f, ColorPalette.OffWhite, TextAlignmentOptions.Center, FontStyles.Bold);
            badgeText.rectTransform.anchorMin = Vector2.zero;
            badgeText.rectTransform.anchorMax = Vector2.one;
            badgeText.rectTransform.offsetMin = Vector2.zero;
            badgeText.rectTransform.offsetMax = Vector2.zero;

            // 6 koltuk konteyneri
            GameObject seatsGo = new GameObject("SeatsContainer", typeof(RectTransform), typeof(GridLayoutGroup), typeof(LayoutElement));
            seatsGo.transform.SetParent(body, false);
            seatsGo.GetComponent<LayoutElement>().minHeight = 250f;
            GridLayoutGroup grid = seatsGo.GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.cellSize = new Vector2(360f, 112f);
            grid.spacing = new Vector2(12f, 12f);
            lobbySeatsContainer = seatsGo.transform;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            UiFactory.CreateToggleRow(body, "SimUnreadyToggle", "[Geliştirici] Hazır olmayan oyuncu ve dolu karakter durumunu simüle et", lobbySimulateBusyAndUnready, v =>
            {
                lobbySimulateBusyAndUnready = v;
                RefreshLobbySeats();
            });
#endif

            GameObject bottomRow = new GameObject("LobbyActions", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            bottomRow.transform.SetParent(body, false);
            bottomRow.GetComponent<LayoutElement>().minHeight = 76f;
            HorizontalLayoutGroup bHlg = bottomRow.GetComponent<HorizontalLayoutGroup>();
            bHlg.spacing = 12f;
            bHlg.childControlWidth = true;
            bHlg.childForceExpandWidth = true;

            UiFactory.CreateButton(bottomRow.transform, "ReadyToggleBtn", "Hazır Durumu Değiştir", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => { lobbyLocalReady = !lobbyLocalReady; RefreshLobbySeats(); }, 72f, 20f);
            UiFactory.CreateButton(bottomRow.transform, "LobbyChangeCharBtn", "Karakteri Değiştir", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => OpenCharacterSelection(true), 72f, 20f);
            UiFactory.CreateButton(bottomRow.transform, "LobbyExploreBtn", "Odayı Keşfet", ColorPalette.Brass, ColorPalette.Charcoal, StartRoomExploration, 72f, 22f);
            UiFactory.CreateButton(bottomRow.transform, "LobbyLeaveBtn", "Ayrıl", ColorPalette.WarningBurgundy, ColorPalette.OffWhite, () => PopTopModal(), 72f, 20f);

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

            // Sağ bakış alanı (en altta, UI düğmeleri bunun üstünde olacak ki UI dokunuşları kameraya geçmesin)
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

            // Merkez hafif odak noktası
            UiFactory.CreatePanel(rt, "ReticleDot", new Color(0.937f, 0.906f, 0.835f, 0.65f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-4f, -4f), new Vector2(4f, 4f));

            // Üst durum şeridi (Serbest keşif + Ekip durumu + Duraklat)
            RectTransform topStrip = UiFactory.CreatePanel(rt, "TopStatusStrip", new Color(0.090f, 0.106f, 0.114f, 0.82f), new Vector2(0.28f, 1f), new Vector2(0.72f, 1f), new Vector2(0f, -68f), new Vector2(0f, -12f));
            HorizontalLayoutGroup tHlg = topStrip.gameObject.AddComponent<HorizontalLayoutGroup>();
            tHlg.padding = new RectOffset(20, 20, 6, 6);
            tHlg.spacing = 20f;
            tHlg.childAlignment = TextAnchor.MiddleCenter;

            hudClockLabel = UiFactory.CreateText(topStrip, "ClockLabel", compositionRoot.Services.SessionClock.DisplayLabel, 20f, ColorPalette.Brass, TextAlignmentOptions.Center, FontStyles.Bold);
            hudTeamLabel = UiFactory.CreateText(topStrip, "TeamLabel", "Ekip: 1/6 · Yerel", 19f, ColorPalette.OffWhite, TextAlignmentOptions.Center);

            Button pauseBtn = UiFactory.CreateButton(rt, "PauseBtn", "Menü / Ayarlar", ColorPalette.CharcoalPanel, ColorPalette.OffWhite, () => OpenSettings(true), 68f, 20f);
            RectTransform pauseRt = pauseBtn.GetComponent<RectTransform>();
            pauseRt.anchorMin = new Vector2(1f, 1f);
            pauseRt.anchorMax = new Vector2(1f, 1f);
            pauseRt.sizeDelta = new Vector2(200f, 68f);
            pauseRt.anchoredPosition = new Vector2(-118f, -50f);

            // Kenarda iletişim/mikrofon düğmesi (Çevrim dışı)
            Button commBtn = UiFactory.CreateButton(rt, "CommToggleBtn", "İletişim: Çevrim dışı", ColorPalette.CharcoalPanel, ColorPalette.MutedOffWhite, ToggleCommDrawer, 64f, 18f);
            RectTransform commRt = commBtn.GetComponent<RectTransform>();
            commRt.anchorMin = new Vector2(0f, 1f);
            commRt.anchorMax = new Vector2(0f, 1f);
            commRt.sizeDelta = new Vector2(240f, 64f);
            commRt.anchoredPosition = new Vector2(138f, -48f);

            // Çevrim dışı iletişim çekmecesi
            RectTransform drawer = UiFactory.CreatePanel(rt, "OfflineCommDrawer", ColorPalette.CharcoalPanel, new Vector2(0f, 0.45f), new Vector2(0f, 0.85f), new Vector2(18f, 0f), new Vector2(360f, 0f));
            VerticalLayoutGroup dVlg = drawer.gameObject.AddComponent<VerticalLayoutGroup>();
            dVlg.padding = new RectOffset(20, 20, 20, 20);
            dVlg.spacing = 12f;
            UiFactory.CreateText(drawer, "CommHeader", "İLETİŞİM · ÇEVRİM DIŞI", 21f, ColorPalette.Brass, TextAlignmentOptions.Left, FontStyles.Bold);
            UiFactory.CreateText(drawer, "CommDesc", compositionRoot.Services.CommunicationService.OfflineNotice, 18f, ColorPalette.OffWhite);
            Button micDisabled = UiFactory.CreateButton(drawer, "MicDisabled", "Mikrofon (Çevrim dışı)", ColorPalette.DisabledSurface, ColorPalette.DisabledText, null, 64f, 18f);
            micDisabled.interactable = false;
            commDrawerPanel = drawer.gameObject;
            commDrawerPanel.SetActive(false);

            // Sol alt sanal hareket çubuğu
            RectTransform stickBg = UiFactory.CreatePanel(rt, "MoveThumbstickBg", new Color(0.090f, 0.106f, 0.114f, 0.68f), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(36f, 36f), new Vector2(216f, 216f));
            RectTransform stickKnob = UiFactory.CreatePanel(stickBg, "ThumbstickKnob", ColorPalette.Brass, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-34f, -34f), new Vector2(34f, 34f));
            thumbstick = stickBg.gameObject.AddComponent<VirtualThumbstick>();
            thumbstick.Configure(stickBg, stickKnob, 64f);
            thumbstick.OnValueChanged += v => explorationController?.PlayerMotor?.SetTouchMoveInput(v);

            // Sağ alt bağlama göre eylem düğmesi
            hudInteractButton = UiFactory.CreateButton(rt, "ContextInteractBtn", "Etkileş", ColorPalette.Brass, ColorPalette.Charcoal, () => explorationController?.TriggerFocusedInteraction(), 82f, 22f);
            RectTransform intRt = hudInteractButton.GetComponent<RectTransform>();
            intRt.anchorMin = new Vector2(1f, 0f);
            intRt.anchorMax = new Vector2(1f, 0f);
            intRt.sizeDelta = new Vector2(330f, 82f);
            intRt.anchoredPosition = new Vector2(-196f, 76f);
            hudInteractLabel = hudInteractButton.GetComponentInChildren<TextMeshProUGUI>();
            hudInteractButton.gameObject.SetActive(false);

            // Geçişi Atla çubuğu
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

            UiFactory.CreateText(bar, "BoardLabel", "Mantar Pano · Yakın İnceleme", 21f, ColorPalette.OffWhite, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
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

            TextMeshProUGUI pauseBadge = UiFactory.CreateText(body, "PauseBadge", "Oyun duraklatıldı · Değişiklikler cihazda saklanır.", 19f, ColorPalette.Brass);
            settingsTitlePauseBadge = pauseBadge.gameObject;

            UiFactory.CreateToggleRow(body, "ReduceMotionToggle", "Hareket azaltma (geçişleri ve sallantıyı azalt)", current.ReduceMotion, v => UpdateSetting(s => s.ReduceMotion = v));
            UiFactory.CreateToggleRow(body, "DisableBobToggle", "Kamera yürüyüş sallantısını kapat", current.DisableCameraBob, v => UpdateSetting(s => s.DisableCameraBob = v));

            UiFactory.CreateSliderRow(body, "SensSlider", "Bakış Hassasiyeti", 0.35f, 2.5f, current.LookSensitivity, v => UpdateSetting(s => s.LookSensitivity = v), out _);
            UiFactory.CreateSliderRow(body, "MasterVolSlider", "Genel Ses", 0f, 1f, current.MasterVolume, v => UpdateSetting(s => s.MasterVolume = v), out _);
            UiFactory.CreateSliderRow(body, "AmbVolSlider", "Ortam Sesi (Yağmur / Havalandırma)", 0f, 1f, current.AmbientVolume, v => UpdateSetting(s => s.AmbientVolume = v), out _);
            UiFactory.CreateSliderRow(body, "TextScaleSlider", "Yazı Ölçeği", 0.85f, 1.35f, current.TextScale, v => UpdateSetting(s => s.TextScale = v), out _);

            // Kalite seçimi (Düşük / Orta / Yüksek)
            GameObject qualRow = new GameObject("QualityRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            qualRow.transform.SetParent(body, false);
            qualRow.GetComponent<LayoutElement>().minHeight = 68f;
            HorizontalLayoutGroup qHlg = qualRow.GetComponent<HorizontalLayoutGroup>();
            qHlg.spacing = 12f;
            qHlg.childAlignment = TextAnchor.MiddleLeft;
            qHlg.childControlWidth = true;

            settingsQualityValue = UiFactory.CreateText(qualRow.transform, "QualLabel", $"Grafik Kalitesi: {GetQualityLabel(current.QualityTier)}", 20f, ColorPalette.OffWhite, TextAlignmentOptions.MidlineLeft);
            UiFactory.CreateButton(qualRow.transform, "QualLow", "Düşük", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => SetQualityTier(GraphicsQualityTier.Low), 62f, 19f);
            UiFactory.CreateButton(qualRow.transform, "QualMed", "Orta", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => SetQualityTier(GraphicsQualityTier.Medium), 62f, 19f);
            UiFactory.CreateButton(qualRow.transform, "QualHigh", "Yüksek", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => SetQualityTier(GraphicsQualityTier.High), 62f, 19f);

            UiFactory.CreateText(body, "GlyphCheck", $"Türkçe Glif Doğrulama: {TurkishTextUtility.RequiredTurkishGlyphs}", 17f, ColorPalette.MutedOffWhite);

            settingsReturnMenuButton = UiFactory.CreateButton(body, "ReturnMainMenuBtn", "Odadan Çık ve Ana Menüye Dön", ColorPalette.WarningBurgundy, ColorPalette.OffWhite, () => OpenModal(leaveConfirmPanel), 72f, 21f);
            settingsPausePanel.SetActive(false);
        }

        private void BuildReconnectAndTimeUpPanels()
        {
            RectTransform rec = CreateModalFrame("ReconnectPreviewPanel", "YENİDEN BAĞLANILIYOR · ÖNİZLEME", out Transform recBody);
            reconnectPreviewPanel = rec.gameObject;
            UiFactory.CreateText(recBody, "RecText", "Oda bağlantısı geçici olarak kesildi. Bağlantı yeniden kurulmaya çalışılıyor…\n\n(Aşama 1 tasarım önizlemesi — canlı ağ isteği gönderilmez.)", 22f, ColorPalette.OffWhite);
            UiFactory.CreateButton(recBody, "RecClose", "Önizlemeyi Kapat", ColorPalette.Brass, ColorPalette.Charcoal, () => PopTopModal(), 72f, 22f);
            reconnectPreviewPanel.SetActive(false);

            RectTransform tup = CreateModalFrame("TimeUpPreviewPanel", "OTURUM SÜRESİ DOLDU · ÖNİZLEME", out Transform tupBody);
            timeUpPreviewPanel = tup.gameObject;
            UiFactory.CreateText(tupBody, "TupText", "Soruşturma süresi tamamlandı. Ekip notları ve dosya durumu kilitlendi.\n\n(Aşama 1 tasarım önizlemesi — serbest keşifte sayaç yoktur.)", 22f, ColorPalette.OffWhite);
            UiFactory.CreateButton(tupBody, "TupClose", "Önizlemeyi Kapat", ColorPalette.Brass, ColorPalette.Charcoal, () => PopTopModal(), 72f, 22f);
            timeUpPreviewPanel.SetActive(false);
        }

        private void BuildLeaveConfirmPanel()
        {
            RectTransform panel = CreateModalFrame("LeaveConfirmPanel", "ODADAN ÇIKILSIN MI?", out Transform body);
            leaveConfirmPanel = panel.gameObject;
            UiFactory.CreateText(body, "ConfirmDesc", "Keşif modundan çıkıp ana menüye dönmek istediğinize emin misiniz?", 22f, ColorPalette.OffWhite);

            GameObject row = new GameObject("ConfirmRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(body, false);
            row.GetComponent<LayoutElement>().minHeight = 76f;
            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childControlWidth = true;
            hlg.childForceExpandWidth = true;

            UiFactory.CreateButton(row.transform, "CancelLeave", "Odada Kal", ColorPalette.PalePetrol, ColorPalette.OffWhite, () => PopTopModal(), 72f, 22f);
            UiFactory.CreateButton(row.transform, "ConfirmLeave", "Ana Menüye Dön", ColorPalette.WarningBurgundy, ColorPalette.OffWhite, ReturnToMainMenuConfirmed, 72f, 22f);

            leaveConfirmPanel.SetActive(false);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void BuildDeveloperPreviewPanel()
        {
            RectTransform panel = CreateModalFrame("DeveloperPreviewPanel", "GELİŞTİRİCİ ÖNİZLEME MENÜSÜ (ÜRETİME GİRMEZ)", out Transform body);
            devPreviewPanel = panel.gameObject;
            UiFactory.CreateText(body, "DevNote", "Bu menü yalnızca UNITY_EDITOR veya DEVELOPMENT_BUILD derlemelerinde derlenir. Normalde ulaşılamayan ekran durumlarını test eder.", 19f, ColorPalette.Brass);

            UiFactory.CreateButton(body, "DevOpenLobby", "Bekleme Odası Önizlemesi", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, OpenLobbyPreview, 68f, 20f);
            UiFactory.CreateButton(body, "DevOpenChar", "Karakter Seçimi (Dolu Karakter Testli)", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => OpenCharacterSelection(true), 68f, 20f);
            UiFactory.CreateButton(body, "DevOpenReconnect", "Yeniden Bağlanma Ekranı Önizlemesi", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => OpenModal(reconnectPreviewPanel), 68f, 20f);
            UiFactory.CreateButton(body, "DevOpenTimeUp", "Süre Sonu Ekranı Önizlemesi", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => OpenModal(timeUpPreviewPanel), 68f, 20f);
            UiFactory.CreateButton(body, "DevOpenTv", "TV Test Oynatıcısı (Tam Ekran)", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () =>
            {
                if (explorationController != null && explorationController.OfficeTv != null)
                {
                    explorationController.OfficeTv.SetPower(true);
                    HandleTvOpened(explorationController.OfficeTv);
                }
            }, 68f, 20f);

            devPreviewPanel.SetActive(false);
        }
#endif

        private RectTransform CreateModalFrame(string name, string headerTitle, out Transform bodyContainer)
        {
            RectTransform overlay = UiFactory.CreatePanel(safeAreaRoot, name, new Color(0.05f, 0.06f, 0.07f, 0.88f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            RectTransform card = UiFactory.CreatePanel(overlay, "Card", ColorPalette.Charcoal, new Vector2(0.10f, 0.07f), new Vector2(0.90f, 0.93f), Vector2.zero, Vector2.zero);

            RectTransform header = UiFactory.CreatePanel(card, "Header", ColorPalette.CharcoalElevated, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -80f), Vector2.zero);
            TextMeshProUGUI title = UiFactory.CreateText(header, "Title", headerTitle, 25f, ColorPalette.OffWhite, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            title.rectTransform.anchorMin = Vector2.zero;
            title.rectTransform.anchorMax = Vector2.one;
            title.rectTransform.offsetMin = new Vector2(26f, 0f);
            title.rectTransform.offsetMax = new Vector2(-150f, 0f);

            Button closeBtn = UiFactory.CreateButton(header, "CloseBtn", "Kapat", ColorPalette.Charcoal, ColorPalette.OffWhite, () => PopTopModal(), 58f, 20f);
            RectTransform cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 0.5f);
            cRt.anchorMax = new Vector2(1f, 0.5f);
            cRt.sizeDelta = new Vector2(126f, 58f);
            cRt.anchoredPosition = new Vector2(-78f, 0f);

            GameObject bodyGo = new GameObject("Body", typeof(RectTransform), typeof(VerticalLayoutGroup));
            bodyGo.transform.SetParent(card, false);
            RectTransform bRt = bodyGo.GetComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = new Vector2(28f, 24f);
            bRt.offsetMax = new Vector2(-28f, -96f);

            VerticalLayoutGroup vlg = bodyGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandHeight = false;

            bodyContainer = bodyGo.transform;
            return overlay;
        }

        private void ShowMainMenu()
        {
            ClearModals();
            if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
            if (hudPanel != null) hudPanel.SetActive(false);
            if (corkboardOverlayPanel != null) corkboardOverlayPanel.SetActive(false);
        }

        private void StartRoomExploration()
        {
            ClearModals();
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (hudPanel != null) hudPanel.SetActive(true);
            if (commDrawerPanel != null) commDrawerPanel.SetActive(false);
            explorationController?.EnterExploration();
        }

        private void ReturnToMainMenuConfirmed()
        {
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
            // Android geri tuşu önce en üst paneli/incelemeyi kapatır; yanlışlıkla odadan çıkarmaz.
            if (documentInspectorPanel != null && documentInspectorPanel.IsOpen)
            {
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
            profileFeedbackText.text = "Yerel profil cihaza kaydedildi.";
        }

        private void OpenCharacterSelection(bool includeSimulatedReserved)
        {
            UserSettingsData s = compositionRoot.Services.SettingsStore.Current;
            var reserved = new Dictionary<string, string>();
            if (includeSimulatedReserved && lobbySimulateBusyAndUnready)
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

            characterSelectionPanel.Open(s.SelectedCharacterId, reserved);
            GameObject panelGo = safeAreaRoot.Find("CharacterSelectionPanel")?.gameObject;
            if (panelGo != null)
            {
                panelGo.transform.SetAsLastSibling();
                modalStack.Push(panelGo);
            }
        }

        private void HandleCharacterConfirmed(string characterId)
        {
            UpdateSetting(s => s.SelectedCharacterId = characterId);
            RefreshProfileCharacterVisual(characterId);
            RefreshLobbySeats();
            if (modalStack.Count > 0 && modalStack.Peek().name == "CharacterSelectionPanel")
            {
                modalStack.Pop();
            }
        }

        private void SetCreateVisibility(bool isPrivate)
        {
            createRoomIsPrivate = isPrivate;
            createVisibilityText.text = isPrivate ? "Oda türü: Özel (Şifreli)" : "Oda türü: Herkese Açık";
            createPasswordGroup.SetActive(isPrivate);
        }

        private void ToggleCreatePasswordVisibility()
        {
            createPasswordVisible = !createPasswordVisible;
            createPasswordInput.contentType = createPasswordVisible ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password;
            createPasswordInput.ForceLabelUpdate();
        }

        private void ChangeCreateCapacity(int delta)
        {
            createMaxPlayers = Mathf.Clamp(createMaxPlayers + delta, 2, 6);
            createMaxPlayersText.text = $"Oyuncu Sınırı: {createMaxPlayers} kişi (En çok 6)";
        }

        private void ValidateJoinInput()
        {
            JoinValidationResult res = compositionRoot.Services.RoomService.ValidateJoinRequest(joinCodeInput.text, joinPasswordInput.text, false);
            joinStatusText.text = res.Message;
            joinStatusText.color = res.IsValid ? ColorPalette.Brass : ColorPalette.WarningBurgundy;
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

            IReadOnlyList<PublicRoomSampleRow> rows = publicRoomsShowDevSamples
                ? (IReadOnlyList<PublicRoomSampleRow>)DeveloperPreviewData.CreateSamplePublicRooms()
                : compositionRoot.Services.RoomService.GetPublicRooms();

            int shown = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                PublicRoomSampleRow r = rows[i];
                if (publicRoomsJoinableOnly && !r.IsJoinable) continue;
                shown++;

                RectTransform rowRt = UiFactory.CreatePanel(publicRoomsListContent, $"RoomRow_{i}", ColorPalette.CharcoalElevated, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                rowRt.gameObject.AddComponent<LayoutElement>().minHeight = 76f;
                HorizontalLayoutGroup hlg = rowRt.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.padding = new RectOffset(18, 18, 8, 8);
                hlg.spacing = 12f;
                hlg.childAlignment = TextAnchor.MiddleLeft;

                UiFactory.CreateText(rowRt, "Case", r.CaseLabel, 19f, ColorPalette.OffWhite, TextAlignmentOptions.MidlineLeft, FontStyles.Bold).gameObject.AddComponent<LayoutElement>().flexibleWidth = 2f;
                UiFactory.CreateText(rowRt, "Lang", $"Dil: {r.Language}", 18f, ColorPalette.MutedOffWhite, TextAlignmentOptions.Center).gameObject.AddComponent<LayoutElement>().minWidth = 96f;
                UiFactory.CreateText(rowRt, "Cap", $"{r.CurrentPlayers}/{r.MaxPlayers}", 18f, ColorPalette.Brass, TextAlignmentOptions.Center).gameObject.AddComponent<LayoutElement>().minWidth = 80f;
                UiFactory.CreateText(rowRt, "St", r.StatusLabel, 18f, r.IsJoinable ? ColorPalette.OffWhite : ColorPalette.WarningBurgundy, TextAlignmentOptions.Center).gameObject.AddComponent<LayoutElement>().minWidth = 150f;

                Button joinBtn = UiFactory.CreateButton(rowRt, "JoinBtn", r.IsJoinable ? "Katıl (Örnek)" : "Dolu", r.IsJoinable ? ColorPalette.PalePetrol : ColorPalette.DisabledSurface, ColorPalette.OffWhite, null, 58f, 18f);
                joinBtn.interactable = false;
                joinBtn.GetComponent<LayoutElement>().minWidth = 165f;
            }

            publicRoomsEmptyText.gameObject.SetActive(shown == 0);
        }

        private void OpenLobbyPreview()
        {
            RefreshLobbySeats();
            OpenModal(lobbyPreviewPanel);
        }

        private void RefreshLobbySeats()
        {
            if (lobbySeatsContainer == null) return;
            for (int i = lobbySeatsContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(lobbySeatsContainer.GetChild(i).gameObject);
            }

            UserSettingsData s = compositionRoot.Services.SettingsStore.Current;
            LobbySeatPreview[] seats = DeveloperPreviewData.CreateSampleLobbySeats(s.Nickname, s.SelectedCharacterId, lobbySimulateBusyAndUnready);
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
                UiFactory.CreateText(cell, "SeatName", seatTitle, 19f, seat.IsOccupied ? ColorPalette.OffWhite : ColorPalette.MutedOffWhite, TextAlignmentOptions.Left, FontStyles.Bold);

                if (seat.IsOccupied)
                {
                    DetectiveCharacterDefinition def = compositionRoot.Services.CharacterCatalog.GetById(seat.CharacterId);
                    string charName = def != null ? def.DisplayName : seat.CharacterId;
                    string readyTxt = seat.IsReady ? "Hazır" : "Hazır Değil";
                    Color readyCol = seat.IsReady ? ColorPalette.Brass : ColorPalette.WarningBurgundy;
                    UiFactory.CreateText(cell, "SeatChar", $"{charName} · Mik: Çevrim dışı", 16f, ColorPalette.MutedOffWhite);
                    UiFactory.CreateText(cell, "SeatReady", $"Durum: {readyTxt}", 16f, readyCol, TextAlignmentOptions.Left, FontStyles.Bold);
                }
                else
                {
                    UiFactory.CreateText(cell, "EmptyHint", "Oyuncu bekleniyor", 16f, ColorPalette.DisabledText);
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
        }
    }
}
