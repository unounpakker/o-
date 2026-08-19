using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using Cards.Core;
using Cards.Net;

namespace Cards.World
{
    /// <summary>
    /// Двор брусков: заводит их по правилам и следит за упавшими.
    ///
    /// Правила знают, чей брусок, где он лежит и как повёрнут, но не знают ни
    /// высоты, ни наклона — а рассыпавшаяся башня без них не покажется. Поэтому
    /// хозяин раз в несколько кадров рассылает гостям положение брусков
    /// отдельным сообщением, а гости просто ставят их куда сказано.
    /// </summary>
    public class PieceYard : MonoBehaviour
    {
        public static PieceYard Instance { get; private set; }

        public static PieceYard Ensure()
        {
            if (Instance != null) return Instance;

            TableFloor table = FindFirstObjectByType<TableFloor>();
            var holder = table != null ? table.gameObject : new GameObject("Бруски");
            return holder.AddComponent<PieceYard>();
        }

        /// <summary>Тег сообщения с положением брусков.</summary>
        public const string Tag = "look";

        readonly Dictionary<int, DominoPiece> _pieces = new Dictionary<int, DominoPiece>();
        readonly HashSet<int> _alive = new HashSet<int>();
        readonly List<int> _gone = new List<int>();

        static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

        void Awake() => Instance = this;

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>
        /// К кому подключились слушать. Стол заводится не раньше нас, поэтому
        /// подписываемся не один раз при запуске, а как только он появится.
        /// </summary>
        Table _heardFrom;

        void Hook()
        {
            if (_heardFrom == Table.Instance) return;

            if (_heardFrom != null) _heardFrom.Heard -= OnHeard;
            _heardFrom = Table.Instance;
            if (_heardFrom != null) _heardFrom.Heard += OnHeard;
        }

        void OnDisable()
        {
            if (_heardFrom != null) _heardFrom.Heard -= OnHeard;
            _heardFrom = null;
        }

        /// <summary>Все бруски — чтобы призрак знал высоту кучи под курсором.</summary>
        public IEnumerable<DominoPiece> All => _pieces.Values;

        /// <summary>
        /// Верх башни в этой точке. 0 — место пустое.
        ///
        /// Смотрим туда, где брусок лежит сейчас, а не куда его клали: после
        /// падения это разные места.
        /// </summary>
        public float TopAt(Vector3 point)
        {
            float top = 0f;
            foreach (DominoPiece piece in _pieces.Values)
            {
                if (piece == null) continue;

                Vector3 at = piece.transform.position;
                float reach = DominoPiece.ReachFor(piece.Kind, piece.Pose);
                float dx = at.x - point.x, dz = at.z - point.z;
                if (dx * dx + dz * dz >= reach * reach * 0.81f) continue;

                float height = at.y + DominoPiece.SizeFor(piece.Kind, piece.Pose).y / 2f;
                if (height > top) top = height;
            }
            return top;
        }

        /// <summary>Брусок под этим номером, или null.</summary>
        public DominoPiece ById(int id) =>
            _pieces.TryGetValue(id, out DominoPiece piece) ? piece : null;

        // ------------------------------------------------------------ правила

        /// <summary>
        /// Свести стол с правилами: завести новые бруски и убрать снятые.
        ///
        /// Уже стоящие не трогаем: пересобирать стол целиком значило бы уронить
        /// готовую башню каждый раз, когда кто-то снял один брусок.
        /// </summary>
        public void Follow(Game game, bool heavy, float lift)
        {
            if (game == null) return;

            _alive.Clear();
            foreach (Placed placed in game.Table)
            {
                _alive.Add(placed.Id);
                if (_pieces.ContainsKey(placed.Id)) continue;

                var go = new GameObject(Stuffs.Get(placed.Kind).Name + " " + placed.Id);
                go.transform.SetParent(transform, false);

                DominoPiece piece = go.AddComponent<DominoPiece>();
                piece.Build(placed.Id, placed.Seat, placed.Pose, heavy, placed.Kind);

                var spot = new Vector3((float)placed.Spot.X, 0f, (float)placed.Spot.Z);
                piece.PutAt(spot, TopAt(spot) + lift, placed.Yaw);
                _pieces[placed.Id] = piece;
            }

            _gone.Clear();
            foreach (var pair in _pieces)
                if (!_alive.Contains(pair.Key)) _gone.Add(pair.Key);

            foreach (int id in _gone)
            {
                if (_pieces[id] != null) Destroy(_pieces[id].gameObject);
                _pieces.Remove(id);
            }
        }

        // -------------------------------------------------------- вид по сети

        /// <summary>Как часто хозяин рассказывает гостям про упавшие бруски.</summary>
        public float every = 0.2f;

        float _clock;

        void Update()
        {
            Hook();

            Table table = Table.Instance;
            if (table == null || !table.Hosting || _pieces.Count == 0) return;

            if ((_clock -= Time.deltaTime) > 0f) return;
            _clock = every;

            table.Tell(Tag, Write());
        }

        /// <summary>Положение всех брусков одной строкой.</summary>
        string Write()
        {
            var text = new StringBuilder();
            foreach (var pair in _pieces)
            {
                DominoPiece piece = pair.Value;
                if (piece == null) continue;

                Vector3 at = piece.transform.position;
                Vector3 turn = piece.transform.eulerAngles;

                text.Append(pair.Key).Append('\t')
                    .Append(Number(at.x)).Append('\t')
                    .Append(Number(at.y)).Append('\t')
                    .Append(Number(at.z)).Append('\t')
                    .Append(Number(turn.x)).Append('\t')
                    .Append(Number(turn.y)).Append('\t')
                    .Append(Number(turn.z)).Append('\n');
            }
            return text.ToString();
        }

        /// <summary>Гость: поставить бруски туда, где они у хозяина.</summary>
        void OnHeard(string tag, string body)
        {
            if (tag != Tag) return;

            foreach (string line in body.Split('\n'))
            {
                if (line.Length == 0) continue;
                string[] p = line.Split('\t');
                if (p.Length < 7) continue;
                if (!int.TryParse(p[0], out int id)) continue;

                DominoPiece piece = ById(id);
                if (piece == null) continue;

                piece.PutExactly(
                    new Vector3(Real(p[1]), Real(p[2]), Real(p[3])),
                    Quaternion.Euler(Real(p[4]), Real(p[5]), Real(p[6])));
            }
        }

        static string Number(float value) => value.ToString("0.###", Culture);

        static float Real(string text) =>
            float.TryParse(text, NumberStyles.Float, Culture, out float value) ? value : 0f;
    }
}
