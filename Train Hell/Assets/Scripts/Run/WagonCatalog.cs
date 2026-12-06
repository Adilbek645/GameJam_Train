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

/// <summary>Модификатор класса: меняет правила на все его вагоны, взамен — удача сундуков (xp).</summary>
public class WagonModifier
{
    public string id;
    public string title;
    public string icon;
    public string effect;      // что делает (коротко)
    public bool positive;      // зелёная/красная подпись
    public float enemyHealth = 1f, enemySpeed = 1f, bulletSpeed = 1f, enemyCount = 1f;
    public float xp = 1f, playerDamage = 1f, fireRate = 1f, invulnerability = 1f;
    public bool extraWave, darkness;
    public int healOnEnter;
}

/// <summary>Каталог вагонов и модификаторов забега.</summary>
public static class WagonCatalog
{
    // Классы «цифрового» поезда. Каждый — своя сцена (ловушки окружения остаются: ящики, лёд, пар и масло, хрупкая мебель).
    public static readonly WagonType[] Types =
    {
        new WagonType { id = "cargo", scene = "Wagon_Cargo", title = "Arithmetic", icon = "biome_cargo", sprite = "wagon_cargo", stars = 1,
            enemies = "Points, Rhombi, Hexagons", mechanic = "Swarms. Crates give cover", xpBonus = 1f, tint = new Color(0.45f, 0.9f, 0.55f) },
        new WagonType { id = "winter", scene = "Wagon_Winter", title = "Geometry", icon = "biome_winter", sprite = "wagon_winter", stars = 2,
            enemies = "Circles, Octagons, Ellipses", mechanic = "Shots that slow you down", xpBonus = 1.15f, tint = new Color(0.4f, 0.8f, 1f) },
        new WagonType { id = "boiler", scene = "Wagon_Boiler", title = "Algebra", icon = "biome_boiler", sprite = "wagon_boiler", stars = 2,
            enemies = "Triangles, Stars, Asterisks", mechanic = "Burning shots, fast chargers", xpBonus = 1.2f, tint = new Color(1f, 0.6f, 0.3f) },
        new WagonType { id = "luxury", scene = "Wagon_Luxury", title = "Calculus", icon = "biome_luxury", sprite = "wagon_luxury", stars = 3,
            enemies = "Zeros, Pentagons, Decagons", mechanic = "Spirals pass through walls", xpBonus = 1.35f, tint = new Color(0.8f, 0.55f, 1f) },
    };

    public static readonly WagonType Engine =
        new WagonType { id = "engine", scene = "Wagon_Engine", title = "The Engine", icon = "biome_engine", sprite = "wagon_engine", stars = 3,
            enemies = "Boss: The Engineer", mechanic = "Stop the train", xpBonus = 2f, tint = new Color(0.95f, 0.75f, 0.4f) };

    public static readonly WagonModifier[] Modifiers =
    {
        new WagonModifier { id = "calm", title = "Identity", icon = "mod_calm", effect = "x = x: nothing changes", positive = true },
        new WagonModifier { id = "armored", title = "Upper Bound", icon = "mod_armored", effect = "- Foe HP ×1.5", enemyHealth = 1.5f, xp = 1.4f },
        new WagonModifier { id = "haste", title = "Derivative", icon = "mod_haste", effect = "- Foes and their shots ×1.25", enemySpeed = 1.25f, bulletSpeed = 1.25f, xp = 1.35f },
        new WagonModifier { id = "crowded", title = "Infinite Series", icon = "mod_crowded", effect = "- 30% more foes, +1 wave", enemyCount = 1.3f, extraWave = true, xp = 1.5f },
        new WagonModifier { id = "darkness", title = "Null Space", icon = "mod_darkness", effect = "- Darkness: you see a circle", darkness = true, xp = 1.4f },
        new WagonModifier { id = "medic", title = "Plus C", icon = "mod_medic", effect = "+2 hearts, foe HP ×1.2", healOnEnter = 2, enemyHealth = 1.2f, positive = true },
        new WagonModifier { id = "storm", title = "Exponential", icon = "mod_storm", effect = "+ Fire rate ×1.3, foe shots ×1.15", fireRate = 1.3f, bulletSpeed = 1.15f, positive = true },
        new WagonModifier { id = "glass", title = "Division by Zero", icon = "mod_glass", effect = "+ DMG ×1.6, hit immunity ×0.5", playerDamage = 1.6f, invulnerability = 0.5f, xp = 1.2f },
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
