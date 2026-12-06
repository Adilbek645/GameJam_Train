using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Главное меню (сцена MainMenu). Кнопки вызывают Play / OpenSettings / OpenControls / Quit
/// (связи видны в инспекторе кнопки, в On Click). Всё оформление — обычные объекты UI в сцене:
/// двигай, перекрашивай, меняй тексты и спрайты; окна настроек и управления — префабы в Assets/Prefabs/UI
/// (их же открывает пауза в игре).
/// </summary>
public class MainMenu : MonoBehaviour
{
    public const string SceneName = "MainMenu";

    [Tooltip("Окно с кнопками главного меню")]
    public MenuWindow mainWindow;
    public SettingsWindow settings;
    public MenuWindow controls;
    [Tooltip("Кнопка «Выход» — прячется в браузерной сборке (WebGL)")]
    public Button quitButton;
    [Tooltip("Чёрная картинка на весь экран для затемнения при старте забега (необязательно)")]
    public Image fader;
    [Tooltip("Сцена первого вагона; пусто — первый вагон маршрута (TrainRoute)")]
    public string firstScene = "";
    [Tooltip("Что прятать, пока открыты настройки или управление (пусто — объекты Title и Subtitle)")]
    public GameObject[] hideWhileWindowOpen;

    public static MainMenu Current { get; private set; }

    bool starting;

    void Awake()
    {
        Current = this;
        GameMenus.ResetAll();
        EnsureEventSystem();
        MainMenuBackdrop.Attach(transform.Find("Background"));
        MetaMenu.Install(this); // кнопки «Codex» и «Shop», счёт π
        InstallContinue();      // есть сохранённый забег — кнопка «Continue» над «Start Run»
        LayoutColumn();         // 6–7 кнопок не влезают над поездом: второстепенные — в строку
        NeonUI.Apply(transform); // окна и кнопки — в неон, как поезд
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    IEnumerator Start()
    {
        if (quitButton != null && Application.platform == RuntimePlatform.WebGLPlayer) quitButton.gameObject.SetActive(false);
        if (settings != null) settings.Hide();
        if (controls != null) controls.Hide();
        if (mainWindow != null) mainWindow.Open();

        // Появление из темноты
        if (fader != null)
        {
            fader.raycastTarget = false;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.5f)
            {
                fader.color = new Color(fader.color.r, fader.color.g, fader.color.b, 1f - t);
                yield return null;
            }
            fader.color = new Color(fader.color.r, fader.color.g, fader.color.b, 0f);
        }
    }

    // ================= Кнопки =================
    /// <summary>Кнопка «Continue» — копия «Start Run» над ней, с вагоном сохранения; она же выбрана первой.</summary>
    void InstallContinue()
    {
        if (mainWindow == null || !RunSave.Exists) return;
        var column = mainWindow.transform;
        var play = column.Find("Play");
        if (play == null || column.Find("Continue") != null) return;
        var go = Instantiate(play.gameObject, column);
        go.name = "Continue";
        go.transform.SetSiblingIndex(play.GetSiblingIndex());
        var text = go.GetComponentInChildren<Text>();
        if (text != null) text.text = "Continue";
        var b = go.GetComponent<Button>();
        b.onClick = new Button.ButtonClickedEvent();
        b.onClick.AddListener(Continue);
        mainWindow.firstSelected = b;

        var rt = (RectTransform)column;
        float grow = ((RectTransform)play).sizeDelta.y + 3f;
        rt.sizeDelta += new Vector2(0f, grow);
        rt.anchoredPosition -= new Vector2(0f, grow * 0.5f);

        // Подпись под колонкой: куда вернёт «Continue»
        var where = UIKit.Label(transform, RunSave.Summary, 8, UIKit.TextDim, TextAnchor.UpperCenter, new Vector2(0.5f, 0f), new Vector2(0, 4), new Vector2(200, 10));
        where.gameObject.name = "ContinueInfo";
    }

    /// <summary>
    /// С Codex, Shop и Continue колонка вырастала до 7 кнопок и налезала на поезд фона.
    /// Главные кнопки (Continue, Start Run, Codex, Shop) остаются колонкой, а Settings / Controls / Exit
    /// встают одной строкой маленьких кнопок под ней. Верх колонки — сразу под подзаголовком.
    /// Строка — ребёнок колонки, поэтому прячется вместе с окном; навигация стрелками автоматическая.
    /// </summary>
    void LayoutColumn()
    {
        if (mainWindow == null) return;
        var column = (RectTransform)mainWindow.transform;
        if (column.Find("Secondary") != null) return;
        var v = column.GetComponent<VerticalLayoutGroup>();
        float spacing = v != null ? v.spacing : 3f;

        var row = new GameObject("Secondary", typeof(RectTransform)).GetComponent<RectTransform>();
        row.SetParent(column, false);
        row.sizeDelta = new Vector2(150f, 12f);
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 3f;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = false;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        foreach (var name in new[] { "Settings", "Controls", "Quit" })
        {
            var b = column.Find(name) as RectTransform;
            if (b == null) continue;
            b.SetParent(row, false);
            b.sizeDelta = new Vector2(48f, 12f);
        }
        row.SetAsLastSibling();

        // Высота колонки по детям; верх — на 50 px от верха холста (180), под подзаголовком
        float height = 0f;
        int count = 0;
        foreach (RectTransform child in column)
        {
            height += child.sizeDelta.y;
            count++;
        }
        height += Mathf.Max(0, count - 1) * spacing + 1f; // +1 — отбивка перед строкой
        column.sizeDelta = new Vector2(column.sizeDelta.x, height);
        column.anchoredPosition = new Vector2(column.anchoredPosition.x, 90f - 50f - height * 0.5f);
    }

