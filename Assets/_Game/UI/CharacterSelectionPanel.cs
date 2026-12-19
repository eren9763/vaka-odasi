using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VakaOdasi.Data;
using VakaOdasi.Room;

namespace VakaOdasi.UI
{
    public sealed class CharacterSelectionPanel : MonoBehaviour
    {
        private GameObject rootPanel;
        private RawImage preview3DImage;
        private TextMeshProUGUI selectedNameText;
        private TextMeshProUGUI selectedArchetypeText;
        private TextMeshProUGUI previewQualityBadge;
        private Button confirmButton;
        private Transform gridContainer;

        private CharacterCatalog catalog;
        private CharacterPreviewRig previewRig;
        private string committedCharacterId;
        private string pendingCharacterId;
        private readonly Dictionary<string, string> reservedByNickname = new Dictionary<string, string>();
        private readonly Dictionary<string, Button> portraitButtons = new Dictionary<string, Button>();
        private readonly Dictionary<string, TextMeshProUGUI> portraitStatusLabels = new Dictionary<string, TextMeshProUGUI>();
        private readonly Dictionary<string, Image> portraitBorders = new Dictionary<string, Image>();

        public bool IsOpen => rootPanel != null && rootPanel.activeSelf;
        public event Action<string> OnCharacterConfirmed;
        public event Action OnCloseRequested;

