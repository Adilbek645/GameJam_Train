using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Редкость улучшения и сундука.</summary>
public enum Rarity { Common, Rare, Epic, Legendary, Mythic }

public static class Rarities
{
    public static readonly Rarity[] All = { Rarity.Common, Rarity.Rare, Rarity.Epic, Rarity.Legendary, Rarity.Mythic };

    public static Color Color(Rarity r) => r switch
    {
        Rarity.Common => new Color(0.8f, 0.82f, 0.88f),
        Rarity.Rare => new Color(0.35f, 0.68f, 1f),
        Rarity.Epic => new Color(0.75f, 0.45f, 1f),
        Rarity.Legendary => new Color(1f, 0.74f, 0.25f),
        _ => new Color(1f, 0.32f, 0.5f),
    };

    /// <summary>Цвет для показа: мифический переливается радугой.</summary>
    public static Color Display(Rarity r, float time)
    {
        if (r != Rarity.Mythic) return Color(r);
        return UnityEngine.Color.HSVToRGB(Mathf.Repeat(time * 0.35f, 1f), 0.55f, 1f);
    }

    public static string Name(Rarity r) => r switch
    {
        Rarity.Common => "COMMON",
        Rarity.Rare => "RARE",
        Rarity.Epic => "EPIC",
        Rarity.Legendary => "LEGENDARY",
        _ => "MYTHIC",
    };

    /// <summary>Шанс выпадения из сундука (в долях от суммы).</summary>
    public static float Weight(Rarity r) => r switch
    {
        Rarity.Common => 55f,
        Rarity.Rare => 27f,
        Rarity.Epic => 12f,
        Rarity.Legendary => 5f,
        _ => 1f,
    };

    /// <summary>Случайная редкость сундука. luck &gt; 1 сдвигает шансы к редким.</summary>
    public static Rarity Roll(float luck = 1f)
    {
        float total = 0f;
        foreach (var r in All) total += Weighted(r, luck);
        float pick = UnityEngine.Random.value * total;
        foreach (var r in All)
        {
            pick -= Weighted(r, luck);
            if (pick <= 0f) return r;
        }
        return Rarity.Common;
    }

    static float Weighted(Rarity r, float luck) => Weight(r) * (r == Rarity.Common ? 1f : Mathf.Pow(Mathf.Max(0.1f, luck), (int)r));

    public static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
}

/// <summary>Математическое улучшение пули или квадрата. Берётся из сундука, повторное — усиливает.</summary>
public class MathUpgrade
{
    public string id, symbol, title, desc;
    public Rarity rarity;
    public int maxStacks = 1;
}

