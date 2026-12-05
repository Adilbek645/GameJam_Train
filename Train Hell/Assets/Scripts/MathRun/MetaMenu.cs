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
        var frame = RunArt.Sprite("ui_window");
        Image bg;
        if (frame != null)
        {
            bg = UIKit.Image(canvas, "Window", new Vector2(0.5f, 0.5f), Vector2.zero, size, Color.white, frame);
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
/// Кодекс: все математические улучшения и задачи тысячелетия. Найденное в сундуках открыто навсегда,
/// не найденное — «?». Выбранная запись описана внизу.
/// </summary>
public class CodexWindow : MetaWindow
{
    readonly List<UIKit.Panel> panels = new List<UIKit.Panel>();
    readonly List<object> entries = new List<object>();
    Text detailTitle, detailDesc;

    public static void Show(Action onClose) => new GameObject("CodexWindow").AddComponent<CodexWindow>().Build(onClose);

    void Build(Action onClose)
    {
        BuildFrame("CODEX", new Vector2(310, 176), onClose);
        UIKit.Label(window, $"Upgrades {MetaProgress.DiscoveredUpgrades}/{MathUpgrades.All.Length}   ·   Problems solved {MetaProgress.SolvedProblems}/{ShapeBestiary.Problems.Length}",
            8, UIKit.TextDim, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -15), new Vector2(290, 10));

        // Улучшения: 9 колонок, по редкости
        columns = 9;
        const int tw = 31, th = 18, gap = 3;
        float left = -(columns * tw + (columns - 1) * gap) * 0.5f + tw * 0.5f;
        for (int i = 0; i < MathUpgrades.All.Length; i++)
        {
            var u = MathUpgrades.All[i];
            bool known = MetaProgress.Discovered(u.id);
            var pos = new Vector2(left + (i % columns) * (tw + gap), -28 - (i / columns) * (th + gap));
            var p = UIKit.MakePanel(window, "Upgrade", new Vector2(0.5f, 1f), pos, new Vector2(tw, th), known ? Rarities.Color(u.rarity) : UIKit.BorderDim, UIKit.Fill);
            UIKit.Label(p.Content, known ? u.symbol : "?", 8, known ? Color.white : UIKit.TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(tw, 10))
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            Add(p, u);
        }

        // Задачи тысячелетия — отдельной строкой
        int rows = (MathUpgrades.All.Length + columns - 1) / columns;
        float py = -28 - rows * (th + gap) - 2;
        int pn = ShapeBestiary.Problems.Length;
        const int pw = 46;
        float pleft = -(pn * pw + (pn - 1) * gap) * 0.5f + pw * 0.5f;
        for (int i = 0; i < pn; i++)
        {
            var pr = ShapeBestiary.Problems[i];
            bool solved = MetaProgress.Discovered("boss_" + pr.id);
            var p = UIKit.MakePanel(window, "Problem", new Vector2(0.5f, 1f), new Vector2(pleft + i * (pw + gap), py), new Vector2(pw, th), solved ? UIKit.Gold : UIKit.BorderDim, UIKit.Fill);
            UIKit.Label(p.Content, solved ? pr.formula : "?", 8, solved ? UIKit.Gold : UIKit.TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(pw, 10))
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            Add(p, pr);
        }

        detailTitle = UIKit.Label(window, "", 8, UIKit.Text, TextAnchor.UpperLeft, new Vector2(0f, 0f), new Vector2(10, 22), new Vector2(230, 10));
        detailTitle.rectTransform.pivot = new Vector2(0f, 0f);
        detailDesc = UIKit.Label(window, "", 8, UIKit.TextDim, TextAnchor.UpperLeft, new Vector2(0f, 0f), new Vector2(10, 6), new Vector2(230, 16));
        detailDesc.rectTransform.pivot = new Vector2(0f, 0f);
        Refresh();
    }

    void Add(UIKit.Panel p, object entry)
    {
        panels.Add(p);
        tiles.Add(p.root);
        entries.Add(entry);
    }

    protected override void Refresh()
    {
        for (int i = 0; i < panels.Count; i++)
            panels[i].fill.color = i == focus ? UIKit.FillLight : UIKit.Fill;
        var e = entries[focus];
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
        detailTitle.supportRichText = true;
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
