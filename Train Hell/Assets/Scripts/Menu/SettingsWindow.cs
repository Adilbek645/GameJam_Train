using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Окно «Настройки»: громкость (общая, музыка, звуки), тряска экрана, полный экран.
/// Значения сразу применяются и сохраняются (GameSettings). Любую ссылку можно оставить пустой —
/// тогда этой настройки просто нет в окне.
/// </summary>
public class SettingsWindow : MenuWindow
{
    [Header("Ползунки (0..1)")]
    public Slider master;
    public Slider music;
    public Slider sfx;
    public Slider shake;

    [Header("Подписи значений (необязательно)")]
    public Text masterValue;
    public Text musicValue;
    public Text sfxValue;
    public Text shakeValue;

    [Header("Прочее")]
    public Toggle fullscreen;
    public Button resetButton;

    protected override void Awake()
    {
        base.Awake();
        Bind(master, GameSettings.SetMaster);
        Bind(music, GameSettings.SetMusic);
        Bind(sfx, v => { GameSettings.SetSfx(v); });
        Bind(shake, v => { GameSettings.SetShake(v); CameraFollow.Shake(0.08f, 0.12f); });
        if (fullscreen != null) fullscreen.onValueChanged.AddListener(on => { GameSettings.SetFullscreen(on); Sfx.Play("ui_confirm"); });
        if (resetButton != null) resetButton.onClick.AddListener(() => { GameSettings.ResetToDefaults(); Refresh(); });
        // На WebGL полный экран включается браузером — галочка не нужна
        if (fullscreen != null && Application.platform == RuntimePlatform.WebGLPlayer) fullscreen.transform.parent.gameObject.SetActive(false);
    }

    void Bind(Slider s, System.Action<float> set)
    {
        if (s == null) return;
        s.minValue = 0f;
        s.maxValue = 1f;
        s.onValueChanged.AddListener(v =>
        {
            set(v);
            UpdateLabels();
            Sfx.Play("ui_move", 1f, 0.8f + v * 0.5f, 0f); // тон растёт с громкостью
        });
    }

    void OnEnable() => Refresh();

    public void Refresh()
    {
        if (master != null) master.SetValueWithoutNotify(GameSettings.MasterVolume);
        if (music != null) music.SetValueWithoutNotify(GameSettings.MusicVolume);
        if (sfx != null) sfx.SetValueWithoutNotify(GameSettings.SfxVolume);
        if (shake != null) shake.SetValueWithoutNotify(GameSettings.ScreenShake);
        if (fullscreen != null) fullscreen.SetIsOnWithoutNotify(Screen.fullScreen);
        UpdateLabels();
    }

    void UpdateLabels()
    {
        Label(masterValue, GameSettings.MasterVolume);
        Label(musicValue, GameSettings.MusicVolume);
        Label(sfxValue, GameSettings.SfxVolume);
        Label(shakeValue, GameSettings.ScreenShake);
    }

    static void Label(Text t, float v)
    {
        if (t != null) t.text = v <= 0.001f ? "выкл" : Mathf.RoundToInt(v * 100f) + "%";
    }
}