/// <summary>Все улучшения игры. Открываются в сундуках; в будущем — в кодексе.</summary>
public static class MathUpgrades
{
    public static readonly MathUpgrade[] All =
    {
        // ---------- обычные ----------
        new MathUpgrade { id = "plus", symbol = "+1", title = "Increment", desc = "+25% damage", rarity = Rarity.Common, maxStacks = 5 },
        new MathUpgrade { id = "abs", symbol = "|x|", title = "Absolute Value", desc = "Bullets bounce off walls", rarity = Rarity.Common, maxStacks = 3 },
        new MathUpgrade { id = "delta", symbol = "Δt", title = "Small Step", desc = "+15% fire rate", rarity = Rarity.Common, maxStacks = 5 },
        new MathUpgrade { id = "velocity", symbol = "v²", title = "Velocity", desc = "+25% bullet speed and range", rarity = Rarity.Common, maxStacks = 3 },
        new MathUpgrade { id = "heart", symbol = "♥+1", title = "Identity", desc = "+1 max heart and heal 1", rarity = Rarity.Common, maxStacks = 3 },
        new MathUpgrade { id = "step", symbol = "dx", title = "Shortcut", desc = "+12% move speed", rarity = Rarity.Common, maxStacks = 3 },
        new MathUpgrade { id = "mod", symbol = "mod 3", title = "Modulo", desc = "Every 3rd shot hits much harder", rarity = Rarity.Common, maxStacks = 3 },
        new MathUpgrade { id = "approx", symbol = "≈", title = "Approximation", desc = "Bigger bullets, easier to hit", rarity = Rarity.Common, maxStacks = 3 },
        // ---------- редкие ----------
        new MathUpgrade { id = "half", symbol = "÷2", title = "Division", desc = "Bullets split in two on hit", rarity = Rarity.Rare, maxStacks = 2 },
        new MathUpgrade { id = "square", symbol = "x²", title = "Square Law", desc = "Damage grows with distance", rarity = Rarity.Rare, maxStacks = 2 },
        new MathUpgrade { id = "induction", symbol = "n+1", title = "Induction", desc = "+1 bullet per shot", rarity = Rarity.Rare, maxStacks = 3 },
        new MathUpgrade { id = "secant", symbol = "sec", title = "Secant", desc = "Bullets pierce +1 enemy", rarity = Rarity.Rare, maxStacks = 3 },
        new MathUpgrade { id = "neg", symbol = "−x", title = "Negation", desc = "Also fires a bullet backwards", rarity = Rarity.Rare },
        new MathUpgrade { id = "fact", symbol = "n!", title = "Factorial", desc = "10% chance to deal triple damage", rarity = Rarity.Rare, maxStacks = 3 },
        new MathUpgrade { id = "lambda", symbol = "λ", title = "Lambda Chain", desc = "Hits arc to a nearby enemy", rarity = Rarity.Rare, maxStacks = 2 },
        new MathUpgrade { id = "sqrt", symbol = "√", title = "Square Root", desc = "+40% damage to enemies below half health", rarity = Rarity.Rare, maxStacks = 2 },
        // ---------- эпические ----------
        new MathUpgrade { id = "sine", symbol = "sin", title = "Sine Wave", desc = "Bullets turn into lasers that fly in a sine wave", rarity = Rarity.Epic },
        new MathUpgrade { id = "derivative", symbol = "d/dx", title = "Derivative", desc = "Bullets home in on enemies", rarity = Rarity.Epic, maxStacks = 2 },
        new MathUpgrade { id = "sum", symbol = "Σ", title = "Summation", desc = "Bullets explode on hit", rarity = Rarity.Epic, maxStacks = 2 },
        new MathUpgrade { id = "log", symbol = "log", title = "Logarithm", desc = "Hits slow enemies down", rarity = Rarity.Epic, maxStacks = 2 },
        new MathUpgrade { id = "tan", symbol = "tan", title = "Tangent", desc = "Bullets speed up in flight and hit harder", rarity = Rarity.Epic },
        new MathUpgrade { id = "partial", symbol = "∂", title = "Partial Fractions", desc = "Defeated enemies burst into bullets", rarity = Rarity.Epic, maxStacks = 2 },
        // ---------- легендарные ----------
        new MathUpgrade { id = "integral", symbol = "∫", title = "Integral", desc = "Bullets leave a damaging area under their path", rarity = Rarity.Legendary },
        new MathUpgrade { id = "fractal", symbol = "f(f)", title = "Fractal", desc = "Bullets split on hit, and the pieces split again", rarity = Rarity.Legendary },
        new MathUpgrade { id = "matrix", symbol = "90°", title = "Rotation Matrix", desc = "Every shot also fires in 4 directions", rarity = Rarity.Legendary },
        new MathUpgrade { id = "limit", symbol = "lim", title = "Limit", desc = "Missed bullets turn toward the nearest enemy", rarity = Rarity.Legendary },
        new MathUpgrade { id = "polar", symbol = "r(θ)", title = "Polar Form", desc = "Every 5th shot is a full ring of bullets", rarity = Rarity.Legendary },
        new MathUpgrade { id = "product", symbol = "Π", title = "Product", desc = "Each hit on the same enemy deals 15% more, up to +150%", rarity = Rarity.Legendary },
        // ---------- мифические ----------
        new MathUpgrade { id = "euler", symbol = "e^iπ", title = "Euler's Identity", desc = "e, i, π, 1 and 0 orbit you: they block bullets and fire your bullets", rarity = Rarity.Mythic },
        new MathUpgrade { id = "infinity", symbol = "∞", title = "Infinity", desc = "Bullets fly out and come back, piercing everything", rarity = Rarity.Mythic },
        new MathUpgrade { id = "golden", symbol = "φ", title = "Golden Ratio", desc = "Every shot spins out a golden spiral", rarity = Rarity.Mythic },
        new MathUpgrade { id = "empty", symbol = "∅", title = "Empty Set", desc = "Your bullets erase enemy bullets", rarity = Rarity.Mythic },
        new MathUpgrade { id = "imag", symbol = "i²=−1", title = "Imaginary Unit", desc = "Bullets pass through walls, +50% damage", rarity = Rarity.Mythic },
    };

