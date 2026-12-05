using UnityEngine;

/// <summary>
/// Сундук с улучшением. Появляется, когда вагон зачищен; цвет каймы и свечение — по редкости.
/// Квадрат подходит вплотную — сундук открывается, выдаёт улучшение своей редкости и показывает карточку.
/// Мифический — отдельная фанфара, вспышка и тряска.
/// </summary>
public class Chest : MonoBehaviour
{
    const float OpenDistance = 0.85f;

    public Rarity rarity;
    SpriteRenderer sr, glow;
    float t, openedAt = -1f;
    bool opened;
    MathUpgrade reward;
    Vector3 basePos;

    /// <summary>Сундук-награда за вагон: редкость случайная (удача вагона повышает шансы).</summary>
    public static Chest SpawnReward(Vector2 near)
    {
        return Spawn(FreeSpot(near), Rarities.Roll(RunState.ChestLuck));
    }

    public static Chest Spawn(Vector2 at, Rarity rarity)
    {
        var go = new GameObject("Chest " + rarity);
        go.transform.position = Snap(at);
        var c = go.AddComponent<Chest>();
        c.rarity = rarity;
        c.basePos = go.transform.position;
        var mat = RunArt.I != null ? RunArt.I.spriteMaterial : null;

        var g = new GameObject("Glow");
        g.transform.SetParent(go.transform, false);
        g.transform.localPosition = new Vector3(0f, 0.4f, 0f);
        c.glow = g.AddComponent<SpriteRenderer>();
        c.glow.sprite = ShapeArt.Ring(14, true);
        c.glow.sortingOrder = 3;
        if (mat != null) c.glow.sharedMaterial = mat;

        c.sr = go.AddComponent<SpriteRenderer>();
        c.sr.sprite = ShapeArt.Chest(rarity, false);
        c.sr.sortingOrder = 9;
        if (mat != null) c.sr.sharedMaterial = mat;

        Sfx.Play(rarity >= Rarity.Legendary ? "chest_appear_rare" : "chest_appear", 0.8f, 1f, 0f);
        // Падает сверху с пылью
        for (int i = 0; i < 6; i++)
            Spark.Spawn((Vector2)c.basePos + new Vector2(Random.Range(-0.5f, 0.5f), 0.05f), new Vector2(Random.Range(-2f, 2f), Random.Range(0.5f, 2f)), Rarities.Color(rarity), 0.4f);
        return c;
    }

    static Vector3 Snap(Vector2 p) => new Vector3(Mathf.Round(p.x * 16f) / 16f, Mathf.Round(p.y * 16f) / 16f, 0f);

    /// <summary>Свободное место у точки: без коллайдеров стен и предметов.</summary>
    static Vector2 FreeSpot(Vector2 near)
    {
        for (int ring = 0; ring < 6; ring++)
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                Vector2 p = near + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ring * 0.75f;
                var col = Physics2D.OverlapBox(p + Vector2.up * 0.4f, new Vector2(1.1f, 0.9f), 0f);
                if (col == null || col.isTrigger) return p;
                if (ring == 0) break;
            }
        return near;
    }

    void Update()
    {
        t += Time.deltaTime;
        Color c = Rarities.Display(rarity, t);
        float pulse = 0.18f + 0.1f * Mathf.Sin(t * 4f) + (rarity == Rarity.Mythic ? 0.12f : 0f);
        glow.color = new Color(c.r, c.g, c.b, opened ? Mathf.Max(0f, pulse * (1f - (t - openedAt) * 2f)) : pulse);
        float gs = 1f + 0.06f * Mathf.Sin(t * 4f);
        glow.transform.localScale = new Vector3(gs, gs * 0.6f, 1f);

        if (opened) return;
        // Покачивание, редкие — подпрыгивают
        float hop = rarity >= Rarity.Epic ? Mathf.Max(0f, Mathf.Sin(t * 5f)) * 2f / 16f : 0f;
        transform.position = basePos + new Vector3(0f, Mathf.Round(hop * 16f) / 16f, 0f);
        if (rarity == Rarity.Mythic && Random.value < 0.25f)
            Spark.Spawn((Vector2)basePos + new Vector2(Random.Range(-0.6f, 0.6f), Random.Range(0.1f, 1f)), Vector2.up * 1.5f, c, 0.5f);

        var p = PlayerHealth.Instance;
        if (p == null || p.IsDead || GameMenus.Blocking) return;
        if (((Vector2)p.transform.position - (Vector2)basePos).sqrMagnitude <= OpenDistance * OpenDistance) Open();
    }

    void Open()
    {
        opened = true;
        openedAt = t;
        transform.position = basePos;
        sr.sprite = ShapeArt.Chest(rarity, true);
        reward = MathUpgrades.Roll(rarity);
        Color c = Rarities.Color(rarity);
        for (int i = 0; i < 10 + (int)rarity * 6; i++)
            Spark.Spawn((Vector2)basePos + Vector2.up * 0.5f, new Vector2(Random.Range(-3f, 3f), Random.Range(1f, 5f)), i % 3 == 0 ? Color.white : c, 0.6f);

        if (rarity == Rarity.Mythic)
        {
            Sfx.Play("mythic", 1f, 1f, 0f);
            Feedback.Impact(Feedback.Tier.Huge);
        }
        else
        {
            Sfx.Play("chest_open", 0.9f, 1f + (int)rarity * 0.08f, 0f);
            if (rarity >= Rarity.Epic) Feedback.Impact(Feedback.Tier.Medium);
        }

        if (reward == null)
        {
            // Всё уже собрано — сундук лечит
            var hp = PlayerHealth.Instance;
            if (hp != null) hp.Heal(1);
            FloatingText.Show("Q.E.D. +1 ♥", (Vector2)basePos + Vector2.up, c);
            return;
        }
        bool fresh = !MetaProgress.Discovered(reward.id);
        Loadout.Add(reward);
        UpgradePopup.Show(reward, Loadout.Stacks(reward.id), fresh);
    }
}
