using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Globalization;

/// <summary>
/// Выбор следующего вагона после зачистки. Открывается, когда маг выходит в дверь.
/// Слева — поезд едет по рельсам (параллакс гор и леса); при смене типа старый вагон отцепляется
/// и уезжает назад, новый догоняет и сцепляется с локомотивом. Модификатор ставится на вагон штампом.
/// Справа — карточки типа вагона, модификатора и кнопка «Отправиться».
/// Управление: W/S или стрелки (крестовина) — выбор, Enter/Пробел (A) — дальше, мышь — клик.
/// </summary>
public class WagonSelectScreen : MonoBehaviour
{
    public static bool IsOpen => current != null;
    static WagonSelectScreen current;

    // Размеры в пикселях интерфейса 320×180
    const float ViewW = 174f, ViewH = 104f;
    const float RailY = 14f, BodyY = 21f, SlotX = 8f, LocoX = 98f; // BodyY = верх рельса (рельс в bg_rails — 7 px от низа)
    const float ArriveTime = 0.55f, LeaveTime = 0.7f;

    WagonType[] types;
    WagonModifier[] mods;
    int selType, selMod, focus, hover = -1;
    float t;
    float departAt = -1f;
    bool loading;

    // ---------- открыть ----------
    public static void Open()
    {
        if (current != null) return;
        var go = new GameObject("WagonSelectScreen");
        current = go.AddComponent<WagonSelectScreen>();
        GameMenus.Push();
        current.Init();
        Sfx.Play("ui_open", 0.8f, 1f, 0f);
    }

    void Init()
    {
        types = RunState.NextIsBoss
            ? new[] { WagonCatalog.Engine }
            : WagonCatalog.Pick(WagonCatalog.Types, 3, x => x != RunState.CurrentType);
        if (types.Length == 0) types = new[] { WagonCatalog.Types[0] };
        mods = WagonCatalog.Pick(WagonCatalog.Modifiers, 3);
        Build();
        // Сначала у локомотива стоит только что зачищенный вагон
        current.currentWagon = MakeWagon(RunState.CurrentType ?? WagonCatalog.Types[0], SlotX);
        currentWagon.arriveAt = -10f;
        pendingType = 0.55f; // через полсекунды он отцепится и приедет выбранный
    }

    // ================= Построение =================
    RectTransform leftPanel, rightPanel, world, trainRoot, viewport;
    RawImage mountains, trees, rails;
    Image dim, fade, darkOverlay, flashOverlay;
    Text header, infoTitle, infoEnemies, infoMechanic, infoMod, infoXp;
    readonly List<Image> stars = new List<Image>();
    readonly List<RectTransform> speedLines = new List<RectTransform>();
    Image locoBody;
    readonly List<Image> locoWheels = new List<Image>();
    RectTransform loco;

    class CardView { public RectTransform rt; public UIKit.Panel panel; public float delay; public Vector2 home; }
    readonly List<CardView> typeCards = new List<CardView>();
    readonly List<CardView> modCards = new List<CardView>();
    CardView button;
    Text buttonText, inputHint;
    Image departFace;
    Sprite departIdle, departHover, departPressed, departDisabled;

    Vector2 leftHome = new Vector2(-65f, 0f), rightHome = new Vector2(93f, 0f);

    void Build()
    {
        var canvas = UIKit.CreateCanvas(transform, "Canvas", 300).transform;
        dim = UIKit.StretchImage(canvas, "Dim", new Color(0.03f, 0.02f, 0.06f, 0f));

        // ----- левая часть: поезд -----
        var lp = UIKit.MakePanel(canvas, "Left", new Vector2(0.5f, 0.5f), leftHome, new Vector2(182, 172), UIKit.Border, UIKit.Fill);
        leftPanel = lp.root;
        var lc = lp.Content;
        header = UIKit.Label(lc, "", 8, UIKit.Gold, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -1), new Vector2(178, 11));

        var vpFrame = UIKit.MakePanel(lc, "ViewFrame", new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(ViewW + 2, ViewH + 2), UIKit.Outline, Color.black);
        vpFrame.border.color = UIKit.BorderDim;
        viewport = UIKit.Stretch(vpFrame.Content, "Viewport");
        viewport.gameObject.AddComponent<RectMask2D>();
        world = UIKit.Rect(viewport, "World", new Vector2(0f, 0f), Vector2.zero, new Vector2(ViewW, ViewH));

