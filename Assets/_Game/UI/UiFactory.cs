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
        private static Font legacyBuiltinFont;
        private static bool? cachedTmpHealthy;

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

        public static Font GetLegacyBuiltinFont()
        {
            if (legacyBuiltinFont != null) return legacyBuiltinFont;
            legacyBuiltinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (legacyBuiltinFont == null)
            {
                legacyBuiltinFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            return legacyBuiltinFont;
        }

        public static bool IsTmpHealthy()
        {
            if (cachedTmpHealthy.HasValue)
            {
                return cachedTmpHealthy.Value;
            }

            try
            {
                UnityEngine.Object settingsAsset = Resources.Load("TMP Settings");
                UnityEngine.Object styleAsset = Resources.Load("Style Sheets/Default Style Sheet");
                if (settingsAsset == null || styleAsset == null)
                {
                    cachedTmpHealthy = false;
                    return false;
                }

                TMP_FontAsset defaultFont = TMP_Settings.defaultFontAsset;
                bool ok = defaultFont != null &&
                          defaultFont.material != null &&
                          defaultFont.material.shader != null &&
                          defaultFont.atlasTextures != null &&
                          defaultFont.atlasTextures.Length > 0 &&
                          defaultFont.atlasTextures[0] != null;

                cachedTmpHealthy = ok;
                return ok;
            }
            catch
            {
                cachedTmpHealthy = false;
                return false;
            }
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

        public static UiLabel CreateText(Transform parent, string name, string text, float fontSize, Color color, UiTextAlign align = UiTextAlign.TopLeft, bool bold = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            UiLabel label = go.AddComponent<UiLabel>();

            if (IsTmpHealthy())
            {
                TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
                tmp.text = text ?? string.Empty;
                tmp.fontSize = fontSize;
                tmp.color = color;
                tmp.alignment = ToTmpAlign(align);
                tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
                tmp.textWrappingMode = TextWrappingModes.Normal;
                tmp.raycastTarget = false;
                label.BindTmp(tmp);
            }
            else
            {
                Text txt = go.AddComponent<Text>();
                txt.font = GetLegacyBuiltinFont();
                txt.text = text ?? string.Empty;
                txt.fontSize = Mathf.RoundToInt(fontSize);
                txt.color = color;
                txt.alignment = ToLegacyAlign(align);
                txt.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
                txt.horizontalOverflow = HorizontalWrapMode.Wrap;
                txt.verticalOverflow = VerticalWrapMode.Overflow;
                txt.raycastTarget = false;
                label.BindLegacy(txt);
            }

            return label;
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

            UiLabel lbl = CreateText(go.transform, "Label", label, fontSize, textColor, UiTextAlign.Center, true);
            RectTransform tr = lbl.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(18f, 6f);
            tr.offsetMax = new Vector2(-18f, -6f);

            return btn;
        }

        public static UiInput CreateInputField(Transform parent, string name, string placeholderText, float minHeight = 72f, bool isPassword = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);

            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minHeight = minHeight;
            le.preferredHeight = minHeight;

            Image bg = go.GetComponent<Image>();
            bg.sprite = GetSolidSprite();
            bg.color = ColorPalette.CharcoalElevated;

            UiInput wrapper = go.AddComponent<UiInput>();

            GameObject viewport = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(go.transform, false);
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(18f, 8f);
            vpRt.offsetMax = new Vector2(-18f, -8f);

            if (IsTmpHealthy())
            {
                UiLabel ph = CreateText(viewport.transform, "Placeholder", placeholderText, 22f, ColorPalette.DisabledText, UiTextAlign.MiddleLeft);
                ph.rectTransform.anchorMin = Vector2.zero;
                ph.rectTransform.anchorMax = Vector2.one;
                ph.rectTransform.offsetMin = Vector2.zero;
                ph.rectTransform.offsetMax = Vector2.zero;

                UiLabel tx = CreateText(viewport.transform, "Text", string.Empty, 23f, ColorPalette.OffWhite, UiTextAlign.MiddleLeft);
                tx.rectTransform.anchorMin = Vector2.zero;
                tx.rectTransform.anchorMax = Vector2.one;
                tx.rectTransform.offsetMin = Vector2.zero;
                tx.rectTransform.offsetMax = Vector2.zero;

                TMP_InputField input = go.AddComponent<TMP_InputField>();
                input.textViewport = vpRt;
                input.textComponent = tx.GetComponent<TextMeshProUGUI>();
                input.placeholder = ph.GetComponent<TextMeshProUGUI>();
                input.contentType = isPassword ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
                input.caretColor = ColorPalette.Brass;
                wrapper.BindTmp(input);
            }
            else
            {
                GameObject phGo = new GameObject("Placeholder", typeof(RectTransform), typeof(Text));
                phGo.transform.SetParent(viewport.transform, false);
                RectTransform phRt = phGo.GetComponent<RectTransform>();
                phRt.anchorMin = Vector2.zero;
                phRt.anchorMax = Vector2.one;
                phRt.offsetMin = Vector2.zero;
                phRt.offsetMax = Vector2.zero;
                Text phTxt = phGo.GetComponent<Text>();
                phTxt.font = GetLegacyBuiltinFont();
                phTxt.text = placeholderText;
                phTxt.fontSize = 22;
                phTxt.color = ColorPalette.DisabledText;
                phTxt.alignment = TextAnchor.MiddleLeft;

                GameObject txGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
                txGo.transform.SetParent(viewport.transform, false);
                RectTransform txRt = txGo.GetComponent<RectTransform>();
                txRt.anchorMin = Vector2.zero;
                txRt.anchorMax = Vector2.one;
                txRt.offsetMin = Vector2.zero;
                txRt.offsetMax = Vector2.zero;
                Text txComp = txGo.GetComponent<Text>();
                txComp.font = GetLegacyBuiltinFont();
                txComp.text = string.Empty;
                txComp.fontSize = 23;
                txComp.color = ColorPalette.OffWhite;
                txComp.alignment = TextAnchor.MiddleLeft;
                txComp.supportRichText = false;

                InputField input = go.AddComponent<InputField>();
                input.textComponent = txComp;
                input.placeholder = phTxt;
                input.contentType = isPassword ? InputField.ContentType.Password : InputField.ContentType.Standard;
                input.caretColor = ColorPalette.Brass;
                wrapper.BindLegacy(input);
            }

            return wrapper;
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

            UiLabel lbl = CreateText(row.transform, "Label", label, 22f, ColorPalette.OffWhite, UiTextAlign.MiddleLeft);
            LayoutElement lblLe = lbl.gameObject.AddComponent<LayoutElement>();
            lblLe.flexibleWidth = 1f;

            return toggle;
        }

        public static Slider CreateSliderRow(Transform parent, string name, string label, float min, float max, float initialValue, Action<float> onChanged, out UiLabel valueLabel)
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

            CreateText(header.transform, "Label", label, 21f, ColorPalette.OffWhite, UiTextAlign.MiddleLeft);
            valueLabel = CreateText(header.transform, "Value", initialValue.ToString("0.00"), 20f, ColorPalette.Brass, UiTextAlign.MiddleRight);

            GameObject sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
            sliderGo.transform.SetParent(row.transform, false);
            LayoutElement sLe = sliderGo.GetComponent<LayoutElement>();
            sLe.minHeight = 42f;
            sLe.preferredHeight = 42f;

            CreatePanel(sliderGo.transform, "Background", ColorPalette.CharcoalElevated, new Vector2(0f, 0.32f), new Vector2(1f, 0.68f), Vector2.zero, Vector2.zero);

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

            UiLabel capturedValue = valueLabel;
            slider.onValueChanged.AddListener(v =>
            {
                if (capturedValue != null) capturedValue.text = v.ToString("0.00");
                onChanged?.Invoke(v);
            });

            return slider;
        }

        private static TextAlignmentOptions ToTmpAlign(UiTextAlign align)
        {
            switch (align)
            {
                case UiTextAlign.MiddleLeft: return TextAlignmentOptions.MidlineLeft;
                case UiTextAlign.BottomLeft: return TextAlignmentOptions.BottomLeft;
                case UiTextAlign.Center: return TextAlignmentOptions.Center;
                case UiTextAlign.MiddleRight: return TextAlignmentOptions.MidlineRight;
                default: return TextAlignmentOptions.TopLeft;
            }
        }

        private static TextAnchor ToLegacyAlign(UiTextAlign align)
        {
            switch (align)
            {
                case UiTextAlign.MiddleLeft: return TextAnchor.MiddleLeft;
                case UiTextAlign.BottomLeft: return TextAnchor.LowerLeft;
                case UiTextAlign.Center: return TextAnchor.MiddleCenter;
                case UiTextAlign.MiddleRight: return TextAnchor.MiddleRight;
                default: return TextAnchor.UpperLeft;
            }
        }
    }
}
