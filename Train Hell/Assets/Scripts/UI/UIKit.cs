using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Помощники для интерфейса, который строится кодом: канвас 320×180, плашки из вложенных Image,
/// подписи, анимационные кривые и общий ввод меню (клавиатура / геймпад / мышь без EventSystem).
/// </summary>
public static class UIKit
{
    public static readonly Vector2 Reference = new Vector2(320, 180);

    // Палитра интерфейса: тёмно-синие плашки с неоновой голубой рамкой — как «цифровой» поезд (старая бронза — в NeonUI)
    public static readonly Color Outline = new Color(0.015f, 0.02f, 0.05f, 1f);
    public static readonly Color Border = new Color(0.38f, 0.82f, 1f, 1f);
    public static readonly Color BorderDim = new Color(0.17f, 0.28f, 0.45f, 1f);
    public static readonly Color Fill = new Color(0.04f, 0.05f, 0.11f, 0.94f);
    public static readonly Color FillLight = new Color(0.08f, 0.1f, 0.2f, 0.96f);
    public static readonly Color Text = new Color(0.9f, 0.96f, 1f);
    public static readonly Color TextDim = new Color(0.52f, 0.64f, 0.8f);
    public static readonly Color Gold = new Color(0.98f, 0.84f, 0.45f);
    public static readonly Color Mana = new Color(0.32f, 0.86f, 0.82f);
    public static readonly Color ManaDark = new Color(0.1f, 0.28f, 0.3f);
    public static readonly Color Xp = new Color(0.98f, 0.7f, 0.3f);
    public static readonly Color XpDark = new Color(0.3f, 0.2f, 0.1f);
    public static readonly Color Good = new Color(0.55f, 0.92f, 0.6f);
    public static readonly Color Bad = new Color(0.98f, 0.62f, 0.55f);

    /// <summary>Пиксельный шрифт игры (см. PixelFont).</summary>
    public static Font Font => PixelFont.Font;

    public static Canvas CreateCanvas(Transform parent, string name, int order)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
        if (parent != null) go.transform.SetParent(parent, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = false;
        canvas.sortingOrder = order;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = Reference;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 1f;
        return canvas;
    }

