using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Интерфейс забега (строится кодом, 320×180):
///   сверху слева — тип вагона и волна, сверху справа — номер вагона и модификатор,
///   сверху по центру — заклинания (и полоска босса под ними),
///   снизу панель: слева мана, в центре большое сердце в бронзовой рамке, справа уровень и опыт.
/// R / Start — новый забег после смерти или победы.
/// </summary>
public class GameHUD : MonoBehaviour
{
    // Старые поля (сцены их сериализуют); маленькие сердца больше не используются
    public Sprite heartFull;
    public Sprite heartEmpty;
    public Vector2 referenceResolution = new Vector2(320, 180);

    public const float PanelHeight = 26f;

    Transform canvas;
    Text waveText, centerText, hintText;
    float centerTimer;
    bool gameOver;

    void Awake() => Build();

    void OnEnable()
    {
        WaveSpawner.WaveStarted += OnWaveStarted;
        WaveSpawner.AllWavesCleared += OnCleared;
        RunState.XpChanged += OnXpChanged;
        RunState.LeveledUp += OnLeveledUp;
        PlayerMana.Empty += OnManaEmpty;
        XpGem.Collected += OnGem;
    }

    void OnDisable()
    {
        WaveSpawner.WaveStarted -= OnWaveStarted;
        WaveSpawner.AllWavesCleared -= OnCleared;
        RunState.XpChanged -= OnXpChanged;
        RunState.LeveledUp -= OnLeveledUp;
        PlayerMana.Empty -= OnManaEmpty;
        XpGem.Collected -= OnGem;
        if (hp != null) { hp.HeartsChanged -= OnHeartsChanged; hp.Died -= OnDied; }
        if (caster != null) { caster.ActiveSpellChanged -= OnActiveSpellChanged; caster.SpellsChanged -= BuildSpellBar; }
    }

    PlayerHealth hp;

    void Start()
    {
        hp = PlayerHealth.Instance;
        if (hp != null)
        {
            hp.HeartsChanged += OnHeartsChanged;
            hp.Died += OnDied;
            OnHeartsChanged(hp.Hearts, hp.maxHearts);
            heartFill.fillAmount = hp.Hearts / (float)Mathf.Max(1, hp.maxHearts);
        }
        caster = FindAnyObjectByType<SpellCaster>();
        if (caster != null)
        {
            caster.SpellsChanged += BuildSpellBar;
            caster.ActiveSpellChanged += OnActiveSpellChanged;
            BuildSpellBar();
        }
        RefreshTop();
        OnXpChanged();
        manaBar.Set(RunState.Mana / RunState.MaxMana, 0f, true);
        xpBar.Set(RunState.Xp / (float)RunState.XpToNext, 0f, true);
    }

