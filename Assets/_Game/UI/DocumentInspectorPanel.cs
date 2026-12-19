using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VakaOdasi.Data;
using VakaOdasi.Room;
using VakaOdasi.Services;

namespace VakaOdasi.UI
{
    /// <summary>
    /// Aşama 2 Belge İnceleme ve Ortak İşaretleme Ekranı:
    /// - Orijinal belge dokusunu değiştirmeden ayrı katmanda (0-1 içerik alanı koordinatları) kalem,
    ///   yarı saydam işaretleyici, çizgi üstü karalama, silgi ve küçük metin notu destekler.
    /// - Kenar boşlukları, zoom, pan, ekran oranı ve 90 derece sayfa döndürme dönüşümlerini hesaba katar.
    /// - Tek parmak çizer, iki parmak yakınlaştırıp kaydırır; ikinci parmak değdiğinde yarım çizgiyi anında iptal eder.
    /// - Bağlantı kaybında onay bekleyen (PendingAck) işlemleri ayrı gösterir ve belge bırakılmadan önce son çizimleri kaydeder.
    /// </summary>
    public sealed class DocumentInspectorPanel : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IScrollHandler
    {
        private const string DefaultPageId = "page_01";
        private const int OverlayWidth = 576;
        private const int OverlayHeight = 768;

        private GameObject rootPanel;
        private RawImage documentImage;
        private RectTransform documentRect;
        private RectTransform contentAreaRect;
        private RawImage overlayRawImage;
        private RectTransform textNotesLayer;

        private UiLabel titleText;
        private UiLabel syncStatusLabel;
        private UiLabel zoomText;
        private Button undoButton;
        private Button redoButton;

        // Küçük metin notu ekleme popup'ı
        private GameObject noteComposerModal;
        private UiInput noteComposerInput;
        private NormalizedPoint pendingNotePoint;

        private Texture2D overlayTexture;
        private Color32[] overlayBuffer;

        private IAnnotationStore annotationStore;
        private IEvidenceService evidenceService;
        private ISettingsStore settingsStore;
        private InspectableDocument activeDocument;

        private AnnotationToolKind currentTool = AnnotationToolKind.Pen;
        private string currentColorHex = "#1E2428";
        private float currentWidthNormalized = 0.007f;

        private float currentZoom = 1f;
        private Vector2 panOffset = Vector2.zero;
        private int rotationQuarterTurns = 0;

        // Çoklu dokunma & tek parmak çizim / iki parmak zoom-pan durumu
        private readonly Dictionary<int, Vector2> activePointers = new Dictionary<int, Vector2>();
        private readonly List<NormalizedPoint> draftPoints = new List<NormalizedPoint>();
        private bool isPinchGestureLatched;
        private float prevPinchDistance;
        private Vector2 prevPinchMidpoint;
        private int drawingPointerId = int.MinValue;

        private readonly Dictionary<AnnotationToolKind, Image> toolButtonImages = new Dictionary<AnnotationToolKind, Image>();
        private readonly List<GameObject> spawnedNoteWidgets = new List<GameObject>();

        private bool isSnapshotDirty;
        private float nextPeriodicSnapshotTime;
        private string transientWarningMessage = string.Empty;
        private float transientWarningUntil;

        public bool IsOpen => rootPanel != null && rootPanel.activeSelf;
        public event Action OnReleaseRequested;

        public void BindServices(IAnnotationStore annotations, IEvidenceService evidence, ISettingsStore settings)
        {
            if (annotationStore != null)
            {
                annotationStore.OnPageAnnotationsChanged -= HandleAnnotationsChanged;
                annotationStore.OnStaleOwnershipRejected -= HandleStaleOwnershipRejected;
            }

            annotationStore = annotations;
            evidenceService = evidence;
            settingsStore = settings;

            if (annotationStore != null)
            {
                annotationStore.OnPageAnnotationsChanged += HandleAnnotationsChanged;
                annotationStore.OnStaleOwnershipRejected += HandleStaleOwnershipRejected;
            }
        }

        private void OnDestroy()
        {
            if (annotationStore != null)
            {
                annotationStore.OnPageAnnotationsChanged -= HandleAnnotationsChanged;
                annotationStore.OnStaleOwnershipRejected -= HandleStaleOwnershipRejected;
            }
        }

        private void Update()
        {
            if (!IsOpen || activeDocument == null || annotationStore == null) return;

            if (isSnapshotDirty && Time.unscaledTime >= nextPeriodicSnapshotTime)
            {
                CaptureAndStoreSnapshot();
                nextPeriodicSnapshotTime = Time.unscaledTime + 12f;
            }

            if (!string.IsNullOrEmpty(transientWarningMessage) && Time.unscaledTime > transientWarningUntil)
            {
                transientWarningMessage = string.Empty;
                RefreshStatusHeader();
            }
        }

