using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Интерфейс: сердца слева сверху, номер волны, сообщения «Волна N», «Вагон зачищен», «Вы погибли».
/// Канвас создаётся кодом — ничего не надо настраивать в сцене, кроме спрайтов сердец.
/// R / Start — начать заново после смерти или победы.
/// </summary>
public class GameHUD : MonoBehaviour
{
    public Sprite heartFull;
    public Sprite heartEmpty;
    [Tooltip("Разрешение интерфейса (как у игры)")]
    public Vector2 referenceResolution = new Vector2(320, 180);

    readonly List<Image> hearts = new List<Image>();
    RectTransform heartsRoot;
    Text waveText;
    Text centerText;
    Text hintText;
    float centerTimer;
    bool gameOver;
    bool victory;

    void Awake()
    {
        BuildCanvas();
    }

    void OnEnable()
    {
        WaveSpawner.WaveStarted += OnWaveStarted;
        WaveSpawner.AllWavesCleared += OnCleared;
    }

    void OnDisable()
    {
        WaveSpawner.WaveStarted -= OnWaveStarted;
        WaveSpawner.AllWavesCleared -= OnCleared;
        if (PlayerHealth.Instance != null)
        {
            PlayerHealth.Instance.HeartsChanged -= OnHeartsChanged;
            PlayerHealth.Instance.Died -= OnDied;
        }
    }

    void Start()
    {
        var hp = PlayerHealth.Instance;
        if (hp != null)
        {
            hp.HeartsChanged += OnHeartsChanged;
            hp.Died += OnDied;
            OnHeartsChanged(hp.Hearts, hp.maxHearts);
        }

        caster = FindAnyObjectByType<SpellCaster>();
        if (caster != null)
        {
            BuildSpellBar();
            caster.ActiveSpellChanged += OnActiveSpellChanged;
            OnActiveSpellChanged(caster.ActiveIndex);
        }
    }

    void OnDestroy()
    {
        if (caster != null) caster.ActiveSpellChanged -= OnActiveSpellChanged;
    }

    // ---------- полоска босса (сверху по центру) ----------
    RectTransform bossFill;
    GameObject bossBar;
    Text bossName;
    const float BossBarWidth = 120f;

    void UpdateBossBar()
    {
        Enemy boss = null;
        foreach (var e in Enemy.All)
            if (e.IsAlive && e.Definition.phaseTwoAt > 0f) { boss = e; break; }
        if (boss == null) { if (bossBar != null) bossBar.SetActive(false); return; }
        if (bossBar == null) BuildBossBar();
        bossBar.SetActive(true);
        bossName.text = boss.InPhaseTwo ? boss.Definition.displayName + " — в ярости!" : boss.Definition.displayName;
        bossFill.sizeDelta = new Vector2(BossBarWidth * Mathf.Clamp01(boss.Health / boss.Definition.maxHealth), 4f);
    }

    void BuildBossBar()
    {
        var canvas = GetComponentInChildren<Canvas>().transform;
        bossBar = new GameObject("BossBar", typeof(RectTransform), typeof(Image));
        var rt = bossBar.GetComponent<RectTransform>();
        rt.SetParent(canvas, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -18f);
        rt.sizeDelta = new Vector2(BossBarWidth + 2f, 6f);
        bossBar.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.11f, 0.85f);

