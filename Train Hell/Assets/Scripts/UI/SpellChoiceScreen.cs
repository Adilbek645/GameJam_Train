using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using System.Text.RegularExpressions;

/// <summary>
/// Выбор заклинания: перед забегом (одно из всех) и при новом уровне (новое заклинание или прокачка старого).
/// Карточки падают сверху, выбранная покачивается; выбор — клавиши ←/→ + Enter, цифры, мышь, геймпад.
/// Игра на паузе, пока экран открыт.
/// </summary>
public class SpellChoiceScreen : MonoBehaviour
{
    enum Kind { NewSpell, Upgrade, Heal, MaxMana, MaxHeart, MagePerk }

    class Choice
    {
        public Kind kind;
        public SpellDefinition spell;
        public MagePerk perk;
        public int toLevel;
        public string title, tag, desc;
        public Color tagColor;
        public Color accent;
        public Sprite icon;
        public Sprite[] frames;
    }

    class Card
    {
        public Choice choice;
        public RectTransform rt;
        public UIKit.Panel panel;
        public Image preview;
        public Image flash;
        public Vector2 home;
        public float delay;
    }

    public static bool IsOpen => current != null;
    static SpellChoiceScreen current;

    bool isStart;
    readonly List<Card> cards = new List<Card>();
    int selected;
    float t;            // время с открытия (без учёта паузы)
    float pickedAt = -1f;
    int picked = -1;
    Image dim;
<<<<<<< Updated upstream
    RectTransform titleRt, infoRt;
    Text infoText;
    int infoShown = -1;
=======
    RectTransform titleRt;
>>>>>>> Stashed changes
    Action onDone;

    // ---------- открыть ----------
    public static void ShowStart(List<SpellDefinition> pool, Action done = null)
    {
        var list = new List<Choice>();
        foreach (var s in pool)
            if (s != null) list.Add(SpellChoice(s, Kind.NewSpell, 1));
        Open(list, true, "CHOOSE A SPELL", "Your run starts here", done);
    }

    public static void ShowLevelUp(List<SpellDefinition> pool, Action done = null)
    {
        var options = new List<Choice>();
        foreach (var s in pool)
        {
            if (s == null) continue;
            var owned = RunState.Find(s);
            if (owned == null) options.Add(SpellChoice(s, Kind.NewSpell, 1));
            else if (owned.level < RunState.MaxSpellLevel) options.Add(SpellChoice(s, Kind.Upgrade, owned.level + 1));
        }
        var picks = new List<Choice>(WagonCatalog.Pick(options.ToArray(), 3));
        var bonuses = new[]
        {
            new Choice { kind = Kind.Heal, title = "First Aid", tag = "HEAL", accent = UIKit.Good, tagColor = UIKit.Good, desc = "Restore 2 hearts.", icon = RunArt.Sprite("hud_heart_big") },
            new Choice { kind = Kind.MaxMana, title = "Mana Crystal", tag = "MAX MANA", accent = UIKit.Mana, tagColor = UIKit.Mana, desc = "+20 max mana and a full refill.", icon = RunArt.Sprite("hud_mana") },
            new Choice { kind = Kind.MaxHeart, title = "Second Wind", tag = "MAX HEART", accent = UIKit.Bad, tagColor = UIKit.Bad, desc = "+1 max heart.", icon = RunArt.Sprite("hud_heart_big") },
        };
        int b = UnityEngine.Random.Range(0, bonuses.Length);
        while (picks.Count < 3) { picks.Add(bonuses[b % bonuses.Length]); b++; }
        Open(picks, false, $"LEVEL {RunState.Level}", "Choose a spell or reward", done);
    }

    /// <summary>Прокачка самого мага — на каждом втором новом вагоне.</summary>
    public static void ShowMageUpgrade(Action done = null)
    {
        var list = new List<Choice>();
        foreach (var p in MagePerks.Offer())
        {
            int lvl = MagePerks.Level(p.id);
            list.Add(new Choice
            {
                kind = Kind.MagePerk, perk = p, title = p.title, desc = p.cardText, icon = RunArt.Sprite(p.icon),
                tag = lvl > 0 ? $"MAGE LV {lvl + 1}" : "MAGE", tagColor = p.accent, accent = p.accent,
            });
        }
        Open(list, false, "MAGE UPGRADE", $"Car {RunState.WagonNumber}: the mage grows stronger", done);
    }

