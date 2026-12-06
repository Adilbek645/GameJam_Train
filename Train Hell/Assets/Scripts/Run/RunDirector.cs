using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Связывает забег со сценой вагона. Ставится сам в каждый вагон из TrainRoute при загрузке:
///   делает игрока квадратом с пушкой, переносит сердца, применяет модификатор вагона
///   (тьма, лазарет, хрупкий квадрат), ставит сундук-награду, когда вагон зачищен.
/// </summary>
public class RunDirector : MonoBehaviour
{
    /// <summary>Сцену загрузил экран выбора вагона — начать с затемнения.</summary>
    public static bool FadeInNextScene;

    PlayerHealth hp;

    // ---------- автоустановка ----------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        RunState.Reset();
        GameMenus.ResetAll();
        FadeInNextScene = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Ensure(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure(scene);

    static void Ensure(Scene scene)
    {
        if (System.Array.IndexOf(TrainRoute.Scenes, scene.name) < 0) return;
        if (Object.FindAnyObjectByType<RunDirector>() != null) return;
        GameMenus.ResetAll();
        RunState.SyncWithScene(scene.name);
        var go = new GameObject("RunDirector");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<RunDirector>().Setup();
    }

    // ---------- настройка вагона ----------
    void Setup()
    {
        hp = PlayerHealth.Instance != null ? PlayerHealth.Instance : FindAnyObjectByType<PlayerHealth>();
        if (hp != null) SetupSquare(hp.gameObject);

        if (hp != null)
        {
            var mod = RunState.Modifier;
            int max = hp.maxHearts + RunState.BonusHearts;
            // Лечение и «Медвагон» — только при входе в новый класс, не в каждый вагон
            bool newClass = RunState.CarInClass == 1 && !RunState.Resumed; // из сохранения — сердца как в снимке
            int hearts = RunState.Hearts > 0 ? RunState.Hearts + (newClass ? hp.healBetweenWagons : 0) : max;
            if (newClass) hearts += mod.healOnEnter;
            hp.SetHearts(Mathf.Min(hearts, max), max);
            RunState.Hearts = -1;
            RunState.Resumed = false;
            hp.invulnerableTime *= RunState.InvulnerabilityMult;
        }

        // Нижняя панель HUD закрывает 26 px — камера может опуститься ниже пола, чтобы пол был виден над панелью
        var follow = FindAnyObjectByType<CameraFollow>();
        if (follow != null) follow.minBounds.y = Mathf.Min(follow.minBounds.y, -GameHUD.PanelHeight / 16f);

        if (RunState.Darkness && hp != null) CreateDarkness();
        if (FadeInNextScene) { FadeInNextScene = false; fadeT = 0f; CreateFade(); }
    }

    /// <summary>
    /// Игрок — квадрат с пушкой: кадры квадрата вместо мага, Gun вместо магии (SpellCaster выключается).
    /// </summary>
    static void SetupSquare(GameObject player)
    {
        var caster = player.GetComponent<SpellCaster>();
        if (caster != null) { caster.enabled = false; Destroy(caster); }
        if (player.GetComponent<Gun>() == null) player.AddComponent<Gun>();

        var pc = player.GetComponent<PlayerController>();
        if (pc != null)
        {
            pc.idleFrames = ShapeArt.PlayerIdle();
            pc.walkFrames = ShapeArt.PlayerWalk();
            pc.castFrames = ShapeArt.PlayerShoot();
            pc.idleFps = 2.5f;
            pc.walkFps = 10f;
            pc.castFps = 18f;
        }
        var sr = player.GetComponentInChildren<SpriteRenderer>();
        if (sr != null) sr.sprite = ShapeArt.Square(0, false, 0);
        var health = player.GetComponent<PlayerHealth>();
        if (health != null) health.hitCenterOffset = new Vector2(0f, 0.375f);
    }

    void OnEnable() => WaveSpawner.AllWavesCleared += OnCleared;
    void OnDisable() => WaveSpawner.AllWavesCleared -= OnCleared;

    void Start()
    {
        if (!RunState.Started) BeginRun();
        RunSave.Save(hp != null ? hp.Hearts : -1); // снимок на входе в вагон — «Continue» вернёт сюда
    }

    void BeginRun()
    {
        RunState.BeginRun(SceneManager.GetActiveScene().name);
        Tutorial.Begin(transform); // первый забег на этом сохранении — короткие подсказки
        if (hp != null)
        {
            int max = hp.maxHearts + RunState.BonusHearts;
            hp.SetHearts(max, max);
        }
        // «Initial Value» из магазина: в начале забега — обычные улучшения
        for (int i = 0; i < MetaProgress.StartUpgrades; i++) Loadout.Add(MathUpgrades.Roll(Rarity.Common));
    }

    /// <summary>Вагон зачищен — награда: сундук посреди вагона.</summary>
    void OnCleared()
    {
        if (hp == null || hp.IsDead) return;
        var spawner = FindAnyObjectByType<WaveSpawner>();
        Vector2 at = spawner != null ? spawner.spawnArea.center : (Vector2)hp.transform.position + Vector2.right * 2f;
        Chest.SpawnReward(at);
        if (RunState.Started && RunState.IsBossCar)
        {
            RunState.SolveProblem();
            // «Proof Reward» из магазина: за решённую задачу — второй сундук, не ниже редкого
            if (MetaProgress.BossChest)
            {
                var r = Rarities.Roll(RunState.ChestLuck * 1.5f);
                Chest.Spawn(at + Vector2.right * 2f, r < Rarity.Rare ? Rarity.Rare : r);
            }
            if (RunState.IsFinalCar) RunState.EndRun(true);
        }
    }

    void Update()
    {
        UpdateDarkness();
        UpdateFade();
#if UNITY_EDITOR
        // Отладка: F11 — случайный сундук рядом, F12 — мифический, PageDown — убить всех, L — сразу к боссу
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && hp != null && !GameMenus.Blocking)
        {
            Vector2 near = (Vector2)hp.transform.position + Vector2.right * 1.5f;
            if (kb.f11Key.wasPressedThisFrame) Chest.SpawnReward(near);
            if (kb.f12Key.wasPressedThisFrame) Chest.Spawn(near, Rarity.Mythic);
            // PageDown — зачистить вагон (быстро дойти до босса)
            if (kb.pageDownKey.wasPressedThisFrame)
                foreach (var e in Enemy.All.ToArray()) if (e != null && e.IsAlive) e.TakeDamage(1e6f, Vector2.zero, 0f);
            // L — перескочить в вагон с боссом этого класса (здоровье и улучшения сохраняются)
            if (kb.lKey.wasPressedThisFrame && !RunState.IsBossCar && !RunState.Ended)
            {
                RunState.DebugSkipToBoss(hp.Hearts);
                FadeInNextScene = true;
                GameMenus.ResetAll();
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }
#endif
    }

    // ---------- тоннель: темнота с окошком света вокруг мага ----------
    Transform darkness;
    SpriteRenderer darkSr;

    void CreateDarkness()
    {
        const int size = 192;            // текселей; 1 тексель = 2 пикселя экрана
        const float texelUnits = 2f / 16f;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        float c = (size - 1) * 0.5f;
        float inner = 22f, outer = 36f;  // радиус света в текселях (≈ 2.75 и 4.5 юнита)
        // Упорядоченный дизеринг 4×4 — пиксельный переход вместо размытого
        int[] bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float k = Mathf.InverseLerp(inner, outer, d);
                float threshold = (bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f;
                byte a = k >= 1f ? (byte)235 : k <= 0f ? (byte)0 : (k > threshold ? (byte)200 : (byte)70);
                px[y * size + x] = new Color32(6, 5, 14, a);
            }
        tex.SetPixels32(px);
        tex.Apply();
        var go = new GameObject("TunnelDarkness");
        SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        darkness = go.transform;
        darkSr = go.AddComponent<SpriteRenderer>();
        darkSr.sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f / texelUnits);
        if (RunArt.I.spriteMaterial != null) darkSr.sharedMaterial = RunArt.I.spriteMaterial;
        darkSr.sortingOrder = 15; // поверх врагов и мебели, но под пулями (20) — пули видно всегда

        // Края: огромная тёмная рамка вокруг текстуры, чтобы экран не светился за её пределами
        var edgeTex = Texture2D.whiteTexture;
        for (int i = 0; i < 4; i++)
        {
            var e = new GameObject("Edge");
            e.transform.SetParent(darkness, false);
            var sr = e.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(edgeTex, new Rect(0, 0, edgeTex.width, edgeTex.height), new Vector2(0.5f, 0.5f), edgeTex.width);
            if (RunArt.I.spriteMaterial != null) sr.sharedMaterial = RunArt.I.spriteMaterial;
            sr.color = new Color32(6, 5, 14, 235);
            sr.sortingOrder = 15;
            float half = size * texelUnits * 0.5f, big = 60f;
            Vector2 dir = i == 0 ? Vector2.right : i == 1 ? Vector2.left : i == 2 ? Vector2.up : Vector2.down;
            e.transform.localPosition = dir * (half + big * 0.5f);
            e.transform.localScale = i < 2 ? new Vector3(big, half * 2f + big * 2f, 1f) : new Vector3(half * 2f, big, 1f);
        }
    }

