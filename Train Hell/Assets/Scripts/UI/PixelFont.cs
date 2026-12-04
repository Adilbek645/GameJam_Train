using UnityEngine;

/// <summary>
/// Пиксельный шрифт игры (Resources/Fonts/TrainHellPixel.ttf, рисуется Tools/UI/make_pixel_font.py).
/// Размер 8 — один пиксель шрифта равен одному пикселю игры (холст 320×180); 16 — вдвое крупнее, 24 — втрое.
/// Другие размеры тоже работают, но пиксели получаются неровными — поэтому размеры текста округляются (Snap).
/// </summary>
public static class PixelFont
{
    /// <summary>Базовый размер: заглавные 6 px, строчные 4 px, строка 10 px.</summary>
    public const int Size = 8;

    static Font font;

    public static Font Font
    {
        get
        {
            if (font != null) return font;
            font = Resources.Load<Font>("Fonts/TrainHellPixel");
            if (font == null) return font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font.textureRebuilt -= OnTextureRebuilt;
            Font.textureRebuilt += OnTextureRebuilt;
            Sharpen(font);
            return font;
        }
    }

    /// <summary>Округлить размер текста до сетки: мелкий → 8, крупный → 16, 24, 32…</summary>
    public static int Snap(int size) => size < 12 ? Size : Mathf.Max(2, Mathf.FloorToInt(size / (float)Size + 0.49f)) * Size;

    // Шрифт загружается при старте, чтобы тексты сцен (меню) тоже получили чёткую текстуру
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        font = null;
        _ = Font;
    }

    static void OnTextureRebuilt(Font f)
    {
        if (f == font) Sharpen(f);
    }

    /// <summary>Текстура букв — без сглаживания (иначе края пикселей размываются).</summary>
    static void Sharpen(Font f)
    {
        var tex = f.material != null ? f.material.mainTexture : null;
        if (tex != null && tex.filterMode != FilterMode.Point) tex.filterMode = FilterMode.Point;
    }
}
