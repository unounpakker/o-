using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Cards.UI
{
    /// <summary>
    /// Набор букв в поля ввода при новой системе ввода.
    ///
    /// Старое поле UnityEngine.UI.InputField берёт буквы из очереди событий
    /// IMGUI. При новой системе ввода эта очередь может остаться пустой — и
    /// поле просто не набирается: щёлкаешь, мигает курсор, а букв нет.
    ///
    /// Мостик слушает клавиатуру напрямую и дописывает букву сам — но только
    /// если поле не справилось само. Если справилось, буквы не задвоятся:
    /// перед дописыванием сверяем, изменился ли текст с момента нажатия.
    /// </summary>
    public class TypeBridge : MonoBehaviour
    {
        /// <summary>Что нажали и каким был текст поля в тот миг.</summary>
        struct Typed
        {
            public char Letter;
            public InputField Field;
            public string Was;
        }

        readonly List<Typed> _pending = new List<Typed>();

#if ENABLE_INPUT_SYSTEM
        Keyboard _keyboard;

        void OnEnable() => Hook();

        void OnDisable()
        {
            if (_keyboard != null) _keyboard.onTextInput -= OnLetter;
            _keyboard = null;
        }

        void Hook()
        {
            if (_keyboard == Keyboard.current) return;
            if (_keyboard != null) _keyboard.onTextInput -= OnLetter;

            _keyboard = Keyboard.current;
            if (_keyboard != null) _keyboard.onTextInput += OnLetter;
        }

        void OnLetter(char letter)
        {
            InputField field = Focused();
            if (field == null || field.readOnly) return;

            _pending.Add(new Typed { Letter = letter, Field = field, Was = field.text ?? "" });
        }

        void Update() => Hook();   // клавиатуру могут подключить и посреди игры

        /// <summary>
        /// Дописываем в конце кадра: к этому времени поле уже сделало своё,
        /// если умеет, и мы это увидим по изменившемуся тексту.
        /// </summary>
        void LateUpdate()
        {
            if (_pending.Count == 0) return;

            foreach (Typed typed in _pending)
            {
                InputField field = typed.Field;
                if (field == null) continue;

                string now = field.text ?? "";
                if (now != typed.Was) continue;          // поле справилось само

                char letter = typed.Letter;

                if (letter == '\b' || letter == (char)127)
                {
                    if (now.Length > 0) Set(field, now.Substring(0, now.Length - 1));
                    continue;
                }

                if (letter == '\n' || letter == '\r')
                {
                    field.onSubmit?.Invoke(now);
                    continue;
                }

                if (char.IsControl(letter)) continue;
                if (field.characterLimit > 0 && now.Length >= field.characterLimit) continue;

                Set(field, now + letter);
            }
            _pending.Clear();
        }

        /// <summary>Поставить текст и увести курсор в конец.</summary>
        static void Set(InputField field, string text)
        {
            field.text = text;
            field.caretPosition = text.Length;
            field.selectionAnchorPosition = text.Length;
            field.selectionFocusPosition = text.Length;
            field.ForceLabelUpdate();
        }
#endif

        static InputField Focused()
        {
            if (EventSystem.current == null) return null;
            GameObject chosen = EventSystem.current.currentSelectedGameObject;
            return chosen == null ? null : chosen.GetComponent<InputField>();
        }
    }
}
