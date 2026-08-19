using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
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

        const string Apk = "Builds/Карточки.apk";
        const string ShopApk = "Builds/Карточки-выкладка.apk";

        /// <summary>Ключ подписи. Лежит рядом с игрой, но не в ней самой:
        /// в сборку ему попадать незачем.</summary>
        const string Keystore =
            @"C:\Users\Expert\Documents\vscode\объедененка\объеденёнкавреале\keys\kartochki.keystore";

        const string KeyAlias = "kartochki";

        /// <summary>
        /// Пароль ключа лежит рядом с ключом, а не в коде.
        ///
        /// Код уходит в общий доступ, ключ — нет. Написать пароль здесь значит
        /// раздать его вместе с исходниками, а подписью может пользоваться
        /// только хозяин игры.
        /// </summary>
        static string Password()
        {
            string note = Path.Combine(Path.GetDirectoryName(Keystore), "пароль.txt");
            if (!File.Exists(note)) return null;

            foreach (string line in File.ReadAllLines(note))
            {
                int colon = line.IndexOf("пароль:", System.StringComparison.Ordinal);
                if (colon < 0) continue;
                return line.Substring(colon + "пароль:".Length).Trim();
            }
            return null;
        }

        /// <summary>Подписать сборку своим ключом: под чужим или временным
        /// магазины обновление не примут.</summary>
        static void SignIt()
        {
            if (!File.Exists(Keystore))
            {
                Debug.LogError("[Карточки] Нет ключа подписи: " + Keystore);
                return;
            }

            string password = Password();
            if (string.IsNullOrEmpty(password))
            {
                Debug.LogError("[Карточки] Не нашёлся пароль ключа рядом с " + Keystore);
                return;
            }

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = Keystore;
            PlayerSettings.Android.keystorePass = password;
            PlayerSettings.Android.keyaliasName = KeyAlias;
            PlayerSettings.Android.keyaliasPass = password;
        }

        [MenuItem("Tools/Cards/Собрать для телефона (APK)")]
        public static void BuildAndroid() => BuildPhone(forShop: false);

        /// <summary>
        /// Сборка на выкладку: без отладки и подписанная своим ключом.
        ///
        /// Отладочная сборка годится, чтобы ловить огрехи у себя, но в магазин
        /// её не берут: она медленнее, пишет лишнее и подписана временным
        /// ключом, под которым обновление уже не выпустить.
        /// </summary>
        [MenuItem("Tools/Cards/Собрать на выкладку (APK)")]
        public static void BuildAndroidRelease() => BuildPhone(forShop: true);

        static void BuildPhone(bool forShop)
        {
            var scenes = Scenes();
            if (scenes == null) return;

            KeepShaders();
            SetUpPhone();
            if (forShop) SignIt();

            Directory.CreateDirectory("Builds");
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = forShop ? ShopApk : Apk,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = forShop ? BuildOptions.None : BuildOptions.Development,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log("[Карточки] Телефонная сборка готова: " +
                          Path.GetFullPath(forShop ? ShopApk : Apk) +
                          "\nПеренеси файл на телефон и открой — он сам предложит установить.");
                return;
            }
            Debug.LogError("[Карточки] Сборка под телефон не удалась: " + report.summary.result);
        }

        const string XcodeFolder = "Builds/Карточки-iOS";

        /// <summary>
        /// Проект Xcode для iPhone и iPad.
        ///
        /// Готовую программу для Apple собирает только Mac: подпись ставит сама
        /// macOS, и обойти это нельзя. Здесь получается заготовка — её
        /// открывают в Xcode на Mac, подписывают своей учётной записью и
        /// ставят на планшет по кабелю.
        /// </summary>
        [MenuItem("Tools/Cards/Собрать для iPhone и iPad (проект Xcode)")]
        public static void BuildIOS()
        {
            var scenes = Scenes();
            if (scenes == null) return;

            KeepShaders();
            SetUpApple();

            Directory.CreateDirectory(XcodeFolder);
            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = XcodeFolder,
                target = BuildTarget.iOS,
                targetGroup = BuildTargetGroup.iOS,
                options = BuildOptions.Development,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result == BuildResult.Succeeded)
            {
                Debug.Log("[Карточки] Проект Xcode готов: " + Path.GetFullPath(XcodeFolder) +
                          "\nОткрой в нём Unity-iPhone.xcodeproj, впиши свою учётную запись " +
                          "в Signing & Capabilities и жми ▶ с подключённым планшетом.");
                return;
            }
            Debug.LogError("[Карточки] Проект Xcode не собрался: " + report.summary.result);
        }

        /// <summary>
        /// Настройки сборки для Apple.
        ///
        /// Имя пакета придётся сменить, если такое уже занято чужой
        /// программой: Apple различает их именно по нему.
        /// </summary>
        static void SetUpApple()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.kartochki.stol");
            PlayerSettings.companyName = "Карточки";
            PlayerSettings.productName = "Карточки";

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            PlayerSettings.iOS.targetOSVersionString = "13.0";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.appleEnableAutomaticSigning = true;

            // Планшет спросит разрешение сам, но объяснить, зачем игре камера,
            // должны мы: без этой строчки Apple просто закрывает программу.
            PlayerSettings.iOS.cameraUsageDescription =
                "Камера нужна, чтобы читать марку с карточки при оплате.";
        }

        /// <summary>
        /// Настройки телефонной сборки.
        ///
        /// Имя пакета — как адрес программы в телефоне; без своего Android
        /// откажется ставить. Экран держим горизонтально: стол шире, чем выше,
        /// и вертикально на нём ничего не разглядеть.
        /// </summary>
        static void SetUpPhone()
        {
            PlayerSettings.SetApplicationIdentifier(
                NamedBuildTarget.Android, "com.kartochki.stol");
            PlayerSettings.companyName = "Карточки";
            PlayerSettings.productName = "Карточки";
            PlayerSettings.bundleVersion = "1.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            SetIcon();

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

            // Телефоны нынче все 64-битные, и старые сборки на них уже не
            // ставятся. IL2CPP собирается дольше, зато выходит именно то, что
            // Android от программы и ждёт.
            //
            // Только ARM64: x86-64 под Android в Unity 6 больше не собирается —
            // она осталась для очков Magic Leap. Эмулятору на столе нужен свой
            // переводчик ARM-кода, зато телефону сборка подходит как есть.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel25;

            // Рисуем через OpenGL ES: Unity по умолчанию просит Vulkan, а на
            // нём игра гаснет сразу после запуска и в эмуляторе на столе, и на
            // части телефонов. ES-путь медленнее, зато его понимают все.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,
                new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });

            // Игра ходит по сети сама и просит камеру для чтения чипов —
            // разрешения должны быть в самой сборке.
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.Android.forceSDCardPermission = false;
        }

        /// <summary>Своя картинка вместо серого значка Unity.</summary>
        static void SetIcon()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Icon.png");
            if (icon == null) { Debug.LogWarning("[Карточки] Иконка не найдена."); return; }

            foreach (NamedBuildTarget where in
                     new[] { NamedBuildTarget.Android, NamedBuildTarget.iOS,
                             NamedBuildTarget.Standalone })
            {
                var sizes = PlayerSettings.GetIconSizes(where, IconKind.Application);
                var icons = new Texture2D[sizes.Length];
                for (int i = 0; i < icons.Length; i++) icons[i] = icon;
                PlayerSettings.SetIcons(where, icons, IconKind.Application);
            }
        }

        /// <summary>Сцены сборки. null — собирать нечего.</summary>
        static string[] Scenes()
        {
            var scenes = new List<string>();
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
                if (scene.enabled) scenes.Add(scene.path);

            if (scenes.Count > 0) return scenes.ToArray();

            Debug.LogError("[Карточки] Нет сцены для сборки. " +
                           "Собери её: Tools ▸ Cards ▸ Build Scene.");
            return null;
        }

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