    // ================= Построение =================
    void Build()
    {
        canvas = UIKit.CreateCanvas(transform, "HUD Canvas", 100).transform;
        BuildTop();
        BuildBottom();
        centerText = UIKit.Label(canvas, "", 18, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 26), new Vector2(300, 26));
        hintText = UIKit.Label(canvas, "", 9, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(300, 14));
    }

    // ---------- верх ----------
    Image biomeIcon, modIcon;
    Text biomeTitle, wagonText, modText;
    UIKit.Panel biomePanel, wagonPanel;

    void BuildTop()
    {
        biomePanel = UIKit.MakePanel(canvas, "Biome", new Vector2(0f, 1f), new Vector2(3, -3), new Vector2(88, 24), UIKit.Border, UIKit.Fill);
        biomeIcon = UIKit.Icon(biomePanel.Content, "Icon", null, new Vector2(0f, 1f), new Vector2(3, -3));
        biomeTitle = UIKit.Label(biomePanel.Content, "", 8, UIKit.Text, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(17, -1), new Vector2(68, 11));
        waveText = UIKit.Label(biomePanel.Content, "", 7, UIKit.TextDim, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(17, -11), new Vector2(68, 10));

        wagonPanel = UIKit.MakePanel(canvas, "Wagon", new Vector2(1f, 1f), new Vector2(-3, -3), new Vector2(84, 24), UIKit.Border, UIKit.Fill);
        wagonText = UIKit.Label(wagonPanel.Content, "", 9, UIKit.Text, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(-3, -1), new Vector2(76, 12));
        modIcon = UIKit.Icon(wagonPanel.Content, "ModIcon", null, new Vector2(0f, 0f), new Vector2(2, 1));
        modText = UIKit.Label(wagonPanel.Content, "", 7, UIKit.TextDim, TextAnchor.LowerRight, new Vector2(1f, 0f), new Vector2(-3, 1), new Vector2(66, 10));
    }

    void RefreshTop()
    {
        var type = RunState.CurrentType ?? WagonCatalog.TypeForScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        biomeTitle.text = (type != null ? type.title : TrainRoute.CurrentTitle).ToUpperInvariant();
        SetIcon(biomeIcon, RunArt.Sprite(type != null ? type.icon : null));
        if (type != null) biomePanel.border.color = Color.Lerp(UIKit.Border, type.tint, 0.5f);

        wagonText.text = $"ВАГОН {RunState.WagonNumber:00}";
        var mod = RunState.Modifier;
        modText.text = mod.title;
        modText.color = mod.id == "calm" ? UIKit.TextDim : (mod.positive ? UIKit.Good : UIKit.Bad);
        SetIcon(modIcon, RunArt.Sprite(mod.icon));
    }

    static void SetIcon(Image img, Sprite s)
    {
        img.sprite = s;
        img.color = s != null ? Color.white : new Color(1, 1, 1, 0);
        if (s != null) img.rectTransform.sizeDelta = s.rect.size;
    }

    // ---------- низ ----------
    UIKit.Bar manaBar, xpBar;
    Text manaText, levelText, xpText;
    Image manaIcon;
    RectTransform heartRoot;
    Image heartFill, heartEmptyImg;
    Text heartText;
    float heartPunch, manaFlash, xpFlash, levelFlash;

    Vector2 manaIconBase = new Vector2(6f, 0f), heartBase = new Vector2(0f, 4f);

    void BuildBottom()
    {
        var packFrame = RunArt.Sprite("hud_frame");
        if (packFrame != null) { BuildBottomPack(packFrame); return; }
        var panel = UIKit.MakePanel(canvas, "BottomPanel", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(400, PanelHeight), UIKit.Border, UIKit.Fill);
        panel.root.anchorMin = new Vector2(0f, 0f);
        panel.root.anchorMax = new Vector2(1f, 0f);
        panel.root.offsetMin = new Vector2(-2f, -2f);
        panel.root.offsetMax = new Vector2(2f, PanelHeight - 2f);
        var c = panel.Content;

        // Мана: слева
        manaIcon = UIKit.Icon(c, "ManaIcon", RunArt.Sprite("hud_mana"), new Vector2(0f, 0.5f), new Vector2(6, 0));
        UIKit.Label(c, "МАНА", 7, UIKit.Mana, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(20, -2), new Vector2(40, 10));
        manaText = UIKit.Label(c, "", 7, UIKit.Text, TextAnchor.UpperRight, new Vector2(0f, 1f), new Vector2(51, -2), new Vector2(60, 10));
        manaBar = UIKit.MakeBar(c, new Vector2(0f, 0f), new Vector2(19, 3), 88, 5, 10, UIKit.Mana, UIKit.ManaDark);

        // Опыт: справа
        var gem = UIKit.Icon(c, "XpGem", RunArt.Sprite("xp_gem"), new Vector2(1f, 0.5f), new Vector2(-7, 0));
        if (gem.sprite == null) gem.enabled = false;
        var xpLabel = UIKit.Label(c, "ОПЫТ", 7, UIKit.Xp, TextAnchor.UpperLeft, new Vector2(1f, 1f), new Vector2(-109, -2), new Vector2(40, 10));
        xpLabel.rectTransform.pivot = new Vector2(0f, 1f);
        levelText = UIKit.Label(c, "", 8, UIKit.Text, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(-18, -1), new Vector2(60, 11));
        // На одной строке с «ОПЫТ» и «МАНА» — ниже его закрывала полоса опыта
        xpText = UIKit.Label(c, "", 8, UIKit.TextDim, TextAnchor.UpperCenter, new Vector2(1f, 1f), new Vector2(-50, -2), new Vector2(40, 10));
        xpBar = UIKit.MakeBar(c, new Vector2(1f, 0f), new Vector2(-17, 3), 88, 5, 8, UIKit.Xp, UIKit.XpDark);

        // Сердце: в центре, рамка выступает над панелью
        heartRoot = UIKit.Rect(canvas, "Heart", new Vector2(0.5f, 0f), new Vector2(0, 4), new Vector2(34, 34));
        var frameSprite = RunArt.Sprite("hud_heart_frame");
        if (frameSprite != null) UIKit.Icon(heartRoot, "Frame", frameSprite, new Vector2(0.5f, 0.5f), Vector2.zero);
        else UIKit.MakePanel(heartRoot, "Frame", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 30), UIKit.Border, UIKit.Fill);
        var full = RunArt.Sprite("hud_heart_big");
        var empty = RunArt.Sprite("hud_heart_big_empty");
        heartEmptyImg = UIKit.Icon(heartRoot, "Empty", empty, new Vector2(0.5f, 0.5f), new Vector2(0, 1));
        heartFill = UIKit.Icon(heartRoot, "Full", full, new Vector2(0.5f, 0.5f), new Vector2(0, 1));
        if (full == null) { heartFill.sprite = null; heartFill.rectTransform.sizeDelta = new Vector2(20, 19); }
        heartFill.type = Image.Type.Filled;
        heartFill.fillMethod = Image.FillMethod.Vertical;
        heartFill.fillOrigin = (int)Image.OriginVertical.Bottom;
        heartText = UIKit.Label(heartRoot, "", 7, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0, -2), new Vector2(30, 9));
    }

    /// <summary>
    /// Нижняя панель из набора train-hell-art-16px: рамка 320×34 с двумя ячейками полос
    /// (мана x 39..136, опыт x 183..281, высота 7..18 снизу) и медальоном с сердцем по центру.
    /// </summary>
    void BuildBottomPack(Sprite frameSprite)
    {
        var frame = UIKit.Icon(canvas, "BottomFrame", frameSprite, new Vector2(0.5f, 0f), Vector2.zero);
        var f = frame.rectTransform;

        manaBar = SlotBar(f, 39f, 94f, 10, UIKit.Mana, UIKit.ManaDark);
        xpBar = SlotBar(f, 183f, 95f, 8, UIKit.Xp, UIKit.XpDark);

        manaIconBase = new Vector2(19f, 5f);
        manaIcon = UIKit.Icon(f, "ManaIcon", RunArt.Sprite("hud_mana"), Vector2.zero, manaIconBase);
        var gem = UIKit.Icon(f, "XpGem", RunArt.Sprite("xp_gem"), new Vector2(1f, 0f), new Vector2(-19f, 5f));
        if (gem.sprite == null) gem.enabled = false;

        // Подписи — над ячейками, по бокам от медальона
        UIKit.Label(f, "МАНА", 7, UIKit.Mana, TextAnchor.LowerLeft, Vector2.zero, new Vector2(40f, 23f), new Vector2(40f, 10f));
        manaText = UIKit.Label(f, "", 7, UIKit.Text, TextAnchor.LowerRight, Vector2.zero, new Vector2(77f, 23f), new Vector2(60f, 10f));
        UIKit.Label(f, "ОПЫТ", 7, UIKit.Xp, TextAnchor.LowerLeft, Vector2.zero, new Vector2(184f, 23f), new Vector2(40f, 10f));
        xpText = UIKit.Label(f, "", 8, UIKit.TextDim, TextAnchor.LowerCenter, Vector2.zero, new Vector2(212f, 23f), new Vector2(40f, 10f));
        levelText = UIKit.Label(f, "", 8, UIKit.Text, TextAnchor.LowerRight, Vector2.zero, new Vector2(221f, 23f), new Vector2(60f, 11f));

        // Сердце — в медальоне рамки
        heartBase = Vector2.zero;
        heartRoot = UIKit.Rect(f, "Heart", new Vector2(0.5f, 0f), heartBase, new Vector2(34, 34));
        var full = RunArt.Sprite("hud_heart_big");
        var empty = RunArt.Sprite("hud_heart_big_empty");
        heartEmptyImg = UIKit.Icon(heartRoot, "Empty", empty, new Vector2(0.5f, 0.5f), new Vector2(0, 1));
        heartFill = UIKit.Icon(heartRoot, "Full", full, new Vector2(0.5f, 0.5f), new Vector2(0, 1));
        if (full == null) { heartFill.sprite = null; heartFill.rectTransform.sizeDelta = new Vector2(20, 19); }
        heartFill.type = Image.Type.Filled;
        heartFill.fillMethod = Image.FillMethod.Vertical;
        heartFill.fillOrigin = (int)Image.OriginVertical.Bottom;
        heartText = UIKit.Label(heartRoot, "", 7, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 1), new Vector2(30, 9));
    }

    /// <summary>Полоса внутри ячейки рамки: своя обводка UIKit скрыта, видна только заливка.</summary>
    static UIKit.Bar SlotBar(RectTransform frame, float x, float width, int segments, Color color, Color dark)
    {
        var bar = UIKit.MakeBar(frame, Vector2.zero, new Vector2(x, 7f), width, 8f, segments, color, dark);
        bar.root.GetComponent<Image>().enabled = false;
        bar.back.transform.parent.GetComponent<Image>().enabled = false;
        return bar;
    }

    // ---------- заклинания (сверху по центру) ----------
    SpellCaster caster;
    RectTransform spellBar;
    readonly List<UIKit.Panel> spellSlots = new List<UIKit.Panel>();
    Text spellNameText;

    void BuildSpellBar()
    {
        if (spellBar != null) Destroy(spellBar.gameObject);
        spellSlots.Clear();
        spellBar = UIKit.Rect(canvas, "SpellBar", new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(10, 20));
        int n = caster.spells.Count;
        const float slot = 20f, gap = 2f;
        float width = n * slot + (n - 1) * gap;
        for (int i = 0; i < n; i++)
        {
            var spell = caster.spells[i];
            var p = UIKit.MakePanel(spellBar, "Slot" + i, new Vector2(0.5f, 1f), new Vector2(-width * 0.5f + slot * 0.5f + i * (slot + gap), 0f), new Vector2(slot, slot), UIKit.BorderDim, UIKit.Fill);
            Sprite icon = spell != null ? (spell.icon != null ? spell.icon : (spell.loopFrames != null && spell.loopFrames.Length > 0 ? spell.loopFrames[0] : null)) : null;
            var img = UIKit.Icon(p.Content, "Icon", icon, new Vector2(0.5f, 0.5f), Vector2.zero);
            if (icon != null && icon.rect.width > 16) img.rectTransform.sizeDelta = new Vector2(16, 16);
            // Уровень заклинания — точки снизу
            var owned = RunState.Started && i < RunState.Spells.Count ? RunState.Spells[i] : null;
            int level = owned != null ? owned.level : 1;
            for (int l = 0; l < level; l++)
                UIKit.Image(p.root, "Pip", new Vector2(0.5f, 0f), new Vector2((l - (level - 1) * 0.5f) * 4f, -1f), new Vector2(3, 2), UIKit.Gold);
            if (n > 1) UIKit.Label(p.root, (i + 1).ToString(), 6, UIKit.TextDim, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(1, 0), new Vector2(8, 8));
            spellSlots.Add(p);
        }
        if (spellNameText == null)
            spellNameText = UIKit.Label(canvas, "", 7, UIKit.Text, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -25), new Vector2(160, 10));
        OnActiveSpellChanged(caster.ActiveIndex);
        bossOffset = n > 1 ? -36f : n == 1 ? -27f : -6f;
    }

    void OnActiveSpellChanged(int index)
    {
        for (int i = 0; i < spellSlots.Count; i++)
        {
            bool on = i == index;
            spellSlots[i].border.color = on ? UIKit.Gold : UIKit.BorderDim;
            spellSlots[i].fill.color = on ? UIKit.FillLight : UIKit.Fill;
            spellSlots[i].root.anchoredPosition = new Vector2(spellSlots[i].root.anchoredPosition.x, on ? -1f : 0f);
        }
        var spell = caster != null ? caster.ActiveSpell : null;
        if (spellNameText != null) spellNameText.text = spell != null && caster.spells.Count > 1 ? spell.displayName : "";
    }

    // ---------- полоска босса ----------
    RectTransform bossFill;
    GameObject bossBar;
    Text bossName;
    float bossOffset = -34f;
    const float BossBarWidth = 120f;

    void UpdateBossBar()
    {
        Enemy boss = null;
        foreach (var e in Enemy.All)
            if (e.IsAlive && e.Definition.phaseTwoAt > 0f) { boss = e; break; }
        if (boss == null) { if (bossBar != null) bossBar.SetActive(false); return; }
        if (bossBar == null)
        {
            var p = UIKit.MakePanel(canvas, "BossBar", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(BossBarWidth + 4, 8), UIKit.Border, new Color(0.08f, 0.06f, 0.11f, 0.9f));
            bossBar = p.root.gameObject;
            bossFill = UIKit.Image(p.Content, "Fill", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(BossBarWidth, 4), new Color(0.85f, 0.3f, 0.35f)).rectTransform;
            bossName = UIKit.Label(p.root, "", 7, UIKit.Text, TextAnchor.UpperCenter, new Vector2(0.5f, 0f), new Vector2(0, -1), new Vector2(200, 9));
            bossName.rectTransform.pivot = new Vector2(0.5f, 1f);
        }
        bossBar.SetActive(true);
        ((RectTransform)bossBar.transform).anchoredPosition = new Vector2(0f, bossOffset);
        bossName.text = boss.InPhaseTwo ? boss.Definition.displayName + " — в ярости!" : boss.Definition.displayName;
        bossFill.sizeDelta = new Vector2(Mathf.Round(BossBarWidth * Mathf.Clamp01(boss.Health / boss.MaxHealth)), 4f);
    }

    // ================= Обновление =================
    int hearts = 5, maxHearts = 5;

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;
        UpdateBossBar();

        // Пока открыто меню выбора, верхние плашки прячутся — под заголовком меню не будет каши
        bool menu = GameMenus.Blocking;
        biomePanel.root.gameObject.SetActive(!menu);
        wagonPanel.root.gameObject.SetActive(!menu);
        if (spellBar != null) spellBar.gameObject.SetActive(!menu);
        if (spellNameText != null) spellNameText.enabled = !menu;

        // Мана
        manaBar.Set(RunState.Mana / Mathf.Max(1f, RunState.MaxMana), dt);
        manaText.text = $"{Mathf.FloorToInt(RunState.Mana)}/{Mathf.RoundToInt(RunState.MaxMana)}";
        manaFlash -= dt;
        bool flashOn = manaFlash > 0f && Mathf.Repeat(now * 10f, 1f) < 0.5f;
        manaBar.back.color = flashOn ? new Color(0.55f, 0.15f, 0.2f) : UIKit.ManaDark;
        manaText.color = flashOn ? UIKit.Bad : UIKit.Text;
        if (manaIcon.sprite != null) manaIcon.rectTransform.anchoredPosition = manaIconBase + new Vector2(0f, Mathf.Round(Mathf.Sin(now * 2.5f)));

        // Опыт
        xpBar.Set(RunState.Xp / (float)RunState.XpToNext, dt);
        xpFlash -= dt;
        levelFlash -= dt;
        xpBar.back.color = levelFlash > 0f && Mathf.Repeat(now * 8f, 1f) < 0.5f ? new Color(0.6f, 0.45f, 0.2f) : UIKit.XpDark;
        levelText.color = levelFlash > 0f ? UIKit.Gold : UIKit.Text;
        levelText.rectTransform.localScale = Vector3.one * (1f + Mathf.Max(0f, levelFlash - 0.6f) * 0.8f);
        xpBar.fill.color = xpFlash > 0f ? Color.Lerp(UIKit.Xp, Color.white, xpFlash * 3f) : UIKit.Xp;

        // Сердце: удар — «пульс» и дрожь, последнее сердце тревожно бьётся
        heartPunch = Mathf.Max(0f, heartPunch - dt * 3.5f);
        float beat = hearts == 1 && !gameOver
            ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(now * 7f)), 8f) * 0.12f
            : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(now * 2.2f)), 12f) * 0.04f;
        float s = 1f + heartPunch * 0.35f + beat;
        heartFill.rectTransform.localScale = heartEmptyImg.rectTransform.localScale = new Vector3(s, s, 1f);
        Vector2 shake = heartPunch > 0.5f ? new Vector2(Random.Range(-1, 2), Random.Range(-1, 2)) : Vector2.zero;
        heartRoot.anchoredPosition = heartBase + shake;
        float target = maxHearts > 0 ? hearts / (float)maxHearts : 0f;
        heartFill.fillAmount = Mathf.MoveTowards(heartFill.fillAmount, target, dt * 2f);
        heartFill.color = heartFill.sprite == null ? UIKit.Bad : (heartPunch > 0.6f ? new Color(2f, 2f, 2f) : Color.white);

        // Сообщения
        if (centerTimer > 0f)
        {
            centerTimer -= Time.deltaTime;
            if (centerTimer <= 0f && !gameOver) centerText.text = "";
        }

        if (gameOver)
        {
            bool restart = (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                        || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
            if (restart) TrainRoute.RestartRun();
        }
    }

    // ================= События =================
    void OnHeartsChanged(int current, int max)
    {
        if (current < hearts) heartPunch = 1f;
        hearts = current;
        maxHearts = max;
        heartText.text = $"{current}/{max}";
    }

    void OnXpChanged()
    {
        levelText.text = $"УР. {RunState.Level}";
        xpText.text = $"{RunState.Xp}/{RunState.XpToNext}";
    }

    void OnLeveledUp(int level) { levelFlash = 1.2f; xpBar.Set(0f, 0f, true); }
    void OnGem() => xpFlash = 0.25f;
    void OnManaEmpty() => manaFlash = 0.6f;

    void OnWaveStarted(int index, int total)
    {
        waveText.text = $"Волна {index + 1}/{total}";
        ShowCenter($"Волна {index + 1}", 1.2f);
    }

    void OnCleared()
    {
        if (gameOver) return;
        waveText.text = "Зачищено";
        bool hasNext = TrainRoute.CurrentIndex >= 0 && !TrainRoute.IsLastWagon;
        if (hasNext)
        {
            ShowCenter("Вагон зачищен!", 2f);
            hintText.text = "Дверь открыта — идите направо →";
            return;
        }
        gameOver = true;
        centerText.text = TrainRoute.IsLastWagon ? "Поезд остановлен!" : "Вагон зачищен!";
        hintText.text = $"Победа! Уровень мага: {RunState.Level}.  R — новый забег";
    }

    void OnDied()
    {
        gameOver = true;
        centerText.text = "Вы погибли";
        hintText.text = $"Вагон {RunState.WagonNumber}, уровень {RunState.Level}.  R — новый забег";
    }

    void ShowCenter(string text, float time)
    {
        if (gameOver) return;
        centerText.text = text;
        centerTimer = time;
    }
}
