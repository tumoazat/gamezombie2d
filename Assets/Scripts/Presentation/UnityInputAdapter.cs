using System;
using UnityEngine;
using UnityEngine.InputSystem;
using GameZombie.Domain.Input;

namespace GameZombie.Presentation
{
    /// <summary>
    /// Presentation adapter bridging Unity's Input System to domain <see cref="IInputSource"/>.
    /// Samples keyboard, mouse, and gamepad into an immutable <see cref="GameplayInputFrame"/>.
    /// Implements ADR-0004 device adaptation rules.
    /// </summary>
    public sealed class UnityInputAdapter : MonoBehaviour, IInputSource
    {
        [Header("Aim Configuration")]
        [SerializeField] private Camera _targetCamera;
        [SerializeField] private Transform _aimOrigin;

        private InputDeviceType _activeDevice = InputDeviceType.KeyboardMouse;

        public bool IsConnected
        {
            get
            {
                bool hasKeyboard = Keyboard.current != null;
                bool hasMouse = Mouse.current != null;
                bool hasGamepad = Gamepad.current != null && Gamepad.current.added;
                return hasKeyboard || hasMouse || hasGamepad || Application.isPlaying;
            }
        }

        public InputDeviceType ActiveDevice => _activeDevice;

        private void Awake()
        {
            if (_targetCamera == null)
            {
                _targetCamera = Camera.main;
            }
        }

        /// <summary>
        /// Sets the transform origin used for mouse screen-to-world aim calculations.
        /// </summary>
        public void SetAimOrigin(Transform origin)
        {
            _aimOrigin = origin;
        }

        /// <summary>
        /// Sets the camera used for screen-to-world aim coordinate projections.
        /// </summary>
        public void SetTargetCamera(Camera targetCamera)
        {
            _targetCamera = targetCamera;
        }

        /// <summary>
        /// Creates an <see cref="InputGateway"/> connected seamlessly to this adapter.
        /// </summary>
        public InputGateway CreateGateway()
        {
            return new InputGateway(this);
        }

        /// <summary>
        /// Polls current hardware inputs and constructs an immutable <see cref="GameplayInputFrame"/>.
        /// </summary>
        public GameplayInputFrame Poll()
        {
            if (!IsConnected)
            {
                return GameplayInputFrame.Empty;
            }

            Vector2D move = Vector2D.Zero;
            Vector2D aim = Vector2D.Zero;
            bool firePressed = false;
            bool fireHeld = false;
            bool dodgePressed = false;
            bool reloadPressed = false;
            bool interactPressed = false;
            bool healPressed = false;
            bool craftPressed = false;
            bool meleePushPressed = false;
            int quickSlot = 0;

            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            Gamepad gamepad = Gamepad.current;

            // 1. Gamepad Input
            if (gamepad != null && gamepad.added)
            {
                Vector2 leftStick = gamepad.leftStick.ReadValue();
                Vector2 rightStick = gamepad.rightStick.ReadValue();

                if (leftStick.sqrMagnitude > 0.04f || rightStick.sqrMagnitude > 0.04f ||
                    gamepad.buttonSouth.isPressed || gamepad.rightTrigger.isPressed)
                {
                    _activeDevice = InputDeviceType.Gamepad;
                }

                if (_activeDevice == InputDeviceType.Gamepad)
                {
                    move = new Vector2D(leftStick.x, leftStick.y);
                    if (rightStick.sqrMagnitude > 0.04f)
                    {
                        aim = new Vector2D(rightStick.x, rightStick.y).Normalized;
                    }

                    firePressed = gamepad.rightTrigger.wasPressedThisFrame || gamepad.buttonWest.wasPressedThisFrame;
                    fireHeld = gamepad.rightTrigger.isPressed || gamepad.buttonWest.isPressed;
                    dodgePressed = gamepad.buttonSouth.wasPressedThisFrame;
                    reloadPressed = gamepad.buttonNorth.wasPressedThisFrame;
                    interactPressed = gamepad.buttonEast.wasPressedThisFrame;
                    meleePushPressed = gamepad.rightShoulder.wasPressedThisFrame || gamepad.leftShoulder.wasPressedThisFrame;

                    if (gamepad.dpad.left.wasPressedThisFrame) quickSlot = 1;
                    else if (gamepad.dpad.right.wasPressedThisFrame) quickSlot = 2;
                    else if (gamepad.dpad.up.wasPressedThisFrame) quickSlot = 3;
                    if (gamepad.dpad.down.wasPressedThisFrame) healPressed = true;
                }
            }

            // 2. Keyboard & Mouse Input (default or active)
            if (keyboard != null || mouse != null || Application.isPlaying)
            {
                float moveX = 0f;
                float moveY = 0f;

                if (keyboard != null)
                {
                    if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) moveY += 1f;
                    if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) moveY -= 1f;
                    if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) moveX -= 1f;
                    if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) moveX += 1f;

                    if (keyboard.spaceKey.wasPressedThisFrame) dodgePressed = true;
                    if (keyboard.rKey.wasPressedThisFrame) reloadPressed = true;
                    if (keyboard.eKey.wasPressedThisFrame) interactPressed = true;
                    if (keyboard.hKey.wasPressedThisFrame) healPressed = true;
                    if (keyboard.cKey.wasPressedThisFrame) craftPressed = true;
                    if (keyboard.qKey.wasPressedThisFrame) meleePushPressed = true;