    static Choice SpellChoice(SpellDefinition s, Kind kind, int toLevel)
    {
        var c = new Choice
        {
            kind = kind, spell = s, toLevel = toLevel, title = s.displayName,
            icon = s.icon, frames = s.loopFrames != null && s.loopFrames.Length > 0 ? s.loopFrames : s.spawnFrames,
        };
        c.accent = Elements.Tint(s.element);
        if (kind == Kind.NewSpell)
        {
            c.tag = "NEW";
            c.tagColor = UIKit.Gold;
            c.desc = s.description;
        }
        else
        {
            c.tag = $"UPGRADE\nLV {toLevel - 1} > LV {toLevel}";
            c.tagColor = c.accent;
            c.desc = toLevel == 2 ? "Damage +30%, cooldown -15%" : "+1 shot, +1 pierce, bigger shots";
        }
        return c;
    }

    static void Open(List<Choice> choices, bool start, string title, string subtitle, Action done)
    {
        if (current != null || choices.Count == 0) { done?.Invoke(); return; }
        var go = new GameObject("SpellChoiceScreen");
        current = go.AddComponent<SpellChoiceScreen>();
        current.isStart = start;
        current.onDone = done;
        current.Build(choices, title, subtitle);
        GameMenus.Push();
    }

    // ---------- построение ----------
    void Build(List<Choice> choices, string title, string subtitle)
    {
        var canvas = UIKit.CreateCanvas(transform, "Canvas", 200).transform;
        dim = UIKit.StretchImage(canvas, "Dim", new Color(0.03f, 0.02f, 0.06f, 0f));

        titleRt = UIKit.Rect(canvas, "Title", new Vector2(0.5f, 1f), new Vector2(0, -10), new Vector2(300, 30));
        UIKit.Label(titleRt, title, 16, UIKit.Gold, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(300, 16));
        UIKit.Label(titleRt, subtitle, 8, UIKit.TextDim, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -18), new Vector2(300, 12));

        int n = choices.Count;
        int w = n >= 5 ? 58 : n == 4 ? 69 : 94;
        const int h = 104;
        int gap = n >= 5 ? 4 : 7;
        float total = n * w + (n - 1) * gap;
        for (int i = 0; i < n; i++)
        {
            var c = choices[i];
            var home = UIKit.Snap(new Vector2(-total * 0.5f + w * 0.5f + i * (w + gap), -2f));
            var p = UIKit.MakePanel(canvas, "Card" + i, new Vector2(0.5f, 0.5f), home + Vector2.up * 180f, new Vector2(w, h), UIKit.BorderDim, UIKit.Fill);
            var card = new Card { choice = c, rt = p.root, panel = p, home = home, delay = 0.06f + i * 0.055f };
            var content = p.Content;
            BuildCorners(content, c);
            var window = UIKit.Image(content, "SpellPreview", new Vector2(0.5f, 1f), new Vector2(0, -5), new Vector2(w - 12, 34), UIKit.Outline);
            UIKit.Image(window.transform, "ElementRule", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(w - 12, 1), c.accent);
            var sprite = c.frames != null && c.frames.Length > 0 ? c.frames[0] : c.icon;
            int scale = sprite != null && sprite.rect.width <= 16 && sprite.rect.height <= 16 ? 2 : 1;
            card.preview = UIKit.Icon(window.transform, "Preview", sprite, new Vector2(0.5f, 0.5f), Vector2.zero, scale);

            UIKit.Label(content, c.title, 8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -39), new Vector2(w - 7, 16));
            UIKit.Label(content, c.tag, 8, c.tagColor, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -55), new Vector2(w - 5, 16));
            var description = UIKit.Label(content, Highlight(CardText(c)), 8, UIKit.TextDim, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -69), new Vector2(w - 9, 24));
            description.supportRichText = true;
            card.flash = UIKit.StretchImage(content, "PickFlash", Color.clear);
            cards.Add(card);
        }

