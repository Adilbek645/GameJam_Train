using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Пять школ магии (огонь, лёд, ветер, молния, свет), эффекты реакций, защита мага (телекинез/барьер)
/// и новые враги (ледяной клещ, машинист). Запускается сам один раз; вручную: Train Hell → Настроить магию и защиту.
/// Числа уже созданных заклинаний не перезаписываются — их можно балансить в инспекторе.
/// </summary>
public static class MagicSetup
{
    const string FxDir = "Assets/Art/FX";
    const string UiDir = "Assets/Art/UI";
    const string SpellsDir = "Assets/Spells";
    const string PrefabPath = "Assets/Prefabs/Spells/SpellProjectile.prefab";
    const string HolyPath = "Assets/Spells/HolyBullet.asset";
    const string FxAssetPath = "Assets/Resources/CombatFx.asset";
    const string ShieldScript = "Assets/Scripts/Combat/PlayerShield.cs";
    const string UnlitSpriteMat = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

    [InitializeOnLoadMethod]
    static void AutoSetupOnce()
    {
        if (Application.isBatchMode) return;
        if (SessionState.GetBool("TrainHell.MagicAuto", false)) return;
        SessionState.SetBool("TrainHell.MagicAuto", true);
        EditorApplication.delayCall += () =>
        {
            if (NeedsSetup()) Setup();
        };
    }

    [MenuItem("Train Hell/Настроить магию и защиту")]
    public static void Setup()
    {
        Reimport(FxDir);
        Reimport(UiDir);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(UnlitSpriteMat);

        EnsureCombatFx(mat);
        var spells = EnsureSpells(mat);
        var enemies = EnemySetup.EnsureEnemyAssets();
        AssetDatabase.SaveAssets();

        WagonSceneBuilder.ApplyToWagonScene(scene => SetupScene(scene, spells, enemies),
            "Магия (1–5), телекинез/барьер (ПКМ) и новые враги добавлены.");
    }

    static bool NeedsSetup()
    {
        if (!File.Exists(FxAssetPath) || !File.Exists($"{SpellsDir}/Fireball.asset")) return true;
        if (!File.Exists(WagonSceneBuilder.ScenePath)) return false;
        string guid = AssetDatabase.AssetPathToGUID(ShieldScript);
        return !string.IsNullOrEmpty(guid) && !File.ReadAllText(WagonSceneBuilder.ScenePath).Contains(guid);
    }

    // ================= Сцена =================
    public static bool SetupScene(Scene scene, List<SpellDefinition> spells, Dictionary<string, EnemyDefinition> enemies)
    {
        bool changed = EnemySetup.SetupScene(scene, enemies);
        var player = scene.GetRootGameObjects().FirstOrDefault(r => r.name == "Player");
        if (player == null) return changed;

        if (player.GetComponent<PlayerStatus>() == null) { player.AddComponent<PlayerStatus>(); changed = true; }
        if (player.GetComponent<PlayerShield>() == null) { player.AddComponent<PlayerShield>(); changed = true; }

        var caster = player.GetComponent<SpellCaster>();
        if (caster == null) { caster = player.AddComponent<SpellCaster>(); changed = true; }
        if (!caster.spells.SequenceEqual(spells))
        {
            caster.spells = new List<SpellDefinition>(spells);
            changed = true;
        }
        EditorUtility.SetDirty(caster);
        return changed;
    }

