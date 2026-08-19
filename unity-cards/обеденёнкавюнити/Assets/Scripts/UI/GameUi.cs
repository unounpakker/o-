using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Cards.Core;
using Cards.ChipTools;
using Cards.Net;
using Cards.World;

namespace Cards.UI
{
    /// <summary>
    /// Весь интерфейс игры, собранный кодом. В сцене достаточно пустого
    /// объекта с этим скриптом — панели, кнопки и поля появятся сами.
    ///
    /// Три экрана: лобби -> создание (у хоста) -> игра.
    /// </summary>
    public class GameUi : MonoBehaviour
    {
        /// <summary>Стол: правила, сеть и ходы. Netcode больше нет.</summary>
        Net.Table Desk => Net.Table.Instance;
        DominoPlacer _placer;
        ChipScanner _scanner;

        RectTransform _lobbyPanel, _creationPanel, _gamePanel, _scanPanel;

        // лобби
        InputField _address;
        Text _lobbyHint;

        // создание
        InputField _players, _balance, _bizPrice, _bizIncome, _bizPeriod;
        InputField _domStart, _domPrice, _daySeconds;
        InputField _plotPrice, _workerPrice, _tradeOpenPrice, _port, _tableName;
        Toggle _openToNet;
        Picker _seller;
        Text _stockHint, _creationProblem;
        RectTransform _namesColumn;
        readonly List<InputField> _names = new List<InputField>();
        readonly List<InputField> _serials = new List<InputField>();
        List<Account> _accounts = new List<Account>();
        readonly List<Picker> _tradeOwners = new List<Picker>();
        Picker _plotSeller;
        int _sellerSeat, _plotSellerSeat;

        // игра
        Text _dayLabel, _timerLabel, _promoLabel, _stockLabel, _activeLabel, _log;
        InputField _amount, _bizCount, _bizSum, _domCount;
        Picker _target, _promoPick;
        RectTransform _cardsColumn;
        readonly List<Button> _cardButtons = new List<Button>();
        readonly List<Image> _cardPhotos = new List<Image>();
        Button _pauseButton;
        Text _photoHint;
        int _seat = -1;
        int _shownCards = -1;
        string _history = "";

        // дела, работники и лавка банка
        RectTransform _tradeBlock;
        Picker _tradePick, _workerPick, _goodPick, _kindPick, _assignPick, _kitPick;
        InputField _tradePrice, _tradeDiscount, _tradeName, _workerName, _things;
        InputField _suitWhy;

        /// <summary>Как зовут того, кто играет здесь. Спрашивается до игры.</summary>
        InputField _myName;

        /// <summary>Имя игрока, как он его ввёл. Пусто — «Игрок».</summary>
        string MyName
        {
            get
            {
                string name = _myName == null ? "" : _myName.text.Trim();
                return name.Length > 0 ? name : "Игрок";
            }
        }

        /// <summary>Показывать ли разобранные иски. Обычно они только мешают.</summary>
        bool _closedSuits;
        Text _tradeHint, _printHint;
        InputField _chat;
        readonly List<int> _tradeIds = new List<int>();
        readonly List<int> _workerIds = new List<int>();
        readonly List<int> _suitIds = new List<int>();
        readonly List<Kind> _goodIds = new List<Kind>();
        readonly List<Kind> _kitIds = new List<Kind>();
        int _tradesSeen = -1;

        // суд
        RectTransform _courtBlock;
        Picker _suitPick, _suitAgainst, _suitPayer, _suitGetter;
        InputField _suitAmount, _suitStory, _suitWords, _suitAward;
        Text _courtHint, _suitStoryLabel;
        bool _courtOpen = true;
        int _suitsSeen = -1;

        // что можно прятать и чем крутить вид
        RectTransform _historyPanel, _dominoBlock;
        Picker _plotPick;
        readonly List<Vector2Int> _plotCells = new List<Vector2Int>();
        int _plotsShown = -1;
        Text _plotLabel;
        Button _modeButton, _standButton, _beginButton;
        RectTransform _historyShow;
        TableFloor _table;
        readonly List<Plot> _plotsSeen = new List<Plot>();

        // оплата камерой
        Text _scanHint, _scanFrom, _scanTo;
        InputField _scanAmount;
        Card _scanPayer, _scanPayee;

        void Start()
        {
            if (Net.Table.Instance == null) new GameObject("Стол").AddComponent<Net.Table>();
            _placer = FindFirstObjectByType<DominoPlacer>();
            _scanner = FindFirstObjectByType<ChipScanner>();

            Canvas canvas = UiKit.CreateCanvas("Интерфейс");
            canvas.transform.SetParent(transform, false);

            // Первым делом — окошко ошибок: если сборка интерфейса ниже
            // сломается, оно уже будет на месте и скажет, где именно.
            BuildAlert(canvas.transform);
            Application.logMessageReceived += OnUnityLog;

            // Мостик набора: при новой системе ввода старое поле UGUI может
            // не получать букв, и в него ничего не пишется.
            if (FindFirstObjectByType<TypeBridge>() == null) gameObject.AddComponent<TypeBridge>();

            BuildLobby(canvas.transform);
            BuildCreation(canvas.transform);
            BuildGame(canvas.transform);
            BuildScan(canvas.transform);

            HookTable();
            if (_scanner != null) _scanner.ColourRecognized += OnChip;
            CardPhotos.Changed += OnPhotoChanged;

            Show(_lobbyPanel);
        }

        void OnDestroy()
        {
            if (_hookedTo != null)
            {
                _hookedTo.Logged -= OnLogged;
                _hookedTo.Changed -= OnChanged;
                _hookedTo = null;
            }
            if (_scanner != null) _scanner.ColourRecognized -= OnChip;
            CardPhotos.Changed -= OnPhotoChanged;
            Application.logMessageReceived -= OnUnityLog;
        }

        // ------------------------------------------------------------- лобби

        void BuildLobby(Transform parent)
        {
            _lobbyPanel = UiKit.Column(parent, "Лобби", UiKit.Panel, 24, 8);
            if (UiKit.Phone)
                UiKit.Dock(_lobbyPanel, new Vector2(0, 0), new Vector2(1, 1),
                           new Vector2(8, 8), new Vector2(-8, -8));
            else
                UiKit.Dock(_lobbyPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                           new Vector2(-300, -260), new Vector2(300, 260));

            UiKit.Label(_lobbyPanel, "КАРТОЧКИ", 34, UiKit.Ink, TextAnchor.MiddleCenter);
            UiKit.Label(_lobbyPanel, "Хозяин держит партию, остальные садятся к нему.",
                        12, UiKit.Dim, TextAnchor.MiddleCenter);

            // Имя спрашиваем сразу: под ним человека видят и за столом, и в
            // ленте, и в списке карточек. Раньше гость входил «Гостем», а имя
            // приходилось искать в чужих настройках.
            RectTransform nameRow = UiKit.Row(_lobbyPanel);
            UiKit.Label(nameRow, "КАК ТЕБЯ ЗВАТЬ", 16, UiKit.Dim);
            _myName = UiKit.Field(nameRow, System.Environment.UserName, 240, numeric: false);

            UiKit.Button(_lobbyPanel, "СОЗДАТЬ ИГРУ (я хозяин)", UiKit.Green,
                         () => Show(_creationPanel));

            // Столы в сети называются именами — адрес знать не нужно.
            UiKit.Label(_lobbyPanel, "СТОЛЫ В СЕТИ", 15, UiKit.Dim);
            _tables = UiKit.Dropdown(_lobbyPanel, 420);
            _tables.AddOptions(new List<string> { "— нажми «НАЙТИ СТОЛЫ» —" });

            RectTransform row = UiKit.Row(_lobbyPanel);
            UiKit.Button(row, "НАЙТИ СТОЛЫ", UiKit.Teal, FindTables);
            UiKit.Button(row, "СЕСТЬ ЗА СТОЛ", UiKit.Blue, SitAtFound);

            row = UiKit.Row(_lobbyPanel);
            UiKit.Label(row, "или имя стола / адрес", 15, UiKit.Dim);
            _address = UiKit.Field(row, "127.0.0.1", 160, numeric: false);

            UiKit.Button(_lobbyPanel, "ПОДКЛЮЧИТЬСЯ", UiKit.Slate, JoinGame);

            _lobbyHint = UiKit.Label(_lobbyPanel,
                "Твои адреса: " + Addresses(), 15, UiKit.Dim,
                TextAnchor.MiddleCenter);
        }

        /// <summary>
        /// Подключиться к столу.
        ///
        /// В строке можно написать имя стола, а не адрес: сеть спрашивается
        /// первой, и если такое имя отзывается — идём туда. Не отозвалось —
        /// считаем написанное адресом, как раньше.
        /// </summary>
        void JoinGame()
        {
            string name = MyName;

            string where = _address.text.Trim();
            int port = Wire.Port;

            Sign.Found? table = Search.ByName(where);
            if (table != null)
            {
                where = table.Value.Address;
                port = table.Value.Port;
            }

            if (Desk.Join(where, port, name, out string problem))
            {
                Show(_gamePanel);
                return;
            }
            _lobbyHint.text = "Не вышло подключиться: " + problem;
        }

        /// <summary>Найти столы в сети и показать их именами.</summary>
        void FindTables()
        {
            _found.Clear();
            var lines = new List<string>();
            foreach (Sign.Found table in Search.Look())
            {
                _found.Add(table);
                lines.Add(table.Name + "  —  карточек " + table.Players +
                          ", в игре " + table.Guests);
            }

            if (_found.Count == 0)
            {
                _lobbyHint.text = "Столов в сети не видно. Впиши адрес хозяина сам.";
                _tables.ClearOptions();
                _tables.AddOptions(new List<string> { "— пусто —" });
                return;
            }

            _tables.ClearOptions();
            _tables.AddOptions(lines);
            _lobbyHint.text = "Нашлось столов: " + _found.Count +
                              ". Выбери и жми «СЕСТЬ ЗА СТОЛ».";
        }

        /// <summary>Сесть за выбранный найденный стол.</summary>
        void SitAtFound()
        {
            int pick = _tables.value;
            if (pick < 0 || pick >= _found.Count)
            {
                _lobbyHint.text = "Сперва найди столы.";
                return;
            }

            string name = MyName;

            Sign.Found table = _found[pick];
            if (Desk.Join(table.Address, table.Port, name, out string problem))
            {
                Show(_gamePanel);
                return;
            }
            _lobbyHint.text = "Не вышло подключиться: " + problem;
        }

        readonly List<Sign.Found> _found = new List<Sign.Found>();
        Picker _tables;

        // ---------------------------------------------------------- создание

