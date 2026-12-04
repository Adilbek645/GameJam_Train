using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Клубы дыма из трубы паровоза (или пар, искры — любой спрайт). Вешается на пустой объект в точке трубы;
/// клубы появляются в нём, летят по drift, растут и тают.
/// </summary>
public class UIPuffs : MonoBehaviour
{
    public Sprite sprite;
    public Color color = new Color(0.85f, 0.85f, 0.92f, 0.85f);
    [Tooltip("Клубов в секунду")]
    public float rate = 3f;
    [Tooltip("Скорость полёта, пикселей в секунду")]
    public Vector2 drift = new Vector2(-34f, 14f);
    [Tooltip("Разброс скорости")]
    public float spread = 6f;
    [Tooltip("Время жизни, секунд")]
    public float life = 1.6f;
    [Tooltip("Размер в начале и в конце, пикселей")]
    public Vector2 size = new Vector2(5f, 14f);

    class Puff { public RectTransform rt; public Image img; public Vector2 pos, vel; public float age; }
    readonly List<Puff> puffs = new List<Puff>();
    readonly Stack<Puff> pool = new Stack<Puff>();
    float timer;

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        timer -= dt;
        if (sprite != null && rate > 0f && timer <= 0f)
        {
            timer = 1f / rate;
            Spawn();
        }

        for (int i = puffs.Count - 1; i >= 0; i--)
        {
            var p = puffs[i];
            p.age += dt;
            float k = p.age / life;
            if (k >= 1f)
            {
                p.rt.gameObject.SetActive(false);
                pool.Push(p);
                puffs.RemoveAt(i);
                continue;
            }
            p.pos += p.vel * dt;
            p.rt.anchoredPosition = new Vector2(Mathf.Round(p.pos.x), Mathf.Round(p.pos.y));
            float s = Mathf.Round(Mathf.Lerp(size.x, size.y, Mathf.Sqrt(k)));
            p.rt.sizeDelta = new Vector2(s, s);
            var c = color;
            c.a *= 1f - k * k;
            p.img.color = c;
        }
    }

    void Spawn()
    {
        var p = pool.Count > 0 ? pool.Pop() : Make();
        p.rt.gameObject.SetActive(true);
        p.age = 0f;
        p.pos = Vector2.zero;
        p.vel = drift + Random.insideUnitCircle * spread;
        p.rt.SetAsLastSibling();
        puffs.Add(p);
    }

    Puff Make()
    {
        var go = new GameObject("Puff", typeof(RectTransform), typeof(Image));
        go.hideFlags = HideFlags.DontSave;
        var rt = (RectTransform)go.transform;
        rt.SetParent(transform, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return new Puff { rt = rt, img = img };
    }
}
