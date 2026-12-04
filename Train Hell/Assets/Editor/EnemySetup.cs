using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Создаёт ассеты 8 врагов (Assets/Enemies) с поведением и балансом по концепту,
/// добавляет в сцену вагона сердца герою, HUD и волны врагов зимнего вагона.
/// Запускается сам один раз; вручную: Train Hell → Настроить врагов и сердца.
/// Числа уже созданных ассетов не перезаписываются — их можно спокойно балансить в инспекторе.
/// </summary>
public static class EnemySetup
{
    const string EnemySpritesDir = "Assets/Chaarcters/Enemies/Sprites";
    const string BulletsDir = "Assets/Art/Bullets";
    const string UiDir = "Assets/Art/UI";
    const string DefsDir = "Assets/Enemies";
    const string SpawnerScript = "Assets/Scripts/Enemies/WaveSpawner.cs";
    const string UnlitSpriteMat = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

    static readonly string[] EnemyNames =
        { "snow_spirit", "ice_golem", "fire_imp", "stoker", "rat", "loader", "guard", "ghost" };

    [InitializeOnLoadMethod]
    static void AutoSetupOnce()
    {
        if (Application.isBatchMode) return;
        if (SessionState.GetBool("TrainHell.EnemiesAuto", false)) return;
        SessionState.SetBool("TrainHell.EnemiesAuto", true);
        EditorApplication.delayCall += () =>
        {
            if (SceneNeedsSetup()) Setup();
        };
    }

    [MenuItem("Train Hell/Настроить врагов и сердца")]
    public static void Setup()
    {
        var defs = EnsureEnemyAssets();
        WagonSceneBuilder.ApplyToWagonScene(scene => SetupScene(scene, defs),
            "Враги, волны и сердца добавлены в вагон.");
    }

