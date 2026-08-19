using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Cards.Core;

namespace Cards.Gui
{
    /// <summary>
    /// Дела, работники и лавка банка — отдельным окном, чтобы не давить
    /// главную панель. Правил здесь нет ни одного: всё считает Cards.Core.
    ///
    /// Окно живёт рядом с игрой: карточка, которой играют, задаётся снаружи.
    /// </summary>
    public sealed class TradeForm : Form
    {
        readonly ITable _table;

        /// <summary>На что смотрим. У гостя это присланное хозяином состояние.</summary>
        Game _game => _table.View;

        int _seat;

        readonly ListBox _trades = List();
        readonly ListBox _workers = List();
        readonly ListBox _shop = List();
        readonly ListBox _kit = List();

        readonly ComboBox _kind = Drop(200);
        readonly TextBox _name = Entry(200);
        readonly TextBox _about = Entry(200);
        readonly NumericUpDown _price = Spin(0, 1000000000, 25, 90);
        readonly NumericUpDown _newPrice = Spin(0, 1000000000, 10, 90);
        readonly NumericUpDown _discount = Spin(0, 100, 0, 60);
        readonly ComboBox _handTo = Drop(150);
        readonly ComboBox _assign = Drop(200);
        readonly TextBox _hireName = Entry(150);

        readonly Label _status = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 46,
            ForeColor = Skin.Dim,
            Padding = new Padding(10, 4, 10, 4),
        };

        readonly List<int> _tradeIds = new List<int>();
        readonly List<int> _workerIds = new List<int>();
        readonly List<Kind> _shopGoods = new List<Kind>();
        readonly List<Kind> _kitGoods = new List<Kind>();

        /// <summary>Сколько штук берём или сдаём за раз.</summary>
        readonly NumericUpDown _things = Spin(1, 999, 1, 70);

