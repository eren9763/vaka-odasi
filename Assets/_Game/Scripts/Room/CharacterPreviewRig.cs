using UnityEngine;
using VakaOdasi.Data;
using VakaOdasi.Player;

namespace VakaOdasi.Room
{
    public sealed class CharacterPreviewRig : MonoBehaviour
    {
        [SerializeField] private Transform turntablePivot;
        [SerializeField] private Camera previewCamera;
        [SerializeField] private RenderTexture previewTexture;
        [SerializeField] private float dragRotateSpeed = 0.45f;

        private DetectiveHumanoidRig currentRig;
        private string currentCharacterId;
        private float currentYaw = 180f;

        public RenderTexture PreviewTexture => previewTexture;
        public string CurrentCharacterId => currentCharacterId;

        public void Configure(Transform pivot, Camera cam, RenderTexture rt)
        {
            turntablePivot = pivot;
            previewCamera = cam;
            previewTexture = rt;
            if (previewCamera != null && previewTexture != null)
            {
                previewCamera.targetTexture = previewTexture;
            }
        }

        private void Awake()
        {
            if (previewTexture == null)
            {
                previewTexture = new RenderTexture(512, 768, 16, RenderTextureFormat.ARGB32);
                previewTexture.name = "RT_CharacterPreview";
            }

            if (previewCamera != null)
            {
                previewCamera.targetTexture = previewTexture;
            }
        }

        public void RotateByDrag(float deltaX)
        {
            currentYaw -= deltaX * dragRotateSpeed;
            if (turntablePivot != null)
            {
                turntablePivot.localRotation = Quaternion.Euler(0f, currentYaw, 0f);
            }
        }

        public void ResetRotation()
        {
            currentYaw = 180f;
            if (turntablePivot != null)
            {
                turntablePivot.localRotation = Quaternion.Euler(0f, currentYaw, 0f);
            }
        }

        public void ShowCharacter(DetectiveCharacterDefinition def)
        {
            if (def == null || turntablePivot == null) return;
            if (currentCharacterId == def.CharacterId && currentRig != null) return;

            currentCharacterId = def.CharacterId;
            if (currentRig != null)
            {
                Destroy(currentRig.gameObject);
            }

            currentRig = DetectiveHumanoidRig.BuildCharacter(turntablePivot, def);
            currentRig.transform.localPosition = Vector3.zero;
            currentRig.transform.localRotation = Quaternion.identity;
            currentRig.SetAnimState(DetectiveAnimState.Idle);
            ResetRotation();
        }
    }
}
