using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Бесконечно прокручивает текстуру RawImage (слой параллакса). Текстура повторяется по ширине
/// картинки 1:1 в пикселях, поэтому слой можно растягивать на любой экран.
/// Текстуре нужен Wrap Mode = Repeat (у bg_* он ставится сам).
/// </summary>
[RequireComponent(typeof(RawImage))]
public class UIScroll : MonoBehaviour
{
    [Tooltip("Скорость, пикселей в секунду (минус — в другую сторону)")]
    public float speed = 20f;
    [Tooltip("Сдвигать на целые пиксели (без размытия)")]
    public bool pixelSnap = true;

    RawImage raw;
    RectTransform rt;
    float offset;

    void Awake()
    {
        raw = GetComponent<RawImage>();
        rt = (RectTransform)transform;
    }

    void Update()
    {
        var tex = raw.texture;
        if (tex == null) return;
        offset += speed * Time.unscaledDeltaTime;
        float x = Mathf.Repeat(offset, tex.width);
        if (pixelSnap) x = Mathf.Round(x);
        // По ширине — повтор 1:1 (в пикселях холста 320×180), по высоте — текстура целиком
        raw.uvRect = new Rect(x / tex.width, 0f, rt.rect.width / tex.width, 1f);
    }
}
