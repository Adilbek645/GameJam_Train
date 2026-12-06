using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Кодекс и магазин в главном меню. Кнопки «Codex» и «Shop» добавляются в колонку главного меню
/// при запуске (копии кнопки «Controls»), сверху справа — сколько у игрока π.
/// </summary>
public static class MetaMenu
{
    public static void Install(MainMenu menu)
    {
        if (menu == null || menu.mainWindow == null) return;
        var column = menu.mainWindow.transform;
        var template = column.Find("Controls");
        if (template == null || column.Find("Codex") != null) return;

        int index = template.GetSiblingIndex();
        AddButton(template, "Codex", "Codex", index + 1, menu.OpenCodex);
        AddButton(template, "Shop", "Shop  π", index + 2, menu.OpenShop);

        // Колонка выросла на две кнопки — растёт вниз, верх остаётся под заголовком
        var rt = (RectTransform)column;
        float grow = 2f * (((RectTransform)template).sizeDelta.y + 3f);
        rt.sizeDelta += new Vector2(0f, grow);
        rt.anchoredPosition -= new Vector2(0f, grow * 0.5f);

        // Подзаголовок — под «цифровой» поезд
        var sub = menu.transform.Find("Subtitle");
        var subText = sub != null ? sub.GetComponent<Text>() : null;
        if (subText != null) subText.text = "Solve your way through the digital train";
        // Название игры — Bullet Train (и в сцене, на случай если открыта её старая копия)
        var title = menu.transform.Find("Title");
        var titleText = title != null ? title.GetComponent<Text>() : null;
        if (titleText != null) titleText.text = "BULLET TRAIN";

        var pi = UIKit.Label(menu.transform, "", 8, UIKit.Gold, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(-6, -4), new Vector2(120, 10));
        pi.gameObject.name = "PiBalance";
        pi.gameObject.AddComponent<PiLabel>().text = pi;
    }

    static void AddButton(Transform template, string name, string label, int sibling, UnityEngine.Events.UnityAction action)
    {
        var go = UnityEngine.Object.Instantiate(template.gameObject, template.parent);
        go.name = name;
        go.transform.SetSiblingIndex(sibling);
        var text = go.GetComponentInChildren<Text>();
        if (text != null) text.text = label;
        var b = go.GetComponent<Button>();
        b.onClick = new Button.ButtonClickedEvent(); // без старых связей «Controls»
        b.onClick.AddListener(action);
    }

    /// <summary>Подпись «π 123» — обновляется после покупок.</summary>
    class PiLabel : MonoBehaviour
    {
        public Text text;
        void OnEnable() { MetaProgress.Changed += Refresh; Refresh(); }
        void OnDisable() => MetaProgress.Changed -= Refresh;
        void Refresh() { if (text != null) text.text = $"π {MetaProgress.Pi}"; }
    }
}

/// <summary>Общее у окон кодекса и магазина: рамка, заголовок, выбор плиток стрелками и мышью, «Назад».</summary>
public abstract class MetaWindow : MonoBehaviour
{
    protected Transform window;
    protected readonly List<RectTransform> tiles = new List<RectTransform>();
    protected int focus;
    protected int columns = 1;
    Action onClose;
    RectTransform back;
    float t;

    protected void BuildFrame(string title, Vector2 size, Action close)
    {
        onClose = close;
        var canvas = UIKit.CreateCanvas(transform, "Canvas", 60).transform;
        UIKit.StretchImage(canvas, "Dim", new Color(0.03f, 0.02f, 0.06f, 0.6f)).raycastTarget = true;
        var frame = NeonUI.Skin(RunArt.Sprite("ui_window"));
        Image bg;
        if (frame != null)
        {
            bg = UIKit.Image(canvas, "Window", new Vector2(0.5f, 0.5f), Vector2.zero, size, NeonUI.WindowShade, frame);
            bg.type = Image.Type.Sliced;
        }
        else bg = UIKit.MakePanel(canvas, "Window", new Vector2(0.5f, 0.5f), Vector2.zero, size, UIKit.Border, UIKit.Fill).outline;
        window = bg.transform;
        UIKit.Label(window, title, 8, UIKit.Gold, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -4), new Vector2(size.x - 10, 10));