        public void BuildUi(Transform parent)
        {
            overlayTexture = new Texture2D(OverlayWidth, OverlayHeight, TextureFormat.RGBA32, false);
            overlayTexture.name = "Tex_AnnotationOverlay";
            overlayBuffer = new Color32[OverlayWidth * OverlayHeight];
            AnnotationOverlayRenderer.ClearTexture(overlayTexture, overlayBuffer);
            overlayTexture.Apply();

            RectTransform panelRt = UiFactory.CreatePanel(parent, "DocumentInspectorPanel", new Color(0.06f, 0.07f, 0.08f, 0.95f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            rootPanel = panelRt.gameObject;

            // ÜST ARAÇ ÇUBUĞU 1: Başlık, senkron/onay durumu, Geri Al / Yeniden Yap, Başkasının Notunu Gizle
            RectTransform topBar = UiFactory.CreatePanel(panelRt, "TopBar", ColorPalette.Charcoal, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -74f), Vector2.zero);
            HorizontalLayoutGroup topLayout = topBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            topLayout.padding = new RectOffset(18, 18, 8, 8);
            topLayout.spacing = 10f;
            topLayout.childAlignment = TextAnchor.MiddleLeft;
            topLayout.childControlHeight = true;
            topLayout.childControlWidth = false;

            titleText = UiFactory.CreateText(topBar, "DocTitle", "TEST BELGESİ A", 22f, ColorPalette.OffWhite, UiTextAlign.MiddleLeft, true);
            titleText.gameObject.AddComponent<LayoutElement>().minWidth = 230f;

            syncStatusLabel = UiFactory.CreateText(topBar, "SyncStatus", "Katman Hazır · Tümü Onaylı", 17f, ColorPalette.Brass, UiTextAlign.MiddleLeft);
            LayoutElement syncLe = syncStatusLabel.gameObject.AddComponent<LayoutElement>();
            syncLe.minWidth = 340f;
            syncLe.flexibleWidth = 1f;

            undoButton = UiFactory.CreateButton(topBar, "UndoBtn", "Geri Al", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, PerformUndo, 56f, 18f);
            undoButton.GetComponent<LayoutElement>().minWidth = 115f;

            redoButton = UiFactory.CreateButton(topBar, "RedoBtn", "Yinele", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, PerformRedo, 56f, 18f);
            redoButton.GetComponent<LayoutElement>().minWidth = 115f;

            Button hideOthersBtn = null;
            hideOthersBtn = UiFactory.CreateButton(topBar, "HideOthersBtn", "Ekip Notları: Açık", ColorPalette.PalePetrol, ColorPalette.OffWhite, () =>
            {
                if (annotationStore == null) return;
                annotationStore.HideOtherAuthorsNotes = !annotationStore.HideOtherAuthorsNotes;
                UiLabel lbl = hideOthersBtn.GetComponentInChildren<UiLabel>();
                if (lbl != null)
                {
                    lbl.text = annotationStore.HideOtherAuthorsNotes ? "Ekip Notları: Gizli" : "Ekip Notları: Açık";
                }
                RedrawOverlayAndNotes();
            }, 56f, 17f);
            hideOthersBtn.GetComponent<LayoutElement>().minWidth = 185f;

            // ÜST ARAÇ ÇUBUĞU 2: Kalem, İşaretleyici, Karalama, Metin Notu, Silgi, Gezin + Renkler + Kalınlık
            RectTransform toolBar = UiFactory.CreatePanel(panelRt, "AnnotationToolBar", ColorPalette.CharcoalElevated, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -142f), new Vector2(0f, -74f));
            HorizontalLayoutGroup toolLayout = toolBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            toolLayout.padding = new RectOffset(18, 18, 6, 6);
            toolLayout.spacing = 8f;
            toolLayout.childAlignment = TextAnchor.MiddleLeft;
            toolLayout.childControlHeight = true;
            toolLayout.childControlWidth = false;

            AddToolButton(toolBar, AnnotationToolKind.PanZoom, "Gezin", 96f);
            AddToolButton(toolBar, AnnotationToolKind.Pen, "Kalem", 102f);
            AddToolButton(toolBar, AnnotationToolKind.Highlighter, "İşaretleyici", 136f);
            AddToolButton(toolBar, AnnotationToolKind.Strikeout, "Karala", 104f);
            AddToolButton(toolBar, AnnotationToolKind.TextNote, "Metin Notu", 132f);
            AddToolButton(toolBar, AnnotationToolKind.Eraser, "Silgi", 92f);

            // Renk seçenekleri (Mürekkep Kömür, Gece Mavisi, Uyarı Bordosu, Kehribar Pirinç, Petrol)
            string[] paletteHex = { "#1E2428", "#22466B", "#963F39", "#D4A13E", "#2F6B66" };
            string[] paletteNames = { "Siyah", "Mavi", "Bordo", "Kehribar", "Petrol" };
            for (int i = 0; i < paletteHex.Length; i++)
            {
                string hex = paletteHex[i];
                Color swatchCol = ColorPalette.Hex(hex);
                Button cBtn = UiFactory.CreateButton(toolBar, $"Color_{paletteNames[i]}", paletteNames[i], swatchCol, ColorPalette.OffWhite, () => SelectColor(hex), 52f, 15f);
                cBtn.GetComponent<LayoutElement>().minWidth = 82f;
            }

            // Kalınlık seçenekleri
            AddWidthButton(toolBar, "İnce", 0.0045f);
            AddWidthButton(toolBar, "Orta", 0.0080f);
            AddWidthButton(toolBar, "Kalın", 0.0145f);

            // ORTA BELGE GÖRÜNÜM ALANI
            RectTransform viewport = UiFactory.CreatePanel(panelRt, "Viewport", new Color(0.10f, 0.12f, 0.13f, 1f), new Vector2(0.03f, 0.12f), new Vector2(0.97f, 0.85f), Vector2.zero, Vector2.zero);
            viewport.gameObject.AddComponent<RectMask2D>();

            GameObject docGo = new GameObject("DocumentPageRoot", typeof(RectTransform), typeof(RawImage));
            docGo.transform.SetParent(viewport, false);
            documentRect = docGo.GetComponent<RectTransform>();
            documentRect.anchorMin = new Vector2(0.5f, 0.5f);
            documentRect.anchorMax = new Vector2(0.5f, 0.5f);
            documentRect.sizeDelta = new Vector2(525f, 700f);
            documentImage = docGo.GetComponent<RawImage>();
            documentImage.raycastTarget = true;

            // Gerçek içerik alanı (kenar boşlukları çıkarılmış 0..1 koordinat uzayı — orijinal belgeye dokunmaz)
            GameObject contentGo = new GameObject("NormalizedContentSpace", typeof(RectTransform), typeof(RawImage));
            contentGo.transform.SetParent(documentRect, false);
            contentAreaRect = contentGo.GetComponent<RectTransform>();
            contentAreaRect.anchorMin = new Vector2(0.055f, 0.042f);
            contentAreaRect.anchorMax = new Vector2(0.945f, 0.958f);
            contentAreaRect.offsetMin = Vector2.zero;
            contentAreaRect.offsetMax = Vector2.zero;
            overlayRawImage = contentGo.GetComponent<RawImage>();
            overlayRawImage.texture = overlayTexture;
            overlayRawImage.color = Color.white;
            overlayRawImage.raycastTarget = false;

            GameObject notesGo = new GameObject("TextNotesLayer", typeof(RectTransform));
            notesGo.transform.SetParent(contentAreaRect, false);
            textNotesLayer = notesGo.GetComponent<RectTransform>();
            textNotesLayer.anchorMin = Vector2.zero;
            textNotesLayer.anchorMax = Vector2.one;
            textNotesLayer.offsetMin = Vector2.zero;
            textNotesLayer.offsetMax = Vector2.zero;

            // ALT EYLEM ÇUBUĞU: Uzaklaştır, Yakınlaştır, 90° Döndür, Görünümü Sıfırla, Test Simülasyonları ve Belgeyi Bırak
            RectTransform bottomBar = UiFactory.CreatePanel(panelRt, "BottomBar", ColorPalette.Charcoal, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 84f));
            HorizontalLayoutGroup botLayout = bottomBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            botLayout.padding = new RectOffset(18, 18, 10, 10);
            botLayout.spacing = 12f;
            botLayout.childAlignment = TextAnchor.MiddleCenter;
            botLayout.childControlHeight = true;
            botLayout.childControlWidth = false;

