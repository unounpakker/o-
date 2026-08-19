using UnityEngine;

namespace Cards.World
{
    /// <summary>
    /// Пол игры: зелёное сукно, свет и камера над ним. Всё делается кодом,
    /// поэтому в сцене достаточно одного пустого объекта с этим скриптом.
    /// </summary>
    public class TableFloor : MonoBehaviour
    {
        [Header("Размер сукна в метрах")]
        public float size = 12f;

        [Header("Как высоко и под каким углом смотрит камера")]
        public float cameraHeight = 9f;
        public float cameraAngle = 62f;

        /// <summary>Плоскость стола — по ней целятся бруски.</summary>
        public static Plane Surface => new Plane(Vector3.up, Vector3.zero);

        public static TableFloor Instance { get; private set; }

        Camera _camera;
        public Camera View => _camera;

        void Awake()
        {
            Instance = this;
            TunePhysics();
            BuildFloor();
            BuildLight();
            BuildCamera();
        }

        /// <summary>
        /// Настроить тяжесть под мелкие тела.
        ///
        /// Брусок дженги — 15 сантиметров в игровых единицах, а Unity из
        /// коробки считает физику для вещей размером с человека: шаг расчёта
        /// редкий, а «кожа» коллайдера толщиной в сантиметр. На таком масштабе
        /// башня дрожит и разваливается сама.
        /// </summary>
        static void TunePhysics()
        {
            Time.fixedDeltaTime = 0.01f;              // 100 расчётов в секунду
            Physics.defaultContactOffset = 0.003f;    // кожа втрое тоньше
            Physics.defaultSolverIterations = 20;
            Physics.defaultSolverVelocityIterations = 6;
            Physics.sleepThreshold = 0.02f;           // раньше замирают, меньше дрожи
        }

        void BuildFloor()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Сукно";
            floor.transform.SetParent(transform, false);
            floor.transform.localScale = Vector3.one * (size / 10f);   // Plane = 10 м
            floor.GetComponent<Renderer>().material = Flat(new Color(0.09f, 0.35f, 0.22f));

            // Сукно цепкое и без отскока — иначе брусок по нему разъезжается.
            var cloth = floor.GetComponent<Collider>();
            if (cloth != null) cloth.material = DominoPiece.Wood;

            // Тонкая рамка по краю, чтобы поле читалось глазом.
            for (int side = 0; side < 4; side++)
            {
                var edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
                edge.name = "Борт";
                edge.transform.SetParent(transform, false);
                // Коллайдер оставляем: борт держит рассыпавшуюся башню на
                // столе. Прицел идёт по плоскости Surface, ему он не мешает.

                float half = size / 2f;
                bool horizontal = side < 2;
                float shift = side % 2 == 0 ? half : -half;
                // Борт повыше бруска, поставленного торчком, — иначе рассыпанная
                // башня перекатывается через него и уходит со стола.
                edge.transform.localPosition = horizontal
                    ? new Vector3(0f, 0.2f, shift)
                    : new Vector3(shift, 0.2f, 0f);
                edge.transform.localScale = horizontal
                    ? new Vector3(size + 0.4f, 0.4f, 0.2f)
                    : new Vector3(0.2f, 0.4f, size + 0.4f);
                edge.GetComponent<Renderer>().material = Flat(new Color(0.35f, 0.22f, 0.11f));
                edge.GetComponent<Collider>().material = DominoPiece.Wood;
            }
        }

        void BuildLight()
        {
            if (FindFirstObjectByType<Light>() != null) return;
            var light = new GameObject("Свет", typeof(Light));
            light.transform.SetParent(transform, false);
            var component = light.GetComponent<Light>();
            component.type = LightType.Directional;
            component.intensity = 1.05f;
            light.transform.rotation = Quaternion.Euler(52f, -30f, 0f);
        }

        // Куда смотрит камера. Оба угла меняются кнопками и колесом.
        float _yaw;
        float _pitch;
        float _distance;

        /// <summary>Насколько круто можно задирать и опускать взгляд.</summary>
        public const float MinPitch = 12f, MaxPitch = 88f;
        public const float MinDistance = 4f, MaxDistance = 40f;

        void BuildCamera()
        {
            _camera = Camera.main;
            if (_camera == null)
            {
                var go = new GameObject("Камера", typeof(Camera), typeof(AudioListener));
                go.tag = "MainCamera";
                _camera = go.GetComponent<Camera>();
            }
            _camera.transform.SetParent(transform, false);
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.05f, 0.06f, 0.1f);

            _pitch = cameraAngle;
            _distance = cameraHeight / Mathf.Sin(cameraAngle * Mathf.Deg2Rad);
            Aim();
        }

        /// <summary>Повернуть вокруг стола. Плюс — по часовой.</summary>
        public void Turn(float degrees)
        {
            _yaw += degrees;
            Aim();
        }

        /// <summary>Поднять или опустить взгляд.</summary>
        public void Tilt(float degrees)
        {
            _pitch = Mathf.Clamp(_pitch + degrees, MinPitch, MaxPitch);
            Aim();
        }

        /// <summary>Приблизить или отдалить.</summary>
        public void Zoom(float metres)
        {
            _distance = Mathf.Clamp(_distance + metres, MinDistance, MaxDistance);
            Aim();
        }

        /// <summary>Вернуть вид как при запуске.</summary>
        public void ResetView()
        {
            _yaw = 0f;
            _pitch = cameraAngle;
            _distance = cameraHeight / Mathf.Sin(cameraAngle * Mathf.Deg2Rad);
            _look = Vector3.zero;
            Aim();
        }

        /// <summary>Куда смотрит камера. Своя земля лежит у края стола, и в
        /// середину смотреть неудобно — взгляд переводится на неё.</summary>
        Vector3 _look;

        public void LookAt(Vector3 point)
        {
            _look = new Vector3(point.x, 0f, point.z);
            Aim();
        }

        /// <summary>Перевести взгляд на стартовый надел этого места.</summary>
        public void LookAtLand(int seat)
        {
            if (seat < 0) { ResetView(); return; }

            Core.Land.CornerFor(seat, out int left, out int bottom);
            LookAt(new Vector3(left + Core.Land.StartSide / 2f, 0f,
                               bottom + Core.Land.StartSide / 2f));
        }

        /// <summary>Поставить камеру по углам вокруг точки взгляда.</summary>
        void Aim()
        {
            if (_camera == null) return;
            var rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            _camera.transform.position = _look + rotation * new Vector3(0f, 0f, -_distance);
            _camera.transform.rotation = rotation;
        }

        /// <summary>Материал без бликов — работает и на Built-in, и на URP.</summary>
        public static Material Flat(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Standard")
                            ?? Shader.Find("Diffuse");
            var material = new Material(shader);
            material.color = color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.05f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.05f);
            return material;
        }
    }
}
