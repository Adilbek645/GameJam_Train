using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Состояние забега между сценами. Забег — ClassesPerRun классов (Арифметика, Геометрия…), в каждом
/// CarsPerClass вагонов: обычные — бой с фигурами, последний — босс, нерешённая задача тысячелетия.
/// Между классами — выбор следующего класса и модификатора (WagonSelectScreen).
/// Улучшения пули — в Loadout. Статическое — переживает загрузку сцен; сбрасывается при новом забеге.
/// </summary>
public static class RunState
{
    public const int CarsPerClass = 5;
    public const int ClassesPerRun = 3;

    public static bool Started { get; private set; }
    /// <summary>Номер текущего вагона, с 1.</summary>
    public static int WagonNumber { get; private set; } = 1;
    public static int WagonsCleared => WagonNumber - 1;
    public static WagonType CurrentType { get; private set; }
    public static WagonModifier Modifier { get; private set; } = WagonCatalog.Calm;

    /// <summary>Номер класса в забеге (с 0) и вагона внутри класса (с 1).</summary>
    public static int ClassIndex { get; private set; }
    public static int CarInClass { get; private set; } = 1;
    public static bool IsBossCar => CarInClass >= CarsPerClass;
    public static bool IsFinalCar => IsBossCar && ClassIndex >= ClassesPerRun - 1;
    /// <summary>Задача тысячелетия — босс этого класса.</summary>
    public static string CurrentBoss { get; private set; }

    static readonly List<string> usedClasses = new List<string>();
    static readonly List<string> usedBosses = new List<string>();
    /// <summary>Задачи-боссы этого забега по порядку классов (для концовки).</summary>
    public static IReadOnlyList<string> Bosses => usedBosses;
    /// <summary>Time.time начала забега (паузы с timeScale = 0 не считаются).</summary>
    public static float StartedAt { get; private set; }
    public static bool ClassUsed(WagonType t) => t != null && usedClasses.Contains(t.id);

    /// <summary>Забег только что загружен из сохранения: сердца ровно как в снимке, без лечения за новый класс.</summary>
    public static bool Resumed;

    /// <summary>Сердца, перенесённые из прошлого вагона (-1 — полные).</summary>
    public static int Hearts = -1;
    public static int BonusHearts;

    // ---------- множители для врагов и квадрата ----------
    static float Depth => 1f + 0.15f * WagonsCleared;
    public static float EnemyHealthMult => Depth * Modifier.enemyHealth;
    /// <summary>
    /// Задачи тысячелетия крепнут быстрее глубины: пуля к 3-му классу сильнее в ~5 раз, а глубина даёт только ×3.1.
    /// По симуляции забега (медиана): 1-я задача ~28 с, 2-я ~38 с, 3-я ~48 с — финал самый долгий, а не самый лёгкий.
    /// </summary>
    public static float BossHealthMult => ClassIndex <= 0 ? 1f : ClassIndex == 1 ? 1.65f : 2.8f;
    public static float EnemySpeedMult => Modifier.enemySpeed;
    public static float BulletSpeedMult => Modifier.bulletSpeed;
    public static float EnemyCountMult => Modifier.enemyCount * (Modifier.extraWave ? 1.3f : 1f);
    public static bool ExtraWave => Modifier.extraWave;
    public static bool Darkness => Modifier.darkness;
    /// <summary>Удача сундуков: в сложных вагонах и с опасными модификаторами редкие сундуки выпадают чаще.</summary>
    public static float ChestLuck => Modifier.xp * (CurrentType != null ? CurrentType.xpBonus : 1f) * MetaProgress.Luck;

    // ---------- итог забега и π ----------
    public static int ProblemsSolved { get; private set; }
    public static bool Ended { get; private set; }
    public static int LastReward { get; private set; }
    static bool reviveUsed;

    /// <summary>Босс класса побеждён: задача решена (и открыта в кодексе).</summary>
    public static void SolveProblem()
    {
        ProblemsSolved++;
        MetaProgress.Discover("boss_" + CurrentBoss);
    }

    /// <summary>Забег окончен (смерть или победа): начислить π один раз. Возвращает начисленное.</summary>
    public static int EndRun(bool victory)
    {
        if (Ended || !Started) return LastReward;
        Ended = true;
        RunSave.Clear(); // забег кончился — продолжать нечего
        LastReward = MetaProgress.AwardRun(victory ? WagonNumber : WagonNumber - 1, ProblemsSolved, victory);
        return LastReward;
    }

    /// <summary>«Second Proof» из магазина: раз за забег пережить смертельный удар.</summary>
    public static bool TryRevive()
    {
        if (reviveUsed || !MetaProgress.HasRevive || !Started) return false;
        reviveUsed = true;
        return true;
    }
    public static float PlayerDamageMult => Modifier.playerDamage;
    public static float FireRateMult => Modifier.fireRate;
    public static float InvulnerabilityMult => Modifier.invulnerability;

    // ---------- забег ----------
    /// <summary>Сбросить всё (новый забег).</summary>
    public static void Reset()
    {
        Started = false;
        WagonNumber = 1;
        CurrentType = WagonCatalog.Types[0];
        Modifier = WagonCatalog.Calm;
        Hearts = -1; BonusHearts = 0;
        ClassIndex = 0; CarInClass = 1;
        usedClasses.Clear(); usedBosses.Clear();
        CurrentBoss = null;
        ProblemsSolved = 0; Ended = false; LastReward = 0; reviveUsed = false;
        Loadout.Reset();
    }

