using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Создаёт настройки процедурной генерации (Assets/Resources/ProcGen.asset) и префабы предметов
/// (Assets/Prefabs/Props). Запускается сам, если чего-то нет; новые враги из Assets/Enemies
/// добавляются в список сами (цена — по формуле, поправь в инспекторе). Ничего не перезаписывает.
/// </summary>
static class ProcGenSetup
{
    const string ConfigPath = "Assets/Resources/ProcGen.asset";
    const string PropsDir = "Assets/Prefabs/Props";
    const string ArtDir = "Assets/Art/Props";
    const string EnemiesDir = "Assets/Enemies";
    const string SpriteMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

    // Префабы предметов: имя, спрайт, прочность (0 — не ломается и не твёрдый: декор), спрайт обломков
    static readonly (string name, string sprite, float health, string broken)[] Props =
    {
        ("crate", "cargo/crate_intact", 30f, "cargo/crate_broken"),
        ("barrel", "cargo/barrel", 20f, null),
        ("suitcase", "cargo/suitcase", 15f, null),
        ("winter_crate", "winter/crate", 30f, "winter/crate_broken"),
        ("winter_barrel", "winter/barrel", 20f, null),
        ("winter_bag", "winter/bag", 12f, null),
        ("ice_shards", "winter/ice_shards", 0f, null),
    };

    // Стартовые цены и вес предметов: имя, цена, вес, вагоны, кучка от–до, максимум
    static readonly (string name, int cost, float weight, string biomes, int min, int max, int maxCount)[] PropCosts =
    {
        ("crate", 2, 3f, "boiler,cargo,luxury,engine", 1, 3, 10),
        ("barrel", 2, 2f, "boiler,cargo,luxury,engine", 1, 2, 6),
        ("suitcase", 1, 1f, "cargo,luxury", 1, 2, 4),
        ("winter_crate", 2, 3f, "winter", 1, 3, 8),
        ("winter_barrel", 2, 2f, "winter", 1, 2, 5),
        ("winter_bag", 1, 1f, "winter", 1, 1, 3),
        ("ice_shards", 1, 1f, "winter", 1, 1, 3),
    };

    // Стартовые цены врагов: имя ассета, цена, максимум в волне, с какого вагона, родные вагоны
    static readonly (string name, int cost, int maxPerWave, int fromWagon, string home)[] EnemyCosts =
    {
        ("rat", 1, 8, 1, "boiler,cargo,engine"),
        ("ice_mite", 2, 6, 1, "winter,cargo"),
        ("fire_imp", 2, 5, 1, "boiler,engine"),
        ("snow_spirit", 3, 4, 1, "winter,luxury"),
        ("guard", 3, 3, 1, "cargo,luxury,engine"),
        ("stoker", 4, 3, 1, "boiler,engine"),
        ("loader", 4, 3, 1, "cargo"),
        ("ghost", 4, 3, 2, "luxury"),
        ("ice_golem", 7, 1, 2, "winter"),
    };

