using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Создаёт главное меню и окна из обычных объектов UI — дальше их можно править руками:
///   Assets/Scenes/MainMenu.unity            — главное меню (фон с поездом, заголовок, кнопки);
///   Assets/Prefabs/UI/SettingsWindow.prefab — окно «Настройки»;
///   Assets/Prefabs/UI/ControlsWindow.prefab — окно «Управление» (строки — просто тексты, меняй как хочешь);
///   Assets/Resources/UI/PauseMenu.prefab    — пауза в вагонах (внутри — те же два окна).
/// Создаётся само один раз, если чего-то нет. Ничего уже существующего не перезаписывает,
/// кроме пунктов меню Train Hell → Меню → Пересоздать… (спрашивают подтверждение).
/// </summary>
static class MenuBuilder
{
    public const string ScenePath = "Assets/Scenes/MainMenu.unity";
    const string PrefabDir = "Assets/Prefabs/UI";
    const string SettingsPath = PrefabDir + "/SettingsWindow.prefab";
    const string ControlsPath = PrefabDir + "/ControlsWindow.prefab";
    const string PauseDir = "Assets/Resources/UI";
    const string PausePath = PauseDir + "/PauseMenu.prefab";
    const string ArtDir = "Assets/Art/UI/Menu";
    const string TrainDir = "Assets/Art/UI/Train";

    // Края 9-slice спрайтов: слева, снизу, справа, сверху (в пикселях)
    static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
    {
        { "ui_window", new Vector4(4, 4, 4, 4) },
        { "ui_panel", new Vector4(4, 4, 4, 4) },
        // Кнопки из набора train-hell-art (65×18): слева 9 px — там стрелка выбранной кнопки
        { "ui_button", new Vector4(9, 5, 5, 5) },
        { "ui_button_hover", new Vector4(9, 5, 5, 5) },
        { "ui_button_disabled", new Vector4(9, 5, 5, 5) },
        { "ui_button_pressed", new Vector4(9, 5, 5, 5) },
        { "ui_slider_track", new Vector4(2, 2, 2, 2) },
        { "ui_slider_fill", new Vector4(2, 2, 2, 2) },
        { "ui_key", new Vector4(2, 3, 2, 2) },
    };

    static readonly Color Sky = new Color(0.14f, 0.13f, 0.23f);
    static readonly Color Selected = new Color(1f, 0.86f, 0.5f);