    /// <summary>Забег начался — с базовой пулей, без улучшений.</summary>
    public static void BeginRun(string sceneName)
    {
        if (WagonNumber == 1) CurrentType = WagonCatalog.TypeForScene(sceneName) ?? WagonCatalog.Types[0];
        Started = true;
        StartedAt = Time.time;
        BonusHearts += MetaProgress.ExtraHearts; // «Extra Heart» из магазина
        StartClass();
        Loadout.Invalidate();
    }

    /// <summary>Следующий вагон того же класса.</summary>
    public static void NextCar(int heartsNow)
    {
        WagonNumber++;
        CarInClass++;
        Hearts = heartsNow;
    }

    /// <summary>Босс класса побеждён — выбран следующий класс и модификатор.</summary>
    public static void EnterNextWagon(WagonType type, WagonModifier mod, int heartsNow)
    {
        WagonNumber++;
        ClassIndex++;
        CarInClass = 1;
        CurrentType = type;
        Modifier = mod ?? WagonCatalog.Calm;
        Hearts = heartsNow;
        StartClass();
        Loadout.Invalidate(); // модификатор меняет урон и скорострельность
    }

    /// <summary>Отладка (L в редакторе): перескочить на вагон с боссом текущего класса.</summary>
    public static void DebugSkipToBoss(int heartsNow)
    {
        WagonNumber += CarsPerClass - CarInClass;
        CarInClass = CarsPerClass;
        Hearts = heartsNow;
    }

    /// <summary>Класс начался: запомнить его и выбрать задачу-босса, которой ещё не было.</summary>
    static void StartClass()
    {
        if (CurrentType != null && !usedClasses.Contains(CurrentType.id)) usedClasses.Add(CurrentType.id);
        var left = new List<string>();
        foreach (var p in ShapeBestiary.Problems) if (!usedBosses.Contains(p.id)) left.Add(p.id);
        if (left.Count == 0) { usedBosses.Clear(); foreach (var p in ShapeBestiary.Problems) left.Add(p.id); }
        CurrentBoss = left[Random.Range(0, left.Count)];
        usedBosses.Add(CurrentBoss);
    }

    // ---------- сохранение (RunSave) ----------
    public static RunSave.Data Snapshot() => new RunSave.Data
    {
        wagon = WagonNumber, classIndex = ClassIndex, carInClass = CarInClass,
        type = CurrentType != null ? CurrentType.id : "", modifier = Modifier != null ? Modifier.id : "calm",
        boss = CurrentBoss, bonusHearts = BonusHearts, problems = ProblemsSolved, reviveUsed = reviveUsed,
        elapsed = Mathf.Max(0f, Time.time - StartedAt),
        usedClasses = new List<string>(usedClasses), usedBosses = new List<string>(usedBosses),
    };

    public static void Restore(RunSave.Data d)
    {
        Reset();
        WagonNumber = Mathf.Max(1, d.wagon);
        ClassIndex = Mathf.Clamp(d.classIndex, 0, ClassesPerRun - 1);
        CarInClass = Mathf.Clamp(d.carInClass, 1, CarsPerClass);
        CurrentType = System.Array.Find(WagonCatalog.Types, t => t.id == d.type) ?? WagonCatalog.Types[0];
        Modifier = System.Array.Find(WagonCatalog.Modifiers, m => m.id == d.modifier) ?? WagonCatalog.Calm;
        usedClasses.AddRange(d.usedClasses);
        usedBosses.AddRange(d.usedBosses);
        CurrentBoss = string.IsNullOrEmpty(d.boss) && usedBosses.Count > 0 ? usedBosses[usedBosses.Count - 1] : d.boss;
        BonusHearts = d.bonusHearts;
        ProblemsSolved = d.problems;
        reviveUsed = d.reviveUsed;
        Hearts = d.hearts;
        StartedAt = Time.time - d.elapsed;
        Started = true;   // BeginRun не нужен: класс и босс уже выбраны
        Resumed = true;
    }

    /// <summary>Сцена запущена напрямую из редактора (не с первого вагона) — подстроиться под неё.</summary>
    public static void SyncWithScene(string sceneName)
    {
        var t = WagonCatalog.TypeForScene(sceneName);
        if (t != null && !Started) CurrentType = t;
    }
}

/// <summary>
/// Меню, которые ставят игру на паузу (выбор заклинания, выбор вагона).
/// Пока открыто хоть одно — Time.timeScale = 0 и ввод мага выключен.
/// </summary>
public static class GameMenus
{
    static int open;
    static float closedAt = -10f;

    public static bool Blocking => open > 0;
    /// <summary>Меню открыто или только что закрылось (чтобы клик по карточке не стал выстрелом).</summary>
    public static bool InputBlocked => open > 0 || Time.unscaledTime - closedAt < 0.25f;

    public static void Push()
    {
        open++;
        Time.timeScale = 0f;
    }

    public static void Pop()
    {
        open = Mathf.Max(0, open - 1);
        if (open == 0)
        {
            Time.timeScale = 1f;
            closedAt = Time.unscaledTime;
        }
    }

    /// <summary>Сброс при загрузке сцены (меню старой сцены уничтожены).</summary>
    public static void ResetAll()
    {
        open = 0;
        Time.timeScale = 1f;
    }
}
