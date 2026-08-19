using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace Cards.Core
{
    /// <summary>
    /// Пальцы вместо мыши.
    ///
    /// На телефоне мыши нет, а вся игра написана под неё: щелчок кладёт
    /// брусок, правый — забирает, колесо крутит. Здесь касания переводятся на
    /// тот же язык, чтобы правила и стол ничего не знали про телефон:
    ///
    ///   короткий тап            — левый щелчок (положить),
    ///   держать полсекунды      — правый щелчок (забрать),
    ///   вести одним пальцем     — везти камеру,
    ///   два пальца              — приближать и крутить вид.
    ///
    /// Состояние считается один раз за кадр: кто первый спросил, тот и
    /// пересчитал, — так порядок вызовов из разных мест ничего не ломает.
    /// </summary>
    public static class TouchBridge
    {
        /// <summary>Сколько пикселей ещё считается «пальцем не двигали».</summary>
        const float Still = 24f;

        /// <summary>Дольше этого — уже не тап, а удержание.</summary>
        const float TapTime = 0.35f;

        /// <summary>Столько держат, чтобы вышел правый щелчок.</summary>
        const float HoldTime = 0.5f;

        static int _frame = -1;

        static Vector2 _startedAt;      // где палец коснулся
        static Vector2 _lastAt;         // где он был в прошлом кадре
        static float _startedWhen;
        static float _wandered;         // насколько далеко успел уйти
        static bool _holdFired;         // правый щелчок за это касание уже выдан
        static float _spread;           // расстояние между двумя пальцами
        static float _twist;            // угол между ними

        /// <summary>Есть ли на этом устройстве сенсорный экран.</summary>
        public static bool Present
        {
#if ENABLE_INPUT_SYSTEM
            get => Touchscreen.current != null;
#else
            get => Input.touchSupported;
#endif
        }

        // ------------------------------------------------------------ наружу

        /// <summary>Куда показывает палец. Пусто — касания нет.</summary>
        public static Vector2 Point { get { Tick(); return _lastAt; } }

        /// <summary>Держат ли хоть один палец.</summary>
        public static bool Touching { get { Tick(); return _fingers > 0; } }

        /// <summary>Тап случился в этом кадре — это левый щелчок.</summary>
        public static bool Tapped { get { Tick(); return _tapped; } }

        /// <summary>Удержание дозрело — это правый щелчок.</summary>
        public static bool Held { get { Tick(); return _held; } }

        /// <summary>На сколько палец сдвинулся за кадр, когда ведёт вид.</summary>
        public static Vector2 Drag { get { Tick(); return _drag; } }

        /// <summary>Насколько развели два пальца за кадр.</summary>
        public static float Pinch { get { Tick(); return _pinch; } }

        /// <summary>На сколько градусов повернули два пальца за кадр.</summary>
        public static float Twist { get { Tick(); return _twistStep; } }

        /// <summary>Сколько пальцев на экране.</summary>
        public static int Fingers { get { Tick(); return _fingers; } }

        static bool _tapped, _held;
        static Vector2 _drag;
        static float _pinch, _twistStep;
        static int _fingers;

        // -------------------------------------------------------------- счёт

        static void Tick()
        {
            if (Time.frameCount == _frame) return;
            _frame = Time.frameCount;

            _tapped = false;
            _held = false;
            _drag = Vector2.zero;
            _pinch = 0f;
            _twistStep = 0f;

            if (!Read(out Vector2 first, out Vector2 second, out int fingers,
                      out bool began, out bool ended))
            {
                _fingers = 0;
                return;
            }
            _fingers = fingers;

            if (fingers >= 2)
            {
                // Двумя пальцами приближают и крутят. Тап при этом не
                // выдаётся: ставить брусок двумя пальцами никто не просит.
                float spread = Vector2.Distance(first, second);
                float twist = Mathf.Atan2(second.y - first.y, second.x - first.x)
                              * Mathf.Rad2Deg;

                if (_spread > 0f)
                {
                    _pinch = spread - _spread;
                    _twistStep = Mathf.DeltaAngle(_twist, twist);
                }
                _spread = spread;
                _twist = twist;
                _lastAt = (first + second) * 0.5f;
                _wandered = Still * 10f;      // это уже точно не тап
                return;
            }

            _spread = 0f;

            if (began)
            {
                _startedAt = first;
                _lastAt = first;
                _startedWhen = Time.unscaledTime;
                _wandered = 0f;
                _holdFired = false;
                return;
            }

            _wandered = Mathf.Max(_wandered, Vector2.Distance(first, _startedAt));

            if (ended)
            {
                bool quick = Time.unscaledTime - _startedWhen <= TapTime;
                _tapped = quick && _wandered <= Still && !_holdFired;
                _lastAt = first;
                return;
            }

            // Палец на экране: либо ведёт вид, либо дозревает до удержания.
            if (_wandered > Still)
            {
                _drag = first - _lastAt;
            }
            else if (!_holdFired && Time.unscaledTime - _startedWhen >= HoldTime)
            {
                _held = true;
                _holdFired = true;
            }
            _lastAt = first;
        }

        /// <summary>Прочитать касания у системы ввода — новой или старой.</summary>
        static bool Read(out Vector2 first, out Vector2 second, out int fingers,
                         out bool began, out bool ended)
        {
            first = second = Vector2.zero;
            fingers = 0;
            began = ended = false;

#if ENABLE_INPUT_SYSTEM
            Touchscreen screen = Touchscreen.current;
            if (screen == null) return false;

            foreach (TouchControl touch in screen.touches)
            {
                if (!touch.press.isPressed && !touch.press.wasReleasedThisFrame) continue;

                Vector2 where = touch.position.ReadValue();
                if (fingers == 0)
                {
                    first = where;
                    began = touch.press.wasPressedThisFrame;
                    ended = touch.press.wasReleasedThisFrame;
                }
                else if (fingers == 1) second = where;

                fingers++;
            }
            return fingers > 0;
#else
            if (Input.touchCount == 0) return false;

            Touch one = Input.GetTouch(0);
            first = one.position;
            began = one.phase == TouchPhase.Began;
            ended = one.phase == TouchPhase.Ended || one.phase == TouchPhase.Canceled;
            fingers = Input.touchCount;
            if (fingers > 1) second = Input.GetTouch(1).position;
            return true;
#endif
        }
    }
}