            Button zoomOut = UiFactory.CreateButton(bottomBar, "ZoomOut", "−", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => SetZoom(currentZoom - 0.25f), 60f, 24f);
            zoomOut.GetComponent<LayoutElement>().minWidth = 68f;

            zoomText = UiFactory.CreateText(bottomBar, "ZoomValue", "%100", 19f, ColorPalette.Brass, UiTextAlign.Center, true);
            zoomText.gameObject.AddComponent<LayoutElement>().minWidth = 76f;

            Button zoomIn = UiFactory.CreateButton(bottomBar, "ZoomIn", "+", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => SetZoom(currentZoom + 0.25f), 60f, 24f);
            zoomIn.GetComponent<LayoutElement>().minWidth = 68f;

            Button rotBtn = UiFactory.CreateButton(bottomBar, "RotatePageBtn", "90° Döndür", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, RotatePage90, 60f, 18f);
            rotBtn.GetComponent<LayoutElement>().minWidth = 145f;

            Button resetBtn = UiFactory.CreateButton(bottomBar, "ResetView", "Görünümü Sıfırla", ColorPalette.PalePetrol, ColorPalette.OffWhite, ResetView, 60f, 18f);
            resetBtn.GetComponent<LayoutElement>().minWidth = 185f;

            if (Application.isEditor || Debug.isDebugBuild)
            {
                Button peerBtn = UiFactory.CreateButton(bottomBar, "SimPeerNoteBtn", "+ Ekip Notu (Test)", ColorPalette.CharcoalElevated, ColorPalette.Brass, AddSimulatedPeerAnnotation, 60f, 17f);
                peerBtn.GetComponent<LayoutElement>().minWidth = 180f;

                Button netToggleBtn = null;
                netToggleBtn = UiFactory.CreateButton(bottomBar, "SimOfflineBtn", "Ağ: Bağlı", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () =>
                {
                    if (annotationStore == null) return;
                    annotationStore.IsAuthorityConnected = !annotationStore.IsAuthorityConnected;
                    UiLabel lbl = netToggleBtn.GetComponentInChildren<UiLabel>();
                    if (lbl != null)
                    {
                        lbl.text = annotationStore.IsAuthorityConnected ? "Ağ: Bağlı" : "Ağ: Kopuk (Bekleyen)";
                    }
                    RedrawOverlayAndNotes();
                }, 60f, 17f);
                netToggleBtn.GetComponent<LayoutElement>().minWidth = 195f;
            }

