using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Cards.Core
{
    /// <summary>
    /// Имя стола вместо адреса.
    ///
    /// Хозяин вешает вывеску: на вопрос «кто тут играет?» его маячок отвечает
    /// именем партии и портом. Гость спрашивает всю сеть разом и получает
    /// список открытых столов — адрес набирать не нужно.
    ///
    /// Ни движка, ни окон: тот же файл работает и в настольной версии, и в
    /// трёхмерной игре.
    /// </summary>
    public static class Sign
    {
        /// <summary>Куда стучаться с вопросом. Отдельно от порта самой игры.</summary>
        public const int Port = 7789;

        /// <summary>Слово в начале — чтобы не спутать с чужими программами.</summary>
        public const string Mark = "cards1";

        public const string Question = Mark + " who";
        public const string Answer = Mark + " table";

        /// <summary>Что за стол нашёлся.</summary>
        public readonly struct Found
        {
            public readonly string Name;      // как хозяин назвал партию
            public readonly string Address;   // куда подключаться
            public readonly int Port;         // на каком порту идёт игра
            public readonly int Players;      // сколько карточек за столом
            public readonly int Guests;       // сколько людей уже сидит

            public Found(string name, string address, int port, int players, int guests)
            {
                Name = name; Address = address; Port = port;
                Players = players; Guests = guests;
            }

            /// <summary>Как стол выглядит в списке. Адрес не пишем: он нужен
            /// машине, а человеку — имя.</summary>
            public override string ToString() =>
                string.Format("{0} — карточек {1}, в игре {2}", Name, Players, Guests);
        }

        /// <summary>Строка ответа хозяина.</summary>
        public static string Describe(string name, int port, int players, int guests) =>
            string.Join("\t", new[]
            {
                Answer, Clean(name), port.ToString(), players.ToString(), guests.ToString(),
            });

        /// <summary>Разобрать ответ. false — это не про нас.</summary>
        public static bool Read(string line, string from, out Found found)
        {
            found = default;
            if (line == null || !line.StartsWith(Answer)) return false;

            string[] p = line.Split('\t');
            if (p.Length < 5) return false;

            int.TryParse(p[2], out int port);
            int.TryParse(p[3], out int players);
            int.TryParse(p[4], out int guests);

            found = new Found(p[1], from, port <= 0 ? Wire.Port : port, players, guests);
            return true;
        }

        static string Clean(string text) => string.IsNullOrWhiteSpace(text)
            ? "Стол" : text.Replace('\t', ' ').Replace('\n', ' ').Trim();
    }

    /// <summary>
    /// Вывеска хозяина: отвечает тем, кто ищет столы в сети.
    ///
    /// Ответ держим готовой строкой и обновляем из нити окна — так маячок не
    /// лезет в правила из своей нити и ничего там не может сломать.
    /// </summary>
    public sealed class Beacon : IDisposable
    {
        readonly UdpClient _ear;
        readonly Thread _listener;

        volatile string _answer;
        volatile bool _closed;

        public Beacon(string name, int gamePort, int players, int guests,
                      int port = Sign.Port)
        {
            _answer = Sign.Describe(name, gamePort, players, guests);

            _ear = new UdpClient();
            _ear.EnableBroadcast = true;
            _ear.ExclusiveAddressUse = false;
            _ear.Client.SetSocketOption(SocketOptionLevel.Socket,
                                        SocketOptionName.ReuseAddress, true);
            _ear.Client.Bind(new IPEndPoint(IPAddress.Any, port));

            _listener = new Thread(Listen) { IsBackground = true, Name = "вывеска" };
            _listener.Start();
        }

        /// <summary>Обновить вывеску: людей за столом прибавилось.</summary>
        public void Update(string name, int gamePort, int players, int guests) =>
            _answer = Sign.Describe(name, gamePort, players, guests);

        void Listen()
        {
            var from = new IPEndPoint(IPAddress.Any, 0);
            while (!_closed)
            {
                byte[] heard;
                try { heard = _ear.Receive(ref from); }
                catch (Exception) { break; }

                string question = Encoding.UTF8.GetString(heard);
                if (!question.StartsWith(Sign.Question)) continue;

                byte[] reply = Encoding.UTF8.GetBytes(_answer);
                try { _ear.Send(reply, reply.Length, from); }
                catch (Exception) { /* спросивший ушёл — не беда */ }
            }
        }

        public void Dispose()
        {
            _closed = true;
            try { _ear.Close(); } catch (Exception) { }
        }
    }

    /// <summary>Поиск столов: спросить сеть и подождать ответов.</summary>
    public static class Search
    {
        /// <summary>
        /// Найти открытые столы.
        ///
        /// Спрашиваем и всю сеть разом, и самих себя: два запуска на одной
        /// машине — обычное дело, а до себя широковещательный вопрос доходит
        /// не везде.
        /// </summary>
        public static List<Sign.Found> Look(int millis = 700, int port = Sign.Port)
        {
            var found = new List<Sign.Found>();
            var seen = new HashSet<string>();

            UdpClient voice = null;
            try
            {
                voice = new UdpClient(0);
                voice.EnableBroadcast = true;
                voice.Client.ReceiveTimeout = 120;

                byte[] question = Encoding.UTF8.GetBytes(Sign.Question);
                foreach (IPAddress where in new[] { IPAddress.Broadcast, IPAddress.Loopback })
                {
                    try { voice.Send(question, question.Length, new IPEndPoint(where, port)); }
                    catch (Exception) { /* эта сторона молчит — спросим другую */ }
                }

                var clock = System.Diagnostics.Stopwatch.StartNew();
                var from = new IPEndPoint(IPAddress.Any, 0);

                while (clock.ElapsedMilliseconds < millis)
                {
                    byte[] heard;
                    try { heard = voice.Receive(ref from); }
                    catch (SocketException) { continue; }   // просто тишина
                    catch (Exception) { break; }

                    string line = Encoding.UTF8.GetString(heard);
                    if (!Sign.Read(line, from.Address.ToString(), out Sign.Found table)) continue;

                    // Один и тот же стол отвечает дважды: на вопрос в сеть — с
                    // сетевого адреса, на вопрос самому себе — с петли. В
                    // списке от этого двоилось, и человек выбирал наугад.
                    // Считаем столом имя с портом, а адрес берём петлевой:
                    // до себя он доходит всегда.
                    string who = table.Name + ":" + table.Port;
                    if (!seen.Add(who))
                    {
                        if (!IPAddress.IsLoopback(from.Address)) continue;

                        for (int i = 0; i < found.Count; i++)
                            if (found[i].Name == table.Name && found[i].Port == table.Port)
                            { found[i] = table; break; }
                        continue;
                    }

                    found.Add(table);
                }
            }
            catch (Exception) { /* сети нет — вернём что есть */ }
            finally { voice?.Close(); }

            return found;
        }

        /// <summary>Найти стол по имени. null — такого в сети нет.</summary>
        public static Sign.Found? ByName(string name, int millis = 700, int port = Sign.Port)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            string wanted = name.Trim();

            foreach (Sign.Found table in Look(millis, port))
                if (string.Equals(table.Name, wanted, StringComparison.OrdinalIgnoreCase))
                    return table;
            return null;
        }
    }
}
