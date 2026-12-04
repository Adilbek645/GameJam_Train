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
        { "snow_spirit", "ice_golem", "fire_imp", "stoker", "rat", "loader", "guard", "ghost", "ice_mite", "conductor" };

    const string AttacksDir = "Assets/Enemies/Attacks";
    /// <summary>Поднять, если поменялись роли в ApplyCombatRoles — тогда они перепишутся в ассетах один раз.</summary>
    const int CombatRolesVersion = 1;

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
            if (name == "conductor")
            {
                def.attackFrames = Frames(name, "charge", 3);
                def.phaseTwoFrames = Frames(name, "phase", 3);
                def.attackRotation = EnsureConductorAttacks();
            }
            ApplyCombatRoles(def, name);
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
            case "ice_golem": case "loader": case "conductor": return "bullet_big";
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
            case "ice_mite": // мелкий и быстрый, кусает вплотную (только ближний бой)
                d.displayName = "Ледяной клещ";
                d.maxHealth = 12; d.moveSpeed = 3f; d.bodyRadius = 0.24f; d.knockbackScale = 1.3f; d.walkFps = 10f;
                d.movement = EnemyMovement.Swarm;
                d.attack = EnemyAttack.None;
                break;
            case "conductor": // босс локомотива: пар, сигнальный фонарь, таран; со второй фазой
                d.displayName = "Машинист";
                d.maxHealth = 600; d.moveSpeed = 1.3f; d.bodyRadius = 0.45f; d.contactDamage = 1; d.knockbackScale = 0.1f;
                d.walkFps = 7f;
                d.movement = EnemyMovement.KeepDistance; d.preferredDistance = 3.5f;
                d.attack = EnemyAttack.None; // атаки — в attackRotation
                d.phaseTwoAt = 0.5f; d.phaseTwoCooldownMultiplier = 0.6f; d.phaseTwoSpeedMultiplier = 1.4f;
                break;
        }
    }

    /// <summary>
    /// Роли и стихии всех врагов. Ближний — только вплотную, Дальний — только издалека, Гибрид — и так и так.
    /// Применяется к ассетам один раз (по CombatRolesVersion), дальше числа можно править в инспекторе.
    /// </summary>
    static void ApplyCombatRoles(EnemyDefinition d, string name)
    {
        if (d.combatRolesVersion >= CombatRolesVersion) return;
        d.combatRolesVersion = CombatRolesVersion;
        switch (name)
        {
            case "snow_spirit": // ДАЛЬНИЙ. Ледяной веер — замедляет мага
                SetElements(d, Element.Ice, Element.Fire, Element.Ice);
                break;
            case "ice_golem": // ГИБРИД. Вплотную — удар по кругу, издалека — ледяное кольцо
                SetElements(d, Element.Ice, Element.Fire, Element.Ice);
                Melee(d, 1.3f, 360f, 0.55f, 1.8f, 8f, Element.Ice);
                break;
            case "fire_imp": // БЛИЖНИЙ. Огненный рывок и когти — под магом загорается пол
                SetElements(d, Element.Fire, Element.Ice, Element.Fire);
                Melee(d, 0.9f, 120f, 0.25f, 0.9f, 5f, Element.Fire);
                break;
            case "stoker": // ГИБРИД. Вплотную — лопатой, издалека — очередь горящего угля (жжёт укрытия)
                SetElements(d, Element.Fire, Element.Ice, Element.Fire);
                Melee(d, 1.2f, 140f, 0.35f, 1.4f, 7f, Element.None);
                break;
            case "rat": // БЛИЖНИЙ. Рой: рывки-укусы
                SetElements(d, Element.None, Element.Fire, Element.None);
                break;
            case "loader": // ГИБРИД. Издалека — бросает ящики, вплотную — толкает плечом очень далеко
                SetElements(d, Element.None, Element.Lightning, Element.Wind);
                Melee(d, 1.3f, 150f, 0.45f, 2f, 11f, Element.None);
                break;
            case "guard": // ДАЛЬНИЙ. Электро-очереди — после попадания маг на миг без магии
                SetElements(d, Element.Lightning, Element.Wind, Element.Lightning);
                break;
            case "ghost": // ДАЛЬНИЙ. Теневая спираль — летит сквозь стены, укрытия и щит
                SetElements(d, Element.Shadow, Element.Holy, Element.Wind);
                break;
            case "ice_mite": // БЛИЖНИЙ. Ледяной укус — замедляет
                SetElements(d, Element.Ice, Element.Fire, Element.Ice);
                Melee(d, 0.85f, 120f, 0.22f, 0.9f, 4f, Element.Ice);
                break;
            case "conductor": // ГИБРИД-БОСС. Вплотную — фонарём, издалека — по очереди пар, сигнал, таран
                SetElements(d, Element.None, Element.None, Element.None);
                Melee(d, 1.4f, 200f, 0.45f, 1.6f, 9f, Element.None);
                break;
        }
    }

    static void SetElements(EnemyDefinition d, Element damage, Element weakness, Element resistance)
    {
        d.damageElement = damage;
        d.weakness = weakness;
        d.resistance = resistance;
    }

    static void Melee(EnemyDefinition d, float range, float arc, float windup, float cooldown, float knockback, Element element)
    {
        d.hasMelee = true;
        d.meleeRange = range;
        d.meleeArc = arc;
        d.meleeDamage = 1;
        d.meleeWindup = windup;
        d.meleeCooldown = cooldown;
        d.meleeKnockback = knockback;
        d.meleeElement = element;
    }

    /// <summary>Три атаки машиниста (отдельные ассеты в Assets/Enemies/Attacks). Числа существующих не трогаем.</summary>
    static EnemyDefinition[] EnsureConductorAttacks()
    {
        EnsureFolder(AttacksDir);
        return new[]
        {
            Attack("conductor_steam", "Пар из котла", Frames("conductor", "steam", 3), a =>
            {
                a.attack = EnemyAttack.Ring; a.damageElement = Element.Fire;
                a.attackRange = 9; a.attackCooldown = 2.2f; a.windupTime = 0.7f;
                a.bulletsPerVolley = 16; a.volleys = 3; a.volleyInterval = 0.3f; a.rotationStep = 11.25f;
                a.bulletSpeed = 3.2f; a.bulletRadius = 0.22f; a.bulletSprite = Bullet("bullet_big");
            }),
            Attack("conductor_signal", "Сигнальный фонарь", Frames("conductor", "signal", 3), a =>
            {
                a.attack = EnemyAttack.Fan; a.damageElement = Element.Lightning;
                a.attackRange = 11; a.attackCooldown = 1.8f; a.windupTime = 0.5f;
                a.bulletsPerVolley = 3; a.spreadAngle = 24; a.volleys = 4; a.volleyInterval = 0.15f;
                a.bulletSpeed = 7f; a.bulletRadius = 0.13f; a.bulletRotates = true; a.bulletSprite = Bullet("bullet_long");
            }),
            Attack("conductor_charge", "Таран", Frames("conductor", "charge", 3), a =>
            {
                a.attack = EnemyAttack.Dash; a.damageElement = Element.None;
                a.attackRange = 7; a.attackCooldown = 2.2f; a.windupTime = 0.6f;
                a.dashSpeed = 13f; a.dashDuration = 0.45f;
            }),
        };
    }

    static EnemyDefinition Attack(string file, string title, Sprite[] frames, System.Action<EnemyDefinition> configure)
    {
        string path = $"{AttacksDir}/{file}.asset";
        var a = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
        if (a == null)
        {
            a = ScriptableObject.CreateInstance<EnemyDefinition>();
            a.displayName = title;
            configure(a);
            AssetDatabase.CreateAsset(a, path);
        }
        a.attackFrames = frames;
        EditorUtility.SetDirty(a);
        return a;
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