        UIKit.StretchImage(world, "Sky", new Color(0.14f, 0.13f, 0.23f));
        UIKit.Image(world, "Glow", new Vector2(0f, 0f), new Vector2(0, 30), new Vector2(ViewW, 40), new Color(0.3f, 0.22f, 0.35f, 0.6f));
        var rnd = new System.Random(7);
        for (int i = 0; i < 18; i++) // звёзды
            UIKit.Image(world, "Star", new Vector2(0f, 0f), new Vector2(rnd.Next(2, (int)ViewW - 2), rnd.Next(60, (int)ViewH - 3)), Vector2.one, new Color(0.8f, 0.8f, 1f, 0.35f + (float)rnd.NextDouble() * 0.5f));
        // Месяц: круг (спрайт дыма) и такой же круг цвета неба со сдвигом
        var round = RunArt.Sprite("puff");
        UIKit.Image(world, "Moon", new Vector2(0f, 0f), new Vector2(140, 82), new Vector2(9, 9), new Color(0.92f, 0.92f, 0.82f, round != null ? 1f : 0f), round);
        UIKit.Image(world, "MoonCut", new Vector2(0f, 0f), new Vector2(143, 84), new Vector2(9, 9), new Color(0.14f, 0.13f, 0.23f, round != null ? 1f : 0f), round);

        mountains = Layer("bg_mountains", 32f, 56f, new Color(0.24f, 0.22f, 0.36f));
        trees = Layer("bg_trees", 20f, 40f, new Color(0.12f, 0.13f, 0.21f));
        UIKit.Image(world, "Ground", new Vector2(0f, 0f), Vector2.zero, new Vector2(ViewW, 21), new Color(0.08f, 0.07f, 0.11f));
        rails = Layer("bg_rails", RailY, 8f, Color.white);

        trainRoot = UIKit.Rect(world, "Train", new Vector2(0f, 0f), Vector2.zero, new Vector2(ViewW, ViewH));
        BuildLoco();

        var lines = UIKit.Rect(world, "SpeedLines", new Vector2(0f, 0f), Vector2.zero, new Vector2(ViewW, ViewH));
        for (int i = 0; i < 7; i++)
        {
            var l = UIKit.Image(lines, "Line", new Vector2(0f, 0f), new Vector2(rnd.Next(0, (int)ViewW), rnd.Next(20, 95)), new Vector2(rnd.Next(10, 26), 1), new Color(1f, 1f, 1f, 0.35f));
            speedLines.Add(l.rectTransform);
        }
        darkOverlay = UIKit.StretchImage(world, "Dark", new Color(0.01f, 0.01f, 0.04f, 0f));
        flashOverlay = UIKit.StretchImage(world, "Flash", new Color(0.85f, 0.9f, 1f, 0f));
        puffRoot = UIKit.Rect(world, "Puffs", new Vector2(0f, 0f), Vector2.zero, new Vector2(ViewW, ViewH));

        // Описание выбора под окном
        float iy = -12 - ViewH - 5;
        infoTitle = UIKit.Label(lc, "", 9, UIKit.Text, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(4, iy), new Vector2(120, 12));
        infoXp = UIKit.Label(lc, "", 7, UIKit.Xp, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(-4, iy + 1), new Vector2(70, 10));
        for (int i = 0; i < 3; i++)
            stars.Add(UIKit.Icon(lc, "Star", RunArt.Sprite("star"), new Vector2(0f, 1f), new Vector2(4 + i * 11, iy - 12)));
        infoEnemies = UIKit.Label(lc, "", 7, UIKit.TextDim, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(40, iy - 11), new Vector2(136, 10));
        infoMechanic = UIKit.Label(lc, "", 7, UIKit.TextDim, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(4, iy - 21), new Vector2(172, 10));
        infoMod = UIKit.Label(lc, "", 7, UIKit.Good, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(4, iy - 31), new Vector2(172, 10));