        void BuildCreation(Transform parent)
        {
            // Аккаунты живут дольше партии — читаем их до сборки строк.
            _accounts = SafeAccounts();

            // Настроек прибавилось — экран создания тоже прокручивается.
            RectTransform sheet = UiKit.ScrollColumn(parent, "Создание", UiKit.Panel,
                                                     out _creationPanel, 18, 6);
            if (UiKit.Phone)
                UiKit.Dock(_creationPanel, new Vector2(0, 0), new Vector2(1, 1),
                           new Vector2(8, 8), new Vector2(-8, -8));
            else
                UiKit.Dock(_creationPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                           new Vector2(-380, -350), new Vector2(380, 350));

            UiKit.Label(sheet, "СОЗДАНИЕ ИГРЫ", 26, UiKit.Ink, TextAnchor.MiddleCenter);

            Settings preset = Settings.Default;
            RectTransform row = UiKit.Row(sheet);
            UiKit.Label(row, "Игроков", 16, UiKit.Dim);
            _players = UiKit.Field(row, "3", 70);
            _players.onEndEdit.AddListener(_ => RebuildNames());
            UiKit.Label(row, "Стартовый баланс", 16, UiKit.Dim);
            _balance = UiKit.Field(row, preset.StartBalance.ToString(), 80);

            row = UiKit.Row(sheet);
            UiKit.Label(row, "Цена бизнеса", 16, UiKit.Dim);
            _bizPrice = UiKit.Field(row, preset.BusinessPrice.ToString(), 70);
            UiKit.Label(row, "Доход", 16, UiKit.Dim);
            _bizIncome = UiKit.Field(row, preset.BusinessIncome.ToString(), 70);
            UiKit.Label(row, "Платит раз в", 16, UiKit.Dim);
            _bizPeriod = UiKit.Field(row, preset.BusinessPeriod.ToString(), 60);

            row = UiKit.Row(sheet);
            UiKit.Label(row, "Брусков на руки", 16, UiKit.Dim);
            _domStart = UiKit.Field(row, preset.DominoStart.ToString(), 60);
            _domStart.onValueChanged.AddListener(_ => UpdateStockHint());
            UiKit.Label(row, "Цена", 16, UiKit.Dim);
            _domPrice = UiKit.Field(row, preset.DominoPrice.ToString(), 60);
            UiKit.Label(row, "День, сек", 16, UiKit.Dim);
            _daySeconds = UiKit.Field(row, preset.DaySeconds.ToString(), 60);

            row = UiKit.Row(sheet);
            UiKit.Label(row, "Продавец брусков", 16, UiKit.Dim);
            _seller = UiKit.Dropdown(row, 150);
            _seller.Changed += value => _sellerSeat = value;
            UiKit.Label(row, "участков", 16, UiKit.Dim);
            _plotSeller = UiKit.Dropdown(row, 150);
            _plotSeller.Changed += value => _plotSellerSeat = value;

            row = UiKit.Row(sheet);
            UiKit.Label(row, "Цена участка", 16, UiKit.Dim);
            _plotPrice = UiKit.Field(row, preset.PlotPrice.ToString(), 70);
            UiKit.Label(row, "Наём работника", 16, UiKit.Dim);
            _workerPrice = UiKit.Field(row, preset.WorkerPrice.ToString(), 70);
            UiKit.Label(row, "Своё дело", 16, UiKit.Dim);
            _tradeOpenPrice = UiKit.Field(row, preset.TradePrice.ToString(), 70);

            // Сеть: пускать ли гостей и на какой порт. С гостями можно начать
            // и одному — карточка для каждого пришедшего заведётся сама.
            row = UiKit.Row(sheet);
            _openToNet = UiKit.Toggle(row, "пустить гостей по сети", true);
            _openToNet.onValueChanged.AddListener(_ => RebuildNames());
            UiKit.Label(row, "порт", 16, UiKit.Dim);
            _port = UiKit.Field(row, Wire.Port.ToString(), 80);

            // Имя стола: по нему гости и находят игру, адрес им не нужен.
            row = UiKit.Row(sheet);
            UiKit.Label(row, "Имя стола", 16, UiKit.Dim);
            _tableName = UiKit.Field(row, SystemInfo.deviceName, 240, numeric: false);

            _stockHint = UiKit.Label(sheet, "", 15, UiKit.Dim);

            // Обязательные дела: кто какое берёт. Без суда и банкиров партия
            // не играется, поэтому они раздаются здесь, а не покупаются потом.
            UiKit.Label(sheet, "ОБЯЗАТЕЛЬНЫЕ ДЕЛА — кто ведёт", 16, UiKit.Dim);
            _tradeOwners.Clear();
            for (int kind = 0; kind < TradeKinds.Mandatory; kind++)
            {
                row = UiKit.Row(sheet);
                UiKit.Label(row, TradeKinds.Name(kind), 15, UiKit.Dim);
                _tradeOwners.Add(UiKit.Dropdown(row, 170));
            }
            UiKit.Label(sheet,
                "Эти дела бесплатных мест не занимают: своё дело всё равно " +
                "откроется даром — их два на карточку.", 13, UiKit.Dim);

            UiKit.Label(sheet, "Названия карточек и их чипы", 16, UiKit.Dim);
            _namesColumn = UiKit.Column(sheet, "Имена", Color.clear, 0, 4);
            var fitter = _namesColumn.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _creationProblem = UiKit.Label(sheet, "", 16, UiKit.Red);

            row = UiKit.Row(sheet);
            UiKit.Button(row, "Назад", UiKit.Slate, () => Show(_lobbyPanel));
            UiKit.Button(row, "НАЧАТЬ ИГРУ", UiKit.Green, HostGame);

            RebuildNames();
        }

        void RebuildNames()
        {
            // С гостями хватит одной карточки: остальные приедут по сети.
            int least = _openToNet != null && _openToNet.isOn ? 1 : 2;
            int count = Mathf.Clamp(Read(_players, 3), least, 10);
            _players.SetTextWithoutNotify(count.ToString());

            var kept = new List<string>();
            foreach (InputField field in _names) kept.Add(field.text);
            var keptSerials = new List<string>();
            foreach (InputField field in _serials) keptSerials.Add(field.text);

            foreach (Transform child in _namesColumn) Destroy(child.gameObject);
            _names.Clear();
            _serials.Clear();

            for (int seat = 0; seat < count; seat++)
            {
                RectTransform row = UiKit.Row(_namesColumn, 8, 48);

                RectTransform chipBox = UiKit.Box(row, "Чип", Color.white);
                var chipElement = chipBox.gameObject.AddComponent<LayoutElement>();
                chipElement.preferredWidth = 46;
                chipElement.minWidth = 46;
                chipBox.GetComponent<Image>().sprite = MarkTexture.BuildSprite(seat, 96, 3);

                UiKit.Label(row, $"{seat}", 15, UiKit.Dim);
                // Первая карточка — своя: имя человек уже назвал на входе.
                string name = seat < kept.Count && !string.IsNullOrWhiteSpace(kept[seat])
                    ? kept[seat]
                    : seat == 0 ? MyName : $"Игрок {seat + 1}";
                InputField field = UiKit.Field(row, name, 150, numeric: false);
                field.onValueChanged.AddListener(_ => RefreshSellerOptions());
                _names.Add(field);

                // Серийный номер можно набрать свой. Пусто — игра выдаст сама.
                UiKit.Label(row, "№", 15, UiKit.Dim);
                string serial = seat < keptSerials.Count ? keptSerials[seat] : "";
                _serials.Add(UiKit.Field(row, serial, 160));

                // Запомненные игроки: выбрал — подставились имя и номер.
                if (_accounts.Count > 0)
                {
                    // Список аккаунтов пошире: в строку он не помещался
                    // и обрезал имена.
                    Picker pick = UiKit.Dropdown(row, 190);
                    var options = new List<string> { "— аккаунт —" };
                    foreach (Account account in _accounts) options.Add(account.Name);
                    pick.AddOptions(options);

                    int at = seat;
                    pick.Changed += value =>
                    {
                        if (value <= 0 || value > _accounts.Count) return;
                        Account account = _accounts[value - 1];
                        _names[at].text = account.Name;
                        _serials[at].text = account.SerialText;
                    };
                }
            }
            RefreshSellerOptions();
        }

        /// <summary>Набранные вручную номера. Пустые оставляем пустыми —
        /// ядро выдаст такие само.</summary>
        List<string> Serials()
        {
            var picked = new List<string>();
            foreach (InputField field in _serials)
                picked.Add(field.text == null ? "" : field.text.Trim());
            return picked;
        }

        List<string> Names()
        {
            var names = new List<string>();
            for (int i = 0; i < _names.Count; i++)
                names.Add(string.IsNullOrWhiteSpace(_names[i].text)
                    ? $"Игрок {i + 1}"
                    : _names[i].text.Trim());
            return names;
        }

        void RefreshSellerOptions()
        {
            List<string> names = Names();
            if (_sellerSeat >= names.Count) _sellerSeat = 0;
            _seller.ClearOptions();
            _seller.AddOptions(names);
            _seller.SetValueWithoutNotify(_sellerSeat);

            if (_plotSellerSeat >= names.Count) _plotSellerSeat = 0;
            _plotSeller.ClearOptions();
            _plotSeller.AddOptions(names);
            _plotSeller.SetValueWithoutNotify(_plotSellerSeat);

            // Обязательные дела: по умолчанию так же, как их раскладывает ядро,
            // но хозяин каждого дела здесь меняется вручную.
            int[] spread = TradeDeal.Spread(new Settings
            {
                Seller = _sellerSeat,
                PlotSeller = _plotSellerSeat,
            }, names.Count);

            for (int kind = 0; kind < _tradeOwners.Count; kind++)
            {
                Picker pick = _tradeOwners[kind];
                int was = pick.Options.Count == names.Count ? pick.value : spread[kind];
                pick.ClearOptions();
                pick.AddOptions(names);
                pick.SetValueWithoutNotify(Mathf.Clamp(was, 0, names.Count - 1));
                pick.RefreshShownValue();
            }

            UpdateStockHint();
        }

        void UpdateStockHint()
        {
            int start = Read(_domStart, 10);
            int left = Settings.DominoTotal - start * Mathf.Max(1, _names.Count);
            if (left < 0)
            {
                _stockHint.color = UiKit.Red;
                _stockHint.text = $"Всего {Settings.DominoTotal} брусков — " +
                                  $"на {_names.Count} игроков по {start} не хватает {-left} шт.";
            }
            else
            {
                _stockHint.color = UiKit.Dim;
                _stockHint.text = $"Всего {Settings.DominoTotal} брусков: " +
                                  $"по {start} на руки, {left} остаётся продавцу.";
            }
        }

        void HostGame()
        {
            var settings = new Settings
            {
                StartBalance = Read(_balance, 1500),
                BusinessPrice = Read(_bizPrice, 20),
                BusinessIncome = Read(_bizIncome, 5),
                BusinessPeriod = Read(_bizPeriod, 1),
                DominoStart = Read(_domStart, 10),
                DominoPrice = Read(_domPrice, 5),
                DaySeconds = Read(_daySeconds, 60),
                Seller = _sellerSeat,
                PlotSeller = _plotSellerSeat,
                // Раньше цена участка сюда не попадала и он уходил даром.
                PlotPrice = Read(_plotPrice, 50),
                WorkerPrice = Read(_workerPrice, 30),
                TradePrice = Read(_tradeOpenPrice, 100),
            };

            List<string> names = Names();
            if (new HashSet<string>(names).Count != names.Count)
            {
                _creationProblem.text = "Названия карточек не должны повторяться.";
                return;
            }
            string problem = settings.Validate(names.Count);
            if (problem != null) { _creationProblem.text = problem; return; }

            var owners = new List<int>();
            foreach (Picker pick in _tradeOwners) owners.Add(pick.value);

            if (!Desk.Open(settings, names, Serials(), owners,
                          open: _openToNet.isOn, port: Read(_port, Wire.Port),
                          problem: out string trouble, tableName: _tableName.text))
            {
                _creationProblem.text = trouble;
                return;
            }
            _creationProblem.text = "";
            Show(_gamePanel);
        }