    public static MathUpgrade Get(string id)
    {
        foreach (var u in All) if (u.id == id) return u;
        return null;
    }

    /// <summary>
    /// Улучшение для сундука этой редкости (ещё не взятое до предела). Если такой редкости больше нет —
    /// берётся ближайшая ниже, потом выше. null — всё уже взято.
    /// </summary>
    public static MathUpgrade Roll(Rarity rarity)
    {
        for (int d = 0; d <= 4; d++)
        {
            foreach (int r in new[] { (int)rarity - d, (int)rarity + d })
            {
                if (r < 0 || r > 4) continue;
                var pool = new List<MathUpgrade>();
                foreach (var u in All)
                    if ((int)u.rarity == r && Loadout.Stacks(u.id) < u.maxStacks) pool.Add(u);
                if (pool.Count > 0) return pool[UnityEngine.Random.Range(0, pool.Count)];
                if (d == 0) break;
            }
        }
        return null;
    }
}

/// <summary>Параметры пули с учётом всех улучшений (пересчитываются при каждом новом).</summary>
public class BulletStats
{
    public float damage = 8f, interval = 0.3f, speed = 11f, range = 7f, radius = 0.16f, knockback = 1.5f;
    public int count = 1;
    public float spread = 9f;
    public int pierce, bounces;
    public int splitPieces, splitDepth;
    public float homing;                 // градусов в секунду
    public bool sine;
    public float distanceBoost;          // x²: множитель урона растёт до 1 + boost на полной дальности
    public float explodeRadius;          // Σ
    public bool trail, quad, lemniscate, golden;
    public int orbiters;                 // e^iπ
    public float modBonus;               // mod 3: множитель каждого 3-го выстрела (0 — нет)
    public bool backShot;                // −x
    public float critChance;             // n!
    public int chain;                    // λ
    public float executeBonus;           // √: прибавка урона по врагам ниже половины здоровья
    public float productStep;            // Π: прибавка за каждое попадание подряд в того же врага
    public float slow;                   // log: секунд замедления
    public bool accelerate;              // tan
    public int burst;                    // ∂: пуль из побеждённого врага
    public bool limit, polar, erase, phase; // lim, r(θ), ∅, i
    public int size = 3;                 // пикселей
    public Color color = Color.white;
}

/// <summary>
/// Набор улучшений в текущем забеге (сбрасывается с новым забегом). Changed — что-то добавилось.
/// </summary>
public static class Loadout
{
    static readonly Dictionary<string, int> stacks = new Dictionary<string, int>();
    static readonly List<MathUpgrade> order = new List<MathUpgrade>();
    static BulletStats stats;

    public static event Action<MathUpgrade> Added;

    public static int Stacks(string id) => stacks.TryGetValue(id, out int n) ? n : 0;
    public static IReadOnlyList<MathUpgrade> Owned => order;
    public static int Total { get { int n = 0; foreach (var v in stacks.Values) n += v; return n; } }

    public static void Reset()
    {
        stacks.Clear();
        order.Clear();
        stats = null;
    }

    /// <summary>Улучшения в снимок сохранения: id и число стопок по порядку получения.</summary>
    public static void WriteTo(List<string> ids, List<int> counts)
    {
        ids.Clear(); counts.Clear();
        foreach (var u in order) { ids.Add(u.id); counts.Add(Stacks(u.id)); }
    }