        public TradeForm(ITable table, int seat)
        {
            _table = table;
            _seat = seat;

            Text = "Дела, работники и лавка";
            BackColor = Skin.Back;
            ForeColor = Skin.Ink;
            Font = Skin.Body;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(980, 640);
            MinimumSize = new Size(820, 520);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(10),
                BackColor = Skin.Back,
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));

            root.Controls.Add(BuildTrades(), 0, 0);
            root.Controls.Add(BuildPeople(), 1, 0);

            Controls.Add(root);
            Controls.Add(_status);

            _trades.SelectedIndexChanged += (s, e) => ShowPicked();
            _workers.SelectedIndexChanged += (s, e) => Redraw();

            Redraw();
        }

        /// <summary>Здесь тоже двигаются деньги — главное окно на это
        /// перерисовывает карточки у себя.</summary>
        public event Action Changed;

        /// <summary>Кем играем. Главное окно зовёт это при смене карточки.</summary>
        public void SetSeat(int seat)
        {
            _seat = seat;
            Redraw();
        }

        // ------------------------------------------------------------ сборка

        static ListBox List() => new ListBox
        {
            Dock = DockStyle.Fill,
            BackColor = Skin.Sunken,
            ForeColor = Skin.Ink,
            BorderStyle = BorderStyle.FixedSingle,
            IntegralHeight = false,
        };

        static ComboBox Drop(int width) => new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = width,
            Margin = new Padding(0, 2, 6, 2),
        };

        static TextBox Entry(int width) => new TextBox
        {
            Width = width,
            BackColor = Skin.Sunken,
            ForeColor = Skin.Ink,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 2, 6, 2),
        };

        static NumericUpDown Spin(int min, int max, int value, int width) => new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Value = value,
            Width = width,
            BackColor = Skin.Sunken,
            ForeColor = Skin.Ink,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Center,
            Margin = new Padding(0, 2, 6, 2),
        };

        static Label Tag(string text) => new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = Skin.Dim,
            Margin = new Padding(0, 8, 6, 0),
        };

        static FlowLayoutPanel Row(params Control[] parts)
        {
            var row = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Top,
                Margin = new Padding(0),
            };
            row.Controls.AddRange(parts);
            return row;
        }

        static List<string> Names(IReadOnlyList<Card> cards)
        {
            var names = new List<string>();
            foreach (Card card in cards) names.Add(card.Name);
            return names;
        }

        /// <summary>Наполнить список заново, только если он изменился.
        /// Иначе выбор в нём слетал бы при каждой перерисовке.</summary>
        static void Refill(ComboBox box, List<string> lines)
        {
            bool same = box.Items.Count == lines.Count;
            if (same)
                for (int i = 0; i < lines.Count; i++)
                    if ((box.Items[i] as string) != lines[i]) { same = false; break; }
            if (same) return;

            int was = box.SelectedIndex;
            box.BeginUpdate();
            box.Items.Clear();
            foreach (string line in lines) box.Items.Add(line);
            if (was >= 0 && was < lines.Count) box.SelectedIndex = was;
            box.EndUpdate();
        }

        Button Act(string caption, Color colour, Func<Result> what, int width = 150)
        {
            Button button = Skin.Button(caption, colour);
            button.Width = width;
            button.Click += (s, e) =>
            {
                Result result = what();
                _status.ForeColor = result.Ok ? Skin.Dim : Skin.Amber;
                _status.Text = result.Ok ? result.Message : "не вышло: " + result.Message;
                Redraw();
                if (result.Ok) Changed?.Invoke();
            };
            return button;
        }

        Control BuildTrades()
        {
            var box = new GroupBox
            {
                Text = "Дела за столом",
                ForeColor = Skin.Dim,
                Dock = DockStyle.Fill,
                Padding = new Padding(8),
            };

            var bottom = new Panel { Dock = DockStyle.Bottom, AutoSize = true };

            // Порядок обратный: панели Dock=Top кладутся снизу вверх.
            bottom.Controls.Add(Row(
                Tag("своё дело"), _kind, _name));
            bottom.Controls.Add(Row(
                Tag("описание"), _about, Tag("цена"), _price,
                Act("ОТКРЫТЬ ДЕЛО", Skin.Violet, OpenTrade, 160)));
            // Пока партия не началась, дела разбирают наперегонки: кто первый
            // нажал, того и дело.
            bottom.Controls.Add(Row(
                Act("ЗАНЯТЬ ДЕЛО", Skin.Green, ClaimTrade, 160),
                Act("ОТПУСТИТЬ", Skin.Slate, DropTrade, 140),
                Act("НАЧАТЬ ПАРТИЮ", Skin.Amber, Begin, 180)));
            bottom.Controls.Add(Row(
                Act("КУПИТЬ УСЛУГУ", Skin.Green, UseService, 170),
                Tag("передать"), _handTo,
                Act("ПЕРЕДАТЬ", Skin.Slate, HandTrade, 130),
                Act("ЗАКРЫТЬ", Skin.Red, CloseTrade, 120)));
            bottom.Controls.Add(Row(
                Tag("моя цена"), _newPrice,
                Act("ПОСТАВИТЬ ЦЕНУ", Skin.Blue, SetPrice, 170),
                Tag("скидка %"), _discount,
                Act("МОЯ АКЦИЯ", Skin.Amber, SetDiscount, 140)));

            box.Controls.Add(_trades);
            box.Controls.Add(bottom);

            foreach (string name in TradeKinds.Names) _kind.Items.Add(name);
            _kind.SelectedIndex = (int)TradeKind.Custom;
            _name.Text = "";
            _about.Text = "";

            return box;
        }

        Control BuildPeople()
        {
            var box = new GroupBox
            {
                Text = "Работники и лавка банка",
                ForeColor = Skin.Dim,
                Dock = DockStyle.Fill,
                Padding = new Padding(8),
            };

            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Skin.Back,
            };
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 44));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 28));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 28));

            var people = new GroupBox
            {
                Text = "Мои человечки",
                ForeColor = Skin.Dim,
                Dock = DockStyle.Fill,
                Padding = new Padding(6),
            };
            var peopleBottom = new Panel { Dock = DockStyle.Bottom, AutoSize = true };
            peopleBottom.Controls.Add(Row(
                Tag("на дело"), _assign,
                Act("ПОСТАВИТЬ", Skin.Teal, Assign, 130),
                Act("СНЯТЬ", Skin.Slate, Unassign, 110)));
            peopleBottom.Controls.Add(Row(
                Act("СОБРАТЬ БОТА", Skin.Cyan, MakeBot, 170),
                Act("РАЗОБРАТЬ БОТА", Skin.Slate, BreakBot, 170)));
            peopleBottom.Controls.Add(Row(
                Tag("имя"), _hireName,
                Act("НАНЯТЬ", Skin.Green, Hire, 120),
                Act("РАССЧИТАТЬ", Skin.Red, Fire, 140)));
            people.Controls.Add(_workers);
            people.Controls.Add(peopleBottom);

            var shop = new GroupBox
            {
                Text = "Банк продаёт под моих работников",
                ForeColor = Skin.Dim,
                Dock = DockStyle.Fill,
                Padding = new Padding(6),
            };
            var shopBottom = new Panel { Dock = DockStyle.Bottom, AutoSize = true };
            shopBottom.Controls.Add(Row(Tag("штук"), _things,
                Act("КУПИТЬ У БАНКА", Skin.Cyan, BuyItem, 190)));
            shop.Controls.Add(_shop);
            shop.Controls.Add(shopBottom);

            var kit = new GroupBox
            {
                Text = "Что на руках",
                ForeColor = Skin.Dim,
                Dock = DockStyle.Fill,
                Padding = new Padding(6),
            };
            var kitBottom = new Panel { Dock = DockStyle.Bottom, AutoSize = true };
            kitBottom.Controls.Add(Row(Act("СДАТЬ БАНКУ", Skin.Slate, SellItem, 190)));
            kit.Controls.Add(_kit);
            kit.Controls.Add(kitBottom);

            split.Controls.Add(people, 0, 0);
            split.Controls.Add(shop, 0, 1);
            split.Controls.Add(kit, 0, 2);
            box.Controls.Add(split);
            return box;
        }

        // ------------------------------------------------------------ действия

        Trade Picked()
        {
            int index = _trades.SelectedIndex;
            return index >= 0 && index < _tradeIds.Count ? _game.TradeById(_tradeIds[index]) : null;
        }

        Worker PickedWorker()
        {
            int index = _workers.SelectedIndex;
            return index >= 0 && index < _workerIds.Count
                ? _game.WorkerById(_workerIds[index]) : null;
        }

        /// <summary>Подставить цену и скидку выбранного дела — чтобы не набирать заново.</summary>
        void ShowPicked()
        {
            Trade trade = Picked();
            if (trade == null) return;
            _newPrice.Value = Math.Min(_newPrice.Maximum, trade.Price);
            _discount.Value = trade.Discount;
        }

        Result OpenTrade() => _table.Do(Core.Move.OpenTrade(_seat,
                (TradeKind)Math.Max(0, _kind.SelectedIndex),
                _name.Text, _about.Text, (int)_price.Value));

        Result CloseTrade()
        {
            Trade trade = Picked();
            return trade == null ? Result.Fail("Сначала выбери дело.")
                                 : _table.Do(Core.Move.CloseTrade(_seat, trade.Id));
        }

        Result HandTrade()
        {
            Trade trade = Picked();
            if (trade == null) return Result.Fail("Сначала выбери дело.");
            if (_handTo.SelectedIndex < 0) return Result.Fail("Кому передаём?");
            return _table.Do(Core.Move.HandTrade(_seat, trade.Id, _handTo.SelectedIndex));
        }

        Result SetPrice()
        {
            Trade trade = Picked();
            return trade == null ? Result.Fail("Сначала выбери дело.")
                                 : _table.Do(Core.Move.TradePrice(_seat, trade.Id, (int)_newPrice.Value));
        }

        Result SetDiscount()
        {
            Trade trade = Picked();
            return trade == null ? Result.Fail("Сначала выбери дело.")
                                 : _table.Do(Core.Move.TradeDiscount(_seat, trade.Id, (int)_discount.Value));
        }

        Result ClaimTrade()
        {
            Trade trade = Picked();
            return trade == null ? Result.Fail("Сначала выбери дело.")
                                 : _table.Do(Core.Move.ClaimTrade(_seat, trade.Id));
        }

        Result DropTrade()
        {
            Trade trade = Picked();
            return trade == null ? Result.Fail("Сначала выбери дело.")
                                 : _table.Do(Core.Move.DropTrade(_seat, trade.Id));
        }

        Result Begin() => _table.Do(Core.Move.Begin(_seat));

        Result UseService()
        {
            Trade trade = Picked();
            return trade == null ? Result.Fail("Сначала выбери дело.")
                                 : _table.Do(Core.Move.UseService(_seat, trade.Id));
        }

        Result Hire() => _table.Do(Core.Move.Hire(_seat, _hireName.Text));

        Result Fire()
        {
            Worker worker = PickedWorker();
            return worker == null ? Result.Fail("Сначала выбери работника.")
                                  : _table.Do(Core.Move.Fire(_seat, worker.Id));
        }

        Result Assign()
        {
            Worker worker = PickedWorker();
            if (worker == null) return Result.Fail("Сначала выбери работника.");
            List<Trade> mine = _game.TradesOf(_seat);
            if (_assign.SelectedIndex < 0 || _assign.SelectedIndex >= mine.Count)
                return Result.Fail("На какое дело ставим?");
            return _table.Do(Core.Move.Assign(_seat, worker.Id, mine[_assign.SelectedIndex].Id));
        }

        Result Unassign()
        {
            Worker worker = PickedWorker();
            return worker == null ? Result.Fail("Сначала выбери работника.")
                                  : _table.Do(Core.Move.Assign(_seat, worker.Id, Worker.NoTrade));
        }

        Result MakeBot()
        {
            Worker worker = PickedWorker();
            return worker == null ? Result.Fail("Сначала выбери человечка.")
                                  : _table.Do(Core.Move.MakeBot(_seat, worker.Id));
        }

        Result BreakBot()
        {
            Worker worker = PickedWorker();
            return worker == null ? Result.Fail("Сначала выбери бота.")
                                  : _table.Do(Core.Move.BreakBot(_seat, worker.Id));
        }

        Result BuyItem()
        {
            int index = _shop.SelectedIndex;
            return index < 0 || index >= _shopGoods.Count
                ? Result.Fail("Сначала выбери предмет.")
                : _table.Do(Core.Move.BuyItem(_seat, _shopGoods[index],
                                              (int)_things.Value));
        }

        Result SellItem()
        {
            int index = _kit.SelectedIndex;
            return index < 0 || index >= _kitGoods.Count
                ? Result.Fail("Сначала выбери предмет.")
                : _table.Do(Core.Move.SellItem(_seat, _kitGoods[index],
                                               (int)_things.Value));
        }

        // -------------------------------------------------------------- показ

        /// <summary>
        /// Идёт ли перерисовка прямо сейчас.
        ///
        /// Список работников слушает смену выбора и зовёт перерисовку, а сама
        /// перерисовка этот список чистит и наполняет заново — и смена выбора
        /// зовёт её опять. Без этой задвижки они вызывали друг друга без конца,
        /// пока не кончался стек, и окно захлопывалось без единого слова.
        /// </summary>
        bool _drawing;

        /// <summary>Перерисовать всё окно по состоянию ядра.</summary>
        public void Redraw()
        {
            if (_drawing) return;
            _drawing = true;
            try { Draw(); }
            finally { _drawing = false; }
        }

        void Draw()
        {
            Card mine = _game.At(_seat);
            Text = mine == null ? "Дела, работники и лавка"
                                : "Дела и работники — играем «" + mine.Name + "»";

            int tradePick = _trades.SelectedIndex;
            _trades.BeginUpdate();
            _trades.Items.Clear();
            _tradeIds.Clear();
            foreach (Trade trade in _game.Trades)
            {
                Card owner = _game.At(trade.Owner);
                _tradeIds.Add(trade.Id);
                _trades.Items.Add(string.Format("{0}{1} · {2} · {3}{4}",
                    trade.Owner == _seat ? "★ " : "  ",
                    trade,
                    owner == null ? "СВОБОДНО — жми «ЗАНЯТЬ ДЕЛО»" : owner.Name,
                    trade.Text,
                    trade.Sold > 0 ? "  (продано " + trade.Sold + ")" : ""));
            }
            if (tradePick >= 0 && tradePick < _trades.Items.Count) _trades.SelectedIndex = tradePick;
            _trades.EndUpdate();

            int workerPick = _workers.SelectedIndex;
            _workers.BeginUpdate();
            _workers.Items.Clear();
            _workerIds.Clear();
            foreach (Worker worker in _game.WorkersOf(_seat))
            {
                Trade at = worker.Trade == Worker.NoTrade ? null : _game.TradeById(worker.Trade);
                _workerIds.Add(worker.Id);
                _workers.Items.Add(string.Format("{0}{1} — {2}{3}",
                    worker.IsBot ? "⚙ " : "  ",
                    worker.Name,
                    at == null ? "без дела" : "дело «" + at.Name + "»",
                    worker.OnTable ? ", на столе " + worker.Where : ""));
            }
            if (workerPick >= 0 && workerPick < _workers.Items.Count) _workers.SelectedIndex = workerPick;
            _workers.EndUpdate();

            // Выбор в лавке держим: раньше он пропадал при каждой перерисовке,
            // и к нажатию кнопки покупать было уже нечего.
            int shopPick = _shop.SelectedIndex;
            _shop.BeginUpdate();
            _shop.Items.Clear();
            _shopGoods.Clear();
            foreach (Kind good in _game.GoodsFor(_seat))
            {
                _shopGoods.Add(good);
                Thing thing = Stuffs.Get(good);
                _shop.Items.Add(string.Format("{0}  ({1:0.##} × {2:0.##} × {3:0.##})",
                    thing, thing.Width, thing.Height, thing.Length));
            }
            if (_shop.Items.Count == 0)
                _shop.Items.Add("Пусто: поставь работника на своё дело.");
            if (shopPick >= 0 && shopPick < _shopGoods.Count) _shop.SelectedIndex = shopPick;
            _shop.EndUpdate();

            int kitPick = _kit.SelectedIndex;
            _kit.BeginUpdate();
            _kit.Items.Clear();
            _kitGoods.Clear();
            Card mineCard = _game.At(_seat);
            if (mineCard != null)
                foreach (Thing thing in Stuffs.All)
                {
                    int count = mineCard.Has(thing.Kind);
                    if (count == 0) continue;

                    _kitGoods.Add(thing.Kind);
                    _kit.Items.Add(thing.Name + " — " + count + " шт.");
                }
            if (kitPick >= 0 && kitPick < _kitGoods.Count) _kit.SelectedIndex = kitPick;
            _kit.EndUpdate();

            // Списки «кому» и «на дело» трогаем только когда они правда
            // изменились: иначе выбор в них сбрасывался бы на каждый ход.
            Refill(_handTo, Names(_game.Cards));
            if (_handTo.Items.Count > 0 && _handTo.SelectedIndex < 0)
                _handTo.SelectedIndex = _seat == 0 ? Math.Min(1, _handTo.Items.Count - 1) : 0;

            var mineTrades = new List<string>();
            foreach (Trade trade in _game.TradesOf(_seat)) mineTrades.Add(trade.Name);
            Refill(_assign, mineTrades);
            if (_assign.Items.Count > 0 && _assign.SelectedIndex < 0) _assign.SelectedIndex = 0;

            // В лобби подсказка своя: там разбирают дела, а не торгуют.
            if (!_game.Started)
            {
                _status.ForeColor = Skin.Amber;
                _status.Text = "Лобби: выбери дело и жми «ЗАНЯТЬ ДЕЛО» — " +
                               "кто первый, того и дело. Хозяин начинает партию.";
                return;
            }

            if (_status.Text.Length == 0 && mine != null)
                _status.Text = string.Format(
                    "Первые {0} дела даром, следующее — {1}. Работник — {2}. " +
                    "Бот — человечек, своя плита и столб на участке и {3}.",
                    Settings.StartTrades, Money.Format(_game.Settings.TradePrice),
                    Money.Format(_game.Settings.WorkerPrice),
                    Money.Format(Game.BotPrice));
        }
    }
}