    /// <summary>Пустой RectTransform. anchor — точка привязки и pivot (0..1), pos — смещение в пикселях 320×180.</summary>
    public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    /// <summary>Растянуть по родителю с отступом.</summary>
    public static RectTransform Stretch(Transform parent, string name, float inset = 0f)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
        return rt;
    }

    public static Image Image(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Sprite sprite = null)
    {
        var rt = Rect(parent, name, anchor, pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    public static Image StretchImage(Transform parent, string name, Color color, float inset = 0f)
    {
        var img = Stretch(parent, name, inset).gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>Иконка по размеру спрайта (пиксель в пиксель), умноженному на scale.</summary>
    public static Image Icon(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 pos, float scale = 1f)
    {
        Vector2 size = sprite != null ? sprite.rect.size * scale : new Vector2(12, 12) * scale;
        var img = Image(parent, name, anchor, pos, size, sprite != null ? Color.white : new Color(1, 1, 1, 0), sprite);
        img.preserveAspect = true;
        return img;
    }

    /// <summary>Плашка: тёмный контур → рамка → заливка. Возвращает корень; заливка — Panel.fill.</summary>
    public static Panel MakePanel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color border, Color fill)
    {
        var root = Image(parent, name, anchor, pos, size, Outline);
        var b = StretchImage(root.transform, "Border", border, 1f);
        var f = StretchImage(b.transform, "Fill", fill, 1f);
        return new Panel { root = root.rectTransform, outline = root, border = b, fill = f };
    }

    public class Panel
    {
        public RectTransform root;
        public Image outline, border, fill;
        public Transform Content => fill.transform;
    }

    public static Text Label(Transform parent, string text, int size, Color color, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var rt = Rect(parent, "Text", anchor, pos, box);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = Font;
        t.fontSize = PixelFont.Snap(size); // размеры — по пиксельной сетке шрифта: 8, 16, 24
        t.alignment = align;
        t.color = color;
        t.text = text;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.lineSpacing = 0.9f;
        t.raycastTarget = false;
        rt.gameObject.AddComponent<PixelOutline>().effectColor = Outline;
        return t;
    }

    /// <summary>
    /// Уменьшить текст, чтобы влез в свой прямоугольник, — только по сетке шрифта (24 → 16 → 8):
    /// дробные размеры (как у Best Fit) делают пиксели букв неровными. Меньше 8 не бывает.
    /// </summary>
    public static Text Fit(Text t)
    {
        t.resizeTextForBestFit = false;
        var box = t.rectTransform.rect.size;
        while (t.fontSize > PixelFont.Size)
        {
            var settings = t.GetGenerationSettings(box);
            float ppu = Mathf.Max(0.01f, t.pixelsPerUnit);
            float h = t.cachedTextGeneratorForLayout.GetPreferredHeight(t.text, settings) / ppu;
            if (h <= box.y + 0.5f) break;
            t.fontSize -= PixelFont.Size;
        }
        return t;
    }

    /// <summary>Сегментированная полоса (мана, опыт): фон, заливка, риски сегментов.</summary>
    public class Bar
    {
        public RectTransform root;
        public Image back, fill, ghost;
        public float width;
        float shown, ghostShown;

        public void Set(float fraction, float dt, bool instant = false)
        {
            fraction = Mathf.Clamp01(fraction);
            shown = instant ? fraction : Mathf.MoveTowards(shown, fraction, Mathf.Max(0.02f, Mathf.Abs(fraction - shown) * 8f) * dt);
            // «Призрак» догоняет медленно — видно, сколько потратил
            ghostShown = fraction > ghostShown || instant ? fraction : Mathf.MoveTowards(ghostShown, fraction, 0.5f * dt);
            fill.rectTransform.sizeDelta = new Vector2(Mathf.Round(width * shown), fill.rectTransform.sizeDelta.y);
            if (ghost != null) ghost.rectTransform.sizeDelta = new Vector2(Mathf.Round(width * ghostShown), ghost.rectTransform.sizeDelta.y);
        }
    }

    public static Bar MakeBar(Transform parent, Vector2 anchor, Vector2 pos, float width, float height, int segments, Color color, Color dark)
    {
        var p = MakePanel(parent, "Bar", anchor, pos, new Vector2(width + 4, height + 4), BorderDim, dark);
        var bar = new Bar { root = p.root, width = width, back = p.fill };
        var left = new Vector2(0f, 0.5f);
        bar.ghost = Image(p.Content, "Ghost", left, Vector2.zero, new Vector2(0, height), Color.Lerp(color, Color.white, 0.5f) * new Color(1, 1, 1, 0.6f));
        bar.fill = Image(p.Content, "Fill", left, Vector2.zero, new Vector2(0, height), color);
        // Блик сверху заливки
        var shine = Image(bar.fill.transform, "Shine", new Vector2(0f, 1f), Vector2.zero, new Vector2(0, 1), Color.Lerp(color, Color.white, 0.45f));
        shine.rectTransform.anchorMin = new Vector2(0f, 1f);
        shine.rectTransform.anchorMax = new Vector2(1f, 1f);
        shine.rectTransform.sizeDelta = new Vector2(0f, 1f);
        for (int i = 1; i < segments; i++)
            Image(p.Content, "Tick", left, new Vector2(Mathf.Round(width * i / segments), 0f), new Vector2(1, height), new Color(0.04f, 0.035f, 0.07f, 0.75f));
        return bar;
    }

    // ---------- анимация ----------
    public static float EaseOutBack(float t, float s = 1.70158f)
    {
        t = Mathf.Clamp01(t) - 1f;
        return t * t * ((s + 1f) * t + s) + 1f;
    }

    public static float EaseOutCubic(float t) { t = 1f - Mathf.Clamp01(t); return 1f - t * t * t; }
    public static float EaseInCubic(float t) { t = Mathf.Clamp01(t); return t * t * t; }

    /// <summary>Округлить позицию до целого пикселя интерфейса (чтобы пиксель-арт не мылился).</summary>
    public static Vector2 Snap(Vector2 v) => new Vector2(Mathf.Round(v.x), Mathf.Round(v.y));

    // ---------- ввод меню ----------
    public static bool Up => Pressed(Key.W, Key.UpArrow) || PadPressed(p => p.dpad.up.wasPressedThisFrame) || StickPressed(0, 1);
    public static bool Down => Pressed(Key.S, Key.DownArrow) || PadPressed(p => p.dpad.down.wasPressedThisFrame) || StickPressed(0, -1);
    public static bool Left => Pressed(Key.A, Key.LeftArrow) || PadPressed(p => p.dpad.left.wasPressedThisFrame) || StickPressed(-1, 0);
    public static bool Right => Pressed(Key.D, Key.RightArrow) || PadPressed(p => p.dpad.right.wasPressedThisFrame) || StickPressed(1, 0);
    public static bool Confirm => Pressed(Key.Enter, Key.Space) || Pressed(Key.E, Key.NumpadEnter) || PadPressed(p => p.buttonSouth.wasPressedThisFrame || p.startButton.wasPressedThisFrame);
    public static bool Click => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
    public static bool UseGamepadHints =>
        Gamepad.current != null &&
        Gamepad.current.lastUpdateTime > (Keyboard.current?.lastUpdateTime ?? -1) &&
        Gamepad.current.lastUpdateTime > (Mouse.current?.lastUpdateTime ?? -1);

    static bool Pressed(Key a, Key b)
    {
        var kb = Keyboard.current;
        return kb != null && (kb[a].wasPressedThisFrame || kb[b].wasPressedThisFrame);
    }

    static bool PadPressed(System.Func<Gamepad, bool> f) => Gamepad.current != null && f(Gamepad.current);

    // Левый стик как крестовина: срабатывает при отклонении из центра
    static Vector2Int stickLast;
    static int stickFrame = -1;
    static Vector2Int stickNow;

    static bool StickPressed(int x, int y)
    {
        if (Gamepad.current == null) return false;
        if (stickFrame != Time.frameCount)
        {
            stickFrame = Time.frameCount;
            stickLast = stickNow;
            Vector2 v = Gamepad.current.leftStick.ReadValue();
            stickNow = new Vector2Int(Mathf.Abs(v.x) > 0.6f ? (int)Mathf.Sign(v.x) : 0, Mathf.Abs(v.y) > 0.6f ? (int)Mathf.Sign(v.y) : 0);
        }
        return stickNow == new Vector2Int(x, y) && stickLast != stickNow;
    }

    /// <summary>Нажата цифра 1..9 — вернуть индекс 0..8, иначе -1.</summary>
    public static int DigitPressed()
    {
        var kb = Keyboard.current;
        if (kb == null) return -1;
        for (int i = 0; i < 9; i++)
            if (kb[Key.Digit1 + i].wasPressedThisFrame || kb[Key.Numpad1 + i].wasPressedThisFrame) return i;
        return -1;
    }

    static Vector2 lastMouse;
    /// <summary>Мышь сдвинулась в этом кадре (наведение меняет выбор только тогда — не мешает клавиатуре).</summary>
    public static bool MouseMoved()
    {
        if (Mouse.current == null) return false;
        Vector2 m = Mouse.current.position.ReadValue();
        bool moved = (m - lastMouse).sqrMagnitude > 1f;
        lastMouse = m;
        return moved;
    }

    public static bool MouseOver(RectTransform rt)
    {
        if (Mouse.current == null || rt == null) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(rt, Mouse.current.position.ReadValue(), null);
    }
}