                    if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) quickSlot = 1;
                    else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) quickSlot = 2;
                    else if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) quickSlot = 3;

                    if (moveX != 0f || moveY != 0f || dodgePressed || reloadPressed || interactPressed || healPressed || craftPressed || meleePushPressed || quickSlot != 0)
                    {
                        _activeDevice = InputDeviceType.KeyboardMouse;
                    }
                }

                // Fallback to Legacy Input if keyboard didn't produce movement/actions
                try
                {
                    if (moveX == 0f && moveY == 0f)
                    {
                        if (UnityEngine.Input.GetKey(KeyCode.W) || UnityEngine.Input.GetKey(KeyCode.UpArrow)) moveY += 1f;
                        if (UnityEngine.Input.GetKey(KeyCode.S) || UnityEngine.Input.GetKey(KeyCode.DownArrow)) moveY -= 1f;
                        if (UnityEngine.Input.GetKey(KeyCode.A) || UnityEngine.Input.GetKey(KeyCode.LeftArrow)) moveX -= 1f;
                        if (UnityEngine.Input.GetKey(KeyCode.D) || UnityEngine.Input.GetKey(KeyCode.RightArrow)) moveX += 1f;
                    }

                    if (!dodgePressed && UnityEngine.Input.GetKeyDown(KeyCode.Space)) dodgePressed = true;
                    if (!reloadPressed && UnityEngine.Input.GetKeyDown(KeyCode.R)) reloadPressed = true;
                    if (!interactPressed && UnityEngine.Input.GetKeyDown(KeyCode.E)) interactPressed = true;
                    if (!healPressed && UnityEngine.Input.GetKeyDown(KeyCode.H)) healPressed = true;
                    if (!craftPressed && UnityEngine.Input.GetKeyDown(KeyCode.C)) craftPressed = true;
                    if (!meleePushPressed && UnityEngine.Input.GetKeyDown(KeyCode.Q)) meleePushPressed = true;

                    if (quickSlot == 0)
                    {
                        if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha1) || UnityEngine.Input.GetKeyDown(KeyCode.Keypad1)) quickSlot = 1;
                        else if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha2) || UnityEngine.Input.GetKeyDown(KeyCode.Keypad2)) quickSlot = 2;
                        else if (UnityEngine.Input.GetKeyDown(KeyCode.Alpha3) || UnityEngine.Input.GetKeyDown(KeyCode.Keypad3)) quickSlot = 3;
                    }

                    if (moveX != 0f || moveY != 0f || dodgePressed || reloadPressed || interactPressed || healPressed || craftPressed || meleePushPressed || quickSlot != 0)
                    {
                        _activeDevice = InputDeviceType.KeyboardMouse;
                    }
                }
                catch
                {
                    // Legacy input not available/enabled
                }

                if (mouse != null)
                {
                    Vector2 mouseScreen = mouse.position.ReadValue();

                    if (mouse.leftButton.wasPressedThisFrame)
                    {
                        firePressed = true;
                        _activeDevice = InputDeviceType.KeyboardMouse;
                    }

                    if (mouse.leftButton.isPressed)
                    {
                        fireHeld = true;
                        _activeDevice = InputDeviceType.KeyboardMouse;
                    }

                    if (_activeDevice == InputDeviceType.KeyboardMouse)
                    {
                        aim = CalculateMouseAimDirection(mouseScreen);
                    }
                }
                else
                {
                    try
                    {
                        if (UnityEngine.Input.GetMouseButtonDown(0))
                        {
                            firePressed = true;
                            _activeDevice = InputDeviceType.KeyboardMouse;
                        }
                        if (UnityEngine.Input.GetMouseButton(0))
                        {
                            fireHeld = true;
                            _activeDevice = InputDeviceType.KeyboardMouse;
                        }

                        if (_activeDevice == InputDeviceType.KeyboardMouse)
                        {
                            aim = CalculateMouseAimDirection(UnityEngine.Input.mousePosition);
                        }
                    }
                    catch
                    {
                        // Ignore legacy mouse fallback if disabled
                    }
                }

                if (_activeDevice == InputDeviceType.KeyboardMouse)
                {
                    move = new Vector2D(moveX, moveY);
                }
            }

            return new GameplayInputFrame(
                move,
                aim,
                firePressed,
                fireHeld,
                dodgePressed,
                reloadPressed,
                interactPressed,
                quickSlot,
                _activeDevice,
                healPressed,
                craftPressed,
                meleePushPressed);
        }

        private Vector2D CalculateMouseAimDirection(Vector2 mouseScreenPosition)
        {
            if (_targetCamera == null)
            {
                _targetCamera = Camera.main;
            }

            if (_targetCamera != null)
            {
                Vector3 originPos = _aimOrigin != null ? _aimOrigin.position : transform.position;
                float cameraDistance = Mathf.Abs(_targetCamera.transform.position.z - originPos.z);
                Vector3 mouseWorldPos = _targetCamera.ScreenToWorldPoint(new Vector3(
                    mouseScreenPosition.x,
                    mouseScreenPosition.y,
                    cameraDistance));

                Vector2 diff = new Vector2(mouseWorldPos.x - originPos.x, mouseWorldPos.y - originPos.y);
                if (diff.sqrMagnitude > 0.0001f)
                {
                    Vector2 norm = diff.normalized;
                    return new Vector2D(norm.x, norm.y);
                }
            }
            else
            {
                Vector2 center = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                Vector2 diff = mouseScreenPosition - center;
                if (diff.sqrMagnitude > 0.0001f)
                {
                    Vector2 norm = diff.normalized;
                    return new Vector2D(norm.x, norm.y);
                }
            }

            return Vector2D.Zero;
        }
    }
}
