using System;
using UnityEngine;
using VakaOdasi.Data;
using VakaOdasi.Interaction;

namespace VakaOdasi.Room
{
    public sealed class OfficeTvInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string interactableId = "office_tv";
        [SerializeField] private Renderer screenRenderer;
        [SerializeField] private float maxInteractDistance = 3.0f;
        [SerializeField] private HighlightableSurface highlightable;

        private bool isPoweredOn;
        private Texture2D calibrationTexture;
        private float animPhase;
        private float nextRedrawTime;

        public string InteractableId => interactableId;
        public string ActionPrompt => isPoweredOn ? "TV Oynatıcıyı Aç" : "TV'yi Aç (Test Deseni)";
        public float MaxInteractDistance => maxInteractDistance;
        public int FocusPriority => 2;
        public Transform FocusPoint => screenRenderer != null ? screenRenderer.transform : transform;
        public bool CanInteract => true;
        public bool IsPoweredOn => isPoweredOn;
        public Texture2D CalibrationTexture => calibrationTexture;

        public event Action<bool> OnPowerChanged;
        public event Action OnOpenFullscreenRequested;

        public void Configure(Renderer screen, HighlightableSurface highlight)
        {
            screenRenderer = screen;
            highlightable = highlight;
        }

        private void Awake()
        {
            if (highlightable == null) highlightable = GetComponent<HighlightableSurface>();
            calibrationTexture = ProceduralRoomTextures.CreateTvCalibrationTexture(256, 144, 0f);
            ApplyScreenVisual();
        }

        private void Update()
        {
            if (!isPoweredOn || calibrationTexture == null)
            {
                return;
            }

            // Düşük CPU yükü için ~12 Hz kalibrasyon tarama çizgisi güncellemesi
            if (Time.unscaledTime >= nextRedrawTime)
            {
                nextRedrawTime = Time.unscaledTime + 0.085f;
                animPhase += 0.085f;
                ProceduralRoomTextures.UpdateTvCalibrationTexture(calibrationTexture, animPhase);
            }
        }

        public void SetHighlighted(bool highlighted)
        {
            if (highlightable != null) highlightable.SetHighlighted(highlighted);
        }

        public void Interact()
        {
            if (!isPoweredOn)
            {
                SetPower(true);
            }
            else
            {
                OnOpenFullscreenRequested?.Invoke();
            }
        }

        public void SetPower(bool on)
        {
            if (isPoweredOn == on) return;
            isPoweredOn = on;
            ApplyScreenVisual();
            OnPowerChanged?.Invoke(isPoweredOn);
        }

        public void TogglePower()
        {
            SetPower(!isPoweredOn);
        }

        private void ApplyScreenVisual()
        {
            if (screenRenderer == null) return;
            Material mat = screenRenderer.material;
            if (mat == null) return;

            if (isPoweredOn)
            {
                mat.mainTexture = calibrationTexture;
                mat.color = Color.white;
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.white * 0.45f);
                }
            }
            else
            {
                mat.mainTexture = null;
                mat.color = new Color(0.06f, 0.07f, 0.075f, 1f);
                if (mat.HasProperty("_EmissionColor"))
                {
                    mat.SetColor("_EmissionColor", Color.black);
                }
            }
        }
    }
}
