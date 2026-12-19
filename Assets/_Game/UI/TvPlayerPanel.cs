using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VakaOdasi.Data;
using VakaOdasi.Room;

namespace VakaOdasi.UI
{
    public sealed class TvPlayerPanel : MonoBehaviour
    {
        private GameObject rootPanel;
        private RawImage screenPreview;
        private TextMeshProUGUI statusText;
        private Button powerButton;
        private OfficeTvInteractable tvTarget;

        public bool IsOpen => rootPanel != null && rootPanel.activeSelf;
        public event Action OnCloseRequested;

        public void BuildUi(Transform parent)
        {
            RectTransform panelRt = UiFactory.CreatePanel(parent, "TvPlayerPanel", new Color(0.05f, 0.06f, 0.07f, 0.96f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            rootPanel = panelRt.gameObject;

            RectTransform header = UiFactory.CreatePanel(panelRt, "Header", ColorPalette.Charcoal, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -86f), Vector2.zero);
            TextMeshProUGUI title = UiFactory.CreateText(header, "Title", "BÜRO TELEVİZYONU · KALİBRASYON TEST MODU", 24f, ColorPalette.OffWhite, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            title.rectTransform.anchorMin = Vector2.zero;
            title.rectTransform.anchorMax = Vector2.one;
            title.rectTransform.offsetMin = new Vector2(28f, 0f);
            title.rectTransform.offsetMax = new Vector2(-28f, 0f);

            RectTransform frame = UiFactory.CreatePanel(panelRt, "ScreenFrame", ColorPalette.CharcoalElevated, new Vector2(0.12f, 0.18f), new Vector2(0.88f, 0.85f), Vector2.zero, Vector2.zero);
            GameObject imgGo = new GameObject("TvScreen", typeof(RectTransform), typeof(RawImage));
            imgGo.transform.SetParent(frame, false);
            RectTransform imgRt = imgGo.GetComponent<RectTransform>();
            imgRt.anchorMin = Vector2.zero;
            imgRt.anchorMax = Vector2.one;
            imgRt.offsetMin = new Vector2(10f, 10f);
            imgRt.offsetMax = new Vector2(-10f, -10f);
            screenPreview = imgGo.GetComponent<RawImage>();

            // Video yokken sahte zaman çizelgesi oynatılmaz; açık durum bildirimi gösterilir.
            statusText = UiFactory.CreateText(panelRt, "StatusNote", "Aktif medya kaydı yok · Yerel kalibrasyon deseni gösteriliyor", 20f, ColorPalette.MutedOffWhite, TextAlignmentOptions.Center);
            statusText.rectTransform.anchorMin = new Vector2(0.1f, 0.10f);
            statusText.rectTransform.anchorMax = new Vector2(0.9f, 0.16f);
            statusText.rectTransform.offsetMin = Vector2.zero;
            statusText.rectTransform.offsetMax = Vector2.zero;

            RectTransform controls = UiFactory.CreatePanel(panelRt, "Controls", ColorPalette.Charcoal, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 92f));
            HorizontalLayoutGroup hlg = controls.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(28, 28, 12, 12);
            hlg.spacing = 18f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlHeight = true;
            hlg.childControlWidth = false;

            powerButton = UiFactory.CreateButton(controls, "PowerBtn", "TV'yi Kapat", ColorPalette.PalePetrol, ColorPalette.OffWhite, ToggleTvPower, 68f, 22f);
            powerButton.GetComponent<LayoutElement>().minWidth = 220f;

            Button backBtn = UiFactory.CreateButton(controls, "BackBtn", "Tam Ekrandan Çık", ColorPalette.Brass, ColorPalette.Charcoal, () => OnCloseRequested?.Invoke(), 68f, 22f);
            backBtn.GetComponent<LayoutElement>().minWidth = 240f;

            rootPanel.SetActive(false);
        }

        public void Open(OfficeTvInteractable tv)
        {
            tvTarget = tv;
            RefreshState();
            rootPanel.SetActive(true);
        }

        public void Close()
        {
            if (rootPanel != null) rootPanel.SetActive(false);
        }

        private void ToggleTvPower()
        {
            if (tvTarget == null) return;
            tvTarget.TogglePower();
            RefreshState();
        }

        private void RefreshState()
        {
            bool on = tvTarget != null && tvTarget.IsPoweredOn;
            if (screenPreview != null)
            {
                screenPreview.texture = on ? tvTarget.CalibrationTexture : null;
                screenPreview.color = on ? Color.white : new Color(0.05f, 0.06f, 0.06f, 1f);
            }

            if (statusText != null)
            {
                statusText.text = on
                    ? "Aktif medya kaydı yok · Yerel kalibrasyon deseni gösteriliyor (sahte zaman çizelgesi yok)"
                    : "TV kapalı";
            }

            if (powerButton != null)
            {
                TextMeshProUGUI lbl = powerButton.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null) lbl.text = on ? "TV'yi Kapat" : "TV'yi Aç";
            }
        }
    }
}