<<<<<<< Updated upstream
        var info = UIKit.MakePanel(canvas, "Info", new Vector2(0.5f, 0f), new Vector2(0f, -40f), new Vector2(298, 17), UIKit.BorderDim, UIKit.Fill);
        infoRt = info.root;
        infoText = UIKit.Label(info.Content, "", 8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(287, 10));
        infoText.supportRichText = true;
=======
>>>>>>> Stashed changes
        selected = 0;
        Sfx.Play("ui_open", 0.8f, 1f, 0f);
    }

    static void BuildCorners(Transform panel, Choice c)
    {
        // Place a different cut / cap at the card edges for each kind.
        var size = c.kind switch
        {
            Kind.NewSpell => new Vector2(8, 2),
            Kind.Upgrade => new Vector2(3, 7),
            Kind.Heal => new Vector2(4, 4),
            Kind.MaxMana => new Vector2(2, 9),
            Kind.MagePerk => new Vector2(5, 5),
            _ => new Vector2(7, 4)
        };
        UIKit.Image(panel, "LeftEdge", new Vector2(0f, 1f), Vector2.zero, size, c.tagColor);
        UIKit.Image(panel, "RightEdge", new Vector2(1f, 1f), Vector2.zero, size, c.tagColor);
        UIKit.Image(panel, "LeftBase", Vector2.zero, Vector2.zero, size, c.tagColor);
        UIKit.Image(panel, "RightBase", Vector2.right, Vector2.zero, size, c.tagColor);
    }

    static string CardText(Choice c)
    {
        if (c.kind == Kind.Upgrade)
            return c.toLevel == 2 ? "Damage +30%\nCooldown -15%" : "+1 shot, +1 pierce\nBigger shots";
        if (c.spell == null) return c.desc;
        return c.spell.element switch
        {
            Element.Fire => "Burn foes\nFire floor",
            Element.Ice => "Slow foes\nPierce 1",
            Element.Wind => "Push foes\nSpread FX",
            Element.Lightning => "Fast bolt\nChains",
            Element.Holy => "Smite foes\n1.5x Shade",
            _ => c.desc
        };
    }

    static string Highlight(string value) =>
        Regex.Replace(value ?? "", @"(?:[+-]\d+|\d+)(?:\.\d+)?(?:%|x)?", "<color=#FAD674>$0</color>");

    // ---------- логика ----------
    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        t += dt;
        dim.color = new Color(0.03f, 0.02f, 0.06f, Mathf.Lerp(0f, 0.72f, UIKit.EaseOutCubic(t * 4f)));
        titleRt.anchoredPosition = UIKit.Snap(new Vector2(0f, Mathf.LerpUnclamped(24f, -4f, UIKit.EaseOutBack(t * 3f))));

        if (picked < 0) HandleInput();
        Animate();

        if (picked >= 0 && t - pickedAt > 0.55f) Close();
    }

    void HandleInput()
    {
        if (t < 0.35f) return; // карточки ещё падают
        int n = cards.Count;
        if (UIKit.Left) Select((selected - 1 + n) % n);
        if (UIKit.Right) Select((selected + 1) % n);
        int digit = UIKit.DigitPressed();
        if (digit >= 0 && digit < n) { Select(digit); Pick(); return; }

        bool moved = UIKit.MouseMoved();
        for (int i = 0; i < n; i++)
            if (UIKit.MouseOver(cards[i].rt))
            {
                if (moved) Select(i);
                if (UIKit.Click) { Select(i); Pick(); return; }
            }
        if (UIKit.Confirm) Pick();
    }

    void Select(int i)
    {
        if (i == selected) return;
        selected = i;
        Sfx.Play("ui_move", 1f, 1f, 0.03f);
    }

    void Pick()
    {
        picked = selected;
        pickedAt = t;
        Apply(cards[picked].choice);
        Sfx.Play("card_pick", 1f, 1f, 0f);
        CameraFollow.Shake(0.05f, 0.1f);
    }

    void Animate()
    {
        for (int i = 0; i < cards.Count; i++)
        {
            var c = cards[i];
            bool sel = i == selected;
            float k = UIKit.EaseOutBack((t - c.delay) / 0.45f, 1.4f);
            Vector2 pos = Vector2.LerpUnclamped(c.home + Vector2.up * 180f, c.home, k);
            float squash = 0f;

            if (picked < 0)
            {
                // Без масштаба: дробный масштаб ломает пиксели шрифта — выбранная просто приподнята
                if (sel && t > 0.5f) pos.y += 3f + Mathf.Round((Mathf.Sin(t * 5f) + 1f) * 0.5f);
            }
            else
            {
                float pt = t - pickedAt;
                if (i == picked)
                {
                    // Выбранная: вспышка и подлёт к центру
                    squash = Mathf.Round(Mathf.Sin(Mathf.Clamp01(pt / 0.16f) * Mathf.PI) * 4f);
                    c.flash.color = new Color(UIKit.Gold.r, UIKit.Gold.g, UIKit.Gold.b, Mathf.Max(0f, 0.65f - pt * 3.5f));
                    pos = Vector2.Lerp(pos + Vector2.up * 4f, new Vector2(0f, -4f), UIKit.EaseOutCubic(pt / 0.3f));
                    c.panel.fill.color = Color.Lerp(UIKit.Gold, UIKit.FillLight, pt / 0.35f);
                }
                else
                {
                    // Остальные проваливаются вниз
                    pos.y -= UIKit.EaseInCubic(pt / 0.4f) * 220f;
                }
            }
            c.rt.anchoredPosition = UIKit.Snap(pos);
            c.rt.sizeDelta = new Vector2(c.rt.sizeDelta.x, 104f - squash);
            c.panel.border.color = sel ? c.choice.accent : Color.Lerp(UIKit.BorderDim, c.choice.accent, 0.42f);
            if (picked < 0) c.panel.fill.color = sel ? UIKit.FillLight : UIKit.Fill;
            if (sel) c.rt.SetAsLastSibling();

            // Анимация снаряда в окошке
            var frames = c.choice.frames;
            if (frames != null && frames.Length > 0 && c.choice.spell != null)
            {
                float fps = c.choice.spell.loopFps > 0 ? c.choice.spell.loopFps : 12f;
                c.preview.sprite = frames[Mathf.FloorToInt(t * fps) % frames.Length];
                float dx = sel ? Mathf.Round(Mathf.Sin(t * 4f) * 3f) : 0f;
                c.preview.rectTransform.anchoredPosition = new Vector2(dx, 0f);
            }
        }
        if (picked >= 0) dim.color = new Color(0.03f, 0.02f, 0.06f, Mathf.Lerp(0.72f, 0f, (t - pickedAt - 0.2f) / 0.35f));
    }

    void Apply(Choice c)
    {
        switch (c.kind)
        {
            case Kind.NewSpell:
            case Kind.Upgrade:
                if (isStart) RunState.Begin(c.spell, UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                else RunState.AddOrUpgrade(c.spell);
                break;
            case Kind.Heal:
                if (PlayerHealth.Instance != null) PlayerHealth.Instance.Heal(2);
                break;
            case Kind.MaxMana:
                RunState.MaxMana += 20f;
                RunState.Mana = RunState.MaxMana;
                break;
            case Kind.MaxHeart:
                RunState.BonusHearts++;
                var hp = PlayerHealth.Instance;
                if (hp != null) hp.SetHearts(hp.Hearts + 1, hp.maxHearts + 1);
                break;
            case Kind.MagePerk:
                MagePerks.Take(c.perk);
                break;
        }
    }

    void Close()
    {
        if (current == this) current = null;
        GameMenus.Pop();
        var done = onDone;
        Destroy(gameObject);
        done?.Invoke();
    }

    void OnDestroy()
    {
        if (current == this) { current = null; GameMenus.Pop(); }
    }
}
