using System;
using UnityEngine;

/// <summary>
/// Настройки игрока (хранятся в PlayerPrefs): громкость общая / музыки / звуков, сила тряски экрана, полный экран.
/// Меняются в окне «Настройки» (SettingsWindow); звук читает AudioDirector, тряску — CameraFollow.
/// </summary>
public static class GameSettings
{
    const string Prefix = "TrainHell.";

    public static float MasterVolume { get; private set; } = 0.8f;
    public static float MusicVolume { get; private set; } = 0.7f;
    public static float SfxVolume { get; private set; } = 0.8f;
    public static float ScreenShake { get; private set; } = 1f;
    public static bool Fullscreen => Screen.fullScreen;

    public static event Action Changed;

    // Громкость до быстрого выключения клавишами M / N
    static float musicBeforeMute = 0.7f, masterBeforeMute = 0.8f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Load()
    {
        MasterVolume = PlayerPrefs.GetFloat(Prefix + "Master", 0.8f);
        MusicVolume = PlayerPrefs.GetFloat(Prefix + "MusicVolume", 0.7f);
        SfxVolume = PlayerPrefs.GetFloat(Prefix + "SfxVolume", 0.8f);
        ScreenShake = PlayerPrefs.GetFloat(Prefix + "Shake", 1f);
        musicBeforeMute = MusicVolume > 0.01f ? MusicVolume : 0.7f;
        masterBeforeMute = MasterVolume > 0.01f ? MasterVolume : 0.8f;
        Apply();
    }

    public static void SetMaster(float v) { MasterVolume = Mathf.Clamp01(v); Save(); }
    public static void SetMusic(float v) { MusicVolume = Mathf.Clamp01(v); Save(); }
    public static void SetSfx(float v) { SfxVolume = Mathf.Clamp01(v); Save(); }
    public static void SetShake(float v) { ScreenShake = Mathf.Clamp01(v); Save(); }

    public static void SetFullscreen(bool on)
    {
        if (on == Screen.fullScreen) return;
        if (on)
        {
            var r = Screen.currentResolution;
            Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
        }
        else Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
        Changed?.Invoke();
    }

    /// <summary>M — музыка вкл/выкл (запоминает прежнюю громкость).</summary>
    public static bool ToggleMusic()
    {
        if (MusicVolume > 0.01f) { musicBeforeMute = MusicVolume; SetMusic(0f); }
        else SetMusic(musicBeforeMute);
        return MusicVolume > 0.01f;
    }

    /// <summary>N — весь звук вкл/выкл.</summary>
    public static bool ToggleSound()
    {
        if (MasterVolume > 0.01f) { masterBeforeMute = MasterVolume; SetMaster(0f); }
        else SetMaster(masterBeforeMute);
        return MasterVolume > 0.01f;
    }

    public static void ResetToDefaults()
    {
        MasterVolume = 0.8f;
        MusicVolume = 0.7f;
        SfxVolume = 0.8f;
        ScreenShake = 1f;
        Save();
    }

    static void Save()
    {
        PlayerPrefs.SetFloat(Prefix + "Master", MasterVolume);
        PlayerPrefs.SetFloat(Prefix + "MusicVolume", MusicVolume);
        PlayerPrefs.SetFloat(Prefix + "SfxVolume", SfxVolume);
        PlayerPrefs.SetFloat(Prefix + "Shake", ScreenShake);
        PlayerPrefs.Save();
        Apply();
        Changed?.Invoke();
    }

    static void Apply() => AudioListener.volume = MasterVolume;
}
