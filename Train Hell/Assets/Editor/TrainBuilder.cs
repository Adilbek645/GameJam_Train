using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Собирает весь поезд: зимний вагон (уже есть) → котельная → грузовой → люкс → локомотив с машинистом.
/// В каждом вагоне свои тайлы, предметы и волны; после зачистки открывается дверь справа.
/// Запускается сам один раз, если вагонов нет; вручную: Train Hell → Собрать все вагоны.
/// Пересобрать один вагон: удалить его сцену и снова запустить меню.
/// </summary>
public static class TrainBuilder
{
    const int W = 32;
    const int H = 11;
    const int DoorY = 4;
    const string ScenesDir = "Assets/Scenes";
    const string TileSpriteDir = "Assets/Art/Tilesets/Tiles";
    const string TileAssetDir = "Assets/Art/Tilesets/TileAssets";
    const string PropsDir = "Assets/Art/Props";
    const string UnlitSpriteMat = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";
    const string ExitScript = "Assets/Scripts/WagonExit.cs";

    class WagonPlan
    {
        public string scene, biome;
        public (string enemy, int count)[][] waves;
        public System.Action<Transform, Material> props;
    }

    static readonly WagonPlan[] Plans =
    {
        new WagonPlan
        {
            scene = "Wagon_Boiler", biome = "boiler",
            waves = new[]
            {
                new[] { ("fire_imp", 3) },
                new[] { ("stoker", 2), ("fire_imp", 2) },
                new[] { ("stoker", 2), ("rat", 4), ("fire_imp", 2) },
            },
            props = (t, m) =>
            {
                for (int i = 0; i < 4; i++) Prop(t, "boiler/furnace", 4.5f + i * 7f, 7.4f, true, m);
                Prop(t, "boiler/steam_pipe_open", 8f, 7.4f, true, m);
                Prop(t, "boiler/steam_pipe_closed", 22f, 7.4f, true, m);
                Crate(t, 11.5f, 3f, m); Crate(t, 12.5f, 3f, m); Barrel(t, 12f, 4.4f, m);
                Barrel(t, 19.5f, 2f, m); Barrel(t, 20.5f, 2.6f, m);
                Crate(t, 26.5f, 5f, m); Crate(t, 26.5f, 3.8f, m);
            },
        },
        new WagonPlan
        {
            scene = "Wagon_Cargo", biome = "cargo",
            waves = new[]
            {
                new[] { ("rat", 6) },
                new[] { ("loader", 2), ("rat", 3) },
                new[] { ("loader", 2), ("guard", 1), ("ice_mite", 4) },
            },
            props = (t, m) =>
            {
                // Склад: много ящиков — укрытия и «снаряды» для телекинеза
                foreach (var (x, y) in new[] { (6.5f, 2f), (7.5f, 2f), (6.5f, 3.1f), (10.5f, 6.5f), (11.5f, 6.5f),
                                               (15.5f, 3f), (16.5f, 3f), (16.5f, 4.1f), (21.5f, 6f), (22.5f, 6f),
                                               (25.5f, 2.5f), (28.5f, 5.5f) })
                    Crate(t, x, y, m);
                foreach (var (x, y) in new[] { (9f, 4.5f), (13f, 2f), (19f, 4.5f), (24f, 4f), (27f, 7f) })
                    Barrel(t, x, y, m);
                Suitcase(t, 4f, 7f, m); Suitcase(t, 18f, 7.2f, m);
            },
        },
        new WagonPlan
        {
            scene = "Wagon_Luxury", biome = "luxury",
            waves = new[]
            {
                new[] { ("guard", 2) },
                new[] { ("ghost", 2), ("guard", 1) },
                new[] { ("ghost", 2), ("guard", 2), ("snow_spirit", 2) },
            },
            props = (t, m) =>
            {
                for (int i = 0; i < 4; i++)
                {
                    float x = 5f + i * 7f;
                    Prop(t, "luxury/sofa", x, 7.3f, true, m);
                    Prop(t, "luxury/table", x + 2f, 4f, true, m);
                    Prop(t, "luxury/chandelier", x + 2f, 8.2f, false, m);
                }
                Suitcase(t, 3.5f, 2f, m); Suitcase(t, 17.5f, 2f, m);
                Crate(t, 10.5f, 2f, m); Barrel(t, 24.5f, 2f, m); Barrel(t, 29f, 6f, m);
            },
        },
        new WagonPlan
        {
            scene = "Wagon_Engine", biome = "engine",
            waves = new[]
            {
                new[] { ("rat", 3), ("fire_imp", 2) },
                new[] { ("conductor", 1) },
            },
            props = (t, m) =>
            {
                Prop(t, "engine/boiler_console", 28f, 7.4f, true, m);
                Prop(t, "engine/boiler_console", 26f, 7.4f, true, m);
                Prop(t, "engine/coupler", 2f, 7.4f, false, m);
                Prop(t, "common/brake", 23f, 7.6f, true, m);
                Prop(t, "common/speed_lever", 21.5f, 7.6f, true, m);
                Prop(t, "boiler/furnace", 15f, 7.4f, true, m);
                // Арена босса: укрытия по краям, которые можно швырять
                Barrel(t, 8f, 2.5f, m); Barrel(t, 8f, 6f, m); Crate(t, 12f, 4f, m);
                Crate(t, 20f, 4f, m); Barrel(t, 24f, 2.5f, m); Barrel(t, 24f, 6f, m);
            },
        },
    };

