using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Кристалл опыта: выпадает из врага, подпрыгивает, а рядом с магом (или после зачистки вагона) летит к нему.
/// </summary>
public class XpGem : MonoBehaviour
{
    public static readonly List<XpGem> All = new List<XpGem>();
    /// <summary>Подобран кристалл (для вспышки полосы опыта в HUD).</summary>
    public static event System.Action Collected;

    const float MagnetRadius = 2.5f;
    const float CollectRadius = 0.35f;

    int value;
    Vector2 velocity;
    float age, bobSeed;
    bool magnet;
    SpriteRenderer sr;
    Transform visual;

    static bool vacuum; // вагон зачищен — все кристаллы летят к магу

    public static void ResetScene() { vacuum = false; All.Clear(); }
    public static void PullAll() => vacuum = true;

    public static void Drop(Vector2 at, int totalXp)
    {
        var sprite = RunArt.Sprite("xp_gem");
        int gems = Mathf.Clamp(Mathf.CeilToInt(totalXp / 3f), 1, 6);
        int left = totalXp;
        for (int i = 0; i < gems; i++)
        {
            int v = i == gems - 1 ? left : Mathf.Max(1, totalXp / gems);
            left -= v;
            if (v <= 0) continue;
            var go = new GameObject("XpGem");
            go.transform.position = at;
            var g = go.AddComponent<XpGem>();
            var vis = new GameObject("Visual");
            vis.transform.SetParent(go.transform, false);
            g.visual = vis.transform;
            g.sr = vis.AddComponent<SpriteRenderer>();
            g.sr.sprite = sprite;
            if (RunArt.I.spriteMaterial != null) g.sr.sharedMaterial = RunArt.I.spriteMaterial;
            g.sr.sortingOrder = 5;
            if (sprite == null) { g.sr.sprite = FallbackSprite(); g.sr.color = new Color(0.4f, 1f, 0.6f); }
            g.value = v;
            g.velocity = Random.insideUnitCircle.normalized * Random.Range(1.5f, 3.5f);
            g.bobSeed = Random.value * 10f;
            All.Add(g);
        }
    }

    static Sprite fallback;
    static Sprite FallbackSprite()
    {
        if (fallback != null) return fallback;
        var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point };
        var px = new Color[16];
        for (int i = 0; i < 16; i++) px[i] = Color.white;
        tex.SetPixels(px); tex.Apply();
        return fallback = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 16);
    }

    void OnDestroy() => All.Remove(this);

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        age += dt;
        var player = PlayerHealth.Instance;
        Vector2 pos = transform.position;

        if (player != null && !player.IsDead)
        {
            Vector2 to = player.HitCenter - pos;
            float dist = to.magnitude;
            if (!magnet && age > 0.35f && (dist < MagnetRadius * MagePerks.MagnetMult || vacuum)) magnet = true;
            if (magnet)
            {
                // Ускоряется к магу
                float speed = Mathf.Min(18f, 4f + age * 6f);
                velocity = Vector2.MoveTowards(velocity, to.normalized * speed, 60f * dt);
                if (dist < CollectRadius)
                {
                    RunState.AddXp(value);
                    Collected?.Invoke();
                    Destroy(gameObject);
                    return;
                }
            }
        }
        if (!magnet) velocity = Vector2.MoveTowards(velocity, Vector2.zero, 8f * dt);
        transform.position = pos + velocity * dt;

        // Подпрыгивание и мерцание
        float bob = magnet ? 0f : Mathf.Round(Mathf.Sin(age * 5f + bobSeed) * 1.5f) / 16f;
        visual.localPosition = new Vector3(0f, 0.15f + bob, 0f);
        if (sr != null) sr.color = Mathf.Repeat(age * 2f + bobSeed, 1f) < 0.12f ? new Color(1.6f, 1.6f, 1.6f) : Color.white;
    }
}