        var b = UIKit.MakePanel(window, "Back", new Vector2(1f, 0f), new Vector2(-6, 5), new Vector2(46, 13), UIKit.BorderDim, UIKit.Fill);
        UIKit.Label(b.Content, "Back", 8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44, 10));
        back = b.root;
        Sfx.Play("ui_open", 0.8f, 1f, 0f);
    }

    protected virtual void Update()
    {
        t += Time.unscaledDeltaTime;
        if (t < 0.15f) return;
        if (MenuWindow.CancelPressed() || (UIKit.Click && UIKit.MouseOver(back))) { Close(); return; }

        int n = tiles.Count;
        if (n == 0) return;
        int old = focus;
        if (UIKit.Right) focus = Mathf.Min(n - 1, focus + 1);
        if (UIKit.Left) focus = Mathf.Max(0, focus - 1);
        if (UIKit.Down) focus = Mathf.Min(n - 1, focus + columns);
        if (UIKit.Up) focus = Mathf.Max(0, focus - columns);
        bool moved = UIKit.MouseMoved();
        for (int i = 0; i < n; i++)
            if (UIKit.MouseOver(tiles[i]))
            {
                if (moved) focus = i;
                if (UIKit.Click) { focus = i; Activate(i); }
            }
        if (focus != old) { Sfx.Play("ui_move", 0.8f, 1f, 0.03f); Refresh(); }
        if (UIKit.Confirm) Activate(focus);
    }

    protected virtual void Activate(int index) { }
    protected abstract void Refresh();

    void Close()
    {
        Sfx.Play("ui_confirm", 0.6f, 1f, 0f);
        Destroy(gameObject);
        onClose?.Invoke();
    }
}

/// <summary>
/// Кодекс, две вкладки:
///   UPGRADES — все математические улучшения и задачи тысячелетия (найденное в сундуках / решённое — открыто);
///   BESTIARY — все враги-фигуры и боссы: открываются после первого убийства, до этого — тёмный силуэт и «???».
/// Вкладки: Tab, LB / RB на геймпаде или клик по заголовку вкладки. Выбранная запись описана внизу.
/// </summary>
public class CodexWindow : MetaWindow
{
    class Page
    {
        public GameObject root;
        public UIKit.Panel tab;
        public readonly List<UIKit.Panel> panels = new List<UIKit.Panel>();
        public readonly List<object> entries = new List<object>();
        public int columns;
    }

    readonly List<Page> pages = new List<Page>();
    int page;
    Text detailTitle, detailDesc;

    public static void Show(Action onClose) => new GameObject("CodexWindow").AddComponent<CodexWindow>().Build(onClose);

    void Build(Action onClose)
    {
        BuildFrame("CODEX", new Vector2(310, 176), onClose);
        BuildUpgrades(NewPage($"UPGRADES {MetaProgress.DiscoveredUpgrades}/{MathUpgrades.All.Length}", -100));
        int kills = 0;
        foreach (var e in ShapeBestiary.Catalog) if (MetaProgress.Discovered(ShapeBestiary.KillKey(e.key))) kills++;
        BuildBestiary(NewPage($"BESTIARY {kills}/{ShapeBestiary.Catalog.Count}", 0));
        BuildTerminals(NewPage("TERMINALS", 100));

        detailTitle = UIKit.Label(window, "", 8, UIKit.Text, TextAnchor.UpperLeft, new Vector2(0f, 0f), new Vector2(10, 22), new Vector2(230, 10));
        detailTitle.rectTransform.pivot = new Vector2(0f, 0f);
        detailTitle.supportRichText = true;
        detailDesc = UIKit.Label(window, "", 8, UIKit.TextDim, TextAnchor.UpperLeft, new Vector2(0f, 0f), new Vector2(10, 6), new Vector2(230, 16));
        detailDesc.rectTransform.pivot = new Vector2(0f, 0f);
        ShowPage(0);
    }

