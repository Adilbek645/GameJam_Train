using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Короткий вызов звукового эффекта из любого места игры: Sfx.Play("explosion").
/// Звуки лежат в Resources/Audio/Sfx (их делает Tools/Audio/make_audio.py).
/// </summary>
public static class Sfx
{
    public static void Play(string name, float volume = 1f, float pitch = 1f, float jitter = 0.06f)
        => AudioDirector.Instance?.PlaySfx(name, volume, pitch, jitter);

    /// <summary>Выстрел заклинанием — свой звук у каждой стихии.</summary>
    public static void Cast(Element e)
    {
        switch (e)
        {
            case Element.Fire: Play("cast_fire", 0.8f); break;
            case Element.Ice: Play("cast_ice", 0.8f); break;
            case Element.Lightning: Play("cast_lightning", 0.75f); break;
            case Element.Wind: Play("cast_wind", 0.8f); break;
            default: Play("cast_holy", 0.6f); break;
        }
    }
}

/// <summary>
/// Звук и музыка. Живёт всю игру (DontDestroyOnLoad), создаётся сам.
///   Эффекты — пул источников; один и тот же звук не чаще minInterval и не больше 4 сразу (стрельба не превращается в кашу).
///   Музыка — плавная смена: бой / локомотив (босс) / спокойная на выборе заклинания и вагона; во время выбора награды тише.
///   Гул поезда — фоновая петля во всех вагонах.
/// Громкость — из GameSettings (окно «Настройки»). Клавиши: M — музыка вкл/выкл, N — весь звук вкл/выкл.
/// </summary>
public class AudioDirector : MonoBehaviour
{
    public static AudioDirector Instance { get; private set; }

    const int Voices = 24;
    const int MaxSameClip = 4;
    const float MusicBase = 0.6f;      // × громкость музыки из настроек
    const float RumbleVolume = 0.22f;
    const float FadeTime = 1.2f;

    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
    readonly List<AudioSource> voices = new List<AudioSource>();
    AudioSource musicA, musicB, rumble;
    string currentMusic;
    float musicFade = 1f;
    bool musicOn = true, soundOn = true;

    // Громкость каждого звука относительно других (джинглы громкие сами по себе)
    static readonly Dictionary<string, float> Gain = new Dictionary<string, float>
    {
        { "enemy_shoot", 0.45f }, { "enemy_windup", 0.45f }, { "enemy_hit", 0.7f }, { "pickup_xp", 0.55f },
        { "wave_start", 0.6f }, { "wagon_clear", 0.6f }, { "victory", 0.7f }, { "game_over", 0.7f },
        { "level_up", 0.75f }, { "card_pick", 0.7f }, { "ui_move", 0.5f }, { "ui_confirm", 0.6f },
        { "clack", 0.35f }, { "steam", 0.7f }, { "zap", 0.65f },
        { "shoot", 0.4f }, { "bounce", 0.5f }, { "chest_open", 0.8f }, { "mythic", 1f },
        { "crit", 0.7f }, { "power_shot", 0.6f }, { "power_hit", 0.75f }, { "split", 0.4f }, { "burst", 0.6f },
    };

    // Минимальный интервал между одинаковыми звуками, с
    static readonly Dictionary<string, float> MinInterval = new Dictionary<string, float>
    {
        { "enemy_shoot", 0.07f }, { "enemy_hit", 0.05f }, { "enemy_windup", 0.15f }, { "pickup_xp", 0.035f },
        { "shoot", 0.045f }, { "bounce", 0.06f }, { "crit", 0.06f }, { "split", 0.05f }, { "burst", 0.08f }, { "power_hit", 0.05f }, { "enemy_death", 0.04f }, { "prop_break", 0.05f }, { "sizzle", 0.15f }, { "zap", 0.2f }, { "reaction", 0.08f },
    };

    // ================= Создание =================
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Create()
    {
        if (Instance != null) return;
        var go = new GameObject("AudioDirector");
        DontDestroyOnLoad(go);
        go.AddComponent<AudioDirector>();
    }

