using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Враг с простым ИИ на конечном автомате:
///   Появление (мигает, неуязвим) → Движение (по стилю из EnemyDefinition) →
///   Замах (стоит, глаза горят — время игроку среагировать) → Атака (пули / рывок) → снова Движение.
/// Атакует только если видит игрока (стены и мебель — укрытия), иначе обходит сбоку.
/// </summary>
public class Enemy : MonoBehaviour, IDamageable
{
    public static readonly List<Enemy> All = new List<Enemy>();
    public static event Action<Enemy> Killed;

    /// <summary>Где могут летать летающие враги (границы пола вагона). Задаёт WaveSpawner.</summary>
    public static Rect FlyBounds = new Rect(0.7f, 1.1f, 30.6f, 7.6f);

    const float SpawnTime = 0.7f;
    const float CenterHeight = 0.45f;
    const float HurtFlashTime = 0.06f;
    const float SeparationRadius = 0.8f;

    enum State { Spawning, Moving, Windup, Attacking, Dashing, Dead }

    public EnemyDefinition Definition { get; private set; }
    public Vector2 Center => (Vector2)transform.position + Vector2.up * CenterHeight;
    public bool IsAlive => state != State.Dead;

    Material material;
    SpriteRenderer sr;
    Rigidbody2D rb;
    Collider2D body;

    State state;
    float stateTimer, health, cooldown, animTime, hurtTimer;
    float strafeSign = 1f, strafeTimer, stuckTimer, losTimer, wanderTimer, seed;
    bool hasLineOfSight = true;
    Vector2 knockVelocity, dashDirection, wanderTarget;

    static readonly RaycastHit2D[] losHits = new RaycastHit2D[8];

    // ================= Создание =================
    public static Enemy Spawn(EnemyDefinition def, Vector2 position, Material spriteMaterial)
    {
        var go = new GameObject(def.name);
        go.transform.position = position;

        var sr = go.AddComponent<SpriteRenderer>();
        if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;
        sr.sprite = def.walkFrames != null && def.walkFrames.Length > 0 ? def.walkFrames[0] : null;

        var rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        var col = go.AddComponent<CircleCollider2D>();
        col.radius = def.bodyRadius;
        col.offset = new Vector2(0f, CenterHeight);

        if (def.flying)
        {
            // Летающие проходят сквозь мебель: тело — триггер, движение кинематическое в границах вагона
            rb.bodyType = RigidbodyType2D.Kinematic;
            col.isTrigger = true;
        }

        var e = go.AddComponent<Enemy>();
        e.Init(def, spriteMaterial, sr, rb, col);
        return e;
    }

    void Init(EnemyDefinition def, Material mat, SpriteRenderer renderer, Rigidbody2D body2D, Collider2D col)
    {
        Definition = def;
        material = mat;
        sr = renderer;
        rb = body2D;
        body = col;
        health = def.maxHealth;
        state = State.Spawning;
        stateTimer = SpawnTime;
        cooldown = def.attackCooldown * UnityEngine.Random.Range(0.4f, 1f); // чтобы не стреляли все разом
        seed = UnityEngine.Random.value * 100f;
        strafeSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
        All.Add(this);
    }

    void OnDestroy() => All.Remove(this);

    // ================= Логика =================
    void Update()
    {
        if (Definition == null) return;
        float dt = Time.deltaTime;
        animTime += dt;
        hurtTimer -= dt;
        var player = PlayerHealth.Instance;
        bool playerAlive = player != null && !player.IsDead;

        switch (state)
        {
            case State.Spawning:
                stateTimer -= dt;
                sr.color = new Color(1f, 1f, 1f, Mathf.FloorToInt(stateTimer * 16f) % 2 == 0 ? 0.35f : 0.9f);
                if (stateTimer <= 0f) { state = State.Moving; sr.color = Color.white; }
                break;

            case State.Moving:
                cooldown -= dt;
                if (playerAlive && cooldown <= 0f && Definition.attack != EnemyAttack.None
                    && Vector2.Distance(Center, player.HitCenter) <= Definition.attackRange
                    && (Definition.attack == EnemyAttack.Dash || hasLineOfSight))
                    BeginWindup(player);
                break;

            case State.Windup:
                stateTimer -= dt;
                if (stateTimer <= 0f) ReleaseAttack();
                break;

            case State.Dashing:
                stateTimer -= dt;
                if (stateTimer <= 0f) EndAttack();
                break;

            case State.Dead:
                UpdateSprite();
                return;
        }

        if (playerAlive) TryContactDamage(player);
        UpdateFacing(player);
        UpdateSprite();
    }

    void FixedUpdate()
    {
        if (Definition == null) return;
        float fdt = Time.fixedDeltaTime;
        var player = PlayerHealth.Instance;

        losTimer -= fdt;
        if (losTimer <= 0f && player != null)
        {
            losTimer = 0.15f;
            hasLineOfSight = HasLineOfSight(player.HitCenter);
        }

        Vector2 v;
        switch (state)
        {
            case State.Dead:
            case State.Spawning:
            case State.Windup:
                v = Vector2.zero;
                break;
            case State.Dashing:
                v = dashDirection * Definition.dashSpeed;
                break;
            case State.Attacking:
                v = Steering(player, fdt) * Definition.moveWhileAttacking;
                break;
            default:
                v = Steering(player, fdt);
                break;
        }

        v += knockVelocity;
        knockVelocity = Vector2.MoveTowards(knockVelocity, Vector2.zero, 25f * fdt);
        Move(v, fdt);
    }

