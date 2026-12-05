using System.Collections.Generic;
using UnityEngine;

/// <summary>Одно улучшение самого мага (не заклинания): что даёт за уровень и как выглядит на карточке.</summary>
public class MagePerk
{
    public string id, title, cardText, desc, icon;
    public Color accent;
}

/// <summary>
/// Прокачка мага: на каждом втором новом вагоне (2-м, 4-м…) — выбор одного из трёх улучшений.
/// Улучшения складываются (можно взять одно и то же снова). Уровни живут в RunState, эффекты читают
/// маг, мана, заклинания и кристаллы опыта через множители ниже.
/// </summary>
public static class MagePerks
{
    /// <summary>Каждый какой новый вагон даёт прокачку мага.</summary>
    public const int Every = 2;

    public static readonly MagePerk[] All =
    {
        new MagePerk { id = "vitality", title = "Vitality", cardText = "+1 max heart\nand heal 1", desc = "+1 max heart", icon = "hud_heart_big", accent = new Color(0.98f, 0.45f, 0.5f) },
        new MagePerk { id = "reserves", title = "Deep Well", cardText = "+25 max mana", desc = "+25 max mana", icon = "hud_mana", accent = new Color(0.32f, 0.86f, 0.82f) },
        new MagePerk { id = "flow", title = "Mana Flow", cardText = "Mana regen\n+30%", desc = "+30% mana regen", icon = "mod_storm", accent = new Color(0.5f, 0.7f, 1f) },
        new MagePerk { id = "power", title = "Spell Power", cardText = "All spells\nDMG +15%", desc = "+15% damage", icon = "icon_fire", accent = new Color(1f, 0.6f, 0.3f) },
        new MagePerk { id = "haste", title = "Quick Hands", cardText = "Cooldown\n-12%", desc = "-12% cooldown", icon = "icon_lightning", accent = new Color(0.98f, 0.84f, 0.45f) },
        new MagePerk { id = "swift", title = "Swift Feet", cardText = "Move speed\n+12%", desc = "+12% move speed", icon = "icon_wind", accent = new Color(0.55f, 0.92f, 0.75f) },
        new MagePerk { id = "magnet", title = "Magnet", cardText = "XP pickup\nrange +60%", desc = "+60% XP range", icon = "xp_gem", accent = new Color(0.55f, 0.92f, 0.6f) },
        new MagePerk { id = "ward", title = "Ward", cardText = "Longer guard\nafter a hit", desc = "+35% invulnerability", icon = "mod_armored", accent = new Color(0.75f, 0.8f, 0.95f) },
    };

    static readonly Dictionary<string, int> levels = new Dictionary<string, int>();

    public static int Level(string id) => levels.TryGetValue(id, out int l) ? l : 0;
    public static void Reset() => levels.Clear();

    // ---------- множители ----------
    public static float DamageMult => 1f + 0.15f * Level("power");
    public static float CooldownMult => Mathf.Pow(0.88f, Level("haste"));
    public static float ManaRegenMult => 1f + 0.3f * Level("flow");
    public static float MoveSpeedMult => 1f + 0.12f * Level("swift");
    public static float MagnetMult => 1f + 0.6f * Level("magnet");
    public static float InvulnerabilityMult => 1f + 0.35f * Level("ward");

    /// <summary>Взять улучшение: эффекты, которые не пересчитываются сами, применяются сразу.</summary>
    public static void Take(MagePerk perk)
    {
        levels[perk.id] = Level(perk.id) + 1;
        var hp = PlayerHealth.Instance;
        switch (perk.id)
        {
            case "vitality":
                RunState.BonusHearts++;
                if (hp != null) hp.SetHearts(hp.Hearts + 1, hp.maxHearts + 1);
                break;
            case "reserves":
                RunState.MaxMana += 25f;
                RunState.Mana = Mathf.Min(RunState.MaxMana, RunState.Mana + 25f);
                break;
            case "ward":
                if (hp != null) hp.invulnerableTime *= 1.35f;
                break;
            case "power":
            case "haste":
                RunState.RebuildSpells();
                break;
        }
    }

    /// <summary>Три случайных разных улучшения.</summary>
    public static MagePerk[] Offer(int count = 3) => WagonCatalog.Pick(All, count);
}
