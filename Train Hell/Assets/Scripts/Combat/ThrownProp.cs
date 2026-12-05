using UnityEngine;

/// <summary>
/// Предмет, брошенный телекинезом: летит по прямой, бьёт первого врага и разбивается.
/// Врезался в стену — тоже разбивается. Ни во что не попал — падает и снова становится укрытием.
/// </summary>
public class ThrownProp : MonoBehaviour
{
    Destructible prop;
    PlayerShield shield;
    Vector2 velocity;
    float timeLeft;
    static readonly RaycastHit2D[] hits = new RaycastHit2D[8];

    public void Launch(Destructible thrown, Vector2 direction, PlayerShield owner)
    {
        prop = thrown;
        shield = owner;
        velocity = direction.normalized * owner.throwSpeed;
        timeLeft = owner.throwTime;
    }

    void Update()
    {
        if (prop == null || prop.IsBroken) { Destroy(this); return; }
        float dt = Time.deltaTime;
        Vector2 center = prop.Center;
        Vector2 step = velocity * dt;

        // Враги (у летающих тело — триггер, поэтому ищем по списку врагов, а не только физикой)
        foreach (var e in Enemy.All)
        {
            if (!e.IsAlive) continue;
            Vector2 closest = ClosestPointOnSegment(center, center + step, e.Center);
            if ((closest - e.Center).sqrMagnitude <= Sq(e.Definition.bodyRadius + 0.4f))
            {
                e.TakeDamage(shield.throwDamage, velocity, shield.throwKnockback);
                CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.sparks : null, e.Center, 1.5f);
                Feedback.Impact(Feedback.Tier.Medium);
                prop.Break();
                Destroy(this);
                return;
            }
        }

        // Стены и другие предметы
        int n = Physics2D.CircleCast(center, 0.3f, step.normalized, ContactFilter2D.noFilter, hits, step.magnitude);
        for (int i = 0; i < n; i++)
        {
            var col = hits[i].collider;
            if (col == null || col.isTrigger) continue;
            if (col.GetComponentInParent<PlayerHealth>() != null || col.GetComponentInParent<Enemy>() != null) continue;
            var other = col.GetComponentInParent<Destructible>();
            if (other != null && other != prop) other.TakeDamage(shield.throwDamage, velocity, 0f);
            prop.Break();
            Destroy(this);
            return;
        }

        prop.HoldAt((Vector2)prop.transform.position + step);
        timeLeft -= dt;
        if (timeLeft <= 0f)
        {
            prop.EndHold(true); // упал на пол — снова укрытие
            Destroy(this);
        }
    }

    static float Sq(float v) => v * v;

    static Vector2 ClosestPointOnSegment(Vector2 a, Vector2 b, Vector2 p)
    {
        Vector2 ab = b - a;
        float len = ab.sqrMagnitude;
        if (len < 1e-6f) return a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len);
        return a + ab * t;
    }
}
