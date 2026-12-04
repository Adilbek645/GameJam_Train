using UnityEngine;

/// <summary>
/// Покачивание элемента интерфейса (вагон на стыках рельсов, плавающий заголовок).
/// Двигает объект относительно позиции, где он стоит в редакторе.
/// </summary>
public class UIBob : MonoBehaviour
{
    [Tooltip("Размах, пикселей")]
    public Vector2 amplitude = new Vector2(0f, 1f);
    [Tooltip("Период, секунд")]
    public float period = 0.85f;
    [Tooltip("Сдвиг фазы 0..1 (чтобы вагоны качались не одновременно)")]
    [Range(0f, 1f)] public float phase;
    [Tooltip("Резкий «тук» на стыке вместо плавной волны")]
    public bool knock = true;
    [Tooltip("Целые пиксели")]
    public bool pixelSnap = true;

    RectTransform rt;
    Vector2 home;

    void Awake()
    {
        rt = (RectTransform)transform;
        home = rt.anchoredPosition;
    }

    void OnDisable()
    {
        if (rt != null) rt.anchoredPosition = home;
    }

    void Update()
    {
        float t = Mathf.Repeat(Time.unscaledTime / Mathf.Max(0.05f, period) + phase, 1f);
        float k = knock ? (t < 0.1f || (t > 0.18f && t < 0.26f) ? 1f : 0f) : Mathf.Sin(t * Mathf.PI * 2f);
        Vector2 p = home + amplitude * k;
        if (pixelSnap) p = new Vector2(Mathf.Round(p.x), Mathf.Round(p.y));
        rt.anchoredPosition = p;
    }
}
