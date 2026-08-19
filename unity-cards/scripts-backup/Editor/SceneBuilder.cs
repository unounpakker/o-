using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cards.Net;
using Cards.UI;
using Cards.World;

namespace Cards.EditorTools
{
    /// <summary>
    /// Сборка игровой сцены: стол, пол, выкладка и интерфейс.
    ///
    /// Собирается сама при первом открытии проекта — искать пункт меню не
    /// нужно. Пересобрать вручную: Tools ▸ Cards ▸ Build Scene.
    ///
    /// Netcode здесь больше нет: сеть — общий слой Cards.Core.Link, тот же,
    /// что у настольной версии. Поэтому ни префабов с номерами, ни
    /// NetworkManager сцене не требуется — всё заводится кодом.
    /// </summary>
    public static class SceneBuilder
    {
        const string SceneFolder = "Assets/Scenes";
        const string ScenePath = SceneFolder + "/CardsGame.unity";

        /// <summary>Первый запуск: если сцены ещё нет — собрать и открыть.</summary>
        [InitializeOnLoadMethod]
        static void AutoBuildOnce()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (File.Exists(ScenePath) && !Stale()) return;

                Build(openAfter: true, ask: false);
                Debug.Log("[Карточки] Сцена собрана автоматически: " + ScenePath +
                          "\nЖми Play — появится лобби. Интерфейс строится кодом, " +
                          "поэтому вне Play сцена выглядит пустой, это нормально.");
            };
        }

        [MenuItem("Tools/Cards/Build Scene")]
        public static void BuildFromMenu() => Build(openAfter: true, ask: true);

        /// <summary>
        /// Осталась ли сцена от прежней сети.
        ///
        /// Netcode из игры убран, и объекты вроде NetworkManager и Банка в
        /// сцене остались без скриптов: она уже не заведётся. Такую сцену
        /// пересобираем сами, не дожидаясь просьбы.
        /// </summary>
        static bool Stale()
        {
            string text;
            try { text = File.ReadAllText(ScenePath); }
            catch (IOException) { return false; }

            bool old = text.Contains("NetworkManager") || text.Contains("NetworkObject");
            if (old) Debug.Log("[Карточки] Сцена осталась от прежней сети — пересобираю.");
            return old;
        }

        static void Build(bool openAfter, bool ask)
        {
            if (ask && !EditorUtility.DisplayDialog("Собрать сцену",
                    "Пересоберу сцену со столом, полом и интерфейсом.\n" +
                    "Текущая сцена будет закрыта — несохранённое пропадёт.",
                    "Собрать", "Отмена"))
                return;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                                                      NewSceneMode.Single);

            // --- стол: правила, сеть и ходы ---
            new GameObject("Стол").AddComponent<Table>();

            // --- пол, выкладка, доски и камера чипов ---
            var floor = new GameObject("Сукно");
            floor.AddComponent<TableFloor>();
            floor.AddComponent<DominoPlacer>();
            floor.AddComponent<Cards.ChipTools.ChipScanner>();
            floor.AddComponent<PlotBoard>();
            floor.AddComponent<WorkerBoard>();
            floor.AddComponent<PieceYard>();

            // --- интерфейс ---
            new GameObject("Интерфейс").AddComponent<GameUi>();

            Directory.CreateDirectory(SceneFolder);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AddSceneToBuild(ScenePath);

            if (openAfter) EditorSceneManager.OpenScene(ScenePath);
        }

        static void AddSceneToBuild(string path)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(
                EditorBuildSettings.scenes);
            foreach (EditorBuildSettingsScene existing in scenes)
                if (existing.path == path) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