    /// <summary>Вернуть улучшения из сохранения — без побочных эффектов Add (сердца уже в BonusHearts).</summary>
    public static void ReadFrom(List<string> ids, List<int> counts)
    {
        Reset();
        for (int i = 0; i < ids.Count && i < counts.Count; i++)
        {
            var u = MathUpgrades.Get(ids[i]);
            if (u == null || counts[i] <= 0) continue;
            stacks[u.id] = counts[i];
            order.Add(u);
        }
    }

    public static void Add(MathUpgrade u)
    {
        if (u == null) return;
        stacks[u.id] = Stacks(u.id) + 1;
        if (!order.Contains(u)) order.Add(u);
        MetaProgress.Discover(u.id); // открыть в кодексе навсегда
        stats = null;
        if (u.id == "heart")
        {
            RunState.BonusHearts++;
            var hp = PlayerHealth.Instance;
            if (hp != null) hp.SetHearts(hp.Hearts + 1, hp.maxHearts + 1);
        }
        Added?.Invoke(u);
    }

    public static float MoveSpeedMult => 1f + 0.12f * Stacks("step");

    /// <summary>Пуля со всеми улучшениями и модификатором вагона.</summary>
    public static BulletStats Stats => stats ??= Compute();

    /// <summary>Модификатор вагона влияет на пулю — пересчитать при входе в вагон.</summary>
    public static void Invalidate() => stats = null;

    static BulletStats Compute()
    {
        var s = new BulletStats();
        s.damage *= (1f + 0.25f * Stacks("plus")) * RunState.PlayerDamageMult * MetaProgress.DamageMult;
        s.interval /= (1f + 0.15f * Stacks("delta")) * RunState.FireRateMult * MetaProgress.FireRateMult;
        s.speed *= 1f + 0.25f * Stacks("velocity");
        s.range *= 1f + 0.2f * Stacks("velocity");
        s.bounces += Stacks("abs");
        s.count += Stacks("induction");
        s.pierce += Stacks("secant");

        int half = Stacks("half");
        if (half > 0) { s.splitPieces = 1 + half; s.splitDepth = 1; }
        if (Stacks("fractal") > 0) { s.splitPieces = Mathf.Max(s.splitPieces, 2); s.splitDepth = 3; }

        s.distanceBoost = 1.5f * Stacks("square");
        if (Stacks("sine") > 0) { s.sine = true; s.damage *= 1.3f; s.pierce += 1; }
        s.homing = 220f * Stacks("derivative");
        int sum = Stacks("sum");
        if (sum > 0) s.explodeRadius = 0.9f + 0.4f * (sum - 1);
        s.trail = Stacks("integral") > 0;
        s.quad = Stacks("matrix") > 0;
        s.orbiters = Stacks("euler") > 0 ? 5 : 0;
        s.golden = Stacks("golden") > 0;
        if (Stacks("infinity") > 0) { s.lemniscate = true; s.pierce = 999; } // ∞: туда и обратно сквозь всё
        int mod = Stacks("mod");
        if (mod > 0) s.modBonus = 1.6f + 0.5f * (mod - 1);
        s.backShot = Stacks("neg") > 0;
        s.critChance = 0.1f * Stacks("fact");
        s.chain = Stacks("lambda");
        s.executeBonus = 0.4f * Stacks("sqrt");
        s.productStep = Stacks("product") > 0 ? 0.15f : 0f;
        s.slow = 1.2f * Stacks("log");
        if (Stacks("tan") > 0) { s.accelerate = true; s.damage *= 1.2f; }
        int partial = Stacks("partial");
        if (partial > 0) s.burst = 2 + 2 * partial;
        s.limit = Stacks("limit") > 0;
        s.polar = Stacks("polar") > 0;
        s.erase = Stacks("empty") > 0;
        if (Stacks("imag") > 0) { s.phase = true; s.damage *= 1.5f; }

        // Цвет пули — по самому редкому улучшению; размер чуть растёт с уроном
        Rarity best = Rarity.Common;
        bool any = false;
        foreach (var u in order) { any = true; if (u.rarity > best) best = u.rarity; }
        s.color = any ? Rarities.Color(best) : Color.white;
        s.size = (s.damage >= 16f ? 4 : 3) + Stacks("approx");
        s.radius = s.size * 0.5f / 16f + 0.06f;
        return s;
    }
}
