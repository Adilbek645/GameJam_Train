using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Интерфейс забега (строится кодом, 320×180):
///   сверху слева — тип вагона и волна, сверху справа — номер вагона и модификатор,
///   сверху по центру — полоска босса,
///   снизу панель: слева пуля и найденные улучшения, в центре сердце в медальоне, справа путь по поезду.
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
    Text waveText, centerText, resultText;
    float centerTimer;
    bool gameOver;

    /// <summary>Показан экран конца забега (победа или смерть): Esc ведёт в главное меню, а не в паузу.</summary>
    public static bool EndScreenShown { get; private set; }
    UIKit.Panel restartButton, menuButton;
    float endShownAt;

    void Awake()
    {
        EndScreenShown = false;
        Build();
    }

    void OnEnable()
    {
        WaveSpawner.WaveStarted += OnWaveStarted;
        WaveSpawner.AllWavesCleared += OnCleared;
        Loadout.Added += OnUpgrade;
    }

    void OnDisable()
    {
        WaveSpawner.WaveStarted -= OnWaveStarted;
        WaveSpawner.AllWavesCleared -= OnCleared;
        Loadout.Added -= OnUpgrade;
        if (hp != null) { hp.HeartsChanged -= OnHeartsChanged; hp.Died -= OnDied; }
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
        RefreshTop();
        RefreshBullet();
        trainBar.Set(TrainProgress, 0f, true);
    }

    // ================= Построение =================
    void Build()
    {
        canvas = UIKit.CreateCanvas(transform, "HUD Canvas", 100).transform;
        BuildTop();
        BuildBottom();
        centerText = UIKit.Label(canvas, "", 18, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 26), new Vector2(300, 26));
        resultText = UIKit.Label(canvas, "", 9, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(300, 14));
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

        wagonText.text = $"CLASS {RunState.ClassIndex + 1}/{RunState.ClassesPerRun}";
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
    UIKit.Bar bulletBar, trainBar;
    Text bulletText, carText;
    Image squareIcon;
    RectTransform heartRoot;
    Image heartFill, heartEmptyImg;
    Text heartText;
    float heartPunch, upgradeFlash;

    Vector2 squareIconBase = new Vector2(6f, 0f), heartBase = new Vector2(0f, 4f);

    void BuildBottom()
    {
        // Рамка из набора — в «цифровой» палитре, как вагоны
        var packFrame = DigitalSkin.Recolor(RunArt.Sprite("hud_frame"), new Color(0.45f, 0.8f, 1f), DigitalSkin.Mode.Wall);
        if (packFrame != null) { BuildBottomPack(packFrame); return; }
        var panel = UIKit.MakePanel(canvas, "BottomPanel", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(400, PanelHeight), UIKit.Border, UIKit.Fill);
        panel.root.anchorMin = new Vector2(0f, 0f);
        panel.root.anchorMax = new Vector2(1f, 0f);
        panel.root.offsetMin = new Vector2(-2f, -2f);
        panel.root.offsetMax = new Vector2(2f, PanelHeight - 2f);
        var c = panel.Content;

        // Пуля: слева — квадрат и символы улучшений
        squareIcon = UIKit.Icon(c, "Square", ShapeArt.Square(0, false, 0), new Vector2(0f, 0.5f), new Vector2(4, 0));
        UIKit.Label(c, "BULLET", 7, UIKit.Mana, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(20, -2), new Vector2(60, 10));
        bulletText = UIKit.Label(c, "", 8, UIKit.Text, TextAnchor.LowerLeft, new Vector2(0f, 0f), new Vector2(20, 2), new Vector2(96, 11));
        bulletText.supportRichText = true;
        bulletText.horizontalOverflow = HorizontalWrapMode.Overflow;

        // Путь по поезду: справа
        UIKit.Icon(c, "Chest", ShapeArt.Chest(Rarity.Common, false), new Vector2(1f, 0.5f), new Vector2(-3, 0));
        var label = UIKit.Label(c, "TRAIN", 7, UIKit.Xp, TextAnchor.UpperLeft, new Vector2(1f, 1f), new Vector2(-109, -2), new Vector2(40, 10));
        label.rectTransform.pivot = new Vector2(0f, 1f);
        carText = UIKit.Label(c, "", 8, UIKit.Text, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(-22, -1), new Vector2(60, 11));
        trainBar = UIKit.MakeBar(c, new Vector2(1f, 0f), new Vector2(-21, 3), 88, 5, RunState.CarsPerClass, UIKit.Xp, UIKit.XpDark);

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

        // Левая ячейка — символы улучшений пули, правая — путь по поезду
        bulletBar = SlotBar(f, 39f, 94f, 1, UIKit.Mana, new Color(0.05f, 0.045f, 0.09f, 1f));
        bulletBar.Set(0f, 0f, true);
        bulletText = UIKit.Label(f, "", 8, UIKit.Text, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(41f, 7f), new Vector2(94f, 10f));
        bulletText.supportRichText = true;
        bulletText.horizontalOverflow = HorizontalWrapMode.Overflow;
        trainBar = SlotBar(f, 183f, 95f, RunState.CarsPerClass, UIKit.Xp, UIKit.XpDark);

        squareIconBase = new Vector2(19f, 6f);
        squareIcon = UIKit.Icon(f, "Square", ShapeArt.Square(0, false, 0), Vector2.zero, squareIconBase);
        UIKit.Icon(f, "Chest", ShapeArt.Chest(Rarity.Common, false), new Vector2(1f, 0f), new Vector2(-19f, 5f));

        // Подписи — над ячейками, по бокам от медальона
        UIKit.Label(f, "BULLET", 7, UIKit.Mana, TextAnchor.LowerLeft, Vector2.zero, new Vector2(40f, 23f), new Vector2(60f, 10f));
        UIKit.Label(f, "TRAIN", 7, UIKit.Xp, TextAnchor.LowerLeft, Vector2.zero, new Vector2(184f, 23f), new Vector2(40f, 10f));
        carText = UIKit.Label(f, "", 8, UIKit.Text, TextAnchor.LowerRight, Vector2.zero, new Vector2(221f, 23f), new Vector2(60f, 11f));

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

    // ---------- полоска босса ----------
    // Сверху по центру, в рамке, нарисованной под задачу (BossBarArt): крылья-орнамент по бокам,
    // медальон с маленькой фигурой босса над серединой, слева над полоской — фаза, справа — формула,
    // под полоской — имя. Пока босс жив, плашки класса и вагона прячутся — рамка шире их промежутка.
    // Заполняется после плашки появления (BossIntro), «призрак» показывает снятый урон,
    // золотая засечка — порог второй фазы, при ударе полоска вспыхивает и рамка вздрагивает.
    const float BossBarWidth = BossBarArt.BarWidth, BossBarHeight = BossBarArt.BarHeight;
    GameObject bossBar;
    RectTransform bossBarRoot, bossFill, bossGhost, bossShine, phaseTick, bossMiniRt;
    Image bossFillImg, bossFrame, bossMini;
    Text bossName, bossFormula, bossPhase;
    Enemy bossShown;
    float bossFillShown, bossGhostShown, bossLastHealth, bossHitFlash, bossGhostHold, bossAppear;
    Color bossColor = UIKit.Bad;
    CanvasGroup bossGroup;
    float bossAlpha = 1f;
    static readonly Vector3[] corners = new Vector3[4];
    bool BossBarUp => bossBar != null && bossBar.activeSelf;
    Image endDim;

    void BuildBossBar()
    {
        const int W = BossBarArt.W, H = BossBarArt.H;
        bossBarRoot = UIKit.Rect(canvas, "BossBar", new Vector2(0.5f, 1f), new Vector2(0, -2), new Vector2(W, H + 12));
        bossBar = bossBarRoot.gameObject;
        bossGroup = bossBar.AddComponent<CanvasGroup>();
        bossGroup.blocksRaycasts = false;
        bossFrame = UIKit.Image(bossBarRoot, "Frame", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(W, H), Color.white);

        // Жёлоб: левый верхний угол полоски внутри рамки (рисунок считается снизу, холст — сверху)
        float top = H - (BossBarArt.BarY + BossBarArt.BarHeight);
        var trough = UIKit.Rect(bossBarRoot, "Trough", new Vector2(0f, 1f), new Vector2(BossBarArt.BarLeft, -top), new Vector2(BossBarWidth, BossBarHeight));
        var left = new Vector2(0f, 0.5f);
        bossGhost = UIKit.Image(trough, "Ghost", left, Vector2.zero, new Vector2(0, BossBarHeight), new Color(1f, 0.88f, 0.62f, 0.9f)).rectTransform;
        bossFillImg = UIKit.Image(trough, "Fill", left, Vector2.zero, new Vector2(0, BossBarHeight), UIKit.Bad);
        bossFill = bossFillImg.rectTransform;
        bossShine = UIKit.Image(trough, "Shine", new Vector2(0f, 1f), Vector2.zero, new Vector2(0, 1), new Color(1f, 1f, 1f, 0.35f)).rectTransform;
        for (int i = 1; i < 10; i++)
            UIKit.Image(trough, "Tick", left, new Vector2(Mathf.Round(BossBarWidth * i / 10f), 0f), new Vector2(1, BossBarHeight), new Color(0f, 0f, 0f, 0.35f));
        phaseTick = UIKit.Image(trough, "PhaseTick", left, new Vector2(BossBarWidth * 0.5f, 0f), new Vector2(1, BossBarHeight + 4), UIKit.Gold).rectTransform;

        // Медальон: фигура босса по центру круга
        bossMini = UIKit.Image(bossBarRoot, "Boss", new Vector2(0.5f, 1f), new Vector2(0, -(H - BossBarArt.EmblemY) + 8), new Vector2(16, 16), Color.white);
        bossMiniRt = bossMini.rectTransform;
        bossMiniRt.pivot = new Vector2(0.5f, 0.5f);

        // Над полоской: слева фаза, справа формула (между ними медальон); под полоской — имя
        float above = top - 10f;
        float side = W * 0.5f - BossBarArt.BarLeft - BossBarArt.EmblemR - 4;
        bossPhase = UIKit.Label(bossBarRoot, "", 8, UIKit.TextDim, TextAnchor.LowerLeft, new Vector2(0f, 1f), new Vector2(BossBarArt.BarLeft + 1, -above), new Vector2(side, 10));
        bossFormula = UIKit.Label(bossBarRoot, "", 8, UIKit.TextDim, TextAnchor.LowerRight, new Vector2(1f, 1f), new Vector2(-(BossBarArt.BarLeft + 1), -above), new Vector2(side, 10));
        bossName = UIKit.Label(bossBarRoot, "", 8, UIKit.Gold, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -(top + BossBarHeight + 2)), new Vector2(BossBarWidth, 10));
    }

    void UpdateBossBar()
    {
        float dt = Time.unscaledDeltaTime;
        Enemy boss = null;
        foreach (var e in Enemy.All)
            if (e.IsAlive && e.Definition.phaseTwoAt > 0f) { boss = e; break; }
        if (boss == null) { if (bossBar != null) bossBar.SetActive(false); bossShown = null; return; }
        if (bossBar == null) BuildBossBar();

        if (boss != bossShown)
        {
            // Новый босс: своя рамка и фигура; полоска пустая и заполняется, когда уходит плашка появления
            bossShown = boss;
            bossFillShown = bossGhostShown = 0f;
            bossLastHealth = boss.Health;
            bossAppear = 0f;
            string id = boss.Definition.name.StartsWith("boss_") ? boss.Definition.name.Substring(5) : "";
            var problem = ShapeBestiary.GetProblem(id);
            bossColor = problem != null && problem.spec != null ? problem.spec.color : UIKit.Bad;
            if (problem != null && problem.spec != null)
            {
                bossFrame.sprite = BossBarArt.Frame(problem);
                var mini = BossBarArt.Mini(problem);
                bossMini.sprite = mini;
                bossMiniRt.sizeDelta = mini.rect.size;
            }
            bossName.text = boss.Definition.displayName.ToUpperInvariant();
            UIKit.Fit(bossName);
            bossFormula.text = ShapeBestiary.FormulaOf(boss.Definition);
        }
        bool hideForMenu = GameMenus.Blocking || gameOver; // на экране конца забега полоска не нужна
        bossBar.SetActive(!hideForMenu);
        if (hideForMenu) return;

        // Появление: после плашки — выезд сверху и заполнение за 1.1 с
        bool waiting = BossIntro.Showing;
        if (!waiting) bossAppear = Mathf.Min(1f, bossAppear + dt / 1.1f);
        float drop = UIKit.EaseOutBack(Mathf.Clamp01(bossAppear * 3f));
        float hp = Mathf.Clamp01(boss.Health / Mathf.Max(1f, boss.MaxHealth));
        float target = Mathf.Min(hp, UIKit.EaseOutCubic(bossAppear));

        // Удар: вспышка полоски и дрожь рамки; «призрак» держится 0.35 с, потом догоняет
        if (boss.Health < bossLastHealth - 0.01f && bossAppear >= 1f) { bossHitFlash = 0.08f; bossGhostHold = 0.35f; }
        bossLastHealth = boss.Health;
        bossHitFlash -= dt;
        bossGhostHold -= dt;
        bossFillShown = target;
        if (bossAppear < 1f || bossGhostShown < bossFillShown) bossGhostShown = bossFillShown;
        else if (bossGhostHold <= 0f) bossGhostShown = Mathf.MoveTowards(bossGhostShown, bossFillShown, dt * 0.45f);

        Vector2 shake = bossHitFlash > 0f ? new Vector2(Random.Range(-1, 2), Random.Range(-1, 2)) : Vector2.zero;
        bossBarRoot.anchoredPosition = new Vector2(0f, Mathf.Round(Mathf.Lerp(56f, -2f, drop))) + shake;

        bool phaseTwo = boss.InPhaseTwo;
        float now = Time.unscaledTime;
        Color fill = phaseTwo ? Color.Lerp(bossColor, new Color(1f, 0.2f, 0.75f), 0.6f) : bossColor;
        if (phaseTwo || hp < 0.25f) fill = Color.Lerp(fill, Color.white, Mathf.PingPong(now * (hp < 0.25f ? 4f : 2f), 1f) * 0.3f);
        bossFillImg.color = bossHitFlash > 0f ? Color.white : fill;
        // Вторая фаза: рамка тлеет пурпурным, фигура в медальоне подрагивает
        bossFrame.color = phaseTwo ? Color.Lerp(Color.white, new Color(1f, 0.55f, 0.85f), Mathf.PingPong(now * 2f, 1f) * 0.6f) : Color.white;
        float bob = phaseTwo ? Mathf.Round(Mathf.Sin(now * 14f)) : Mathf.Round(Mathf.Sin(now * 3f) * 0.6f);
        bossMiniRt.anchoredPosition = new Vector2(phaseTwo ? Random.Range(-1, 2) : 0f, -(BossBarArt.H - BossBarArt.EmblemY) + bob);
        bossFill.sizeDelta = new Vector2(Mathf.Round(BossBarWidth * bossFillShown), BossBarHeight);
        bossGhost.sizeDelta = new Vector2(Mathf.Round(BossBarWidth * bossGhostShown), BossBarHeight);
        bossShine.sizeDelta = new Vector2(bossFill.sizeDelta.x, 1f);
        phaseTick.gameObject.SetActive(!phaseTwo && boss.Definition.phaseTwoAt > 0f);
        phaseTick.anchoredPosition = new Vector2(Mathf.Round(BossBarWidth * boss.Definition.phaseTwoAt), 0f);
        bossPhase.text = phaseTwo ? "PHASE II" : "PHASE I";
        bossPhase.color = phaseTwo ? Color.Lerp(UIKit.Bad, Color.white, Mathf.PingPong(now * 2f, 1f) * 0.4f) : UIKit.TextDim;
        bossName.color = phaseTwo ? Color.Lerp(UIKit.Gold, UIKit.Bad, Mathf.PingPong(now * 2f, 1f)) : UIKit.Gold;

        // Полоска висит над верхом вагона: если под ней игрок или сам босс — бледнеет, чтобы их было видно
        bossAlpha = Mathf.MoveTowards(bossAlpha, BossBarCovers(boss) ? 0.3f : 1f, dt * 6f);
        bossGroup.alpha = bossAlpha;
    }

    /// <summary>Игрок или босс на экране под полоской (с запасом в 10 px)?</summary>
    bool BossBarCovers(Enemy boss)
    {
        var cam = Camera.main;
        if (cam == null) return false;
        bossBarRoot.GetWorldCorners(corners); // холст поверх экрана — углы уже в пикселях экрана
        var rect = Rect.MinMaxRect(corners[0].x - 10f, corners[0].y - 10f, corners[2].x + 10f, corners[2].y + 10f);
        var p = PlayerHealth.Instance;
        if (p != null && rect.Contains(cam.WorldToScreenPoint(p.HitCenter))) return true;
        return boss != null && rect.Contains(cam.WorldToScreenPoint(boss.transform.position));
    }

    // ================= Обновление =================
    int hearts = 5, maxHearts = 5;

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;
        UpdateBossBar();

        // Пока открыто меню выбора, верхние плашки прячутся — под заголовком меню не будет каши
        // и пока босс жив — его рамка шире промежутка между плашками
        bool menu = GameMenus.Blocking;
        biomePanel.root.gameObject.SetActive(!menu && !BossBarUp);
        wagonPanel.root.gameObject.SetActive(!menu && !BossBarUp);

        // Пуля: новое улучшение — символы вспыхивают, квадрат подпрыгивает
        upgradeFlash = Mathf.Max(0f, upgradeFlash - dt);
        if (squareIcon != null)
            squareIcon.rectTransform.anchoredPosition = squareIconBase + new Vector2(0f, upgradeFlash > 0f ? Mathf.Round(upgradeFlash * 6f) : 0f);
        if (bulletText != null) bulletText.color = upgradeFlash > 0f && Mathf.Repeat(now * 10f, 1f) < 0.5f ? Color.white : UIKit.Text;
        trainBar.Set(TrainProgress, dt);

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
            if (restartButton == null && !VictoryEnding.Playing) ShowEndButtons(); // после победы — сначала концовка
            if (endDim != null) endDim.color = new Color(0f, 0f, 0f, Mathf.MoveTowards(endDim.color.a, 0.55f, dt * 1.5f));
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool restart = (kb != null && kb.rKey.wasPressedThisFrame) || (pad != null && pad.startButton.wasPressedThisFrame);
            bool toMenu = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
            bool ready = Time.unscaledTime - endShownAt > 0.4f; // не нажать случайно тем же кликом
            if (ready && UIKit.Click)
            {
                if (UIKit.MouseOver(restartButton.root)) restart = true;
                if (UIKit.MouseOver(menuButton.root)) toMenu = true;
            }
            restartButton.fill.color = UIKit.MouseOver(restartButton.root) ? UIKit.FillLight : UIKit.Fill;
            menuButton.fill.color = UIKit.MouseOver(menuButton.root) ? UIKit.FillLight : UIKit.Fill;
            if (ready && restart) TrainRoute.RestartRun();
            else if (ready && toMenu) { Sfx.Play("ui_confirm"); MainMenu.LoadMainMenu(); }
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

    /// <summary>Сколько пройдено поезда: вагоны до локомотива и сам локомотив.</summary>
    static float TrainProgress => Mathf.Clamp01((RunState.CarInClass - 1) / (float)RunState.CarsPerClass);

    void OnUpgrade(MathUpgrade u)
    {
        RefreshBullet();
        upgradeFlash = 0.8f;
    }

    /// <summary>Символы найденных улучшений цветом их редкости; не влезают — показываются последние.</summary>
    void RefreshBullet()
    {
        carText.text = RunState.IsBossCar ? "PROBLEM" : $"CAR {RunState.CarInClass}/{RunState.CarsPerClass}";
        var owned = Loadout.Owned;
        if (owned.Count == 0) { bulletText.text = "<color=#9a98b8>x = 1</color>"; return; }
        var parts = new List<string>();
        int width = 0;
        for (int i = owned.Count - 1; i >= 0; i--)
        {
            var u = owned[i];
            int n = Loadout.Stacks(u.id);
            string plain = u.symbol + (n > 1 ? "×" + n : "");
            int w = plain.Length * 5 + 3;
            if (width + w > 92 && parts.Count > 0) break;
            width += w;
            parts.Insert(0, $"<color={Rarities.Hex(Rarities.Color(u.rarity))}>{plain}</color>");
        }
        bulletText.text = string.Join(" ", parts);
    }

    void OnWaveStarted(int index, int total)
    {
        if (RunState.Started && TrainRoute.CurrentIndex >= 0)
        {
            // Вагоны вместо волн; в последнем — задача тысячелетия
            if (RunState.IsBossCar)
            {
                var problem = ShapeBestiary.GetProblem(RunState.CurrentBoss);
                waveText.text = "Millennium Problem";
                ShowCenter(problem.title, 2.2f);
            }
            else
            {
                waveText.text = $"Car {RunState.CarInClass}/{RunState.CarsPerClass}";
                ShowCenter($"Car {RunState.CarInClass}", 1.2f);
            }
            return;
        }
        waveText.text = $"Wave {index + 1}/{total}";
        ShowCenter($"Wave {index + 1}", 1.2f);
    }

    void OnCleared()
    {
        if (gameOver) return;
        waveText.text = "Clear";
        bool last = RunState.Started ? RunState.IsFinalCar : TrainRoute.IsLastWagon;
        bool hasNext = TrainRoute.CurrentIndex >= 0 && !last;
        if (hasNext)
        {
            ShowCenter(RunState.Started && RunState.IsBossCar ? "Q.E.D.!" : "Car cleared!", 2f);
            return;
        }
        gameOver = true;
        centerText.text = last ? "All problems solved!" : "Car cleared!";
        int pi = RunState.EndRun(last);
        resultText.text = last ? $"+{pi}π   (π {MetaProgress.Pi})" : $"Upgrades found: {Loadout.Total}";
        if (last && RunState.Started)
        {
            EndScreenShown = true; // пауза не открывается поверх концовки
            VictoryEnding.Play(transform, pi);
        }
    }

    /// <summary>Под «Run over» поле темнеет: надпись и кнопки не смешиваются с врагами, которые ещё ходят.</summary>
    void DimField()
    {
        if (endDim != null) return;
        endDim = UIKit.StretchImage(canvas, "EndDim", new Color(0f, 0f, 0f, 0f));
        endDim.transform.SetSiblingIndex(centerText.transform.GetSiblingIndex()); // под текстом, над полем
    }

    void OnDied()
    {
        gameOver = true;
        DimField();
        centerText.text = "Run over";
        int pi = RunState.EndRun(false);
        resultText.text = $"Car {RunState.WagonNumber}  |  +{pi}π   (π {MetaProgress.Pi})";
    }

    /// <summary>Кнопки экрана конца забега: «Restart» (R / Start) и «Main Menu» (Esc / B) и подсказка под ними.</summary>
    void ShowEndButtons()
    {
        EndScreenShown = true;
        DimField();
        endShownAt = Time.unscaledTime;
        restartButton = EndButton("Restart", -34f);
        menuButton = EndButton("Main Menu", 34f);
        UIKit.Label(canvas, "R — restart     Esc — main menu", 8, UIKit.TextDim, TextAnchor.MiddleCenter,
            new Vector2(0.5f, 0.5f), new Vector2(0, -26), new Vector2(300, 10));
        Sfx.Play("ui_open", 0.7f, 1f, 0f);
    }

    UIKit.Panel EndButton(string label, float x)
    {
        var p = UIKit.MakePanel(canvas, label, new Vector2(0.5f, 0.5f), new Vector2(x, -10), new Vector2(62, 14), UIKit.Border, UIKit.Fill);
        UIKit.Label(p.Content, label, 8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60, 10));
        return p;
    }

    void ShowCenter(string text, float time)
    {
        if (gameOver) return;
        centerText.text = text;
        centerTimer = time;
    }
}