    Vector2 Steering(PlayerHealth player, float fdt)
    {
        strafeTimer -= fdt;
        if (strafeTimer <= 0f)
        {
            strafeSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            strafeTimer = UnityEngine.Random.Range(1.2f, 2.8f);
        }

        Vector2 desired;
        if (player == null || player.IsDead)
        {
            desired = Wander(null, fdt);
        }
        else
        {
            Vector2 to = player.HitCenter - Center;
            float dist = to.magnitude;
            Vector2 dir = dist > 0.01f ? to / dist : Vector2.right;
            Vector2 perp = new Vector2(-dir.y, dir.x) * strafeSign;

            switch (Definition.movement)
            {
                case EnemyMovement.KeepDistance:
                    float p = Definition.preferredDistance;
                    if (!hasLineOfSight) desired = perp + dir * 0.6f;            // обходим укрытие
                    else if (dist > p + 0.8f) desired = dir + perp * 0.3f;       // подходим
                    else if (dist < p - 0.8f) desired = -dir + perp * 0.5f;      // отступаем
                    else desired = perp;                                         // кружим
                    break;
                case EnemyMovement.Swarm:
                    desired = dir + perp * Mathf.Sin(Time.time * 5f + seed) * 0.8f;
                    break;
                case EnemyMovement.Wander:
                    desired = Wander(player, fdt);
                    break;
                default:
                    desired = hasLineOfSight ? dir : dir + perp * 0.7f;
                    break;
            }
        }

        desired += Separation() * 1.2f;

        // Наземный враг упёрся в препятствие — обходим с другой стороны
        if (!Definition.flying && desired.sqrMagnitude > 0.1f && rb.linearVelocity.sqrMagnitude < 0.05f)
        {
            stuckTimer += fdt;
            if (stuckTimer > 0.35f) { strafeSign = -strafeSign; strafeTimer = 1.5f; stuckTimer = 0f; }
        }
        else stuckTimer = 0f;

        return desired.sqrMagnitude > 0.0001f ? desired.normalized * Definition.moveSpeed : Vector2.zero;
    }

    Vector2 Wander(PlayerHealth player, float fdt)
    {
        wanderTimer -= fdt;
        if (wanderTimer <= 0f || (wanderTarget - Center).sqrMagnitude < 0.25f)
        {
            wanderTimer = UnityEngine.Random.Range(2f, 3.5f);
            Vector2 anchor = player != null ? player.HitCenter : Center;
            Vector2 t = anchor + UnityEngine.Random.insideUnitCircle.normalized * Definition.preferredDistance;
            wanderTarget = new Vector2(Mathf.Clamp(t.x, FlyBounds.xMin, FlyBounds.xMax),
                                       Mathf.Clamp(t.y, FlyBounds.yMin, FlyBounds.yMax));
        }
        return wanderTarget - Center;
    }

    Vector2 Separation()
    {
        Vector2 sum = Vector2.zero;
        foreach (var other in All)
        {
            if (other == this || !other.IsAlive) continue;
            Vector2 d = Center - other.Center;
            float m = d.magnitude;
            if (m < SeparationRadius && m > 0.0001f) sum += d / m * (SeparationRadius - m) / SeparationRadius;
        }
        return sum;
    }

    void Move(Vector2 velocity, float fdt)
    {
        if (Definition.flying)
        {
            Vector2 next = rb.position + velocity * fdt;
            next.x = Mathf.Clamp(next.x, FlyBounds.xMin, FlyBounds.xMax);
            next.y = Mathf.Clamp(next.y, FlyBounds.yMin, FlyBounds.yMax);
            rb.MovePosition(next);
        }
        else rb.linearVelocity = velocity;
    }

    bool HasLineOfSight(Vector2 target)
    {
        int n = Physics2D.Linecast(Center, target, ContactFilter2D.noFilter, losHits);
        for (int i = 0; i < n; i++)
        {
            var col = losHits[i].collider;
            if (col == null || col.isTrigger) continue;
            if (col.GetComponentInParent<Enemy>() != null || col.GetComponentInParent<PlayerHealth>() != null) continue;
            return false;
        }
        return true;
    }

    // ================= Атаки =================
    void BeginWindup(PlayerHealth player)
    {
        state = State.Windup;
        stateTimer = Definition.windupTime;
        animTime = 0f;
        dashDirection = (player.HitCenter - Center).normalized;
    }

    void ReleaseAttack()
    {
        animTime = 0f;
        if (Definition.attack == EnemyAttack.Dash)
        {
            state = State.Dashing;
            stateTimer = Definition.dashDuration;
        }
        else
        {
            state = State.Attacking;
            StartCoroutine(FirePattern());
        }
    }

