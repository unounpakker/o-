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

        /// <summary>
        /// Где указатель: мышь или палец.
        ///
        /// Всё, что целится в стол, спрашивает это место, и телефон для него
        /// ничем не отличается от мыши.
        /// </summary>
        public static Vector2 MousePosition
        {
            get
            {
                if (TouchBridge.Present && TouchBridge.Touching) return TouchBridge.Point;
#if ENABLE_INPUT_SYSTEM
                return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
                return Input.mousePosition;
#endif
            }
        }

        /// <summary>Левый щелчок — или короткий тап пальцем.</summary>
        public static bool LeftClick
        {
            get
            {
                if (TouchBridge.Tapped) return true;
#if ENABLE_INPUT_SYSTEM
                return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
                return Input.GetMouseButtonDown(0);
#endif
            }
        }

        /// <summary>Правый щелчок — или палец, задержанный на полсекунды.</summary>
        public static bool RightClick
        {
            get
            {
                if (TouchBridge.Held) return true;
#if ENABLE_INPUT_SYSTEM
                return Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame;
#else
                return Input.GetMouseButtonDown(1);
#endif
            }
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

        /// <summary>Куда ведут стрелки и WASD: X — вбок, Y — вперёд.</summary>
        public static Vector2 Steer
        {
#if ENABLE_INPUT_SYSTEM
            get
            {
                Keyboard board = Keyboard.current;
                if (board == null) return Vector2.zero;

                float x = 0f, y = 0f;
                if (board.aKey.isPressed || board.leftArrowKey.isPressed) x -= 1f;
                if (board.dKey.isPressed || board.rightArrowKey.isPressed) x += 1f;
                if (board.sKey.isPressed || board.downArrowKey.isPressed) y -= 1f;
                if (board.wKey.isPressed || board.upArrowKey.isPressed) y += 1f;
                return new Vector2(x, y);
            }
#else
            get => new Vector2(
                (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? -1f : 0f) +
                (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f),
                (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? -1f : 0f) +
                (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f));
#endif
        }

        /// <summary>Держат ли среднюю кнопку мыши — ею крутят вид.</summary>
        public static bool MiddleHeld
        {
#if ENABLE_INPUT_SYSTEM
            get => Mouse.current != null && Mouse.current.middleButton.isPressed;
#else
            get => Input.GetMouseButton(2);
#endif
        }

        /// <summary>Держат ли правую кнопку. Ею тоже крутят вид.</summary>
        public static bool RightHeld
        {
#if ENABLE_INPUT_SYSTEM
            get => Mouse.current != null && Mouse.current.rightButton.isPressed;
#else
            get => Input.GetMouseButton(1);
#endif
        }

        /// <summary>На сколько мышь сдвинулась за кадр.</summary>
        public static Vector2 MouseMove
        {
#if ENABLE_INPUT_SYSTEM
            get => Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
#else
            get => new Vector2(Input.GetAxisRaw("Mouse X") * 10f,
                               Input.GetAxisRaw("Mouse Y") * 10f);
#endif
        }

        /// <summary>Нажали пробел — вид возвращается к своей земле.</summary>
        public static bool HomePressed
        {
#if ENABLE_INPUT_SYSTEM
            get => Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#else
            get => Input.GetKeyDown(KeyCode.Space);
#endif
        }

        /// <summary>Держат ли Ctrl. С ним колесо приближает вид.</summary>
        public static bool CtrlHeld
        {
#if ENABLE_INPUT_SYSTEM
            get => Keyboard.current != null &&
                   (Keyboard.current.leftCtrlKey.isPressed ||
                    Keyboard.current.rightCtrlKey.isPressed);
#else
            get => Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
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