        var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        bossFill = fill.GetComponent<RectTransform>();
        bossFill.SetParent(rt, false);
        bossFill.anchorMin = bossFill.anchorMax = bossFill.pivot = new Vector2(0f, 0.5f);
        bossFill.anchoredPosition = new Vector2(1f, 0f);
        fill.GetComponent<Image>().color = new Color(0.85f, 0.25f, 0.25f);

        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        bossName = CreateText(rt, font, 8, new Vector2(0.5f, 0f), new Vector2(0f, 6f), TextAnchor.LowerCenter);
    }

    // ---------- панель магии (снизу по центру) ----------
    SpellCaster caster;
    readonly List<Image> spellSlots = new List<Image>();
    Text spellNameText;
    static readonly Color SlotIdle = new Color(0.08f, 0.06f, 0.11f, 0.7f);
    static readonly Color SlotActive = new Color(0.95f, 0.85f, 0.45f, 0.95f);

    void BuildSpellBar()
    {
        var canvas = GetComponentInChildren<Canvas>().transform;
        var bar = new GameObject("SpellBar", typeof(RectTransform)).GetComponent<RectTransform>();
        bar.SetParent(canvas, false);
        bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0.5f, 0f);
        bar.anchoredPosition = new Vector2(0f, 5f);

        int n = caster.spells.Count;
        const float slot = 16f, gap = 2f;
        float width = n * slot + (n - 1) * gap;
        for (int i = 0; i < n; i++)
        {
            var frame = new GameObject($"Slot{i}", typeof(RectTransform), typeof(Image));
            var frt = frame.GetComponent<RectTransform>();
            frt.SetParent(bar, false);
            frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(0f, 0f);
            frt.sizeDelta = new Vector2(slot, slot);
            frt.anchoredPosition = new Vector2(-width * 0.5f + i * (slot + gap), 0f);
            var frameImg = frame.GetComponent<Image>();
            frameImg.color = SlotIdle;
            spellSlots.Add(frameImg);

            var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            var irt = icon.GetComponent<RectTransform>();
            irt.SetParent(frt, false);
            irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(14f, 14f);
            var iconImg = icon.GetComponent<Image>();
            var spell = caster.spells[i];
            iconImg.sprite = spell != null ? spell.icon : null;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
        }

        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        spellNameText = CreateText(canvas, font, 8, new Vector2(0.5f, 0f), new Vector2(0f, 24f), TextAnchor.LowerCenter);
    }

    void OnActiveSpellChanged(int index)
    {
        for (int i = 0; i < spellSlots.Count; i++)
            spellSlots[i].color = i == index ? SlotActive : SlotIdle;
        var spell = caster != null ? caster.ActiveSpell : null;
        if (spellNameText != null) spellNameText.text = spell != null ? $"{index + 1}. {spell.displayName}" : "";
    }

    void Update()
    {
        UpdateBossBar();
        HandleSettingsKeys();
        if (centerTimer > 0f)
        {
            centerTimer -= Time.deltaTime;
            if (centerTimer <= 0f && !gameOver) centerText.text = "";
        }

        if (gameOver)
        {
            bool restart = (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                        || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
            if (restart)
            {
                if (victory) TrainRoute.RestartRun();
                else TrainRoute.RestartWagon();
            }
        }
    }

    // ---------- настройки: M — громкость, N — тряска (100% → 50% → 0%) ----------
    void HandleSettingsKeys()
    {
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.mKey.wasPressedThisFrame)
        {
            Sfx.Volume = NextStep(Sfx.Volume);
            ShowCenter($"Звук: {Mathf.RoundToInt(Sfx.Volume * 100)}%", 1f);
            Sfx.Play(SfxId.UiTick, null, 1f, false);
        }
        if (kb.nKey.wasPressedThisFrame)
        {
            Feedback.ShakeScale = NextStep(Feedback.ShakeScale);
            ShowCenter($"Тряска экрана: {Mathf.RoundToInt(Feedback.ShakeScale * 100)}%", 1f);
            if (Feedback.ShakeScale > 0f) CameraFollow.AddTrauma(0.4f);
        }
    }

    static float NextStep(float v) => v > 0.75f ? 0.5f : v > 0.25f ? 0f : 1f;

    // ---------- события ----------
    void OnHeartsChanged(int current, int max)
    {
        while (hearts.Count < max) hearts.Add(CreateHeart(hearts.Count));
        for (int i = 0; i < hearts.Count; i++)
        {
            hearts[i].gameObject.SetActive(i < max);
            hearts[i].sprite = i < current ? heartFull : heartEmpty;
        }
    }

    void OnWaveStarted(int index, int total)
    {
        waveText.text = $"{TrainRoute.CurrentTitle} · Волна {index + 1}/{total}";
        ShowCenter($"Волна {index + 1}", 1.2f);
        Sfx.Play(SfxId.WaveStart, null, 0.8f, false);
    }

    void OnCleared()
    {
        if (gameOver) return;
        waveText.text = TrainRoute.CurrentTitle;
        bool hasNext = TrainRoute.CurrentIndex >= 0 && !TrainRoute.IsLastWagon;
        if (hasNext)
        {
            ShowCenter("Вагон зачищен!", 2f);
            hintText.text = "Дверь открыта — идите направо →";
            return;
        }
        gameOver = true;
        victory = true;
        Sfx.Play(SfxId.Victory, null, 1f, false);
        centerText.text = TrainRoute.IsLastWagon ? "Поезд остановлен!" : "Вагон зачищен!";
        hintText.text = "Победа! R — сыграть снова";
    }

    void OnDied()
    {
        gameOver = true;
        centerText.text = "Вы погибли";
        hintText.text = "R — заново с этого вагона";
    }

    void ShowCenter(string text, float time)
    {
        if (gameOver) return;
        centerText.text = text;
        centerTimer = time;
    }

    // ---------- построение UI ----------
    void BuildCanvas()
    {
        var canvasGo = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        canvas.sortingOrder = 100;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = referenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;

        heartsRoot = new GameObject("Hearts", typeof(RectTransform)).GetComponent<RectTransform>();
        heartsRoot.SetParent(canvasGo.transform, false);
        heartsRoot.anchorMin = heartsRoot.anchorMax = heartsRoot.pivot = new Vector2(0f, 1f);
        heartsRoot.anchoredPosition = new Vector2(6f, -6f);

        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        waveText = CreateText(canvasGo.transform, font, 10, new Vector2(1f, 1f), new Vector2(-6f, -4f), TextAnchor.UpperRight);
        centerText = CreateText(canvasGo.transform, font, 20, new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), TextAnchor.MiddleCenter);
        hintText = CreateText(canvasGo.transform, font, 10, new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), TextAnchor.MiddleCenter);
    }

    Image CreateHeart(int i)
    {
        var go = new GameObject($"Heart{i}", typeof(RectTransform), typeof(Image));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(heartsRoot, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.sizeDelta = new Vector2(9f, 8f);
        rt.anchoredPosition = new Vector2(i * 10f, 0f);
        var img = go.GetComponent<Image>();
        img.sprite = heartFull;
        return img;
    }

    static Text CreateText(Transform parent, Font font, int size, Vector2 anchor, Vector2 pos, TextAnchor align)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(300f, 30f);
        var t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = new Color(0.95f, 0.95f, 1f);
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.raycastTarget = false;
        go.GetComponent<Outline>().effectColor = new Color(0.08f, 0.06f, 0.11f);
        return t;
    }
}
