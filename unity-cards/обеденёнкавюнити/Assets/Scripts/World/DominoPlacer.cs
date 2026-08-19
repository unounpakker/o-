using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Cards.Core;
using Cards.Net;

namespace Cards.World
{
    /// <summary>
    /// Выкладка брусков на стол — как в дженге.
    ///
    ///   левая кнопка  — положить брусок из руки;
    ///   правая        — забрать брусок, на который навёл;
    ///   R или колесо  — повернуть на 90°;
    ///   V             — сменить положение: лёжа, на боку, торчком;
    ///   Q и E         — опустить и поднять перед выкладкой;
    ///   Shift         — прилипание к сетке (без него — куда угодно).
    ///
    /// Наводить можно и на пол, и на уже выложенный брусок: под курсором он
    /// подсвечивается, и новый ляжет прямо на него.
    ///
    /// Строить можно только на своём участке: призрак краснеет над чужой и
    /// ничьей землёй.
    /// </summary>
    public class DominoPlacer : MonoBehaviour
    {
        [Header("Шаг прилипания, метры. 0 — без сетки")]
        public float snap = 0.25f;   // ширина бруска — башня складывается ровно

        /// <summary>Ставим свободно, куда указала мышь. Сетка — на Shift.</summary>
        public bool freeHand = true;

        public bool Armed { get; set; } = true;

        /// <summary>Что кладём мышкой: бруски, участки или человечков.</summary>
        public enum Mode { Dominoes, Plots, Workers }

        public Mode Placing { get; set; } = Mode.Dominoes;

        /// <summary>Кого из своих работников ставим. -1 — никого не выбрали.</summary>
        public int Worker { get; set; } = -1;

        /// <summary>Кому раздаём разрешения на участки.</summary>
        public int Guest { get; set; } = -1;

        /// <summary>Как положим брусок. Меняется клавишей V.</summary>
        public Core.Pose Pose { get; set; } = Core.Pose.Flat;

        /// <summary>Что кладём: брусок, плита, столб. Меняется в панели дел.</summary>
        public Core.Kind Kind { get; set; } = Core.Kind.Brick;

        /// <summary>Насколько поднят брусок над опорой перед выкладкой.</summary>
        public float Lift { get; private set; }

        /// <summary>Выше этого поднимать незачем — брусок просто улетит.</summary>
        public const float MostLift = 2f;

        float _yaw;
        Transform _ghost;
        Renderer _ghostSkin;
        DominoPiece _aimed;

        Table Table => Net.Table.Instance;

        int Seat => Table == null ? -1 : Table.Seat;

        /// <summary>Повернуть то, что кладём. Тем же пользуются кнопки на
        /// телефоне: клавиш там нет.</summary>
        public void Turn(float degrees) => _yaw += degrees;

        /// <summary>Поднять или опустить брусок перед укладкой.</summary>
        public void Raise(float metres) =>
            Lift = Mathf.Clamp(Lift + metres, 0f, MostLift);