        // -------------------------------------------------------------- игра

        // ------------------------------------------------------------ вкладки

        RectTransform _pageMoney, _pageBuild, _pageWork, _pageCourt, _pageTable;
        readonly List<Button> _tabButtons = new List<Button>();
        int _tab;

        /// <summary>Кнопка вкладки. Нажали — эта страница видна, прочие нет.</summary>
        void AddTab(Transform row, string caption, Color colour, int index)
        {
            Button button = UiKit.Button(row, caption, colour, () => ShowTab(index), 13);
            var element = button.gameObject.GetComponent<LayoutElement>();
            if (element == null) element = button.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = 66;
            element.minWidth = 52;
            _tabButtons.Add(button);
        }

        /// <summary>Показать одну страницу. Выбранная вкладка горит ярче.</summary>
        void ShowTab(int index)
        {
            _tab = index;
            RectTransform[] pages = { _pageMoney, _pageBuild, _pageWork, _pageCourt, _pageTable };
            for (int i = 0; i < pages.Length; i++)
                if (pages[i] != null) pages[i].gameObject.SetActive(i == index);

            for (int i = 0; i < _tabButtons.Count; i++)
            {
                Image back = _tabButtons[i].GetComponent<Image>();
                if (back == null) continue;

                Color colour = back.color;
                colour.a = i == index ? 1f : 0.45f;
                back.color = colour;
            }
        }