    // ================= Запуск =================
    [InitializeOnLoadMethod]
    static void AutoBuildOnce()
    {
        if (Application.isBatchMode) return;
        if (SessionState.GetBool("TrainHell.TrainAuto", false)) return;
        SessionState.SetBool("TrainHell.TrainAuto", true);
        EditorApplication.delayCall += () =>
        {
            if (NeedsBuild()) BuildAll();
        };
    }

    static bool NeedsBuild()
    {
        if (!File.Exists(WagonSceneBuilder.ScenePath)) return false; // сначала зимний вагон соберёт WagonSceneBuilder
        if (Plans.Any(p => !File.Exists(ScenePathOf(p.scene)))) return true;
        string guid = AssetDatabase.AssetPathToGUID(ExitScript);
        return !string.IsNullOrEmpty(guid) && !File.ReadAllText(WagonSceneBuilder.ScenePath).Contains(guid);
    }

    [MenuItem("Train Hell/Собрать все вагоны")]
    public static void BuildAll()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(UnlitSpriteMat);
        foreach (var p in Plans) Reimport($"{TileSpriteDir}/{p.biome}");
        foreach (var g in new[] { "boiler", "cargo", "luxury", "engine", "common" }) Reimport($"{PropsDir}/{g}");

        MagicSetup.EnsureCombatFx(mat);
        var spells = MagicSetup.EnsureSpells(mat);
        var enemies = EnemySetup.EnsureEnemyAssets();
        HitboxBaker.BakeAssets();

        // Зимний вагон: дверь-выход и хитбоксы
        WagonSceneBuilder.ApplyToWagonScene(scene => SetupWinter(scene), "Зимний вагон: дверь в следующий вагон и хитбоксы.");

