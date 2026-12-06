using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Неоновый вид старых окон (пауза, настройки, управление, главное меню, кодекс, магазин) — на лету, как DigitalSkin
/// у вагонов: бронзовые спрайты ui_* перекрашиваются в голубой неон, а цвета, запечённые в префабы и сцену
/// по старой палитре UIKit, меняются на новую. Арт на диске не трогается. Повторный вызов ничего не портит.
/// </summary>
public static class NeonUI
{
    /// <summary>Основной неон рамок и кнопок — как у нижней панели HUD.</summary>
    public static readonly Color Tint = new Color(0.45f, 0.8f, 1f);
    /// <summary>Нажатая кнопка и выбранная карточка — тёплый акцент.</summary>
    public static readonly Color PressTint = new Color(1f, 0.78f, 0.35f);
    static readonly Color DisabledTint = new Color(0.36f, 0.4f, 0.5f);
    /// <summary>Рамка окна после перекраски слишком светлая для большой площади — приглушаем.</summary>
    public static readonly Color WindowShade = new Color(0.62f, 0.72f, 0.85f);

    static readonly HashSet<string> Sprites = new HashSet<string>
    {
        "ui_window", "ui_panel", "ui_button", "ui_button_hover", "ui_button_pressed", "ui_button_disabled",
        "ui_slider_track", "ui_slider_fill", "ui_slider_knob", "ui_toggle", "ui_check", "ui_key",
    };

    // Старая «бронзовая» палитра UIKit (до неона) → новая. Нужна для префабов и сцены, собранных раньше.
    static readonly (Color from, Color to)[] Colors =
    {
        (new Color(0.04f, 0.035f, 0.07f, 1f), UIKit.Outline),
        (new Color(0.55f, 0.42f, 0.28f, 1f), UIKit.Border),
        (new Color(0.32f, 0.27f, 0.36f, 1f), UIKit.BorderDim),
        (new Color(0.11f, 0.10f, 0.17f, 0.94f), UIKit.Fill),
        (new Color(0.17f, 0.15f, 0.25f, 0.96f), UIKit.FillLight),
        (new Color(0.94f, 0.92f, 0.98f, 1f), UIKit.Text),
        (new Color(0.62f, 0.6f, 0.72f, 1f), UIKit.TextDim),
    };

    static readonly HashSet<Sprite> made = new HashSet<Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache() => made.Clear();

    /// <summary>Неоновая копия спрайта интерфейса (кэш у DigitalSkin). Чужие спрайты возвращаются как есть.</summary>
    public static Sprite Skin(Sprite s)
    {
        if (s == null || made.Contains(s) || !Sprites.Contains(s.name)) return s;
        var tint = s.name == "ui_button_pressed" ? PressTint : s.name == "ui_button_disabled" ? DisabledTint : Tint;
        // Выбранная и нажатая кнопки — «каркасом» (тёмно-синяя заливка, яркая обводка и стрелка): светлый текст на них
        // читается; режим Wall сделал бы их почти белыми, и подпись с тёмной обводкой букв сливалась в пятно
        var mode = s.name == "ui_button_hover" || s.name == "ui_button_pressed" ? DigitalSkin.Mode.View : DigitalSkin.Mode.Wall;
        // Стрелку на выбранной и нажатой кнопке стираем — выбор видно по яркой рамке
        bool arrow = s.name == "ui_button_hover" || s.name == "ui_button_pressed";
        var skinned = DigitalSkin.Recolor(s, tint, mode, arrow);
        made.Add(skinned);
        return skinned;
    }

    /// <summary>Перекрасить всё под root: спрайты, смену спрайтов у кнопок, цвета плашек и подписей.</summary>
    public static void Apply(Transform root)
    {
        if (root == null) return;
        foreach (var img in root.GetComponentsInChildren<Image>(true))
        {
            bool window = img.sprite != null && img.sprite.name == "ui_window" && !made.Contains(img.sprite);
            img.sprite = Skin(img.sprite);
            img.color = window ? WindowShade : Map(img.color);
        }
        foreach (var sel in root.GetComponentsInChildren<Selectable>(true))
        {
            if (sel.transition != Selectable.Transition.SpriteSwap) continue;
            var st = sel.spriteState;
            st.highlightedSprite = Skin(st.highlightedSprite);
            st.selectedSprite = Skin(st.selectedSprite);
            st.pressedSprite = Skin(st.pressedSprite);
            st.disabledSprite = Skin(st.disabledSprite);
            sel.spriteState = st;
        }
        foreach (var t in root.GetComponentsInChildren<Text>(true)) t.color = Map(t.color);
    }

    static Color Map(Color c)
    {
        foreach (var (from, to) in Colors)
            if (Mathf.Abs(c.r - from.r) < 0.015f && Mathf.Abs(c.g - from.g) < 0.015f && Mathf.Abs(c.b - from.b) < 0.015f)
                return new Color(to.r, to.g, to.b, c.a);
        return c;
    }
}