    Page NewPage(string title, float tabX)
    {
        var p = new Page();
        p.root = new GameObject("Page", typeof(RectTransform));
        var rt = (RectTransform)p.root.transform;
        rt.SetParent(window, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        p.tab = UIKit.MakePanel(window, "Tab", new Vector2(0.5f, 1f), new Vector2(tabX, -15), new Vector2(96, 12), UIKit.BorderDim, UIKit.Fill);
        UIKit.Label(p.tab.Content, title, 8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(94, 10));
        pages.Add(p);
        return p;
    }

    void Add(Page p, UIKit.Panel panel, object entry)
    {
        p.panels.Add(panel);
        p.entries.Add(entry);
    }

    // ---------- вкладка «Улучшения» ----------
    void BuildUpgrades(Page pg)
    {
        var parent = pg.root.transform;
        pg.columns = 9;
        const int tw = 31, th = 18, gap = 3;
        float left = -(pg.columns * tw + (pg.columns - 1) * gap) * 0.5f + tw * 0.5f;
        for (int i = 0; i < MathUpgrades.All.Length; i++)
        {
            var u = MathUpgrades.All[i];
            bool known = MetaProgress.Discovered(u.id);
            var pos = new Vector2(left + (i % pg.columns) * (tw + gap), -30 - (i / pg.columns) * (th + gap));
            var p = UIKit.MakePanel(parent, "Upgrade", new Vector2(0.5f, 1f), pos, new Vector2(tw, th), known ? Rarities.Color(u.rarity) : UIKit.BorderDim, UIKit.Fill);
            UIKit.Label(p.Content, known ? u.symbol : "?", 8, known ? Color.white : UIKit.TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(tw, 10))
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            Add(pg, p, u);
        }
        // Задачи тысячелетия — отдельной строкой
        int rows = (MathUpgrades.All.Length + pg.columns - 1) / pg.columns;
        float py = -30 - rows * (th + gap) - 2;
        int pn = ShapeBestiary.Problems.Length;
        const int pw = 46;
        float pleft = -(pn * pw + (pn - 1) * gap) * 0.5f + pw * 0.5f;
        for (int i = 0; i < pn; i++)
        {
            var pr = ShapeBestiary.Problems[i];
            bool solved = MetaProgress.Discovered("boss_" + pr.id);
            var p = UIKit.MakePanel(parent, "Problem", new Vector2(0.5f, 1f), new Vector2(pleft + i * (pw + gap), py), new Vector2(pw, th), solved ? UIKit.Gold : UIKit.BorderDim, UIKit.Fill);
            UIKit.Label(p.Content, solved ? pr.formula : "?", 8, solved ? UIKit.Gold : UIKit.TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(pw, 10))
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            Add(pg, p, pr);
        }
    }

    // ---------- вкладка «Бестиарий» ----------
    void BuildBestiary(Page pg)
    {
        var parent = pg.root.transform;
        var all = ShapeBestiary.Catalog;
        var mobs = all.FindAll(e => !e.boss);
        var bosses = all.FindAll(e => e.boss);

        // Фигуры: 8 колонок по 2 ряда (16 фигур), боссы — крупнее, строкой ниже
        pg.columns = 8;
        const int tw = 33, th = 26, gap = 3;
        float left = -(pg.columns * tw + (pg.columns - 1) * gap) * 0.5f + tw * 0.5f;
        for (int i = 0; i < mobs.Count; i++)
        {
            var pos = new Vector2(left + (i % pg.columns) * (tw + gap), -30 - (i / pg.columns) * (th + gap));
            Add(pg, Tile(parent, mobs[i], pos, new Vector2(tw, th)), mobs[i]);
        }
        int rows = (mobs.Count + pg.columns - 1) / pg.columns;
        float by = -30 - rows * (th + gap) - 2;
        const int bw = 46;
        float bleft = -(bosses.Count * bw + (bosses.Count - 1) * gap) * 0.5f + bw * 0.5f;
        for (int i = 0; i < bosses.Count; i++)
            Add(pg, Tile(parent, bosses[i], new Vector2(bleft + i * (bw + gap), by), new Vector2(bw, 30)), bosses[i]);
    }

    /// <summary>Плитка бестиария: фигура (силуэт, пока не убит) в рамке; боссы — в золотой.</summary>
    UIKit.Panel Tile(Transform parent, ShapeBestiary.Entry e, Vector2 pos, Vector2 size)
    {
        bool known = MetaProgress.Discovered(ShapeBestiary.KillKey(e.key));
        Color border = !known ? UIKit.BorderDim : e.boss ? UIKit.Gold : Color.Lerp(e.spec.color, UIKit.BorderDim, 0.3f);
        var p = UIKit.MakePanel(parent, e.key, new Vector2(0.5f, 1f), pos, size, border, UIKit.Fill);
        var icon = UIKit.Image(p.Content, "Shape", new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(6, 6),
            known ? Color.white : new Color(0.02f, 0.02f, 0.05f, 0.9f), e.Icon);
        icon.preserveAspect = true;
        if (!known) UIKit.Label(p.Content, "?", 8, UIKit.TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
        return p;
    }

    // ---------- вкладка «Терминалы» ----------
    /// <summary>
    /// Шесть терминалов сеткой 3×2 (экранчик с символом и формула), под ней — общие правила.
    /// Что делает выбранный терминал за тебя и что — если его взломали, написано внизу окна.
    /// </summary>
    void BuildTerminals(Page pg)
    {
        var parent = pg.root.transform;
        var kinds = FunctionTerminal.AllKinds;
        pg.columns = 3;
        const int tw = 92, th = 28, gap = 4;
        float left = -(pg.columns * tw + (pg.columns - 1) * gap) * 0.5f + tw * 0.5f;
        for (int i = 0; i < kinds.Length; i++)
        {
            var k = kinds[i];
            Color c = FunctionTerminal.ColorOf(k);
            var pos = new Vector2(left + (i % pg.columns) * (tw + gap), -30 - (i / pg.columns) * (th + gap));
            var p = UIKit.MakePanel(parent, "Terminal", new Vector2(0.5f, 1f), pos, new Vector2(tw, th), Color.Lerp(c, UIKit.BorderDim, 0.3f), UIKit.Fill);
            var box = UIKit.Image(p.Content, "Screen", new Vector2(0f, 0.5f), new Vector2(3, 0), new Vector2(26, 20), new Color(0.04f, 0.06f, 0.13f));
            box.rectTransform.pivot = new Vector2(0f, 0.5f);
            UIKit.Label(box.transform, FunctionTerminal.Symbol(k), 8, c, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26, 10))
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            var f = UIKit.Label(p.Content, FunctionTerminal.Formula(k), 8, UIKit.Text, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(33, 0), new Vector2(56, 10));
            f.rectTransform.pivot = new Vector2(0f, 0.5f);
            f.horizontalOverflow = HorizontalWrapMode.Overflow;
            Add(pg, p, k);
        }
        int rows = (kinds.Length + pg.columns - 1) / pg.columns;
        float ry = -30 - rows * (th + gap) - 4;
        var r1 = UIKit.Label(parent, "<color=#9CF5A8>E nearby</color> — your effect, 25 s cooldown (×1.5 at a boss)", 8, UIKit.TextDim, TextAnchor.UpperCenter,
            new Vector2(0.5f, 1f), new Vector2(0, ry), new Vector2(296, 10));
        r1.supportRichText = true;
        var r2 = UIKit.Label(parent, "<color=#FF6B6B>Enemy bullet in the screen</color> — HACKED, 8 s cooldown", 8, UIKit.TextDim, TextAnchor.UpperCenter,
            new Vector2(0.5f, 1f), new Vector2(0, ry - 11), new Vector2(296, 10));
        r2.supportRichText = true;
    }

    // ---------- переключение и описание ----------
    void ShowPage(int index)
    {
        page = index;
        for (int i = 0; i < pages.Count; i++)
        {
            bool on = i == page;
            pages[i].root.SetActive(on);
            pages[i].tab.border.color = on ? UIKit.Gold : UIKit.BorderDim;
            pages[i].tab.fill.color = on ? UIKit.FillLight : UIKit.Fill;
        }
        tiles.Clear();
        foreach (var p in pages[page].panels) tiles.Add(p.root);
        columns = pages[page].columns;
        focus = 0;
        Refresh();
    }

    protected override void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        var pad = UnityEngine.InputSystem.Gamepad.current;
        bool next = (kb != null && kb.tabKey.wasPressedThisFrame) || (pad != null && pad.rightShoulder.wasPressedThisFrame);
        bool prev = pad != null && pad.leftShoulder.wasPressedThisFrame;
        int clicked = -1;
        if (UIKit.Click)
            for (int i = 0; i < pages.Count; i++)
                if (UIKit.MouseOver(pages[i].tab.root)) clicked = i;
        if (next || prev || (clicked >= 0 && clicked != page))
        {
            ShowPage(clicked >= 0 ? clicked : (page + (prev ? pages.Count - 1 : 1)) % pages.Count);
            Sfx.Play("ui_move", 0.9f, 1.1f, 0f);
            return;
        }
        base.Update();
    }

