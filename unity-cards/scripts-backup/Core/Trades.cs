using System;
using System.Collections.Generic;

namespace Cards.Core
{
    /// <summary>Какое дело ведёт карточка. Первые пять обязательны: без них
    /// за столом некому продавать, судить и держать деньги.</summary>
    public enum TradeKind
    {
        Dominoes = 0,     // продажа брусков
        Plots = 1,        // продажа участков
        Court = 2,        // суд
        CashBanker = 3,   // банкир по наличке
        Banker = 4,       // банкир по счетам
        Custom = 5,       // своё дело: услугу описывает сам хозяин
    }

    /// <summary>Справочник дел: как они называются и почём обычно берут.</summary>
    public static class TradeKinds
    {
        /// <summary>Сколько дел обязательно должно быть открыто за столом.</summary>
        public const int Mandatory = 5;

        public static readonly string[] Names =
        {
            "Продажа брусков",
            "Продажа участков",
            "Суд",
            "Банкир (наличные)",
            "Банкир (банк)",
            "Своё дело",
        };

        public static readonly string[] Texts =
        {
            "отдаёт бруски из своей кучки",
            "нарезает и продаёт участки 1×1",
            "разбирает споры и назначает штрафы",
            "меняет наличку и держит кассу",
            "ведёт счета и проводит переводы",
            "услугу хозяин описывает своими словами",
        };

        /// <summary>Цена услуги по умолчанию — хозяин потом ставит свою.</summary>
        public static readonly int[] Prices = { 5, 50, 100, 10, 10, 25 };

        public static int Count => Names.Length;

        public static bool Known(int kind) => kind >= 0 && kind < Count;

        public static string Name(int kind) => Known(kind) ? Names[kind] : "неизвестное дело";
        public static string Text(int kind) => Known(kind) ? Texts[kind] : "";
        public static int Price(int kind) => Known(kind) ? Prices[kind] : 0;
    }

    /// <summary>
    /// Дело карточки: услуга, которую она продаёт остальным.
    ///
    /// Цену и свою акцию ставит хозяин — банк в это не вмешивается.
    /// </summary>
    public sealed class Trade
    {
        public readonly int Id;
        public int Owner;          // чья карточка ведёт
        public TradeKind Kind;
        public string Name;        // как называется услуга
        public string Text;        // что за неё делают, своими словами
        public int Price;          // цена без скидки
        public int Discount;       // своя акция: скидка в процентах, 0 — нет
        public int Sold;           // сколько раз услугой воспользовались

        public Trade(int id, int owner, TradeKind kind, string name, string text, int price)
        {
            Id = id; Owner = owner; Kind = kind;
            Name = name; Text = text; Price = price;
        }

        /// <summary>Наибольшая скидка: даром отдавать можно, приплачивать — нет.</summary>
        public const int MaxDiscount = 100;

        /// <summary>Цена с учётом своей акции.</summary>
        public int PriceNow
        {
            get
            {
                if (Discount <= 0) return Price;
                if (Discount >= MaxDiscount) return 0;
                return (int)((long)Price * (MaxDiscount - Discount) / MaxDiscount);
            }
        }

        public bool IsMandatory => (int)Kind < TradeKinds.Mandatory;

        public Trade Copy() => new Trade(Id, Owner, Kind, Name, Text, Price)
        {
            Discount = Discount,
            Sold = Sold,
        };

        public override string ToString() => Discount > 0
            ? string.Format("{0} — {1} (было {2}, скидка {3}%)",
                            Name, Money.Format(PriceNow), Money.Format(Price), Discount)
            : string.Format("{0} — {1}", Name, Money.Format(Price));
    }

