using UnityEngine;

/// <summary>
/// Короткая надпись над целью («Пар!», «Взрыв!»): всплывает и исчезает.
/// Пиксельный шрифт в размер пикселей игры (1 пиксель шрифта = 1/16 юнита) с тёмной обводкой в 1 пиксель.
/// </summary>
public class FloatingText : MonoBehaviour
{
    const float LifeTime = 0.8f;
    const float Pixel = 1f / 16f;
    static readonly Color OutlineColor = new Color(0.04f, 0.035f, 0.07f, 1f);
    static readonly Vector2[] OutlineDirs =
    {
        new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1),
        new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(-1, -1),
    };

    TextMesh text;
    TextMesh[] outline;
    float age;
    Color color;
    Vector3 pos;
    float halfWidth;

    public static void Show(string message, Vector2 at, Color color)
    {
        var go = new GameObject("FloatingText");
        var ft = go.AddComponent<FloatingText>();
        ft.color = color;
        ft.pos = at + Vector2.up * 0.6f;
        go.transform.position = Snap(ft.pos);
        ft.text = Make(go.transform, message, color, Vector2.zero, 61);
        ft.outline = new TextMesh[OutlineDirs.Length];
        for (int i = 0; i < OutlineDirs.Length; i++)
            ft.outline[i] = Make(go.transform, message, OutlineColor, OutlineDirs[i] * Pixel, 60);
        ft.halfWidth = ft.text.GetComponent<MeshRenderer>().bounds.extents.x + Pixel;
        go.transform.position = Snap(ft.KeepOnScreen(ft.pos));
    }

    /// <summary>Надпись у края экрана сдвигается внутрь, чтобы не обрезалась.</summary>
    Vector3 KeepOnScreen(Vector3 p)
    {
        var cam = Camera.main;
        if (cam == null || !cam.orthographic) return p;
        float half = cam.orthographicSize * cam.aspect;
        float cx = cam.transform.position.x;
        float min = cx - half + halfWidth + Pixel, max = cx + half - halfWidth - Pixel;
        if (min < max) p.x = Mathf.Clamp(p.x, min, max);
        return p;
    }

    static TextMesh Make(Transform parent, string message, Color color, Vector2 offset, int order)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = offset;
        var tm = go.AddComponent<TextMesh>();
        var font = PixelFont.Font;
        tm.text = message;
        tm.font = font;
        tm.fontSize = PixelFont.Size;        // буквы растеризуются 1:1 по пикселям шрифта
        tm.characterSize = 10f * Pixel;      // TextMesh: 10 пикселей шрифта на юнит при characterSize 1
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;
        mr.sortingOrder = order;
        return tm;
    }

    static Vector3 Snap(Vector3 p) => new Vector3(Mathf.Round(p.x / Pixel) * Pixel, Mathf.Round(p.y / Pixel) * Pixel, 0f);

    void Update()
    {
        age += Time.deltaTime;
        pos += Vector3.up * (1.2f * Time.deltaTime);
        transform.position = Snap(KeepOnScreen(pos)); // по пиксельной сетке, без дрожания полупикселей
        float a = 1f - Mathf.Clamp01((age - LifeTime * 0.5f) / (LifeTime * 0.5f));
        text.color = new Color(color.r, color.g, color.b, a);
        foreach (var o in outline) o.color = new Color(OutlineColor.r, OutlineColor.g, OutlineColor.b, a);
        if (age >= LifeTime) Destroy(gameObject);
    }
}
