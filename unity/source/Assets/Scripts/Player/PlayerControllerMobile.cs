using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HOLLOWVEIL
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerControllerMobile : MonoBehaviour
    {
        [Header("Movement - Canon speeds")]
        public float walkSpeed = 2.35f;
        public float sprintSpeed = 3.4f;      // Canon sprint. Loud: the entity hears sprinting.
        public float crouchSpeed = 1.1f;
        public float gravity = -18f;

        [Header("Look")]
        public Camera playerCamera;
        public float mouseSensitivity = 0.12f;
        public float touchLookSensitivity = 0.22f;
        public float minPitch = -78f;
        public float maxPitch = 78f;

        [Header("Torch / Flashlight (F or mobile TORCH)")]
        public Light torch;
        public float torchRange = 11f;
        public float torchSpotAngle = 42f;

        [Header("Head bob (1998 handheld, subtle)")]
        public float bobFrequency = 1.6f;
        public float bobAmplitude = 0.018f;

        private CharacterController _cc;
        private InteractionSystem _interaction;
        private CamcorderController _camcorder;
        private float _pitch;
        private float _verticalVel;
        private float _bobTime;
        private Vector3 _camBaseLocal;

        // Virtual controls written by MobileTouchControls.
        [HideInInspector] public Vector2 virtualMove;
        [HideInInspector] public Vector2 virtualLook;
        [HideInInspector] public bool virtualSprint;

        public bool IsSprinting { get; private set; }
        public bool IsMoving { get; private set; }
        public bool TorchOn { get; private set; }
        public float NoiseLevel { get; private set; } // 0 silent/hidden, 1 sprinting
        public Transform CameraTransform { get { return playerCamera != null ? playerCamera.transform : transform; } }

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
            if (playerCamera != null)
            {
                _interaction = playerCamera.GetComponent<InteractionSystem>();
                if (_interaction == null) _interaction = playerCamera.gameObject.AddComponent<InteractionSystem>();
                _camcorder = playerCamera.GetComponent<CamcorderController>();
                _camBaseLocal = playerCamera.transform.localPosition;
            }
            if (torch == null)
            {
                var go = new GameObject("Torch");
                go.transform.SetParent(CameraTransform, false);
                go.transform.localPosition = new Vector3(0.16f, -0.14f, 0.08f);
                torch = go.AddComponent<Light>();
                torch.type = LightType.Spot;
            }
            torch.range = torchRange;
            torch.spotAngle = torchSpotAngle;
            torch.intensity = 2.6f;
            torch.color = new Color(1f, 0.91f, 0.76f);
            SetTorch(false);
        }

        private void Update()
        {
            if (HVGameState.EndingReached) { NoiseLevel = 0f; return; }

            Vector2 move = ReadKeyboardMove();
            if (virtualMove.sqrMagnitude > move.sqrMagnitude) move = virtualMove;
            move = Vector2.ClampMagnitude(move, 1f);

            bool sprintHeld = ReadSprintHeld() || virtualSprint;
            IsSprinting = sprintHeld && move.sqrMagnitude > 0.15f;
            float speed = IsSprinting ? sprintSpeed : walkSpeed;

            Vector3 wish = (transform.right * move.x + transform.forward * move.y);
            wish.y = 0f;
            if (wish.sqrMagnitude > 1f) wish.Normalize();

            if (_cc.isGrounded && _verticalVel < 0f) _verticalVel = -1.5f;
            _verticalVel += gravity * Time.deltaTime;

            Vector3 velocity = wish * (speed * move.magnitude) + Vector3.up * _verticalVel;
            _cc.Move(velocity * Time.deltaTime);
            IsMoving = wish.sqrMagnitude > 0.02f && move.magnitude > 0.1f;
            NoiseLevel = HVGameState.PlayerHidden ? 0f : (IsSprinting ? 1f : (IsMoving ? 0.35f : 0f));

            HandleLook();
            HandleKeys();
            UpdateBob();
        }

        private void HandleLook()
        {
            Vector2 look = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked)
                look += Mouse.current.delta.ReadValue() * mouseSensitivity;
            if (Touchscreen.current != null)
            {
                foreach (var touch in Touchscreen.current.touches)
                {
                    if (!touch.press.isPressed) continue;
                    Vector2 pos = touch.position.ReadValue();
                    if (pos.x < Screen.width * 0.45f) continue; // left side is the joystick
                    look += touch.delta.ReadValue() * touchLookSensitivity;
                }
            }
#else
            if (Cursor.lockState == CursorLockMode.Locked)
                look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 2.2f;
