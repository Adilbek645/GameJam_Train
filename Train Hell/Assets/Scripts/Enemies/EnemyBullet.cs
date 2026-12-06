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

    // Узоры боссов и элиты: изгиб, разгон, волна, задержка с предупреждением, орбита, сквозь стены
    float curve, accel, maxSpeed = 30f, waveAmp, waveFreq, delay, lifetime = MaxLifetime;
    bool passWalls;
    Transform orbitCenter;
    float orbitRadius, orbitAngle, orbitSpeed, orbitTime;
    Vector2 orbitOffset;
    Vector2 waveOffset;
    SpriteRenderer sr;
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
        b.sr = sr;
        b.velocity = direction.normalized * def.bulletSpeed * RunState.BulletSpeedMult;
        b.radius = def.bulletRadius;
        b.damage = def.bulletDamage;
        b.element = def.damageElement;
        All.Add(b);
        return b;
    }

    /// <summary>Умножить скорость (терминал «t/2» замедляет пули, потом возвращает).</summary>
    public void ScaleSpeed(float k) => velocity *= k;

    /// <summary>Текущая скорость (для терминала «f(x) = −x», который разворачивает пули).</summary>
    public Vector2 Velocity => velocity;

    // ---------- настройки узора (цепочкой: Spawn(...).Speed(5).Curve(90)) ----------
    public EnemyBullet Speed(float speed) { velocity = velocity.normalized * speed * RunState.BulletSpeedMult; return this; }
    /// <summary>Поворот скорости, градусов в секунду (изогнутая траектория).</summary>
    public EnemyBullet Curve(float degPerSec) { curve = degPerSec; return this; }
    /// <summary>Разгон (или торможение, если меньше 0), юнитов/с², до maxSpeed.</summary>
    public EnemyBullet Accel(float perSec, float max = 30f) { accel = perSec; maxSpeed = max; return this; }
    /// <summary>Покачивание поперёк полёта.</summary>
    public EnemyBullet Wave(float amplitude, float frequency) { waveAmp = amplitude; waveFreq = frequency; return this; }
    /// <summary>Пуля висит на месте и мигает (не ранит), потом летит — предупреждение игроку.</summary>
    public EnemyBullet Delay(float seconds) { delay = seconds; return this; }
    public EnemyBullet Life(float seconds) { lifetime = seconds; return this; }
    public EnemyBullet PassWalls() { passWalls = true; return this; }
    /// <summary>Кружит вокруг центра duration секунд, потом улетает по касательной.</summary>
    public EnemyBullet Orbit(Transform center, Vector2 offset, float radius, float angleDeg, float degPerSec, float duration)
    {
        orbitCenter = center; orbitOffset = offset; orbitRadius = radius; orbitAngle = angleDeg; orbitSpeed = degPerSec; orbitTime = duration;
        return this;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;

        if (delay > 0f)
        {
            delay -= dt;
            if (sr != null) sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, Mathf.FloorToInt(age * 14f) % 2 == 0 ? 0.35f : 0.9f);
            if (delay > 0f) return;
            if (sr != null) sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, 1f);
        }

        if (orbitTime > 0f && orbitCenter != null)
        {
            orbitTime -= dt;
            orbitAngle += orbitSpeed * dt;
            float a = orbitAngle * Mathf.Deg2Rad;
            Vector2 radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 c = (Vector2)orbitCenter.position + orbitOffset;
            Vector2 next = c + radial * orbitRadius;
            if (orbitTime <= 0f)
            {
                // Срыв с орбиты: по касательной, наружу
                Vector2 tangent = new Vector2(-radial.y, radial.x) * Mathf.Sign(orbitSpeed);
                velocity = (tangent + radial * 0.6f).normalized * Mathf.Max(velocity.magnitude, 3f);
            }
            if (HitsPlayer((Vector2)transform.position, next)) return;
            transform.position = next;
            return;
        }

        if (curve != 0f) velocity = (Vector2)(Quaternion.Euler(0f, 0f, curve * dt) * velocity);
        if (accel != 0f)
        {
            float spd = Mathf.Clamp(velocity.magnitude + accel * dt, 0f, maxSpeed);
            Vector2 dir = velocity.sqrMagnitude > 1e-6f ? velocity.normalized : Vector2.right;
            velocity = dir * spd;
        }
        Vector2 pos = transform.position;
        Vector2 step = velocity * dt;
        if (waveAmp > 0f && velocity.sqrMagnitude > 1e-6f)
        {
            Vector2 n = new Vector2(-velocity.y, velocity.x).normalized;
            Vector2 offset = n * Mathf.Sin(age * waveFreq) * waveAmp;
            step += offset - waveOffset;
            waveOffset = offset;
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

        // Стены и укрытия (теневые пули и узоры боссов «сквозь стены» летят насквозь)
        if (passWalls)
        {
            if (age > 1f && !Enemy.FlyBounds.Contains(pos + step) && !new Rect(Enemy.FlyBounds.position - Vector2.one * 3f, Enemy.FlyBounds.size + Vector2.one * 6f).Contains(pos + step))
            {
                Destroy(gameObject);
                return;
            }
        }
        else if (element != Element.Shadow)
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
        if (age > lifetime) Destroy(gameObject);
    }

    bool HitsPlayer(Vector2 from, Vector2 to)
    {
        var player = PlayerHealth.Instance;
        if (player == null || player.IsDead) return false;
        Vector2 closest = ClosestPointOnSegment(from, to, player.HitCenter);
        if ((closest - player.HitCenter).sqrMagnitude > Sq(radius + player.hitRadius)) return false;
        if (player.TakeHit(damage, to - from)) PlayerStatus.ApplyHit(element, player.HitCenter);
        Destroy(gameObject);
        return true;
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