        void BuildGame(Transform parent)
        {
            _gamePanel = UiKit.Box(parent, "Игра", Color.clear);
            UiKit.Stretch(_gamePanel);

            // Историю с чатом собираем первой: если ниже что-то сломается,
            // лента всё равно будет на месте и покажет, что именно.
            BuildHistory();

            // ---- слева: карточки ----
            RectTransform left = UiKit.ScrollColumn(_gamePanel, "Карточки", UiKit.Panel,
                                                    out RectTransform leftPanel, 10, 4);
            // На телефоне карточки жмутся к левому краю узкой полосой, а
            // лента внизу занимает меньше места: экран и так тесный.
            if (UiKit.Phone)
                UiKit.Dock(leftPanel, new Vector2(0, 0), new Vector2(0.28f, 1),
                           new Vector2(6, 120), new Vector2(-3, -6));
            else
                UiKit.Dock(leftPanel, new Vector2(0, 0), new Vector2(0, 1),
                           new Vector2(12, 200), new Vector2(320, -12));
            UiKit.Label(left, "КАРТОЧКИ (нажми — займёшь)", 15, UiKit.Dim);
            _cardsColumn = UiKit.Column(left, "Список", Color.clear, 0, 4);

            // ---- справа: действия ----
            // Кнопок стало много — колонка прокручивается колесом, иначе
            // нижние действия уезжали бы за край экрана.
            RectTransform right = UiKit.ScrollColumn(_gamePanel, "Действия", UiKit.Panel,
                                                     out RectTransform rightPanel, 10, 4);
            if (UiKit.Phone)
                UiKit.Dock(rightPanel, new Vector2(0.62f, 0), new Vector2(1, 1),
                           new Vector2(3, 120), new Vector2(-6, -6));
            else
                UiKit.Dock(rightPanel, new Vector2(1, 0), new Vector2(1, 1),
                           new Vector2(-370, 200), new Vector2(-12, -12));

            _dayLabel = UiKit.Label(right, "ДЕНЬ 1", 22, UiKit.Ink);
            _timerLabel = UiKit.Label(right, "", 16, UiKit.Dim);
            _activeLabel = UiKit.Label(right, "Карточка не выбрана", 16, UiKit.Ink);

            // Кнопок много, и все разом на экране только мешают. Разложены
            // они по пяти вкладкам: видно одну, остальные ждут своей очереди.
            RectTransform tabs = UiKit.Row(right, 4, 40);
            _pageMoney = UiKit.Column(right, "Деньги", Color.clear, 0, 4);
            _pageBuild = UiKit.Column(right, "Стройка", Color.clear, 0, 4);
            _pageWork = UiKit.Column(right, "Дела", Color.clear, 0, 4);
            _pageCourt = UiKit.Column(right, "Суд", Color.clear, 0, 4);
            _pageTable = UiKit.Column(right, "Стол", Color.clear, 0, 4);

            _tabButtons.Clear();
            AddTab(tabs, "ДЕНЬГИ", UiKit.Green, 0);
            AddTab(tabs, "СТРОЙКА", UiKit.Amber, 1);
            AddTab(tabs, "ДЕЛА", UiKit.Violet, 2);
            AddTab(tabs, "СУД", UiKit.Red, 3);
            AddTab(tabs, "СТОЛ", UiKit.Slate, 4);

            RectTransform row = UiKit.Row(_pageMoney);
            UiKit.Label(row, "Сумма", 16, UiKit.Dim);
            _amount = UiKit.Field(row, "100", 90);
            UiKit.Label(row, "Кому", 16, UiKit.Dim);
            _target = UiKit.Dropdown(row, 110);

            row = UiKit.Row(_pageMoney);
            UiKit.Button(row, "ПЕРЕВЕСТИ", UiKit.Blue,
                () => Desk.Do(Move.Transfer(_seat, TargetSeat(), Read(_amount, 0))));
            UiKit.Button(row, "НАЛИЧКОЙ", UiKit.Teal,
                () => Desk.Do(Move.PayCash(_seat, TargetSeat(), Read(_amount, 0))));

            // «Добавить» из кнопок убрано: деньги из воздуха за столом не
            // нужны. В правилах приход остался — им пользуются выплаты.
            row = UiKit.Row(_pageMoney);
            UiKit.Button(row, "В НАЛИЧКУ", UiKit.Amber,
                () => Desk.Do(Move.CashOut(_seat, Read(_amount, 0))));
            UiKit.Button(row, "УБРАТЬ", UiKit.Red,
                () => Desk.Do(Move.RemoveMoney(_seat, Read(_amount, 0))));

            UiKit.Label(_pageMoney, "БИЗНЕСЫ", 15, UiKit.Dim);
            row = UiKit.Row(_pageMoney);
            _bizCount = UiKit.Field(row, "1", 50);
            UiKit.Button(row, "КУПИТЬ", UiKit.Violet,
                () => Desk.Do(Move.BuyBusiness(_seat, Read(_bizCount, 1))));
            UiKit.Button(row, "ПРОДАТЬ", UiKit.Slate,
                () => Desk.Do(Move.SellBusiness(_seat, Read(_bizCount, 1))));

            row = UiKit.Row(_pageMoney);
            UiKit.Label(row, "на сумму", 15, UiKit.Dim);
            _bizSum = UiKit.Field(row, "100", 70);
            // Кнопке нужна своя строка: втроём с меткой и полем ей не хватало
            // места, и надпись ломалась на три строчки.
            row = UiKit.Row(_pageMoney);
            UiKit.Button(row, "КУПИТЬ БИЗНЕСЫ НА ЭТУ СУММУ", UiKit.Violet,
                () => Desk.Do(Move.BuyBusinessForSum(_seat, Read(_bizSum, 0))));

            // Бруски собраны в один блок, который целиком прячется кнопкой.
            _dominoBlock = UiKit.Column(_pageBuild, "Бруски", Color.clear, 0, 4);
            RectTransform dominoHead = UiKit.Row(_dominoBlock, 6, 30);
            UiKit.Label(dominoHead, "БРУСКИ", 15, UiKit.Dim);
                        _stockLabel = UiKit.Label(_dominoBlock, "", 15, UiKit.Dim);
            row = UiKit.Row(_dominoBlock);
            _domCount = UiKit.Field(row, "1", 50);
            UiKit.Button(row, "КУПИТЬ У ПРОДАВЦА", UiKit.Red,
                () => Desk.Do(Move.BuyDominoes(_seat, Read(_domCount, 1))));

            // Кучку пополняет её хозяин: у банка брусок вдвое дешевле,
            // чем он же продаёт остальным.
            row = UiKit.Row(_dominoBlock);
            UiKit.Button(row, "ЗАКУПИТЬ В КУЧКУ", UiKit.Amber,
                () => Desk.Do(Move.BuyToStock(_seat, Read(_domCount, 1))));
            UiKit.Button(row, "СДАТЬ В КУЧКУ", UiKit.Slate,
                () => Desk.Do(Move.SellDominoes(_seat, Read(_domCount, 1))));

            row = UiKit.Row(_dominoBlock);
            _standButton = UiKit.Button(row, "ЛЁЖА", UiKit.Slate, ToggleStanding);

            // На телефоне клавиш нет: то, что на столе делают R, Q и E,
            // здесь делают кнопки.
            if (UiKit.Phone)
            {
                row = UiKit.Row(_pageBuild);
                UiKit.Button(row, "ПОВЕРНУТЬ", UiKit.Slate, TurnPiece);
                UiKit.Button(row, "ВЫШЕ", UiKit.Slate, () => LiftPiece(0.05f));
                UiKit.Button(row, "НИЖЕ", UiKit.Slate, () => LiftPiece(-0.05f));

                row = UiKit.Row(_pageBuild);
                UiKit.Button(row, "К СВОЕЙ ЗЕМЛЕ", UiKit.Teal,
                             () => Look(t => t.LookAtLand(_seat)));
            }

            // Дела, человечки и лавка банка — тоже одним блоком под крестиком.
            _tradeBlock = UiKit.Column(_pageWork, "Дела", Color.clear, 0, 4);
            RectTransform tradeHead = UiKit.Row(_tradeBlock, 6, 30);
            UiKit.Label(tradeHead, "ДЕЛА И ЧЕЛОВЕЧКИ", 15, UiKit.Dim);
            
            _tradeHint = UiKit.Label(_tradeBlock, "", 14, UiKit.Dim);
            UiKit.Label(_tradeBlock, "какое дело выбрано", 13, UiKit.Dim);
            _tradePick = UiKit.Dropdown(_tradeBlock, 300);
            // Пока партия не началась — это лобби: дела разбирают наперегонки.
            row = UiKit.Row(_tradeBlock);
            UiKit.Button(row, "ЗАНЯТЬ ДЕЛО", UiKit.Green,
                () => Desk.Do(Move.ClaimTrade(_seat, PickedTrade())));
            UiKit.Button(row, "ОТПУСТИТЬ", UiKit.Slate,
                () => Desk.Do(Move.DropTrade(_seat, PickedTrade())));

            row = UiKit.Row(_tradeBlock);
            _beginButton = UiKit.Button(row, "НАЧАТЬ ПАРТИЮ", UiKit.Amber,
                () => Desk.Do(Move.Begin(_seat)));

            row = UiKit.Row(_tradeBlock);
            UiKit.Button(row, "КУПИТЬ УСЛУГУ", UiKit.Green,
                () => Desk.Do(Move.UseService(_seat, PickedTrade())));

            row = UiKit.Row(_tradeBlock);
            _tradePrice = UiKit.Field(row, "10", 70);
            UiKit.Button(row, "МОЯ ЦЕНА", UiKit.Blue,
                () => Desk.Do(Move.TradePrice(
                    _seat, PickedTrade(), Read(_tradePrice, 0))));
            _tradeDiscount = UiKit.Field(row, "0", 50);
            UiKit.Button(row, "СКИДКА %", UiKit.Amber,
                () => Desk.Do(Move.TradeDiscount(
                    _seat, PickedTrade(), Read(_tradeDiscount, 0))));

            UiKit.Label(_tradeBlock, "новое дело: вид и название", 13, UiKit.Dim);
            row = UiKit.Row(_tradeBlock);
            _kindPick = UiKit.Dropdown(row, 170);
            var kinds = new List<string>(TradeKinds.Names);
            _kindPick.AddOptions(kinds);
            _kindPick.SetValueWithoutNotify((int)TradeKind.Custom);
            _tradeName = UiKit.Field(row, "Своё дело", 130, false);
            row = UiKit.Row(_tradeBlock);
            UiKit.Button(row, "ОТКРЫТЬ ДЕЛО", UiKit.Violet, OpenTrade);
            UiKit.Button(row, "ЗАКРЫТЬ", UiKit.Red,
                () => Desk.Do(Move.CloseTrade(_seat, PickedTrade())));

            // Обязательное дело не закрывают, а передают — кому, берём из
            // того же списка, что и для переводов.
            row = UiKit.Row(_tradeBlock);
            UiKit.Button(row, "ПЕРЕДАТЬ ДЕЛО", UiKit.Slate,
                () => Desk.Do(Move.HandTrade(_seat, PickedTrade(), TargetSeat())));

            UiKit.Label(_tradeBlock, "имя нового работника", 13, UiKit.Dim);
            _workerName = UiKit.Field(_tradeBlock, "Работник", 150, false);
            row = UiKit.Row(_tradeBlock);
            UiKit.Button(row, "НАНЯТЬ", UiKit.Green, HireWorker);
            UiKit.Button(row, "РАССЧИТАТЬ", UiKit.Red,
                () => Desk.Do(Move.Fire(_seat, PickedWorker())));

            UiKit.Label(_tradeBlock, "какой человечек выбран", 13, UiKit.Dim);
            _workerPick = UiKit.Dropdown(_tradeBlock, 300);
            // Мышь ставит на стол именно выбранного человечка.
            _workerPick.Changed += _ =>
            {
                if (_placer != null) _placer.Worker = PickedWorker();
            };
            UiKit.Label(_tradeBlock, "на какое своё дело его поставить", 13, UiKit.Dim);
            row = UiKit.Row(_tradeBlock);
            _assignPick = UiKit.Dropdown(row, 170);
            UiKit.Button(row, "НА ДЕЛО", UiKit.Teal, AssignWorker);
            UiKit.Button(row, "СНЯТЬ", UiKit.Slate,
                () => Desk.Do(Move.Assign(_seat, PickedWorker(), Worker.NoTrade)));

            // Бот — тот же человечек, только собранный из своей плиты, столба
            // с участка и десяти миллионов. На деле он стоит сам.
            row = UiKit.Row(_tradeBlock);
            UiKit.Button(row, "СОБРАТЬ БОТА", UiKit.Blue,
                () => Desk.Do(Move.MakeBot(_seat, PickedWorker())));
            UiKit.Button(row, "РАЗОБРАТЬ БОТА", UiKit.Slate,
                () => Desk.Do(Move.BreakBot(_seat, PickedWorker())));

            UiKit.Label(_tradeBlock, "что продаёт банк под твоих работников", 13, UiKit.Dim);
            _goodPick = UiKit.Dropdown(_tradeBlock, 300);
            row = UiKit.Row(_tradeBlock);
            _things = UiKit.Field(row, "1", 60);
            UiKit.Button(row, "КУПИТЬ У БАНКА", UiKit.Blue,
                () => Desk.Do(Move.BuyItem(_seat, Stuffs.Wrap(PickedGood()),
                                          Read(_things, 1))));

            // Что уже на руках — то и сдаём обратно банку.
            UiKit.Label(_tradeBlock, "что у тебя на руках", 13, UiKit.Dim);
            _kitPick = UiKit.Dropdown(_tradeBlock, 300);
            row = UiKit.Row(_tradeBlock);
            UiKit.Button(row, "СДАТЬ БАНКУ", UiKit.Slate,
                () => Desk.Do(Move.SellItem(_seat, Stuffs.Wrap(PickedKit()),
                                           Read(_things, 1))));

            // Суд. Игра не решает, кто виноват: истец рассказывает, судья
            // читает ленту и чат и назначает, кто платит.
            _courtBlock = UiKit.Column(_pageCourt, "Суд", Color.clear, 0, 4);
            RectTransform courtHead = UiKit.Row(_courtBlock, 6, 30);
            UiKit.Label(courtHead, "СУД", 15, UiKit.Dim);
            
            _courtHint = UiKit.Label(_courtBlock, "", 14, UiKit.Dim);

            UiKit.Label(_courtBlock, "на кого подаём и сколько просим", 13, UiKit.Dim);
            row = UiKit.Row(_courtBlock);
            _suitAgainst = UiKit.Dropdown(row, 170);
            _suitAmount = UiKit.Field(row, "100", 90);
            UiKit.Label(_courtBlock, "объяснение ситуации", 13, UiKit.Dim);
            _suitStory = UiKit.Field(_courtBlock, "что случилось и почему это важно",
                                     300, false);
            row = UiKit.Row(_courtBlock);
            UiKit.Button(row, "ПОДАТЬ ИСК", UiKit.Red,
                () => Desk.Do(Move.Sue(_seat, SeatOf(_suitAgainst),
                                       Read(_suitAmount, 0), _suitStory.text)));

            UiKit.Label(_courtBlock, "какой иск разбираем", 13, UiKit.Dim);
            _suitPick = UiKit.Dropdown(_courtBlock, 300);
            _suitStoryLabel = UiKit.Label(_courtBlock, "", 14, UiKit.Dim);

            _suitWords = UiKit.Field(_courtBlock, "совет судье", 300, false);
            row = UiKit.Row(_courtBlock);
            UiKit.Button(row, "ПОДСКАЗАТЬ", UiKit.Teal,
                () => Desk.Do(Move.Advise(_seat, PickedSuit(), _suitWords.text)));
            UiKit.Button(row, "СОГЛАСЕН РАЗБИРАТЬ", UiKit.Green,
                () => Desk.Do(Move.Consent(_seat, PickedSuit())));

            // Судья решает три вещи разом: кто платит, кому и сколько.
            // Получатель — не всегда истец: бывает, пострадал третий.
            UiKit.Label(_courtBlock, "кто платит", 13, UiKit.Dim);
            _suitPayer = UiKit.Dropdown(_courtBlock, 300);
            UiKit.Label(_courtBlock, "кому платит", 13, UiKit.Dim);
            _suitGetter = UiKit.Dropdown(_courtBlock, 300);

            row = UiKit.Row(_courtBlock);
            UiKit.Label(row, "сколько", 13, UiKit.Dim);
            _suitAward = UiKit.Field(row, "100", 90);
            _suitWhy = UiKit.Field(_courtBlock, "объяснение суда", 300, false);

            row = UiKit.Row(_courtBlock);
            UiKit.Button(row, "РЕШИТЬ", UiKit.Violet,
                () => Desk.Do(Move.Decide(_seat, PickedSuit(), SeatOf(_suitPayer),
                                          SeatOf(_suitGetter), Read(_suitAward, 0),
                                          _suitWhy.text)));
            UiKit.Button(row, "ОТКАЗАТЬ В ИСКЕ", UiKit.Slate,
                () => Desk.Do(Move.Dismiss(_seat, PickedSuit())));

            UiKit.Button(_courtBlock, "ПОКАЗАТЬ РЕШЁННЫЕ", UiKit.Slate, ToggleClosedSuits);

            UiKit.Label(_pageBuild, "УЧАСТКИ (клетка 1×1)", 15, UiKit.Dim);
            _plotLabel = UiKit.Label(_pageBuild, "", 15, UiKit.Dim);
            row = UiKit.Row(_pageBuild);
            _modeButton = UiKit.Button(row, "МЫШЬ: БРУСКИ", UiKit.Violet, ToggleMode);

            // Строить на чужой земле можно только с разрешения хозяина.
            // Кому — берём из того же списка «Кому», что и переводы.
            UiKit.Label(_pageBuild, "на какой свой участок пускаем", 13, UiKit.Dim);
            _plotPick = UiKit.Dropdown(_pageBuild, 300);
            row = UiKit.Row(_pageBuild);
            UiKit.Button(row, "ПУСТИТЬ СЮДА", UiKit.Green, () => AllowHere(true));
            UiKit.Button(row, "ВЫГНАТЬ ОТСЮДА", UiKit.Slate, () => AllowHere(false));

            row = UiKit.Row(_pageBuild);
            UiKit.Button(row, "ПУСТИТЬ НА ВСЮ ЗЕМЛЮ", UiKit.Green,
                () => Desk.Do(Move.AllowEverywhere(_seat, TargetSeat(), true)));
            row = UiKit.Row(_pageBuild);
            UiKit.Button(row, "ВЫГНАТЬ ОТОВСЮДУ", UiKit.Slate,
                () => Desk.Do(Move.AllowEverywhere(_seat, TargetSeat(), false)));

            UiKit.Label(_pageTable, "ВИД", 15, UiKit.Dim);
            row = UiKit.Row(_pageTable);
            UiKit.Button(row, "◄", UiKit.Slate, () => Look(t => t.Turn(-30f)));
            UiKit.Button(row, "►", UiKit.Slate, () => Look(t => t.Turn(30f)));
            UiKit.Button(row, "▲", UiKit.Slate, () => Look(t => t.Tilt(10f)));
            UiKit.Button(row, "▼", UiKit.Slate, () => Look(t => t.Tilt(-10f)));
            row = UiKit.Row(_pageTable);
            UiKit.Button(row, "БЛИЖЕ", UiKit.Slate, () => Look(t => t.Zoom(-2f)));
            UiKit.Button(row, "ДАЛЬШЕ", UiKit.Slate, () => Look(t => t.Zoom(2f)));
            UiKit.Button(row, "СБРОС", UiKit.Slate, () => Look(t => t.ResetView()));
            row = UiKit.Row(_pageTable);
            UiKit.Button(row, "К СВОЕЙ ЗЕМЛЕ", UiKit.Teal,
                () => Look(t => t.LookAtLand(_seat)));

            UiKit.Label(_pageTable, "АКЦИИ", 15, UiKit.Dim);
            _promoLabel = UiKit.Label(_pageTable, "", 15, UiKit.Amber);
            _promoPick = UiKit.Dropdown(_pageTable, 240);
            var promoNames = new List<string>();
            foreach (Promo promo in Promos.All) promoNames.Add(promo.Name);
            _promoPick.AddOptions(promoNames);

            row = UiKit.Row(_pageTable);
            UiKit.Button(row, "ПОСТАВИТЬ", UiKit.Amber,
                () => Desk.Do(Move.SetPromo(_seat, _promoPick.value)));
            UiKit.Button(row, "СЛУЧАЙНАЯ", UiKit.Amber,
                () => Desk.Do(Move.RollPromo(_seat)));

            // Время двигает хозяин: это ход за весь стол, а не за карточку.
            UiKit.Label(_pageTable, "ВРЕМЯ", 15, UiKit.Dim);
            row = UiKit.Row(_pageTable);
            UiKit.Button(row, "СЛЕДУЮЩИЙ ДЕНЬ", UiKit.Blue,
                () => Desk.Do(Move.NextDay(_seat)));
            UiKit.Button(row, "СКИП ДО ВЫПЛАТЫ", UiKit.Teal,
                () => Desk.Do(Move.SkipToPayday(_seat)));

            // Выгон — дело хозяина, и гостю его не отдают даже на вольнице.
            // Кого выгонять, берём из того же списка «Кому», что и переводы.
            UiKit.Label(_pageTable, "ЗА СТОЛОМ", 15, UiKit.Dim);
            row = UiKit.Row(_pageTable);
            UiKit.Button(row, "ВЫГНАТЬ ИЗ ИГРЫ", UiKit.Red,
                () => Desk.Do(Move.Kick(_seat, TargetSeat())));
            UiKit.Button(row, "ВЕРНУТЬ ЗА СТОЛ", UiKit.Slate,
                () => Desk.Do(Move.Pardon(_seat, TargetSeat())));

            UiKit.Label(_pageTable, "ФОТО НА КАРТОЧКУ", 14, UiKit.Dim);
            row = UiKit.Row(_pageTable);
            UiKit.Button(row, "ВСТАВИТЬ ФОТО", UiKit.Green, InsertPhoto);
            UiKit.Button(row, "УБРАТЬ", UiKit.Slate, RemovePhoto);
            _photoHint = UiKit.Label(_pageTable, "", 13, UiKit.Dim);

            // Отмена и отмена отмены — то же, что и в настольной версии:
            // откатывается снимком всё, включая дни с выплатами.
            UiKit.Label(_pageTable, "ОТМЕНА", 15, UiKit.Dim);
            row = UiKit.Row(_pageTable);
            UiKit.Button(row, "ОТМЕНА", UiKit.Slate,
                () => Desk.Do(Move.Undo(_seat)));
            UiKit.Button(row, "ОТМЕНА ОТМЕНЫ", UiKit.Slate,
                () => Desk.Do(Move.Redo(_seat)));

            UiKit.Label(_pageTable, "КАРТОЧКИ НА ПЕЧАТЬ", 15, UiKit.Dim);
            row = UiKit.Row(_pageTable);
            UiKit.Button(row, "НАРИСОВАТЬ КАРТОЧКИ", UiKit.Teal, PrintCards);
            UiKit.Button(row, "ЗАПОМНИТЬ ИГРОКОВ", UiKit.Slate, RememberPlayers);
            _printHint = UiKit.Label(_pageTable, "", 13, UiKit.Dim);

            row = UiKit.Row(_pageTable);
            UiKit.Button(row, "ОПЛАТА КАМЕРОЙ", UiKit.Violet, ToggleScan);
            UiKit.Button(row, "ВЫЙТИ", UiKit.Slate, LeaveGame);

            ShowTab(0);

            // ---- подсказка по столу ----
            Text hint = UiKit.Label(_gamePanel, UiKit.Phone
                ? "Тап — выложить (наведи на брусок — ляжет сверху) · " +
                  "держать палец — забрать · один палец — везти стол · " +
                  "два пальца — приблизить и повернуть"
                : "ЛКМ — выложить (наведи на брусок — ляжет сверху) · ПКМ — забрать · " +
                "R или колесо — поворот · V — лёжа / на боку / торчком · " +
                "Q и E — опустить и поднять · Shift — по сетке\n" +
                "КАМЕРА: WASD или стрелки — ехать · средняя кнопка мыши " +
                "(или Shift+ПКМ) — крутить · Ctrl+колесо — приблизить · " +
                "пробел — вернуться к своей земле",
                UiKit.Phone ? 13 : 15, UiKit.Dim, TextAnchor.MiddleCenter);
            // Держим подсказку между панелями: посередине она залезала под
            // правый столбец, и половина строк читалась сквозь кнопки.
            UiKit.Dock((RectTransform)hint.transform, new Vector2(0, 1), new Vector2(1, 1),
                       new Vector2(370, -76), new Vector2(-400, -6));
        }

