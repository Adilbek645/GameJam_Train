
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class WagonSelectScreen : MonoBehaviour
{
    public static bool IsOpen => current != null;
    static WagonSelectScreen current;

    const int ViewW = 166, ViewH = 71, SlotX = 5, LocoX = 83, RailTop = 58;
    const float ArriveTime = 0.56f, LeaveTime = 0.55f;
    static readonly Vector2 TopLeft = new Vector2(0, 1);

    WagonType[] types;
    WagonModifier[] mods;
    int selType, selMod, focus;
    float t, pendingType = 0.32f, departAt = -1f;

    class CardView
    {
        public Image frame;
        public RawImage arrow;
        public Image selectedMark;
    }

    readonly List<CardView> typeCards = new List<CardView>();
    readonly List<CardView> modCards = new List<CardView>();
    CardView button;
    Text infoTitle, infoXp, infoEnemies, infoMechanic, infoMod, buttonText;
    RectTransform leftPanel, rightPanel, preview, train;
    Image fade;
    readonly List<Image> detailStars = new List<Image>();
    readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
    readonly List<Sprite> frameSprites = new List<Sprite>();
    Sprite cardFrame, selectedFrame;
    RawImage mountains, woods, tracks;
    TrainView loco, wagon;
    readonly List<TrainView> leaving = new List<TrainView>();
    readonly List<Puff> smoke = new List<Puff>();
    float travel, nextPuff;

    class TrainView
    {
        public RectTransform root;
        public RawImage body;
        public RawImage[] wheels;
        public WagonType type;
        public float arrived, leaves = -1f;
        public float leaveX;
    }

    class Puff { public RawImage image; public Vector2 start; public float born; }

    public static void Open()
    {
        if (current != null) return;
        current = new GameObject("WagonSelectScreen").AddComponent<WagonSelectScreen>();
        GameMenus.Push();
        current.Init();
        Sfx.Play("ui_open", 0.8f, 1f, 0f);
    }

    void Init()
    {
        types = RunState.NextIsBoss
            ? new[] { WagonCatalog.Engine }
            : WagonCatalog.Pick(WagonCatalog.Types, 3, item => item != RunState.CurrentType);
        if (types.Length == 0) types = new[] { WagonCatalog.Types[0] };
        mods = WagonCatalog.Pick(WagonCatalog.Modifiers, 3);
        Build();
        wagon = TrainCar((RunState.CurrentType ?? WagonCatalog.Types[0]).sprite, SlotX, false);
        wagon.type = RunState.CurrentType ?? WagonCatalog.Types[0];
        wagon.arrived = -ArriveTime;
    }

<<<<<<< Updated upstream
=======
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
    Text buttonText;
    Image departFace;
    Sprite departIdle, departHover, departPressed, departDisabled;

    Vector2 leftHome = new Vector2(-65f, 0f), rightHome = new Vector2(93f, 0f);

>>>>>>> Stashed changes
    void Build()
    {
        // At 320x180: 4 outer + 174 left + 4 gap + 134 right + 4 outer.
        // Both panels y=4, h=172. Left: header y=4 h=10, view y=17 h=73,
        // details y=96/109/123/137/153, 10px rows and at least 3px between them.
        // Right: 3 + (26+3+26+3+26) + 3 + 10 + 3 + (14+3+14+3+14) + 3 + 15 + 3 = 172.
        // Car rows start at y=3 and 13 inside each card. All glyphs use 8px.
        var canvas = UIKit.CreateCanvas(transform, "Canvas", 300);
        canvas.pixelPerfect = true;
        UIKit.StretchImage(canvas.transform, "Dim", new Color(UIKit.Outline.r, UIKit.Outline.g, UIKit.Outline.b, .88f));
        var stage = UIKit.Rect(canvas.transform, "WagonStage", new Vector2(.5f, .5f), Vector2.zero, UIKit.Reference);

        cardFrame = MakeFrame("frame_card");
        selectedFrame = MakeFrame("frame_card_selected");
        leftPanel = Frame(stage, "LeftPanel", 4, 4, 174, 172).rectTransform;
        rightPanel = Frame(stage, "RightPanel", 182, 4, 134, 172).rectTransform;
        Label(leftPanel, "Header", "CHOOSE A CAR", 5, 4, 164, UIKit.Gold);

        var window = Frame(leftPanel, "PreviewFrame", 3, 17, 168, 73);
        preview = Rect(window.transform, "Preview", 1, 1, ViewW, ViewH);
        preview.gameObject.AddComponent<RectMask2D>();
        SpriteImage(preview, "Sky", "sky", 0, 0);
        mountains = ScrollLayer("mountains", 14, 48);
        woods = ScrollLayer("woodline", 28, 33, 17);
        tracks = ScrollLayer("track", 42, 29);
        train = Rect(preview, "Train", 0, 0, ViewW, ViewH);
        loco = TrainCar("locomotive", LocoX, true);

        infoTitle = Label(leftPanel, "DetailTitle", "", 5, 96, 103, UIKit.Text);
        infoXp = Label(leftPanel, "TotalXp", "", 117, 96, 51, UIKit.Xp, TextAnchor.MiddleRight);
        Raw(leftPanel, "XpRule", "frame_bar_xp", 117, 107, 51, 1,
            new Rect(0, 6f / 16f, 1, 1f / 16f), UIKit.Xp);
        detailStars.AddRange(Stars(leftPanel, 5, 109, 0));
        Label(leftPanel, "Difficulty", "Difficulty", 38, 109, 100, UIKit.TextDim);
        infoEnemies = Label(leftPanel, "DetailEnemies", "", 5, 123, 163, UIKit.Text);
        infoMechanic = Label(leftPanel, "DetailMechanic", "", 5, 137, 163, UIKit.TextDim);
        infoMod = Label(leftPanel, "DetailModifier", "", 5, 153, 163, UIKit.Good);

        for (int i = 0; i < types.Length; i++)
        {
            var type = types[i];
            bool boss = type == WagonCatalog.Engine;
<<<<<<< Updated upstream
            var card = Card(rightPanel, $"Car{i}", 3 + i * 29, boss ? 84 : 26);
            Transform parent = card.frame.transform;
            Color stripe = type.tint;
            ColorImage(parent, "BiomeStripe", 9, 4, 1, boss ? 76 : 18, stripe);
            RunIcon(parent, "Biome", type.icon, 14, boss ? 11 : 5, 16);
            Label(parent, "CarTitle", boss ? "THE ENGINE" : type.title, 34, boss ? 12 : 3, 59, boss ? UIKit.Gold : UIKit.Text);
            Stars(parent, 99, boss ? 13 : 4, type.stars);
            if (boss) Label(parent, "BossTag", "BOSS", 34, 27, 58, UIKit.Bad);
            Label(parent, "CarEnemies", type.id == "luxury" ? "Ghosts, guards" : Enemies(type), boss ? 14 : 34, boss ? 44 : 13, boss ? 106 : 90, UIKit.TextDim);
=======
            var card = MakeCard(rc, new Vector2(0, -10 - i * 27), new Vector2(120, boss ? 54 : 26), 0.14f + i * 0.06f);
            var content = card.panel.Content;
            UIKit.Image(content, "BiomeStripe", new Vector2(0f, 1f), Vector2.zero, new Vector2(2, boss ? 50 : 22), type.tint);
            UIKit.Icon(content, "Biome", RunArt.Sprite(type.icon), new Vector2(0f, 1f), new Vector2(4, boss ? -5 : -2), boss ? 2f : 1f);
            if (boss)
            {
                UIKit.Label(content, "THE ENGINE", 8, UIKit.Gold, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(36, -6), new Vector2(80, 13));
                UIKit.Label(content, "BOSS", 16, UIKit.Bad, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(36, -17), new Vector2(72, 17));
                AddStars(content, type, -24);
                XpBadge(content, type, -2);
            }
            else
            {
                // Только название, сложность и опыт — враги и особенность вагона написаны в описании слева
                UIKit.Label(content, type.title, 8, UIKit.Text, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(22, -1), new Vector2(67, 10));
                AddStars(content, type, -1);
                XpBadge(content, type, 1);
            }
>>>>>>> Stashed changes
            typeCards.Add(card);
        }

        Label(rightPanel, "ModifierHeading", "MODIFIER", 5, 90, 124, UIKit.Gold);
        for (int i = 0; i < mods.Length; i++)
        {
            var mod = mods[i];
<<<<<<< Updated upstream
            var card = Card(rightPanel, $"Modifier{i}", 103 + i * 17, 14);
            SpriteImage(card.frame.transform, "ModifierIcon", "mini_" + mod.id, 14, 3);
            Label(card.frame.transform, "ModifierTitle", mod.title, 27, 1, 96, UIKit.Text);
            modCards.Add(card);
        }
        button = Card(rightPanel, "Depart", 154, 15);
        buttonText = Label(button.frame.transform, "DepartText", "Depart", 10, 2, 108, UIKit.Text, TextAnchor.MiddleCenter);
        fade = UIKit.StretchImage(canvas.transform, "Fade", Color.clear);
=======
            var card = MakeCard(rc, new Vector2(0, my - 9 - i * 17), new Vector2(120, 17), 0.28f + i * 0.06f);
            var fg = mod.id == "calm" ? UIKit.TextDim : mod.positive ? UIKit.Good : UIKit.Bad;
            UIKit.Icon(card.panel.Content, "Modifier", RunArt.Sprite(mod.icon), new Vector2(0f, 0.5f), new Vector2(2, 0));
            UIKit.Label(card.panel.Content, mod.title, 8, fg == UIKit.TextDim ? UIKit.Text : fg, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(19, 0), new Vector2(96, 10));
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

        fade = UIKit.StretchImage(canvas, "Fade", new Color(0f, 0f, 0f, 0f));
>>>>>>> Stashed changes
        UpdateInfo();
        UpdateCards();
    }

    static RectTransform Rect(Transform parent, string name, int x, int y, int w, int h)
        => UIKit.Rect(parent, name, TopLeft, new Vector2(x, -y), new Vector2(w, h));

    static Text Label(Transform parent, string name, string value, int x, int y, int w, Color color, TextAnchor align = TextAnchor.MiddleLeft)
    {
        var label = UIKit.Label(parent, value, 8, color, align, TopLeft, new Vector2(x, -y), new Vector2(w, 10));
        label.name = name;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.supportRichText = false;
        label.GetComponent<PixelOutline>().enabled = false;
        return label;
    }

    static Image ColorImage(Transform parent, string name, int x, int y, int w, int h, Color c)
        => UIKit.Image(parent, name, TopLeft, new Vector2(x, -y), new Vector2(w, h), c);

    static Image RunIcon(Transform parent, string name, string id, int x, int y, int size)
    {
        var sprite = RunArt.Sprite(id);
        Vector2 box = sprite != null ? sprite.rect.size : new Vector2(size, size);
        // Keep native size and center small icons within their grid slot.
        int dx = Mathf.RoundToInt((size - box.x) / 2);
        int dy = Mathf.RoundToInt((size - box.y) / 2);
        return UIKit.Image(parent, name, TopLeft, new Vector2(x + dx, -y - dy), box,
            sprite != null ? Color.white : Color.clear, sprite);
    }

    static List<Image> Stars(Transform parent, int x, int y, int count)
    {
        var result = new List<Image>(3);
        for (int i = 0; i < 3; i++)
            result.Add(RunIcon(parent, $"Star{i}", i < count ? "star" : "star_empty", x + i * 8, y, 8));
        return result;
    }

    Texture2D Texture(string name)
    {
        if (!textures.TryGetValue(name, out var t))
        {
            t = Resources.Load<Texture2D>("WagonSelectArt/" + name);
            textures.Add(name, t);
        }
        return t;
    }

    Sprite MakeFrame(string name)
    {
        var tex = Texture(name);
        if (tex == null) return null;
        var sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f),
            100, 0, SpriteMeshType.FullRect, new Vector4(4, 4, 4, 4));
        frameSprites.Add(sprite);
        return sprite;
    }

    Image Frame(Transform parent, string name, int x, int y, int w, int h)
    {
        var image = ColorImage(parent, name, x, y, w, h, cardFrame != null ? Color.white : UIKit.Fill);
        image.sprite = cardFrame;
        if (cardFrame != null)image.type = Image.Type.Sliced;
        return image;
    }

    CardView Card(Transform parent, string name, int y, int h)
    {
        var frame = Frame(parent, name, 3, y, 128, h);
        var arrow = SpriteImage(frame.transform, "FocusNotch", "focus", 3, (h - 7) / 2);
        var mark = ColorImage(frame.transform, "SelectedRule", 3, 3, 1, h - 6, UIKit.Gold);
        arrow.enabled = false;
        mark.enabled = false;
        return new CardView { frame = frame, arrow = arrow, selectedMark = mark };
    }

    RawImage Raw(Transform parent, string name, string texture, int x, int y, int w, int h, Rect uv, Color tint)
    {
        var img = Rect(parent, name, x, y, w, h).gameObject.AddComponent<RawImage>();
        img.raycastTarget = false;
        img.texture = Texture(texture);
        img.color = img.texture != null ? tint : Color.clear;
        img.uvRect = uv;
        return img;
    }

    RawImage SpriteImage(Transform parent, string name, string key, int x, int y)
    {
        var tex = Texture(key);
        return Raw(parent, name, key, x, y, tex != null ? tex.width : 1, tex != null ? tex.height : 1, new Rect(0, 0, 1, 1), Color.white);
    }

    RawImage ScrollLayer(string key, int y, int h, int cropFromTop = 0)
    {
        var tex = Texture(key);
        return Raw(preview, key, key, 0, y, ViewW, h, tex != null
            ? new Rect(0, (tex.height - cropFromTop - h) / (float)tex.height, ViewW / (float)tex.width, h / (float)tex.height)
            : new Rect(0, 0, 1, 1), Color.white);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        t += dt;
        if (pendingType >= 0f && t >= pendingType)
        {
            pendingType = -1f;
            ShowType(selType);
        }
        if (departAt < 0f) HandleInput();
<<<<<<< Updated upstream
=======

        AnimatePanels();
>>>>>>> Stashed changes
        AnimateTrain(dt);
        UpdateCards();
        if (departAt >= 0f)
        {
            float elapsed = t - departAt;
            fade.color = new Color(0, 0, 0, Mathf.Clamp01((elapsed - .75f) / .45f));
            if (elapsed > 1.25f) Depart();
        }
    }

    int RowCount => types.Length + mods.Length + 1;
    bool Coupled => pendingType < 0f && wagon != null && t - wagon.arrived >= ArriveTime;

    void HandleInput()
    {
        if (MenuWindow.CancelPressed())
        {
            if (focus == RowCount - 1) SetFocus(types.Length + selMod, false);
            else if (focus >= types.Length) SetFocus(selType, false);
            return;
        }
        if (UIKit.Up || UIKit.Left) SetFocus((focus - 1 + RowCount) % RowCount, true);
        if (UIKit.Down || UIKit.Right) SetFocus((focus + 1) % RowCount, true);
        int digit = UIKit.DigitPressed();
        if (digit >= 0 && digit < RowCount)
        {
            SetFocus(digit, true);
            if (digit == RowCount - 1) StartDepart();
            return;
        }

        bool moved = UIKit.MouseMoved();
        for (int i = 0; i < RowCount; i++)
        {
            if (!UIKit.MouseOver(CardAt(i).frame.rectTransform)) continue;
            if (moved || UIKit.Click) SetFocus(i, true);
            if (UIKit.Click)
            {
                if (i == RowCount - 1) StartDepart();
                return;
            }
        }

        if (!UIKit.Confirm) return;
        if (focus < types.Length) SetFocus(types.Length + selMod, false);
        else if (focus < RowCount - 1) SetFocus(RowCount - 1, false);
        else StartDepart();
    }

    CardView CardAt(int row)
    {
        if (row < types.Length) return typeCards[row];
        if (row < RowCount - 1) return modCards[row - types.Length];
        return button;
    }

    void SetFocus(int row, bool select)
    {
        if (row != focus) Sfx.Play("ui_move", 1f, 1f, .03f);
        focus = row;
        if (!select) return;
        if (row < types.Length && row != selType)
        {
            selType = row;
            if (pendingType < 0f) ShowType(selType);
        }
        else if (row >= types.Length && row < RowCount - 1)
        {
            selMod = row - types.Length;
        }
        UpdateInfo();
    }

    static string Enemies(WagonType type) => type.id switch
    {
        "winter" => "Spirits, mites, golem",
        "cargo" => "Rats, crew, guard",
        "luxury" => "Ghosts, guards, crew",
        "engine" => "Boss: The Conductor",
        _ => type.enemies
    };

    static string Effect(WagonModifier mod) => mod.id switch
    {
        "armored" => "- Foe HP +50%",
        "haste" => "- Foes and shots +25% speed",
        "crowded" => "- +1 wave, 30% more foes",
        "darkness" => "- Low visibility",
        "medic" => "+2 hearts, foe HP +20%",
        "storm" => "+ Mana x2, shots 15% faster",
        "glass" => "- Half i-frames, damage x1.6",
        _ => "No extra hazards"
    };

    void UpdateInfo()
    {
        var type = types[selType];
        var mod = mods[selMod];
        infoTitle.text = type == WagonCatalog.Engine ? "THE ENGINE / BOSS" : type.title;
        infoEnemies.text = Enemies(type);
        infoMechanic.text = type.mechanic;
        infoMod.text = Effect(mod);
        infoMod.color = mod.id == "calm" ? UIKit.TextDim : mod.positive ? UIKit.Good : UIKit.Bad;
        infoXp.text = "XP x" + (type.xpBonus * mod.xp).ToString("0.##", CultureInfo.InvariantCulture);
        for (int i = 0; i < detailStars.Count; i++)
            detailStars[i].sprite = RunArt.Sprite(i < type.stars ? "star" : "star_empty");
    }

    void UpdateCards()
    {
        for (int i = 0; i < RowCount; i++)
        {
            var card = CardAt(i);
            bool active = i == focus;
            bool picked = i == selType || i == types.Length + selMod;
            bool depart = i == RowCount - 1;
            bool locked = depart && (!Coupled || departAt >= 0f);
            bool pressed = depart && departAt >= 0f && t - departAt < .18f;
            card.frame.sprite = (active || picked || pressed) && selectedFrame != null ? selectedFrame : cardFrame;
            card.frame.color = locked && !pressed ? UIKit.TextDim : pressed ? UIKit.Gold : Color.white;
            card.arrow.enabled = active && !locked;
            card.selectedMark.enabled = picked && !active;
            if (depart)buttonText.color = locked && !pressed ? UIKit.TextDim : UIKit.Text;
        }
    }

    void StartDepart()
    {
        if (!Coupled || departAt >= 0f) return;
        departAt = t;
        buttonText.text = "Departing";
        Sfx.Play("whistle", .9f, 1f, 0f);
        for (int i = 0; i < 3; i++) AddSmoke(LocoX + 57 - i * 4, RailTop - 39 - i * 2, t - i * .13f);
    }

    void Depart()
    {
        var hp = PlayerHealth.Instance;
        RunState.EnterNextWagon(types[selType], mods[selMod], hp != null ? hp.Hearts : -1);
        RunDirector.FadeInNextScene = true;
        GameMenus.ResetAll();
        SceneManager.LoadScene(types[selType].scene);
    }

    TrainView TrainCar(string key, int x, bool engine)
    {
        var rect = Rect(train, key, x, RailTop, 0, 0);
        var body = SpriteImage(rect, "Body", key, 0, engine ? -36 : -29);
        var hubs = engine ? new[] { 31, 45, 59 } : new[] { 16, 61 };
        var wheels = new RawImage[hubs.Length];
        for (int i = 0; i < wheels.Length; i++)wheels[i] = SpriteImage(rect, $"Wheel{i}", "wheel_0", hubs[i] - 4, -9);
        if (!engine)rect.SetAsFirstSibling();
        return new TrainView { root = rect, body = body, wheels = wheels };
    }

    void ShowType(int index)
    {
        if (wagon != null && wagon.type == types[index]) return;
        if (wagon != null)
        {
            wagon.leaveX = wagon.root.anchoredPosition.x;
            wagon.leaves = t;
            leaving.Add(wagon);
        }
        wagon = TrainCar(types[index].sprite, -78, false);
        wagon.type = types[index];
        wagon.arrived = t;
    }

    void AnimateTrain(float dt)
    {
        float speed = mods[selMod].id == "haste" ? 1.45f : 1f;
        float shift = 0;
        if (departAt >= 0f)
        {
            float k = UIKit.EaseInCubic((t - departAt) / 1.2f);
            speed += k * 5;
            shift = Mathf.Round(174 * k);
        }
        travel += dt * speed;
        Scroll(mountains, travel * 5);
        Scroll(woods, travel * 11);
        Scroll(tracks, travel * 30);
        var wheel = Texture("wheel_" + (Mathf.FloorToInt(travel * 9) % 4));
        Position(loco, LocoX + shift, 0, wheel);
        if (wagon != null)
        {
            float age = t - wagon.arrived;
            float x = Mathf.Lerp(-78, SlotX, UIKit.EaseOutCubic(age / ArriveTime));
            Position(wagon, x + shift, .7f, wheel);
            if (age >= ArriveTime && age - dt < ArriveTime && age >= 0)
                Sfx.Play("coupling");
        }
        for (int i = leaving.Count - 1; i >= 0; i--)
        {
            var car = leaving[i];
            float k = (t - car.leaves) / LeaveTime;
            if (k >= 1)
            {
                Destroy(car.root.gameObject);
                leaving.RemoveAt(i);
            }
            else Position(car, car.leaveX - UIKit.EaseInCubic(k) * 96, 1.3f, wheel);
        }

        if (t >= nextPuff)
        {
            nextPuff = t + .22f / speed;
            AddSmoke(LocoX + shift + 54, RailTop - 36, t);
        }
        AnimateSmoke();
    }

    void Position(TrainView car, float x, float phase, Texture2D wheel)
    {
        car.root.anchoredPosition = new Vector2(Mathf.Round(x), -RailTop);
        int y = car == loco ? -36 : -29;
        int bob = Mathf.Sin(travel * 6 + phase) > .65f ? 1 : 0;
        car.body.rectTransform.anchoredPosition = new Vector2(0, -y + bob);
        foreach (var image in car.wheels)image.texture = wheel;
    }

    void AddSmoke(float x, float y, float born)
    {
        var image = SpriteImage(preview, "Steam", "steam", Mathf.RoundToInt(x), Mathf.RoundToInt(y));
        smoke.Add(new Puff { image = image, start = new Vector2(x, y), born = born });
    }

    void AnimateSmoke()
    {
        for (int i = smoke.Count - 1; i >= 0; i--)
        {
            var puff = smoke[i];
            float age = t - puff.born;
            if (age >= .78f)
            {
                Destroy(puff.image.gameObject);
                smoke.RemoveAt(i);
                continue;
            }
            puff.image.rectTransform.anchoredPosition = new Vector2(Mathf.Round(puff.start.x - age * 24), -Mathf.Round(puff.start.y - age * 14));
            Color c = Color.white;
            c.a = Mathf.Clamp01(1 - age / .78f);
            puff.image.color = c;
        }
    }

    static void Scroll(RawImage layer, float pixels)
    {
        if (layer.texture == null) return;
        Rect uv = layer.uvRect;
        uv.x = Mathf.Repeat(Mathf.Round(pixels), layer.texture.width) / layer.texture.width;
        layer.uvRect = uv;
    }

    void OnDestroy()
    {
        foreach (var sprite in frameSprites)Destroy(sprite);
        if (current != this) return;
        current = null;
        if (departAt < 0 || GameMenus.Blocking)GameMenus.Pop();
    }
}