    // ================= Ассеты врагов =================
    public static Dictionary<string, EnemyDefinition> EnsureEnemyAssets()
    {
        Reimport(EnemySpritesDir);
        Reimport(BulletsDir);
        Reimport(UiDir);
        EnsureFolder(DefsDir);

        var result = new Dictionary<string, EnemyDefinition>();
        foreach (var name in EnemyNames)
        {
            string path = $"{DefsDir}/{name}.asset";
            var def = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<EnemyDefinition>();
                Configure(def, name);
                AssetDatabase.CreateAsset(def, path);
            }
            def.walkFrames = Frames(name, "walk", 4);
            def.attackFrames = Frames(name, "attack", 2);
            def.deathFrames = Frames(name, "death", 4);
            if (def.bulletSprite == null) def.bulletSprite = Bullet(BulletFor(name));
            EditorUtility.SetDirty(def);
            result[name] = def;
        }
        AssetDatabase.SaveAssets();
        return result;
    }

    static string BulletFor(string name)
    {
        switch (name)
        {
            case "ice_golem": case "loader": return "bullet_big";
            case "stoker": return "bullet_long";
            default: return "bullet_small";
        }
    }

    /// <summary>Поведение и баланс по концепту. Пули медленные — это bullet hell, от них должно быть реально увернуться.</summary>
    static void Configure(EnemyDefinition d, string name)
    {
        switch (name)
        {
            case "snow_spirit": // летает и стреляет веером ледяных пуль
                d.displayName = "Снежный дух";
                d.maxHealth = 25; d.flying = true; d.moveSpeed = 2.2f;
                d.movement = EnemyMovement.KeepDistance; d.preferredDistance = 4.5f;
                d.attack = EnemyAttack.Fan; d.attackRange = 9; d.attackCooldown = 2.2f; d.windupTime = 0.5f;
                d.bulletsPerVolley = 5; d.spreadAngle = 50; d.volleys = 1; d.bulletSpeed = 4.5f; d.bulletRadius = 0.15f;
                break;
            case "ice_golem": // медленный, выпускает кольцо пуль
                d.displayName = "Ледяной голем";
                d.maxHealth = 90; d.moveSpeed = 0.9f; d.bodyRadius = 0.42f; d.contactDamage = 1; d.knockbackScale = 0.2f;
                d.movement = EnemyMovement.Chase;
                d.attack = EnemyAttack.Ring; d.attackRange = 8; d.attackCooldown = 3.2f; d.windupTime = 0.8f;
                d.bulletsPerVolley = 14; d.volleys = 2; d.volleyInterval = 0.35f; d.rotationStep = 12.86f;
                d.bulletSpeed = 3f; d.bulletRadius = 0.28f; d.moveWhileAttacking = 0f;
                break;
            case "fire_imp": // быстрый, бросается на игрока
                d.displayName = "Огненный бес";
                d.maxHealth = 18; d.moveSpeed = 3.2f; d.contactDamage = 1;
                d.movement = EnemyMovement.Chase;
                d.attack = EnemyAttack.Dash; d.attackRange = 4.5f; d.attackCooldown = 1.8f; d.windupTime = 0.45f;
                d.dashSpeed = 11f; d.dashDuration = 0.3f;
                break;
            case "stoker": // стреляет очередями угля
                d.displayName = "Кочегар";
                d.maxHealth = 40; d.moveSpeed = 1.6f; d.contactDamage = 1; d.knockbackScale = 0.6f;
                d.movement = EnemyMovement.KeepDistance; d.preferredDistance = 5f;
                d.attack = EnemyAttack.Fan; d.attackRange = 9; d.attackCooldown = 2.4f; d.windupTime = 0.4f;
                d.bulletsPerVolley = 1; d.volleys = 4; d.volleyInterval = 0.12f; d.inaccuracy = 6f;
                d.bulletSpeed = 6.5f; d.bulletRadius = 0.13f; d.bulletRotates = true;
                break;
            case "rat": // нападает роем вблизи
                d.displayName = "Крыса";
                d.maxHealth = 8; d.moveSpeed = 3.6f; d.bodyRadius = 0.25f; d.contactDamage = 1; d.knockbackScale = 1.5f;
                d.movement = EnemyMovement.Swarm;
                d.attack = EnemyAttack.Dash; d.attackRange = 1.8f; d.attackCooldown = 1.2f; d.windupTime = 0.25f;
                d.dashSpeed = 8f; d.dashDuration = 0.18f; d.walkFps = 12f;
                break;
            case "loader": // бросает ящики
                d.displayName = "Грузчик";
                d.maxHealth = 50; d.moveSpeed = 1.4f; d.bodyRadius = 0.38f; d.contactDamage = 1; d.knockbackScale = 0.4f;
                d.movement = EnemyMovement.KeepDistance; d.preferredDistance = 4f;
                d.attack = EnemyAttack.Fan; d.attackRange = 8; d.attackCooldown = 2.8f; d.windupTime = 0.7f;
                d.bulletsPerVolley = 3; d.spreadAngle = 30; d.volleys = 1; d.bulletSpeed = 3.5f; d.bulletRadius = 0.28f;
                break;
            case "guard": // прицельные очереди
                d.displayName = "Охранник";
                d.maxHealth = 35; d.moveSpeed = 1.8f;
                d.movement = EnemyMovement.KeepDistance; d.preferredDistance = 5.5f;
                d.attack = EnemyAttack.Fan; d.attackRange = 10; d.attackCooldown = 1.8f; d.windupTime = 0.55f;
                d.bulletsPerVolley = 1; d.volleys = 3; d.volleyInterval = 0.1f; d.inaccuracy = 2f;
                d.bulletSpeed = 7.5f; d.bulletRadius = 0.13f;
                break;
            case "ghost": // проходит сквозь мебель, стреляет спиралью
                d.displayName = "Призрак";
                d.maxHealth = 30; d.flying = true; d.moveSpeed = 1.5f;
                d.movement = EnemyMovement.Wander; d.preferredDistance = 3.5f;
                d.attack = EnemyAttack.Spiral; d.attackRange = 8; d.attackCooldown = 4f; d.windupTime = 0.6f;
                d.bulletsPerVolley = 2; d.volleys = 12; d.volleyInterval = 0.16f; d.rotationStep = 160f;
                d.bulletSpeed = 3.5f; d.bulletRadius = 0.15f; d.moveWhileAttacking = 0.3f;
                break;
        }
    }

    // ================= Сцена =================
    public static bool SetupScene(Scene scene, Dictionary<string, EnemyDefinition> defs)
    {
        bool changed = false;
        var mat = AssetDatabase.LoadAssetAtPath<Material>(UnlitSpriteMat);
        var roots = scene.GetRootGameObjects();

        var player = roots.FirstOrDefault(r => r.name == "Player");
        if (player != null && player.GetComponent<PlayerHealth>() == null)
        {
            player.AddComponent<PlayerHealth>();
            changed = true;
        }

        var enemiesRoot = roots.FirstOrDefault(r => r.name == "Enemies");
        if (enemiesRoot == null)
        {
            enemiesRoot = new GameObject("Enemies");
            SceneManager.MoveGameObjectToScene(enemiesRoot, scene);
            changed = true;
        }
        var spawner = enemiesRoot.GetComponent<WaveSpawner>();
        if (spawner == null)
        {
            spawner = enemiesRoot.AddComponent<WaveSpawner>();
            // Зимний вагон: снежные духи и ледяные големы
            spawner.waves = new List<Wave>
            {
                MakeWave((defs["snow_spirit"], 2)),
                MakeWave((defs["snow_spirit"], 3), (defs["ice_golem"], 1)),
                MakeWave((defs["ice_golem"], 2), (defs["snow_spirit"], 2)),
            };
            changed = true;
        }
        spawner.spriteMaterial = mat;
        spawner.debugEnemies = EnemyNames.Select(n => defs[n]).ToList();
        EditorUtility.SetDirty(spawner);

        var hudRoot = roots.FirstOrDefault(r => r.name == "HUD");
        if (hudRoot == null)
        {
            hudRoot = new GameObject("HUD");
            SceneManager.MoveGameObjectToScene(hudRoot, scene);
            changed = true;
        }
        var hud = hudRoot.GetComponent<GameHUD>();
        if (hud == null) { hud = hudRoot.AddComponent<GameHUD>(); changed = true; }
        hud.heartFull = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/heart_full.png");
        hud.heartEmpty = AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/heart_empty.png");
        EditorUtility.SetDirty(hud);

        return changed;
    }

    static Wave MakeWave(params (EnemyDefinition def, int count)[] entries)
    {
        var w = new Wave();
        foreach (var e in entries) w.enemies.Add(new WaveEntry { enemy = e.def, count = e.count });
        return w;
    }

    // ================= Помощники =================
    static bool SceneNeedsSetup()
    {
        string scenePath = WagonSceneBuilder.ScenePath;
        if (!File.Exists(scenePath)) return false;
        string guid = AssetDatabase.AssetPathToGUID(SpawnerScript);
        return !string.IsNullOrEmpty(guid) && !File.ReadAllText(scenePath).Contains(guid);
    }

    static Sprite[] Frames(string enemy, string anim, int count) =>
        Enumerable.Range(0, count)
            .Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"{EnemySpritesDir}/{enemy}/{enemy}_{anim}{i}.png"))
            .Where(s => s != null)
            .ToArray();

    static Sprite Bullet(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{BulletsDir}/{name}.png");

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