        // ------------------------------------------------------------ ошибки

        RectTransform _alertBox;
        Text _alertText;

        /// <summary>
        /// Красная полоса поверх всего с последней ошибкой.
        ///
        /// Ошибка в игре обычно означает, что кусок интерфейса не собрался и
        /// кнопки молчат. Раньше об этом знала только консоль редактора —
        /// теперь видно прямо в окне.
        /// </summary>
        void BuildAlert(Transform parent)
        {
            _alertBox = UiKit.Box(parent, "Ошибка", new Color(0.55f, 0.10f, 0.10f, 0.95f));
            UiKit.Dock(_alertBox, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                       new Vector2(-560, -120), new Vector2(560, -44));

            _alertText = UiKit.Label(_alertBox, "", 14, Color.white, TextAnchor.UpperLeft);
            var rect = (RectTransform)_alertText.transform;
            UiKit.Stretch(rect);
            rect.offsetMin = new Vector2(12, 34);
            rect.offsetMax = new Vector2(-12, -8);

            UiKit.Button(_alertBox, "ПОНЯТНО", UiKit.Slate,
                         () => _alertBox.gameObject.SetActive(false), 14);

            _alertBox.gameObject.SetActive(false);
        }

        void OnUnityLog(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception &&
                type != LogType.Assert) return;
            if (_alertBox == null || _alertText == null) return;

            string where = stack == null ? "" : stack.Split('\n')[0];
            _alertText.text = message + (where.Length > 0 ? "\n" + where : "");
            _alertBox.gameObject.SetActive(true);
            _alertBox.SetAsLastSibling();
        }

        /// <summary>Лента ходов и строка чата снизу окна.</summary>
        void BuildHistory()
        {
            RectTransform bottom = UiKit.Column(_gamePanel, "История", UiKit.Panel, 8, 2);
            _historyPanel = bottom;

            // Панель должна быть выше своего содержимого: строка чата (36),
            // отступ и лента (105) плюс поля — иначе раскладка сплющивает
            // строку ввода в полоску, и написать в чат просто негде.
            if (UiKit.Phone)
                UiKit.Dock(bottom, new Vector2(0, 0), new Vector2(1, 0),
                           new Vector2(6, 6), new Vector2(-6, 112));
            else
                UiKit.Dock(bottom, new Vector2(0, 0), new Vector2(1, 0),
                           new Vector2(12, 12), new Vector2(-12, 190));

            // Крестик прямо на ленте — прячет её саму.
            RectTransform historyHead = UiKit.Row(bottom, 6, 36);
            UiKit.Label(historyHead, "ИСТОРИЯ И ЧАТ", 14, UiKit.Dim);

            // Сказанное идёт в ту же ленту, что и ходы: одно место, куда
            // смотреть, и видно, кто что сказал между ходами.
            _chat = UiKit.Field(historyHead, "", 320, numeric: false);
            // Только Enter и кнопка: по уходу со строки отправлять нельзя —
            // недописанное улетало бы всем от одного щелчка мимо.
            _chat.onSubmit.AddListener(_ => Say());
            UiKit.Button(historyHead, "СКАЗАТЬ", UiKit.Blue, Say, 14);
            UiKit.Button(historyHead, "×", UiKit.Slate, ToggleHistory, 16);

            _log = UiKit.ScrollingLog(bottom, 105);
        }

        int TargetSeat()
        {
            if (Desk == null || !Desk.Ready || _target.Options.Count == 0) return -1;
            string name = _target.Selected;
            foreach (Card card in Desk.View.Cards)
                if (card.Name == name) return card.Seat;
            return -1;
        }

        void LeaveGame()
        {
            Desk.Leave();
            _seat = -1;
            _shownCards = -1;
            Show(_lobbyPanel);
        }

        // ---------------------------------------------------- оплата камерой

        void BuildScan(Transform parent)
        {
            _scanPanel = UiKit.Column(parent, "Камера", UiKit.Panel, 12, 6);
            UiKit.Dock(_scanPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                       new Vector2(-280, -260), new Vector2(280, 260));

            UiKit.Label(_scanPanel, "ОПЛАТА КАМЕРОЙ", 22, UiKit.Ink, TextAnchor.MiddleCenter);

            RectTransform frame = UiKit.Box(_scanPanel, "Кадр", Color.black);
            UiKit.Fix(frame, 240);

            // RawImage кладём отдельным объектом внутрь рамки. На один объект
            // два графических компонента не встают: у Graphic стоит
            // DisallowMultipleComponent, и AddComponent молча вернёт null.
            var previewObject = new GameObject("Кадр камеры",
                                               typeof(RectTransform), typeof(RawImage));
            previewObject.transform.SetParent(frame, false);
            UiKit.Stretch((RectTransform)previewObject.transform);

            RawImage preview = previewObject.GetComponent<RawImage>();
            preview.color = Color.white;
            if (_scanner != null) _scanner.preview = preview;

            _scanHint = UiKit.Label(_scanPanel, "Поднеси карточку плательщика.",
                                    12, UiKit.Dim, TextAnchor.MiddleCenter);
            _scanFrom = UiKit.Label(_scanPanel, "откуда: —", 16, UiKit.Ink);
            _scanTo = UiKit.Label(_scanPanel, "куда: —", 16, UiKit.Ink);

            RectTransform row = UiKit.Row(_scanPanel);
            UiKit.Label(row, "Сумма", 16, UiKit.Dim);
            _scanAmount = UiKit.Field(row, "100", 100);

            row = UiKit.Row(_scanPanel);
            UiKit.Button(row, "СБРОС", UiKit.Slate, ResetScan);
            UiKit.Button(row, "ОПЛАТИТЬ", UiKit.Green, PayByChip);
            UiKit.Button(row, "ЗАКРЫТЬ", UiKit.Slate, ToggleScan);

            _scanPanel.gameObject.SetActive(false);
        }

        void ToggleScan()
        {
            bool show = !_scanPanel.gameObject.activeSelf;
            _scanPanel.gameObject.SetActive(show);
            if (_placer != null) _placer.Armed = !show;   // чтобы не сыпать бруски мимо
            if (_scanner == null) return;
            if (show) _scanner.StartCamera(); else _scanner.StopCamera();
            ResetScan();
        }

