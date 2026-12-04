using UnityEngine;

/// <summary>Короткая надпись над целью («Пар!», «Взрыв!»): всплывает и исчезает.</summary>
public class FloatingText : MonoBehaviour
{
    const float LifeTime = 0.8f;
    static Font font;

    TextMesh text;
    float age;
    Color color;

    public static void Show(string message, Vector2 at, Color color)
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var go = new GameObject("FloatingText");
        go.transform.position = at + Vector2.up * 0.6f;
        var tm = go.AddComponent<TextMesh>();
        tm.text = message;
        tm.font = font;
        tm.fontSize = 48;
        tm.characterSize = 0.05f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;
        mr.sortingOrder = 60;
        var ft = go.AddComponent<FloatingText>();
        ft.text = tm;
        ft.color = color;
    }

    void Update()
    {
        age += Time.deltaTime;
        transform.position += Vector3.up * (1.2f * Time.deltaTime);
        float a = 1f - Mathf.Clamp01((age - LifeTime * 0.5f) / (LifeTime * 0.5f));
        text.color = new Color(color.r, color.g, color.b, a);
        if (age >= LifeTime) Destroy(gameObject);
    }
}
