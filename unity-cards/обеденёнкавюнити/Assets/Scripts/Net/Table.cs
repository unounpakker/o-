using System;
using System.Collections.Generic;
using UnityEngine;
using Cards.Core;

namespace Cards.Net
{
    /// <summary>
    /// Стол, за которым играет эта игра.
    ///
    /// Тот же смысл, что и в настольной версии: игра не знает, играем мы сами
    /// с собой, держим партию для других или сидим гостем. Правила считает
    /// хозяин, остальные просят его о ходах и показывают присланное.
    ///
    /// Netcode здесь больше нет: сеть — общий слой Cards.Core.Link, тот же,
    /// что у настольной версии. Поэтому за одним столом могут сидеть и окно с
    /// кнопками, и трёхмерная игра.
    /// </summary>
    public sealed class Table : MonoBehaviour
    {
        public static Table Instance { get; private set; }

        Game _game;
        Host _host;
        Guest _guest;

        /// <summary>На что смотреть при отрисовке. null — партии ещё нет.</summary>
        public Game View => _guest != null ? _guest.Table : _game;

        public bool Ready => View != null && View.Cards.Count > 0;

        /// <summary>Наши ли правила. У гостя — чужие.</summary>
        public bool Mine => _guest == null;

        /// <summary>Держим ли мы партию для других.</summary>
        public bool Hosting => _host != null;

        /// <summary>Какой карточкой играем. У гостя её выдаёт хозяин.</summary>
        public int Seat
        {
            get => _guest != null ? _guest.Seat : _seat;
            set { if (_guest == null) Sit(value); }
        }

        int _seat = -1;

        /// <summary>Закреплена ли карточка намертво. У гостя — да.</summary>
        public bool Bound => _guest != null;

        /// <summary>Запись в ленту.</summary>
        public event Action<string> Logged;

        /// <summary>Состояние сменилось — пора перерисоваться.</summary>
        public event Action Changed;

        /// <summary>Что пришло помимо правил: высота и наклон брусков.</summary>
        public event Action<string, string> Heard;

        void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void OnDestroy()
        {
            Leave();
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------ начало

        /// <summary>
        /// Своя партия. open — пускать ли гостей по сети.
        ///
        /// Не Start: у Unity это своё слово, и метод с таким именем она пробует
        /// звать сама, ругаясь на каждый его довесок.
        /// </summary>
        public bool Open(Settings rules, IList<string> names, IList<string> serials,
                          IList<int> tradeOwners, bool open, int port, out string problem,
                          string tableName = null)
        {
            Leave();

            _game = Game.Create(rules, new List<string>(names), out problem, null,
                                serials == null ? null : new List<string>(serials),
                                tradeOwners == null ? null : new List<int>(tradeOwners));
            if (_game == null) return false;

            _game.Logged += Note;

            if (open)
            {
                try { _host = new Host(_game, port); }
                catch (Exception error)
                {
                    problem = "Не вышло открыть порт " + port + ": " + error.Message;
                    _game = null;
                    return false;
                }
                _host.Note += Note;
                _host.Heard += (tag, body) => Heard?.Invoke(tag, body);

                // Вывеска: под этим именем стол видно гостям в сети.
                string sign = string.IsNullOrWhiteSpace(tableName)
                    ? SystemInfo.deviceName : tableName.Trim();
                if (!_host.Announce(sign))
                    Note("Имя стола занято другой игрой — подключаться придётся по адресу.");
            }

            Sit(0);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Сесть гостем за чужой стол.</summary>
        public bool Join(string address, int port, string name, out string problem)
        {
            Leave();

            var guest = new Guest();
            if (!guest.Connect(address, name, out problem, port))
            {
                guest.Dispose();
                return false;
            }

            // Подключиться мало — надо дождаться самой партии. Молчит стол —
            // значит попали не туда, и лучше сказать это сразу, чем показать
            // пустую выдуманную игру на одну карточку.
            if (!guest.WaitForTable())
            {
                problem = "стол не ответил — хозяин не прислал партию";
                guest.Dispose();
                return false;
            }

            _guest = guest;
            _guest.Note += Note;
            _guest.Changed += () => Changed?.Invoke();
            _guest.Heard += (tag, body) => Heard?.Invoke(tag, body);
            return true;
        }

        public void Leave()
        {
            _host?.Dispose();
            _guest?.Dispose();
            _host = null;
            _guest = null;
            _game = null;
            _seat = -1;
        }

        // -------------------------------------------------------------- ходы

        /// <summary>Сделать ход. У гостя — попросить хозяина.</summary>
        public Result Do(Move move)
        {
            if (_guest != null)
            {
                _guest.Send(move);
                return Result.Done("");        // ответ придёт вместе с состоянием
            }

            if (_game == null) return Result.Fail("Партия ещё не начата.");

            Result result = move.Apply(_game);
            if (!result.Ok) Note("не вышло: " + result.Message);
            _host?.Spread();
            Changed?.Invoke();
            return result;
        }

        /// <summary>Сесть за карточку. У гостя щелчок — просьба к хозяину.</summary>
        public void Sit(int seat)
        {
            if (_guest != null) { _guest.Claim(seat); return; }

            // Занятую гостем карточку хозяин не отбирает: иначе двое ходили бы
            // одной, а гость об этом даже не узнал бы.
            if (_host != null && _host.GuestSits(seat))
            {
                Note("За этой карточкой уже сидит гость.");
                return;
            }

            _seat = seat;
            if (_host != null) _host.HostSeat = seat;
        }

        public void Say(string words)
        {
            if (_guest != null) { _guest.Say(words); return; }

            string line = _host != null ? "Хозяин: " + words : "Я: " + words;
            Logged?.Invoke(line);
            _host?.Broadcast("log", line);
        }

        /// <summary>Своё сообщение поверх правил — высота брусков и наклон.</summary>
        public void Tell(string tag, string body)
        {
            if (_guest != null) { _guest.Send(tag, body); return; }
            _host?.Broadcast(tag, body);
        }

        void Update()
        {
            // Перерисовываем только когда правда что-то было: иначе окно
            // перестраивало бы списки на каждый кадр.
            if (_host != null && _host.Pump()) Changed?.Invoke();
            _guest?.Pump();
        }

        void Note(string line) => Logged?.Invoke(line);

        /// <summary>Деньги строкой — чтобы не тянуть Core в каждый файл вида.</summary>
        public static string Money(long value) => Core.Money.Format(value);
    }
}