        int built = 0;
        foreach (var plan in Plans)
        {
            if (File.Exists(ScenePathOf(plan.scene))) continue;
            BuildWagon(plan, mat, spells, enemies);
            built++;
        }
        UpdateBuildSettings();
        AssetDatabase.SaveAssets();
        Debug.Log($"[Train Hell] Поезд собран: новых вагонов {built}. Маршрут: {string.Join(" → ", TrainRoute.Titles)}.");
    }

    static bool SetupWinter(Scene scene)
    {
        var grid = scene.GetRootGameObjects().FirstOrDefault(r => r.GetComponent<Grid>() != null);
        var walls = grid != null ? grid.GetComponentsInChildren<Tilemap>().FirstOrDefault(t => t.name == "Walls") : null;
        var exitGo = scene.GetRootGameObjects().FirstOrDefault(r => r.GetComponent<WagonExit>() != null);
        if (exitGo == null)
        {
            exitGo = new GameObject("WagonExit");
            SceneManager.MoveGameObjectToScene(exitGo, scene);
            var exit = exitGo.AddComponent<WagonExit>();
            exit.walls = walls;
            exit.doorCells = new[] { new Vector3Int(W - 1, 4, 0), new Vector3Int(W - 1, 5, 0) };
            exit.openTiles = new TileBase[0]; // убрать дверь — под ней пол
            exit.exitX = W - 0.9f;
        }
        HitboxBaker.BakeScene(scene);
        return true;
    }

    // ================= Сборка вагона =================
    static void BuildWagon(WagonPlan plan, Material mat, List<SpellDefinition> spells, Dictionary<string, EnemyDefinition> enemies)
    {
        var previous = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene); // новые объекты появляются в активной сцене
        try
        {
            string tiles = $"{TileAssetDir}/{plan.biome}";
            EnsureFolder(tiles);

            var grid = new GameObject(plan.scene, typeof(Grid));
            var floor = CreateTilemap(grid.transform, "Floor", -100, false, mat);
            var walls = CreateTilemap(grid.transform, "Walls", -50, true, mat);
            Paint(plan.biome, floor, walls);

            var props = new GameObject("Props").transform;
            plan.props(props, mat);
            foreach (Transform p in props) HitboxBaker.BakeProp(p.gameObject);

            var player = WagonSceneBuilder.CreatePlayer(new Vector3(2.5f, 4.2f, 0f), mat);
            CreateCamera(player.transform);

            var enemiesRoot = new GameObject("Enemies");
            var spawner = enemiesRoot.AddComponent<WaveSpawner>();
            spawner.waves = plan.waves.Select(w =>
            {
                var wave = new Wave();
                foreach (var (name, count) in w)
                    if (enemies.TryGetValue(name, out var def)) wave.enemies.Add(new WaveEntry { enemy = def, count = count });
                return wave;
            }).ToList();

            var exit = new GameObject("WagonExit").AddComponent<WagonExit>();
            exit.walls = walls;
            exit.doorCells = new[] { new Vector3Int(W - 1, DoorY, 0) };
            exit.openTiles = new TileBase[] { Tile(plan.biome, "door_open", false) };
            exit.exitX = W - 0.9f;

            EnemySetup.SetupScene(scene, enemies);       // сердца, HUD, отладочный спавн
            MagicSetup.SetupScene(scene, spells, enemies); // магия, телекинез, статусы
            HitboxBaker.BakePlayer(player);

            EditorSceneManager.SaveScene(scene, ScenePathOf(plan.scene));
        }
        finally
        {
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    static void Paint(string biome, Tilemap floor, Tilemap walls)
    {
        var rnd = new System.Random(biome.GetHashCode());
        for (int x = 0; x < W; x++)
            for (int y = 1; y <= 8; y++)
            {
                int r = rnd.Next(10);
                string name = r < 6 ? "floor_a" : r < 9 ? "floor_b" : "floor_c";
                floor.SetTile(new Vector3Int(x, y, 0), Tile(biome, name, false));
            }
        // Пара «опасных» участков пола для разнообразия (только картинка)
        for (int i = 0; i < 4; i++)
            floor.SetTile(new Vector3Int(4 + rnd.Next(W - 8), 2 + rnd.Next(5), 0), Tile(biome, "floor_hazard", false));

        for (int x = 0; x < W; x++) walls.SetTile(new Vector3Int(x, 0, 0), Tile(biome, "lower_wall", true));
        for (int x = 1; x < W - 1; x++)
        {
            string up = x % 4 == 2 ? (x % 12 == 6 ? "window_open" : "window") : "wall";
            walls.SetTile(new Vector3Int(x, 10, 0), Tile(biome, up, true));
            walls.SetTile(new Vector3Int(x, 9, 0), Tile(biome, x % 8 == 4 ? "panel" : "rail", true));
        }
        walls.SetTile(new Vector3Int(0, 10, 0), Tile(biome, "corner_left", true));
        walls.SetTile(new Vector3Int(W - 1, 10, 0), Tile(biome, "corner_right", true));
        walls.SetTile(new Vector3Int(0, 9, 0), Tile(biome, "end_wall", true));
        walls.SetTile(new Vector3Int(W - 1, 9, 0), Tile(biome, "end_wall", true));
        for (int y = 1; y <= 8; y++)
        {
            walls.SetTile(new Vector3Int(0, y, 0), Tile(biome, y == DoorY ? "door" : "end_wall", true));
            walls.SetTile(new Vector3Int(W - 1, y, 0), Tile(biome, y == DoorY ? "door" : "end_wall", true));
        }
    }

    // ================= Предметы =================
    static GameObject Prop(Transform parent, string sprite, float x, float y, bool solid, Material mat)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{PropsDir}/{sprite}.png");
        if (s == null) { Debug.LogWarning($"[Train Hell] Нет спрайта предмета {sprite}"); return null; }
        var go = new GameObject(Path.GetFileName(sprite));
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(x, y, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        if (mat != null) sr.sharedMaterial = mat;
        if (solid) go.AddComponent<BoxCollider2D>(); // размер считает HitboxBaker по пикселям
        return go;
    }

    static void Crate(Transform t, float x, float y, Material m) =>
        Breakable(Prop(t, "cargo/crate_intact", x, y, true, m), 30f, "cargo/crate_broken", true);

    static void Barrel(Transform t, float x, float y, Material m) =>
        Breakable(Prop(t, "cargo/barrel", x, y, true, m), 20f, null, true);

    static void Suitcase(Transform t, float x, float y, Material m) =>
        Breakable(Prop(t, "cargo/suitcase", x, y, true, m), 15f, null, true);

    static void Breakable(GameObject go, float health, string broken, bool flammable)
    {
        if (go == null) return;
        var d = go.AddComponent<Destructible>();
        d.maxHealth = health;
        d.flammable = flammable;
        if (broken != null) d.brokenSprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{PropsDir}/{broken}.png");
    }

    // ================= Помощники =================
    static Tile Tile(string biome, string name, bool solid)
    {
        string path = $"{TileAssetDir}/{biome}/{name}.asset";
        var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (tile == null)
        {
            tile = ScriptableObject.CreateInstance<Tile>();
            AssetDatabase.CreateAsset(tile, path);
        }
        tile.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{TileSpriteDir}/{biome}/{name}.png");
        if (tile.sprite == null) Debug.LogWarning($"[Train Hell] Нет спрайта тайла {biome}/{name}");
        tile.colliderType = solid ? UnityEngine.Tilemaps.Tile.ColliderType.Sprite : UnityEngine.Tilemaps.Tile.ColliderType.None;
        EditorUtility.SetDirty(tile);
        return tile;
    }

    static Tilemap CreateTilemap(Transform parent, string name, int order, bool solid, Material mat)
    {
        var go = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
        go.transform.SetParent(parent, false);
        var r = go.GetComponent<TilemapRenderer>();
        r.sortingOrder = order;
        if (mat != null) r.sharedMaterial = mat;
        if (solid)
        {
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;
            var tc = go.AddComponent<TilemapCollider2D>();
            tc.compositeOperation = Collider2D.CompositeOperation.Merge;
            go.AddComponent<CompositeCollider2D>();
        }
        return go.GetComponent<Tilemap>();
    }

    static void CreateCamera(Transform target)
    {
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 180f / PixelArtImporter.PixelsPerUnit / 2f; // экран 320×180
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(0x14, 0x12, 0x1a, 0xff);
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 50f;
        cam.transparencySortMode = TransparencySortMode.CustomAxis;
        cam.transparencySortAxis = Vector3.up;
        camGo.transform.position = new Vector3(target.position.x, H * 0.5f, -10f);
        camGo.AddComponent<AudioListener>();
        var follow = camGo.AddComponent<CameraFollow>();
        follow.target = target;
        follow.minBounds = Vector2.zero;
        follow.maxBounds = new Vector2(W, H);
        follow.pixelsPerUnit = PixelArtImporter.PixelsPerUnit;
    }

    static void UpdateBuildSettings()
    {
        var route = TrainRoute.Scenes.Select(ScenePathOf).Where(File.Exists).ToList();
        var others = EditorBuildSettings.scenes.Where(s => !route.Contains(s.path));
        EditorBuildSettings.scenes = route.Select(p => new EditorBuildSettingsScene(p, true)).Concat(others).ToArray();
        MenuBuilder.KeepMenuFirst(); // главное меню — всегда первая сцена
    }

    static string ScenePathOf(string scene) => $"{ScenesDir}/{scene}.unity";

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