    protected override void Refresh()
    {
        var pg = pages[page];
        for (int i = 0; i < pg.panels.Count; i++)
            pg.panels[i].fill.color = i == focus ? UIKit.FillLight : UIKit.Fill;
        if (pg.entries.Count == 0) return;
        var e = pg.entries[Mathf.Clamp(focus, 0, pg.entries.Count - 1)];
        if (e is MathUpgrade u)
        {
            bool known = MetaProgress.Discovered(u.id);
            Color rc = Rarities.Color(u.rarity);
            detailTitle.text = known ? $"<color={Rarities.Hex(rc)}>{Rarities.Name(u.rarity)}</color>  {u.symbol}  {u.title}" : $"<color={Rarities.Hex(rc)}>{Rarities.Name(u.rarity)}</color>  ???";
            detailDesc.text = known ? u.desc : "Find it in a chest to unlock.";
        }
        else if (e is ShapeBestiary.Problem p)
        {
            bool solved = MetaProgress.Discovered("boss_" + p.id);
            detailTitle.text = solved ? $"<color=#FAD674>SOLVED</color>  {p.title}" : "<color=#FAD674>MILLENNIUM PROBLEM</color>  ???";
            detailDesc.text = solved ? $"{p.formula}  — defeated in the train." : "Defeat it at the end of a class.";
        }
        else if (e is FunctionTerminal.Kind tk)
        {
            detailTitle.text = $"<color={Rarities.Hex(FunctionTerminal.ColorOf(tk))}>TERMINAL</color>  {FunctionTerminal.Formula(tk)}";
            detailDesc.text = "<color=#9CF5A8>YOU</color>  " + FunctionTerminal.YourEffect(tk) + "\n<color=#FF6B6B>HACKED</color>  " + FunctionTerminal.HackedEffect(tk);
            detailDesc.supportRichText = true;
        }
        else if (e is ShapeBestiary.Entry b)
        {
            bool known = MetaProgress.Discovered(ShapeBestiary.KillKey(b.key));
            string kind = b.boss ? "<color=#FAD674>BOSS</color>" : $"<color={Rarities.Hex(b.spec.color)}>SHAPE</color>";
            detailTitle.text = known ? $"{kind}  {b.name}" : $"{kind}  ???";
            detailDesc.text = known ? b.desc : (b.boss ? "Defeat it to learn its proof." : "Defeat one to unlock.");
        }
    }
}