        /// <summary>Камера прочитала цвет из середины марки — ищем, чей он.</summary>
        void OnChip(int colour)
        {
            if (Desk == null || !Desk.Ready) return;

            Card card = null;
            foreach (Card each in Desk.View.Cards)
                if (each.Colour == colour) { card = each; break; }

            if (card == null)
            {
                _scanHint.text = $"Цвет «{Palette.Name(colour)}» ни у кого не стоит.";
                return;
            }

            if (_scanPayer == null) _scanPayer = card;
            else if (card == _scanPayer) return;          // та же карточка подряд
            else _scanPayee = card;
            RefreshScan();
        }

        void PayByChip()
        {
            if (_scanPayer == null || _scanPayee == null) return;
            int amount = Read(_scanAmount, 0);
            if (amount <= 0) { _scanHint.text = "Сумма должна быть больше нуля."; return; }
            Desk.Do(Move.Transfer(_scanPayer.Seat, _scanPayee.Seat, amount));
            ResetScan();
        }

        void ResetScan()
        {
            _scanPayer = null;
            _scanPayee = null;
            RefreshScan();
        }

        void RefreshScan()
        {
            _scanFrom.text = "откуда: " +
                (_scanPayer != null ? _scanPayer.Name : "—");
            _scanTo.text = "куда: " +
                (_scanPayee != null ? _scanPayee.Name : "—");
            _scanHint.text = _scanPayer == null ? "Поднеси карточку плательщика."
                           : _scanPayee == null ? "Теперь карточку получателя."
                           : "Готово — жми «Оплатить».";
        }

        // -------------------------------------------------------- обновление

        void Update()
        {
            // Если сборка окна не дошла до конца, панелей может не быть —
            // без этой проверки Update сыпал бы ошибкой каждый кадр.
            if (_gamePanel == null || Desk == null || !Desk.Ready) return;
            HookTable();         // стол мог завестись позже нас
            if (!_gamePanel.gameObject.activeSelf) return;

            // Гостю карточку выдаёт хозяин: своё решение здесь не в счёт,
            // играем той, что закреплена за нами.
            if (Desk.Bound && Desk.Seat >= 0 && _seat != Desk.Seat)
            {
                _seat = Desk.Seat;
                Look(t => { t.HomeSeat = _seat; t.LookAtLand(_seat); });
            }

            // Хозяина стол сажает за первую карточку сам — окно должно об
            // этом знать, иначе оно так и пишет «карточка не выбрана».
            if (!Desk.Bound && _seat < 0 && Desk.Seat >= 0)
            {
                _seat = Desk.Seat;
                Look(t => { t.HomeSeat = _seat; t.LookAtLand(_seat); });
            }

            IReadOnlyList<Card> cards = Desk.View.Cards;
            if (cards.Count != _shownCards) RebuildCardButtons(cards);
            RefreshCardButtons(cards);

            Settings settings = Desk.View.Settings;
            int day = Desk.View.Day;
            int left = settings.DaysLeft(day);
            _dayLabel.text = left > 1
                ? $"ДЕНЬ {day}   (выплата через {left} дн.)"
                : $"ДЕНЬ {day}   (выплата завтра)";

            _timerLabel.text = Desk.Hosting
                ? "Ты держишь партию. Дни двигаешь сам."
                : Desk.Mine ? "Играешь один. Дни двигаешь сам."
                             : "Партию держит хозяин: дни двигает он.";

            Card seller = Desk.View.At(settings.Seller);
            // Участки. NetworkList не выдаёт себя за обычный список, поэтому
            // перекладываем в свой — заодно считаем, сколько их у меня.
            _plotsSeen.Clear();
            int mineCount = 0, guestCount = 0;
            foreach (Plot plot in Desk.View.Plots)
            {
                _plotsSeen.Add(plot);
                if (plot.Owner == _seat) mineCount++;
                else if (plot.Lets(_seat)) guestCount++;
            }
            _plotLabel.text = string.Format(
                "Участок стоит {0}, продажа за {1}. У тебя {2}, пускают ещё на {3}.\n" +
                "Shift+ЛКМ по своей клетке — пустить того, кто выбран в «Кому», ПКМ — выгнать.",
                Net.Table.Money(settings.PlotPrice),
                Net.Table.Money((int)(settings.PlotPrice * Settings.SellRate)),
                mineCount, guestCount);

            World.PlotBoard.Ensure().Redraw(_plotsSeen, Desk.View.Cards, _seat);

            // Бруски заводим по правилам: у хозяина они падают по-настоящему,
            // гостю их положение присылают.
            World.PieceYard.Ensure().Follow(Desk.View, Desk.Mine,
                _placer != null ? _placer.Lift : 0f);

            // Человечков перерисовываем здесь, а не вместе со списком дел:
            // они ходят по столу, а список от их шагов не меняется — фигурки
            // оставались стоять на прежнем месте.
            World.WorkerBoard.Ensure().Redraw(Desk.View.Workers, Desk.View.Cards);

            if (_placer != null) _placer.Guest = TargetSeat();
            RefreshPlotPick();

            _stockLabel.text = seller == null ? "" :
                $"Кучка «{seller.Name}»: {Desk.View.Stock} шт. " +
                $"по {Net.Table.Money(Desk.View.DominoPrice())}";

            // Клавиша V меняет то же самое мимо кнопки — держим надпись в курсе.
            RefreshStandButton();
            RefreshTrades();
            RefreshCourt();

            Promo promo = Promos.Get(Desk.View.PromoIndex);
            _promoLabel.text = Desk.View.PromoIndex == Promos.None
                ? "Акции нет."
                : $"Идёт «{promo.Name}» — {promo.Text}. Кончится со сменой дня.";

            Card mine = Desk.View.At(_seat);
            if (mine == null)
            {
                _activeLabel.text = "Карточка не выбрана — нажми свою слева.";
            }
            else
            {
                long income = Desk.View.IncomeOf(mine);
                _activeLabel.text =
                    $"<b>{mine.Name}</b> — {Net.Table.Money(mine.Balance)}\n" +
                    $"наличка {Net.Table.Money(mine.Cash)} · брусков {mine.Dominoes}\n" +
                    $"бизнесов {mine.Businesses} на {Net.Table.Money(income)} за выплату\n" +
                    $"следующий бизнес: {Net.Table.Money(Desk.View.PriceFor(mine))}";
            }
        }

        void RebuildCardButtons(IReadOnlyList<Card> cards)
        {
            foreach (Transform child in _cardsColumn) Destroy(child.gameObject);
            _cardButtons.Clear();
            _cardPhotos.Clear();

            var names = new List<string>();
            foreach (Card card in cards)
            {
                int seat = card.Seat;
                Button button = UiKit.Button(_cardsColumn, card.Name,
                                             DominoPiece.SeatColors[seat % 10], null, 15);
                button.onClick.AddListener(() => TakeSeat(seat));
                var buttonRect = (RectTransform)button.transform;
                UiKit.Fix(buttonRect, 66);

                // Квадратик под фото слева, надпись сдвигается правее.
                RectTransform slot = UiKit.Box(buttonRect, "Фото", new Color(1f, 1f, 1f, 0.12f));
                slot.anchorMin = new Vector2(0f, 0.5f);
                slot.anchorMax = new Vector2(0f, 0.5f);
                slot.sizeDelta = new Vector2(54, 54);
                slot.anchoredPosition = new Vector2(34, 0);
                var photo = slot.GetComponent<Image>();
                photo.preserveAspect = true;
                _cardPhotos.Add(photo);

                var labelRect = (RectTransform)button.GetComponentInChildren<Text>().transform;
                labelRect.offsetMin = new Vector2(66, 0);
                button.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;

                ApplyPhoto(seat);
                _cardButtons.Add(button);
                names.Add(card.Name);
            }

            _target.ClearOptions();
            _target.AddOptions(names);
            _shownCards = cards.Count;
        }

        void RefreshCardButtons(IReadOnlyList<Card> cards)
        {
            for (int i = 0; i < _cardButtons.Count && i < cards.Count; i++)
            {
                Card card = cards[i];
                Text label = _cardButtons[i].GetComponentInChildren<Text>();
                string mark = card.Seat == Desk.View.Settings.Seller
                    ? " ★" : "";
                string mine = card.Seat == _seat ? "  ← я" : "";

                // Выгнанного видно прямо в списке: жать на него незачем.
                string out_ = card.Kicked ? "  (выгнан)" : "";
                label.text = $"{card.Name}{mark}{mine}{out_}\n" +
                             $"{Net.Table.Money(card.Balance)} · дом. {card.Dominoes}";
            }
        }

        // ------------------------------------------------- вид и что прятать

        /// <summary>Сделать что-то со столом, если он есть.</summary>
        void Look(System.Action<TableFloor> what)
        {
            if (_table == null) _table = FindFirstObjectByType<TableFloor>();
            if (_table != null) what(_table);
        }

        void ToggleHistory() => Flip(_historyPanel);
        void ToggleDominoes() => Flip(_dominoBlock);

        /// <summary>Что кладёт мышь на стол: бруски или участки.</summary>
        void ToggleMode()
        {
            if (_placer == null) _placer = FindFirstObjectByType<DominoPlacer>();
            if (_placer == null) return;

            // По кругу: бруски → участки → человечки.
            _placer.Placing = _placer.Placing == DominoPlacer.Mode.Dominoes
                ? DominoPlacer.Mode.Plots
                : _placer.Placing == DominoPlacer.Mode.Plots
                    ? DominoPlacer.Mode.Workers
                    : DominoPlacer.Mode.Dominoes;

            _placer.Worker = PickedWorker();

            Text caption = _modeButton.GetComponentInChildren<Text>();
            Image paint = _modeButton.GetComponent<Image>();
            switch (_placer.Placing)
            {
                case DominoPlacer.Mode.Plots:
                    caption.text = "МЫШЬ: УЧАСТКИ";
                    paint.color = UiKit.Green;
                    break;
                case DominoPlacer.Mode.Workers:
                    caption.text = "МЫШЬ: ЧЕЛОВЕЧКИ";
                    paint.color = UiKit.Teal;
                    break;
                default:
                    caption.text = "МЫШЬ: БРУСКИ";
                    paint.color = UiKit.Violet;
                    break;
            }
        }

        // ------------------------------------------------- дела и человечки

        void ToggleTrades() => Flip(_tradeBlock);

        /// <summary>Пустить или выгнать выбранного игрока с выбранного участка —
        /// не со всей земли разом, а именно с этой клетки.</summary>
        void AllowHere(bool allowed)
        {
            int index = _plotPick == null ? -1 : _plotPick.value;
            if (index < 0 || index >= _plotCells.Count) return;

            Vector2Int cell = _plotCells[index];
            if (allowed)
                Desk.Do(Move.AllowOnPlot(_seat, cell.x, cell.y, TargetSeat()));
            else
                Desk.Do(Move.ForbidOnPlot(_seat, cell.x, cell.y, TargetSeat()));
        }