    /// <summary>Кто и какие обязательные дела берёт на старте.</summary>
    public static class TradeDeal
    {
        /// <summary>
        /// Разложить обязательные дела по местам.
        ///
        /// Продавец брусков и продавец участков берут своё — они уже назначены
        /// настройками. Остальное расходится по кругу. Обязательное важнее
        /// ограничения в два дела на карточку: суд и банкиры должны быть.
        /// </summary>
        public static int[] Spread(Settings settings, int players)
        {
            var owner = new int[TradeKinds.Mandatory];
            for (int i = 0; i < owner.Length; i++) owner[i] = -1;

            owner[(int)TradeKind.Dominoes] = settings.Seller;
            owner[(int)TradeKind.Plots] = settings.PlotSeller;

            var load = new int[players];
            load[settings.Seller] += 1;
            load[settings.PlotSeller] += 1;

            for (int kind = 0; kind < owner.Length; kind++)
            {
                if (owner[kind] >= 0) continue;

                // Отдаём тому, кто занят меньше всех: так дела расходятся ровно.
                int pick = 0;
                for (int seat = 1; seat < players; seat++)
                    if (load[seat] < load[pick]) pick = seat;

                owner[kind] = pick;
                load[pick] += 1;
            }
            return owner;
        }
    }

    /// <summary>Предмет, который продаёт банк. Нужен работнику для дела.</summary>
    public readonly struct Good
    {
        public readonly string Name;
        public readonly int Price;
        public readonly TradeKind ForKind;   // для какого дела
        public readonly string Text;

        public Good(string name, int price, TradeKind forKind, string text)
        {
            Name = name; Price = price; ForKind = forKind; Text = text;
        }

        public override string ToString() =>
            string.Format("{0} — {1} ({2})", Name, Money.Format(Price), Text);
    }

    /// <summary>
    /// Лавка банка. Предмет продаётся только тому, у кого есть работник на
    /// подходящем деле, — иначе покупать нечего и незачем.
    /// </summary>
    public static class Goods
    {
        public static readonly Good[] All =
        {
            new Good("Тележка",        20, TradeKind.Dominoes,   "работник таскает бруски вдвое ходчее"),
            new Good("Ящик под бруски",15, TradeKind.Dominoes,   "бруски не рассыпаются по столу"),
            new Good("Рулетка",        25, TradeKind.Plots,      "участок нарезается ровно"),
            new Good("Колышки",        10, TradeKind.Plots,      "границу участка видно всем"),
            new Good("Молоток судьи",  40, TradeKind.Court,      "слово суда слышно за столом"),
            new Good("Мантия",         30, TradeKind.Court,      "судью не путают с игроком"),
            new Good("Кассовый ящик",  35, TradeKind.CashBanker, "наличка лежит на своём месте"),
            new Good("Сейф",           80, TradeKind.CashBanker, "наличку нельзя утащить"),
            new Good("Печать",         30, TradeKind.Banker,     "перевод считается заверенным"),
            new Good("Терминал",       90, TradeKind.Banker,     "перевод проходит без бумажки"),
            new Good("Вывеска",        20, TradeKind.Custom,     "своё дело видно издалека"),
            new Good("Рабочая форма",  25, TradeKind.Custom,     "работника узнают по одёжке"),
        };

        public static bool Known(int index) => index >= 0 && index < All.Length;

        public static Good Get(int index) => All[index];

        /// <summary>Что продаётся под это дело.</summary>
        public static List<int> ForKind(TradeKind kind)
        {
            var found = new List<int>();
            for (int i = 0; i < All.Length; i++)
                if (All[i].ForKind == kind) found.Add(i);
            return found;
        }
    }

    /// <summary>
    /// Работник — человечек на столе. Его нанимают за деньги, ставят на дело
    /// и снаряжают предметами из банка.
    /// </summary>
    public sealed class Worker
    {
        public readonly int Id;
        public int Seat;                 // чья карточка держит
        public string Name;
        public int Trade;                // id дела, -1 — без дела
        public Spot Where;               // где стоит на столе
        public bool OnTable;             // поставлен ли на стол

        public readonly List<int> Items = new List<int>();   // что при нём

        public const int NoTrade = -1;

        public Worker(int id, int seat, string name)
        {
            Id = id; Seat = seat; Name = name; Trade = NoTrade;
        }

        public bool Has(int good) => Items.Contains(good);

        public Worker Copy()
        {
            var copy = new Worker(Id, Seat, Name)
            {
                Trade = Trade,
                Where = Where,
                OnTable = OnTable,
            };
            copy.Items.AddRange(Items);
            return copy;
        }

        public override string ToString() => Name;
    }
}
