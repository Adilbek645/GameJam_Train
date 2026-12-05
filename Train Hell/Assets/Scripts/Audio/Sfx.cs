using System.Collections.Generic;
using UnityEngine;

/// <summary>Все звуки игры. Генерируются кодом при первом использовании — файлов нет.</summary>
public enum SfxId
{
    CastFire, CastIce, CastWind, CastLightning, CastHoly,
    EnemyHit, Burn, EnemyDie, BossDie, BossRoar,
    EnemyWindup, EnemyShoot, Swing, Dash,
    PlayerHurt, PlayerDie,
    PropHit, PropBreak, WallHit,
    Explosion, Steam, Shatter, Gust, Smite, Zap, Ignite,
    Block, Barrier, Grab, Throw,
    DoorOpen, WaveStart, Victory, UiTick,
}

/// <summary>
/// Процедурные звуки в духе ретро-синтезатора: квадрат, пила, синус, треугольник и шум
/// с понижением/повышением тона и затуханием. Проигрываются из общего пула источников,
/// один и тот же звук не играет чаще раза в 35 мс и не больше 3 копий одновременно.
/// Громкость — клавиша M (100% → 50% → 0%), хранится в PlayerPrefs.
/// </summary>
public static class Sfx
{
    const int SampleRate = 22050;
    const int PoolSize = 20;
    const int MaxCopies = 3;
    const float MinGap = 0.035f;
    const float Master = 0.55f;
    const string VolumeKey = "TH.sfxVolume";

    enum Wave { Square, Saw, Sine, Triangle, Noise }

    struct Layer
    {
        public Wave wave;
        public float f0, f1, start, dur, vol, attack, curve, lowpass, duty, vibHz, vibDepth;
    }

    static readonly Dictionary<SfxId, AudioClip> clips = new Dictionary<SfxId, AudioClip>();
    static readonly Dictionary<SfxId, float> lastPlayed = new Dictionary<SfxId, float>();
    static AudioSource[] pool;
    static int next;
    static float volume = -1f;

    public static float Volume
    {
        get { if (volume < 0f) volume = PlayerPrefs.GetFloat(VolumeKey, 1f); return volume; }
        set { volume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(VolumeKey, volume); }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        pool = null;
        next = 0;
        volume = -1f;
        lastPlayed.Clear();
    }

    /// <summary>Сыграть звук. at — точка в мире (для панорамы влево/вправо).</summary>
    public static void Play(SfxId id, Vector2? at = null, float vol = 1f, bool varyPitch = true)
    {
        if (Volume <= 0f || vol <= 0f) return;
        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(id, out float last) && now - last < MinGap) return;

        var clip = Clip(id);
        EnsurePool();
        int copies = 0;
        foreach (var s in pool) if (s.isPlaying && s.clip == clip) copies++;
        if (copies >= MaxCopies) return;
        lastPlayed[id] = now;

