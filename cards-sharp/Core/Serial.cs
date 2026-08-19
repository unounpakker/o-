using System;
using System.Text;

namespace Cards.Core
{
    /// <summary>
    /// Вторая марка карточки — серийный номер из 20 цифр.
    ///
    /// Внутри всегда ровно 20 цифр, чтобы номера можно было сравнивать и
    /// хранить единообразно. На экран и на печать нули в начале не выводятся:
    /// 00000000000000042  ->  42.
    ///
    /// Двадцатая цифра — контрольная (по Луну, как на банковских картах).
    /// Она ничего не стоит, но опечатка в одной цифре сразу видна, а номер
    /// длинный, и на слух его диктуют часто.
    /// </summary>
    public static class Serial
    {
        public const int Digits = 20;

        /// <summary>Новый номер: 19 случайных цифр и контрольная двадцатая.</summary>
        public static string New(Random random)
        {
            var digits = new char[Digits];
            for (int i = 0; i < Digits - 1; i++)
                digits[i] = (char)('0' + random.Next(10));
            digits[Digits - 1] = (char)('0' + CheckDigit(new string(digits, 0, Digits - 1)));
            return new string(digits);
        }

        /// <summary>Как показывать: без нулей в начале.</summary>
        public static string Format(string serial)
        {
            if (string.IsNullOrEmpty(serial)) return "—";
            string trimmed = serial.TrimStart('0');
            return trimmed.Length == 0 ? "0" : trimmed;
        }

        /// <summary>Ровно 20 цифр и контрольная сходится.</summary>
        public static bool IsValid(string serial)
        {
            if (serial == null || serial.Length != Digits) return false;
            foreach (char symbol in serial)
                if (symbol < '0' || symbol > '9') return false;
            return CheckDigit(serial.Substring(0, Digits - 1)) == serial[Digits - 1] - '0';
        }

        /// <summary>Введённое человеком -> 20 цифр. null, если это не номер.</summary>
        public static string Normalize(string text)
        {
            if (text == null) return null;

            var digits = new StringBuilder();
            foreach (char symbol in text)
            {
                if (symbol == ' ' || symbol == '-' || symbol == ' ') continue;
                if (symbol < '0' || symbol > '9') return null;
                digits.Append(symbol);
            }
            if (digits.Length == 0 || digits.Length > Digits) return null;

            return digits.ToString().PadLeft(Digits, '0');
        }

        /// <summary>
        /// Поправить набранный номер: дополнить до 20 цифр и поставить верную
        /// контрольную. null, если это вообще не цифры.
        ///
        /// Нужно, когда номер выбирают руками: человек называет своё число, а
        /// последнюю цифру подставляем сами, чтобы номер оставался проверяемым.
        /// </summary>
        public static string Fix(string text)
        {
            string full = Normalize(text);
            if (full == null) return null;

            string body = full.Substring(0, Digits - 1);
            return body + (char)('0' + CheckDigit(body));
        }

        /// <summary>Контрольная цифра по Луну для первых 19 цифр.</summary>
        static int CheckDigit(string body)
        {
            int sum = 0;
            bool doubling = true;            // самая правая цифра тела удваивается
            for (int i = body.Length - 1; i >= 0; i--)
            {
                int digit = body[i] - '0';
                if (doubling)
                {
                    digit *= 2;
                    if (digit > 9) digit -= 9;
                }
                sum += digit;
                doubling = !doubling;
            }
            return (10 - sum % 10) % 10;
        }
    }
}
