using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Заклинание мага в забеге: исходный ассет + уровень прокачки (1–3).</summary>
[Serializable]
public class OwnedSpell
{
    public SpellDefinition source;
    public int level = 1;
}

/// <summary>
/// Состояние забега между сценами: номер вагона, модификатор, уровень и опыт мага, мана, заклинания.
/// Статическое — переживает загрузку сцен; сбрасывается при новом забеге.
/// </summary>
public static class RunState
{
    public const int MaxSpellLevel = 3;
    /// <summary>Сколько обычных вагонов до локомотива с боссом.</summary>
    public const int WagonsBeforeBoss = 4;
    public const float BaseMaxMana = 100f;
    public const float BaseManaRegen = 12f;

    public static bool Started { get; private set; }
    /// <summary>Номер текущего вагона, с 1.</summary>
    public static int WagonNumber { get; private set; } = 1;
    public static int WagonsCleared => WagonNumber - 1;
    public static WagonType CurrentType { get; private set; }
    public static WagonModifier Modifier { get; private set; } = WagonCatalog.Calm;
    public static bool NextIsBoss => WagonNumber >= WagonsBeforeBoss;

    public static int Level { get; private set; } = 1;
    public static int Xp { get; private set; }
    public static int XpToNext => 12 + 8 * (Level - 1);
    /// <summary>Сколько повышений уровня ждут выбора награды.</summary>
    public static int PendingLevelUps { get; set; }
    /// <summary>В этом вагоне ждёт выбор прокачки мага (каждый второй новый вагон).</summary>
    public static bool PendingMageUpgrade { get; set; }

    public static float Mana = BaseMaxMana;
    public static float MaxMana = BaseMaxMana;
    /// <summary>Сердца, перенесённые из прошлого вагона (-1 — полные).</summary>
    public static int Hearts = -1;
    public static int BonusHearts;

    public static readonly List<OwnedSpell> Spells = new List<OwnedSpell>();

    public static event Action XpChanged;
    public static event Action<int> LeveledUp;
    public static event Action SpellsChanged;

    // ---------- множители для врагов и мага ----------
    static float Depth => 1f + 0.15f * WagonsCleared;
    public static float EnemyHealthMult => Depth * Modifier.enemyHealth;
    public static float EnemySpeedMult => Modifier.enemySpeed;
    public static float BulletSpeedMult => Modifier.bulletSpeed;
    public static float EnemyCountMult => Modifier.enemyCount;
    public static bool ExtraWave => Modifier.extraWave;
    public static bool Darkness => Modifier.darkness;
    public static float XpMult => Modifier.xp * (CurrentType != null ? CurrentType.xpBonus : 1f);
    public static float PlayerDamageMult => Modifier.playerDamage * MagePerks.DamageMult;
    public static float ManaRegen => BaseManaRegen * Modifier.manaRegen * MagePerks.ManaRegenMult;
    public static float InvulnerabilityMult => Modifier.invulnerability * MagePerks.InvulnerabilityMult;

    // ---------- забег ----------
    /// <summary>Сбросить всё (новый забег). Начальное заклинание выберет игрок.</summary>
    public static void Reset()
    {
        Started = false;
        WagonNumber = 1;
        CurrentType = WagonCatalog.Types[0];
        Modifier = WagonCatalog.Calm;
        Level = 1; Xp = 0; PendingLevelUps = 0;
        PendingMageUpgrade = false;
        MagePerks.Reset();
        MaxMana = BaseMaxMana; Mana = MaxMana;
        Hearts = -1; BonusHearts = 0;
        Spells.Clear();
    }

    /// <summary>Начать забег с выбранным заклинанием.</summary>
    public static void Begin(SpellDefinition starting, string sceneName)
    {
        if (Spells.Count == 0 && WagonNumber == 1) CurrentType = WagonCatalog.TypeForScene(sceneName) ?? WagonCatalog.Types[0];
        Spells.Clear();
        Spells.Add(new OwnedSpell { source = starting, level = 1 });
        Started = true;
        SpellsChanged?.Invoke();
    }

    /// <summary>Выбран следующий вагон и модификатор.</summary>
    public static void EnterNextWagon(WagonType type, WagonModifier mod, int heartsNow)
    {
        WagonNumber++;
        if (WagonNumber % MagePerks.Every == 0) PendingMageUpgrade = true;
        CurrentType = type;
        Modifier = mod ?? WagonCatalog.Calm;
        Hearts = heartsNow;
    }

    /// <summary>Сцена запущена напрямую из редактора (не с первого вагона) — подстроиться под неё.</summary>
    public static void SyncWithScene(string sceneName)
    {
        var t = WagonCatalog.TypeForScene(sceneName);
        if (t != null && !Started) CurrentType = t;
    }

    // ---------- опыт ----------
    public static void AddXp(int amount)
    {
        if (amount <= 0) return;
        Xp += amount;
        while (Xp >= XpToNext)
        {
            Xp -= XpToNext;
            Level++;
            PendingLevelUps++;
            LeveledUp?.Invoke(Level);
        }
        XpChanged?.Invoke();
    }

    // ---------- заклинания ----------
    public static OwnedSpell Find(SpellDefinition source)
    {
        foreach (var s in Spells) if (s.source == source) return s;
        return null;
    }

    public static void AddOrUpgrade(SpellDefinition source)
    {
        var owned = Find(source);
        if (owned == null) Spells.Add(new OwnedSpell { source = source, level = 1 });
        else owned.level = Mathf.Min(MaxSpellLevel, owned.level + 1);
        SpellsChanged?.Invoke();
    }

    /// <summary>Пересобрать заклинания мага (изменились общие множители — урон, перезарядка).</summary>
    public static void RebuildSpells() => SpellsChanged?.Invoke();

    /// <summary>Копии заклинаний с учётом уровня и модификатора вагона (ассеты не меняются).</summary>
    public static List<SpellDefinition> BuildRuntimeSpells()
    {
        var list = new List<SpellDefinition>();
        foreach (var s in Spells)
            if (s.source != null) list.Add(BuildSpell(s.source, s.level));
        return list;
    }

    public static SpellDefinition BuildSpell(SpellDefinition src, int level)
    {
        var s = UnityEngine.Object.Instantiate(src);
        s.name = src.name;
        if (level >= 2)
        {
            s.damage *= 1.3f;
            s.cooldown *= 0.85f;
        }
        if (level >= 3)
        {
            s.projectileCount += 1;
            s.spreadAngle = Mathf.Max(s.spreadAngle, 12f);
            s.pierce += 1;
            s.scale *= 1.15f;
        }
        s.damage *= PlayerDamageMult;
        s.cooldown *= MagePerks.CooldownMult;
        return s;
    }

    /// <summary>Что даёт следующий уровень заклинания (для карточки).</summary>
    public static string UpgradeText(int toLevel)
    {
        switch (toLevel)
        {
            case 2: return "Damage +30%, cooldown -15%";
            case 3: return "+1 shot, +1 pierce, bigger shots";
            default: return "";
        }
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
