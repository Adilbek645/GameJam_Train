using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

/// <summary>
/// Собирает тестовую сцену зимнего вагона: пол, стены с коллизией, предметы, волшебник и камера.
/// Запускается сам один раз, если сцены ещё нет. Пересобрать: меню Train Hell → Пересобрать тестовый вагон.
/// </summary>
public static class WagonSceneBuilder
{
    public const string ScenePath = "Assets/Scenes/Wagon_Winter.unity";
    const string TileSpriteDir = "Assets/Art/Tilesets/Tiles/winter";
    const string TileAssetDir = "Assets/Art/Tilesets/TileAssets/winter";
    const string PropsDir = "Assets/Art/Props/winter";
    const string PlayerDir = "Assets/Chaarcters/Player/Sprites";
    const string UnlitSpriteMat = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

    // Размер вагона в тайлах: пол 32×8, стены сверху 2 ряда, снизу 1 ряд
    const int W = 32;
    const int H = 11;

    [InitializeOnLoadMethod]
    static void AutoBuildOnce()
    {
        if (Application.isBatchMode || File.Exists(ScenePath)) return;
        if (SessionState.GetBool("TrainHell.WagonAutoBuilt", false)) return;
        SessionState.SetBool("TrainHell.WagonAutoBuilt", true);
        EditorApplication.delayCall += () =>
        {
            if (!File.Exists(ScenePath)) Build();
        };
    }

    [MenuItem("Train Hell/Пересобрать тестовый вагон")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        ReimportFolder(TileSpriteDir);
        ReimportFolder(PropsDir);
        ReimportFolder(PlayerDir);
        EnsureFolder(TileAssetDir);

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Material unlit = AssetDatabase.LoadAssetAtPath<Material>(UnlitSpriteMat);

        // Сортировка спрайтов по Y (кто ниже — тот ближе)
        GraphicsSettings.transparencySortMode = TransparencySortMode.CustomAxis;
        GraphicsSettings.transparencySortAxis = Vector3.up;

        // ---------- Сетка и тайлмапы ----------
        var grid = new GameObject("Wagon_Winter", typeof(Grid));
        var floor = CreateTilemap(grid.transform, "Floor", -100, false, unlit);
        var walls = CreateTilemap(grid.transform, "Walls", -50, true, unlit);
        PaintWagon(floor, walls);

        // ---------- Предметы ----------
        var props = new GameObject("Props").transform;
        AddProp(props, "crate", 20.5f, 3f, true, unlit);
        AddProp(props, "crate", 22.5f, 3f, true, unlit);
        AddProp(props, "crate_broken", 21.5f, 5f, true, unlit);
        AddProp(props, "barrel", 26.5f, 6f, true, unlit);
        AddProp(props, "barrel", 27.5f, 5f, true, unlit);
        AddProp(props, "suitcase", 5.5f, 2f, true, unlit);
        AddProp(props, "seat", 3.5f, 7.6f, true, unlit);
        AddProp(props, "seat", 16.5f, 7.6f, true, unlit);
        AddProp(props, "table", 13.5f, 6.5f, true, unlit);
        AddProp(props, "bag", 29.5f, 2f, true, unlit);
        AddProp(props, "ice_shards", 11f, 2f, false, unlit);

        // ---------- Волшебник ----------
        var player = CreatePlayer(new Vector3(4f, 4f, 0f), unlit);

        // ---------- Камера ----------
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
        camGo.transform.position = new Vector3(player.transform.position.x, H * 0.5f, -10f);
        camGo.AddComponent<AudioListener>();
        var follow = camGo.AddComponent<CameraFollow>();
        follow.target = player.transform;
        follow.minBounds = new Vector2(0f, 0f);
        follow.maxBounds = new Vector2(W, H);
        follow.pixelsPerUnit = PixelArtImporter.PixelsPerUnit;

        // ---------- Первое заклинание ----------
        var holyBullet = HolyBulletSetup.EnsureSpellAsset();
        if (holyBullet != null) HolyBulletSetup.SetupScene(scene, holyBullet);

        // ---------- Враги, волны, сердца ----------
        EnemySetup.SetupScene(scene, EnemySetup.EnsureEnemyAssets());

        EnsureFolder("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddSceneToBuild(ScenePath);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = player;
        Debug.Log($"[Train Hell] Тестовый вагон собран: {ScenePath}. Нажмите Play.");
    }

    // ================= Раскладка вагона =================
    static void PaintWagon(Tilemap floor, Tilemap walls)
    {
        var rnd = new System.Random(7);

        // Пол (ряды 1..8), лежит и под торцевыми стенами
        for (int x = 0; x < W; x++)
            for (int y = 1; y <= 8; y++)
                floor.SetTile(new Vector3Int(x, y, 0), T(rnd.Next(4) == 0 ? "floor_plank_b" : "floor_plank_a"));

        // Ледяное пятно с инеем вокруг
        for (int x = 7; x <= 11; x++)
            for (int y = 3; y <= 6; y++)
            {
                bool edge = x == 7 || x == 11 || y == 3 || y == 6;
                floor.SetTile(new Vector3Int(x, y, 0), T(edge ? "floor_frost" : (x + y) % 3 == 0 ? "floor_ice_cracked" : "floor_ice"));
            }
        floor.SetTile(new Vector3Int(1, 1, 0), T("floor_snow"));
        floor.SetTile(new Vector3Int(30, 1, 0), T("floor_snow"));
        floor.SetTile(new Vector3Int(1, 4, 0), T("floor_frost"));
        floor.SetTile(new Vector3Int(30, 5, 0), T("floor_frost"));

        // Нижняя (ближняя) стена
        for (int x = 0; x < W; x++)
            walls.SetTile(new Vector3Int(x, 0, 0), T("wall_bottom"));

        // Верхняя стена: 2 ряда (y=10 верх с окнами, y=9 низ с панелями)
        for (int x = 1; x < W - 1; x++)
        {
            string up = "wall_up";
            if (x % 4 == 2) up = x % 8 == 6 ? "wall_up_window_frost" : "wall_up_window";
            else if (x % 8 == 0) up = "wall_up_lamp";
            if (x == 13 || x == 25) up = "wall_up_icicles";
            if (x == 19) up = "wall_up_rack";
            walls.SetTile(new Vector3Int(x, 10, 0), T(up));

            string low = "wall_low";
            if (x % 4 == 2) low = "wall_low_radiator";
            if (x == 5) low = "wall_low_stopcrane";
            if (x == 11) low = "wall_low_switch";
            if (x == 17) low = "wall_low_lever";
            if (x == 27) low = "wall_low_vent";
            walls.SetTile(new Vector3Int(x, 9, 0), T(low));
        }
        walls.SetTile(new Vector3Int(0, 10, 0), T("wall_up_corner_l"));
        walls.SetTile(new Vector3Int(0, 9, 0), T("wall_low_corner_l"));
        walls.SetTile(new Vector3Int(W - 1, 10, 0), T("wall_up_corner_r"));
        walls.SetTile(new Vector3Int(W - 1, 9, 0), T("wall_low_corner_r"));

        // Торцевые стены с дверями в соседние вагоны
        for (int y = 1; y <= 8; y++)
        {
            walls.SetTile(new Vector3Int(0, y, 0), T("end_l"));
            walls.SetTile(new Vector3Int(W - 1, y, 0), T("end_r"));
        }
        walls.SetTile(new Vector3Int(0, 5, 0), T("door_l_top"));
        walls.SetTile(new Vector3Int(0, 4, 0), T("door_l_bottom"));
        walls.SetTile(new Vector3Int(W - 1, 5, 0), T("door_r_top"));
        walls.SetTile(new Vector3Int(W - 1, 4, 0), T("door_r_bottom"));
    }

    /// <summary>
    /// Применяет изменения к сцене вагона: если она открыта — к открытой (помечает изменённой),
    /// иначе открывает её фоном, применяет и сохраняет.
    /// </summary>
    public static void ApplyToWagonScene(System.Func<UnityEngine.SceneManagement.Scene, bool> apply, string message)
    {
        if (!File.Exists(ScenePath)) return;
        var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (active.path == ScenePath)
        {
            if (apply(active))
            {
                EditorSceneManager.MarkSceneDirty(active);
                Debug.Log($"[Train Hell] {message} Сохраните сцену (Ctrl+S).");
            }
            return;
        }
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        if (apply(scene))
        {
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Train Hell] {message}");
        }
        EditorSceneManager.CloseScene(scene, true);
    }

