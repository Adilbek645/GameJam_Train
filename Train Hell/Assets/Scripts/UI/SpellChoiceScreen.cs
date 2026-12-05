using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Выбор заклинания: перед забегом (одно из всех) и при новом уровне (новое заклинание или прокачка старого).
/// Карточки падают сверху, выбранная покачивается; выбор — клавиши ←/→ + Enter, цифры, мышь, геймпад.
/// Игра на паузе, пока экран открыт.
/// </summary>
public class SpellChoiceScreen : MonoBehaviour
{
    enum Kind { NewSpell, Upgrade, Heal, MaxMana, MaxHeart }

    class Choice
    {
        public Kind kind;
        public SpellDefinition spell;
        public int toLevel;
        public string title, tag, desc;
        public Color tagColor;
        public Sprite icon;
        public Sprite[] frames;
    }

    class Card
    {
        public Choice choice;
        public RectTransform rt;
        public UIKit.Panel panel;
        public Image preview;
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
    RectTransform titleRt, infoRt;
    Text infoText;
    int infoShown = -1;
    Action onDone;

    // ---------- открыть ----------
    public static void ShowStart(List<SpellDefinition> pool, Action done = null)
    {
        var list = new List<Choice>();
        foreach (var s in pool)
            if (s != null) list.Add(SpellChoice(s, Kind.NewSpell, 1));
        Open(list, true, "ВЫБЕРИТЕ НАЧАЛЬНОЕ ЗАКЛИНАНИЕ", "Остальные школы магии откроются с новыми уровнями", done);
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
            new Choice { kind = Kind.Heal, title = "Аптечка", tag = "БОНУС", tagColor = UIKit.Good, desc = "Восстановить 2 сердца", icon = RunArt.Sprite("hud_heart_big") },
            new Choice { kind = Kind.MaxMana, title = "Кристалл маны", tag = "БОНУС", tagColor = UIKit.Mana, desc = "+20 к максимуму маны и полный запас", icon = RunArt.Sprite("hud_mana") },
            new Choice { kind = Kind.MaxHeart, title = "Второе дыхание", tag = "БОНУС", tagColor = UIKit.Good, desc = "+1 сердце к максимуму", icon = RunArt.Sprite("hud_heart_big") },
        };
        int b = UnityEngine.Random.Range(0, bonuses.Length);
        while (picks.Count < 3) { picks.Add(bonuses[b % bonuses.Length]); b++; }
        Open(picks, false, $"НОВЫЙ УРОВЕНЬ!  УР. {RunState.Level}", "Новое заклинание или прокачка старого", done);
    }

    static Choice SpellChoice(SpellDefinition s, Kind kind, int toLevel)
    {
        var c = new Choice
        {
            kind = kind, spell = s, toLevel = toLevel, title = s.displayName,
            icon = s.icon, frames = s.loopFrames != null && s.loopFrames.Length > 0 ? s.loopFrames : s.spawnFrames,
        };
        if (kind == Kind.NewSpell)
        {
            c.tag = "НОВОЕ";
            c.tagColor = UIKit.Good;
            c.desc = s.description;
        }
        else
        {
            c.tag = $"УР. {toLevel - 1} → {toLevel}";
            c.tagColor = UIKit.Gold;
            c.desc = RunState.UpgradeText(toLevel);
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
        UIKit.Label(titleRt, title, 13, UIKit.Gold, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(300, 16));
        UIKit.Label(titleRt, subtitle, 8, UIKit.TextDim, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -15), new Vector2(300, 12));

        int n = choices.Count;
        float w = n >= 5 ? 60f : n == 4 ? 70f : 84f;
        float h = 84f, gap = n >= 5 ? 3f : 8f;
        float total = n * w + (n - 1) * gap;
        for (int i = 0; i < n; i++)
        {
            var c = choices[i];
            var home = new Vector2(-total * 0.5f + w * 0.5f + i * (w + gap), 7f);
            var p = UIKit.MakePanel(canvas, "Card" + i, new Vector2(0.5f, 0.5f), home + Vector2.up * 200f, new Vector2(w, h), UIKit.BorderDim, UIKit.Fill);
            var card = new Card { choice = c, rt = p.root, panel = p, home = home, delay = 0.08f + i * 0.07f };
            var content = p.Content;

            UIKit.Label(content, c.tag, 7, c.tagColor, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -2), new Vector2(w, 10));

            // Окно предпросмотра: снаряд летит на месте
            var window = UIKit.Image(content, "Window", new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(w - 10, 30), new Color(0.06f, 0.05f, 0.1f, 1f));
            var sprite = c.frames != null && c.frames.Length > 0 ? c.frames[0] : c.icon;
            // Целый масштаб, чтобы кадр влез в окошко (святая пуля — 32 px, остальные — 16 px)
            float scale = 2f;
            if (sprite != null) scale = Mathf.Max(1f, Mathf.Floor(Mathf.Min(2f, (w - 14f) / sprite.rect.width, 28f / sprite.rect.height)));
            card.preview = UIKit.Icon(window.transform, "Preview", sprite, new Vector2(0.5f, 0.5f), Vector2.zero, scale);
            if (c.icon != null && c.frames != null && c.frames.Length > 0)
                UIKit.Icon(window.transform, "Icon", c.icon, new Vector2(0f, 1f), new Vector2(1, -1), 1f);

            // Название — до двух строк; описание выбранной карточки — в полосе под карточками
            // (в узкую карточку оно не влезает: пиксельный шрифт меньше 8 не бывает)
            UIKit.Label(content, c.title, 8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0, -44), new Vector2(w - 6, 18));