            Button releaseBtn = UiFactory.CreateButton(bottomBar, "ReleaseDoc", "Kaydet ve Bırak", ColorPalette.Brass, ColorPalette.Charcoal, RequestFlushAndRelease, 62f, 20f);
            releaseBtn.GetComponent<LayoutElement>().minWidth = 205f;

            BuildNoteComposerModal(panelRt);
            SelectTool(AnnotationToolKind.Pen);
            rootPanel.SetActive(false);
        }

        private void BuildNoteComposerModal(Transform parent)
        {
            RectTransform modal = UiFactory.CreatePanel(parent, "NoteComposerModal", new Color(0.04f, 0.05f, 0.06f, 0.85f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            noteComposerModal = modal.gameObject;

            RectTransform box = UiFactory.CreatePanel(modal, "Box", ColorPalette.Charcoal, new Vector2(0.28f, 0.34f), new Vector2(0.72f, 0.66f), Vector2.zero, Vector2.zero);
            VerticalLayoutGroup vlg = box.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(24, 24, 20, 20);
            vlg.spacing = 14f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;

            UiFactory.CreateText(box, "Title", "KÜÇÜK METİN NOTU EKLE", 21f, ColorPalette.Brass, UiTextAlign.MiddleLeft, true).gameObject.AddComponent<LayoutElement>().minHeight = 30f;
            noteComposerInput = UiFactory.CreateInputField(box, "NoteInput", "Kısa notunuzu yazın (en çok 80 karakter)...", 64f, false);
            noteComposerInput.characterLimit = 80;

            GameObject row = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(box, false);
            row.GetComponent<LayoutElement>().minHeight = 64f;
            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.childControlWidth = true;
            hlg.childForceExpandWidth = true;

            UiFactory.CreateButton(row.transform, "CancelBtn", "İptal", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => noteComposerModal.SetActive(false), 60f, 19f);
            UiFactory.CreateButton(row.transform, "AddNoteBtn", "Notu Sayfaya Ekle", ColorPalette.Brass, ColorPalette.Charcoal, ConfirmTextNote, 60f, 19f);

            noteComposerModal.SetActive(false);
        }

        private void AddToolButton(Transform parent, AnnotationToolKind tool, string label, float width)
        {
            Button btn = UiFactory.CreateButton(parent, $"Tool_{tool}", label, ColorPalette.Charcoal, ColorPalette.OffWhite, () => SelectTool(tool), 54f, 17f);
            btn.GetComponent<LayoutElement>().minWidth = width;
            toolButtonImages[tool] = btn.GetComponent<Image>();
        }

        private void AddWidthButton(Transform parent, string label, float normWidth)
        {
            Button btn = UiFactory.CreateButton(parent, $"Width_{label}", label, ColorPalette.Charcoal, ColorPalette.OffWhite, () => currentWidthNormalized = normWidth, 52f, 16f);
            btn.GetComponent<LayoutElement>().minWidth = 72f;
        }

        private void SelectTool(AnnotationToolKind tool)
        {
            currentTool = tool;
            foreach (var kv in toolButtonImages)
            {
                kv.Value.color = kv.Key == currentTool ? ColorPalette.Brass : ColorPalette.Charcoal;
                UiLabel lbl = kv.Value.GetComponentInChildren<UiLabel>();
                if (lbl != null)
                {
                    lbl.color = kv.Key == currentTool ? ColorPalette.Charcoal : ColorPalette.OffWhite;
                }
            }
        }

        private void SelectColor(string hex)
        {
            currentColorHex = hex;
            if (currentTool == AnnotationToolKind.PanZoom || currentTool == AnnotationToolKind.Eraser)
            {
                SelectTool(AnnotationToolKind.Pen);
            }
        }

        public void Open(InspectableDocument doc)
        {
            activeDocument = doc;
            activePointers.Clear();
            draftPoints.Clear();
            isPinchGestureLatched = false;
            drawingPointerId = int.MinValue;

            if (doc != null)
            {
                doc.EnsureDocumentTexture();
                titleText.text = $"{doc.DocumentTitle} · {doc.DocumentNumber}";
                documentImage.texture = doc.DocumentTexture;
            }

            ResetView();
            RedrawOverlayAndNotes();
            nextPeriodicSnapshotTime = Time.unscaledTime + 12f;
            rootPanel.SetActive(true);
        }

        public void FlushCurrentAnnotationsBeforeRelease()
        {
            if (activeDocument == null || annotationStore == null) return;

            // Devam eden geçerli tek parmak çizimi varsa tamamla
            if (!isPinchGestureLatched && draftPoints.Count > 0)
            {
                CommitDraftStroke();
            }

            byte[] png = overlayTexture != null ? overlayTexture.EncodeToPNG() : null;
            annotationStore.FlushBeforeRelease(activeDocument.InteractableId, DefaultPageId, png);
            isSnapshotDirty = false;
        }

        public void Close()
        {
            activePointers.Clear();
            draftPoints.Clear();
            activeDocument = null;
            if (noteComposerModal != null) noteComposerModal.SetActive(false);
            if (rootPanel != null) rootPanel.SetActive(false);
        }

        private void RequestFlushAndRelease()
        {
            FlushCurrentAnnotationsBeforeRelease();
            OnReleaseRequested?.Invoke();
        }

        public void ResetView()
        {
            currentZoom = 1f;
            panOffset = Vector2.zero;
            rotationQuarterTurns = 0;
            ApplyPageTransform();
        }

        public void RotatePage90()
        {
            rotationQuarterTurns = (rotationQuarterTurns + 1) % 4;
            ApplyPageTransform();
        }

        public void SetZoom(float zoom)
        {
            currentZoom = Mathf.Clamp(zoom, 0.80f, 3.0f);
            ApplyPageTransform();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsOpen || activeDocument == null || (noteComposerModal != null && noteComposerModal.activeSelf)) return;

            activePointers[eventData.pointerId] = eventData.position;

            // İKİNCİ PARMAK DEĞDİĞİ AN: devam eden çizimi iptal et (istenmeyen çizgi oluşmasın!) ve pinch-zoom/pan moduna geç!
            if (activePointers.Count >= 2)
            {
                CancelDraftStrokeOnMultiTouch();
                InitializePinchReference();
                return;
            }

            // Sağ veya orta fare tuşu her zaman Pan yapar
            if (eventData.button == PointerEventData.InputButton.Right || eventData.button == PointerEventData.InputButton.Middle)
            {
                return;
            }

            if (isPinchGestureLatched || currentTool == AnnotationToolKind.PanZoom)
            {
                return;
            }

            if (!TryScreenToNormalizedContent(eventData.position, eventData.pressEventCamera, out NormalizedPoint normPt, clampToBounds: false))
            {
                return;
            }

            if (currentTool == AnnotationToolKind.TextNote)
            {
                pendingNotePoint = normPt;
                noteComposerInput.text = string.Empty;
                noteComposerModal.SetActive(true);
                return;
            }

            if (currentTool == AnnotationToolKind.Eraser)
            {
                EraseAtNormalizedPoint(normPt);
                drawingPointerId = eventData.pointerId;
                return;
            }

            // Tek parmak çizim başlangıcı (geçici tamponda tutulur)
            drawingPointerId = eventData.pointerId;
            draftPoints.Clear();
            draftPoints.Add(normPt);
            RenderDraftPreview();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsOpen || activeDocument == null || (noteComposerModal != null && noteComposerModal.activeSelf)) return;

            if (activePointers.ContainsKey(eventData.pointerId))
            {
                activePointers[eventData.pointerId] = eventData.position;
            }

            // İki parmak yakınlaştırma ve kaydırma
            if (activePointers.Count >= 2)
            {
                if (!isPinchGestureLatched)
                {
                    CancelDraftStrokeOnMultiTouch();
                    InitializePinchReference();
                }
                UpdateTwoFingerPinchAndPan();
                return;
            }

            if (isPinchGestureLatched)
            {
                return;
            }

            // Sağ/orta fare tuşu veya Gezin aracı seçiliyken kaydırma (Pan)
            if (currentTool == AnnotationToolKind.PanZoom ||
                eventData.button == PointerEventData.InputButton.Right ||
                eventData.button == PointerEventData.InputButton.Middle)
            {
                panOffset += eventData.delta;
                ClampPanOffset();
                ApplyPageTransform();
                return;
            }

            if (eventData.pointerId != drawingPointerId)
            {
                return;
            }

            if (!TryScreenToNormalizedContent(eventData.position, eventData.pressEventCamera, out NormalizedPoint normPt, clampToBounds: true))
            {
                return;
            }

            if (currentTool == AnnotationToolKind.Eraser)
            {
                EraseAtNormalizedPoint(normPt);
                return;
            }

            if (currentTool == AnnotationToolKind.Strikeout)
            {
                if (draftPoints.Count == 1) draftPoints.Add(normPt);
                else if (draftPoints.Count >= 2) draftPoints[draftPoints.Count - 1] = normPt;
                RenderDraftPreview();
                return;
            }

            if (draftPoints.Count == 0 || Vector2.Distance(draftPoints[draftPoints.Count - 1].ToVector2(), normPt.ToVector2()) >= 0.0035f)
            {
                draftPoints.Add(normPt);
                RenderDraftPreview();
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            activePointers.Remove(eventData.pointerId);

            if (!isPinchGestureLatched && eventData.pointerId == drawingPointerId && draftPoints.Count > 0)
            {
                CommitDraftStroke();
            }

            if (eventData.pointerId == drawingPointerId)
            {
                drawingPointerId = int.MinValue;
            }

            if (activePointers.Count == 0)
            {
                isPinchGestureLatched = false;
            }
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (!IsOpen) return;
            SetZoom(currentZoom + eventData.scrollDelta.y * 0.12f);
        }

        /// <summary>
        /// Ekran piksel koordinatını kenar boşlukları, zoom, pan, ekran oranı ve döndürmeyi hesaba katarak
        /// sayfanın gerçek içerik alanındaki 0-1 normalize koordinata dönüştürür.
        /// </summary>
        public bool TryScreenToNormalizedContent(Vector2 screenPosition, Camera eventCam, out NormalizedPoint normalized, bool clampToBounds)
        {
            normalized = default;
            if (contentAreaRect == null) return false;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(contentAreaRect, screenPosition, eventCam, out Vector2 localPos))
            {
                return false;
            }

            Rect r = contentAreaRect.rect;
            if (r.width <= 0.01f || r.height <= 0.01f) return false;

            float nx = (localPos.x - r.xMin) / r.width;
            float ny = (localPos.y - r.yMin) / r.height;

            if (!clampToBounds && (nx < 0f || nx > 1f || ny < 0f || ny > 1f))
            {
                return false;
            }

            normalized = new NormalizedPoint(Mathf.Clamp01(nx), Mathf.Clamp01(ny));
            return true;
        }

