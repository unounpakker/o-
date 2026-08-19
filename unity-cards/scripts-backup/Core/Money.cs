using System.Text;

namespace Cards.Core
{
    /// <summary>Деньги в текст. Разряды бьются вручную, чтобы результат не
    /// зависел от языка системы: в Unity и в консоли должно быть одинаково.</summary>
    public static class Money
    {
        public const string Sign = "₽";     // ₽

        public static string Format(long value)
        {
            bool negative = value < 0;
            string digits = (negative ? -value : value).ToString();

            var text = new StringBuilder();
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % 3 == 0) text.Append(' ');
                text.Append(digits[i]);
            }
            if (negative) text.Insert(0, '-');
            text.Append(' ').Append(Sign);
            return text.ToString();
        }

        /// <summary>«1 500», «1500» -> 1500. false, если это не число.</summary>
        public static bool TryParse(string text, out int value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;

            var digits = new StringBuilder();
            bool negative = false;
            foreach (char symbol in text.Trim())
            {
                if (symbol == '-' && digits.Length == 0) { negative = true; continue; }
                if (symbol == ' ' || symbol == ' ') continue;
                if (symbol < '0' || symbol > '9') return false;
                digits.Append(symbol);
            }
            if (digits.Length == 0) return false;
            if (!int.TryParse(digits.ToString(), out value)) return false;
            if (negative) value = -value;
            return true;
        }
    }
}