    // ================= Помощники =================
    static readonly Dictionary<string, Tile> tileCache = new Dictionary<string, Tile>();

    static Tile T(string name)
    {
        if (tileCache.TryGetValue(name, out var cached) && cached != null) return cached;
        string path = $"{TileAssetDir}/{name}.asset";
        var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (tile == null)
        {
            tile = ScriptableObject.CreateInstance<Tile>();
            AssetDatabase.CreateAsset(tile, path);
        }
        tile.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{TileSpriteDir}/{name}.png");
        if (tile.sprite == null) Debug.LogWarning($"[Train Hell] Нет спрайта тайла {name}");
        tile.colliderType = Tile.ColliderType.Sprite;
        EditorUtility.SetDirty(tile);
        tileCache[name] = tile;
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

    static void AddProp(Transform parent, string sprite, float x, float y, bool solid, Material mat)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{PropsDir}/{sprite}.png");
        if (s == null) { Debug.LogWarning($"[Train Hell] Нет спрайта предмета {sprite}"); return; }
        var go = new GameObject(sprite);
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector3(x, y, 0f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        if (mat != null) sr.sharedMaterial = mat;
        if (solid)
        {
            // Коллизия только у «основания» предмета, чтобы можно было зайти за него сверху
            var size = s.bounds.size;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = new Vector2(size.x * 0.8f, Mathf.Min(0.75f, size.y * 0.5f));
            box.offset = new Vector2(0f, box.size.y * 0.5f);
        }
    }

    public static GameObject CreatePlayer(Vector3 pos, Material mat)
    {
        var frames = new Sprite[6];
        for (int i = 0; i < 6; i++)
            frames[i] = AssetDatabase.LoadAssetAtPath<Sprite>($"{PlayerDir}/mage_{i}.png");

        var go = new GameObject("Player");
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = frames[0];
        if (mat != null) sr.sharedMaterial = mat;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var col = go.AddComponent<CircleCollider2D>();
        col.radius = 0.3f;
        col.offset = new Vector2(0f, 0.3f);

        var pc = go.AddComponent<PlayerController>();
        pc.idleFrames = new[] { frames[0], frames[1] };
        pc.walkFrames = new[] { frames[2], frames[3] };
        pc.castFrames = new[] { frames[4], frames[5] };
        return go;
    }

    static void ReimportFolder(string folder)
    {
        if (!AssetDatabase.IsValidFolder(folder)) return;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid),
                ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    static void AddSceneToBuild(string path)
    {
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        list.RemoveAll(s => s.path == path);
        list.Insert(0, new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
        MenuBuilder.KeepMenuFirst(); // главное меню — всегда первая сцена
    }
}