        // ----- правая часть: выбор -----
        var rp = UIKit.MakePanel(canvas, "Right", new Vector2(0.5f, 0.5f), rightHome, new Vector2(126, 172), UIKit.Border, UIKit.Fill);
        rightPanel = rp.root;
        var rc = rp.Content;
        UIKit.Label(rc, RunState.NextIsBoss ? "FINAL STOP" : "CHOOSE A CAR", 8, UIKit.Gold, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(3, 0), new Vector2(118, 10));
        for (int i = 0; i < types.Length; i++)
        {
            var type = types[i];
            bool boss = type == WagonCatalog.Engine;
            var card = MakeCard(rc, new Vector2(0, -10 - i * 27), new Vector2(120, boss ? 54 : 26), 0.14f + i * 0.06f);
            var content = card.panel.Content;
            UIKit.Image(content, "BiomeStripe", new Vector2(0f, 1f), Vector2.zero, new Vector2(2, boss ? 50 : 22), type.tint);
            UIKit.Icon(content, "Biome", RunArt.Sprite(type.icon), new Vector2(0f, 1f), new Vector2(4, boss ? -5 : -2), boss ? 2f : 1f);
            if (boss)
            {
                UIKit.Label(content, "THE ENGINE", 8, UIKit.Gold, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(36, -6), new Vector2(80, 13));
                UIKit.Label(content, "BOSS", 16, UIKit.Bad, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(36, -17), new Vector2(72, 17));
                UIKit.Label(content, type.enemies + "\n" + type.mechanic, 8, UIKit.Text, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(4, -32), new Vector2(109, 18));
                AddStars(content, type, -24);
                XpBadge(content, type, -2);
            }
            else
            {
                UIKit.Label(content, type.title, 8, UIKit.Text, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(22, 0), new Vector2(67, 9));
                AddStars(content, type, 0);
                UIKit.Label(content, type.enemies, 8, UIKit.TextDim, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(22, -8), new Vector2(92, 9));
                UIKit.Label(content, type.mechanic, 8, type.tint, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(22, -15), new Vector2(65, 9));
                XpBadge(content, type, 0);
            }
            typeCards.Add(card);
        }
        const float my = -92f;
        UIKit.Label(rc, "MODIFIER", 8, UIKit.Gold, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(3, my), new Vector2(118, 10));
        for (int i = 0; i < mods.Length; i++)
        {
            var mod = mods[i];
            var card = MakeCard(rc, new Vector2(0, my - 9 - i * 17), new Vector2(120, 17), 0.28f + i * 0.06f);
            var fg = mod.id == "calm" ? UIKit.TextDim : mod.positive ? UIKit.Good : UIKit.Bad;
            UIKit.Icon(card.panel.Content, "Modifier", RunArt.Sprite(mod.icon), new Vector2(0f, 0.5f), new Vector2(2, 0));
            UIKit.Label(card.panel.Content, mod.title, 8, UIKit.Text, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(19, 1), new Vector2(96, 9));
            UIKit.Label(card.panel.Content, mod.effect, 8, fg, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(19, -5), new Vector2(96, 9));
            modCards.Add(card);
        }
        button = MakeCard(rc, new Vector2(0, -153), new Vector2(120, 15), 0.45f);
        departIdle = RunArt.Sprite("ui_button");
        departHover = RunArt.Sprite("ui_button_hover");
        departPressed = RunArt.Sprite("ui_button_pressed");
        departDisabled = RunArt.Sprite("ui_button_disabled");
        if (departIdle != null)
        {
            departFace = UIKit.StretchImage(button.rt, "DepartArt", Color.white);
            departFace.sprite = departIdle;
            departFace.type = Image.Type.Sliced;
            departFace.pixelsPerUnitMultiplier = 1f;
        }
        buttonText = UIKit.Label(departFace != null ? departFace.transform : button.panel.Content, "Depart", 8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(118, 12));
        inputHint = UIKit.Label(lc, "", 8, UIKit.TextDim, TextAnchor.LowerRight, new Vector2(1f, 0f), new Vector2(-4, 4), new Vector2(172, 10));