        private void CancelDraftStrokeOnMultiTouch()
        {
            isPinchGestureLatched = true;
            drawingPointerId = int.MinValue;
            if (draftPoints.Count > 0)
            {
                draftPoints.Clear();
                RedrawOverlayAndNotes();
            }
        }

        private void InitializePinchReference()
        {
            if (activePointers.Count < 2) return;
            using var e = activePointers.Values.GetEnumerator();
            e.MoveNext();
            Vector2 p1 = e.Current;
            e.MoveNext();
            Vector2 p2 = e.Current;

            prevPinchDistance = Mathf.Max(10f, Vector2.Distance(p1, p2));
            prevPinchMidpoint = (p1 + p2) * 0.5f;
        }

        private void UpdateTwoFingerPinchAndPan()
        {
            if (activePointers.Count < 2) return;
            using var e = activePointers.Values.GetEnumerator();
            e.MoveNext();
            Vector2 p1 = e.Current;
            e.MoveNext();
            Vector2 p2 = e.Current;

            float dist = Mathf.Max(10f, Vector2.Distance(p1, p2));
            Vector2 mid = (p1 + p2) * 0.5f;

            float scaleFactor = dist / Mathf.Max(10f, prevPinchDistance);
            prevPinchDistance = dist;

            Vector2 midDelta = mid - prevPinchMidpoint;
            prevPinchMidpoint = mid;

            panOffset += midDelta;
            ClampPanOffset();
            SetZoom(currentZoom * scaleFactor);
        }