        void Update()
        {
            if (!Armed || Table == null || !Table.Ready) { HideGhost(); return; }
            if (Seat < 0) { HideGhost(); return; }
            if (OverInterface()) { HideGhost(); return; }

            Camera view = TableFloor.Instance != null ? TableFloor.Instance.View : Camera.main;
            if (view == null) { HideGhost(); return; }

            Ray ray = view.ScreenPointToRay(InputBridge.MousePosition);
            if (!TableFloor.Surface.Raycast(ray, out float distance)) { HideGhost(); return; }
            Vector3 hit = ray.GetPoint(distance);

            if (Placing == Mode.Plots)
            {
                int x = Mathf.FloorToInt(hit.x / (float)Plot.Side);
                int z = Mathf.FloorToInt(hit.z / (float)Plot.Side);
                ShowPlotGhost(x, z);

                // Shift превращает покупку в раздачу разрешений.
                if (InputBridge.ShiftHeld)
                {
                    if (InputBridge.LeftClick) Table.Do(Move.AllowOnPlot(Seat, x, z, Guest));
                    if (InputBridge.RightClick) Table.Do(Move.ForbidOnPlot(Seat, x, z, Guest));
                    return;
                }

                if (InputBridge.LeftClick) Table.Do(Move.BuyPlot(Seat, x, z));
                if (InputBridge.RightClick) Table.Do(Move.SellPlot(Seat, x, z));
                return;
            }

            if (Placing == Mode.Workers)
            {
                Vector3 stand = Snap(hit);
                ShowWorkerGhost(stand);

                if (Worker < 0) return;
                if (InputBridge.LeftClick)
                    Table.Do(Move.MoveWorker(Seat, Worker, new Spot(stand.x, stand.z), true));
                if (InputBridge.RightClick)
                    Table.Do(Move.MoveWorker(Seat, Worker, new Spot(stand.x, stand.z), false));
                return;
            }

            if (InputBridge.RotatePressed) Turn(90f);
            if (InputBridge.StandPressed) Pose = Poses.Next(Pose);
            float wheel = InputBridge.Scroll;
            if (Mathf.Abs(wheel) > 0.01f) _yaw += 90f * Mathf.Sign(wheel);

            if (InputBridge.RaisePressed) Raise(0.05f);
            if (InputBridge.LowerPressed) Raise(-0.05f);

            Aim(ray, out Vector3 point, out float rest, out DominoPiece aimed);
            Highlight(aimed);

            point = Snap(point);
            ShowGhost(point, rest);

            if (InputBridge.LeftClick)
                Table.Do(Move.Place(Seat, new Spot(point.x, point.z),
                                    Mathf.RoundToInt(Mathf.Repeat(_yaw, 360f)), Pose, Kind));

            if (InputBridge.RightClick)
            {
                // Снимаем именно тот брусок, на который навели: в одном месте
                // их может лежать несколько.
                if (aimed != null && aimed.Id >= 0) Table.Do(Move.PickUpPiece(Seat, aimed.Id));
                else Table.Do(Move.PickUp(Seat, new Spot(point.x, point.z)));
            }
        }

        /// <summary>
        /// Куда указывает мышь.
        ///
        /// point — точка на столе под курсором, rest — высота опоры под ней:
        /// пол, верх башни или та грань бруска, в которую упёрся луч.
        /// </summary>
        void Aim(Ray ray, out Vector3 point, out float rest, out DominoPiece aimed)
        {
            aimed = null;
            point = Vector3.zero;
            rest = 0f;

            if (Physics.Raycast(ray, out RaycastHit touch, 200f))
            {
                aimed = touch.collider.GetComponentInParent<DominoPiece>();
                if (aimed != null)
                {
                    point = new Vector3(touch.point.x, 0f, touch.point.z);

                    // Опора — верх того бруска, в который упёрлись: в бок ткнуть
                    // можно, а положить брусок на воздух сбоку — нет.
                    Vector3 at = aimed.transform.position;
                    rest = at.y + DominoPiece.SizeFor(aimed.Kind, aimed.Pose).y / 2f;
                    return;
                }
            }

            if (TableFloor.Surface.Raycast(ray, out float distance)) point = ray.GetPoint(distance);
            point.y = 0f;
            rest = PieceYard.Ensure().TopAt(point);
        }

        void Highlight(DominoPiece piece)
        {
            if (_aimed == piece) return;
            if (_aimed != null) _aimed.Highlight(false);
            _aimed = piece;
            if (_aimed != null) _aimed.Highlight(true);
        }

        /// <summary>
        /// Стоит ли курсор над интерфейсом.
        ///
        /// Спрашиваем не EventSystem, а сам луч по канвасу: при новой системе
        /// ввода IsPointerOverGameObject без номера указателя врёт.
        /// </summary>
        bool OverInterface()
        {
            if (EventSystem.current == null) return false;

            _pointer ??= new PointerEventData(EventSystem.current);
            _pointer.position = InputBridge.MousePosition;

            _under.Clear();
            EventSystem.current.RaycastAll(_pointer, _under);
            return _under.Count > 0;
        }

