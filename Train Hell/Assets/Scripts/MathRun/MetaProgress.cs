using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Покупка в магазине главного меню (за π): постоянный бонус ко всем забегам.</summary>
public class ShopItem
{
    public string id, symbol, title, desc;
    public int[] costs;                       // цена каждого уровня
    public int MaxLevel => costs.Length;
}

/// <summary>
/// Между забегами (PlayerPrefs): валюта π, уровни покупок магазина, открытые записи кодекса
/// (найденные улучшения и решённые задачи тысячелетия), рекорды.
/// π даётся после смерти или победы: за пройденные вагоны, решённые задачи и победу.
/// </summary>
public static class MetaProgress
{
    const string Prefix = "TrainHell.Meta.";

    public static readonly ShopItem[] Shop =
    {
        new ShopItem { id = "heart", symbol = "♥+1", title = "Extra Heart", desc = "+1 max heart in every run", costs = new[] { 25, 60, 120 } },
        new ShopItem { id = "damage", symbol = "×1.1", title = "Sharp Bullets", desc = "+10% bullet damage", costs = new[] { 20, 45, 90 } },
        new ShopItem { id = "rate", symbol = "Δt", title = "Quick Trigger", desc = "+8% fire rate", costs = new[] { 20, 45, 90 } },
        new ShopItem { id = "luck", symbol = "p↑", title = "Lucky Chests", desc = "Rarer upgrades drop more often", costs = new[] { 30, 70, 140 } },
        new ShopItem { id = "start", symbol = "x₀", title = "Initial Value", desc = "Start each run with a common upgrade", costs = new[] { 40, 100 } },
        new ShopItem { id = "bosschest", symbol = "Q.E.D.", title = "Proof Reward", desc = "Solved problems drop a second, rarer chest", costs = new[] { 80 } },
        new ShopItem { id = "revive", symbol = "∃!", title = "Second Proof", desc = "Once per run, survive a fatal hit with 2 hearts", costs = new[] { 150 } },
    };

    public static event Action Changed;

    // ---------- π ----------
    public static int Pi
    {
        get => PlayerPrefs.GetInt(Prefix + "Pi", 0);
        private set { PlayerPrefs.SetInt(Prefix + "Pi", Mathf.Max(0, value)); PlayerPrefs.Save(); Changed?.Invoke(); }
    }

    public static int TotalPiEarned => PlayerPrefs.GetInt(Prefix + "PiTotal", 0);
    public static int BestCars => PlayerPrefs.GetInt(Prefix + "BestCars", 0);
    public static int Runs => PlayerPrefs.GetInt(Prefix + "Runs", 0);

    /// <summary>Сколько π за забег: 3 за каждый пройденный вагон, 15 за решённую задачу, 31 за победу.</summary>
    public static int RunReward(int carsCleared, int problemsSolved, bool victory)
        => carsCleared * 4 + problemsSolved * 20 + (victory ? 31 : 0); // смерть на 6-м вагоне ≈ 44π, победа — 151π

    /// <summary>Забег закончился: начислить π (один раз за забег). Возвращает начисленное.</summary>
    public static int AwardRun(int carsCleared, int problemsSolved, bool victory)
    {
        int pi = RunReward(carsCleared, problemsSolved, victory);
        PlayerPrefs.SetInt(Prefix + "PiTotal", TotalPiEarned + pi);
        PlayerPrefs.SetInt(Prefix + "Runs", Runs + 1);
        if (carsCleared > BestCars) PlayerPrefs.SetInt(Prefix + "BestCars", carsCleared);
        Pi += pi;
        return pi;
    }

#if UNITY_EDITOR
    /// <summary>Отладка: добавить π (клавиша F12 в магазине, только в редакторе).</summary>
    public static void DebugAddPi(int amount) => Pi += amount;
#endif

    // ---------- магазин ----------
    public static int Level(string id) => PlayerPrefs.GetInt(Prefix + "Shop." + id, 0);

    public static int NextCost(ShopItem item)
    {
        int lvl = Level(item.id);
        return lvl < item.MaxLevel ? item.costs[lvl] : -1;
    }

    public static bool TryBuy(ShopItem item)
    {
        int cost = NextCost(item);
        if (cost < 0 || Pi < cost) return false;
        PlayerPrefs.SetInt(Prefix + "Shop." + item.id, Level(item.id) + 1);
        Pi -= cost; // сохраняет и вызывает Changed
        return true;
    }

    // Бонусы магазина для забега
    public static int ExtraHearts => Level("heart");
    public static float DamageMult => 1f + 0.1f * Level("damage");
    public static float FireRateMult => 1f + 0.08f * Level("rate");
    public static float Luck => 1f + 0.15f * Level("luck");
    public static int StartUpgrades => Level("start");
    public static bool BossChest => Level("bosschest") > 0;
    public static bool HasRevive => Level("revive") > 0;

    // ---------- кодекс ----------
    static HashSet<string> codex;

    static HashSet<string> Codex
    {
        get
        {
            if (codex != null) return codex;
            codex = new HashSet<string>();
            foreach (var id in PlayerPrefs.GetString(Prefix + "Codex", "").Split(','))
                if (!string.IsNullOrEmpty(id)) codex.Add(id);
            return codex;
        }
    }

    public static bool Discovered(string id) => Codex.Contains(id);

    /// <summary>Открыть запись кодекса. true — открыта впервые.</summary>
    public static bool Discover(string id)
    {
        if (string.IsNullOrEmpty(id) || !Codex.Add(id)) return false;
        PlayerPrefs.SetString(Prefix + "Codex", string.Join(",", Codex));
        PlayerPrefs.Save();
        Changed?.Invoke();
        return true;
    }

    public static int DiscoveredUpgrades
    {
        get { int n = 0; foreach (var u in MathUpgrades.All) if (Discovered(u.id)) n++; return n; }
    }

    public static int SolvedProblems
    {
        get { int n = 0; foreach (var p in ShapeBestiary.Problems) if (Discovered("boss_" + p.id)) n++; return n; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache() { codex = null; Changed = null; }
}