    /// <summary>Продолжить сохранённый забег с начала того вагона, где из него вышли.</summary>
    public void Continue()
    {
        if (starting) return;
        starting = true;
        Sfx.Play("whistle", 0.9f, 1f, 0f);
        StartCoroutine(ContinueRoutine());
    }

    IEnumerator ContinueRoutine()
    {
        if (fader != null)
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.45f)
            {
                fader.color = new Color(fader.color.r, fader.color.g, fader.color.b, t);
                yield return null;
            }
        string scene = RunSave.Restore();
        if (string.IsNullOrEmpty(scene)) { StartRun(string.IsNullOrEmpty(firstScene) ? TrainRoute.Scenes[0] : firstScene); yield break; }
        PlayerHealth.CarryOver(-1);
        GameMenus.ResetAll();
        RunDirector.FadeInNextScene = true;
        SceneManager.LoadScene(scene);
    }

    public void Play()
    {
        if (starting) return;
        starting = true;
        Sfx.Play("whistle", 0.9f, 1f, 0f);
        StartCoroutine(PlayRoutine());
    }

    IEnumerator PlayRoutine()
    {
        if (fader != null)
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.45f)
            {
                fader.color = new Color(fader.color.r, fader.color.g, fader.color.b, t);
                yield return null;
            }
        yield return IntroCutscene.PlayOnce(transform); // первый забег за сеанс — история задач тысячелетия
        yield return Tutorial.Offer(); // первый забег на сохранении — предложить подсказки (можно отказаться)
        StartRun(string.IsNullOrEmpty(firstScene) ? TrainRoute.Scenes[0] : firstScene);
    }

    public void OpenSettings() => OpenSub(settings);
    public void OpenControls() => OpenSub(controls);

    /// <summary>Кодекс найденных улучшений и решённых задач.</summary>
    public void OpenCodex() => OpenCode(CodexWindow.Show);
    /// <summary>Магазин постоянных улучшений за π.</summary>
    public void OpenShop() => OpenCode(ShopWindow.Show);

    void OpenCode(System.Action<System.Action> show)
    {
        if (starting) return;
        Sfx.Play("ui_confirm");
        if (mainWindow != null) mainWindow.Hide();
        SetHeaderVisible(false);
        show(() =>
        {
            SetHeaderVisible(true);
            if (mainWindow != null) mainWindow.Open();
        });
    }

    void OpenSub(MenuWindow w)
    {
        if (w == null || starting) return;
        if (mainWindow != null) mainWindow.Hide();
        // Окно больше логотипа и почти непрозрачное — логотип и подзаголовок на это время прячем
        SetHeaderVisible(false);
        w.Open(() =>
        {
            SetHeaderVisible(true);
            if (mainWindow != null) mainWindow.Open();
        });
    }

    void SetHeaderVisible(bool visible)
    {
        if (hideWhileWindowOpen == null || hideWhileWindowOpen.Length == 0)
            hideWhileWindowOpen = new[] { transform.Find("Title"), transform.Find("Subtitle") }
                .Where(t => t != null).Select(t => t.gameObject).ToArray();
        foreach (var go in hideWhileWindowOpen)
            if (go != null) go.SetActive(visible);
    }

    public void Quit()
    {
        Sfx.Play("ui_confirm");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ================= Общее для меню =================
    /// <summary>Новый забег с указанной сцены (сброс уровня, заклинаний, сердец).</summary>
    public static void StartRun(string scene)
    {
        PlayerHealth.CarryOver(-1);
        RunState.Reset();
        RunSave.Clear(); // новый забег вместо сохранённого
        GameMenus.ResetAll();
        RunDirector.FadeInNextScene = true;
        SceneManager.LoadScene(scene);
    }

    /// <summary>Выйти в главное меню (из паузы). Если сцены меню нет в Build Settings — новый забег.</summary>
    public static void LoadMainMenu()
    {
        PlayerHealth.CarryOver(-1);
        RunState.Reset();
        GameMenus.ResetAll();
        if (Application.CanStreamedLevelBeLoaded(SceneName)) SceneManager.LoadScene(SceneName);
        else
        {
            Debug.LogWarning("[Train Hell] Сцены MainMenu нет в Build Settings — Train Hell → Меню → Создать главное меню.");
            SceneManager.LoadScene(TrainRoute.Scenes[0]);
        }
    }

    /// <summary>EventSystem для кнопок (в сценах вагонов его нет — создаём).</summary>
    public static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem));
        var module = go.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
    }
}
