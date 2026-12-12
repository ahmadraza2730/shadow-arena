using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ShadowArena
{
    public static class GameInput
    {
        public const int KeyForward = 0;
        public const int KeyBack = 1;
        public const int KeyLeft = 2;
        public const int KeyRight = 3;
        public const int KeyJump = 4;
        public const int KeySprint = 5;
        public const int KeyCrouch = 6;
        public const int KeyToggleView = 7;
        public const int KeyReload = 8;
        public const int KeyFireMode = 9;
        public const int KeyPrimary = 10;
        public const int KeySecondary = 11;
        public const int KeySwap = 12;
        public const int KeyScoreboard = 13;
        public const int KeyPause = 14;
        public const int KeyInteract = 15;

        public static bool Held(int action)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return false;
            }
            if (action == KeyCrouch)
            {
                return keyboard.leftCtrlKey.isPressed || keyboard.cKey.isPressed;
            }
            if (action == KeySprint)
            {
                return keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            }
            return keyboard[ModernKey(action)].isPressed;
#else
            if (action == KeyCrouch)
            {
                return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
            }
            if (action == KeySprint)
            {
                return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            }
            return Input.GetKey(LegacyKey(action));
#endif
        }

        public static bool Pressed(int action)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return false;
            }
            if (action == KeyCrouch)
            {
                return keyboard.leftCtrlKey.wasPressedThisFrame || keyboard.cKey.wasPressedThisFrame;
            }
            if (action == KeySprint)
            {
                return keyboard.leftShiftKey.wasPressedThisFrame;
            }
            return keyboard[ModernKey(action)].wasPressedThisFrame;
#else
            if (action == KeyCrouch)
            {
                return Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.C);
            }
            if (action == KeySprint)
            {
                return Input.GetKeyDown(KeyCode.LeftShift);
            }
            return Input.GetKeyDown(LegacyKey(action));
#endif
        }

#if ENABLE_INPUT_SYSTEM
        static Key ModernKey(int action)
        {
            switch (action)
            {
                case KeyForward: return Key.W;
                case KeyBack: return Key.S;
                case KeyLeft: return Key.A;
                case KeyRight: return Key.D;
                case KeyJump: return Key.Space;
                case KeyToggleView: return Key.V;
                case KeyReload: return Key.R;
                case KeyFireMode: return Key.B;
                case KeyPrimary: return Key.Digit1;
                case KeySecondary: return Key.Digit2;
                case KeySwap: return Key.Q;
                case KeyScoreboard: return Key.Tab;
                case KeyPause: return Key.Escape;
                case KeyInteract: return Key.F;
            }
            return Key.None;
        }
#else
        static KeyCode LegacyKey(int action)
        {
            switch (action)
            {
                case KeyForward: return KeyCode.W;
                case KeyBack: return KeyCode.S;
                case KeyLeft: return KeyCode.A;
                case KeyRight: return KeyCode.D;
                case KeyJump: return KeyCode.Space;
                case KeyToggleView: return KeyCode.V;
                case KeyReload: return KeyCode.R;
                case KeyFireMode: return KeyCode.B;
                case KeyPrimary: return KeyCode.Alpha1;
                case KeySecondary: return KeyCode.Alpha2;
                case KeySwap: return KeyCode.Q;
                case KeyScoreboard: return KeyCode.Tab;
                case KeyPause: return KeyCode.Escape;
                case KeyInteract: return KeyCode.F;
            }
            return KeyCode.None;
        }
#endif

        public static Vector2 MoveVector()
        {
            Vector2 move = Vector2.zero;
            if (Held(KeyForward))
            {
                move.y += 1f;
            }
            if (Held(KeyBack))
            {
                move.y -= 1f;
            }
            if (Held(KeyRight))
            {
                move.x += 1f;
            }
            if (Held(KeyLeft))
            {
                move.x -= 1f;
            }
            if (move.sqrMagnitude > 1f)
            {
                move.Normalize();
            }
            return move;
        }

        public static bool FireHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.isPressed;
#else
            return Input.GetMouseButton(0);
#endif
        }

        public static bool AimHeld()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.rightButton.isPressed;
#else
            return Input.GetMouseButton(1);
#endif
        }

        public static bool AnyMousePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame);
#else
            return Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1);
#endif
        }

        public static Vector2 MouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current == null)
            {
                return Vector2.zero;
            }
            return Mouse.current.delta.ReadValue();
#else
            return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
#endif
        }

        public static float Scroll()
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current == null)
            {
                return 0f;
            }
            return Mouse.current.scroll.ReadValue().y;
#else
            return Input.mouseScrollDelta.y;
#endif
        }

        public static bool MouseCaptured()
        {
            return Cursor.lockState == CursorLockMode.Locked;
        }

        public static void CaptureMouse(bool capture)
        {
            if (capture)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
    }
}
