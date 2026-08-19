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
        Court = 2,        // суд: разбирает иски и назначает выплаты
        Junior = 3,       // помощник судьи: решать не может, советует
        CashBanker = 4,   // банкир по наличке
        Banker = 5,       // банкир по счетам
        Custom = 6,       // своё дело: услугу описывает сам хозяин
    }

    /// <summary>Справочник дел: как они называются и почём обычно берут.</summary>
    public static class TradeKinds
    {
        /// <summary>
        /// Сколько дел обязательно должно быть открыто за столом.
        ///
        /// Помощник судьи в их числе, но на двоих его не раздают: советовать
        /// там некому — все и так на виду.
        /// </summary>
        public const int Mandatory = 6;

        /// <summary>Дела, которые вдвоём не нужны.</summary>
        public static bool NeedsCrowd(int kind) => kind == (int)TradeKind.Junior;

        public static readonly string[] Names =
        {
            "Продажа брусков",
            "Продажа участков",
            "Суд",
            "Помощник судьи",
            "Банкир (наличные)",
            "Банкир (банк)",
            "Своё дело",
        };

        public static readonly string[] Texts =
        {
            "отдаёт бруски из своей кучки",
            "нарезает и продаёт участки 1×1",
            "разбирает иски и назначает выплаты",
            "советует судье, но решать не может",
            "меняет наличку и держит кассу",
            "ведёт счета и проводит переводы",
            "услугу хозяин описывает своими словами",
        };

        /// <summary>Цена услуги по умолчанию — хозяин потом ставит свою.</summary>
        public static readonly int[] Prices = { 5, 50, 100, 40, 10, 10, 25 };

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

    /// <summary>
    /// Работник — человечек на столе. Его нанимают за деньги и ставят на дело.
    ///
    /// Из человечка можно собрать бота: тот же человечек, только железный.
    /// Стоит он дорого, зато на деле стоит сам.
    /// </summary>
    public sealed class Worker
    {
        public readonly int Id;
        public int Seat;                 // чья карточка держит
        public string Name;
        public int Trade;                // id дела, -1 — без дела
        public Spot Where;               // где стоит на столе
        public bool OnTable;             // поставлен ли на стол
        public bool IsBot;               // собран из человечка, плитки и столба

        public const int NoTrade = -1;

        public Worker(int id, int seat, string name)
        {
            Id = id; Seat = seat; Name = name; Trade = NoTrade;
        }

        public Worker Copy() => new Worker(Id, Seat, Name)
        {
            Trade = Trade,
            Where = Where,
            OnTable = OnTable,
            IsBot = IsBot,
        };

        public override string ToString() => IsBot ? Name + " (бот)" : Name;
    }
}
