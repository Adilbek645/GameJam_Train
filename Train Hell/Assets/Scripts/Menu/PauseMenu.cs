using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Пауза в вагонах: Esc / Start. Префаб Resources/UI/PauseMenu ставится сам в каждый вагон маршрута.
/// Кнопки: Продолжить, Настройки, Управление, Начать заново, Главное меню (связи — в On Click кнопок).
/// Оформление меняй в префабе; окна настроек и управления — те же префабы, что в главном меню.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    [Tooltip("Всё содержимое паузы (затемнение и окна) — включается при паузе")]
    public GameObject content;
    [Tooltip("Окно с кнопками паузы")]
    public MenuWindow mainWindow;
    public SettingsWindow settings;
    public MenuWindow controls;

    public static bool IsOpen { get; private set; }
    static PauseMenu current;
    int closedFrame = -1;

    // ---------- автоустановка ----------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { IsOpen = false; current = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Ensure(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure(scene);

    static void Ensure(Scene scene)
    {
        IsOpen = false;
        if (System.Array.IndexOf(TrainRoute.Scenes, scene.name) < 0) return;
        if (FindAnyObjectByType<PauseMenu>() != null) return;
        var prefab = Resources.Load<GameObject>("UI/PauseMenu");
        if (prefab == null) return; // меню ещё не создано (Train Hell → Меню → Создать главное меню)
        var go = Instantiate(prefab);
        go.name = "PauseMenu";
        SceneManager.MoveGameObjectToScene(go, scene);
    }

    void Awake()
    {
        current = this;
        MainMenu.EnsureEventSystem();
        NeonUI.Apply(transform); // окна паузы, настроек и управления — в неон
        if (content != null) content.SetActive(false);
    }

    void OnDestroy()
    {
        if (current != this) return;
        current = null;
        if (IsOpen) { IsOpen = false; GameMenus.Pop(); }
    }

    void Update()
    {
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;
        bool start = pad != null && pad.startButton.wasPressedThisFrame;

        if (!IsOpen && Time.frameCount != closedFrame) // Esc, закрывший паузу, не открывает её снова
        {
            var hp = PlayerHealth.Instance;
            bool dead = hp != null && hp.IsDead;
            // После смерти Start — «заново» (HUD), поэтому паузу там открывает только Esc
            // Экран конца забега: Esc — в главное меню (это делает HUD), паузу не открываем
            if ((esc || (start && !dead)) && !GameMenus.Blocking && !GameHUD.EndScreenShown) Open();
        }
        else if (start && MenuWindow.Top == mainWindow) Resume();
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        GameMenus.Push();
        if (content != null) content.SetActive(true);
        if (settings != null) settings.Hide();
        if (controls != null) controls.Hide();
        if (mainWindow != null) mainWindow.Open(Resume); // Esc на главном окне паузы — продолжить
    }

    // ================= Кнопки =================
    public void Resume()
    {
        if (!IsOpen) return;
        IsOpen = false;
        closedFrame = Time.frameCount;
        if (mainWindow != null) mainWindow.Hide();
        if (settings != null) settings.Hide();
        if (controls != null) controls.Hide();
        if (content != null) content.SetActive(false);
        GameMenus.Pop();
    }

    public void OpenSettings() => OpenSub(settings);
    public void OpenControls() => OpenSub(controls);

    void OpenSub(MenuWindow w)
    {
        if (w == null) return;
        if (mainWindow != null) mainWindow.Hide();
        w.Open(() => { if (IsOpen && mainWindow != null) mainWindow.Open(Resume); });
    }

    public void Restart()
    {
        IsOpen = false;
        TrainRoute.RestartRun();
    }

    public void ToMainMenu()
    {
        IsOpen = false;
        MainMenu.LoadMainMenu();
    }
}