        PointerEventData _pointer;
        readonly List<RaycastResult> _under = new List<RaycastResult>();

        Vector3 Snap(Vector3 point)
        {
            point.y = 0f;
            bool grid = freeHand ? InputBridge.ShiftHeld : !InputBridge.ShiftHeld;
            if (snap <= 0f || !grid) return point;
            point.x = Mathf.Round(point.x / snap) * snap;
            point.z = Mathf.Round(point.z / snap) * snap;
            return point;
        }

        /// <summary>Пустят ли меня строить в этой точке — как в правилах.</summary>
        bool MyGround(Vector3 point)
        {
            Game game = Table == null ? null : Table.View;
            if (game == null) return false;

            Plot plot = game.PlotUnder(new Spot(point.x, point.z));
            return plot != null && plot.Lets(Seat);
        }

        void ShowGhost(Vector3 point, float rest)
        {
            MakeGhost();

            _ghost.gameObject.SetActive(true);
            Vector3 size = DominoPiece.SizeFor(Kind, Pose);
            _ghost.localScale = size;
            _ghost.position = point + Vector3.up * (rest + Lift + size.y / 2f + 0.01f);
            _ghost.rotation = Quaternion.Euler(0f, _yaw, 0f);

            // Красный — либо руки пусты, либо земля не своя.
            Card mine = Table.View.At(Seat);
            bool canPlace = mine != null && mine.Has(Kind) > 0 && MyGround(point);
            _ghostSkin.material.color = canPlace
                ? new Color(1f, 1f, 1f, 0.45f)
                : new Color(1f, 0.35f, 0.35f, 0.35f);
        }

        /// <summary>Призрак человечка — столбик под курсором.</summary>
        void ShowWorkerGhost(Vector3 point)
        {
            MakeGhost();

            _ghost.gameObject.SetActive(true);
            _ghost.localScale = new Vector3(0.16f, 0.5f, 0.16f);
            _ghost.position = point + Vector3.up * 0.25f;
            _ghost.rotation = Quaternion.identity;

            _ghostSkin.material.color = Worker >= 0 && MyGround(point)
                ? new Color(0.6f, 0.9f, 1f, 0.45f)
                : new Color(1f, 0.35f, 0.35f, 0.35f);
        }

        /// <summary>Призрак участка — клетка 1×1 под курсором.</summary>
        void ShowPlotGhost(int x, int z)
        {
            MakeGhost();

            _ghost.gameObject.SetActive(true);
            _ghost.localScale = new Vector3((float)Plot.Side * 0.96f, 0.04f,
                                            (float)Plot.Side * 0.96f);
            _ghost.position = new Vector3((float)(x + Plot.Side / 2), 0.05f,
                                          (float)(z + Plot.Side / 2));
            _ghost.rotation = Quaternion.identity;

            Plot plot = Table.View.PlotAt(x, z);
            bool free = plot == null;
            bool mine = plot != null && plot.Owner == Seat;

            _ghostSkin.material.color =
                InputBridge.ShiftHeld ? (mine ? new Color(0.5f, 0.7f, 1f, 0.5f)
                                             : new Color(1f, 0.35f, 0.35f, 0.35f))
                : free ? new Color(0.5f, 1f, 0.5f, 0.45f)
                       : new Color(1f, 0.35f, 0.35f, 0.35f);
        }

        void MakeGhost()
        {
            if (_ghost != null) return;

            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Призрак";
            Destroy(go.GetComponent<BoxCollider>());
            _ghostSkin = go.GetComponent<Renderer>();
            _ghostSkin.material = TableFloor.Flat(new Color(1f, 1f, 1f, 0.45f));
            _ghost = go.transform;
        }

        void HideGhost()
        {
            if (_ghost != null) _ghost.gameObject.SetActive(false);
        }

        void OnDisable()
        {
            HideGhost();
            Highlight(null);
        }
    }
}