        private void CommitDraftStroke()
        {
            if (annotationStore == null || activeDocument == null || draftPoints.Count == 0)
            {
                draftPoints.Clear();
                return;
            }

            int epoch = evidenceService != null ? evidenceService.GetOwnershipEpoch(activeDocument.InteractableId) : 1;
            string authorName = settingsStore != null ? settingsStore.Current.Nickname : "Dedektif";

            annotationStore.AddStroke(
                activeDocument.InteractableId,
                DefaultPageId,
                currentTool,
                currentColorHex,
                currentWidthNormalized,
                draftPoints,
                string.Empty,
                epoch,
                annotationStore.LocalAuthorId,
                authorName);

            draftPoints.Clear();
            isSnapshotDirty = true;
            RedrawOverlayAndNotes();
        }

        private void ConfirmTextNote()
        {
            string txt = noteComposerInput != null ? noteComposerInput.text.Trim() : string.Empty;
            noteComposerModal.SetActive(false);
            if (string.IsNullOrEmpty(txt) || annotationStore == null || activeDocument == null)
            {
                return;
            }

            int epoch = evidenceService != null ? evidenceService.GetOwnershipEpoch(activeDocument.InteractableId) : 1;
            string authorName = settingsStore != null ? settingsStore.Current.Nickname : "Dedektif";

            annotationStore.AddStroke(
                activeDocument.InteractableId,
                DefaultPageId,
                AnnotationToolKind.TextNote,
                currentColorHex,
                currentWidthNormalized,
                new[] { pendingNotePoint },
                txt,
                epoch,
                annotationStore.LocalAuthorId,
                authorName);

            isSnapshotDirty = true;
            RedrawOverlayAndNotes();
        }

