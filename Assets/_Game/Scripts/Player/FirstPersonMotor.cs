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
        [SerializeField] private float moveSpeed = 2.35f;
        [SerializeField] private float gravity = -14f;
        [SerializeField] private float keyboardMouseSensitivity = 0.14f;
        [SerializeField] private float touchLookSensitivity = 0.22f;
        [SerializeField] private float minPitch = -68f;
        [SerializeField] private float maxPitch = 68f;
        [SerializeField] private float eyeHeight = 1.62f;

        private CharacterController controller;
        private Vector2 touchMoveInput;
        private Vector2 queuedTouchLookDelta;
        private float pitch;
        private float verticalVelocity;
        private float bobTimer;
        private bool isControlLocked = true;
        private bool desktopMouseCaptured;

        private float sensitivityMultiplier = 1f;
        private bool disableCameraBob;
        private bool reduceMotion;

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
                    SetDesktopCursorLock(false);
                }
            }
        }

        public Transform CameraPivot => cameraPivot;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (cameraPivot == null)
            {
                Camera childCam = GetComponentInChildren<Camera>();
                cameraPivot = childCam != null ? childCam.transform : transform;
            }
        }

        private void Start()
        {
            if (compositionRoot == null)
            {
                compositionRoot = FindFirstObjectByType<AppCompositionRoot>();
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
            desktopMouseCaptured = locked;
#if UNITY_EDITOR || UNITY_STANDALONE
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
#endif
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
            ApplyMovement(move);
            ApplyCameraBob(move.sqrMagnitude > 0.01f && controller.isGrounded);
        }

        private Vector2 ReadMoveInput()
        {
            Vector2 keyboardMove = Vector2.zero;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) keyboardMove.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) keyboardMove.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) keyboardMove.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) keyboardMove.x -= 1f;
            }

            Vector2 combined = touchMoveInput + keyboardMove;
            return combined.sqrMagnitude > 1f ? combined.normalized : combined;
        }

        private Vector2 ReadLookInput()
        {
            Vector2 totalLook = queuedTouchLookDelta * (touchLookSensitivity * sensitivityMultiplier);
            queuedTouchLookDelta = Vector2.zero;

#if UNITY_EDITOR || UNITY_STANDALONE
            Mouse mouse = Mouse.current;
            if (mouse != null && (desktopMouseCaptured || mouse.rightButton.isPressed))
            {
                Vector2 delta = mouse.delta.ReadValue();
                totalLook += delta * (keyboardMouseSensitivity * sensitivityMultiplier);
            }
#endif
            return totalLook;
        }

        private void ApplyLook(Vector2 lookDelta)
        {
            transform.Rotate(Vector3.up, lookDelta.x, Space.World);
            pitch = Mathf.Clamp(pitch - lookDelta.y, minPitch, maxPitch);
            if (cameraPivot != null && cameraPivot != transform)
            {
                cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
        }

        private void ApplyMovement(Vector2 move)
        {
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

            if (disableCameraBob || reduceMotion || !isMoving)
            {
                Vector3 rest = new Vector3(0f, eyeHeight, 0f);
                cameraPivot.localPosition = Vector3.Lerp(cameraPivot.localPosition, rest, Time.deltaTime * 8f);
                return;
            }

            bobTimer += Time.deltaTime * 8.5f;
            float offsetY = Mathf.Sin(bobTimer) * 0.022f;
            cameraPivot.localPosition = new Vector3(0f, eyeHeight + offsetY, 0f);
        }
    }
}
