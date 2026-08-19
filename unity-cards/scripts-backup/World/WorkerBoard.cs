using System.Collections.Generic;
using UnityEngine;
using Cards.Core;

namespace Cards.World
{
    /// <summary>
    /// Человечки на столе: ножка, тело и голова в цвет хозяина.
    ///
    /// Как и участки, отдельных сетевых предметов не требуют: правила держат
    /// список, а мы его показываем.
    /// </summary>
    public class WorkerBoard : MonoBehaviour
    {
        public static WorkerBoard Instance { get; private set; }

        public static WorkerBoard Ensure()
        {
            if (Instance != null) return Instance;

            TableFloor table = FindFirstObjectByType<TableFloor>();
            var holder = table != null ? table.gameObject : new GameObject("Человечки");
            return holder.AddComponent<WorkerBoard>();
        }

        readonly List<GameObject> _figures = new List<GameObject>();

        // Размер человечка: чуть выше бруска, поставленного торчком.
        const float Foot = 0.10f;
        const float Body = 0.30f;
        const float Head = 0.14f;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        int _drawn;

        /// <summary>Перерисовать всех, кто выставлен на стол.</summary>
        public void Redraw(IReadOnlyList<Worker> workers, IReadOnlyList<Card> cards)
        {
            int signature = Signature(workers, cards);
            if (signature == _drawn) return;
            _drawn = signature;

            foreach (GameObject figure in _figures) Destroy(figure);
            _figures.Clear();
            if (workers == null) return;

            foreach (Worker worker in workers)
            {
                if (!worker.OnTable) continue;

                int colour = worker.Seat;
                if (cards != null)
                    foreach (Card card in cards)
                        if (card.Seat == worker.Seat) { colour = card.Colour; break; }

                Rgb paint = Palette.Get(colour);
                var tint = new Color(paint.R / 255f, paint.G / 255f, paint.B / 255f, 1f);

                var figure = new GameObject("Человечек " + worker.Id);
                figure.transform.SetParent(transform, false);
                figure.transform.localPosition =
                    new Vector3((float)worker.Where.X, 0f, (float)worker.Where.Z);

                Part(figure.transform, PrimitiveType.Cylinder, tint * 0.7f,
                     new Vector3(0f, Foot / 2f, 0f), new Vector3(0.16f, Foot / 2f, 0.16f));

                Part(figure.transform, PrimitiveType.Capsule, tint,
                     new Vector3(0f, Foot + Body / 2f, 0f), new Vector3(0.14f, Body / 2f, 0.14f));

                Part(figure.transform, PrimitiveType.Sphere, tint * 1.25f,
                     new Vector3(0f, Foot + Body + Head / 2f, 0f),
                     new Vector3(Head, Head, Head));

                // Снаряжение — кубик над головой на каждый предмет: сразу видно,
                // кто снаряжён, а кто с пустыми руками.
                for (int i = 0; i < worker.Items.Count; i++)
                    Part(figure.transform, PrimitiveType.Cube, new Color(0.95f, 0.85f, 0.35f),
                         new Vector3(-0.09f + 0.09f * i, Foot + Body + Head + 0.07f, 0f),
                         new Vector3(0.06f, 0.06f, 0.06f));

                _figures.Add(figure);
            }
        }

        static void Part(Transform parent, PrimitiveType shape, Color tint,
                         Vector3 place, Vector3 size)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = place;
            part.transform.localScale = size;
            Destroy(part.GetComponent<Collider>());        // луч по столу не ловим
            part.GetComponent<Renderer>().material = TableFloor.Flat(tint);
        }

        /// <summary>Число, которое меняется, если человечки сдвинулись,
        /// сменили снаряжение или цвет.</summary>
        static int Signature(IReadOnlyList<Worker> workers, IReadOnlyList<Card> cards)
        {
            int hash = 17;
            if (workers != null)
                foreach (Worker worker in workers)
                {
                    if (!worker.OnTable) continue;
                    hash = hash * 31 + worker.Id;
                    hash = hash * 31 + Mathf.RoundToInt((float)worker.Where.X * 100f);
                    hash = hash * 31 + Mathf.RoundToInt((float)worker.Where.Z * 100f);
                    hash = hash * 31 + worker.Items.Count;
                }
            if (cards != null)
                foreach (Card card in cards) hash = hash * 31 + card.Colour;
            return hash;
        }
    }
}