/// <summary>Магазин: постоянные улучшения за π (уровни сохраняются между забегами).</summary>
public class ShopWindow : MetaWindow
{
    readonly List<UIKit.Panel> rows = new List<UIKit.Panel>();
    readonly List<Text> costs = new List<Text>();
    readonly List<List<Image>> pips = new List<List<Image>>();
    Text balance, detail;
    float shake;

    public static void Show(Action onClose) => new GameObject("ShopWindow").AddComponent<ShopWindow>().Build(onClose);

    void Build(Action onClose)
    {
        BuildFrame("SHOP", new Vector2(300, 170), onClose);
        balance = UIKit.Label(window, "", 8, UIKit.Gold, TextAnchor.UpperRight, new Vector2(1f, 1f), new Vector2(-10, -4), new Vector2(100, 10));
        columns = 1;
        for (int i = 0; i < MetaProgress.Shop.Length; i++)
        {
            var item = MetaProgress.Shop[i];
            var p = UIKit.MakePanel(window, item.id, new Vector2(0.5f, 1f), new Vector2(0, -17 - i * 17), new Vector2(276, 15), UIKit.BorderDim, UIKit.Fill);
            var c = p.Content;
            UIKit.Label(c, item.symbol, 8, UIKit.Gold, TextAnchor.MiddleCenter, new Vector2(0f, 0.5f), new Vector2(2, 0), new Vector2(34, 10)).rectTransform.pivot = new Vector2(0f, 0.5f);
            UIKit.Label(c, item.title, 8, UIKit.Text, TextAnchor.MiddleLeft, new Vector2(0f, 0.5f), new Vector2(40, 0), new Vector2(110, 10)).rectTransform.pivot = new Vector2(0f, 0.5f);
            var list = new List<Image>();
            for (int l = 0; l < item.MaxLevel; l++)
                list.Add(UIKit.Image(c, "Pip", new Vector2(0f, 0.5f), new Vector2(160 + l * 8, 0), new Vector2(6, 4), UIKit.BorderDim));
            pips.Add(list);
            var cost = UIKit.Label(c, "", 8, UIKit.Gold, TextAnchor.MiddleRight, new Vector2(1f, 0.5f), new Vector2(-4, 0), new Vector2(60, 10));
            cost.rectTransform.pivot = new Vector2(1f, 0.5f);
            costs.Add(cost);
            rows.Add(p);
            tiles.Add(p.root);
        }
        detail = UIKit.Label(window, "", 8, UIKit.TextDim, TextAnchor.UpperLeft, new Vector2(0f, 0f), new Vector2(10, 7), new Vector2(230, 10));
        detail.rectTransform.pivot = new Vector2(0f, 0f);
        Refresh();
    }