    void UpdateDarkness()
    {
        if (darkness == null || hp == null) return;
        Vector3 p = hp.HitCenter;
        // Свет чуть дрожит, как от лампы мага; позиция по пикселям
        float flicker = 1f + Mathf.Sin(Time.time * 13f) * 0.015f + Mathf.Sin(Time.time * 7.3f) * 0.02f;
        darkness.position = new Vector3(Mathf.Round(p.x * 16f) / 16f, Mathf.Round(p.y * 16f) / 16f, 0f);
        darkness.localScale = new Vector3(flicker, flicker, 1f);
        HideEnemiesInDark(p, flicker);
    }

    // Null Space: враг вне круга света не рисуется вовсе — темнота полупрозрачная (235/255), и яркие фигуры,
    // метки элит (order 30) и ауры просвечивали сквозь неё. Пули остаются видны всегда (честно: от них уворачиваются).
    // Выключаем только то, что было включено, и включаем обратно только своё — чужие выключенные рендеры не трогаем.
    const float DarkSightRadius = 4.2f; // середина дизеринга: свет 2.75…4.5 юнита
    readonly HashSet<Renderer> hiddenInDark = new HashSet<Renderer>();
    readonly List<Renderer> darkScratch = new List<Renderer>();

    void HideEnemiesInDark(Vector3 center, float flicker)
    {
        float r2 = DarkSightRadius * flicker * DarkSightRadius * flicker;
        foreach (var e in Enemy.All)
        {
            if (e == null) continue;
            Vector2 d = e.transform.position - center;
            bool see = d.sqrMagnitude < r2;
            e.GetComponentsInChildren(true, darkScratch);
            var elite = e.GetComponent<EliteMarker>();
            var label = elite != null ? elite.LabelRenderer : null;
            if (label != null) darkScratch.Add(label);
            foreach (var r in darkScratch)
            {
                if (!see && r.enabled) { r.enabled = false; hiddenInDark.Add(r); }
                else if (see && hiddenInDark.Remove(r)) r.enabled = true;
            }
        }
        if (Time.frameCount % 120 == 0) hiddenInDark.RemoveWhere(x => x == null);
    }

    // ---------- затемнение при входе ----------
    Image fadeImg;
    float fadeT = 1f;

    void CreateFade()
    {
        var canvas = UIKit.CreateCanvas(transform, "Fade", 900);
        fadeImg = UIKit.StretchImage(canvas.transform, "Black", Color.black);
    }

    void UpdateFade()
    {
        if (fadeImg == null) { fadeT = 1f; return; }
        fadeT += Time.unscaledDeltaTime;
        fadeImg.color = new Color(0f, 0f, 0f, 1f - Mathf.Clamp01(fadeT / 0.5f));
        if (fadeT > 0.5f) { Destroy(fadeImg.transform.parent.gameObject); fadeImg = null; }
    }
}