    // ================= Заклинания =================
    public static List<SpellDefinition> EnsureSpells(Material mat)
    {
        var prefab = EnsurePrefab(mat);
        var result = new List<SpellDefinition>
        {
            Spell("Fireball", "Огненный шар", "Поджигает врага (урон со временем). Разбившись о стену, поджигает пол.",
                Element.Fire, "icon_fire", "fireball_", 3, "fire_impact_", 4, prefab, s =>
                {
                    s.cooldown = 0.45f; s.damage = 9; s.speed = 9; s.lifetime = 1.3f; s.hitRadius = 0.22f; s.knockback = 1.5f;
                }),
            Spell("IceShard", "Ледяной осколок", "Быстрый, пробивает одну цель, замедляет. Гасит горящий пол.",
                Element.Ice, "icon_ice", "ice_shard_", 3, "ice_impact_", 4, prefab, s =>
                {
                    s.cooldown = 0.3f; s.damage = 6; s.speed = 14; s.lifetime = 1f; s.hitRadius = 0.15f; s.pierce = 1; s.knockback = 0.5f;
                }),
            Spell("WindGust", "Порыв ветра", "Широкая волна: сильно отбрасывает и разносит стихию цели по толпе.",
                Element.Wind, "icon_wind", "wind_wave_", 3, "smoke_", 4, prefab, s =>
                {
                    s.cooldown = 0.6f; s.damage = 3; s.speed = 8; s.lifetime = 0.6f; s.hitRadius = 0.4f; s.pierce = 5;
                    s.knockback = 9; s.scale = 1.5f; s.inaccuracy = 0f;
                }),
            Spell("Lightning", "Молния", "Очень быстрая, перескакивает на соседнего врага.",
                Element.Lightning, "icon_lightning", "lightning_", 3, "hit_sparks_", 4, prefab, s =>
                {
                    s.cooldown = 0.35f; s.damage = 5; s.speed = 18; s.lifetime = 0.6f; s.hitRadius = 0.18f; s.knockback = 0.5f;
                }),
        };

        var holy = AssetDatabase.LoadAssetAtPath<SpellDefinition>(HolyPath);
        if (holy == null) holy = HolyBulletSetup.EnsureSpellAsset();
        if (holy != null)
        {
            holy.element = Element.Holy;
            holy.description = "Сильный свет: ×1.5 по теням. Добивает врага со стихией — «Кара».";
            EditorUtility.SetDirty(holy);
            result.Add(holy);
        }
        return result;
    }

    static SpellDefinition Spell(string file, string title, string description, Element element, string icon,
                                 string loopPrefix, int loopCount, string impactPrefix, int impactCount,
                                 Projectile prefab, System.Action<SpellDefinition> balance)
    {
        string path = $"{SpellsDir}/{file}.asset";
        var s = AssetDatabase.LoadAssetAtPath<SpellDefinition>(path);
        if (s == null)
        {
            s = ScriptableObject.CreateInstance<SpellDefinition>();
            s.displayName = title;
            s.description = description;
            s.spreadAngle = 0f;
            balance(s);
            EnsureFolder(SpellsDir);
            AssetDatabase.CreateAsset(s, path);
        }
        s.element = element;
        s.icon = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/{icon}.png");
        s.projectilePrefab = prefab;
        s.spawnFrames = new Sprite[0];
        s.loopFrames = Fx(loopPrefix, loopCount);
        s.impactFrames = Fx(impactPrefix, impactCount);
        s.loopFps = 12f;
        s.impactFps = 16f;
        EditorUtility.SetDirty(s);
        return s;
    }

    static Projectile EnsurePrefab(Material mat)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Projectile>(PrefabPath);
        if (existing != null) return existing;
        EnsureFolder(Path.GetDirectoryName(PrefabPath).Replace('\\', '/'));
        var go = new GameObject("SpellProjectile");
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 10;
        if (mat != null) sr.sharedMaterial = mat;
        go.AddComponent<Projectile>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        Object.DestroyImmediate(go);
        return prefab.GetComponent<Projectile>();
    }

    // ================= Эффекты =================
    public static void EnsureCombatFx(Material mat)
    {
        var fx = AssetDatabase.LoadAssetAtPath<CombatFx>(FxAssetPath);
        if (fx == null)
        {
            EnsureFolder("Assets/Resources");
            fx = ScriptableObject.CreateInstance<CombatFx>();
            AssetDatabase.CreateAsset(fx, FxAssetPath);
        }
        fx.spriteMaterial = mat;
        fx.sparks = Fx("hit_sparks_", 4);
        fx.steam = Fx("steam_", 4);
        fx.explosion = Fx("fire_impact_", 4);
        fx.shatter = Fx("ice_impact_", 4);
        fx.smoke = Fx("smoke_", 4);
        fx.lightning = Fx("lightning_", 3);
        fx.firePatch = Fx("fire_impact_", 2);
        fx.barrier = AssetDatabase.LoadAssetAtPath<Sprite>($"{FxDir}/barrier.png");
        EditorUtility.SetDirty(fx);
    }

    // ================= Помощники =================
    static Sprite[] Fx(string prefix, int count) =>
        Enumerable.Range(0, count)
            .Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"{FxDir}/{prefix}{i}.png"))
            .Where(s => s != null)
            .ToArray();

    static void Reimport(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null && ti.textureType == TextureImporterType.Sprite && ti.spritePixelsPerUnit == PixelArtImporter.PixelsPerUnit)
                continue;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        }
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
