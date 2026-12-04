using UnityEngine;

/// <summary>
/// Пуля врага. Попадание в игрока считается по расстоянию до его маленького хитбокса,
/// стены и мебель (укрытия!) пулю гасят, разрушаемые предметы получают урон.
/// Других врагов пули не задевают.
/// Стихия пули: огонь поджигает пол там, где разбилась, и жжёт деревянные укрытия втрое сильнее;
/// лёд замедляет мага; молния на миг блокирует магию; тень летит сквозь стены, укрытия и щит.
/// </summary>
public class EnemyBullet : MonoBehaviour
{
    /// <summary>Все пули врагов (пар из клапана их гасит).</summary>
    public static readonly System.Collections.Generic.List<EnemyBullet> All = new System.Collections.Generic.List<EnemyBullet>();

    const float PropDamage = 5f;
    const float MaxLifetime = 8f;
    const float FirePatchChance = 0.35f;

    Vector2 velocity;
    float radius;
    int damage;
    Element element;
    float age;
    static readonly RaycastHit2D[] hits = new RaycastHit2D[8];

    public static EnemyBullet Spawn(EnemyDefinition def, Vector2 position, Vector2 direction, Material material)
    {
        var go = new GameObject("EnemyBullet");
        go.transform.position = position;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = def.bulletSprite;
        sr.sortingOrder = 20; // пули поверх всего
        if (material != null) sr.sharedMaterial = material;
        if (def.bulletRotates) go.transform.right = direction;
        if (def.damageElement == Element.Shadow) sr.color = new Color(0.75f, 0.6f, 1f, 0.8f); // полупрозрачные — «сквозь стены»

        var b = go.AddComponent<EnemyBullet>();
        b.velocity = direction.normalized * def.bulletSpeed * RunState.BulletSpeedMult;
        b.radius = def.bulletRadius;
        b.damage = def.bulletDamage;
        b.element = def.damageElement;
        All.Add(b);
        return b;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        Vector2 pos = transform.position;
        Vector2 step = velocity * dt;

        // Щит мага (поднятый предмет или барьер)
        if (PlayerShield.TryBlockBullet(pos + step, radius, element))
        {
            Destroy(gameObject);
            return;
        }

        // Игрок
        var player = PlayerHealth.Instance;
        if (player != null && !player.IsDead)
        {
            Vector2 closest = ClosestPointOnSegment(pos, pos + step, player.HitCenter);
            if ((closest - player.HitCenter).sqrMagnitude <= Sq(radius + player.hitRadius))
            {
                if (player.TakeHit(damage, velocity)) PlayerStatus.ApplyHit(element, player.HitCenter);
                Destroy(gameObject);
                return;
            }
        }

        // Стены и укрытия (теневые пули летят насквозь)
        if (element != Element.Shadow)
        {
            int n = Physics2D.CircleCast(pos, radius * 0.6f, step.normalized, ContactFilter2D.noFilter, hits, step.magnitude);
            for (int i = 0; i < n; i++)
            {
                var col = hits[i].collider;
                if (col == null || col.isTrigger) continue;
                if (col.GetComponentInParent<Enemy>() != null || col.GetComponentInParent<PlayerHealth>() != null) continue;
                var receiver = col.GetComponentInParent<IElementReceiver>();
                if (receiver != null) receiver.ReceiveElement(element, velocity, false);
                var d = col.GetComponentInParent<Destructible>();
                if (d != null) d.TakeElementalDamage(PropDamage, element, velocity);
                if (element == Element.Fire && Random.value < FirePatchChance)
                    FirePatch.Spawn(hits[i].centroid - velocity.normalized * 0.3f, true);
                Destroy(gameObject);
                return;
            }
        }
        else if (!Enemy.FlyBounds.Contains(pos + step) && age > 1f)
        {
            Destroy(gameObject); // вылетела за вагон
            return;
        }

        transform.position = pos + step;
        // Лужи: молния врага тоже бьёт током по воде, огонь поджигает масло
        FloorPool.ApplyElement(pos, radius, element, false);
        if (age > MaxLifetime) Destroy(gameObject);
    }

    void OnDestroy() => All.Remove(this);

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.2f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, radius);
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
