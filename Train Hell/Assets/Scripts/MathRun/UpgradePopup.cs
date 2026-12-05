using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Карточка найденного улучшения: редкость, большой символ формулы, название и что делает.
/// Игра на паузе, пока карточка открыта; закрывается кликом, Enter / Пробелом / A или сама через пару секунд.
/// Мифическое — радужная рамка и вспышка на весь экран.
/// </summary>
public class UpgradePopup : MonoBehaviour
{
    public static bool IsOpen => current != null;
    static UpgradePopup current;

    MathUpgrade upgrade;
    float t;
    bool closing;
    float closeAt;
    RectTransform card;
    UIKit.Panel panel;
    Image dim, flash;
    Text symbol, rarityText;
    const float AutoClose = 3.5f;

    public static void Show(MathUpgrade u, int stacks, bool newInCodex = false)
    {
        if (current != null) current.Close();
        var go = new GameObject("UpgradePopup");
        current = go.AddComponent<UpgradePopup>();
        current.upgrade = u;
        current.Build(stacks, newInCodex);
        GameMenus.Push();
    }

    void Build(int stacks, bool newInCodex)
    {
        var canvas = UIKit.CreateCanvas(transform, "Canvas", 250).transform;
        dim = UIKit.StretchImage(canvas, "Dim", new Color(0.03f, 0.02f, 0.06f, 0f));
        Color rc = Rarities.Color(upgrade.rarity);

        panel = UIKit.MakePanel(canvas, "Card", new Vector2(0.5f, 0.5f), new Vector2(0f, -200f), new Vector2(150, 104), rc, UIKit.Fill);
        card = panel.root;
        var c = panel.Content;
        string head = Rarities.Name(upgrade.rarity) + (stacks > 1 ? $"  ×{stacks}" : "  NEW");
        rarityText = UIKit.Label(c, head, 8, rc, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(140, 10));
        var box = UIKit.Image(c, "SymbolBox", new Vector2(0.5f, 1f), new Vector2(0, -15), new Vector2(120, 36), new Color(0.05f, 0.045f, 0.09f, 1f));
        UIKit.Image(box.transform, "Rule", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(120, 1), rc);
        symbol = UIKit.Label(box.transform, upgrade.symbol, 24, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 1), new Vector2(120, 34));
        symbol.horizontalOverflow = HorizontalWrapMode.Overflow;
        UIKit.Label(c, upgrade.title, 8, UIKit.Text, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -55), new Vector2(140, 10));
        UIKit.Label(c, upgrade.desc, 8, UIKit.TextDim, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -67), new Vector2(136, 30));

        if (newInCodex)
        {
            var tag = UIKit.MakePanel(card, "CodexTag", new Vector2(0.5f, 0f), new Vector2(0, -7), new Vector2(96, 14), UIKit.Gold, UIKit.Fill);
            UIKit.Label(tag.Content, "NEW IN CODEX!", 8, UIKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92, 10));
        }
        if (upgrade.rarity == Rarity.Mythic)
            flash = UIKit.StretchImage(canvas, "Flash", new Color(1f, 1f, 1f, 0.9f));
        Sfx.Play("ui_open", 0.6f, 1.2f, 0f);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        t += dt;
        Color rc = Rarities.Display(upgrade.rarity, t);

        float open = UIKit.EaseOutBack(t / 0.4f, 1.3f);
        float y = Mathf.LerpUnclamped(-200f, 4f, open);
        if (closing) y -= UIKit.EaseInCubic((t - closeAt) / 0.25f) * 220f;
        card.anchoredPosition = UIKit.Snap(new Vector2(0f, y));
        float dimA = closing ? Mathf.Lerp(0.7f, 0f, (t - closeAt) / 0.25f) : Mathf.Lerp(0f, 0.7f, t * 4f);
        dim.color = new Color(0.03f, 0.02f, 0.06f, dimA);

        // Символ покачивается, рамка мифического переливается
        symbol.rectTransform.anchoredPosition = new Vector2(0f, 1f + Mathf.Round(Mathf.Sin(t * 3f)));
        symbol.color = upgrade.rarity >= Rarity.Legendary ? Color.Lerp(Color.white, rc, 0.35f + 0.25f * Mathf.Sin(t * 5f)) : Color.white;
        panel.border.color = rc;
        rarityText.color = rc;
        if (flash != null) flash.color = new Color(1f, 1f, 1f, Mathf.Max(0f, 0.9f - t * 1.8f));

        if (closing)
        {
            if (t - closeAt > 0.25f) Close();
            return;
        }
        if (t > 0.6f && (UIKit.Confirm || UIKit.Click || t > AutoClose))
        {
            closing = true;
            closeAt = t;
            Sfx.Play("ui_confirm", 0.6f, 1f, 0f);
        }
    }

    void Close()
    {
        if (current == this) current = null;
        GameMenus.Pop();
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (current == this) { current = null; GameMenus.Pop(); }
    }
}
