using UnityEngine;
using Cards.Core;

namespace Cards.World
{
    /// <summary>
    /// Брусок дженги на столе.
    ///
    /// Сетевого в нём больше ничего нет: у хозяина брусок падает по-настоящему,
    /// а гостям его положение приезжает отдельным сообщением — правила про
    /// высоту и наклон не знают и знать не должны.
    /// </summary>
    public class DominoPiece : MonoBehaviour
    {
        /// <summary>Номер бруска в правилах: по нему его узнают все стороны.</summary>
        public int Id { get; private set; } = -1;

        public int Seat { get; private set; }
        public Core.Pose Pose { get; private set; }

        /// <summary>Что это за предмет: брусок, плита, столб.</summary>
        public Core.Kind Kind { get; private set; }

        // Те же пропорции, что в ядре: Placed.Width / Thickness / Length.
        public const float Width = 0.25f;
        public const float Thickness = 0.15f;
        public const float Length = 0.75f;

        /// <summary>
        /// Размеры бруска в каждом из трёх положений.
        ///
        ///   плашмя  — широкой стороной вниз, самый низкий;
        ///   на боку — на узкой длинной грани, повыше;
        ///   торчком — на попа, длина уходит вверх.
        /// </summary>
        public static Vector3 SizeFor(Core.Pose pose) => SizeFor(Core.Kind.Brick, pose);

        /// <summary>Размеры любого предмета: свои у каждого, из лавки.</summary>
        public static Vector3 SizeFor(Core.Kind kind, Core.Pose pose)
        {
            Thing thing = Stuffs.Get(kind);
            float w = (float)thing.Width, h = (float)thing.Height, l = (float)thing.Length;

            if (pose == Core.Pose.Upright) return new Vector3(w, l, h);
            if (pose == Core.Pose.Edge) return new Vector3(h, w, l);
            return new Vector3(w, h, l);
        }

        /// <summary>След бруска на столе — по нему считается «то же место».</summary>
        public static float ReachFor(Core.Kind kind, Core.Pose pose) =>
            (float)Stuffs.ReachOf(kind, pose);

        /// <summary>Цвета мест — те же, что на карточках.</summary>
        public static readonly Color[] SeatColors =
        {
            new Color(0.23f, 0.51f, 0.96f), new Color(0.94f, 0.27f, 0.27f),
            new Color(0.13f, 0.77f, 0.37f), new Color(0.92f, 0.70f, 0.03f),
            new Color(0.66f, 0.33f, 0.97f), new Color(0.02f, 0.71f, 0.83f),
            new Color(0.98f, 0.45f, 0.09f), new Color(0.93f, 0.28f, 0.60f),
            new Color(0.58f, 0.64f, 0.72f), new Color(0.52f, 0.80f, 0.09f),
        };

        Transform _look;          // что видно
        BoxCollider _shape;       // чем упирается
        Rigidbody _body;          // чем падает
        Renderer _skin;
        Color _paint;

        /// <summary>Тяжесть считает только хозяин; гостю брусок присылают.</summary>
        public bool Heavy
        {
            get => _body != null && !_body.isKinematic;
            set { if (_body != null) _body.isKinematic = !value; }
        }

        /// <summary>Собрать брусок: вид, коллайдер, тело.</summary>
        public void Build(int id, int seat, Core.Pose pose, bool heavy,
                          Core.Kind kind = Core.Kind.Brick)
        {
            Id = id;
            Seat = seat;
            Pose = pose;
            Kind = kind;

            if (_look == null)
            {
                var look = GameObject.CreatePrimitive(PrimitiveType.Cube);
                look.name = "Брусок";
                look.transform.SetParent(transform, false);
                Destroy(look.GetComponent<BoxCollider>());   // свой коллайдер на корне
                _skin = look.GetComponent<Renderer>();
                _paint = PaintFor(kind);
                _skin.material = TableFloor.Flat(_paint);
                _look = look.transform;
            }

            if (_shape == null) _shape = gameObject.AddComponent<BoxCollider>();
            _shape.material = Wood;
            _shape.contactOffset = 0.003f;

            if (_body == null) _body = gameObject.AddComponent<Rigidbody>();
            _body.mass = 0.4f;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // Брусок торчком высокий и тонкий: решателю по умолчанию не хватает
            // шагов, и он сам себя роняет.
            _body.solverIterations = 20;
            _body.solverVelocityIterations = 6;

            // Если тела чуть пересеклись, Unity расталкивает их рывком до
            // 10 м/с — башня разлетается от касания. Метр в секунду мягче.
            _body.maxDepenetrationVelocity = 1f;
            _body.linearDamping = 0.4f;
            _body.angularDamping = 1.2f;
            _body.sleepThreshold = 0.02f;
            Heavy = heavy;

            Shape();
            Paint();
        }