        public void BuildUi(Transform parent, CharacterCatalog characterCatalog, CharacterPreviewRig rig)
        {
            catalog = characterCatalog;
            previewRig = rig;

            RectTransform rt = UiFactory.CreatePanel(parent, "CharacterSelectionPanel", ColorPalette.CharcoalPanel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            rootPanel = rt.gameObject;

            // Üst başlık
            RectTransform header = UiFactory.CreatePanel(rt, "Header", ColorPalette.Charcoal, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -86f), Vector2.zero);
            TextMeshProUGUI title = UiFactory.CreateText(header, "Title", "KARAKTER SEÇİMİ · 12 DEDEKTİF", 28f, ColorPalette.OffWhite, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
            title.rectTransform.anchorMin = Vector2.zero;
            title.rectTransform.anchorMax = Vector2.one;
            title.rectTransform.offsetMin = new Vector2(28f, 0f);
            title.rectTransform.offsetMax = new Vector2(-180f, 0f);

            Button backBtn = UiFactory.CreateButton(header, "BackBtn", "Geri", ColorPalette.CharcoalElevated, ColorPalette.OffWhite, () => OnCloseRequested?.Invoke(), 60f, 22f);
            RectTransform backRt = backBtn.GetComponent<RectTransform>();
            backRt.anchorMin = new Vector2(1f, 0.5f);
            backRt.anchorMax = new Vector2(1f, 0.5f);
            backRt.sizeDelta = new Vector2(140f, 60f);
            backRt.anchoredPosition = new Vector2(-92f, 0f);

            // Sol panel: Döndürülebilen 3D karakter önizlemesi
            RectTransform leftPane = UiFactory.CreatePanel(rt, "LeftPreviewPane", ColorPalette.Charcoal, new Vector2(0.02f, 0.04f), new Vector2(0.38f, 0.88f), Vector2.zero, Vector2.zero);

            GameObject previewGo = new GameObject("Preview3D", typeof(RectTransform), typeof(RawImage), typeof(PreviewTurntableDragArea));
            previewGo.transform.SetParent(leftPane, false);
            RectTransform pRt = previewGo.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.06f, 0.24f);
            pRt.anchorMax = new Vector2(0.94f, 0.90f);
            pRt.offsetMin = Vector2.zero;
            pRt.offsetMax = Vector2.zero;
            preview3DImage = previewGo.GetComponent<RawImage>();
            preview3DImage.color = Color.white;
            if (previewRig != null)
            {
                preview3DImage.texture = previewRig.PreviewTexture;
                previewGo.GetComponent<PreviewTurntableDragArea>().OnHorizontalDrag += dx => previewRig.RotateByDrag(dx);
            }

            previewQualityBadge = UiFactory.CreateText(leftPane, "QualityBadge", "Geçici 3D Siluet · Döndürmek için sürükleyin", 17f, ColorPalette.Brass, TextAlignmentOptions.Center);
            previewQualityBadge.rectTransform.anchorMin = new Vector2(0.05f, 0.91f);
            previewQualityBadge.rectTransform.anchorMax = new Vector2(0.95f, 0.98f);
            previewQualityBadge.rectTransform.offsetMin = Vector2.zero;
            previewQualityBadge.rectTransform.offsetMax = Vector2.zero;

            selectedNameText = UiFactory.CreateText(leftPane, "CharName", "Selin Kaya", 28f, ColorPalette.OffWhite, TextAlignmentOptions.Center, FontStyles.Bold);
            selectedNameText.rectTransform.anchorMin = new Vector2(0.05f, 0.16f);
            selectedNameText.rectTransform.anchorMax = new Vector2(0.95f, 0.23f);
            selectedNameText.rectTransform.offsetMin = Vector2.zero;
            selectedNameText.rectTransform.offsetMax = Vector2.zero;

            selectedArchetypeText = UiFactory.CreateText(leftPane, "CharArchetype", "Kısa saçlı · Trençkot (Oynanış avantajı yok)", 18f, ColorPalette.MutedOffWhite, TextAlignmentOptions.Center);
            selectedArchetypeText.rectTransform.anchorMin = new Vector2(0.05f, 0.11f);
            selectedArchetypeText.rectTransform.anchorMax = new Vector2(0.95f, 0.16f);
            selectedArchetypeText.rectTransform.offsetMin = Vector2.zero;
            selectedArchetypeText.rectTransform.offsetMax = Vector2.zero;

            confirmButton = UiFactory.CreateButton(leftPane, "ConfirmCharBtn", "Karakteri Onayla", ColorPalette.Brass, ColorPalette.Charcoal, ConfirmSelection, 70f, 22f);
            RectTransform cRt = confirmButton.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.08f, 0.02f);
            cRt.anchorMax = new Vector2(0.92f, 0.10f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;

            // Sağ panel: 4x3 portre dizilimi (dar cihazlarda dikey kaydırma destekli)
            RectTransform rightPane = UiFactory.CreatePanel(rt, "RightGridPane", ColorPalette.Charcoal, new Vector2(0.40f, 0.04f), new Vector2(0.98f, 0.88f), Vector2.zero, Vector2.zero);

            GameObject scrollGo = new GameObject("ScrollView", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(rightPane, false);
            RectTransform sRt = scrollGo.GetComponent<RectTransform>();
            sRt.anchorMin = Vector2.zero;
            sRt.anchorMax = Vector2.one;
            sRt.offsetMin = new Vector2(14f, 14f);
            sRt.offsetMax = new Vector2(-14f, -14f);

            GameObject contentGo = new GameObject("GridContent", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;

            GridLayoutGroup grid = contentGo.GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.cellSize = new Vector2(238f, 228f);
            grid.spacing = new Vector2(14f, 14f);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.childAlignment = TextAnchor.UpperCenter;

            ContentSizeFitter csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28f;

            gridContainer = contentGo.transform;
            PopulateGrid();
            rootPanel.SetActive(false);
        }

        private void PopulateGrid()
        {
            if (catalog == null || gridContainer == null) return;

            IReadOnlyList<DetectiveCharacterDefinition> roster = catalog.Characters;
            for (int i = 0; i < roster.Count; i++)
            {
                DetectiveCharacterDefinition def = roster[i];
                GameObject tile = new GameObject($"Portrait_{def.CharacterId}", typeof(RectTransform), typeof(Image), typeof(Button));
                tile.transform.SetParent(gridContainer, false);

                Image borderImg = tile.GetComponent<Image>();
                borderImg.sprite = UiFactory.GetSolidSprite();
                borderImg.color = ColorPalette.CharcoalElevated;
                portraitBorders[def.CharacterId] = borderImg;

                RectTransform inner = UiFactory.CreatePanel(tile.transform, "Inner", ColorPalette.Charcoal, Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -4f));

                GameObject imgGo = new GameObject("PortraitArt", typeof(RectTransform), typeof(Image));
                imgGo.transform.SetParent(inner, false);
                RectTransform artRt = imgGo.GetComponent<RectTransform>();
                artRt.anchorMin = new Vector2(0.04f, 0.28f);
                artRt.anchorMax = new Vector2(0.96f, 0.96f);
                artRt.offsetMin = Vector2.zero;
                artRt.offsetMax = Vector2.zero;

                Image artImg = imgGo.GetComponent<Image>();
                if (def.PortraitSprite != null)
                {
                    artImg.sprite = def.PortraitSprite;
                    artImg.preserveAspect = true;
                    artImg.color = Color.white;
                }
                else
                {
                    artImg.sprite = UiFactory.GetSolidSprite();
                    artImg.color = def.PrimaryGarmentColor;
                }

                TextMeshProUGUI nameLbl = UiFactory.CreateText(inner, "Name", def.DisplayName, 18f, ColorPalette.OffWhite, TextAlignmentOptions.Center, FontStyles.Bold);
                nameLbl.rectTransform.anchorMin = new Vector2(0.04f, 0.14f);
                nameLbl.rectTransform.anchorMax = new Vector2(0.96f, 0.27f);
                nameLbl.rectTransform.offsetMin = Vector2.zero;
                nameLbl.rectTransform.offsetMax = Vector2.zero;

                TextMeshProUGUI statusLbl = UiFactory.CreateText(inner, "Status", "Uygun", 15f, ColorPalette.MutedOffWhite, TextAlignmentOptions.Center);
                statusLbl.rectTransform.anchorMin = new Vector2(0.04f, 0.02f);
                statusLbl.rectTransform.anchorMax = new Vector2(0.96f, 0.14f);
                statusLbl.rectTransform.offsetMin = Vector2.zero;
                statusLbl.rectTransform.offsetMax = Vector2.zero;
                portraitStatusLabels[def.CharacterId] = statusLbl;

                Button btn = tile.GetComponent<Button>();
                string capturedId = def.CharacterId;
                btn.onClick.AddListener(() => SelectPending(capturedId));
                portraitButtons[def.CharacterId] = btn;
            }
        }

        public void Open(string currentCharacterId, Dictionary<string, string> reservedMap)
        {
            committedCharacterId = string.IsNullOrWhiteSpace(currentCharacterId) ? "det_f01" : currentCharacterId;
            pendingCharacterId = committedCharacterId;

            reservedByNickname.Clear();
            if (reservedMap != null)
            {
                foreach (var kv in reservedMap)
                {
                    reservedByNickname[kv.Key] = kv.Value;
                }
            }

            if (previewRig != null && preview3DImage != null)
            {
                preview3DImage.texture = previewRig.PreviewTexture;
            }

            SelectPending(pendingCharacterId);
            rootPanel.SetActive(true);
        }

        public void Close()
        {
            if (rootPanel != null) rootPanel.SetActive(false);
        }

        private void SelectPending(string characterId)
        {
            pendingCharacterId = characterId;
            DetectiveCharacterDefinition def = catalog != null ? catalog.GetById(characterId) : null;
            if (def != null)
            {
                selectedNameText.text = $"{def.DisplayName} ({def.Age})";
                selectedArchetypeText.text = $"{def.ArchetypeLabel} · Oynanış avantajı yok";
                previewQualityBadge.text = def.IsStage1TargetPreview
                    ? "Aşama 1 Temsili 3D Önizleme · Döndürmek için sürükleyin"
                    : "Geçici 3D Siluet (Aşama 2'de tam rig) · Döndürmek için sürükleyin";

                if (previewRig != null)
                {
                    previewRig.ShowCharacter(def);
                }
            }

            RefreshTileStates();
        }

        private void RefreshTileStates()
        {
            bool pendingIsReserved = reservedByNickname.TryGetValue(pendingCharacterId, out string reservedOwner);
            if (confirmButton != null)
            {
                confirmButton.interactable = !pendingIsReserved;
                TextMeshProUGUI lbl = confirmButton.GetComponentInChildren<TextMeshProUGUI>();
                if (lbl != null)
                {
                    lbl.text = pendingIsReserved
                        ? $"Seçilemez ({reservedOwner})"
                        : (pendingCharacterId == committedCharacterId ? "Mevcut Karakter (Onayla)" : "Karakteri Onayla");
                }
            }

            foreach (var kv in portraitStatusLabels)
            {
                string id = kv.Key;
                TextMeshProUGUI lbl = kv.Value;
                Image border = portraitBorders[id];

                if (reservedByNickname.TryGetValue(id, out string owner))
                {
                    lbl.text = $"Seçildi: {owner}";
                    lbl.color = ColorPalette.WarningBurgundy;
                    border.color = ColorPalette.WarningBurgundy;
                }
                else if (id == pendingCharacterId)
                {
                    lbl.text = id == committedCharacterId ? "Seçili (Mevcut)" : "Önizleniyor";
                    lbl.color = ColorPalette.Brass;
                    border.color = ColorPalette.Brass;
                }
                else if (id == committedCharacterId)
                {
                    lbl.text = "Seçili";
                    lbl.color = ColorPalette.PalePetrol;
                    border.color = ColorPalette.PalePetrol;
                }
                else
                {
                    lbl.text = "Uygun";
                    lbl.color = ColorPalette.MutedOffWhite;
                    border.color = ColorPalette.CharcoalElevated;
                }
            }
        }

        private void ConfirmSelection()
        {
            if (reservedByNickname.ContainsKey(pendingCharacterId))
            {
                return;
            }

            committedCharacterId = pendingCharacterId;
            OnCharacterConfirmed?.Invoke(committedCharacterId);
            Close();
        }
    }
}
