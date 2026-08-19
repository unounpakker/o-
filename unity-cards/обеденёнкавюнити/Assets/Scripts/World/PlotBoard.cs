using System.Collections.Generic;
using UnityEngine;
using Cards.Core;

namespace Cards.World
{
    /// <summary>
    /// Рисует купленные участки на столе: клетка 1×1 в цвет хозяина.
    ///
    /// Отдельных предметов на участок не заводим — их могут быть сотни. Правила
    /// держат список, а мы его показываем.
    /// </summary>
    public class PlotBoard : MonoBehaviour
    {
        public static PlotBoard Instance { get; private set; }

        /// <summary>Взять доску, а если её в сцене нет — завести.</summary>
        public static PlotBoard Ensure()
        {
            if (Instance != null) return Instance;

            TableFloor table = FindFirstObjectByType<TableFloor>();
            var holder = table != null ? table.gameObject : new GameObject("Участки");
            return holder.AddComponent<PlotBoard>();
        }

        readonly List<GameObject> _tiles = new List<GameObject>();

        /// <summary>Высота плитки над сукном — чтобы не мерцала с полом.</summary>
        const float Lift = 0.02f;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Слепок того, что уже нарисовано — чтобы не перерисовывать
        /// каждый кадр: это мусорило бы предметами и материалами без нужды.</summary>
        int _drawn;

        /// <summary>
        /// Перерисовать всё по правилам.
        ///
        /// me — чьими глазами смотрим: на чужих участках, куда пустили строить,
        /// рисуется светлый островок, чтобы видеть, где тебе можно.
        /// </summary>
        public void Redraw(IReadOnlyList<Plot> plots, IReadOnlyList<Card> cards, int me = -1)
        {
            int signature = Signature(plots, cards) * 31 + me;
            if (signature == _drawn) return;
            _drawn = signature;

            foreach (GameObject tile in _tiles) Destroy(tile);
            _tiles.Clear();
            if (plots == null) return;

            foreach (Plot plot in plots)
            {
                var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tile.name = "Участок " + plot.X + ";" + plot.Z;
                tile.transform.SetParent(transform, false);
                Destroy(tile.GetComponent<BoxCollider>());   // не мешаем лучу

                // Клетка 1×1, середина смещена на половину — как в правилах.
                tile.transform.localPosition = new Vector3(
                    (float)(plot.X + Plot.Side / 2), Lift, (float)(plot.Z + Plot.Side / 2));
                tile.transform.localScale = new Vector3((float)Plot.Side * 0.96f,
                                                        Lift, (float)Plot.Side * 0.96f);

                int colour = plot.Owner;
                if (cards != null)
                    foreach (Card card in cards)
                        if (card.Seat == plot.Owner) { colour = card.Colour; break; }

                Rgb paint = Palette.Get(colour);
                tile.GetComponent<Renderer>().material = TableFloor.Flat(
                    new Color(paint.R / 255f, paint.G / 255f, paint.B / 255f, 1f));

                _tiles.Add(tile);

                // Чужой участок, куда меня пустили: светлый островок посередине.
                if (me < 0 || plot.Owner == me || !plot.Lets(me)) continue;

                var pass = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pass.name = "Пропуск " + plot.X + ";" + plot.Z;
                pass.transform.SetParent(transform, false);
                Destroy(pass.GetComponent<BoxCollider>());
                pass.transform.localPosition = tile.transform.localPosition + Vector3.up * Lift;
                pass.transform.localScale = new Vector3((float)Plot.Side * 0.45f, Lift,
                                                        (float)Plot.Side * 0.45f);
                pass.GetComponent<Renderer>().material =
                    TableFloor.Flat(new Color(0.95f, 0.97f, 1f));
                _tiles.Add(pass);
            }
        }

        /// <summary>Число, которое меняется, если участки сдвинулись, сменили
        /// хозяина, цвет или список пущенных.</summary>
        static int Signature(IReadOnlyList<Plot> plots, IReadOnlyList<Card> cards)
        {
            int hash = 17;
            if (plots != null)
                foreach (Plot plot in plots)
                {
                    hash = hash * 31 + plot.X * 73856093 ^ plot.Z * 19349663 ^ plot.Owner;
                    foreach (int guest in plot.Guests) hash = hash * 31 + guest;
                }
            if (cards != null)
                foreach (Card card in cards) hash = hash * 31 + card.Colour;
            return hash;
        }
    }
}