    void EndAttack()
    {
        state = State.Moving;
        cooldown = Definition.attackCooldown * UnityEngine.Random.Range(0.8f, 1.2f);
    }

    IEnumerator FirePattern()
    {
        var d = Definition;
        int volleys = Mathf.Max(1, d.volleys);
        var wait = new WaitForSeconds(d.volleyInterval);

        switch (d.attack)
        {
            case EnemyAttack.Fan:
                for (int v = 0; v < volleys; v++)
                {
                    FireFan(AngleToPlayer());
                    if (v < volleys - 1) yield return wait;
                }
                break;

            case EnemyAttack.Ring:
                float offset = UnityEngine.Random.Range(0f, 360f);
                for (int v = 0; v < volleys; v++)
                {
                    int count = Mathf.Max(1, d.bulletsPerVolley);
                    for (int i = 0; i < count; i++) Fire(offset + v * d.rotationStep + 360f * i / count);
                    if (v < volleys - 1) yield return wait;
                }
                break;

            case EnemyAttack.Spiral:
                float angle = AngleToPlayer();
                int arms = Mathf.Max(1, d.bulletsPerVolley);
                for (int v = 0; v < volleys; v++)
                {
                    for (int a = 0; a < arms; a++) Fire(angle + 360f * a / arms);
                    angle += d.rotationStep * d.volleyInterval;
                    yield return wait;
                }
                break;
        }
        EndAttack();
    }

    void FireFan(float centerAngle)
    {
        var d = Definition;
        int count = Mathf.Max(1, d.bulletsPerVolley);
        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0.5f : i / (float)(count - 1);
            Fire(centerAngle + (t - 0.5f) * d.spreadAngle);
        }
    }

    void Fire(float angleDeg)
    {
        float a = (angleDeg + UnityEngine.Random.Range(-Definition.inaccuracy, Definition.inaccuracy)) * Mathf.Deg2Rad;
        var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        EnemyBullet.Spawn(Definition, Center + dir * 0.25f, dir, material);
    }

    float AngleToPlayer()
    {
        var p = PlayerHealth.Instance;
        Vector2 to = p != null ? p.HitCenter - Center : (sr.flipX ? Vector2.left : Vector2.right);
        return Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
    }

    void TryContactDamage(PlayerHealth player)
    {
        if (Definition.contactDamage <= 0 || state == State.Spawning) return;
        Vector2 d = player.HitCenter - Center;
        if (d.sqrMagnitude <= Sq(Definition.bodyRadius + player.hitRadius))
            player.TakeHit(Definition.contactDamage, d);
    }

    // ================= Урон и смерть =================
    public void TakeDamage(float amount, Vector2 hitDirection, float knockback)
    {
        if (state == State.Dead || state == State.Spawning) return;
        health -= amount;
        hurtTimer = HurtFlashTime;
        if (hitDirection.sqrMagnitude > 0f)
            knockVelocity += hitDirection.normalized * knockback * Definition.knockbackScale * 2f;
        if (health <= 0f) Die();
    }

    void Die()
    {
        state = State.Dead;
        animTime = 0f;
        StopAllCoroutines();
        body.enabled = false;
        if (rb.bodyType == RigidbodyType2D.Dynamic) rb.linearVelocity = Vector2.zero;
        sr.color = Color.white;
        All.Remove(this);
        CameraFollow.Shake(0.06f, 0.08f);
        Killed?.Invoke(this);
    }

    // ================= Анимация =================
    void UpdateFacing(PlayerHealth player)
    {
        if (state == State.Dashing) { if (Mathf.Abs(dashDirection.x) > 0.05f) sr.flipX = dashDirection.x < 0f; return; }
        if (player == null) return;
        float dx = player.HitCenter.x - Center.x;
        if (Mathf.Abs(dx) > 0.1f) sr.flipX = dx < 0f; // спрайты нарисованы смотрящими вправо
    }

    void UpdateSprite()
    {
        var d = Definition;
        if (state == State.Dead)
        {
            int i = Mathf.FloorToInt(animTime * d.deathFps);
            if (d.deathFrames == null || i >= d.deathFrames.Length) { Destroy(gameObject); return; }
            sr.sprite = d.deathFrames[i];
            return;
        }
        if (hurtTimer > 0f && d.deathFrames != null && d.deathFrames.Length > 0) { sr.sprite = d.deathFrames[0]; return; }

        bool hasAttack = d.attackFrames != null && d.attackFrames.Length >= 2;
        if (hasAttack && state == State.Windup) { sr.sprite = d.attackFrames[0]; return; }
        if (hasAttack && (state == State.Dashing || (state == State.Attacking && animTime < 0.25f))) { sr.sprite = d.attackFrames[1]; return; }

        if (d.walkFrames == null || d.walkFrames.Length == 0) return;
        sr.sprite = d.walkFrames[Mathf.FloorToInt(animTime * d.walkFps) % d.walkFrames.Length];
    }

    static float Sq(float v) => v * v;

    void OnDrawGizmosSelected()
    {
        if (Definition == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(Center, Definition.attackRange);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(Center, Definition.preferredDistance);
    }
}
