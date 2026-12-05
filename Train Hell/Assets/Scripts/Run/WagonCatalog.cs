using UnityEngine;

/// <summary>Тип вагона, который можно выбрать после зачистки (= сцена-биом).</summary>
public class WagonType
{
    public string id;          // winter / boiler / cargo / luxury / engine
    public string scene;       // сцена из TrainRoute.Scenes
    public string title;       // «Зимний вагон»
    public string icon;        // спрайт иконки биома (Assets/Art/UI/Icons)
    public string sprite;      // вид сбоку для экрана выбора (Assets/Art/UI/Train)
    public int stars;          // сложность 1–3
    public string enemies;     // кто там живёт
    public string mechanic;    // особенность вагона
    public float xpBonus;      // множитель опыта
    public Color tint;         // цвет подсветки карточки
}

/// <summary>Модификатор вагона: меняет правила на один вагон, взамен — больше опыта.</summary>
public class WagonModifier
{
    public string id;
    public string title;
    public string icon;
    public string effect;      // что делает (коротко)
    public bool positive;      // зелёная/красная подпись
    public float enemyHealth = 1f, enemySpeed = 1f, bulletSpeed = 1f, enemyCount = 1f;
    public float xp = 1f, playerDamage = 1f, manaRegen = 1f, invulnerability = 1f;
    public bool extraWave, darkness;
    public int healOnEnter;
}

/// <summary>Каталог вагонов и модификаторов забега.</summary>
public static class WagonCatalog
{
    public static readonly WagonType[] Types =
    {
        new WagonType { id = "winter", scene = "Wagon_Winter", title = "Зимний вагон", icon = "biome_winter", sprite = "wagon_winter", stars = 1,
            enemies = "Снежные духи, ледяные клещи, голем", mechanic = "Лёд замедляет. Огонь растапливает.", xpBonus = 1f, tint = new Color(0.45f, 0.8f, 0.95f) },
        new WagonType { id = "cargo", scene = "Wagon_Cargo", title = "Грузовой вагон", icon = "biome_cargo", sprite = "wagon_cargo", stars = 2,
            enemies = "Крысы, грузчики, охранник", mechanic = "Много ящиков: укрытия и снаряды для телекинеза.", xpBonus = 1.15f, tint = new Color(0.62f, 0.7f, 0.4f) },
        new WagonType { id = "boiler", scene = "Wagon_Boiler", title = "Котельная", icon = "biome_boiler", sprite = "wagon_boiler", stars = 2,
            enemies = "Огненные бесы, кочегар", mechanic = "Пламя на полу. Лёд тушит огонь.", xpBonus = 1.2f, tint = new Color(0.8f, 0.45f, 0.85f) },
        new WagonType { id = "luxury", scene = "Wagon_Luxury", title = "Люкс", icon = "biome_luxury", sprite = "wagon_luxury", stars = 3,
            enemies = "Призраки, охрана, проводники", mechanic = "Хрупкая мебель, тесные проходы.", xpBonus = 1.35f, tint = new Color(0.45f, 0.85f, 0.6f) },
    };

    public static readonly WagonType Engine =
        new WagonType { id = "engine", scene = "Wagon_Engine", title = "Локомотив", icon = "biome_engine", sprite = "wagon_engine", stars = 3,
            enemies = "Машинист — босс поезда", mechanic = "Последний бой. Остановите поезд!", xpBonus = 2f, tint = new Color(0.95f, 0.75f, 0.4f) };

    public static readonly WagonModifier[] Modifiers =
    {
        new WagonModifier { id = "calm", title = "Спокойный рейс", icon = "mod_calm", effect = "Без сюрпризов", positive = true },
        new WagonModifier { id = "armored", title = "Бронепоезд", icon = "mod_armored", effect = "Враги крепче ×1.5  · опыт ×1.4", enemyHealth = 1.5f, xp = 1.4f },
        new WagonModifier { id = "haste", title = "Скорый поезд", icon = "mod_haste", effect = "Враги и пули быстрее  · опыт ×1.35", enemySpeed = 1.25f, bulletSpeed = 1.25f, xp = 1.35f },
        new WagonModifier { id = "crowded", title = "Час пик", icon = "mod_crowded", effect = "+1 волна, врагов больше  · опыт ×1.5", enemyCount = 1.3f, extraWave = true, xp = 1.5f },
        new WagonModifier { id = "darkness", title = "Тоннель", icon = "mod_darkness", effect = "Темно, видно только рядом  · опыт ×1.4", darkness = true, xp = 1.4f },
        new WagonModifier { id = "medic", title = "Вагон-лазарет", icon = "mod_medic", effect = "+2 сердца, враги крепче ×1.2", healOnEnter = 2, enemyHealth = 1.2f, positive = true },
        new WagonModifier { id = "storm", title = "Магнитная буря", icon = "mod_storm", effect = "Мана ×2, пули быстрее ×1.15", manaRegen = 2f, bulletSpeed = 1.15f, positive = true },
        new WagonModifier { id = "glass", title = "Хрупкий маг", icon = "mod_glass", effect = "Урон ×1.6, неуязвимость ×0.5  · опыт ×1.2", playerDamage = 1.6f, invulnerability = 0.5f, xp = 1.2f },
    };

    public static WagonModifier Calm => Modifiers[0];

    public static WagonType TypeForScene(string scene)
    {
        foreach (var t in Types) if (t.scene == scene) return t;
        return scene == Engine.scene ? Engine : null;
    }

    /// <summary>Случайные n разных элементов массива (не больше длины).</summary>
    public static T[] Pick<T>(T[] from, int n, System.Predicate<T> filter = null)
    {
        var list = new System.Collections.Generic.List<T>();
        foreach (var x in from) if (filter == null || filter(x)) list.Add(x);
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        if (list.Count > n) list.RemoveRange(n, list.Count - n);
        return list.ToArray();
    }
}