        /// <summary>Список своих участков: где какая клетка и кого туда пускают.</summary>
        void RefreshPlotPick()
        {
            if (_plotPick == null || Desk == null || !Desk.Ready) return;

            int signature = 17 + _seat * 31;
            foreach (Plot plot in Desk.View.Plots)
            {
                signature = signature * 31 + plot.X * 7 + plot.Z * 13 + plot.Owner * 3;
                foreach (int guest in plot.Guests) signature = signature * 31 + guest;
            }
            if (signature == _plotsShown) return;
            _plotsShown = signature;

            _plotCells.Clear();
            var lines = new List<string>();
            foreach (Plot plot in Desk.View.Plots)
            {
                if (plot.Owner != _seat) continue;
                _plotCells.Add(new Vector2Int(plot.X, plot.Z));

                var guests = new List<string>();
                foreach (Card card in Desk.View.Cards)
                {
                    int seat = card.Seat;
                    if (seat != _seat && plot.Lets(seat))
                        guests.Add(card.Name);
                }
                lines.Add(string.Format("({0}; {1}) — {2}", plot.X, plot.Z,
                    guests.Count == 0 ? "никого не пускаешь" : string.Join(", ", guests)));
            }
            if (lines.Count == 0) lines.Add("своих участков нет");
            Fill(_plotPick, lines);
        }

        /// <summary>Аккаунты с диска. Если файл побит или его не прочесть,
        /// игра из-за этого начинаться не отказывается.</summary>
        static List<Account> SafeAccounts()
        {
            try { return Accounts.Load(); }
            catch (System.Exception error)
            {
                Debug.LogWarning("[Аккаунты] " + error.Message);
                return new List<Account>();
            }
        }

        /// <summary>Запомнить всех, кто сейчас за столом: имя, цвет марки,
        /// серийный номер и фото. В следующей партии подставятся сами.</summary>
        void RememberPlayers()
        {
            if (Desk == null || !Desk.Ready || Desk.View.Cards.Count == 0)
            {
                _printHint.text = "Запоминать некого: игра ещё не началась.";
                return;
            }

            int saved = 0;
            foreach (Card card in Desk.View.Cards)
            {
                var account = new Account
                {
                    Name = card.Name,
                    Colour = card.Colour,
                    Serial = card.Serial,
                    Photo = CardPhotos.Bytes(card.Seat),
                };
                try { _accounts = Accounts.Remember(account); saved++; }
                catch (System.Exception error) { Debug.LogWarning("[Аккаунты] " + error.Message); }
            }
            _printHint.text = "Запомнено игроков: " + saved;
        }

        /// <summary>Нарисовать карточки картинками и открыть папку с ними.</summary>
        void PrintCards()
        {
            if (Desk == null || !Desk.Ready || Desk.View.Cards.Count == 0)
            {
                _printHint.text = "Рисовать нечего: игра ещё не началась.";
                return;
            }

            string folder = CardPrinter.SaveAll(Desk.View.Cards);
            _printHint.text = "Готово: " + folder;
            Application.OpenURL("file:///" + folder.Replace('\\', '/'));
        }

        int PickedTrade()
        {
            int index = _tradePick == null ? -1 : _tradePick.value;
            return index >= 0 && index < _tradeIds.Count ? _tradeIds[index] : -1;
        }

        int PickedWorker()
        {
            int index = _workerPick == null ? -1 : _workerPick.value;
            return index >= 0 && index < _workerIds.Count ? _workerIds[index] : -1;
        }

        /// <summary>Что выбрано в лавке. -1 — ничего.</summary>
        int PickedGood()
        {
            int index = _goodPick == null ? -1 : _goodPick.value;
            return index >= 0 && index < _goodIds.Count ? (int)_goodIds[index] : -1;
        }

        /// <summary>Что выбрано из своих запасов.</summary>
        int PickedKit()
        {
            int index = _kitPick == null ? -1 : _kitPick.value;
            return index >= 0 && index < _kitIds.Count ? (int)_kitIds[index] : -1;
        }

        void OpenTrade()
        {
            int kind = Mathf.Clamp(_kindPick.value, 0, TradeKinds.Count - 1);
            string name = _tradeName.text;
            Desk.Do(Move.OpenTrade(_seat, (TradeKind)kind, name,
                TradeKinds.Text(kind), Read(_tradePrice, TradeKinds.Price(kind))));
        }

        void HireWorker() =>
            Desk.Do(Move.Hire(_seat, _workerName.text));

        void AssignWorker()
        {
            List<Trade> mine = Desk.View.TradesOf(_seat);
            int pick = _assignPick.value;
            if (pick < 0 || pick >= mine.Count) return;
            Desk.Do(Move.Assign(_seat, PickedWorker(), mine[pick].Id));
        }