            // Уровень заклинания точками
            if (c.spell != null)
                for (int l = 1; l <= RunState.MaxSpellLevel; l++)
                {
                    bool on = l <= c.toLevel;
                    bool fresh = l == c.toLevel;
                    var pip = UIKit.Image(content, "Pip", new Vector2(0.5f, 0f), new Vector2((l - 2) * 7f, 11f), new Vector2(5, 3),
                                          on ? (fresh ? UIKit.Gold : new Color(0.75f, 0.65f, 0.45f)) : new Color(0.25f, 0.22f, 0.3f));
                }
            UIKit.Label(content, $"[{i + 1}]", 7, new Color(0.45f, 0.43f, 0.55f), TextAnchor.LowerCenter, new Vector2(0.5f, 0f), new Vector2(0, 1), new Vector2(w, 9));
            cards.Add(card);
        }

        // Полоса с описанием выбранной карточки (над HUD)
        var info = UIKit.MakePanel(canvas, "Info", new Vector2(0.5f, 0f), new Vector2(0f, -40f), new Vector2(300, 26), UIKit.BorderDim, UIKit.Fill);
        infoRt = info.root;
        infoText = UIKit.Label(info.Content, "", 8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(290, 20));
        selected = 0;
        Sfx.Play("ui_open", 0.8f, 1f, 0f);
    }

    // ---------- логика ----------
    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        t += dt;
        dim.color = new Color(0.03f, 0.02f, 0.06f, Mathf.Lerp(0f, 0.72f, UIKit.EaseOutCubic(t * 4f)));
        titleRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(30f, -10f, UIKit.EaseOutBack(t * 3f)));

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
            Vector2 pos = Vector2.Lerp(c.home + Vector2.up * 200f, c.home, k);
            float scale = 1f;

            if (picked < 0)
            {
                // Без масштаба: дробный масштаб ломает пиксели шрифта — выбранная просто приподнята
                if (sel && t > 0.5f) pos.y += 4f + Mathf.Round(Mathf.Sin(t * 5f) * 1.5f);
            }
            else
            {
                float pt = t - pickedAt;
                if (i == picked)
                {
                    // Выбранная: вспышка и подлёт к центру
                    scale = 1f + Mathf.Sin(Mathf.Clamp01(pt / 0.25f) * Mathf.PI) * 0.18f;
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
            c.rt.localScale = Vector3.one * scale;
            c.panel.border.color = sel ? (Mathf.Repeat(t * 3f, 1f) < 0.5f ? UIKit.Gold : UIKit.Border) : UIKit.BorderDim;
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

        // Описание: выезжает снизу вместе с карточками, после выбора уезжает вниз
        if (infoShown != selected)
        {
            infoShown = selected;
            infoText.text = cards[selected].choice.desc;
        }
        float iy = Mathf.Lerp(-40f, 25f, UIKit.EaseOutBack((t - 0.25f) / 0.4f));
        if (picked >= 0) iy -= UIKit.EaseInCubic((t - pickedAt) / 0.35f) * 80f;
        infoRt.anchoredPosition = UIKit.Snap(new Vector2(0f, iy));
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