    // ================= Запуск =================
    [InitializeOnLoadMethod]
    static void Auto()
    {
        if (Application.isBatchMode) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(ScenePath) && File.Exists(PausePath)) return;
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
                {
                    Debug.Log("[Train Hell] Главное меню ещё не создано: сохрани сцену и выбери Train Hell → Меню → Создать главное меню.");
                    return;
                }
            Build(auto: true, rebuildScene: false, rebuildWindows: false);
        };
    }

    // ================= Устаревшие объекты =================
    // Подсказки управления убраны из меню. Сцена, открытая в редакторе, может держать старую копию в памяти
    // (и вернуть их при сохранении) — поэтому чистим и открытую сцену.
    static readonly string[] ObsoleteMenuObjects = { "HintLeft", "HintRight" };

    [InitializeOnLoadMethod]
    static void CleanupHook()
    {
        if (Application.isBatchMode) return;
        EditorSceneManager.sceneOpened -= OnSceneOpened;
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.delayCall += () =>
        {
            for (int i = 0; i < SceneManager.sceneCount; i++) RemoveObsolete(SceneManager.GetSceneAt(i));
        };
    }

    static void OnSceneOpened(Scene scene, OpenSceneMode mode) => RemoveObsolete(scene);

    static void RemoveObsolete(Scene scene)
    {
        if (!scene.isLoaded || scene.path != ScenePath || EditorApplication.isPlayingOrWillChangePlaymode) return;
        var found = scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Where(t => ObsoleteMenuObjects.Contains(t.name)).Select(t => t.gameObject).ToList();
        if (found.Count == 0) return;
        foreach (var go in found) Object.DestroyImmediate(go);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("[Train Hell] Из главного меню убраны подсказки управления — сохрани сцену MainMenu (Ctrl+S).");
    }

    [MenuItem("Train Hell/Меню/Создать главное меню", priority = 100)]
    static void CreateMenu()
    {
        if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Main Menu",
                "Сцена MainMenu уже есть. Пересоздать её с нуля? Твои изменения в сцене пропадут (окна-префабы не тронутся).",
                "Пересоздать", "Отмена"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build(auto: false, rebuildScene: true, rebuildWindows: false);
    }

    [MenuItem("Train Hell/Меню/Пересоздать окна настроек, управления и паузы", priority = 101)]
    static void RecreateWindows()
    {
        if (!EditorUtility.DisplayDialog("Окна меню",
                "Пересоздать префабы SettingsWindow, ControlsWindow и PauseMenu? Твои изменения в них пропадут.",
                "Пересоздать", "Отмена"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build(auto: true, rebuildScene: false, rebuildWindows: true);
    }

    [MenuItem("Train Hell/Меню/Открыть сцену меню", priority = 102)]
    static void OpenMenuScene()
    {
        if (!File.Exists(ScenePath)) { CreateMenu(); return; }
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
    }

    static void Build(bool auto, bool rebuildScene, bool rebuildWindows)
    {
        if (auto)
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path))
                {
                    Debug.LogWarning("[Train Hell] Сначала сохрани открытую сцену (Untitled), потом повтори.");
                    return;
                }
        if (!PrepareSprites()) return;
        EnsureFolder(PrefabDir);
        EnsureFolder(PauseDir);

        bool makeScene = rebuildScene || !File.Exists(ScenePath);
        var previous = SceneManager.GetActiveScene();
        // Временная сцена для сборки (в авто-режиме — рядом с открытой, потом закрывается)
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, auto ? NewSceneMode.Additive : NewSceneMode.Single);
        SceneManager.SetActiveScene(scene);

        var settings = rebuildWindows || !File.Exists(SettingsPath) ? SavePrefab(BuildSettingsWindow(), SettingsPath) : Load(SettingsPath);
        var controls = rebuildWindows || !File.Exists(ControlsPath) ? SavePrefab(BuildControlsWindow(), ControlsPath) : Load(ControlsPath);
        if (rebuildWindows || !File.Exists(PausePath)) SavePrefab(BuildPauseMenu(settings, controls), PausePath);

        if (makeScene)
        {
            BuildMainScene(settings, controls);
            EditorSceneManager.SaveScene(scene, ScenePath);
            KeepMenuFirst();
            Debug.Log("[Train Hell] Главное меню создано: " + ScenePath + " (первая сцена в Build Settings).");
        }

        if (auto)
        {
            EditorSceneManager.CloseScene(scene, true);
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
        }
        AssetDatabase.SaveAssets();
    }

    /// <summary>Сцена меню — первая в Build Settings (с неё стартует игра). Вызывают и сборщики вагонов.</summary>
    public static void KeepMenuFirst()
    {
        if (!File.Exists(ScenePath)) return;
        var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
        list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    // ================= Спрайты =================
    static bool PrepareSprites()
    {
        if (!AssetDatabase.IsValidFolder(ArtDir))
        {
            Debug.LogWarning("[Train Hell] Нет спрайтов меню: python Tools/UI/make_menu_ui.py Assets/Art/UI/Menu");
            return false;
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            // Картинка могла импортироваться раньше, чем скомпилировался PixelArtImporter
            if (ti.textureType != TextureImporterType.Sprite || !Mathf.Approximately(ti.spritePixelsPerUnit, PixelArtImporter.PixelsPerUnit))
            {
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                ti = (TextureImporter)AssetImporter.GetAtPath(path);
            }
            if (Borders.TryGetValue(Path.GetFileNameWithoutExtension(path), out var b) && ti.spriteBorder != b)
            {
                ti.spriteBorder = b;
                ti.SaveAndReimport();
            }
        }
        return true;
    }

    static Sprite S(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtDir}/{name}.png");
    static Sprite T(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{TrainDir}/{name}.png");
    static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{TrainDir}/{name}.png");

    // ================= Окно «Настройки» =================
    static GameObject BuildSettingsWindow()
    {
        var root = Node("SettingsWindow", null, Center, Vector2.zero, new Vector2(200, 126));
        Img(root, S("ui_window"), Color.white, true).raycastTarget = true;
        var w = root.gameObject.AddComponent<SettingsWindow>();

        Title(root, "SETTINGS");
        var rows = Node("Rows", root, Top, new Vector2(0, -22), new Vector2(184, 78));
        Column(rows, 2f);

        w.master = SliderRow(rows, "Master Volume", out w.masterValue);
        w.music = SliderRow(rows, "Music", out w.musicValue);
        w.sfx = SliderRow(rows, "Sound", out w.sfxValue);
        w.shake = SliderRow(rows, "Screen Shake", out w.shakeValue);
        var fs = Row(rows, "Fullscreen");
        w.fullscreen = MakeToggle(fs, new Vector2(82, 0));

        var buttons = Node("Buttons", root, Bottom, new Vector2(0, 6), new Vector2(184, 14));
        var h = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 6;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = false;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        w.resetButton = MakeButton(buttons, "Reset", "Defaults", new Vector2(80, 14));
        w.backButton = MakeButton(buttons, "Back", "Back", new Vector2(80, 14));
        w.firstSelected = w.master;
        return root.gameObject;
    }

    static Slider SliderRow(Transform rows, string label, out Text value)
    {
        var row = Row(rows, label);
        var s = MakeSlider(row, new Vector2(80, 0), 74f);
        value = Txt(Node("Value", row, Right, new Vector2(-2, 0), new Vector2(26, 12)), "80%", 7, UIKit.TextDim, TextAnchor.MiddleRight);
        return s;
    }

    static RectTransform Row(Transform rows, string label)
    {
        var row = Node(label, rows, Center, Vector2.zero, new Vector2(184, 14));
        Txt(Node("Label", row, Left, new Vector2(2, 0), new Vector2(78, 12)), label, 8, UIKit.Text, TextAnchor.MiddleLeft);
        return row;
    }

    // ================= Окно «Управление» =================
    // Действие, клавиатура и мышь, геймпад. Меняй тексты прямо в префабе.
    static readonly string[,] ControlRows =
    {
<<<<<<< Updated upstream
        { "Move", "WASD / Arrows", "Left Stick" },
        { "Aim", "Mouse", "Right Stick" },
        { "Cast Spell", "Left Click", "X" },
        { "Switch Spell", "1-9 / Wheel", "D-Pad L/R" },
        { "Grab / Throw", "Hold Right Click", "LB" },
        { "Barrier", "Right Click", "LB" },
        { "Steam Valve", "E", "Y" },
        { "Pause", "Esc", "Start" },
        { "Retry After Defeat", "R", "Start" },
        { "Music / Sound", "M / N", "-" },
=======
        { "Движение", "W A S D / стрелки", "Левый стик" },
        { "Прицел", "Мышь", "Правый стик" },
        { "Заклинание", "ЛКМ", "X" },
        { "Сменить заклинание", "1–9 / колёсико", "D-pad ← →" },
        { "Паровой клапан", "E", "Y" },
        { "Пауза", "Esc", "Start" },
        { "Заново (после смерти)", "R", "Start" },
        { "Музыка / весь звук", "M / N", "—" },
>>>>>>> Stashed changes
    };

    static GameObject BuildControlsWindow()
    {
        const float W = 284f, ColA = 116f, ColB = 96f, ColC = 60f;
        var root = Node("ControlsWindow", null, Center, Vector2.zero, new Vector2(W, 158));
        Img(root, S("ui_window"), Color.white, true).raycastTarget = true;
        var w = root.gameObject.AddComponent<MenuWindow>();
        Title(root, "CONTROLS");

        var header = Node("Header", root, Top, new Vector2(0, -20), new Vector2(W - 12, 10));
        Cells(header, "Action", "Keyboard / Mouse", "Gamepad", UIKit.TextDim, UIKit.TextDim, UIKit.TextDim, ColA, ColB, ColC, 7);
        Img(Node("Line", root, Top, new Vector2(0, -30), new Vector2(W - 16, 1)), null, UIKit.BorderDim, false);

        var rows = Node("Rows", root, Top, new Vector2(0, -32), new Vector2(W - 12, 100));
        Column(rows, 0f);
        for (int i = 0; i < ControlRows.GetLength(0); i++)
        {
            var row = Node(ControlRows[i, 0], rows, Center, Vector2.zero, new Vector2(W - 12, 10));
            if (i % 2 == 0) Img(Stretch("Stripe", row), null, new Color(1f, 1f, 1f, 0.05f), false);
            Cells(row, ControlRows[i, 0], ControlRows[i, 1], ControlRows[i, 2], UIKit.Text, UIKit.Gold, UIKit.Mana, ColA, ColB, ColC, 7);
        }

        w.backButton = MakeButton(root, "Back", "Back", new Vector2(70, 14));
        Place(w.backButton.transform, Bottom, new Vector2(0, 6));
        w.firstSelected = w.backButton;
        return root.gameObject;
    }

    static void Cells(Transform row, string a, string b, string c, Color ca, Color cb, Color cc, float wa, float wb, float wc, int size)
    {
        Txt(Node("Action", row, Left, new Vector2(4, 0), new Vector2(wa, 10)), a, size, ca, TextAnchor.MiddleLeft);
        Txt(Node("Keyboard", row, Left, new Vector2(4 + wa, 0), new Vector2(wb, 10)), b, size, cb, TextAnchor.MiddleLeft);
        Txt(Node("Gamepad", row, Left, new Vector2(4 + wa + wb, 0), new Vector2(wc, 10)), c, size, cc, TextAnchor.MiddleLeft);
    }

    // ================= Пауза =================
    static GameObject BuildPauseMenu(GameObject settingsPrefab, GameObject controlsPrefab)
    {
        var root = new GameObject("PauseMenu", typeof(RectTransform));
        root.layer = 5;
        MakeCanvas(root, 800);
        var pm = root.AddComponent<PauseMenu>();

        var content = Stretch("Content", root.transform);
        pm.content = content.gameObject;
        Img(Stretch("Dim", content), null, new Color(0.03f, 0.02f, 0.06f, 0.72f), false).raycastTarget = true;
        Txt(Node("Title", content, Top, new Vector2(0, -14), new Vector2(200, 20)), "PAUSED", 16, UIKit.Gold, TextAnchor.MiddleCenter);

        var main = Node("MainWindow", content, Center, new Vector2(0, -6), new Vector2(104, 92));
        Img(main, S("ui_window"), Color.white, true).raycastTarget = true;
        var mw = main.gameObject.AddComponent<MenuWindow>();
        mw.openSound = "";
        var list = Node("Buttons", main, Center, Vector2.zero, new Vector2(92, 77));
        Column(list, 3f);
        var resume = MakeButton(list, "Resume", "Resume", new Vector2(92, 13));
        var settingsBtn = MakeButton(list, "Settings", "Settings", new Vector2(92, 13));
        var controlsBtn = MakeButton(list, "Controls", "Controls", new Vector2(92, 13));
        var restart = MakeButton(list, "Restart", "Restart", new Vector2(92, 13));
        var toMenu = MakeButton(list, "MainMenu", "Main Menu", new Vector2(92, 13));
        mw.firstSelected = resume;
        pm.mainWindow = mw;

        pm.settings = Instance(settingsPrefab, content).GetComponent<SettingsWindow>();
        pm.controls = Instance(controlsPrefab, content).GetComponent<MenuWindow>();
        pm.settings.gameObject.SetActive(false);
        pm.controls.gameObject.SetActive(false);

<<<<<<< Updated upstream
        // Подсказки — над панелью HUD, по бокам от сердца (внизу экрана их закрывал бы HUD)
=======
>>>>>>> Stashed changes

        OnClick(resume, pm.Resume);
        OnClick(settingsBtn, pm.OpenSettings);
        OnClick(controlsBtn, pm.OpenControls);
        OnClick(restart, pm.Restart);
        OnClick(toMenu, pm.ToMainMenu);
        return root;
    }

    // ================= Сцена главного меню =================
    static void BuildMainScene(GameObject settingsPrefab, GameObject controlsPrefab)
    {
        var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camGo.tag = "MainCamera";
        var cam = camGo.GetComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.08f, 0.07f, 0.12f);
        camGo.transform.position = new Vector3(0, 0, -10);

        var root = new GameObject("MainMenu", typeof(RectTransform));
        root.layer = 5;
        MakeCanvas(root, 0);
        var mm = root.AddComponent<MainMenu>();

        BuildBackground(Stretch("Background", root.transform));

        var title = Txt(Node("Title", root.transform, Top, new Vector2(0, -10), new Vector2(300, 30)), "TRAIN HELL", 28, UIKit.Gold, TextAnchor.MiddleCenter);
        title.GetComponent<Outline>().effectDistance = new Vector2(1f, -1f);
        var shadow = title.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.35f, 0.12f, 0.2f, 1f);
        shadow.effectDistance = new Vector2(0f, -3f); // тень на 1 пиксель шрифта ×3
        var bob = title.gameObject.AddComponent<UIBob>();
        bob.amplitude = new Vector2(0f, 1f);
        bob.period = 2.4f;
        bob.knock = false;
        Txt(Node("Subtitle", root.transform, Top, new Vector2(0, -39), new Vector2(300, 10)), "Fight your way to the engine", 7, UIKit.TextDim, TextAnchor.MiddleCenter);

        var main = Node("MainWindow", root.transform, Center, new Vector2(0, 6), new Vector2(92, 61));
        Column(main, 3f);
        var mw = main.gameObject.AddComponent<MenuWindow>();
        mw.closeOnCancel = false;
        mw.openSound = "";
        var play = MakeButton(main, "Play", "Start Run", new Vector2(92, 13));
        var settingsBtn = MakeButton(main, "Settings", "Settings", new Vector2(92, 13));
        var controlsBtn = MakeButton(main, "Controls", "Controls", new Vector2(92, 13));
        var quit = MakeButton(main, "Quit", "Exit", new Vector2(92, 13));
        mw.firstSelected = play;

        var settings = Instance(settingsPrefab, root.transform).GetComponent<SettingsWindow>();
        var controls = Instance(controlsPrefab, root.transform).GetComponent<MenuWindow>();
        Place(settings.transform, Center, new Vector2(0, 2));
        Place(controls.transform, Center, new Vector2(0, 0));
        settings.gameObject.SetActive(false);
        controls.gameObject.SetActive(false);


        // Затемнение: в редакторе прозрачное, в игре MainMenu проявляет из него экран
        var fader = Img(Stretch("Fader", root.transform), null, new Color(0f, 0f, 0f, 0f), false);

        mm.mainWindow = mw;
        mm.settings = settings;
        mm.controls = controls;
        mm.quitButton = quit;
        mm.fader = fader;
        OnClick(play, mm.Play);
        OnClick(settingsBtn, mm.OpenSettings);
        OnClick(controlsBtn, mm.OpenControls);
        OnClick(quit, mm.Quit);
    }

    /// <summary>Ночь, горы и лес бегут назад, поезд едет по рельсам.</summary>
    static void BuildBackground(RectTransform bg)
    {
        Img(Stretch("Sky", bg), null, Sky, false);
        var glow = Node("Glow", bg, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0f), new Vector2(0, 34), new Vector2(0, 50));
        Img(glow, null, new Color(0.3f, 0.22f, 0.35f, 0.6f), false);

        var stars = Stretch("Stars", bg);
        var rnd = new System.Random(11);
        for (int i = 0; i < 40; i++)
        {
            var a = new Vector2((float)rnd.NextDouble(), 0.42f + (float)rnd.NextDouble() * 0.56f);
            var star = Node("Star", stars, a, a, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one);
            Img(star, null, new Color(0.8f, 0.8f, 1f, 0.3f + (float)rnd.NextDouble() * 0.55f), false);
        }
        var moon = T("puff");
        var moonAt = new Vector2(0.84f, 0.8f);
        Img(Node("Moon", bg, moonAt, moonAt, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12, 12)), moon, new Color(0.92f, 0.92f, 0.82f), false);
        Img(Node("MoonCut", bg, moonAt, moonAt, new Vector2(0.5f, 0.5f), new Vector2(4, 3), new Vector2(12, 12)), moon, Sky, false);

        Layer(bg, "Mountains", "bg_mountains", 42f, 56f, new Color(0.24f, 0.22f, 0.36f), 6f);
        Layer(bg, "Trees", "bg_trees", 26f, 40f, new Color(0.12f, 0.13f, 0.21f), 20f);
        Img(Node("Ground", bg, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0, 24)), null, new Color(0.08f, 0.07f, 0.11f), false);
        Layer(bg, "Rails", "bg_rails", 20f, 8f, Color.white, 80f);

        // Поезд: локомотив справа (едет вправо), за ним вагоны; верх рельса — y 27
        var train = Node("Train", bg, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 27), new Vector2(320, 44));
        Car(train, "Wagon_Luxury", T("wagon_luxury"), -48f, new Vector2(88, 34), new[] { 16f, 72f }, 0.45f);
        Car(train, "Wagon_Cargo", T("wagon_cargo"), 42f, new Vector2(88, 34), new[] { 16f, 72f }, 0.3f);
        Car(train, "Wagon_Winter", T("wagon_winter"), 132f, new Vector2(88, 34), new[] { 16f, 72f }, 0.15f);
        var loco = Car(train, "Locomotive", T("locomotive"), 222f, new Vector2(76, 44), new[] { 18f, 34f, 50f }, 0f);

        var smoke = Node("Smoke", loco, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0.5f, 0.5f), new Vector2(52, 44), Vector2.zero);
        var puffs = smoke.gameObject.AddComponent<UIPuffs>();
        puffs.sprite = T("puff");
    }

    static void Layer(Transform parent, string name, string tex, float y, float h, Color tint, float speed)
    {
        var rt = Node(name, parent, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0f), new Vector2(0, y), new Vector2(0, h));
        var raw = rt.gameObject.AddComponent<RawImage>();
        raw.texture = Tex(tex);
        raw.color = tint;
        raw.raycastTarget = false;
        raw.uvRect = new Rect(0, 0, raw.texture != null ? 320f / raw.texture.width : 1f, 1f);
        rt.gameObject.AddComponent<UIScroll>().speed = speed;
    }

    static RectTransform Car(Transform train, string name, Sprite sprite, float x, Vector2 size, float[] wheels, float phase)
    {
        var car = Node(name, train, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(x, 0), size);
        Img(Stretch("Body", car), sprite, Color.white, false);
        var frames = new[] { T("wheel_0"), T("wheel_1") };
        foreach (float wx in wheels)
        {
            var wheel = Node("Wheel", car, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(wx - 5f, 0f), new Vector2(11, 11));
            Img(wheel, frames[0], Color.white, false);
            var cycle = wheel.gameObject.AddComponent<UISpriteCycle>();
            cycle.frames = frames;
            cycle.fps = 12f;
        }
        var bob = car.gameObject.AddComponent<UIBob>();
        bob.phase = phase;
        return car;
    }

    // ================= Элементы =================
    static Button MakeButton(Transform parent, string name, string label, Vector2 size)
    {
        var rt = Node(name, parent, Center, Vector2.zero, size);
        var img = Img(rt, S("ui_button"), Color.white, true);
        img.raycastTarget = true;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.transition = Selectable.Transition.SpriteSwap;
        b.spriteState = new SpriteState
        {
            highlightedSprite = S("ui_button_hover"),
            selectedSprite = S("ui_button_hover"),
            pressedSprite = S("ui_button_pressed"),
            disabledSprite = S("ui_button_disabled"),
        };
        rt.gameObject.AddComponent<MenuSounds>();
        var text = Stretch("Text", rt);
        text.offsetMin = new Vector2(2, 2); // низ кнопки — её «толщина»
        text.offsetMax = new Vector2(-2, 0);
        Txt(text, label, 8, UIKit.Text, TextAnchor.MiddleCenter);
        return b;
    }

    static Slider MakeSlider(Transform parent, Vector2 pos, float width)
    {
        var root = Node("Slider", parent, Left, pos, new Vector2(width, 10));
        var track = Node("Track", root, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 6));
        Img(track, S("ui_slider_track"), Color.white, true).raycastTarget = true;
        var area = Node("Fill Area", root, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 6));
        var fill = Node("Fill", area, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Img(fill, S("ui_slider_fill"), Color.white, true);
        var handleArea = Node("Handle Slide Area", root, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-6, 0));
        var handle = Node("Handle", handleArea, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(7, 0));
        var knob = Img(handle, S("ui_slider_knob"), Color.white, false);
        knob.raycastTarget = true;

        var s = root.gameObject.AddComponent<Slider>();
        s.fillRect = fill;
        s.handleRect = handle;
        s.targetGraphic = knob;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = 0f;
        s.maxValue = 1f;
        s.value = 0.8f;
        s.colors = Tint();
        root.gameObject.AddComponent<MenuSounds>();
        return s;
    }

    static Toggle MakeToggle(Transform parent, Vector2 pos)
    {
        var root = Node("Toggle", parent, Left, pos, new Vector2(10, 10));
        var box = Img(root, S("ui_toggle"), Color.white, false);
        box.raycastTarget = true;
        var check = Img(Stretch("Check", root), S("ui_check"), Color.white, false);
        var t = root.gameObject.AddComponent<Toggle>();
        t.targetGraphic = box;
        t.graphic = check;
        t.colors = Tint();
        root.gameObject.AddComponent<MenuSounds>();
        return t;
    }

    static ColorBlock Tint()
    {
        var c = ColorBlock.defaultColorBlock;
        c.normalColor = Color.white;
        c.highlightedColor = Selected;
        c.selectedColor = Selected;
        c.pressedColor = new Color(0.8f, 0.7f, 0.45f);
        c.fadeDuration = 0.05f;
        return c;
    }

    static void Title(Transform window, string text)
    {
        Txt(Node("Title", window, Top, new Vector2(0, -4), new Vector2(180, 12)), text, 9, UIKit.Gold, TextAnchor.MiddleCenter);
        Img(Node("Line", window, Top, new Vector2(0, -17), new Vector2(120, 1)), null, UIKit.BorderDim, false);
    }

    /// <summary>Дети встают столбиком: дублируй строку или кнопку (Ctrl+D) — она займёт место сама.</summary>
    static void Column(Transform t, float spacing)
    {
        var v = t.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = v.childControlHeight = false;
        v.childForceExpandWidth = v.childForceExpandHeight = false;
    }

    static void OnClick(Button b, UnityAction action) => UnityEventTools.AddPersistentListener(b.onClick, action);

    static void MakeCanvas(GameObject go, int order)
    {
        var c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = order;
        var s = go.AddComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = UIKit.Reference;
        s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        s.matchWidthOrHeight = 1f;
        s.referencePixelsPerUnit = PixelArtImporter.PixelsPerUnit; // пиксель спрайта = пиксель холста 320×180
        go.AddComponent<GraphicRaycaster>();
    }

    // ---------- RectTransform ----------
    static readonly Vector2 Center = new Vector2(0.5f, 0.5f), Top = new Vector2(0.5f, 1f), Bottom = new Vector2(0.5f, 0f),
                            Left = new Vector2(0f, 0.5f), Right = new Vector2(1f, 0.5f), BottomLeft = Vector2.zero, BottomRight = new Vector2(1f, 0f);

    /// <summary>Узел с привязкой и pivot в одной точке (anchor), pos — смещение в пикселях 320×180.</summary>
    static RectTransform Node(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
        => Node(name, parent, anchor, anchor, anchor, pos, size);

    static RectTransform Node(string name, Transform parent, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        var rt = (RectTransform)go.transform;
        if (parent != null) rt.SetParent(parent, false);
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static RectTransform Stretch(string name, Transform parent)
        => Node(name, parent, Vector2.zero, Vector2.one, Center, Vector2.zero, Vector2.zero);

    static void Place(Transform t, Vector2 anchor, Vector2 pos)
    {
        var rt = (RectTransform)t;
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
    }

    static Image Img(RectTransform rt, Sprite sprite, Color color, bool sliced)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        img.raycastTarget = false;
        return img;
    }

    static Text Txt(RectTransform rt, string text, int size, Color color, TextAnchor align)
    {
        var t = rt.gameObject.AddComponent<Text>();
        t.font = UIKit.Font;
        t.fontSize = PixelFont.Snap(size);
        t.color = color;
        t.alignment = align;
        t.text = text;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        rt.gameObject.AddComponent<PixelOutline>().effectColor = UIKit.Outline;
        return t;
    }

    // ---------- префабы ----------
    static GameObject SavePrefab(GameObject go, string path)
    {
        var asset = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return asset;
    }

    static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

    static GameObject Instance(GameObject prefab, Transform parent)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        return go;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        AssetDatabase.CreateFolder(Path.GetDirectoryName(path).Replace('\\', '/'), Path.GetFileName(path));
    }
}