    protected override void Activate(int index)
    {
        var item = MetaProgress.Shop[index];
        if (MetaProgress.TryBuy(item))
        {
            Sfx.Play("chest_open", 0.9f, 1.1f, 0f);
            rows[index].border.color = UIKit.Gold;
        }
        else
        {
            Sfx.Play("ui_move", 0.9f, 0.6f, 0f);
            shake = 0.25f;
        }
        Refresh();
    }

    protected override void Update()
    {
        base.Update();
#if UNITY_EDITOR
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.f12Key.wasPressedThisFrame) { MetaProgress.DebugAddPi(100); Refresh(); }
#endif
        if (shake > 0f)
        {
            shake -= Time.unscaledDeltaTime;
            var r = rows[focus].root;
            r.anchoredPosition = new Vector2(shake > 0f ? UnityEngine.Random.Range(-1, 2) : 0, r.anchoredPosition.y);
        }
    }

    protected override void Refresh()
    {
        balance.text = $"π {MetaProgress.Pi}";
        for (int i = 0; i < rows.Count; i++)
        {
            var item = MetaProgress.Shop[i];
            int lvl = MetaProgress.Level(item.id);
            int cost = MetaProgress.NextCost(item);
            bool focused = i == focus;
            rows[i].fill.color = focused ? UIKit.FillLight : UIKit.Fill;
            rows[i].border.color = focused ? UIKit.Border : UIKit.BorderDim;
            for (int l = 0; l < pips[i].Count; l++) pips[i][l].color = l < lvl ? UIKit.Gold : UIKit.BorderDim;
            costs[i].text = cost < 0 ? "MAX" : $"{cost}π";
            costs[i].color = cost < 0 ? UIKit.Good : MetaProgress.Pi >= cost ? UIKit.Gold : UIKit.Bad;
        }
        detail.text = MetaProgress.Shop[focus].desc;
    }
}
