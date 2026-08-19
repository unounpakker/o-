using System;

namespace Cards.Core
{
    /// <summary>
    /// Правила партии. Задаются один раз до начала и дальше не меняются.
    ///
    /// Ни одной ссылки на движок: этот же файл потом ляжет в Unity как есть.
    /// </summary>
    public struct Settings
    {
        public int StartBalance;      // стартовый баланс карточки
        public int BusinessPrice;     // базовая цена бизнеса
        public int BusinessIncome;    // сколько бизнес даёт за выплату
        public int BusinessPeriod;    // раз в сколько дней выплата
        public int DominoStart;       // брусков на руки каждому
        public int DominoPrice;       // цена бруска у продавца
        public int DaySeconds;        // длительность дня, 0 — без таймера
        public int Seller;            // чья карточка торгует брусками
        public int PlotSeller;        // чья карточка торгует участками
        public int PlotPrice;         // почём продавец отдаёт участок 1×1
        public int WorkerPrice;       // наём одного работника
        public int TradePrice;        // открыть ещё одно дело сверх стартовых

        public const int DominoTotal = 77;

        /// <summary>Сколько дел карточка ведёт с самого начала.</summary>
        public const int StartTrades = 2;

        /// <summary>Доля цены, которая возвращается при продаже бизнеса.</summary>
        public const double SellRate = 0.5;

        public static Settings Default => new Settings
        {
            StartBalance = 1500,
            BusinessPrice = 20,
            BusinessIncome = 5,
            BusinessPeriod = 1,
            DominoStart = 10,
            DominoPrice = 5,
            DaySeconds = 60,
            Seller = 0,
            PlotSeller = 0,
            PlotPrice = 50,
            WorkerPrice = 30,
            TradePrice = 100,
        };

        /// <summary>Возврат за один проданный бизнес — всегда от базовой цены,
        /// иначе можно нажиться на переходе через порог дорожания.</summary>
        public int SellPrice => (int)(BusinessPrice * SellRate);

        public bool IsPayday(int day) => day % Math.Max(1, BusinessPeriod) == 0;

        public int DaysLeft(int day)
        {
            int period = Math.Max(1, BusinessPeriod);
            return period - day % period;
        }

        /// <summary>Непроданная кучка продавца при таком числе игроков.</summary>
        public int StockFor(int players) => DominoTotal - DominoStart * players;

        /// <summary>null — всё в порядке, иначе текст ошибки.</summary>
        public string Validate(int players)
        {
            // Одна карточка — тоже партия: хозяин садится один и ждёт гостей,
            // а карточки для них заведутся сами, когда они придут.
            if (players < 1) return "Хотя бы одна карточка нужна.";
            if (players > 10) return "Больше десяти игроков не бывает.";
            if (StartBalance < 0) return "Стартовый баланс не может быть отрицательным.";
            if (BusinessPrice < 0) return "Цена бизнеса не может быть отрицательной.";
            if (BusinessIncome <= 0) return "Доход бизнеса должен быть больше нуля.";
            if (BusinessPeriod < 1) return "Бизнес должен платить хотя бы раз в один день.";
            if (DominoStart < 0 || DominoPrice < 0) return "Бруски не могут быть отрицательными.";
            if (PlotPrice < 0) return "Цена участка не может быть отрицательной.";
            if (WorkerPrice < 0) return "Наём работника не может стоить меньше нуля.";
            if (TradePrice < 0) return "Открытие дела не может стоить меньше нуля.";
            if (DaySeconds < 0) return "Время дня не может быть отрицательным.";
            if (Seller < 0 || Seller >= players) return "Продавец брусков указан неверно.";
            if (PlotSeller < 0 || PlotSeller >= players) return "Продавец участков указан неверно.";
            if (StockFor(players) < 0)
                return string.Format(
                    "Брусков всего {0}. На {1} игроков по {2} нужно {3} — не хватает.",
                    DominoTotal, players, DominoStart, DominoStart * players);
            return null;
        }
    }
}
