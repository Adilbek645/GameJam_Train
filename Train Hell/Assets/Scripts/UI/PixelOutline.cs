using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UI;

/// <summary>
/// Пиксельная обводка текста: тёмная копия, сдвинутая на один пиксель шрифта во все 8 сторон
/// (у текста размера 16 — на два, у 24 — на три). Обычный Outline даёт полупиксельную «мыльную» обводку.
/// </summary>
[AddComponentMenu("UI/Effects/Pixel Outline")]
public class PixelOutline : BaseMeshEffect
{
    public Color effectColor = new Color(0.04f, 0.035f, 0.07f, 1f);
    [Tooltip("Обводка и по диагоналям (иначе — только вверх, вниз, влево, вправо)")]
    public bool diagonals = true;
    [Tooltip("Прозрачность обводки следует за текстом")]
    public bool useGraphicAlpha = true;

    static readonly Vector2[] Straight = { new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1) };
    static readonly Vector2[] All =
    {
        new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1),
        new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(-1, -1),
    };

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;
        var src = ListPool<UIVertex>.Get();
        var dst = ListPool<UIVertex>.Get();
        vh.GetUIVertexStream(src);

        float px = Unit();
        var dirs = diagonals ? All : Straight;
        if (dst.Capacity < src.Count * (dirs.Length + 1)) dst.Capacity = src.Count * (dirs.Length + 1);
        Color32 color = effectColor;
        foreach (var d in dirs)
            for (int i = 0; i < src.Count; i++)
            {
                var v = src[i];
                v.position += new Vector3(d.x * px, d.y * px, 0f);
                var c = color;
                if (useGraphicAlpha) c.a = (byte)(c.a * src[i].color.a / 255);
                v.color = c;
                dst.Add(v);
            }
        dst.AddRange(src); // сам текст — поверх обводки

        vh.Clear();
        vh.AddUIVertexTriangleStream(dst);
        ListPool<UIVertex>.Release(src);
        ListPool<UIVertex>.Release(dst);
    }

    /// <summary>Размер пикселя шрифта в единицах холста.</summary>
    float Unit()
    {
        var text = graphic as Text;
        if (text == null) return 1f;
        // fontSizeUsedForBestFit — в пикселях экрана (размер × масштаб холста), переводим обратно в размер холста
        float size = text.resizeTextForBestFit && text.cachedTextGenerator.fontSizeUsedForBestFit > 0
            ? text.cachedTextGenerator.fontSizeUsedForBestFit / Mathf.Max(0.01f, text.pixelsPerUnit) : text.fontSize;
        return Mathf.Max(1f, Mathf.Floor(size / PixelFont.Size + 0.01f));
    }
}