    [InitializeOnLoadMethod]
    static void Auto()
    {
        if (Application.isBatchMode) return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Setup(false);
        };
    }

    [MenuItem("Train Hell/Процедурная генерация/Открыть настройки", priority = 120)]
    static void Open()
    {
        Setup(true);
        var cfg = AssetDatabase.LoadAssetAtPath<ProcGenConfig>(ConfigPath);
        Selection.activeObject = cfg;
        EditorGUIUtility.PingObject(cfg);
    }

    static void Setup(bool log)
    {
        if (!AssetDatabase.IsValidFolder(ArtDir) || !AssetDatabase.IsValidFolder(EnemiesDir)) return;
        bool createdProps = EnsurePropPrefabs();

        var cfg = AssetDatabase.LoadAssetAtPath<ProcGenConfig>(ConfigPath);
        bool created = cfg == null;
        if (created)
        {
            EnsureFolder("Assets/Resources");
            cfg = ScriptableObject.CreateInstance<ProcGenConfig>();
            Defaults(cfg);
            AssetDatabase.CreateAsset(cfg, ConfigPath);
        }
        bool added = AddMissingEnemies(cfg);
        if (created || added || createdProps)
        {
            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
        }
        if (created) Debug.Log($"[Train Hell] Процедурная генерация: настройки созданы — {ConfigPath} (Train Hell → Процедурная генерация → Открыть настройки).");
        else if (log) Debug.Log("[Train Hell] Процедурная генерация: настройки на месте.");
    }

    static void Defaults(ProcGenConfig cfg)
    {
        cfg.biomes = new[]
        {
            new BiomeBudget { biome = "winter", enemies = 1f, props = 1f },
            new BiomeBudget { biome = "boiler", enemies = 1f, props = 0.8f },
            new BiomeBudget { biome = "cargo", enemies = 1f, props = 1.6f },
            new BiomeBudget { biome = "luxury", enemies = 1.1f, props = 0.7f },
            new BiomeBudget { biome = "engine", enemies = 0.9f, props = 0.8f },
        }.ToList();

        foreach (var p in PropCosts)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropsDir}/{p.name}.prefab");
            if (prefab == null) continue;
            cfg.props.Add(new PropCost
            {
                prefab = prefab, cost = p.cost, weight = p.weight, biomes = p.biomes,
                cluster = new Vector2Int(p.min, p.max), maxCount = p.maxCount,
            });
        }
    }

    /// <summary>Враги из Assets/Enemies, которых нет в списке (боссы и атаки босса — не берём).</summary>
    static bool AddMissingEnemies(ProcGenConfig cfg)
    {
        bool added = false;
        foreach (var guid in AssetDatabase.FindAssets("t:EnemyDefinition", new[] { EnemiesDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetDirectoryName(path).Replace('\\', '/') != EnemiesDir) continue; // Enemies/Attacks — атаки босса
            var def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
            if (def == null || def.phaseTwoAt > 0f || cfg.enemies.Any(e => e.enemy == def)) continue;

            var known = EnemyCosts.FirstOrDefault(e => e.name == def.name);
            var entry = known.name != null
                ? new EnemyCost { enemy = def, cost = known.cost, maxPerWave = known.maxPerWave, fromWagon = known.fromWagon, home = known.home }
                : new EnemyCost { enemy = def, cost = GuessCost(def), maxPerWave = 4 };
            cfg.enemies.Add(entry);
            added = true;
            if (known.name == null) Debug.Log($"[Train Hell] Процедурная генерация: новый враг {def.name} — цена {entry.cost} очков (поправь в настройках).");
        }
        if (added) cfg.enemies = cfg.enemies.Where(e => e.enemy != null).OrderBy(e => e.cost).ToList();
        return added;
    }

    /// <summary>Цена нового врага: здоровье + опасность атаки.</summary>
    static int GuessCost(EnemyDefinition d)
    {
        float c = d.maxHealth / 15f;
        if (d.attack != EnemyAttack.None) c += 1f;
        if (d.hasMelee) c += 0.5f;
        if (d.flying) c += 0.5f;
        if (d.attack == EnemyAttack.Ring || d.attack == EnemyAttack.Spiral) c += 1f;
        return Mathf.Clamp(Mathf.RoundToInt(c), 1, 10);
    }

    // ---------- префабы предметов ----------
    static bool EnsurePropPrefabs()
    {
        EnsureFolder(PropsDir);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(SpriteMaterialPath);
        bool any = false;
        foreach (var p in Props)
        {
            string path = $"{PropsDir}/{p.name}.prefab";
            if (File.Exists(path)) continue;
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtDir}/{p.sprite}.png");
            if (sprite == null) { Debug.LogWarning($"[Train Hell] Нет спрайта предмета {p.sprite}"); continue; }

            var go = new GameObject(p.name);
            go.hideFlags = HideFlags.HideInHierarchy;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            if (mat != null) sr.sharedMaterial = mat;
            if (p.health > 0f)
            {
                go.AddComponent<BoxCollider2D>();
                HitboxBaker.BakeProp(go); // коллайдер — по непрозрачным пикселям основания
                var d = go.AddComponent<Destructible>();
                d.maxHealth = p.health;
                d.flammable = true;
                if (p.broken != null) d.brokenSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtDir}/{p.broken}.png");
            }
            go.hideFlags = HideFlags.None;
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            any = true;
        }
        return any;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
