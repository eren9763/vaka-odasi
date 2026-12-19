using UnityEngine;
using VakaOdasi.Data;

namespace VakaOdasi.Interaction
{
    public sealed class HighlightableSurface : MonoBehaviour
    {
        [SerializeField] private Renderer[] targetRenderers;
        [SerializeField] private Color highlightEmission = new Color(0.765f, 0.608f, 0.384f, 1f);
        [SerializeField] private float emissionIntensity = 0.28f;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock propertyBlock;
        private bool isHighlighted;

        private void Awake()
        {
            propertyBlock = new MaterialPropertyBlock();
            if (targetRenderers == null || targetRenderers.Length == 0)
            {
                targetRenderers = GetComponentsInChildren<Renderer>();
            }
            ApplyHighlight(false);
        }

        public void SetHighlighted(bool highlighted)
        {
            if (isHighlighted == highlighted)
            {
                return;
            }
            isHighlighted = highlighted;
            ApplyHighlight(highlighted);
        }

        private void ApplyHighlight(bool highlighted)
        {
            if (targetRenderers == null || propertyBlock == null)
            {
                return;
            }

            Color emissive = highlighted ? highlightEmission * emissionIntensity : Color.black;
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                Renderer r = targetRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(EmissionColorId, emissive);
                r.SetPropertyBlock(propertyBlock);
            }
        }
    }
}
