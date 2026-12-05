using UnityEngine;

/// <summary>
/// Бочка с маслом (грузовой вагон). Разбилась — на полу растекается лужа масла.
/// Разбита огнём или молнией — взрыв: урон и поджог всем рядом (и магу!), цепная реакция по соседним бочкам,
/// масло сразу горит. Телекинезом можно бросить бочку в толпу, а потом поджечь лужу огненным шаром.
/// </summary>
[RequireComponent(typeof(Destructible))]
public class OilBarrel : MonoBehaviour
{
    const float BlastRadius = 2.2f;
    const float PlayerBlastRadius = 1.3f;
    const float BlastDamage = 35f;

    Destructible prop;

    void Awake()
    {
        prop = GetComponent<Destructible>();
        prop.Broken += OnBroken;
        prop.flammable = true;
    }

    void OnDestroy()
    {
        if (prop != null) prop.Broken -= OnBroken;
    }

    void OnBroken(Destructible d)
    {
        Vector2 at = (Vector2)transform.position + Vector2.up * 0.15f;
        var pool = FloorPool.Spawn(at, FloorPool.Liquid.Oil, 1.4f);
        CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.smoke : null, at + Vector2.up * 0.3f, 1f);
        if (d.LastElement == Element.Fire || d.LastElement == Element.Lightning) Explode(at, pool);
    }

    public static void Explode(Vector2 at, FloorPool pool)
    {
        CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.explosion : null, at + Vector2.up * 0.3f, 2.5f);
        CameraFollow.Shake(0.25f, 0.25f);
        Sfx.Play("explosion", 1f, 0.85f);
        FloatingText.Show("Boom!", at + Vector2.up * 0.9f, Elements.Tint(Element.Fire));

        foreach (var e in Enemy.All.ToArray())
        {
            if (!e.IsAlive) continue;
            Vector2 d = e.Center - at;
            if (d.sqrMagnitude > BlastRadius * BlastRadius) continue;
            e.TakeDamage(BlastDamage, d, 6f);
            if (e.IsAlive) e.SetStatus(Element.Fire, 2f);
        }

        var player = PlayerHealth.Instance;
        if (player != null && !player.IsDead && (player.HitCenter - at).sqrMagnitude <= PlayerBlastRadius * PlayerBlastRadius)
            player.TakeHit(1, player.HitCenter - at, 6f);

        // Цепная реакция: соседние предметы получают огненный удар (бочки взрываются следом)
        foreach (var other in Object.FindObjectsByType<Destructible>())
        {
            if (other == null || other.IsBroken) continue;
            Vector2 d = other.Center - at;
            if (d.sqrMagnitude <= 2f * 2f) other.TakeElementalDamage(40f, Element.Fire, d);
        }

        if (pool != null) pool.Ignite();
    }
}
