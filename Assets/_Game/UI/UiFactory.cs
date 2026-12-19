using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VakaOdasi.Data;

namespace VakaOdasi.UI
{
    public static class UiFactory
    {
        private static Sprite whiteSprite;
        private static TMP_FontAsset cachedFallbackFont;

        public static TMP_FontAsset GetFallbackFont()
        {
            if (cachedFallbackFont != null) return cachedFallbackFont;
            cachedFallbackFont = Resources.Load<TMP_FontAsset>("VakaOdasiFallbackFont");
            if (cachedFallbackFont == null)
            {
                try
                {
                    Font osFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    if (osFont != null)
                    {
                        cachedFallbackFont = TMP_FontAsset.CreateFontAsset(osFont);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[Vaka Odasi] Runtime TMP fallback font oluşturulamadı: {ex.Message}");
                }
            }
            return cachedFallbackFont;
        }

        public static Sprite GetSolidSprite()
        {
            if (whiteSprite != null) return whiteSprite;
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Color[] px = { Color.white, Color.white, Color.white, Color.white };
            tex.SetPixels(px);
            tex.Apply();
            whiteSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
            return whiteSprite;
        }

        public static RectTransform CreatePanel(Transform parent, string name, Color bgColor, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            Image img = go.GetComponent<Image>();
            img.sprite = GetSolidSprite();
            img.color = bgColor;
            return rt;
        }

        public static TextMeshProUGUI CreateText(Transform parent, string name, string text, float fontSize, Color color, TextAlignmentOptions align = TextAlignmentOptions.Left, FontStyles style = FontStyles.Normal)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset fallbackFont = GetFallbackFont();
            if (tmp.font == null && fallbackFont != null)
            {
                tmp.font = fallbackFont;
            }
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.fontStyle = style;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        public static Button CreateButton(Transform parent, string name, string label, Color bgColor, Color textColor, Action onClick, float minHeight = 76f, float fontSize = 24f)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);

            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minHeight = minHeight;
            le.preferredHeight = minHeight;

            Image img = go.GetComponent<Image>();
            img.sprite = GetSolidSprite();
            img.color = bgColor;

            Button btn = go.GetComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.5f);
            btn.colors = colors;

            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            TextMeshProUGUI tmp = CreateText(go.transform, "Label", label, fontSize, textColor, TextAlignmentOptions.Center, FontStyles.Bold);
            RectTransform tr = tmp.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(18f, 6f);
            tr.offsetMax = new Vector2(-18f, -6f);

