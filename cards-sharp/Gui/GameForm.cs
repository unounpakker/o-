using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Cards.Core;

namespace Cards.Gui
{
    /// <summary>
    /// Одно окно: карточки слева, кнопки справа, история снизу.
    ///
    /// Размер плашек карточек меняется ползунком сверху — от мелких, чтобы
    /// влезло много игроков, до крупных, чтобы читалось через стол.
    ///
    /// Ни одного правила здесь нет — всё считает Cards.Core.Game.
    /// </summary>
    public sealed class GameForm : Form
    {
        readonly ITable _table;
        readonly Timer _pump = new Timer();

        /// <summary>На что смотрим. У гостя это присланное состояние.</summary>
        Game _game => _table.View;

        int _seat;

        // ---- карточки ----
        readonly Panel _list = new Panel
        {
            AutoScroll = true,
            Dock = DockStyle.Fill,
            BackColor = Skin.Back,
        };
        readonly TrackBar _size = new TrackBar
        {
            Minimum = 56,
            Maximum = 220,
            Value = 92,
            TickFrequency = 20,
            Width = 220,
            Dock = DockStyle.Left,
        };
        readonly Label _sizeLabel = new Label
        {
            Dock = DockStyle.Left,
            Width = 130,
            ForeColor = Skin.Dim,
            TextAlign = ContentAlignment.MiddleLeft,
        };

        readonly List<Panel> _panels = new List<Panel>();
        readonly List<Label> _lines = new List<Label>();
        readonly List<PictureBox> _photos = new List<PictureBox>();
        readonly List<PictureBox> _chips = new List<PictureBox>();
        readonly List<int> _chipColours = new List<int>();   // что уже нарисовано
        Font _cardFont;

        // ---- действия ----
        readonly FlowLayoutPanel _actions = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Dock = DockStyle.Fill,
            BackColor = Skin.Panel,
            Padding = new Padding(10),
        };
        readonly List<FlowLayoutPanel> _rows = new List<FlowLayoutPanel>();
        readonly List<Label> _wrapping = new List<Label>();

        readonly Label _day = new Label { AutoSize = true, Font = Skin.Big, ForeColor = Skin.Ink };
        readonly Label _active = new Label { AutoSize = true, ForeColor = Skin.Ink };
        readonly Label _bizPrice = new Label { AutoSize = true, ForeColor = Skin.Dim };
        readonly Label _stock = new Label { AutoSize = true, ForeColor = Skin.Dim };
        readonly Label _promo = new Label { AutoSize = true, ForeColor = Skin.Amber };