        var src = FreeSource();
        src.clip = clip;
        src.volume = Master * Volume * vol;
        src.pitch = varyPitch ? Random.Range(0.94f, 1.06f) : 1f;
        src.panStereo = Pan(at);
        src.Play();
    }

    static float Pan(Vector2? at)
    {
        var cam = Camera.main;
        if (at == null || cam == null) return 0f;
        return Mathf.Clamp((at.Value.x - cam.transform.position.x) / 8f, -0.6f, 0.6f);
    }

    static void EnsurePool()
    {
        if (pool != null && pool[0] != null) return;
        var go = new GameObject("Sfx");
        Object.DontDestroyOnLoad(go);
        pool = new AudioSource[PoolSize];
        for (int i = 0; i < PoolSize; i++)
        {
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            pool[i] = s;
        }
    }

    static AudioSource FreeSource()
    {
        for (int i = 0; i < PoolSize; i++)
        {
            var s = pool[(next + i) % PoolSize];
            if (!s.isPlaying) { next = (next + i + 1) % PoolSize; return s; }
        }
        var oldest = pool[next]; // все заняты — перебиваем самый давний
        next = (next + 1) % PoolSize;
        return oldest;
    }

    // ================= Синтез =================
    static AudioClip Clip(SfxId id)
    {
        if (clips.TryGetValue(id, out var c) && c != null) return c;
        var layers = Recipe(id);
        float[] data = Render(layers, (int)id * 7919 + 17);
        c = AudioClip.Create("sfx_" + id, data.Length, 1, SampleRate, false);
        c.SetData(data, 0);
        clips[id] = c;
        return c;
    }

    static float[] Render(Layer[] layers, int seed)
    {
        float length = 0f;
        foreach (var l in layers) length = Mathf.Max(length, l.start + l.dur);
        int n = Mathf.CeilToInt((length + 0.01f) * SampleRate);
        var buf = new float[n];
        var rng = new System.Random(seed);

        foreach (var l in layers)
        {
            int s0 = (int)(l.start * SampleRate);
            int len = (int)(l.dur * SampleRate);
            double phase = 0;
            float held = 0f, lp = 0f;
            float lpAlpha = l.lowpass > 0f ? 1f - Mathf.Exp(-2f * Mathf.PI * l.lowpass / SampleRate) : 1f;
            float duty = l.duty > 0f ? l.duty : 0.5f;

            for (int i = 0; i < len && s0 + i < n; i++)
            {
                float p = i / (float)len;
                float t = i / (float)SampleRate;
                // экспоненциальный сдвиг тона звучит естественнее линейного
                float f = l.f0 * Mathf.Pow(l.f1 / l.f0, p);
                if (l.vibHz > 0f) f *= 1f + l.vibDepth * Mathf.Sin(2f * Mathf.PI * l.vibHz * t);
                double prev = phase;
                phase += f / SampleRate;
                float ph = (float)(phase - System.Math.Floor(phase));

                float v;
                switch (l.wave)
                {
                    case Wave.Square: v = ph < duty ? 1f : -1f; break;
                    case Wave.Saw: v = 2f * ph - 1f; break;
                    case Wave.Sine: v = Mathf.Sin(2f * Mathf.PI * ph); break;
                    case Wave.Triangle: v = 1f - 4f * Mathf.Abs(ph - 0.5f); break;
                    default:
                        // шум «сэмпл-энд-холд»: частота задаёт зернистость (высокая — шипение, низкая — хруст)
                        if (System.Math.Floor(phase) != System.Math.Floor(prev) || i == 0)
                            held = (float)(rng.NextDouble() * 2.0 - 1.0);
                        v = held;
                        break;
                }
                lp += (v - lp) * lpAlpha;
                v = lp;

                float a = l.attack > 0f ? Mathf.Clamp01(t / l.attack) : 1f;
                float d = Mathf.Pow(1f - p, l.curve > 0f ? l.curve : 2f);
                buf[s0 + i] += v * a * d * l.vol;
            }
        }

        // мягкий клиппинг, нормализация и микро-фейды против щелчков
        float peak = 0.0001f;
        for (int i = 0; i < n; i++) { buf[i] = (float)System.Math.Tanh(buf[i] * 1.2f); peak = Mathf.Max(peak, Mathf.Abs(buf[i])); }
        float gain = 0.9f / peak;
        int fade = Mathf.Min(n / 4, SampleRate / 330);
        for (int i = 0; i < n; i++)
        {
            float g = gain;
            if (i < fade) g *= i / (float)fade;
            if (i > n - fade) g *= (n - i) / (float)fade;
            buf[i] *= g;
        }
        return buf;
    }

    static Layer L(Wave w, float f0, float f1, float dur, float vol, float start = 0f, float attack = 0.002f,
                   float curve = 2f, float lowpass = 0f, float duty = 0.5f, float vibHz = 0f, float vibDepth = 0f) =>
        new Layer { wave = w, f0 = f0, f1 = f1, dur = dur, vol = vol, start = start, attack = attack,
                    curve = curve, lowpass = lowpass, duty = duty, vibHz = vibHz, vibDepth = vibDepth };

    static Layer[] Recipe(SfxId id)
    {
        const Wave Sq = Wave.Square, Sw = Wave.Saw, Si = Wave.Sine, Tr = Wave.Triangle, No = Wave.Noise;
        switch (id)
        {
            case SfxId.CastFire: return new[] { L(No, 7000, 3000, 0.2f, 0.7f, lowpass: 2500), L(Sq, 220, 110, 0.12f, 0.25f) };
            case SfxId.CastIce: return new[] { L(Si, 1400, 2400, 0.1f, 0.5f), L(Si, 2800, 3600, 0.08f, 0.3f, 0.03f), L(No, 9000, 9000, 0.06f, 0.2f, lowpass: 6000) };
            case SfxId.CastWind: return new[] { L(No, 9000, 9000, 0.3f, 0.8f, attack: 0.08f, curve: 1.5f, lowpass: 1200) };
            case SfxId.CastLightning: return new[] { L(No, 1500, 600, 0.14f, 0.6f), L(Sq, 900, 300, 0.08f, 0.25f, duty: 0.25f) };
            case SfxId.CastHoly: return new[] { L(Si, 660, 700, 0.2f, 0.4f), L(Si, 990, 1050, 0.2f, 0.3f), L(Tr, 1320, 1320, 0.15f, 0.2f, 0.04f) };

            case SfxId.EnemyHit: return new[] { L(Sq, 180, 70, 0.08f, 0.5f), L(No, 4000, 2000, 0.05f, 0.5f, lowpass: 3000) };
            case SfxId.Burn: return new[] { L(No, 6000, 6000, 0.08f, 0.3f, lowpass: 3000) };
            case SfxId.EnemyDie: return new[] { L(Sq, 420, 50, 0.3f, 0.45f), L(No, 3000, 500, 0.25f, 0.4f, lowpass: 2500) };
            case SfxId.BossDie: return new[] { L(No, 2000, 200, 1.0f, 0.8f, curve: 1.5f, lowpass: 1500), L(Sq, 120, 30, 0.9f, 0.5f), L(Si, 60, 30, 1.0f, 0.6f) };
            case SfxId.BossRoar: return new[] { L(Sw, 90, 60, 0.7f, 0.6f, attack: 0.1f, lowpass: 1200, vibHz: 9, vibDepth: 0.15f), L(No, 800, 800, 0.6f, 0.4f, lowpass: 600) };

            case SfxId.EnemyWindup: return new[] { L(Si, 300, 700, 0.18f, 0.3f, attack: 0.12f, curve: 0.5f) };
            case SfxId.EnemyShoot: return new[] { L(Sq, 700, 350, 0.06f, 0.35f, duty: 0.25f) };
            case SfxId.Swing: return new[] { L(No, 9000, 9000, 0.12f, 0.5f, attack: 0.03f, lowpass: 2000) };
            case SfxId.Dash: return new[] { L(No, 9000, 9000, 0.2f, 0.6f, attack: 0.04f, lowpass: 900), L(Sw, 160, 90, 0.15f, 0.2f) };

            case SfxId.PlayerHurt: return new[] { L(Sw, 520, 140, 0.22f, 0.5f, vibHz: 30, vibDepth: 0.1f, lowpass: 3000), L(No, 5000, 5000, 0.06f, 0.4f, lowpass: 3000) };
            case SfxId.PlayerDie: return new[] { L(Sq, 440, 55, 0.9f, 0.5f, curve: 1f, vibHz: 6, vibDepth: 0.05f), L(No, 2000, 2000, 0.5f, 0.3f, lowpass: 800) };

            case SfxId.PropHit: return new[] { L(Si, 190, 120, 0.07f, 0.6f), L(No, 3000, 3000, 0.03f, 0.4f, lowpass: 2000) };
            case SfxId.PropBreak: return new[] { L(No, 1800, 400, 0.28f, 0.7f, lowpass: 3000), L(Si, 150, 70, 0.12f, 0.5f) };
            case SfxId.WallHit: return new[] { L(No, 5000, 5000, 0.05f, 0.4f, lowpass: 2500), L(Si, 400, 200, 0.04f, 0.2f) };

            case SfxId.Explosion: return new[] { L(No, 1200, 150, 0.7f, 0.9f, curve: 1.6f, lowpass: 1400), L(Si, 80, 35, 0.5f, 0.7f) };
            case SfxId.Steam: return new[] { L(No, 11000, 11000, 0.5f, 0.5f, attack: 0.02f, curve: 1f, lowpass: 7000) };
            case SfxId.Shatter: return new[] { L(No, 10000, 10000, 0.25f, 0.5f, lowpass: 9000), L(Si, 2600, 2600, 0.3f, 0.25f), L(Si, 3700, 3700, 0.25f, 0.2f), L(Tr, 1800, 1800, 0.2f, 0.2f, 0.02f) };
            case SfxId.Gust: return new[] { L(No, 9000, 9000, 0.45f, 0.7f, attack: 0.15f, lowpass: 1500), L(Si, 500, 900, 0.3f, 0.15f) };
            case SfxId.Smite: return new[] { L(Tr, 880, 880, 0.35f, 0.35f), L(Tr, 1320, 1320, 0.3f, 0.3f, 0.05f), L(Tr, 1760, 1760, 0.25f, 0.25f, 0.1f) };
            case SfxId.Zap: return new[] { L(No, 2500, 900, 0.09f, 0.5f) };
            case SfxId.Ignite: return new[] { L(No, 4000, 4000, 0.25f, 0.35f, attack: 0.04f, lowpass: 1800) };

            case SfxId.Block: return new[] { L(Tr, 1500, 1200, 0.12f, 0.4f), L(Sq, 3000, 3000, 0.03f, 0.15f) };
            case SfxId.Barrier: return new[] { L(Si, 400, 900, 0.25f, 0.4f, attack: 0.03f), L(Si, 800, 1800, 0.2f, 0.2f) };
            case SfxId.Grab: return new[] { L(Si, 300, 600, 0.1f, 0.4f) };
            case SfxId.Throw: return new[] { L(No, 8000, 8000, 0.18f, 0.5f, attack: 0.05f, lowpass: 2500), L(Si, 600, 250, 0.12f, 0.2f) };

            case SfxId.DoorOpen: return new[] { L(Sq, 330, 330, 0.12f, 0.3f), L(Sq, 495, 495, 0.25f, 0.3f, 0.12f), L(No, 600, 600, 0.5f, 0.3f, lowpass: 400) };
            case SfxId.WaveStart: return new[] { L(Sq, 220, 220, 0.18f, 0.3f, attack: 0.02f, duty: 0.3f, lowpass: 2500), L(Sq, 330, 330, 0.3f, 0.3f, 0.18f, duty: 0.3f, lowpass: 2500) };
            case SfxId.Victory: return new[] { L(Sq, 523, 523, 0.25f, 0.3f), L(Sq, 659, 659, 0.25f, 0.3f, 0.1f), L(Sq, 784, 784, 0.25f, 0.3f, 0.2f), L(Sq, 1047, 1047, 0.6f, 0.3f, 0.3f, curve: 1.2f) };
            default: return new[] { L(Sq, 1200, 1200, 0.03f, 0.25f) }; // UiTick
        }
    }
}
