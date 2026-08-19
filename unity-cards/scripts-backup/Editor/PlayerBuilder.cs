using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Cards.EditorTools
{
    /// <summary>
    /// Сборка игры в отдельную программу.
    ///
    /// Второй редактор на тот же проект Unity не открыть — он держит папку за
    /// собой. Чтобы проверить подключение, нужен второй запуск игры: собираем
    /// её один раз и держим рядом. Редактор при этом остаётся вторым игроком.
    /// </summary>
    public static class PlayerBuilder
    {
        const string Folder = "Builds/Карточки";
        const string Exe = Folder + "/Карточки.exe";

        [MenuItem("Tools/Cards/Собрать и запустить игру %#b")]
        public static void BuildAndRun() => Build(run: true);

        [MenuItem("Tools/Cards/Собрать игру")]
        public static void BuildOnly() => Build(run: false);

        /// <summary>Запустить уже собранную — без пересборки, это быстрее.</summary>
        [MenuItem("Tools/Cards/Запустить собранную игру")]
        public static void RunBuilt()
        {
            if (!File.Exists(Exe))
            {
                Debug.LogWarning("[Карточки] Игра ещё не собрана: " +
                                 "Tools ▸ Cards ▸ Собрать и запустить игру.");
                return;
            }
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = Path.GetFullPath(Exe),
                UseShellExecute = true,
            });
        }

        /// <summary>
        /// Собирать под ту же графику, на которой работает редактор.
        ///
        /// Редактор запускается на DirectX 11, а сборка по умолчанию пробует
        /// сперва DirectX 12 — и на этой машине игра вставала намертво ещё до
        /// появления окна: в её журнале видно, что до графики дело не дошло.
        /// </summary>
        static void UseSameGraphicsAsEditor()
        {
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,
                new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
        }

        /// <summary>
        /// Затащить в сборку шейдеры, которые ищутся по имени.
        ///
        /// Стол, бруски и человечки делаются кодом, а материал им берётся через
        /// Shader.Find. Таких шейдеров сборка не видит: в редакторе всё цветное,
        /// а в собранной игре мир выходит без материалов. Поэтому вносим их в
        /// список «всегда включать».
        /// </summary>
        static void KeepShaders()
        {
            var wanted = new List<string>
            {
                "Universal Render Pipeline/Lit",
                "Universal Render Pipeline/Unlit",
                "Standard",
            };

            var graphics = AssetDatabase.LoadAllAssetsAtPath(
                "ProjectSettings/GraphicsSettings.asset");
            if (graphics.Length == 0) return;

            var settings = new SerializedObject(graphics[0]);
            SerializedProperty list = settings.FindProperty("m_AlwaysIncludedShaders");
            if (list == null) return;

            var already = new HashSet<Object>();
            for (int i = 0; i < list.arraySize; i++)
                already.Add(list.GetArrayElementAtIndex(i).objectReferenceValue);

            foreach (string name in wanted)
            {
                Shader shader = Shader.Find(name);
                if (shader == null || already.Contains(shader)) continue;

                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
                already.Add(shader);
                Debug.Log("[Карточки] В сборку добавлен шейдер: " + name);
            }
            settings.ApplyModifiedProperties();
        }

        static void Build(bool run)
        {
            var scenes = new List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
                if (scene.enabled) scenes.Add(scene.path);

            if (scenes.Count == 0)
            {
                Debug.LogError("[Карточки] Нет сцены для сборки. " +
                               "Собери её: Tools ▸ Cards ▸ Build Scene.");
                return;
            }

            // Собираем начисто.
            //
            // Unity умеет собирать «только скрипты» поверх прежней сборки, и
            // если та была неполной, получается игра без данных: она
            // запускается, доходит до загрузки — и молча гаснет.
            if (Directory.Exists(Folder))
            {
                try { Directory.Delete(Folder, recursive: true); }
                catch (IOException error)
                {
                    Debug.LogError("[Карточки] Не убрать прежнюю сборку — " +
                                   "закрой запущенную игру. " + error.Message);
                    return;
                }
            }
            Directory.CreateDirectory(Folder);

            UseSameGraphicsAsEditor();
            KeepShaders();

            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = Exe,
                target = BuildTarget.StandaloneWindows64,

                // Отладочная сборка: она пишет в журнал всё, что случилось, и
                // показывает ошибки прямо в окне. Пока ловим огрехи — так
                // разбираться быстрее.
                options = BuildOptions.Development |
                          (run ? BuildOptions.AutoRunPlayer : BuildOptions.None),
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log("[Карточки] Игра собрана: " + Path.GetFullPath(Exe) +
                          "\nЗапускай её сколько нужно — каждый запуск это ещё один игрок.");
                return;
            }
            Debug.LogError("[Карточки] Сборка не удалась: " + report.summary.result);
        }
    }
}
