using System;

namespace Cards.Core
{
    public enum PromoTarget { None, BusinessPrice, Payout, DominoPrice }

    /// <summary>Акция — событие на один день. Множитель дробью, чтобы цены
    /// оставались целыми: итог = значение * Num / Den.</summary>
    public readonly struct Promo
    {
        public readonly string Name;
        public readonly PromoTarget Target;
        public readonly int Num;
        public readonly int Den;
        public readonly string Text;

        public Promo(string name, PromoTarget target, int num, int den, string text)
        {
            Name = name; Target = target; Num = num; Den = den; Text = text;
        }

        public long Apply(long value) => value * Num / Den;
    }

    public static class Promos
    {
        /// <summary>Индекс 0 — «акции нет», дальше то, что можно поставить
        /// вручную или что выпадает случайно.</summary>
        public static readonly Promo[] All =
        {
            new Promo("Акции нет", PromoTarget.None, 1, 1, ""),
            new Promo("Распродажа бизнесов", PromoTarget.BusinessPrice, 1, 2, "бизнесы вдвое дешевле"),
            new Promo("Бизнесы подорожали", PromoTarget.BusinessPrice, 2, 1, "бизнесы вдвое дороже"),
            new Promo("Двойная выплата", PromoTarget.Payout, 2, 1, "бизнесы платят вдвое"),
            new Promo("Тройная выплата", PromoTarget.Payout, 3, 1, "бизнесы платят втройне"),
            new Promo("Простой", PromoTarget.Payout, 0, 1, "выплаты в этот день нет"),
            new Promo("Бруски даром", PromoTarget.DominoPrice, 0, 1, "бруски бесплатно"),
            new Promo("Дефицит брусков", PromoTarget.DominoPrice, 3, 1, "бруски втрое дороже"),
        };

        public const int None = 0;

        public static Promo Get(int index) =>
            index > 0 && index < All.Length ? All[index] : All[None];

        /// <summary>Случайная акция, кроме той, что идёт сейчас.</summary>
        public static int Roll(int current, Random random)
        {
            if (All.Length <= 2) return None;
            int pick;
            do { pick = random.Next(1, All.Length); } while (pick == current);
            return pick;
        }

        /// <summary>Значение с учётом акции, если она бьёт по этой статье.</summary>
        public static long Adjust(int promoIndex, PromoTarget target, long value)
        {
            Promo promo = Get(promoIndex);
            return promo.Target == target ? promo.Apply(value) : value;
        }
    }
}