            return btn;
        }

        public static TMP_InputField CreateInputField(Transform parent, string name, string placeholderText, float minHeight = 72f, TMP_InputField.ContentType contentType = TMP_InputField.ContentType.Standard)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(TMP_InputField), typeof(LayoutElement));
            go.transform.SetParent(parent, false);

            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minHeight = minHeight;
            le.preferredHeight = minHeight;

            Image bg = go.GetComponent<Image>();
            bg.sprite = GetSolidSprite();
            bg.color = ColorPalette.CharcoalElevated;

            GameObject viewport = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(go.transform, false);
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(18f, 8f);
            vpRt.offsetMax = new Vector2(-18f, -8f);

            TextMeshProUGUI placeholder = CreateText(viewport.transform, "Placeholder", placeholderText, 22f, ColorPalette.DisabledText, TextAlignmentOptions.MidlineLeft);
            placeholder.rectTransform.anchorMin = Vector2.zero;
            placeholder.rectTransform.anchorMax = Vector2.one;
            placeholder.rectTransform.offsetMin = Vector2.zero;
            placeholder.rectTransform.offsetMax = Vector2.zero;

            TextMeshProUGUI textComp = CreateText(viewport.transform, "Text", string.Empty, 23f, ColorPalette.OffWhite, TextAlignmentOptions.MidlineLeft);
            textComp.rectTransform.anchorMin = Vector2.zero;
            textComp.rectTransform.anchorMax = Vector2.one;
            textComp.rectTransform.offsetMin = Vector2.zero;
            textComp.rectTransform.offsetMax = Vector2.zero;

            TMP_InputField input = go.GetComponent<TMP_InputField>();
            input.textViewport = vpRt;
            input.textComponent = textComp;
            input.placeholder = placeholder;
            input.contentType = contentType;
            input.caretColor = ColorPalette.Brass;
            return input;
        }

        public static Toggle CreateToggleRow(Transform parent, string name, string label, bool initialValue, Action<bool> onChanged)
        {
            GameObject row = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            LayoutElement le = row.GetComponent<LayoutElement>();
            le.minHeight = 68f;
            le.preferredHeight = 68f;

            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            GameObject boxGo = new GameObject("CheckBox", typeof(RectTransform), typeof(Image), typeof(Toggle), typeof(LayoutElement));
            boxGo.transform.SetParent(row.transform, false);
            LayoutElement boxLe = boxGo.GetComponent<LayoutElement>();
            boxLe.minWidth = 52f;
            boxLe.preferredWidth = 52f;
            boxLe.minHeight = 52f;
            boxLe.preferredHeight = 52f;

            Image boxImg = boxGo.GetComponent<Image>();
            boxImg.sprite = GetSolidSprite();
            boxImg.color = ColorPalette.CharcoalElevated;

            GameObject checkGo = new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
            checkGo.transform.SetParent(boxGo.transform, false);
            RectTransform checkRt = checkGo.GetComponent<RectTransform>();
            checkRt.anchorMin = new Vector2(0.18f, 0.18f);
            checkRt.anchorMax = new Vector2(0.82f, 0.82f);
            checkRt.offsetMin = Vector2.zero;
            checkRt.offsetMax = Vector2.zero;
            Image checkImg = checkGo.GetComponent<Image>();
            checkImg.sprite = GetSolidSprite();
            checkImg.color = ColorPalette.Brass;

            Toggle toggle = boxGo.GetComponent<Toggle>();
            toggle.targetGraphic = boxImg;
            toggle.graphic = checkImg;
            toggle.isOn = initialValue;
            if (onChanged != null)
            {
                toggle.onValueChanged.AddListener(v => onChanged(v));
            }

            TextMeshProUGUI lbl = CreateText(row.transform, "Label", label, 22f, ColorPalette.OffWhite, TextAlignmentOptions.MidlineLeft);
            LayoutElement lblLe = lbl.gameObject.AddComponent<LayoutElement>();
            lblLe.flexibleWidth = 1f;

            return toggle;
        }

        public static Slider CreateSliderRow(Transform parent, string name, string label, float min, float max, float initialValue, Action<float> onChanged, out TextMeshProUGUI valueLabel)
        {
            GameObject row = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            LayoutElement le = row.GetComponent<LayoutElement>();
            le.minHeight = 84f;
            le.preferredHeight = 84f;

            VerticalLayoutGroup vlg = row.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;

            GameObject header = new GameObject("Header", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            header.transform.SetParent(row.transform, false);
            HorizontalLayoutGroup hlg = header.GetComponent<HorizontalLayoutGroup>();
            hlg.childControlWidth = true;
            hlg.childForceExpandWidth = true;

            CreateText(header.transform, "Label", label, 21f, ColorPalette.OffWhite, TextAlignmentOptions.MidlineLeft);
            valueLabel = CreateText(header.transform, "Value", initialValue.ToString("0.00"), 20f, ColorPalette.Brass, TextAlignmentOptions.MidlineRight);

            GameObject sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
            sliderGo.transform.SetParent(row.transform, false);
            LayoutElement sLe = sliderGo.GetComponent<LayoutElement>();
            sLe.minHeight = 42f;
            sLe.preferredHeight = 42f;

            RectTransform bg = CreatePanel(sliderGo.transform, "Background", ColorPalette.CharcoalElevated, new Vector2(0f, 0.32f), new Vector2(1f, 0.68f), Vector2.zero, Vector2.zero);

            GameObject fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            RectTransform faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.32f);
            faRt.anchorMax = new Vector2(1f, 0.68f);
            faRt.offsetMin = Vector2.zero;
            faRt.offsetMax = Vector2.zero;

            RectTransform fill = CreatePanel(fillArea.transform, "Fill", ColorPalette.Brass, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            GameObject handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            RectTransform haRt = handleArea.GetComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(14f, 0f);
            haRt.offsetMax = new Vector2(-14f, 0f);

            RectTransform handle = CreatePanel(handleArea.transform, "Handle", ColorPalette.OffWhite, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-14f, -18f), new Vector2(14f, 18f));

            Slider slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = initialValue;

            TextMeshProUGUI capturedValue = valueLabel;
            slider.onValueChanged.AddListener(v =>
            {
                if (capturedValue != null) capturedValue.text = v.ToString("0.00");
                onChanged?.Invoke(v);
            });

            return slider;
        }
    }
}