        readonly NumericUpDown _amount = Spin(1, 1000000000, 100, 110);
        readonly ComboBox _target = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 140 };
        readonly NumericUpDown _bizCount = Spin(1, 100000, 1, 70);
        readonly NumericUpDown _bizSum = Spin(1, 1000000000, 100, 100);
        readonly NumericUpDown _domCount = Spin(1, 77, 1, 70);
        readonly ComboBox _promoPick = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
        readonly NumericUpDown _spotX = Spin(-20, 20, 0, 60);
        readonly NumericUpDown _spotZ = Spin(-20, 20, 0, 60);
        readonly ComboBox _yaw = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 70 };
        readonly ComboBox _pose = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            Width = 130,
            Margin = new Padding(0, 2, 8, 2),
        };

        Button _undo, _redo, _sell, _payCash;

        readonly TextBox _log = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(2, 6, 23),
            ForeColor = Skin.Dim,
            Font = Skin.Mono,
            BorderStyle = BorderStyle.None,
        };

        public GameForm(ITable table)
        {
            _table = table;
            _game.Logged += Write;          // свои записи, когда правила у нас
            _table.Note += Write;           // и всё, что пришло по сети
            _table.Changed += Redraw;

            // Гость и хозяин слушают сеть по таймеру: разбор в нити окна,
            // поэтому ходы не сталкиваются, а элементы можно трогать прямо.
            _pump.Interval = 50;
            _pump.Tick += (s, e) => _table.Pump();
            _pump.Start();

            Text = _table.Who;
            BackColor = Skin.Back;
            ForeColor = Skin.Ink;
            Font = Skin.Body;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1180, 720);
            MinimumSize = new Size(900, 560);

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 2,
                Padding = new Padding(10),
                BackColor = Skin.Back,
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 390));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 160));

            root.Controls.Add(BuildCardsArea(), 0, 0);
            root.Controls.Add(BuildActions(), 1, 0);

            var history = new GroupBox
            {
                Text = "История",
                ForeColor = Skin.Dim,
                Dock = DockStyle.Fill,
                Padding = new Padding(8),
            };
            history.Controls.Add(_log);
            root.Controls.Add(history, 0, 1);
            root.SetColumnSpan(history, 2);

            Controls.Add(root);

            // Лобби поверх всего: пока партия не началась, играть нечем —
            // сперва люди сходятся и разбирают дела.
            Controls.Add(BuildLobby());
            _lobby.BringToFront();

            _actions.SizeChanged += (s, e) => Fit();
            BuildCards();
            ApplyCardSize();
            Fit();

            // Хозяин сразу занимает свою карточку, иначе её выдадут гостю.
            // Гость своей не выбирает — её пришлёт хозяин.
            if (!_table.Bound) _table.Sit(_seat);

            Redraw();
        }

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
            Margin = new Padding(0, 2, 8, 2),
        };

        // -------------------------------------------------------- карточки

        Control BuildCardsArea()
        {
            var box = new GroupBox
            {
                Text = "Карточки — нажми, чтобы играть ею",
                ForeColor = Skin.Dim,
                Dock = DockStyle.Fill,
                Padding = new Padding(8),
            };

            var bar = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Skin.Back };
            _size.ValueChanged += (s, e) => ApplyCardSize();
            bar.Controls.Add(_size);
            bar.Controls.Add(_sizeLabel);

            var dayHolder = new Panel { Dock = DockStyle.Fill, BackColor = Skin.Back };
            _day.Location = new Point(8, 8);
            dayHolder.Controls.Add(_day);
            bar.Controls.Add(dayHolder);

            box.Controls.Add(_list);
            box.Controls.Add(bar);
            return box;
        }

        /// <summary>
        /// Собрать плашки карточек заново.
        ///
        /// Число карточек меняется: гость до первого письма хозяина видит
        /// пустой стол, а за столом с гостями карточки прибавляются на ходу.
        /// Раньше плашки строились один раз, и гость щёлкал по карточке,
        /// которой у хозяина нет.
        /// </summary>
        void BuildCards()
        {
            foreach (Control old in _list.Controls) old.Dispose();
            _list.Controls.Clear();
            _panels.Clear();
            _lines.Clear();
            _photos.Clear();
            _chips.Clear();
            _chipColours.Clear();

            var stack = new List<Control>();
            foreach (Card card in _game.Cards)
            {
                int seat = card.Seat;

                var panel = new Panel
                {
                    Dock = DockStyle.Top,
                    BackColor = Skin.Seat(seat),
                    Padding = new Padding(3),
                    Cursor = Cursors.Hand,
                };
                var inner = new Panel { Dock = DockStyle.Fill, BackColor = Skin.Panel };
                panel.Controls.Add(inner);

                var line = new Label
                {
                    Dock = DockStyle.Fill,
                    ForeColor = Skin.Ink,
                    Padding = new Padding(10, 4, 6, 4),
                };
                var photo = new PictureBox
                {
                    Dock = DockStyle.Left,
                    BackColor = Skin.Sunken,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    Cursor = Cursors.Hand,
                };
                // Первая марка — чип. Клик по нему перебирает цвет игрока,
                // который стоит в самой середине марки.
                var chip = new PictureBox
                {
                    Dock = DockStyle.Right,
                    SizeMode = PictureBoxSizeMode.Zoom,
                    BackColor = Skin.Panel,
                    Cursor = Cursors.Hand,
                };
                chip.Click += (s, e) =>
                {
                    Sit(seat);
                    Run(() => _table.Do(Core.Move.SetColour(seat, _game.At(seat).Colour + 1)));
                };

                inner.Controls.Add(line);      // Fill добавляем первым
                inner.Controls.Add(photo);     // Left — вторым, иначе перекроет
                inner.Controls.Add(chip);
                _chips.Add(chip);
                _chipColours.Add(-1);       // ещё не рисовали

                void Pick(object sender, EventArgs e) { Sit(seat); Redraw(); }
                panel.Click += Pick;
                inner.Click += Pick;
                line.Click += Pick;
                photo.Click += (s, e) => { Sit(seat); PickPhoto(); };

                _panels.Add(panel);
                _lines.Add(line);
                _photos.Add(photo);

                stack.Add(panel);
                stack.Add(new Panel { Dock = DockStyle.Top, Height = 6, BackColor = Skin.Back });
            }

            // Прибитые к верху встают в обратном порядке добавления.
            stack.Reverse();
            _list.Controls.AddRange(stack.ToArray());
        }

        /// <summary>Применить размер плашек с ползунка: высота, фото и шрифт.</summary>
        void ApplyCardSize()
        {
            int height = _size.Value;
            _sizeLabel.Text = "Размер карточек: " + height;

            // Шрифт тянем за высотой, но в разумных пределах, иначе на мелких
            // плашках текст не влезает, а на крупных выглядит потерянным.
            float points = Math.Min(15f, Math.Max(7f, height / 7.5f));
            Font old = _cardFont;
            _cardFont = new Font("Segoe UI", points);

            _list.SuspendLayout();
            for (int i = 0; i < _panels.Count; i++)
            {
                _panels[i].Height = height;
                _photos[i].Width = Math.Max(24, height - 10);
                _chips[i].Width = Math.Max(20, height - 22);
                _chipColours[i] = -1;       // размер сменился, марку перерисуем
                _lines[i].Font = _cardFont;
            }
            _list.ResumeLayout();

            old?.Dispose();
            Redraw();
        }

        TradeForm _tradeWindow;

        /// <summary>Окно дел, работников и лавки. Одно на игру: второй раз
        /// кнопка просто поднимает уже открытое.</summary>
        void OpenTrades()
        {
            if (_tradeWindow == null || _tradeWindow.IsDisposed)
            {
                _tradeWindow = new TradeForm(_table, _seat);
                _tradeWindow.Changed += Redraw;
                _tradeWindow.FormClosed += (s, e) => _tradeWindow = null;
                _tradeWindow.Show(this);
            }
            else
            {
                _tradeWindow.SetSeat(_seat);
                _tradeWindow.BringToFront();
            }
        }

        CourtForm _courtWindow;

        /// <summary>Окно суда. Тоже одно на игру.</summary>
        void OpenCourt()
        {
            if (_courtWindow == null || _courtWindow.IsDisposed)
            {
                _courtWindow = new CourtForm(_table, _seat);
                _courtWindow.Changed += Redraw;
                _courtWindow.FormClosed += (s, e) => _courtWindow = null;
                _courtWindow.Show(this);
            }
            else
            {
                _courtWindow.SetSeat(_seat);
                _courtWindow.BringToFront();
            }
        }

        /// <summary>Сохранить все карточки картинками и показать папку.</summary>
        void DrawCards()
        {
            try
            {
                string folder = CardArt.SaveAll(_game);
                Write("Карточки нарисованы: " + folder);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = folder,
                    UseShellExecute = true,
                });
            }
            catch (Exception error)
            {
                Write("не вышло нарисовать: " + error.Message);
            }
        }

        /// <summary>Запомнить игроков партии как аккаунты.</summary>
        void RememberPlayers()
        {
            try
            {
                foreach (Card card in _game.Cards) Accounts.Remember(Accounts.From(card));
                Write("Игроки запомнены: " + Accounts.Path);
            }
            catch (Exception error)
            {
                Write("не вышло запомнить: " + error.Message);
            }
        }

        void PickPhoto()
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Фото на карточку",
                Filter = "Картинки|*.png;*.jpg;*.jpeg;*.bmp|Все файлы|*.*",
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                byte[] bytes = System.IO.File.ReadAllBytes(dialog.FileName);
                Run(() => _game.SetPhoto(_seat, bytes));
            }
            catch (Exception error)
            {
                Write("не вышло прочитать файл: " + error.Message);
            }
        }

        // --------------------------------------------------------- действия

        Control BuildActions()
        {
            _actions.Controls.Add(_active);
            _actions.Controls.Add(Divider());

            _actions.Controls.Add(Caption("ДЕНЬГИ"));
            _actions.Controls.Add(Row(Tag("Сумма"), _amount, Tag("кому"), _target));
            _actions.Controls.Add(Row(
                Act("ПЕРЕВЕСТИ", Skin.Blue, () => _table.Do(Core.Move.Transfer(_seat, Target(), Amount()))),
                _payCash = Act("НАЛИЧКОЙ", Skin.Teal,
                    () => _table.Do(Core.Move.PayCash(_seat, Target(), Amount())))));
            _actions.Controls.Add(Row(
                Act("В НАЛИЧКУ", Skin.Amber, () => _table.Do(Core.Move.CashOut(_seat, Amount()))),
                Act("ДОБАВИТЬ", Skin.Green, () => _table.Do(Core.Move.AddMoney(_seat, Amount()))),
                Act("УБРАТЬ", Skin.Red, () => _table.Do(Core.Move.RemoveMoney(_seat, Amount())))));

            _actions.Controls.Add(Divider());
            _actions.Controls.Add(Caption("БИЗНЕСЫ"));
            _actions.Controls.Add(_bizPrice);
            _actions.Controls.Add(Row(Tag("шт"), _bizCount,
                Act("КУПИТЬ", Skin.Violet,
                    () => _table.Do(Core.Move.BuyBusiness(_seat, (int)_bizCount.Value))),
                _sell = Act("ПРОДАТЬ", Skin.Slate,
                    () => _table.Do(Core.Move.SellBusiness(_seat, (int)_bizCount.Value)))));
            _actions.Controls.Add(Row(Tag("на сумму"), _bizSum,
                Act("ЗАПЛАТИТЬ", Skin.Violet,
                    () => _table.Do(Core.Move.BuyBusinessForSum(_seat, (int)_bizSum.Value)))));

            _actions.Controls.Add(Divider());
            _actions.Controls.Add(Caption("БРУСКИ"));
            _actions.Controls.Add(_stock);
            _actions.Controls.Add(Row(Tag("шт"), _domCount,
                Act("КУПИТЬ У ПРОДАВЦА", Skin.Red,
                    () => _table.Do(Core.Move.BuyDominoes(_seat, (int)_domCount.Value)))));
            // Кучку пополняет её хозяин, и берёт он бруски у банка вдвое
            // дешевле — потому и продаёт их за полную цену.
            _actions.Controls.Add(Row(
                Act("ЗАКУПИТЬ В КУЧКУ", Skin.Amber,
                    () => _table.Do(Core.Move.BuyToStock(_seat, (int)_domCount.Value))),
                Act("СДАТЬ В КУЧКУ", Skin.Slate,
                    () => _table.Do(Core.Move.SellDominoes(_seat, (int)_domCount.Value)))));
            _actions.Controls.Add(Row(Tag("X"), _spotX, Tag("Z"), _spotZ, Tag("угол"), _yaw));
            _actions.Controls.Add(Row(Tag("как"), _pose));
            _actions.Controls.Add(Row(
                Act("ВЫЛОЖИТЬ", Skin.Green,
                    () => _table.Do(Core.Move.Place(_seat, Where(), Yaw(), Pose()))),
                Act("ЗАБРАТЬ", Skin.Slate, () => _table.Do(Core.Move.PickUp(_seat, Where())))));

            _actions.Controls.Add(Divider());
            _actions.Controls.Add(Caption("СВОЁ ДЕЛО И РАБОТНИКИ"));
            var tradeRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Margin = new Padding(0),
            };
            Button trades = Skin.Button("ДЕЛА, ЛЮДИ, ЛАВКА", Skin.Violet);
            trades.AutoSize = true;
            trades.Click += (s, e) => OpenTrades();
            tradeRow.Controls.Add(trades);

            Button court = Skin.Button("СУД", Skin.Amber);
            court.AutoSize = true;
            court.Click += (s, e) => OpenCourt();
            tradeRow.Controls.Add(court);
            _rows.Add(tradeRow);
            _actions.Controls.Add(tradeRow);

            _actions.Controls.Add(Divider());
            _actions.Controls.Add(Caption("АКЦИИ"));
            _actions.Controls.Add(_promo);
            _actions.Controls.Add(_promoPick);
            _actions.Controls.Add(Row(
                Only(Act("ПОСТАВИТЬ", Skin.Amber,
                    () => _table.Do(Core.Move.SetPromo(_seat, _promoPick.SelectedIndex)))),
                Only(Act("СЛУЧАЙНАЯ", Skin.Amber,
                    () => _table.Do(Core.Move.RollPromo(_seat))))));

            // Выгон — дело хозяина: кого выгонять, берём из того же списка
            // «Кому», что и переводы.
            _actions.Controls.Add(Divider());
            _actions.Controls.Add(Caption("ЗА СТОЛОМ"));
            _actions.Controls.Add(Row(
                Only(Act("ВЫГНАТЬ ИЗ ИГРЫ", Skin.Red,
                    () => _table.Do(Core.Move.Kick(_seat, Target())))),
                Only(Act("ВЕРНУТЬ ЗА СТОЛ", Skin.Slate,
                    () => _table.Do(Core.Move.Pardon(_seat, Target()))))));

            _actions.Controls.Add(Divider());
            _actions.Controls.Add(Caption("ВРЕМЯ И ФОТО"));
            _actions.Controls.Add(Row(
                Only(Act("СЛЕДУЮЩИЙ ДЕНЬ", Skin.Blue,
                    () => _table.Do(Core.Move.NextDay(_seat)))),
                Only(Act("СКИП ДО ВЫПЛАТЫ", Skin.Cyan,
                    () => _table.Do(Core.Move.SkipToPayday(_seat))))));

            var photoRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Margin = new Padding(0),
            };
            Button insert = Skin.Button("ВСТАВИТЬ ФОТО", Skin.Green);
            insert.AutoSize = true;
            insert.Click += (s, e) => PickPhoto();
            photoRow.Controls.Add(insert);
            photoRow.Controls.Add(Act("УБРАТЬ ФОТО", Skin.Slate, () => _game.SetPhoto(_seat, null)));
            _rows.Add(photoRow);
            _actions.Controls.Add(photoRow);

            _actions.Controls.Add(Caption("КАРТОЧКИ НА ПЕЧАТЬ"));
            var printRow = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Margin = new Padding(0),
            };
            Button draw = Skin.Button("НАРИСОВАТЬ КАРТОЧКИ", Skin.Teal);
            draw.AutoSize = true;
            draw.Click += (s, e) => DrawCards();
            printRow.Controls.Add(draw);

            Button remember = Skin.Button("ЗАПОМНИТЬ ИГРОКОВ", Skin.Slate);
            remember.AutoSize = true;
            remember.Click += (s, e) => RememberPlayers();
            printRow.Controls.Add(remember);
            _rows.Add(printRow);
            _actions.Controls.Add(printRow);

            _actions.Controls.Add(Divider());
            _actions.Controls.Add(Row(
                _undo = Act("ОТМЕНА", Skin.Slate, () => _table.Do(Core.Move.Undo(_seat))),
                _redo = Act("ОТМЕНА ОТМЕНЫ", Skin.Slate, () => _table.Do(Core.Move.Redo(_seat)))));

            foreach (Promo promo in Promos.All) _promoPick.Items.Add(promo.Name);
            _promoPick.SelectedIndex = 0;
            _promoPick.Margin = new Padding(0, 2, 0, 6);

            foreach (int angle in new[] { 0, 90, 180, 270 }) _yaw.Items.Add(angle);
            _yaw.SelectedIndex = 0;

            foreach (string name in Poses.Names) _pose.Items.Add(name);
            _pose.SelectedIndex = 0;

            _wrapping.Add(_active);
            _wrapping.Add(_bizPrice);
            _wrapping.Add(_stock);
            _wrapping.Add(_promo);

            return _actions;
        }

        /// <summary>Подогнать содержимое правой колонки под её ширину.
        ///
        /// Ширину берём от Width, а не от клиентской: клиентская скачет
        /// вместе с полосой прокрутки, и раскладка пересчитывала бы себя.</summary>
        void Fit()
        {
            int width = _actions.Width - _actions.Padding.Horizontal
                        - SystemInformation.VerticalScrollBarWidth - 4;
            if (width < 180) width = 180;

            foreach (Label label in _wrapping)
                if (label.MaximumSize.Width != width) label.MaximumSize = new Size(width, 0);

            foreach (Control control in _actions.Controls)
                if (control is Panel divider && divider.Height == 1 && divider.Width != width)
                    divider.Width = width;

            foreach (FlowLayoutPanel row in _rows)
                if (row.MaximumSize.Width != width) row.MaximumSize = new Size(width, 0);

            int pick = Math.Min(width, 330);
            if (_promoPick.Width != pick) _promoPick.Width = pick;
        }

        static Label Caption(string text) => new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = Skin.Dim,
            Font = Skin.Small,
            Margin = new Padding(0, 4, 0, 2),
        };

        static Label Tag(string text) => new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = Skin.Dim,
            Margin = new Padding(0, 8, 6, 0),
        };

        static Panel Divider() => new Panel
        {
            Height = 1,
            Width = 320,
            BackColor = Skin.Sunken,
            Margin = new Padding(0, 8, 0, 8),
        };

        Control Row(params Control[] items)
        {
            var row = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Margin = new Padding(0),
            };
            row.Controls.AddRange(items);
            _rows.Add(row);
            return row;
        }

        Button Act(string caption, Color color, Func<Result> move)
        {
            Button button = Skin.Button(caption, color);
            button.AutoSize = true;
            button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button.Click += (s, e) => Run(move);
            return button;
        }

        void Run(Func<Result> move)
        {
            Result result = move();
            if (!result.Ok) Write("не вышло: " + result.Message);
            Redraw();
        }

        /// <summary>
        /// Сесть за карточку.
        ///
        /// У гостя карточку выдаёт хозяин: щелчок — это просьба, а не решение.
        /// Пока он не ответил, играем прежней.
        /// </summary>
        void Sit(int seat)
        {
            _table.Sit(seat);
            // Стол мог и не пустить — например, за карточкой сидит гость.
            if (!_table.Bound) _seat = _table.Seat;
        }

        int Amount() => (int)_amount.Value;
        int Yaw() => _yaw.SelectedIndex >= 0 ? (int)_yaw.Items[_yaw.SelectedIndex] : 0;
        Pose Pose() => Poses.Wrap(_pose.SelectedIndex);
        Spot Where() => new Spot((double)_spotX.Value, (double)_spotZ.Value);

        int Target()
        {
            if (_target.SelectedIndex < 0) return -1;
            string name = (string)_target.Items[_target.SelectedIndex];
            foreach (Card card in _game.Cards)
                if (card.Name == name) return card.Seat;
            return -1;
        }

        // ------------------------------------------------------------ лобби

        Panel _lobby;
        ListBox _lobbyTrades;
        Label _lobbyWho;
        Button _begin;
        readonly List<int> _lobbyIds = new List<int>();

        /// <summary>
        /// Экран сбора: кто пришёл и кто какое дело взял.
        ///
        /// Дела разбирают наперегонки — кто первый нажал, того и дело.
        /// Партию начинает хозяин, и что не разобрали, раскладывается само.
        /// </summary>
        Control BuildLobby()
        {
            _lobby = new Panel { Dock = DockStyle.Fill, BackColor = Skin.Back };

            var head = new Label
            {
                Text = "ЛОББИ",
                Dock = DockStyle.Top,
                Height = 54,
                Font = Skin.Title,
                ForeColor = Skin.Ink,
                TextAlign = ContentAlignment.MiddleCenter,
            };

            _lobbyWho = new Label
            {
                Dock = DockStyle.Top,
                Height = 66,
                ForeColor = Skin.Dim,
                Padding = new Padding(24, 4, 24, 4),
            };

            var middle = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 8, 24, 8) };
            _lobbyTrades = new ListBox
            {
                Dock = DockStyle.Fill,
                BackColor = Skin.Sunken,
                ForeColor = Skin.Ink,
                BorderStyle = BorderStyle.FixedSingle,
                IntegralHeight = false,
                Font = Skin.Body,
            };
            middle.Controls.Add(_lobbyTrades);

            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 74,
                Padding = new Padding(24, 12, 24, 12),
                FlowDirection = FlowDirection.LeftToRight,
                BackColor = Skin.Back,
            };

            Button take = Skin.Button("ЗАНЯТЬ ДЕЛО", Skin.Green);
            take.Width = 220;
            take.Click += (s, e) => Run(LobbyClaim);

            Button drop = Skin.Button("ОТПУСТИТЬ", Skin.Slate);
            drop.Width = 160;
            drop.Click += (s, e) => Run(LobbyDrop);

            _begin = Skin.Button("НАЧАТЬ ПАРТИЮ", Skin.Amber);
            _begin.Width = 240;
            _begin.Click += (s, e) => Run(() => _table.Do(Core.Move.Begin(_seat)));

            buttons.Controls.Add(take);
            buttons.Controls.Add(drop);
            buttons.Controls.Add(_begin);

            _lobby.Controls.Add(middle);
            _lobby.Controls.Add(buttons);
            _lobby.Controls.Add(_lobbyWho);
            _lobby.Controls.Add(head);
            return _lobby;
        }

        Result LobbyClaim()
        {
            int index = _lobbyTrades.SelectedIndex;
            return index < 0 || index >= _lobbyIds.Count
                ? Result.Fail("Сначала выбери дело.")
                : _table.Do(Core.Move.ClaimTrade(_seat, _lobbyIds[index]));
        }

        Result LobbyDrop()
        {
            int index = _lobbyTrades.SelectedIndex;
            return index < 0 || index >= _lobbyIds.Count
                ? Result.Fail("Сначала выбери дело.")
                : _table.Do(Core.Move.DropTrade(_seat, _lobbyIds[index]));
        }

        void RedrawLobby()
        {
            bool waiting = !_game.Started;
            if (_lobby.Visible != waiting)
            {
                _lobby.Visible = waiting;
                if (waiting) _lobby.BringToFront();
            }
            if (!waiting) return;

            Card mine = _game.At(_seat);
            _lobbyWho.Text = string.Format(
                "Играешь карточкой: {0}.  За столом карточек: {1}.\n" +
                "Дела разбирают наперегонки — кто первый нажал, того и дело.\n" +
                "{2}",
                mine == null ? "ещё никакой" : mine.Name, _game.Cards.Count,
                _table.Mine ? "Партию начинаешь ты." : "Партию начнёт хозяин — жди.");

            _begin.Enabled = _table.Mine;

            int pick = _lobbyTrades.SelectedIndex;
            _lobbyTrades.BeginUpdate();
            _lobbyTrades.Items.Clear();
            _lobbyIds.Clear();

            foreach (Trade trade in _game.Trades)
            {
                Card owner = _game.At(trade.Owner);
                _lobbyIds.Add(trade.Id);
                _lobbyTrades.Items.Add(string.Format("{0}{1} — {2}   ({3})",
                    trade.Owner == _seat ? "★ " : "   ",
                    trade.Name,
                    owner == null ? "СВОБОДНО" : owner.Name,
                    trade.Text));
            }
            if (pick >= 0 && pick < _lobbyIds.Count) _lobbyTrades.SelectedIndex = pick;
            _lobbyTrades.EndUpdate();
        }

        // -------------------------------------------------------- отрисовка

        void Write(string line)
        {
            _log.AppendText(line + Environment.NewLine);
            _log.SelectionStart = _log.TextLength;
            _log.ScrollToCaret();
        }

        void Redraw()
        {
            // Гостю карточку выдаёт хозяин: своё решение здесь не в счёт,
            // играем той, что закреплена за нами.
            if (_table.Bound && _table.Seat >= 0) _seat = _table.Seat;
            Text = _table.Who + (_game.Started ? "" : " — лобби");
            RedrawLobby();

            // Карточек стало больше или меньше — пересобираем плашки.
            if (_panels.Count != _game.Cards.Count)
            {
                BuildCards();
                ApplyCardSize();
            }
            if (_seat >= _game.Cards.Count) _seat = Math.Max(0, _game.Cards.Count - 1);

            // Окно дел живёт своей жизнью, но состояние у нас общее —
            // деньги там меняются и здесь, поэтому обновляем заодно.
            if (_tradeWindow != null && !_tradeWindow.IsDisposed)
            {
                _tradeWindow.SetSeat(_seat);
            }
            if (_courtWindow != null && !_courtWindow.IsDisposed)
            {
                _courtWindow.SetSeat(_seat);
            }

            Settings settings = _game.Settings;
            int left = settings.DaysLeft(_game.Day);
            _day.Text = string.Format("ДЕНЬ {0}   {1}", _game.Day,
                left > 1 ? "(выплата через " + left + " дн.)" : "(выплата завтра)");

            Card mine = _game.At(_seat);
            _active.Text = mine == null ? "Карточка не выбрана" :
                string.Format("Играем: {0} — {1}\nналичка {2} · брусков {3} · бизнесов {4}\nчип {5} · № {6}",
                    mine.Name, Money.Format(mine.Balance), Money.Format(mine.Cash),
                    mine.Dominoes, mine.Businesses, mine.Chip, mine.SerialText);

            if (mine != null)
            {
                int factor = Pricing.Multiplier(_game.IncomeOf(mine));
                _bizPrice.Text = string.Format("Следующий бизнес: {0}{1}\nПродажа всегда по {2}",
                    Money.Format(_game.PriceFor(mine)),
                    factor > 1 ? "  (×" + factor + " — доход дорос до " +
                                 Money.Format(Pricing.TierStart(factor)) + ")" : "",
                    Money.Format(settings.SellPrice));
                _sell.Enabled = mine.Businesses > 0;
                _payCash.Enabled = mine.Cash > 0;
            }

            _stock.Text = string.Format("Кучка «{0}»: {1} шт. по {2}   (на руках у него — свои {3})",
                _game.Seller.Name, _game.Stock, Money.Format(_game.DominoPrice()),
                _game.Seller.Dominoes);

            Promo promo = Promos.Get(_game.PromoIndex);
            _promo.Text = _game.PromoIndex == Promos.None
                ? "Акции нет."
                : string.Format("Идёт «{0}» — {1}. Кончится со сменой дня.", promo.Name, promo.Text);

            string wanted = _target.SelectedIndex >= 0 ? (string)_target.Items[_target.SelectedIndex] : null;
            _target.BeginUpdate();
            _target.Items.Clear();
            foreach (Card card in _game.Cards)
                if (card.Seat != _seat) _target.Items.Add(card.Name);
            if (_target.Items.Count > 0)
            {
                int index = wanted != null ? _target.Items.IndexOf(wanted) : -1;
                _target.SelectedIndex = index >= 0 ? index : 0;
            }
            _target.EndUpdate();

            bool roomy = _size.Value >= 92;      // на мелких плашках строки не влезают
            for (int i = 0; i < _panels.Count && i < _game.Cards.Count; i++)
            {
                Card card = _game.Cards[i];
                bool active = card.Seat == _seat;
                bool seller = card.Seat == settings.Seller;

                // Выгнанного видно сразу: плашка гаснет, а рядом с именем
                // стоит, что за столом его больше нет.
                _panels[i].BackColor = card.Kicked ? Skin.Slate
                                     : active ? Skin.Ink : Skin.Seat(card.Seat);
                _lines[i].Text = roomy
                    ? string.Format("{0}{1}{2}\n{3}\nналичка {4} · брусков {5} · бизнесов {6} на {7} за выплату\nчип {8} · № {9}",
                        card.Name + (card.Kicked ? "  (выгнан)" : ""),
                        seller ? "  ★ продавец" : "", active ? "   ← играем ею" : "",
                        Money.Format(card.Balance), Money.Format(card.Cash),
                        card.Dominoes, card.Businesses, Money.Format(_game.IncomeOf(card)),
                        card.Chip, card.SerialText)
                    : string.Format("{0}{1}{2} — {3}",
                        card.Name + (card.Kicked ? " (выгнан)" : ""),
                        seller ? " ★" : "", active ? " ←" : "",
                        Money.Format(card.Balance));

                Photos.Show(_photos[i], card.Photo);

                // Марка перерисовывается только когда сменился цвет — иначе
                // на каждый ход пересоздавалась бы картинка.
                if (_chipColours[i] != card.Colour || _chips[i].Image == null)
                {
                    Image old = _chips[i].Image;
                    _chips[i].Image = ChipView.Draw(card.Colour,
                        Math.Max(24, _size.Value - 22), 2);
                    old?.Dispose();
                    _chipColours[i] = card.Colour;
                }
            }

            // Время, общие акции и отмена — дело хозяина партии. Гостю их
            // гасим, чтобы он не жал впустую и не собирал отказы.
            bool host = _table.Mine;
            _undo.Enabled = host && _game.CanUndo;
            _redo.Enabled = host && _game.CanRedo;
            _undo.Text = _game.CanUndo ? "ОТМЕНА (" + _game.UndoDepth + ")" : "ОТМЕНА";
            _redo.Text = _game.CanRedo ? "ОТМЕНА ОТМЕНЫ (" + _game.RedoDepth + ")" : "ОТМЕНА ОТМЕНЫ";

            foreach (Button button in _hostOnly) button.Enabled = host;
        }

        /// <summary>Кнопки, которые жмёт только хозяин партии.</summary>
        readonly List<Button> _hostOnly = new List<Button>();

        Button Only(Button button)
        {
            _hostOnly.Add(button);
            return button;
        }
    }

    /// <summary>Показ байтов фотографии в рамке.</summary>
    public static class Photos
    {
        public static void Show(PictureBox box, byte[] bytes)
        {
            Image old = box.Image;
            if (bytes == null || bytes.Length == 0)
            {
                box.Image = null;
            }
            else
            {
                try
                {
                    using var stream = new System.IO.MemoryStream(bytes);
                    box.Image = Image.FromStream(stream);
                }
                catch { box.Image = null; }
            }
            old?.Dispose();
        }
    }
}
