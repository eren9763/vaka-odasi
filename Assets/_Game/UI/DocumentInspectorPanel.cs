using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VakaOdasi.Data;
using VakaOdasi.Room;

namespace VakaOdasi.UI
{
    public sealed class DocumentInspectorPanel : MonoBehaviour, IDragHandler, IScrollHandler
    {
        private GameObject rootPanel;
        private RawImage documentImage;
        private RectTransform documentRect;
        private TextMeshProUGUI titleText;
        private TextMeshProUGUI codeText;
        private TextMeshProUGUI zoomText;

        private float currentZoom = 1f;
        private Vector2 panOffset = Vector2.zero;
        private InspectableDocument activeDocument;

        public bool IsOpen => rootPanel != null && rootPanel.activeSelf;
        public event Action OnReleaseRequested;

        public void BuildUi(Transform parent)
        {
            RectTransform panelRt = UiFactory.CreatePanel(parent, "DocumentInspectorPanel", new Color(0.06f, 0.07f, 0.08f, 0.94f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            rootPanel = panelRt.gameObject;

            // Üst çubuk: Belge başlığı, numarası ve Aşama 1 devre dışı işaretleme araçları
            RectTransform topBar = UiFactory.CreatePanel(panelRt, "TopBar", ColorPalette.Charcoal, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -92f), Vector2.zero);
            HorizontalLayoutGroup topLayout = topBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            topLayout.padding = new RectOffset(24, 24, 12, 12);
            topLayout.spacing = 14f;
            topLayout.childAlignment = TextAnchor.MiddleLeft;
            topLayout.childControlHeight = true;
            topLayout.childControlWidth = false;

            titleText = UiFactory.CreateText(topBar, "DocTitle", "TEST BELGESİ A", 26f, ColorPalette.OffWhite, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            titleText.gameObject.AddComponent<LayoutElement>().minWidth = 260f;

            codeText = UiFactory.CreateText(topBar, "DocNumber", "DOC-TEST-001", 20f, ColorPalette.Brass, TextAlignmentOptions.MidlineLeft);
            codeText.gameObject.AddComponent<LayoutElement>().minWidth = 190f;

            // Aşama 1'de devre dışı çizim/işaretleme araçları yerleşimi
            string[] disabledTools = { "Kalem (Kapalı)", "İşaretleyici (Kapalı)", "Silgi (Kapalı)", "Geri Al (Kapalı)" };
            for (int i = 0; i < disabledTools.Length; i++)
            {
                Button toolBtn = UiFactory.CreateButton(topBar, $"Tool_{i}", disabledTools[i], ColorPalette.DisabledSurface, ColorPalette.DisabledText, null, 64f, 18f);
                toolBtn.interactable = false;
                toolBtn.gameObject.GetComponent<LayoutElement>().minWidth = 175f;
            }

            // Orta belge görünüm alanı (yakınlaştır & kaydır)
            RectTransform viewport = UiFactory.CreatePanel(panelRt, "Viewport", new Color(0.11f, 0.13f, 0.14f, 1f), new Vector2(0.06f, 0.14f), new Vector2(0.94f, 0.87f), Vector2.zero, Vector2.zero);
            viewport.gameObject.AddComponent<RectMask2D>();

            GameObject imgGo = new GameObject("DocumentCanvas", typeof(RectTransform), typeof(RawImage));
            imgGo.transform.SetParent(viewport, false);
            documentRect = imgGo.GetComponent<RectTransform>();
            documentRect.anchorMin = new Vector2(0.5f, 0.5f);
            documentRect.anchorMax = new Vector2(0.5f, 0.5f);
            documentRect.sizeDelta = new Vector2(540f, 720f);
            documentImage = imgGo.GetComponent<RawImage>();

            // Alt eylem çubuğu: Yakınlaştır, Uzaklaştır, Sıfırla, Bırak
            RectTransform bottomBar = UiFactory.CreatePanel(panelRt, "BottomBar", ColorPalette.Charcoal, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 96f));
            HorizontalLayoutGroup botLayout = bottomBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            botLayout.padding = new RectOffset(24, 24, 12, 12);
            botLayout.spacing = 16f;
            botLayout.childAlignment = TextAnchor.MiddleCenter;
            botLayout.childControlHeight = true;
            botLayout.childControlWidth = false;

            Button zoomOut = UiFactory.CreateButton(bottomBar, "ZoomOut", "− Uzaklaştır", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => SetZoom(currentZoom - 0.25f), 68f, 22f);
            zoomOut.GetComponent<LayoutElement>().minWidth = 185f;

            zoomText = UiFactory.CreateText(bottomBar, "ZoomValue", "%100", 22f, ColorPalette.Brass, TextAlignmentOptions.Center, FontStyles.Bold);
            zoomText.gameObject.AddComponent<LayoutElement>().minWidth = 96f;

            Button zoomIn = UiFactory.CreateButton(bottomBar, "ZoomIn", "+ Yakınlaştır", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => SetZoom(currentZoom + 0.25f), 68f, 22f);
            zoomIn.GetComponent<LayoutElement>().minWidth = 185f;

            Button resetBtn = UiFactory.CreateButton(bottomBar, "ResetView", "Görünümü Sıfırla", ColorPalette.PalePetrol, ColorPalette.OffWhite, ResetView, 68f, 22f);
            resetBtn.GetComponent<LayoutElement>().minWidth = 220f;

            Button releaseBtn = UiFactory.CreateButton(bottomBar, "ReleaseDoc", "Belgeyi Bırak", ColorPalette.Brass, ColorPalette.Charcoal, () => OnReleaseRequested?.Invoke(), 68f, 22f);
            releaseBtn.GetComponent<LayoutElement>().minWidth = 220f;

            rootPanel.SetActive(false);
        }

        public void Open(InspectableDocument doc)
        {
            activeDocument = doc;
            if (doc != null)
            {
                doc.EnsureDocumentTexture();
                titleText.text = doc.DocumentTitle;
                codeText.text = doc.DocumentNumber;
                documentImage.texture = doc.DocumentTexture;
            }

            ResetView();
            rootPanel.SetActive(true);
        }

        public void Close()
        {
            activeDocument = null;
            if (rootPanel != null)
            {
                rootPanel.SetActive(false);
            }
        }

        public void ResetView()
        {
            currentZoom = 1f;
            panOffset = Vector2.zero;
            ApplyTransform();
        }

        public void SetZoom(float zoom)
        {
            currentZoom = Mathf.Clamp(zoom, 0.85f, 2.75f);
            ApplyTransform();
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!IsOpen) return;
            panOffset += eventData.delta;
            float maxPan = 280f * currentZoom;
            panOffset.x = Mathf.Clamp(panOffset.x, -maxPan, maxPan);
            panOffset.y = Mathf.Clamp(panOffset.y, -maxPan, maxPan);
            ApplyTransform();
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (!IsOpen) return;
            SetZoom(currentZoom + eventData.scrollDelta.y * 0.12f);
        }

        private void ApplyTransform()
        {
            if (documentRect != null)
            {
                documentRect.localScale = Vector3.one * currentZoom;
                documentRect.anchoredPosition = panOffset;
            }
            if (zoomText != null)
            {
                zoomText.text = $"%{Mathf.RoundToInt(currentZoom * 100f)}";
            }
        }
    }
}
