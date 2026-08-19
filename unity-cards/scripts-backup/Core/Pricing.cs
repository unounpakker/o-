using System;

namespace Cards.Core
{
    /// <summary>
    /// Дорожание бизнесов: чем больше карточка зарабатывает за выплату,
    /// тем дороже ей следующий бизнес.
    ///
    /// Считаем не по одному бизнесу, а отрезками с одинаковой ценой — их
    /// столько же, сколько порогов, поэтому пачка хоть в миллион штук
    /// считается мгновенно.
    /// </summary>
    public static class Pricing
    {
        /// <summary>(порог дохода, во сколько раз дороже), по возрастанию.</summary>
        public static readonly (int Income, int Factor)[] Tiers =
        {
            (1_000, 10),
            (10_000, 100),
            (1_000_000, 1_000),
            (1_000_000_000, 10_000),
        };

        public static int Multiplier(long income)
        {
            int factor = 1;
            foreach (var tier in Tiers)
            {
                if (income < tier.Income) break;
                factor = tier.Factor;
            }
            return factor;
        }

        /// <summary>С какого дохода начинается этот множитель.</summary>
        public static int TierStart(int factor)
        {
            foreach (var tier in Tiers)
                if (tier.Factor == factor) return tier.Income;
            return 0;
        }

        /// <summary>Ближайший порог выше дохода, или -1, если выше некуда.</summary>
        public static int NextThreshold(long income)
        {
            foreach (var tier in Tiers)
                if (income < tier.Income) return tier.Income;
            return -1;
        }

        public static long PriceAt(int basePrice, long income) =>
            (long)basePrice * Multiplier(income);

        /// <summary>Сколько стоит купить count бизнесов подряд.</summary>
        public static long BatchCost(int basePrice, int incomeStep, long income, int count)
        {
            if (count <= 0) return 0;
            int step = Math.Max(1, incomeStep);
            long total = 0;
            int bought = 0;
            while (bought < count)
            {
                int factor = Multiplier(income);
                int edge = NextThreshold(income);
                int chunk = edge < 0
                    ? count - bought
                    : (int)Math.Min(count - bought, CeilDiv(edge - income, step));
                total += (long)basePrice * factor * chunk;
                bought += chunk;
                income += (long)step * chunk;
            }
            return total;
        }

        /// <summary>Сколько бизнесов влезает в бюджет и во сколько это встанет.</summary>
        public static (int Count, long Total) Affordable(int basePrice, int incomeStep,
                                                         long income, long budget)
        {
            if (basePrice <= 0 || budget <= 0) return (0, 0);
            int step = Math.Max(1, incomeStep);
            int count = 0;
            long total = 0;
            while (true)
            {
                long price = (long)basePrice * Multiplier(income);
                long room = (budget - total) / price;
                if (room < 1) break;
                int edge = NextThreshold(income);
                long chunk = edge < 0 ? room : Math.Min(room, CeilDiv(edge - income, step));
                total += price * chunk;
                count += (int)chunk;
                income += (long)step * chunk;
            }
            return (count, total);
        }

        static long CeilDiv(long value, long divisor) => (value + divisor - 1) / divisor;
    }
}
