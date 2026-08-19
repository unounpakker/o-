using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Cards.Core
{
    /// <summary>
    /// Мышь и клавиши одинаково для обеих систем ввода.
    ///
    /// В проекте может стоять новый Input System, старый Input Manager или
    /// оба сразу. Старый UnityEngine.Input при активном новом бросает
    /// исключение, поэтому весь ввод идёт через этот мостик.
    /// </summary>
    public static class InputBridge
    {
        /// <summary>Работает ли новый Input System.</summary>
        public static bool NewSystem
        {
#if ENABLE_INPUT_SYSTEM
            get => Mouse.current != null || Keyboard.current != null;
#else
            get => false;
#endif
        }

        public static Vector2 MousePosition
        {
#if ENABLE_INPUT_SYSTEM
            get => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
            get => Input.mousePosition;
#endif
        }

        public static bool LeftClick
        {
#if ENABLE_INPUT_SYSTEM
            get => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
            get => Input.GetMouseButtonDown(0);
#endif
        }

        public static bool RightClick
        {
#if ENABLE_INPUT_SYSTEM
            get => Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
#else
            get => Input.GetMouseButtonDown(1);
#endif
        }

        public static float Scroll
        {
#if ENABLE_INPUT_SYSTEM
            get => Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
#else
            get => Input.mouseScrollDelta.y;
#endif
        }

        public static bool RotatePressed
        {
#if ENABLE_INPUT_SYSTEM
            get => Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
#else
            get => Input.GetKeyDown(KeyCode.R);
#endif
        }

        /// <summary>Ввод — отправить написанное. Годится и та, что на цифрах.</summary>
        public static bool EnterPressed
        {
#if ENABLE_INPUT_SYSTEM
            get => Keyboard.current != null &&
                   (Keyboard.current.enterKey.wasPressedThisFrame ||
                    Keyboard.current.numpadEnterKey.wasPressedThisFrame);
#else
            get => Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
        }

        /// <summary>Клавиша E — поднять брусок повыше перед выкладкой.</summary>
        public static bool RaisePressed
        {
#if ENABLE_INPUT_SYSTEM
            get => Keyboard.current != null && Keyboard.current.eKey.isPressed;
#else
            get => Input.GetKey(KeyCode.E);
#endif
        }

        /// <summary>Клавиша Q — опустить обратно.</summary>
        public static bool LowerPressed
        {
#if ENABLE_INPUT_SYSTEM
            get => Keyboard.current != null && Keyboard.current.qKey.isPressed;
#else
            get => Input.GetKey(KeyCode.Q);
#endif
        }

        /// <summary>Клавиша V — сменить положение бруска по кругу.</summary>
        public static bool StandPressed
        {
#if ENABLE_INPUT_SYSTEM
            get => Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame;
#else
            get => Input.GetKeyDown(KeyCode.V);
#endif
        }

        public static bool ShiftHeld
        {
#if ENABLE_INPUT_SYSTEM
            get => Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
#else
            get => Input.GetKey(KeyCode.LeftShift);
#endif
        }
    }
}