#endif
            look += virtualLook;
            virtualLook = Vector2.zero;

            transform.Rotate(Vector3.up * look.x);
            _pitch = Mathf.Clamp(_pitch - look.y, minPitch, maxPitch);
            if (playerCamera != null)
            {
                Vector3 e = playerCamera.transform.localEulerAngles;
                e.x = _pitch;
                playerCamera.transform.localEulerAngles = e;
            }
        }

        private Vector2 ReadKeyboardMove()
        {
            Vector2 m = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed) m.y += 1f;
                if (Keyboard.current.sKey.isPressed) m.y -= 1f;
                if (Keyboard.current.dKey.isPressed) m.x += 1f;
                if (Keyboard.current.aKey.isPressed) m.x -= 1f;
            }
#else
            m.y = Input.GetAxisRaw("Vertical");
            m.x = Input.GetAxisRaw("Horizontal");
#endif
            return m;
        }

        private bool ReadSprintHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
#else
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
        }

        private bool KeyDown(string control)
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null) return false;
            switch (control)
            {
                case "E": return Keyboard.current.eKey.wasPressedThisFrame;
                case "F": return Keyboard.current.fKey.wasPressedThisFrame;
                case "C": return Keyboard.current.cKey.wasPressedThisFrame;
                case "R": return Keyboard.current.rKey.wasPressedThisFrame;
                case "N": return Keyboard.current.nKey.wasPressedThisFrame;
                case "P": return Keyboard.current.pKey.wasPressedThisFrame;
            }
            return false;
#else
            switch (control)
            {
                case "E": return Input.GetKeyDown(KeyCode.E);
                case "F": return Input.GetKeyDown(KeyCode.F);
                case "C": return Input.GetKeyDown(KeyCode.C);
                case "R": return Input.GetKeyDown(KeyCode.R);
                case "N": return Input.GetKeyDown(KeyCode.N);
                case "P": return Input.GetKeyDown(KeyCode.P);
            }
            return false;
#endif
        }

        private void HandleKeys()
        {
#if !UNITY_ANDROID || UNITY_EDITOR
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked && !IsTouchDevice())
                Cursor.lockState = CursorLockMode.Locked;
#else
            if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked)
                Cursor.lockState = CursorLockMode.Locked;
#endif
#endif
            if (KeyDown("E") && _interaction != null) _interaction.TryInteract();
            if (KeyDown("F")) ToggleTorch();
            if (KeyDown("C") && _camcorder != null) _camcorder.ToggleRaised();
            if (KeyDown("R") && _camcorder != null) _camcorder.ToggleRec();
            if (KeyDown("N") && _camcorder != null) _camcorder.ToggleIR();
            if (KeyDown("P") && _camcorder != null) _camcorder.Shutter();
        }

        private bool IsTouchDevice()
        {
#if ENABLE_INPUT_SYSTEM
            return Touchscreen.current != null && Touchscreen.current.touches.Count > 0;
#else
            return Input.touchCount > 0;
#endif
        }

        private void UpdateBob()
        {
            if (playerCamera == null) return;
            if (IsMoving) _bobTime += Time.deltaTime * bobFrequency * (IsSprinting ? 7f : 5f);
            float amp = IsMoving ? bobAmplitude * (IsSprinting ? 1.7f : 1f) : bobAmplitude * 0.35f;
            Vector3 offset = new Vector3(0f, Mathf.Sin(_bobTime) * amp, 0f);
            playerCamera.transform.localPosition = _camBaseLocal + offset;
        }

        public void SetTorch(bool on)
        {
            TorchOn = on;
            if (torch != null) torch.enabled = on;
        }

        public void ToggleTorch() { SetTorch(!TorchOn); }

        // True when her body is inside the torch cone. Light is her weakness: she stops.
        public bool IsAimingTorchAt(Vector3 worldPoint, float maxDistance)
        {
            if (!TorchOn || torch == null) return false;
            Vector3 to = worldPoint - torch.transform.position;
            if (to.magnitude > maxDistance) return false;
            float angle = Vector3.Angle(torch.transform.forward, to);
            return angle < torchSpotAngle * 0.62f;
        }

        // Called by MobileTouchControls buttons.
        public void MobileInteract() { if (_interaction != null) _interaction.TryInteract(); }
        public void MobileCamcorder() { if (_camcorder != null) _camcorder.ToggleRaised(); }
        public void MobileRec() { if (_camcorder != null) _camcorder.ToggleRec(); }
        public void MobileIR() { if (_camcorder != null) _camcorder.ToggleIR(); }
        public void MobileShutter() { if (_camcorder != null) _camcorder.Shutter(); }
    }
}