        /// <summary>Строки в сети живут в поле готового размера — режем длинное.</summary>
        static string Short(string text, int limit)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Length > limit ? text.Substring(0, limit) : text;
        }

        /// <summary>Перебрать списки дел, работников и лавки. Всё считает банк,
        /// здесь только показ — и только когда что-то поменялось.</summary>
        void RefreshTrades()
        {
            if (_tradePick == null || Desk == null || !Desk.Ready) return;

            int signature = TradeSignature();
            if (signature == _tradesSeen) return;
            _tradesSeen = signature;

            _tradeIds.Clear();
            var lines = new List<string>();
            foreach (Trade trade in Desk.View.Trades)
            {
                _tradeIds.Add(trade.Id);
                Card owner = Desk.View.At(trade.Owner);
                lines.Add(string.Format("{0}{1}{2} — {3} · {4}",
                    trade.Owner == _seat ? "★ " : "",
                    (int)trade.Kind < TradeKinds.Mandatory ? "● " : "",   // обязательное
                    trade.Name, Net.Table.Money(trade.PriceNow),
                    owner == null ? "?" : owner.Name));
            }
            Fill(_tradePick, lines);

            _workerIds.Clear();
            lines.Clear();
            foreach (Worker worker in Desk.View.WorkersOf(_seat))
            {
                _workerIds.Add(worker.Id);
                string job = "без дела";
                foreach (Trade trade in Desk.View.Trades)
                    if (trade.Id == worker.Trade) { job = trade.Name.ToString(); break; }
                lines.Add((worker.IsBot ? "бот " : "") + worker.Name + " — " + job);
            }
            if (lines.Count == 0) lines.Add("работников нет");
            Fill(_workerPick, lines);

            lines.Clear();
            foreach (Trade trade in Desk.View.TradesOf(_seat)) lines.Add(trade.Name.ToString());
            if (lines.Count == 0) lines.Add("своих дел нет");
            Fill(_assignPick, lines);

            _goodIds.Clear();
            lines.Clear();
            foreach (Kind good in Desk.View.GoodsFor(_seat))
            {
                _goodIds.Add(good);
                lines.Add(Stuffs.Get(good).ToString());
            }
            if (lines.Count == 0) lines.Add("нужен работник на своём деле");
            Fill(_goodPick, lines);

            _kitIds.Clear();
            lines.Clear();
            Card mineCard = Desk.View.At(_seat);
            if (mineCard != null)
                foreach (Thing thing in Stuffs.All)
                {
                    int count = mineCard.Has(thing.Kind);
                    if (count == 0) continue;
                    _kitIds.Add(thing.Kind);
                    lines.Add(thing.Name + " — " + count + " шт.");
                }
            if (lines.Count == 0) lines.Add("на руках пусто");
            Fill(_kitPick, lines);

            // ● — обязательное дело, оно бесплатных мест не занимает.
            int free = Settings.StartTrades;
            foreach (Trade trade in Desk.View.Trades)
                if (trade.Owner == _seat && (int)trade.Kind >= TradeKinds.Mandatory) free--;
            free = Mathf.Max(0, free);

            // В лобби подсказка другая: там разбирают дела, а не торгуют.
            if (!Desk.View.Started)
            {
                _tradeHint.text = "ЛОББИ: выбери дело и жми «ЗАНЯТЬ ДЕЛО» — " +
                                  "кто первый, того и дело. Хозяин начинает партию.";
                if (_beginButton != null)
                    _beginButton.gameObject.SetActive(Desk.Mine);
                return;
            }
            if (_beginButton != null) _beginButton.gameObject.SetActive(false);

            _tradeHint.text = string.Format(
                "● — обязательное. Своих дел даром осталось: {0}, дальше {1}. Работник — {2}.",
                free,
                Net.Table.Money(Desk.View.Settings.TradePrice),
                Net.Table.Money(Desk.View.Settings.WorkerPrice));

            if (_placer != null && _placer.Placing == DominoPlacer.Mode.Workers)
                _placer.Worker = PickedWorker();
        }

        /// <summary>Число, которое меняется, если поменялись дела или работники.</summary>
        int PickedSuit()
        {
            int index = _suitPick == null ? -1 : _suitPick.value;
            return index >= 0 && index < _suitIds.Count ? _suitIds[index] : -1;
        }

        /// <summary>Место, выбранное в списке карточек. -1 — «на усмотрение суда».</summary>
        int SeatOf(Picker drop)
        {
            if (Desk == null || !Desk.Ready || drop == null || drop.value <= 0) return -1;
            string name = drop.Selected;
            foreach (Card card in Desk.View.Cards)
                if (card.Name == name) return card.Seat;
            return -1;
        }

        /// <summary>Спрятать или показать блок суда.</summary>
        void ToggleCourt()
        {
            _courtOpen = !_courtOpen;
            for (int i = 1; i < _courtBlock.childCount; i++)
                _courtBlock.GetChild(i).gameObject.SetActive(_courtOpen);
        }

        /// <summary>Иски и списки к ним — по той же схеме, что и дела:
        /// пересобираем, только когда что-то изменилось.</summary>
        void RefreshCourt()
        {
            if (_suitPick == null || Desk == null || !Desk.Ready) return;

            int signature = SuitSignature();
            if (signature == _suitsSeen) return;
            _suitsSeen = signature;

            _suitIds.Clear();
            var lines = new List<string>();
            int done = 0;
            foreach (Suit suit in Desk.View.Suits)
            {
                // Разобранное уходит из списка: суд занят тем, что ещё висит.
                if (suit.Closed) done++;
                if (suit.Closed && !_closedSuits) continue;

                _suitIds.Add(suit.Id);
                Card who = Desk.View.At(suit.Plaintiff);
                Card against = Desk.View.At(suit.Against);
                Card payer = Desk.View.At(suit.Payer);

                lines.Add(string.Format("№{0} {1} → {2} · {3} · {4}",
                    suit.Id,
                    who == null ? "?" : who.Name,
                    against == null ? "на усмотрение суда" : against.Name,
                    Net.Table.Money(suit.Amount),
                    suit.Closed
                        ? (payer == null
                            ? "отказано"
                            : "платит " + payer.Name + " → " +
                              (Desk.View.At(suit.Getter) == null
                                  ? "банку" : Desk.View.At(suit.Getter).Name) + " " +
                              Net.Table.Money(suit.Awarded))
                        : suit.NeedsConsent ? "ждёт согласия второго судьи" : "ждёт решения"));
            }
            if (lines.Count == 0)
                lines.Add(done > 0 && !_closedSuits
                    ? "неразобранных исков нет (решённых " + done + ")"
                    : "исков пока нет");
            Fill(_suitPick, lines);

            var names = new List<string> { "— на усмотрение суда —" };
            foreach (Card card in Desk.View.Cards) names.Add(card.Name);
            Fill(_suitAgainst, names);
            Fill(_suitPayer, names);

            var takers = new List<string> { "— банку, из игры —" };
            foreach (Card card in Desk.View.Cards) takers.Add(card.Name);
            Fill(_suitGetter, takers);

            Suit shown = Desk.View.SuitById(PickedSuit());
            if (shown == null) _suitStoryLabel.text = "";
            else
            {
                string words = "ОБЪЯСНЕНИЕ ИСТЦА: " + shown.Story;
                foreach (string advice in shown.Advice) words += "\nПомощник: " + advice;
                if (shown.Closed && shown.Verdict.Length > 0)
                    words += "\nСуд: " + shown.Verdict;
                _suitStoryLabel.text = words;
            }

            Card judge = Desk.View.Judge, junior = Desk.View.Junior;
            _courtHint.text = string.Format("Судит {0}. Помощник {1}. {2}",
                judge == null ? "никто" : "«" + judge.Name + "»",
                junior == null ? "не нужен: вас двое" : "«" + junior.Name + "»",
                Desk.View.Crowded
                    ? "Судейские иски идут с согласия второго судьи."
                    : "Вдвоём судейские иски и подсказки не работают.");
        }

        /// <summary>Показать или спрятать разобранные иски.</summary>
        void ToggleClosedSuits()
        {
            _closedSuits = !_closedSuits;
            _suitsSeen = 0;          // пересобрать список на следующем кадре
            RefreshCourt();
        }

        int SuitSignature()
        {
            int hash = 19 + _seat * 7919 + PickedSuit() * 104729 + Desk.View.Cards.Count +
                       (_closedSuits ? 977 : 0);
            foreach (Suit suit in Desk.View.Suits)
                hash = hash * 31 + suit.Id * 131 + suit.Awarded * 7 +
                       suit.Advice.Count * 13 + (suit.Closed ? 3 : 0) +
                       (suit.NeedsConsent ? 5 : 0);
            return hash;
        }

        int TradeSignature()
        {
            // Выбранный человечек тоже входит: от него зависит список снаряжения.
            int hash = 17 + _seat * 7919 + PickedWorker() * 104729 +
                       (Desk.View.Started ? 1 : 0) * 7561;
            foreach (Trade trade in Desk.View.Trades)
                hash = hash * 31 + trade.Id * 131 + trade.Owner * 17 +
                       trade.Price * 3 + trade.Discount + trade.Sold * 7;
            foreach (Worker worker in Desk.View.Workers)
                hash = hash * 31 + worker.Id * 131 + worker.Seat * 17 +
                       worker.Trade * 3 + (worker.IsBot ? 5 : 0) + (worker.OnTable ? 1 : 0);
            return hash;
        }

        static void Fill(Picker drop, List<string> lines)
        {
            // Список пересобирается на каждое изменение — выбор надо удержать,
            // иначе он сбрасывался бы на первую строку прямо под рукой.
            int was = drop.value;
            drop.ClearOptions();
            drop.AddOptions(lines);
            drop.SetValueWithoutNotify(was >= 0 && was < lines.Count ? was : 0);
        }

        /// <summary>Сменить положение бруска по кругу. То же, что клавиша V.</summary>
        /// <summary>Повернуть брусок на четверть — то же, что клавиша R.</summary>
        void TurnPiece()
        {
            if (_placer == null) _placer = FindFirstObjectByType<DominoPlacer>();
            if (_placer != null) _placer.Turn(90f);
        }

        /// <summary>Поднять или опустить брусок перед укладкой — Q и E.</summary>
        void LiftPiece(float metres)
        {
            if (_placer == null) _placer = FindFirstObjectByType<DominoPlacer>();
            if (_placer != null) _placer.Raise(metres);
        }

        void ToggleStanding()
        {
            if (_placer == null) _placer = FindFirstObjectByType<DominoPlacer>();
            if (_placer == null) return;

            _placer.Pose = Poses.Next(_placer.Pose);
            RefreshStandButton();
        }

        static readonly Color[] PoseColours = { UiKit.Slate, UiKit.Blue, UiKit.Teal };

        void RefreshStandButton()
        {
            if (_standButton == null || _placer == null) return;

            int pose = (int)_placer.Pose;
            _standButton.GetComponentInChildren<Text>().text =
                Poses.Names[pose].ToUpperInvariant() +
                (_placer.Lift > 0.001f ? $"  +{_placer.Lift:0.00} м" : "");
            _standButton.GetComponent<Image>().color = PoseColours[pose % PoseColours.Length];
        }

        static void Flip(RectTransform panel)
        {
            if (panel == null) return;
            panel.gameObject.SetActive(!panel.gameObject.activeSelf);
        }

        /// <summary>
        /// Сесть за карточку.
        ///
        /// У гостя карточку выдаёт хозяин: щелчок — это просьба, а не решение.
        /// Пока он не ответил, играем прежней.
        /// </summary>
        void TakeSeat(int seat)
        {
            Desk.Sit(seat);
            // Стол мог и не пустить — например, за карточкой сидит гость.
            // Значит спрашиваем у него, чем мы играем на самом деле.
            if (!Desk.Bound) _seat = Desk.Seat;

            // Своя земля лежит у своего края стола — сразу показываем её,
            // иначе игрок смотрит в чужой угол и не понимает, где строить.
            Look(t => t.LookAtLand(_seat));
        }

        // ---------------------------------------------------------------- фото

        void InsertPhoto()
        {
            if (_seat < 0) { _photoHint.text = "Сначала займи карточку слева."; return; }

            string path = CardPhotos.PickFile();
            if (path == null)
            {
                _photoHint.text = Application.isEditor
                    ? "Файл не выбран."
                    : "Положи картинки в папку " + CardPhotos.PhotoFolder();
                return;
            }

            byte[] jpeg = CardPhotos.Prepare(path);
            if (jpeg == null) { _photoHint.text = "Не вышло прочитать картинку."; return; }

            Desk.View.SetPhoto(_seat, jpeg);
            CardPhotos.Apply(_seat, jpeg);
            _photoHint.text = $"Отправлено, {jpeg.Length / 1024f:0.0} КБ.";
        }

        void RemovePhoto()
        {
            if (_seat < 0) return;
            Desk.View.SetPhoto(_seat, null);
            CardPhotos.Apply(_seat, null);
            _photoHint.text = "";
        }

        void OnPhotoChanged(int seat)
        {
            if (seat >= 0 && seat < _cardPhotos.Count) ApplyPhoto(seat);
        }

        void ApplyPhoto(int seat)
        {
            Image slot = _cardPhotos[seat];
            if (slot == null) return;
            Sprite photo = CardPhotos.SpriteFor(seat);
            slot.sprite = photo;
            slot.color = photo != null ? Color.white : new Color(1f, 1f, 1f, 0.12f);
        }

        void OnLogged(string line)
        {
            _history += (_history.Length > 0 ? "\n" : "") + line;
            if (_history.Length > 4000) _history = _history.Substring(_history.Length - 4000);
            if (_log != null) _log.text = _history;
        }

        /// <summary>Сказанное вслух — в ту же ленту, но заметнее.</summary>
        /// <summary>Состояние сменилось — списки пересобрать заново.</summary>
        void OnChanged()
        {
            _tradesSeen = -1;
            _plotsShown = -1;
        }

        /// <summary>Свои адреса — чтобы продиктовать их гостям.</summary>
        static string Addresses()
        {
            var found = new List<string>();
            foreach (var host in System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName()))
                if (host.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                    found.Add(host.ToString());
            return found.Count > 0 ? string.Join(", ", found) : "127.0.0.1";
        }

        /// <summary>
        /// Подписаться на банк — на ленту ходов и на чат.
        ///
        /// Банк заводится в своём Awake, а порядок между объектами сцены Unity
        /// не обещает: если он опоздал к нашему Start, лента и чат молчали бы
        /// всю партию. Поэтому пробуем снова, пока не выйдет.
        /// </summary>
        Net.Table _hookedTo;

        void HookTable()
        {
            if (_hookedTo == Net.Table.Instance) return;

            if (_hookedTo != null)
            {
                _hookedTo.Logged -= OnLogged;
                _hookedTo.Changed -= OnChanged;
            }

            _hookedTo = Net.Table.Instance;
            if (_hookedTo == null) return;

            _hookedTo.Logged += OnLogged;
            _hookedTo.Changed += OnChanged;
        }

        /// <summary>
        /// Обрезать строку по числу байтов, а не букв.
        ///
        /// Сетевая строка держит байты, а русская буква весит два: сотня
        /// букв не влезала в поле на 128 байт, и отправка падала с ошибкой,
        /// не сказав ни слова.
        /// </summary>
        static string Fit(string text, int bytes)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (System.Text.Encoding.UTF8.GetByteCount(text) <= bytes) return text;

            int cut = text.Length;
            while (cut > 0 && System.Text.Encoding.UTF8.GetByteCount(text, 0, cut) > bytes)
                cut--;
            return text.Substring(0, cut);
        }

        /// <summary>Отправить написанное в чат и очистить строку.</summary>
        /// <summary>В каком кадре уже отправляли — Enter дёргает и onSubmit,
        /// и onEndEdit, а сказать надо один раз.</summary>
        int _saidFrame = -1;

        void Say()
        {
            if (_chat == null || _saidFrame == Time.frameCount) return;

            string words = _chat.text == null ? "" : _chat.text.Trim();
            if (words.Length == 0) return;
            _saidFrame = Time.frameCount;

            _chat.text = "";
            _chat.ActivateInputField();      // чтобы можно было писать дальше

            if (Desk == null) return;
            Desk.Say(words);
        }

        // ------------------------------------------------------------- мелочи

        void Show(RectTransform panel)
        {
            // За стол садимся начисто: снимки списков остались от прошлой
            // партии, а дела в новой те же — по ним перерисовка решала, что
            // ничего не изменилось, и кнопка «НАЧАТЬ ПАРТИЮ» так и оставалась
            // спрятанной с прошлого раза. Без неё партия не начиналась вовсе.
            if (panel == _gamePanel) Forget();

            _lobbyPanel.gameObject.SetActive(panel == _lobbyPanel);
            _creationPanel.gameObject.SetActive(panel == _creationPanel);
            _gamePanel.gameObject.SetActive(panel == _gamePanel);
            if (_placer != null) _placer.Armed = panel == _gamePanel;
        }

        /// <summary>Забыть, что показано: следующая перерисовка соберёт всё заново.</summary>
        void Forget()
        {
            _tradesSeen = -1;
            _suitsSeen = -1;
            _shownCards = -1;
        }

        static int Read(InputField field, int fallback) =>
            int.TryParse(field.text.Trim(), out int value) ? value : fallback;
    }
}