        private void EraseAtNormalizedPoint(NormalizedPoint pt)
        {
            if (annotationStore == null || activeDocument == null) return;
            int epoch = evidenceService != null ? evidenceService.GetOwnershipEpoch(activeDocument.InteractableId) : 1;
            if (annotationStore.TryEraseNearestOwnedAt(activeDocument.InteractableId, DefaultPageId, pt, 0.045f, annotationStore.LocalAuthorId, epoch))
            {
                isSnapshotDirty = true;
            }
        }

        private void PerformUndo()
        {
            if (annotationStore == null || activeDocument == null) return;
            int epoch = evidenceService != null ? evidenceService.GetOwnershipEpoch(activeDocument.InteractableId) : 1;
            if (annotationStore.TryUndo(activeDocument.InteractableId, DefaultPageId, annotationStore.LocalAuthorId, epoch))
            {
                isSnapshotDirty = true;
            }
        }

        private void PerformRedo()
        {
            if (annotationStore == null || activeDocument == null) return;
            int epoch = evidenceService != null ? evidenceService.GetOwnershipEpoch(activeDocument.InteractableId) : 1;
            if (annotationStore.TryRedo(activeDocument.InteractableId, DefaultPageId, annotationStore.LocalAuthorId, epoch))
            {
                isSnapshotDirty = true;
            }
        }

        private void AddSimulatedPeerAnnotation()
        {
            if (annotationStore == null || activeDocument == null) return;
            int epoch = evidenceService != null ? evidenceService.GetOwnershipEpoch(activeDocument.InteractableId) : 1;

            // Başka bir ekip üyesine ait (yalnızca o yazarın silebileceği, yerel yazarın silemeyeceği ama gizleyebileceği) örnek işaret ve not
            annotationStore.AddStroke(
                activeDocument.InteractableId,
                DefaultPageId,
                AnnotationToolKind.Highlighter,
                "#D4A13E",
                0.016f,
                new[] { new NormalizedPoint(0.14f, 0.74f), new NormalizedPoint(0.76f, 0.74f) },
                string.Empty,
                epoch,
                "peer_detective_02",
                "Hakan");

            annotationStore.AddStroke(
                activeDocument.InteractableId,
                DefaultPageId,
                AnnotationToolKind.TextNote,
                "#2F6B66",
                0.008f,
                new[] { new NormalizedPoint(0.68f, 0.66f) },
                "Ekip Notu: Satır hizasını kontrol edin.",
                epoch,
                "peer_detective_02",
                "Hakan");
        }

        private void HandleAnnotationsChanged(string evidenceId, string pageId)
        {
            if (!IsOpen || activeDocument == null || activeDocument.InteractableId != evidenceId) return;
            RedrawOverlayAndNotes();
        }

        private void HandleStaleOwnershipRejected(string message)
        {
            transientWarningMessage = message;
            transientWarningUntil = Time.unscaledTime + 6f;
            RefreshStatusHeader();
            RedrawOverlayAndNotes();
        }

        private void RenderDraftPreview()
        {
            if (activeDocument == null || annotationStore == null) return;
            IReadOnlyList<AnnotationStrokeRecord> strokes = annotationStore.GetVisibleStrokes(activeDocument.InteractableId, DefaultPageId);
            AnnotationOverlayRenderer.RenderStrokes(
                overlayTexture,
                overlayBuffer,
                strokes,
                draftPoints,
                currentTool,
                ColorPalette.Hex(currentColorHex),
                currentWidthNormalized);
        }

        private void RedrawOverlayAndNotes()
        {
            if (activeDocument == null || annotationStore == null) return;

            IReadOnlyList<AnnotationStrokeRecord> strokes = annotationStore.GetVisibleStrokes(activeDocument.InteractableId, DefaultPageId);
            AnnotationOverlayRenderer.RenderStrokes(
                overlayTexture,
                overlayBuffer,
                strokes,
                draftPoints,
                currentTool,
                ColorPalette.Hex(currentColorHex),
                currentWidthNormalized);

            RebuildTextNoteWidgets(strokes);
            RefreshStatusHeader();

            if (undoButton != null)
            {
                undoButton.interactable = annotationStore.CanUndo(activeDocument.InteractableId, DefaultPageId, annotationStore.LocalAuthorId);
            }
            if (redoButton != null)
            {
                redoButton.interactable = annotationStore.CanRedo(activeDocument.InteractableId, DefaultPageId, annotationStore.LocalAuthorId);
            }
        }

