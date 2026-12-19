using System;
using UnityEngine;
using VakaOdasi.Core;

namespace VakaOdasi.Player
{
    public enum CameraViewMode
    {
        MainMenuDesk = 0,
        TransitionToFirstPerson = 1,
        FirstPersonExploration = 2,
        CorkboardFocus = 3,
        TvFocus = 4,
        ThirdPersonSelfVerify = 5
    }

    public sealed class RoomCameraDirector : MonoBehaviour
    {
        [SerializeField] private AppCompositionRoot compositionRoot;
        [SerializeField] private Camera mainCamera;
        [SerializeField] private Transform menuAnchor;
        [SerializeField] private Transform playerCameraAnchor;
        [SerializeField] private Transform corkboardAnchor;
        [SerializeField] private Transform tvAnchor;
        [SerializeField] private float transitionDuration = 1.15f;

        private CameraViewMode mode = CameraViewMode.MainMenuDesk;
        private float transitionTimer;
        private Vector3 startPos;
        private Quaternion startRot;
        private Transform activeTargetAnchor;
        private CameraViewMode targetModeAfterTransition;

        public CameraViewMode CurrentMode => mode;
        public Camera MainCamera => mainCamera;
        public bool IsTransitioning => mode == CameraViewMode.TransitionToFirstPerson;
        public event Action<CameraViewMode> OnModeChanged;

        public void ConfigureAnchors(Camera cam, Transform menu, Transform player, Transform corkboard, Transform tv)
        {
            mainCamera = cam;
            menuAnchor = menu;
            playerCameraAnchor = player;
            corkboardAnchor = corkboard;
            tvAnchor = tv;
        }

        private void Start()
        {
            SnapToMenu();
        }

        public void SnapToMenu()
        {
            mode = CameraViewMode.MainMenuDesk;
            if (mainCamera != null && menuAnchor != null)
            {
                mainCamera.transform.SetParent(null, true);
                mainCamera.transform.SetPositionAndRotation(menuAnchor.position, menuAnchor.rotation);
            }
            OnModeChanged?.Invoke(mode);
        }

        public void EnterExploration()
        {
            bool reduceMotion = compositionRoot != null &&
                                compositionRoot.Services != null &&
                                compositionRoot.Services.SettingsStore.Current.ReduceMotion;

            if (reduceMotion || mainCamera == null || playerCameraAnchor == null)
            {
                CompleteTransitionTo(playerCameraAnchor, CameraViewMode.FirstPersonExploration, true);
                return;
            }

            startPos = mainCamera.transform.position;
            startRot = mainCamera.transform.rotation;
            activeTargetAnchor = playerCameraAnchor;
            targetModeAfterTransition = CameraViewMode.FirstPersonExploration;
            transitionTimer = 0f;
            mode = CameraViewMode.TransitionToFirstPerson;
            OnModeChanged?.Invoke(mode);
        }

        public void SkipTransition()
        {
            if (mode == CameraViewMode.TransitionToFirstPerson)
            {
                CompleteTransitionTo(activeTargetAnchor, targetModeAfterTransition, true);
            }
        }

        public void FocusCorkboard()
        {
            if (corkboardAnchor == null || mainCamera == null) return;
            mainCamera.transform.SetParent(null, true);
            mainCamera.transform.SetPositionAndRotation(corkboardAnchor.position, corkboardAnchor.rotation);
            mode = CameraViewMode.CorkboardFocus;
            OnModeChanged?.Invoke(mode);
        }

        public void FocusTv()
        {
            if (tvAnchor == null || mainCamera == null) return;
            mainCamera.transform.SetParent(null, true);
            mainCamera.transform.SetPositionAndRotation(tvAnchor.position, tvAnchor.rotation);
            mode = CameraViewMode.TvFocus;
            OnModeChanged?.Invoke(mode);
        }

        public void ReturnToFirstPerson()
        {
            CompleteTransitionTo(playerCameraAnchor, CameraViewMode.FirstPersonExploration, true);
        }

        public void ToggleThirdPersonSelfVerify(Transform playerRoot)
        {
            if (mainCamera == null || playerRoot == null) return;

            if (mode == CameraViewMode.ThirdPersonSelfVerify)
            {
                ReturnToFirstPerson();
                return;
            }

            mainCamera.transform.SetParent(playerRoot, false);
            // Oyuncuyu önden-yandan 3/4 açıyla dışarıdan görecek şekilde konumlandır (el pozunu ve tutulan kağıdı doğrulamak için)
            mainCamera.transform.localPosition = new Vector3(0.55f, 1.45f, 1.85f);
            mainCamera.transform.localRotation = Quaternion.Euler(10f, -162f, 0f);
            mode = CameraViewMode.ThirdPersonSelfVerify;
            OnModeChanged?.Invoke(mode);
        }

        private void Update()
        {
            if (mode == CameraViewMode.MainMenuDesk && mainCamera != null && menuAnchor != null)
            {
                bool reduceMotion = compositionRoot != null &&
                                    compositionRoot.Services != null &&
                                    compositionRoot.Services.SettingsStore.Current.ReduceMotion;

                if (!reduceMotion)
                {
                    float sway = Mathf.Sin(Time.time * 0.35f) * 0.035f;
                    mainCamera.transform.position = menuAnchor.position + menuAnchor.right * sway;
                    mainCamera.transform.rotation = menuAnchor.rotation;
                }
                return;
            }

            if (mode == CameraViewMode.TransitionToFirstPerson && mainCamera != null && activeTargetAnchor != null)
            {
                transitionTimer += Time.deltaTime;
                float t = Mathf.Clamp01(transitionTimer / Mathf.Max(0.1f, transitionDuration));
                float smooth = t * t * (3f - 2f * t);

                mainCamera.transform.position = Vector3.Lerp(startPos, activeTargetAnchor.position, smooth);
                mainCamera.transform.rotation = Quaternion.Slerp(startRot, activeTargetAnchor.rotation, smooth);

                if (t >= 1f)
                {
                    CompleteTransitionTo(activeTargetAnchor, targetModeAfterTransition, true);
                }
            }
        }

        private void CompleteTransitionTo(Transform anchor, CameraViewMode finalMode, bool parentToAnchor)
        {
            if (mainCamera != null && anchor != null)
            {
                if (parentToAnchor && finalMode == CameraViewMode.FirstPersonExploration)
                {
                    mainCamera.transform.SetParent(anchor, false);
                    mainCamera.transform.localPosition = Vector3.zero;
                    mainCamera.transform.localRotation = Quaternion.identity;
                }
                else
                {
                    mainCamera.transform.SetParent(null, true);
                    mainCamera.transform.SetPositionAndRotation(anchor.position, anchor.rotation);
                }
            }

            mode = finalMode;
            OnModeChanged?.Invoke(mode);
        }
    }
}
