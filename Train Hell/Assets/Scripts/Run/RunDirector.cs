using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Связывает забег со сценой вагона. Ставится сам в каждый вагон из TrainRoute при загрузке:
///   выдаёт магу заклинания и ману из RunState, переносит сердца, применяет модификатор вагона
///   (тьма, лазарет, хрупкий маг), роняет кристаллы опыта из врагов, открывает выбор заклинания
///   перед забегом и при каждом новом уровне.
/// </summary>
public class RunDirector : MonoBehaviour
{
    /// <summary>Сцену загрузил экран выбора вагона — начать с затемнения.</summary>
    public static bool FadeInNextScene;

    PlayerHealth hp;
    SpellCaster caster;
    List<SpellDefinition> pool;

    // ---------- автоустановка ----------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        RunState.Reset();
        GameMenus.ResetAll();
        XpGem.ResetScene();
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
        XpGem.ResetScene();
        RunState.SyncWithScene(scene.name);
        var go = new GameObject("RunDirector");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<RunDirector>().Setup();
    }

    // ---------- настройка вагона ----------
    void Setup()
    {
        hp = PlayerHealth.Instance != null ? PlayerHealth.Instance : FindAnyObjectByType<PlayerHealth>();
        caster = hp != null ? hp.GetComponent<SpellCaster>() : FindAnyObjectByType<SpellCaster>();

        // Все заклинания игры: из RunArt (собирает редактор), иначе — те, что висят на маге в сцене
        pool = new List<SpellDefinition>(RunArt.I.spells);
        if (pool.Count == 0 && caster != null) pool.AddRange(caster.spells);
        pool.RemoveAll(s => s == null);

        if (caster != null)
        {
            if (caster.GetComponent<PlayerMana>() == null) caster.gameObject.AddComponent<PlayerMana>();
            caster.SetSpells(RunState.Started ? RunState.BuildRuntimeSpells() : new List<SpellDefinition>());
        }

        if (hp != null)
        {
            var mod = RunState.Modifier;
            int max = hp.maxHearts + RunState.BonusHearts;
            int hearts = RunState.Hearts > 0 ? RunState.Hearts + hp.healBetweenWagons : max;
            hearts += mod.healOnEnter;
            hp.SetHearts(Mathf.Min(hearts, max), max);
            RunState.Hearts = -1;
            hp.invulnerableTime *= RunState.InvulnerabilityMult;
        }

        // Нижняя панель HUD закрывает 26 px — камера может опуститься ниже пола, чтобы пол был виден над панелью
        var follow = FindAnyObjectByType<CameraFollow>();
        if (follow != null) follow.minBounds.y = Mathf.Min(follow.minBounds.y, -GameHUD.PanelHeight / 16f);

        if (RunState.Darkness && hp != null) CreateDarkness();
        if (FadeInNextScene) { FadeInNextScene = false; fadeT = 0f; CreateFade(); }
    }

    void OnEnable()
    {
        Enemy.Killed += OnEnemyKilled;
        WaveSpawner.AllWavesCleared += XpGem.PullAll;
        RunState.SpellsChanged += OnSpellsChanged;
    }

    void OnDisable()
    {
        Enemy.Killed -= OnEnemyKilled;
        WaveSpawner.AllWavesCleared -= XpGem.PullAll;
        RunState.SpellsChanged -= OnSpellsChanged;
    }

    void Start()
    {
        if (!RunState.Started) SpellChoiceScreen.ShowStart(pool);
    }

    void OnSpellsChanged()
    {
        if (caster != null) caster.SetSpells(RunState.BuildRuntimeSpells());
    }

    void OnEnemyKilled(Enemy e)
    {
        if (e == null || e.Definition == null) return;
        int xp = Mathf.Max(1, Mathf.RoundToInt(e.Definition.maxHealth / 7f * RunState.XpMult));
        XpGem.Drop(e.Center, xp);
    }

    void Update()
    {
        // Каждый второй новый вагон — прокачка самого мага (раньше наград за уровень)
        if (RunState.PendingMageUpgrade && RunState.Started && !GameMenus.Blocking && !WagonSelectScreen.IsOpen
            && hp != null && !hp.IsDead && fadeT >= 0.3f)
        {
            RunState.PendingMageUpgrade = false;
            SpellChoiceScreen.ShowMageUpgrade();
        }
        // Новый уровень — выбор награды (по одному за раз)
        else if (RunState.PendingLevelUps > 0 && RunState.Started && !GameMenus.Blocking && !WagonSelectScreen.IsOpen
            && hp != null && !hp.IsDead && fadeT >= 0.3f)
        {
            RunState.PendingLevelUps--;
            SpellChoiceScreen.ShowLevelUp(pool);
        }
        UpdateDarkness();
        UpdateFade();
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
