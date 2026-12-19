using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace VakaOdasi.UI
{
    public enum UiTextAlign
    {
        TopLeft,
        MiddleLeft,
        BottomLeft,
        Center,
        MiddleRight
    }

    public sealed class UiLabel : MonoBehaviour
    {
        private Text legacyText;
        private TextMeshProUGUI tmpText;

        public RectTransform rectTransform => (RectTransform)transform;

        public string text
        {
            get => tmpText != null ? tmpText.text : (legacyText != null ? legacyText.text : string.Empty);
            set
            {
                if (tmpText != null) tmpText.text = value ?? string.Empty;
                if (legacyText != null) legacyText.text = value ?? string.Empty;
            }
        }

        public Color color
        {
            get => tmpText != null ? tmpText.color : (legacyText != null ? legacyText.color : Color.white);
            set
            {
                if (tmpText != null) tmpText.color = value;
                if (legacyText != null) legacyText.color = value;
            }
        }

        public float fontSize
        {
            get => tmpText != null ? tmpText.fontSize : (legacyText != null ? legacyText.fontSize : 18f);
            set
            {
                if (tmpText != null) tmpText.fontSize = value;
                if (legacyText != null) legacyText.fontSize = Mathf.RoundToInt(value);
            }
        }

        public void BindTmp(TextMeshProUGUI tmp)
        {
            tmpText = tmp;
        }

        public void BindLegacy(Text txt)
        {
            legacyText = txt;
        }
    }

    public sealed class UiInput : MonoBehaviour
    {
        private InputField legacyInput;
        private TMP_InputField tmpInput;

        public string text
        {
            get => tmpInput != null ? tmpInput.text : (legacyInput != null ? legacyInput.text : string.Empty);
            set
            {
                if (tmpInput != null) tmpInput.text = value ?? string.Empty;
                if (legacyInput != null) legacyInput.text = value ?? string.Empty;
            }
        }

        public int characterLimit
        {
            get => tmpInput != null ? tmpInput.characterLimit : (legacyInput != null ? legacyInput.characterLimit : 0);
            set
            {
                if (tmpInput != null) tmpInput.characterLimit = value;
                if (legacyInput != null) legacyInput.characterLimit = value;
            }
        }

        public void SetPasswordMode(bool isPassword)
        {
            if (tmpInput != null)
            {
                tmpInput.contentType = isPassword ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
                tmpInput.ForceLabelUpdate();
            }

            if (legacyInput != null)
            {
                legacyInput.contentType = isPassword ? InputField.ContentType.Password : InputField.ContentType.Standard;
                legacyInput.ForceLabelUpdate();
            }
        }

        public void BindTmp(TMP_InputField input)
        {
            tmpInput = input;
        }

        public void BindLegacy(InputField input)
        {
            legacyInput = input;
        }
    }
}