        /// <summary>Подогнать размеры под положение.</summary>
        void Shape()
        {
            Vector3 size = SizeFor(Kind, Pose);
            if (_look != null) _look.localScale = size;
            if (_shape != null) _shape.size = size;

            Transform mark = transform.Find("Хозяин");
            if (mark == null) return;
            mark.localPosition = new Vector3(0f, -size.y * 0.45f, 0f);
            mark.localScale = new Vector3(size.x * 1.1f, size.y * 0.16f, size.z * 1.06f);
        }

        /// <summary>Тонкая подложка цвета хозяина — видно, кто выложил.</summary>
        void Paint()
        {
            Transform mark = transform.Find("Хозяин");
            if (mark == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Хозяин";
                go.transform.SetParent(transform, false);
                Destroy(go.GetComponent<BoxCollider>());
                mark = go.transform;
            }
            mark.GetComponent<Renderer>().material =
                TableFloor.Flat(SeatColors[Mathf.Abs(Seat) % SeatColors.Length]);
            Shape();
        }

        /// <summary>Подсветить брусок под курсором.</summary>
        public void Highlight(bool on)
        {
            if (_skin == null) return;
            _skin.material.color = on ? Color.Lerp(_paint, Color.white, 0.55f) : _paint;
        }

        /// <summary>Поставить брусок и дать ему улечься.</summary>
        public void PutAt(Vector3 spot, float floor, float yaw)
        {
            float half = SizeFor(Kind, Pose).y / 2f;
            transform.position = new Vector3(spot.x, floor + half + 0.001f, spot.z);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Rest();
        }

        /// <summary>Положение целиком — так его присылает хозяин гостю.</summary>
        public void PutExactly(Vector3 place, Quaternion turn)
        {
            transform.position = place;
            transform.rotation = turn;
            Rest();
        }

        void Rest()
        {
            if (_body == null) return;
            _body.linearVelocity = Vector3.zero;
            _body.angularVelocity = Vector3.zero;
            if (!_body.isKinematic) _body.Sleep();
        }

        /// <summary>
        /// Дожать успокоение: решатель каждый кадр чуть двигает стопку и не
        /// даёт ей уснуть. Еле шевелится полсекунды — укладываем спать.
        /// </summary>
        float _quiet;

        void FixedUpdate()
        {
            if (_body == null || _body.isKinematic || _body.IsSleeping()) return;

            bool still = _body.linearVelocity.sqrMagnitude < 0.0009f &&
                         _body.angularVelocity.sqrMagnitude < 0.0025f;

            _quiet = still ? _quiet + Time.fixedDeltaTime : 0f;
            if (_quiet < 0.5f) return;

            Rest();
            _quiet = 0f;
        }

        /// <summary>Свой цвет у каждого предмета — чтобы отличать на столе.</summary>
        static Color PaintFor(Core.Kind kind)
        {
            switch (kind)
            {
                case Core.Kind.Slab:  return new Color(0.72f, 0.72f, 0.70f);   // камень
                case Core.Kind.Post:  return new Color(0.62f, 0.47f, 0.32f);
                case Core.Kind.Roof:  return new Color(0.72f, 0.33f, 0.26f);
                case Core.Kind.Beam:  return new Color(0.78f, 0.62f, 0.38f);
                case Core.Kind.Tree:  return new Color(0.24f, 0.55f, 0.28f);
                case Core.Kind.Fence: return new Color(0.66f, 0.56f, 0.40f);
                case Core.Kind.Lamp:  return new Color(0.93f, 0.86f, 0.45f);
                case Core.Kind.Stone: return new Color(0.52f, 0.53f, 0.55f);
                case Core.Kind.Sign:  return new Color(0.35f, 0.45f, 0.70f);
                default:              return new Color(0.85f, 0.68f, 0.42f);   // дерево
            }
        }

        /// <summary>Дерево по дереву: цепкое и без отскока.</summary>
        static PhysicsMaterial _wood;

        public static PhysicsMaterial Wood
        {
            get
            {
                if (_wood != null) return _wood;
                _wood = new PhysicsMaterial("Дерево")
                {
                    staticFriction = 0.95f,
                    dynamicFriction = 0.8f,
                    bounciness = 0f,
                    frictionCombine = PhysicsMaterialCombine.Maximum,
                    bounceCombine = PhysicsMaterialCombine.Minimum,
                };
                return _wood;
            }
        }
    }
}
