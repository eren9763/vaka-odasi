using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VakaOdasi.Core;
using VakaOdasi.Data;

namespace VakaOdasi.Player
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonMotor : MonoBehaviour
    {
        [SerializeField] private AppCompositionRoot compositionRoot;
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private float moveSpeed = 2.45f;
        [SerializeField] private float gravity = -14f;
        [SerializeField] private float mouseLookSensitivity = 0.16f;
        [SerializeField] private float touchLookSensitivity = 0.20f;
        [SerializeField] private float keyLookSpeed = 85f;
        [SerializeField] private float minPitch = -75f;
        [SerializeField] private float maxPitch = 75f;
        [SerializeField] private float standingEyeHeight = 1.64f;
        [SerializeField] private float seatedEyeHeight = 1.18f;

        private CharacterController controller;
        private Vector2 touchMoveInput;
        private Vector2 queuedTouchLookDelta;
        private float pitch;
        private float verticalVelocity;
        private float bobTimer;
        private bool isControlLocked = true;
        private bool desktopCursorLocked;

        private bool isSeated;
        private Vector3 seatedStandExitWorldPos;
        private string activeChairId = string.Empty;

        private float sensitivityMultiplier = 1f;
        private bool disableCameraBob;
        private bool reduceMotion;

        public bool IsSeated => isSeated;
        public string ActiveChairId => activeChairId;
        public bool IsDesktopCursorLocked => desktopCursorLocked;
        public float CurrentSpeedNormalized { get; private set; }
        public event Action<bool> OnSeatedStateChanged;

        public bool IsControlLocked
        {
            get => isControlLocked;
            set
            {
                isControlLocked = value;
                if (isControlLocked)
                {
                    touchMoveInput = Vector2.zero;
                    queuedTouchLookDelta = Vector2.zero;
                    CurrentSpeedNormalized = 0f;
                    SetDesktopCursorLock(false);
                }
            }
        }

        public Transform CameraPivot => cameraPivot;

        public void ConfigureCameraPivot(Transform pivot)
        {
            cameraPivot = pivot;
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            ResolveCameraPivot();
        }

        private void ResolveCameraPivot()
        {
            if (cameraPivot != null && cameraPivot != transform)
            {
                return;
            }

            Transform namedPivot = transform.Find("CameraPivot");
            if (namedPivot != null)
            {
                cameraPivot = namedPivot;
                return;
            }

            Camera childCam = GetComponentInChildren<Camera>();
            if (childCam != null && childCam.transform != transform)
            {
                cameraPivot = childCam.transform;
            }
        }

        private void Start()
        {
            if (compositionRoot == null)
            {
                compositionRoot = FindAnyObjectByType<AppCompositionRoot>();
            }

            if (compositionRoot != null)
            {
                compositionRoot.InitializeIfNeeded();
                compositionRoot.OnSettingsApplied += ApplySettings;
                ApplySettings(compositionRoot.Services.SettingsStore.Current);
            }
        }

        private void OnDestroy()
        {
            if (compositionRoot != null)
            {
                compositionRoot.OnSettingsApplied -= ApplySettings;
            }
        }

        private void ApplySettings(UserSettingsData settings)
        {
            if (settings == null) return;
            sensitivityMultiplier = settings.LookSensitivity;
            disableCameraBob = settings.DisableCameraBob;
            reduceMotion = settings.ReduceMotion;
        }

        public void SetTouchMoveInput(Vector2 move)
        {
            touchMoveInput = Vector2.ClampMagnitude(move, 1f);
        }

        public void AddTouchLookDelta(Vector2 delta)
        {
            if (!isControlLocked)
            {
                queuedTouchLookDelta += delta;
            }
        }

        public void SetDesktopCursorLock(bool locked)
        {
            desktopCursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public void ToggleDesktopCursorLock()
        {
            SetDesktopCursorLock(!desktopCursorLocked);
        }

        public void SitOnChair(string chairId, Vector3 seatWorldPos, Quaternion lookRotation, Vector3 standExitWorldPos)
        {
            isSeated = true;
            activeChairId = chairId ?? string.Empty;
            seatedStandExitWorldPos = standExitWorldPos;
            verticalVelocity = 0f;
            CurrentSpeedNormalized = 0f;

            bool prevEnabled = controller.enabled;
            controller.enabled = false;
            transform.position = new Vector3(seatWorldPos.x, 0f, seatWorldPos.z);
            Vector3 forwardFlat = lookRotation * Vector3.forward;
            forwardFlat.y = 0f;
            if (forwardFlat.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(forwardFlat.normalized, Vector3.up);
            }
            pitch = 10f;
            if (cameraPivot != null && cameraPivot != transform)
            {
                cameraPivot.localPosition = new Vector3(0f, seatedEyeHeight, 0f);
                cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            controller.enabled = prevEnabled;

            OnSeatedStateChanged?.Invoke(true);
        }

        public void StandUp()
        {
            if (!isSeated) return;
            isSeated = false;
            activeChairId = string.Empty;

            bool prevEnabled = controller.enabled;
            controller.enabled = false;
            transform.position = new Vector3(seatedStandExitWorldPos.x, 0f, seatedStandExitWorldPos.z);
            if (cameraPivot != null && cameraPivot != transform)
            {
                cameraPivot.localPosition = new Vector3(0f, standingEyeHeight, 0f);
            }
            controller.enabled = prevEnabled;

            OnSeatedStateChanged?.Invoke(false);
        }

        private void Update()
        {
            if (isControlLocked)
            {
                return;
            }

            Vector2 move = ReadMoveInput();
            Vector2 look = ReadLookInput();

            ApplyLook(look);

            // Otururken oyuncu serbestçe sağa-sola ve aşağı-yukarı bakabilir; yürümek istediğinde otomatik ayağa kalkar.
            if (isSeated)
            {
                Keyboard kb = Keyboard.current;
                bool jumpStand = kb != null && kb.spaceKey.wasPressedThisFrame;
                if (move.sqrMagnitude > 0.22f || jumpStand)
                {
                    StandUp();
                }
                else
                {
                    if (cameraPivot != null && cameraPivot != transform)
                    {
                        Vector3 targetPos = new Vector3(0f, seatedEyeHeight, 0f);
                        cameraPivot.localPosition = Vector3.Lerp(cameraPivot.localPosition, targetPos, Time.deltaTime * 10f);
                    }
                    return;
                }
            }

            ApplyMovement(move);
            ApplyCameraBob(move.sqrMagnitude > 0.01f && controller.isGrounded);
        }

        private Vector2 ReadMoveInput()
        {
            Vector2 keyboardMove = Vector2.zero;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed) keyboardMove.y += 1f;
                if (kb.sKey.isPressed) keyboardMove.y -= 1f;
                if (kb.dKey.isPressed) keyboardMove.x += 1f;
                if (kb.aKey.isPressed) keyboardMove.x -= 1f;
            }

            Vector2 combined = touchMoveInput + keyboardMove;
            return combined.sqrMagnitude > 1f ? combined.normalized : combined;
        }

        private Vector2 ReadLookInput()
        {
            // 1. Dokunmatik / LookTouchPad sürükleme (sol tık sağ alanda sürükleme dahil)
            Vector2 totalLook = queuedTouchLookDelta * (touchLookSensitivity * sensitivityMultiplier);
            queuedTouchLookDelta = Vector2.zero;

            // 2. Masaüstü & WebGL fare bakışı (sağ tık basılı tutma veya imleç kilidi açıkken doğrudan fare hareketi)
            Mouse mouse = Mouse.current;
            if (mouse != null && (desktopCursorLocked || Cursor.lockState == CursorLockMode.Locked || mouse.rightButton.isPressed))
            {
                Vector2 delta = mouse.delta.ReadValue();
                totalLook += delta * (mouseLookSensitivity * sensitivityMultiplier);
            }

            // 3. Klavye yön tuşlarıyla bakış desteği (touchpad kullananlar için yukarı/aşağı/sağ/sol bakış)
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                Vector2 keyLook = Vector2.zero;
                if (kb.rightArrowKey.isPressed) keyLook.x += 1f;
                if (kb.leftArrowKey.isPressed) keyLook.x -= 1f;
                if (kb.upArrowKey.isPressed) keyLook.y += 1f;
                if (kb.downArrowKey.isPressed) keyLook.y -= 1f;

                if (keyLook.sqrMagnitude > 0.001f)
                {
                    totalLook += keyLook * (keyLookSpeed * sensitivityMultiplier * Time.deltaTime);
                }
            }

            return totalLook;
        }

        private void ApplyLook(Vector2 lookDelta)
        {
            if (lookDelta.sqrMagnitude < 0.000001f) return;

            ResolveCameraPivot();
            transform.Rotate(Vector3.up, lookDelta.x, Space.World);
            pitch = Mathf.Clamp(pitch - lookDelta.y, minPitch, maxPitch);
            if (cameraPivot != null && cameraPivot != transform)
            {
                cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }

        private void ApplyMovement(Vector2 move)
        {
            CurrentSpeedNormalized = move.magnitude;
            Vector3 horizontal = (transform.right * move.x + transform.forward * move.y) * moveSpeed;

            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }
            else
            {
                verticalVelocity += gravity * Time.deltaTime;
            }

            Vector3 velocity = horizontal + Vector3.up * verticalVelocity;
            controller.Move(velocity * Time.deltaTime);
        }

        private void ApplyCameraBob(bool isMoving)
        {
            if (cameraPivot == null || cameraPivot == transform)
            {
                return;
            }

            float baseEye = isSeated ? seatedEyeHeight : standingEyeHeight;
            if (disableCameraBob || reduceMotion || !isMoving)
            {
                Vector3 rest = new Vector3(0f, baseEye, 0f);
                cameraPivot.localPosition = Vector3.Lerp(cameraPivot.localPosition, rest, Time.deltaTime * 8f);
                return;
            }

            bobTimer += Time.deltaTime * 8.5f;
            float offsetY = Mathf.Sin(bobTimer) * 0.022f;
            cameraPivot.localPosition = new Vector3(0f, baseEye + offsetY, 0f);
        }
    }
}