        fade = UIKit.StretchImage(canvas, "Fade", new Color(0f, 0f, 0f, 0f));
        UpdateInfo();
    }

    static void AddStars(Transform content, WagonType type, float y)
    {
        for (int i = 0; i < 3; i++)
        {
            var sprite = RunArt.Sprite(i < type.stars ? "star" : "star_empty");
            UIKit.Image(content, "DifficultyStar", new Vector2(1f, 1f), new Vector2(-3 - (2 - i) * 8, y), new Vector2(8, 8),
                sprite != null ? Color.white : i < type.stars ? UIKit.Gold : UIKit.BorderDim, sprite);
        }
    }

    static void XpBadge(Transform content, WagonType type, float y)
    {
        var badge = UIKit.Image(content, "XpBadge", new Vector2(1f, 0f), new Vector2(-1, y), new Vector2(40, 8), UIKit.Outline);
        UIKit.Label(badge.transform, "XP x" + type.xpBonus.ToString("0.##", CultureInfo.InvariantCulture), 8, UIKit.Xp,
            TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 9));
    }

    RawImage Layer(string texName, float y, float h, Color tint)
    {
        var tex = RunArt.Texture(texName);
        var rt = UIKit.Rect(world, texName, new Vector2(0f, 0f), new Vector2(0, y), new Vector2(ViewW, h));
        var raw = rt.gameObject.AddComponent<RawImage>();
        raw.raycastTarget = false;
        raw.color = tint;
        if (tex != null)
        {
            raw.texture = tex;
            raw.uvRect = new Rect(0, 0, ViewW / tex.width, 1f);
        }
        else raw.color = new Color(tint.r, tint.g, tint.b, texName == "bg_rails" ? 0.6f : 0.5f) * 0.6f;
        return raw;
    }

    CardView MakeCard(Transform parent, Vector2 pos, Vector2 size, float delay)
    {
        var p = UIKit.MakePanel(parent, "Card", new Vector2(0.5f, 1f), pos, size, UIKit.BorderDim, UIKit.Fill);
        return new CardView { rt = p.root, panel = p, delay = delay, home = pos };
    }

    void BuildLoco()
    {
        var sprite = RunArt.Sprite("locomotive");
        loco = UIKit.Rect(trainRoot, "Loco", new Vector2(0f, 0f), new Vector2(LocoX, BodyY), new Vector2(76, 44));
        locoBody = UIKit.Image(loco, "Body", new Vector2(0f, 0f), Vector2.zero, sprite != null ? sprite.rect.size : new Vector2(76, 44), sprite != null ? Color.white : new Color(0.25f, 0.4f, 0.45f), sprite);
        foreach (float x in new[] { 18f, 34f, 50f })
            locoWheels.Add(Wheel(loco, x));
    }

    Image Wheel(Transform parent, float x)
    {
        var s = RunArt.Sprite("wheel_0");
        // Колесо 11×11 стоит на рельсе (низ корня вагона), ось — на уровне рамы; x — центр колеса
        return UIKit.Image(parent, "Wheel", new Vector2(0f, 0f), new Vector2(x - 5f, 0f), new Vector2(11, 11), s != null ? Color.white : new Color(0.2f, 0.2f, 0.25f), s);
    }

    // ================= Вагоны в окне =================
    class WagonView
    {
        public RectTransform root;
        public Image body;
        public Image[] wheels;
        public RectTransform stamp;
        public float arriveAt, leaveAt = -1f, phase;
        public WagonType type;
    }

    WagonView currentWagon;
    readonly List<WagonView> leaving = new List<WagonView>();
    float pendingType = -1f;     // когда показать выбранный тип (задержка на старте)
    float stampAt = -1f;

    WagonView MakeWagon(WagonType type, float x)
    {
        var sprite = RunArt.Sprite(type.sprite);
        var v = new WagonView { type = type, phase = Random.value * 6f, arriveAt = t };
        v.root = UIKit.Rect(trainRoot, "Wagon", new Vector2(0f, 0f), new Vector2(x, BodyY), new Vector2(88, 34));
        v.body = UIKit.Image(v.root, "Body", new Vector2(0f, 0f), Vector2.zero, new Vector2(88, 34), sprite != null ? Color.white : type.tint * 0.7f, sprite);
        v.wheels = new[] { Wheel(v.root, 16f), Wheel(v.root, 72f) };
        v.root.SetAsFirstSibling(); // за локомотивом
        return v;
    }

    void ShowType(int index)
    {
        if (currentWagon != null && currentWagon.type == types[index] && currentWagon.leaveAt < 0f && pendingType < 0f) return;
        if (currentWagon != null)
        {
            currentWagon.leaveAt = t;
            leaving.Add(currentWagon);
            Puff(new Vector2(SlotX + 89f, BodyY + 9f), 3, 18f);
        }
        currentWagon = MakeWagon(types[index], -100f);
        currentWagon.arriveAt = t;
        coupled = false;
        if (stampMod != null) { StampModifier(stampMod); stampAt = t + ArriveTime; } // штамп — после сцепки
    }

    WagonModifier stampMod;

    void StampModifier(WagonModifier mod)
    {
        stampMod = mod;
        if (currentWagon == null) return;
        if (currentWagon.stamp != null) Destroy(currentWagon.stamp.gameObject);
        var badge = UIKit.MakePanel(currentWagon.root, "Stamp", new Vector2(0f, 0f), new Vector2(44, 18), new Vector2(18, 18), UIKit.Outline,
                                    mod.positive ? new Color(0.16f, 0.32f, 0.22f) : new Color(0.36f, 0.15f, 0.2f));
        badge.border.color = mod.id == "calm" ? UIKit.BorderDim : (mod.positive ? UIKit.Good : UIKit.Bad);
        badge.root.pivot = new Vector2(0.5f, 0.5f);
        UIKit.Icon(badge.Content, "Icon", RunArt.Sprite(mod.icon), new Vector2(0.5f, 0.5f), Vector2.zero);
        currentWagon.stamp = badge.root;
        stampAt = t;
    }

    // ================= Частицы дыма =================
    class PuffP { public Image img; public Vector2 pos, vel; public float age, life, size; }
    readonly List<PuffP> puffs = new List<PuffP>();
    RectTransform puffRoot;
    float puffTimer;

    void Puff(Vector2 at, int count, float spread)
    {
        var s = RunArt.Sprite("puff");
        for (int i = 0; i < count; i++)
        {
            var img = UIKit.Image(puffRoot, "Puff", new Vector2(0f, 0f), at, new Vector2(9, 9), new Color(0.9f, 0.9f, 0.95f, 0.9f), s);
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            puffs.Add(new PuffP { img = img, pos = at, vel = Random.insideUnitCircle * spread + Vector2.up * 4f, life = Random.Range(0.4f, 0.7f), size = Random.Range(0.6f, 1f) });
        }
    }

    // ================= Обновление =================
    float scrollX, coupleShakeT, flashT, nextFlash = 1f;
    bool coupled = true;

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        t += dt;

        if (pendingType >= 0f && t >= pendingType) { pendingType = -1f; ShowType(selType); StampModifier(mods[selMod]); stampAt = t + ArriveTime; }
        if (departAt < 0f) HandleInput();
        inputHint.text = UIKit.UseGamepadHints ? "D-PAD Move  |  A Select" : "W/S Move  |  Enter Select";

        AnimatePanels();
        AnimateTrain(dt);
        AnimatePuffs(dt);
        AnimateEffects(dt);

        if (departAt >= 0f)
        {
            float d = t - departAt;
            fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01((d - 0.75f) / 0.45f));
            if (d > 1.25f && !loading) Depart();
        }
    }

    // ---------- ввод ----------
    int RowCount => types.Length + mods.Length + 1;

    void HandleInput()
    {
        if (t < 0.4f) return;
        int rows = RowCount;
        if (UIKit.Up || UIKit.Left) SetFocus((focus - 1 + rows) % rows, true);
        if (UIKit.Down || UIKit.Right) SetFocus((focus + 1) % rows, true);
        int digit = UIKit.DigitPressed();
        if (digit >= 0 && digit < rows)
        {
            SetFocus(digit, true);
            if (digit == rows - 1) StartDepart();
            return;
        }

        bool moved = UIKit.MouseMoved();
        hover = -1;
        for (int i = 0; i < rows; i++)
        {
            var card = CardAt(i);
            if (!UIKit.MouseOver(card.rt)) continue;
            hover = i;
            if (moved) SetFocus(i, true);
            if (UIKit.Click) { SetFocus(i, true); if (i == rows - 1) StartDepart(); return; }
        }

        if (UIKit.Confirm)
        {
            if (focus < types.Length) SetFocus(types.Length + selMod, false);
            else if (focus < types.Length + mods.Length) SetFocus(rows - 1, false);
            else StartDepart();
        }
    }

    CardView CardAt(int row)
    {
        if (row < types.Length) return typeCards[row];
        if (row < types.Length + mods.Length) return modCards[row - types.Length];
        return button;
    }

    void SetFocus(int row, bool select)
    {
        if (row != focus) Sfx.Play("ui_move", 1f, 1f, 0.03f);
        focus = row;
        if (!select) return;
        if (row < types.Length)
        {
            if (row != selType || pendingType >= 0f) { selType = row; if (pendingType < 0f) ShowType(selType); }
        }
        else if (row < types.Length + mods.Length)
        {
            int m = row - types.Length;
            if (m != selMod) { selMod = m; StampModifier(mods[selMod]); }
        }
        UpdateInfo();
    }

    void UpdateInfo()
    {
        var type = types[selType];
        var mod = mods[selMod];
        int next = RunState.WagonNumber + 1;
        header.text = type == WagonCatalog.Engine
            ? $"CAR {RunState.WagonNumber:00} CLEAR  >  ENGINE"
            : $"CAR {RunState.WagonNumber:00} CLEAR  >  CAR {next:00}";
        infoTitle.text = type.title;
        infoTitle.color = Color.Lerp(UIKit.Text, type.tint, 0.6f);
        for (int i = 0; i < stars.Count; i++)
        {
            var sp = RunArt.Sprite(i < type.stars ? "star" : "star_empty");
            stars[i].sprite = sp;
            stars[i].color = sp != null ? Color.white : (i < type.stars ? UIKit.Gold : UIKit.BorderDim);
            if (sp == null) stars[i].rectTransform.sizeDelta = new Vector2(8, 8);
        }
        infoEnemies.text = type.enemies;
        infoMechanic.text = type.mechanic;
        infoMod.text = mod.effect;
        infoMod.color = mod.id == "calm" ? UIKit.TextDim : (mod.positive ? UIKit.Good : UIKit.Bad);
        infoXp.text = "XP x" + (type.xpBonus * mod.xp).ToString("0.##", CultureInfo.InvariantCulture);
    }

    void StartDepart()
    {
        if (departAt >= 0f || pendingType >= 0f || !coupled) return;
        departAt = t;
        buttonText.text = "Departing";
        Sfx.Play("whistle", 0.9f, 1f, 0f);
        Puff(new Vector2(LocoX + 50f, BodyY + 44f), 6, 20f);
        CameraFollow.Shake(0.05f, 0.15f);
    }

    void Depart()
    {
        loading = true;
        var hp = PlayerHealth.Instance;
        RunState.EnterNextWagon(types[selType], mods[selMod], hp != null ? hp.Hearts : -1);
        RunDirector.FadeInNextScene = true;
        GameMenus.ResetAll();
        SceneManager.LoadScene(types[selType].scene);
    }

    // ---------- анимация ----------
    void AnimatePanels()
    {
        float open = UIKit.EaseOutBack(t / 0.45f, 1.2f);
        float close = departAt >= 0f ? UIKit.EaseInCubic((t - departAt - 0.15f) / 0.5f) : 0f;
        dim.color = new Color(0.03f, 0.02f, 0.06f, Mathf.Lerp(0f, 0.8f, UIKit.EaseOutCubic(t * 3f)));
        leftPanel.anchoredPosition = UIKit.Snap(Vector2.Lerp(leftHome + Vector2.left * 260f, leftHome, open));
        rightPanel.anchoredPosition = UIKit.Snap(Vector2.Lerp(rightHome + Vector2.right * 200f, rightHome, open) + Vector2.right * close * 200f);

        for (int i = 0; i < RowCount; i++)
        {
            var c = CardAt(i);
            float k = UIKit.EaseOutBack((t - c.delay) / 0.35f, 1.6f);
            bool isFocus = i == focus, isHover = i == hover;
            bool isSelected = (i < types.Length && i == selType) || (i >= types.Length && i < types.Length + mods.Length && i - types.Length == selMod);
            float nudge = isSelected ? -3f : 0f;
            c.rt.anchoredPosition = UIKit.Snap(c.home + new Vector2(Mathf.LerpUnclamped(140f, nudge, k), 0f));

            bool blink = Mathf.Repeat(t * 3f, 1f) < 0.5f;
            Color border = isSelected ? UIKit.Gold : UIKit.BorderDim;
            if (i == RowCount - 1) border = UIKit.Border;
            if (isFocus) border = blink ? Color.white : (isSelected ? UIKit.Gold : UIKit.Border);
            else if (isHover) border = UIKit.Border;
            c.panel.border.color = border;
            c.panel.fill.color = isSelected || isFocus ? UIKit.FillLight : UIKit.Fill;
            if (i < types.Length && isSelected) c.panel.fill.color = Color.Lerp(UIKit.FillLight, types[i].tint, 0.18f);
        }
        if (departFace != null)
        {
            bool waiting = !coupled || pendingType >= 0f;
            var state = departAt >= 0f ? (t - departAt < 0.18f ? departPressed : departDisabled)
                : waiting ? departDisabled
                : (focus == RowCount - 1 || hover == RowCount - 1) ? departHover : departIdle;
            departFace.sprite = state != null ? state : departIdle;
            buttonText.color = waiting && departAt < 0f ? UIKit.TextDim : UIKit.Text;
        }
        else if (departAt < 0f)
            button.panel.fill.color = focus == RowCount - 1 ? Color.Lerp(UIKit.FillLight, UIKit.Gold, 0.25f + Mathf.Sin(t * 6f) * 0.1f) : UIKit.FillLight;
        else
            button.panel.fill.color = Color.Lerp(UIKit.Gold, UIKit.FillLight, (t - departAt) * 3f);
    }

    float Speed()
    {
        float s = 1f;
        var mod = mods[selMod];
        if (mod.id == "haste") s = 1.8f;
        if (departAt >= 0f) s += UIKit.EaseInCubic((t - departAt) / 1.2f) * 7f;
        return s;
    }

    void AnimateTrain(float dt)
    {
        float speed = Speed();
        scrollX += dt * speed;
        SetScroll(mountains, scrollX * 5f);
        SetScroll(trees, scrollX * 18f);
        SetScroll(rails, scrollX * 70f);

        // Колёса крутятся, вагоны покачиваются на стыках рельсов
        int wheelFrame = Mathf.FloorToInt(scrollX * 70f / 4f) % 2;
        var w0 = RunArt.Sprite("wheel_0");
        var w1 = RunArt.Sprite("wheel_1");
        Sprite ws = wheelFrame == 0 ? w0 : (w1 != null ? w1 : w0);

        float trainShift = departAt >= 0f ? UIKit.EaseInCubic((t - departAt) / 1.2f) * 260f : 0f;
        Vector2 jolt = coupleShakeT > 0f ? new Vector2(Random.Range(-1, 2), 0) : Vector2.zero;
        coupleShakeT -= dt;

        loco.anchoredPosition = UIKit.Snap(new Vector2(LocoX + trainShift, BodyY + Bob(0f, speed)) + jolt);
        foreach (var w in locoWheels) if (ws != null) w.sprite = ws;

        // Дым из трубы
        puffTimer -= dt * speed;
        if (puffTimer <= 0f)
        {
            puffTimer = 0.18f;
            Puff(loco.anchoredPosition + new Vector2(50f, 44f), 1, 4f);
        }

        // Уезжающие назад вагоны
        for (int i = leaving.Count - 1; i >= 0; i--)
        {
            var v = leaving[i];
            float k = (t - v.leaveAt) / LeaveTime;
            if (k >= 1f) { Destroy(v.root.gameObject); leaving.RemoveAt(i); continue; }
            float x = SlotX - UIKit.EaseInCubic(k) * 150f - k * 10f;
            v.root.anchoredPosition = UIKit.Snap(new Vector2(x, BodyY - Mathf.Round(k * 3f)));
            v.root.localRotation = Quaternion.Euler(0f, 0f, k * 4f);
            v.body.color = new Color(1f, 1f, 1f, 1f - k * 0.6f);
            foreach (var w in v.wheels) if (ws != null) w.sprite = ws;
        }

        // Текущий вагон: догоняет и сцепляется
        if (currentWagon != null)
        {
            var v = currentWagon;
            float k = (t - v.arriveAt) / ArriveTime;
            float x = Mathf.LerpUnclamped(-100f, SlotX, UIKit.EaseOutBack(k, 1.3f));
            if (k >= 1f) x = SlotX;
            if (!coupled && k >= 0.55f)
            {
                coupled = true;
                coupleShakeT = 0.15f;
                Sfx.Play("coupling");
                Puff(new Vector2(SlotX + 89f + trainShift, BodyY + 9f), 4, 22f);
            }
            v.root.anchoredPosition = UIKit.Snap(new Vector2(x + trainShift, BodyY + Bob(v.phase, speed))) + jolt;
            foreach (var w in v.wheels) if (ws != null) w.sprite = ws;
            bool armored = stampMod != null && stampMod.id == "armored";
            v.body.color = armored ? new Color(0.78f, 0.82f, 0.95f) : Color.white;

            // Штамп модификатора падает на вагон
            if (v.stamp != null)
            {
                float sk = stampAt >= 0f ? (t - stampAt) / 0.3f : 1f;
                v.stamp.gameObject.SetActive(sk >= 0f);
                if (sk >= 0f)
                {
                    float s = Mathf.Lerp(3f, 1f, UIKit.EaseOutBack(sk, 2f));
                    v.stamp.localScale = new Vector3(s, s, 1f);
                    v.stamp.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-25f, -8f, UIKit.EaseOutCubic(sk)));
                    if (sk >= 1f && stampAt >= 0f)
                    {
                        stampAt = -1f;
                        coupleShakeT = 0.1f;
                        Sfx.Play("stamp");
                        Puff(v.root.anchoredPosition + new Vector2(44f, 17f), 3, 16f);
                    }
                }
            }
        }
    }

    float Bob(float phase, float speed) => Mathf.Sin(t * 9f * Mathf.Min(speed, 3f) + phase) > 0.7f ? 1f : 0f;

    static void SetScroll(RawImage raw, float px)
    {
        if (raw == null || raw.texture == null) return;
        var r = raw.uvRect;
        r.x = Mathf.Repeat(px / raw.texture.width, 1f);
        // Сдвиг ровно на целые пиксели текстуры — без «мыла»
        r.x = Mathf.Round(r.x * raw.texture.width) / raw.texture.width;
        raw.uvRect = r;
    }

    void AnimatePuffs(float dt)
    {
        float wind = Speed() * 14f;
        for (int i = puffs.Count - 1; i >= 0; i--)
        {
            var p = puffs[i];
            p.age += dt;
            float k = p.age / p.life;
            if (k >= 1f) { Destroy(p.img.gameObject); puffs.RemoveAt(i); continue; }
            p.pos += (p.vel + new Vector2(-wind, 10f)) * dt;
            p.vel *= 1f - dt * 3f;
            p.img.rectTransform.anchoredPosition = UIKit.Snap(p.pos);
            float s = p.size * (1f + k * 1.2f);
            p.img.rectTransform.localScale = new Vector3(s, s, 1f);
            p.img.color = new Color(0.9f, 0.9f, 0.95f, 0.85f * (1f - k));
        }
    }

    void AnimateEffects(float dt)
    {
        var mod = mods[selMod];
        float speed = Speed();

        // Тоннель — темнеет
        float darkTarget = mod.darkness ? 0.62f : 0f;
        var dc = darkOverlay.color;
        dc.a = Mathf.MoveTowards(dc.a, darkTarget, dt * 2f);
        darkOverlay.color = dc;

        // Магнитная буря — вспышки молний
        nextFlash -= dt;
        if (mod.id == "storm" && nextFlash <= 0f) { flashT = 0.25f; nextFlash = Random.Range(0.8f, 2f); }
        flashT -= dt;
        flashOverlay.color = new Color(0.85f, 0.9f, 1f, flashT > 0f ? (Mathf.Repeat(flashT * 16f, 1f) < 0.5f ? 0.5f : 0.15f) : 0f);

        // Скорость — полосы ветра
        bool lines = mod.id == "haste" || departAt >= 0f;
        for (int i = 0; i < speedLines.Count; i++)
        {
            var l = speedLines[i];
            l.gameObject.SetActive(lines);
            if (!lines) continue;
            var p = l.anchoredPosition;
            p.x -= dt * (120f + i * 15f) * speed * 0.6f;
            if (p.x < -30f) { p.x = ViewW + Random.Range(0f, 40f); p.y = Random.Range(20f, 95f); }
            l.anchoredPosition = UIKit.Snap(p);
        }

        // Тряска окна при сцепке
        world.anchoredPosition = coupleShakeT > 0f ? new Vector2(0f, Random.Range(-1, 2)) : Vector2.zero;
    }

    void OnDestroy()
    {
        if (current == this) current = null;
    }
}