        private void RebuildTextNoteWidgets(IReadOnlyList<AnnotationStrokeRecord> strokes)
        {
            for (int i = 0; i < spawnedNoteWidgets.Count; i++)
            {
                if (spawnedNoteWidgets[i] != null) Destroy(spawnedNoteWidgets[i]);
            }
            spawnedNoteWidgets.Clear();

            if (strokes == null || textNotesLayer == null) return;

            for (int i = 0; i < strokes.Count; i++)
            {
                AnnotationStrokeRecord s = strokes[i];
                if (s == null || s.tool != AnnotationToolKind.TextNote || s.points == null || s.points.Count == 0)
                {
                    continue;
                }

                NormalizedPoint pt = s.points[0];
                bool isLocalOwner = s.authorId == annotationStore.LocalAuthorId;
                bool isPending = s.syncState == AnnotationSyncState.PendingAck;

                Color cardBg = isPending
                    ? new Color(0.58f, 0.36f, 0.16f, 0.94f)
                    : (isLocalOwner ? new Color(0.14f, 0.18f, 0.20f, 0.93f) : new Color(0.17f, 0.28f, 0.27f, 0.93f));

                RectTransform chip = UiFactory.CreatePanel(textNotesLayer, $"Note_{s.strokeId}", cardBg, pt.ToVector2(), pt.ToVector2(), new Vector2(-95f, -34f), new Vector2(95f, 34f));
                string prefix = isPending ? "[Onay Bekliyor] " : string.Empty;
                UiLabel lbl = UiFactory.CreateText(chip, "Text", $"{prefix}{s.authorName}: {s.noteText}", 13f, ColorPalette.OffWhite, UiTextAlign.MiddleLeft);
                lbl.rectTransform.anchorMin = Vector2.zero;
                lbl.rectTransform.anchorMax = Vector2.one;
                lbl.rectTransform.offsetMin = new Vector2(8f, 4f);
                lbl.rectTransform.offsetMax = new Vector2(-8f, -4f);

                spawnedNoteWidgets.Add(chip.gameObject);
            }
        }

        private void RefreshStatusHeader()
        {
            if (syncStatusLabel == null || activeDocument == null || annotationStore == null) return;

            if (!string.IsNullOrEmpty(transientWarningMessage))
            {
                syncStatusLabel.text = transientWarningMessage;
                syncStatusLabel.color = ColorPalette.WarningBurgundy;
                return;
            }

            int pending = annotationStore.GetPendingAckCount(activeDocument.InteractableId, DefaultPageId);
            int rejected = annotationStore.GetRejectedStaleCount(activeDocument.InteractableId, DefaultPageId);

            if (!annotationStore.IsAuthorityConnected || pending > 0)
            {
                syncStatusLabel.text = $"Çevrim Dışı / Onay Bekleyen İşlem: {pending}" + (rejected > 0 ? $" · Reddedilen Eski Sahiplik: {rejected}" : "");
                syncStatusLabel.color = ColorPalette.WarningBurgundy;
            }
            else
            {
                syncStatusLabel.text = "Ayrı Katman Aktif · Tüm Notlar Kayıtlı & Onaylı" + (rejected > 0 ? $" (Reddedilen Eski: {rejected})" : "");
                syncStatusLabel.color = ColorPalette.Brass;
            }
        }

        private void CaptureAndStoreSnapshot()
        {
            if (overlayTexture == null || activeDocument == null || annotationStore == null) return;
            byte[] png = overlayTexture.EncodeToPNG();
            annotationStore.SavePageSnapshot(activeDocument.InteractableId, DefaultPageId, png);
            isSnapshotDirty = false;
        }

        private void ClampPanOffset()
        {
            float maxPan = 320f * currentZoom;
            panOffset.x = Mathf.Clamp(panOffset.x, -maxPan, maxPan);
            panOffset.y = Mathf.Clamp(panOffset.y, -maxPan, maxPan);
        }

        private void ApplyPageTransform()
        {
            if (documentRect != null)
            {
                documentRect.localScale = Vector3.one * currentZoom;
                documentRect.anchoredPosition = panOffset;
                documentRect.localRotation = Quaternion.Euler(0f, 0f, -90f * rotationQuarterTurns);
            }
            if (zoomText != null)
            {
                zoomText.text = $"%{Mathf.RoundToInt(currentZoom * 100f)}";
            }
        }
    }
}