    void Awake()
    {
        Instance = this;
        foreach (var c in Resources.LoadAll<AudioClip>("Audio")) clips[c.name] = c;
        for (int i = 0; i < Voices; i++) voices.Add(NewSource(false));
        musicA = NewSource(true);
        musicB = NewSource(true);
        rumble = NewSource(true);
        rumble.clip = Clip("train_rumble");
        rumble.volume = 0f;
        if (rumble.clip != null) rumble.Play();

        musicOn = PlayerPrefs.GetInt("TrainHell.Music", 1) == 1;
        soundOn = PlayerPrefs.GetInt("TrainHell.Sound", 1) == 1;
        AudioListener.volume = soundOn ? 1f : 0f;

        SceneManager.sceneLoaded += OnSceneLoaded;
        Enemy.Killed += OnEnemyKilled;
        WaveSpawner.WaveStarted += OnWaveStarted;
        WaveSpawner.AllWavesCleared += OnCleared;
        WagonExit.Opened += OnDoorOpened;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Enemy.Killed -= OnEnemyKilled;
        WaveSpawner.WaveStarted -= OnWaveStarted;
        WaveSpawner.AllWavesCleared -= OnCleared;
        WagonExit.Opened -= OnDoorOpened;
    }

    AudioSource NewSource(bool loop)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = loop;
        s.spatialBlend = 0f;
        s.ignoreListenerPause = true;
        return s;
    }

    AudioClip Clip(string name) => name != null && clips.TryGetValue(name, out var c) ? c : null;

    // ================= Эффекты =================
    public void PlaySfx(string name, float volume, float pitch, float jitter)
    {
        var clip = Clip(name);
        if (clip == null) return;
        float now = Time.unscaledTime;
        float minGap = MinInterval.TryGetValue(name, out var g) ? g : 0.03f;
        if (lastPlayed.TryGetValue(name, out var last) && now - last < minGap) return;

        int same = 0;
        AudioSource free = null, oldest = null;
        foreach (var v in voices)
        {
            if (v.isPlaying)
            {
                if (v.clip == clip) { same++; if (oldest == null || v.time > oldest.time) oldest = v; }
            }
            else if (free == null) free = v;
        }
        if (same >= MaxSameClip && oldest != null) free = oldest; // заменить самый старый такой же
        if (free == null) return;

        lastPlayed[name] = now;
        free.Stop();
        free.clip = clip;
        free.volume = Mathf.Clamp01(volume * (Gain.TryGetValue(name, out var k) ? k : 1f)) * GameSettings.SfxVolume;
        free.pitch = pitch * (1f + Random.Range(-jitter, jitter));
        free.Play();
    }

    // ================= Музыка =================
    bool victory;
    float deadAt = -1f;

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        victory = false;
        deadAt = -1f;
        hookedHealth = null;
        bossSeen = false;
    }

    bool bossSeen; // босс-задача уже появился в этом вагоне — с этого момента и до конца вагона музыка босса

    string WantedMusic()
    {
        bool route = TrainRoute.CurrentIndex >= 0;
        if (!route) return MainMenu.Current != null ? "music_menu" : currentMusic;
        var hp = PlayerHealth.Instance;
        if (hp != null && hp.IsDead) return null;
        if (victory) return Time.unscaledTime - victoryAt > 2.2f ? "music_menu" : null;
        if (WagonSelectScreen.IsOpen || !RunState.Started) return "music_menu";
        if (!bossSeen)
            foreach (var e in Enemy.All)
                if (e.Definition != null && e.Definition.phaseTwoAt > 0f) { bossSeen = true; break; }
        // До появления босса в вагоне босса идут обычные волны — обычная музыка; с плашкой — тема босса
        return bossSeen ? "music_boss" : "music_battle";
    }

    void SwitchMusic(string name)
    {
        if (name == currentMusic) return;
        currentMusic = name;
        // Новая музыка — в свободный источник, старая затухает
        var from = fadeIn;
        if (fadeOut != null && fadeOut != from) fadeOut.Stop(); // быстрое повторное переключение
        var to = from == musicA ? musicB : musicA;
        fadeOut = from;
        fadeIn = to;
        to.clip = Clip(name);
        to.volume = 0f;
        if (to.clip != null) to.Play(); else to.Stop();
        musicFade = 0f;
    }

    AudioSource fadeIn, fadeOut;

    /// <summary>
    /// Множитель высоты (и темпа) музыки: терминал «t' = t / 2» на время эффекта чуть замедляет музыку.
    /// Меняется плавно; 1 — обычная скорость.
    /// </summary>
    public static float MusicPitchTarget = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetPitch() => MusicPitchTarget = 1f;

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        HandleKeys();
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().isLoaded && TrainRoute.CurrentIndex < 0) MusicPitchTarget = 1f; // вне вагонов — всегда обычная
        float pitch = Mathf.MoveTowards(musicA.pitch, MusicPitchTarget, dt * 0.6f);
        musicA.pitch = musicB.pitch = pitch;
        HookPlayer();

        SwitchMusic(WantedMusic());
        // Во время выбора награды и на паузе музыка тише
        float duck = UpgradePopup.IsOpen || PauseMenu.IsOpen ? 0.55f : 1f;
        float target = MusicBase * GameSettings.MusicVolume * duck;
        musicFade = Mathf.Min(1f, musicFade + dt / FadeTime);
        if (fadeIn != null) fadeIn.volume = target * musicFade;
        if (fadeOut != null)
        {
            fadeOut.volume = Mathf.Min(fadeOut.volume, target * (1f - musicFade));
            if (musicFade >= 1f) { fadeOut.Stop(); fadeOut = null; }
        }

        // Гул поезда: в вагонах; на экране выбора вагона и в главном меню — громче (поезд снаружи)
        bool route = TrainRoute.CurrentIndex >= 0;
        var hp = PlayerHealth.Instance;
        float rumbleTarget = MainMenu.Current != null ? RumbleVolume * 1.3f
            : !route ? 0f : WagonSelectScreen.IsOpen ? RumbleVolume * 1.6f : (hp != null && hp.IsDead ? RumbleVolume * 0.4f : RumbleVolume);
        rumbleTarget *= GameSettings.SfxVolume;
        rumble.volume = Mathf.MoveTowards(rumble.volume, rumbleTarget, dt * 0.5f);

        // Джингл поражения — после звука смерти
        if (deadAt >= 0f && Time.unscaledTime - deadAt > 1.1f) { deadAt = -1f; Sfx.Play("game_over"); }
    }

    void HandleKeys()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.mKey.wasPressedThisFrame) Toast(GameSettings.ToggleMusic() ? "Music: On" : "Music: Off");
        if (kb.nKey.wasPressedThisFrame) Toast(GameSettings.ToggleSound() ? "Sound: On" : "Sound: Off");
    }

    static void Toast(string text)
    {
        var hp = PlayerHealth.Instance;
        if (hp != null) FloatingText.Show(text, hp.HitCenter + Vector2.up * 1.2f, Color.white);
    }

    // ================= События игры =================
    PlayerHealth hookedHealth;
    int lastHearts = -1;

    void HookPlayer()
    {
        var hp = PlayerHealth.Instance;
        if (hp == hookedHealth) return;
        if (hookedHealth != null) { hookedHealth.HeartsChanged -= OnHearts; hookedHealth.Died -= OnDied; }
        hookedHealth = hp;
        lastHearts = -1;
        if (hp != null) { hp.HeartsChanged += OnHearts; hp.Died += OnDied; }
    }

    void OnHearts(int current, int max)
    {
        if (lastHearts >= 0 && current < lastHearts && current > 0) Sfx.Play("player_hurt");
        lastHearts = current;
    }

    void OnDied()
    {
        Sfx.Play("player_death");
        deadAt = Time.unscaledTime;
    }

    void OnEnemyKilled(Enemy e)
    {
        bool boss = e != null && e.Definition != null && e.Definition.phaseTwoAt > 0f;
        Sfx.Play(boss ? "explosion" : "enemy_death", boss ? 1f : 0.8f);
    }

    void OnWaveStarted(int index, int total) => Sfx.Play("wave_start", 1f, 1f, 0f);

    float victoryAt;

    void OnCleared()
    {
        if (RunState.Started ? RunState.IsFinalCar : TrainRoute.IsLastWagon)
        {
            victory = true;
            victoryAt = Time.unscaledTime;
            Sfx.Play("victory", 1f, 1f, 0f);
        }
        else Sfx.Play("wagon_clear", 1f, 1f, 0f);
    }

    void OnDoorOpened() => Sfx.Play("door_open");
}
