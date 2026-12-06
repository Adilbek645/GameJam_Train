using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Враг с простым ИИ на конечном автомате:
///   Появление (мигает, неуязвим) → Движение (по стилю из EnemyDefinition) →
///   Замах (стоит, глаза горят — время игроку среагировать) → Атака (пули / рывок / удар) → снова Движение.
/// Атакует издалека только если видит игрока (стены и мебель — укрытия), иначе обходит сбоку.
/// Если у врага есть ближний бой — бьёт, когда игрок подошёл вплотную (гибрид: и вблизи, и издалека).
/// Стихии: на враге может висеть статус (огонь/лёд/молния), вторая стихия поверх даёт реакцию (см. ElementReactions).
/// </summary>
public class Enemy : MonoBehaviour, IDamageable
{
    public static readonly List<Enemy> All = new List<Enemy>();
    public static event Action<Enemy> Killed;

    /// <summary>Где могут летать летающие враги (границы пола вагона). Задаёт WaveSpawner.</summary>
    public static Rect FlyBounds = new Rect(0.7f, 1.1f, 30.6f, 7.6f);

    const float SpawnTime = 0.7f;
    const float HurtFlashTime = 0.1f;
    const float SeparationRadius = 0.8f;
    const float MeleeRecoverTime = 0.25f;

    enum State { Spawning, Moving, Windup, Attacking, Dashing, Dead }

    public EnemyDefinition Definition { get; private set; }
    public Vector2 Center => (Vector2)transform.position + Vector2.up * (Definition != null ? Definition.bodyCenterHeight : 0.45f);
    public bool IsAlive => state != State.Dead;
    public float Health => health;
    /// <summary>Π: попаданий подряд и время последнего (MathBullet).</summary>
    [System.NonSerialized] public int productStacks;
    [System.NonSerialized] public float productTime = -10f;
    /// <summary>Максимум здоровья с учётом глубины забега и модификатора вагона.</summary>
    public float MaxHealth { get; private set; }

    /// <summary>Стихия, висящая на враге (None — нет).</summary>
    public Element Status { get; private set; }
    public bool IsStunned => stunTimer > 0f;
    public bool InPhaseTwo { get; private set; }

    Material material;
    SpriteRenderer sr;
    Rigidbody2D rb;
    Collider2D body;

    State state;
    float stateTimer, health, cooldown, meleeCooldown, animTime, hurtTimer;
    float strafeSign = 1f, strafeTimer, stuckTimer, losTimer, wanderTimer, seed;
    float statusTimer, burnTimer, stunTimer;
    bool hasLineOfSight = true;
    bool meleeSwing;
    int rotationIndex;
    EnemyDefinition atk; // откуда берутся параметры текущей атаки (сам враг или атака босса)
    Vector2 knockVelocity, dashDirection, wanderTarget;

    static readonly RaycastHit2D[] losHits = new RaycastHit2D[8];

    // ================= Создание =================
    public static Enemy Spawn(EnemyDefinition def, Vector2 position, Material spriteMaterial)
    {
        def = ShapeBestiary.Skin(def); // «цифровой» поезд: враги — геометрические фигуры
        bool boss = def.name.StartsWith("boss_");
        string affix = boss ? null : EliteAffixes.Roll(ref def); // элита: символ над головой и особое свойство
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
        col.offset = new Vector2(0f, def.bodyCenterHeight);

        if (def.flying)
        {
            // Летающие проходят сквозь мебель: тело — триггер, движение кинематическое в границах вагона
            rb.bodyType = RigidbodyType2D.Kinematic;
            col.isTrigger = true;
        }

        var e = go.AddComponent<Enemy>();
        e.Init(def, spriteMaterial, sr, rb, col);
        if (boss) { go.AddComponent<BossBrain>(); BossIntro.Show(e); } // плашка «Millennium Problem» + удар
        if (affix != null) go.AddComponent<EliteMarker>().Init(affix);
        return e;
    }

    void Init(EnemyDefinition def, Material mat, SpriteRenderer renderer, Rigidbody2D body2D, Collider2D col)
    {
        Definition = def;
        atk = def;
        material = mat;
        sr = renderer;
        rb = body2D;
        body = col;
        MaxHealth = def.maxHealth * RunState.EnemyHealthMult * (def.name.StartsWith("boss_") ? RunState.BossHealthMult : 1f);
        health = MaxHealth;
        state = State.Spawning;
        stateTimer = SpawnTime;
        cooldown = def.attackCooldown * UnityEngine.Random.Range(0.4f, 1f); // чтобы не стреляли все разом
        meleeCooldown = def.meleeWindup;
        seed = UnityEngine.Random.value * 100f;
        strafeSign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
        All.Add(this);
    }

    void OnDestroy() => All.Remove(this);

    // ================= Для особых приёмов (боссы, элита) =================
    /// <summary>Мгновенно переместиться (ступни в точку). Только живым и не в рывке.</summary>
    public void Teleport(Vector2 feet)
    {
        if (!IsAlive) return;
        if (state == State.Dashing) state = State.Moving;
        knockVelocity = Vector2.zero;
        rb.position = feet;
        transform.position = feet;
        if (rb.bodyType == RigidbodyType2D.Dynamic) rb.linearVelocity = Vector2.zero;
    }

    /// <summary>Сдвинуть врага (притяжение терминала «lim x→0»): летающих — в границах вагона.</summary>
    public void Nudge(Vector2 delta)
    {
        if (!IsAlive || state == State.Spawning) return;
        Vector2 next = rb.position + delta;
        if (Definition.flying)
        {
            next.x = Mathf.Clamp(next.x, FlyBounds.xMin, FlyBounds.xMax);
            next.y = Mathf.Clamp(next.y, FlyBounds.yMin, FlyBounds.yMax);
        }
        rb.position = next;
    }

    /// <summary>Не начинать обычную атаку ближайшие seconds (пока идёт особый приём).</summary>
    public void HoldAttacks(float seconds) => cooldown = Mathf.Max(cooldown, seconds);

    /// <summary>Враг сейчас свободен для особого приёма (не появляется, не замахивается, не атакует).</summary>
    public bool IsFree => state == State.Moving;

    // ================= Логика =================
    void Update()
    {
        if (Definition == null) return;
        float dt = Time.deltaTime;
        animTime += dt;
        hurtTimer -= dt;
        stunTimer -= dt;
        UpdateStatus(dt);
        if (state == State.Dead) { UpdateSprite(); return; }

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
                meleeCooldown -= dt;
                if (playerAlive && !IsStunned) TryStartAttack(player);
                break;

            case State.Windup:
                if (IsStunned) { CancelAttack(); break; }
                stateTimer -= dt;
                if (stateTimer <= 0f) ReleaseAttack();
                break;

            case State.Dashing:
                stateTimer -= dt;
                if (stateTimer <= 0f) EndAttack();
                break;
        }

        if (playerAlive) TryContactDamage(player);
        // при попадании — чистый цвет без оттенка стихии, чтобы кадр боли читался
        if (state != State.Spawning) sr.color = hurtTimer > 0f ? Color.white : StatusColor();
        UpdateFacing(player);
        UpdateSprite();
    }

    void TryStartAttack(PlayerHealth player)
    {
        var d = Definition;
        float dist = Vector2.Distance(Center, player.HitCenter);

        // Вплотную — бьём (гибриды предпочитают удар выстрелу)
        if (d.hasMelee && meleeCooldown <= 0f && dist <= d.meleeRange + player.hitRadius)
        {
            BeginWindup(player, true);
            return;
        }

        var next = PeekAttack();
        if (cooldown <= 0f && next.attack != EnemyAttack.None && dist <= next.attackRange
            && (next.attack == EnemyAttack.Dash || hasLineOfSight))
            BeginWindup(player, false);
    }

    EnemyDefinition PeekAttack()
    {
        var r = Definition.attackRotation;
        if (r == null || r.Length == 0) return Definition;
        var a = r[rotationIndex % r.Length];
        return a != null ? a : Definition;
    }

    float SpeedMultiplier
    {
        get
        {
            if (IsStunned) return 0f;
            float m = InPhaseTwo ? Definition.phaseTwoSpeedMultiplier : 1f;
            if (Status == Element.Ice) m *= ElementReactions.ChillSpeedMultiplier;
            return m;
        }
    }

    float CooldownMultiplier => InPhaseTwo ? Definition.phaseTwoCooldownMultiplier : 1f;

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
                v = dashDirection * atk.dashSpeed * SpeedMultiplier;
                break;
            case State.Attacking:
                v = meleeSwing ? Vector2.zero : Steering(player, fdt) * Definition.moveWhileAttacking;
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

        return desired.sqrMagnitude > 0.0001f ? desired.normalized * (Definition.moveSpeed * SpeedMultiplier) : Vector2.zero;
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
        velocity *= RunState.EnemySpeedMult; // модификатор «Скорый поезд»
        if (!Definition.flying) velocity *= FloorPool.EnemySpeedAt(rb.position); // лёд и масло на полу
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
    void BeginWindup(PlayerHealth player, bool melee)
    {
        meleeSwing = melee;
        if (!melee)
        {
            atk = PeekAttack();
            rotationIndex++;
        }
        state = State.Windup;
        stateTimer = melee ? Definition.meleeWindup : atk.windupTime;
        animTime = 0f;
        dashDirection = (player.HitCenter - Center).normalized;
        Sfx.Play("enemy_windup", 0.8f);
    }

    void ReleaseAttack()
    {
        animTime = 0f;
        if (meleeSwing)
        {
            state = State.Attacking;
            StartCoroutine(MeleeStrike());
        }
        else if (atk.attack == EnemyAttack.Dash)
        {
            state = State.Dashing;
            stateTimer = atk.dashDuration;
            Sfx.Play("enemy_dash", 0.8f);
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
        if (meleeSwing) meleeCooldown = Definition.meleeCooldown * UnityEngine.Random.Range(0.8f, 1.2f) * CooldownMultiplier;
        else cooldown = atk.attackCooldown * UnityEngine.Random.Range(0.8f, 1.2f) * CooldownMultiplier;
        meleeSwing = false;
    }

    void CancelAttack()
    {
        StopAllCoroutines();
        EndAttack();
    }

    IEnumerator MeleeStrike()
    {
        var d = Definition;
        Vector2 dir = dashDirection;
        CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.sparks : null,
                      Center + dir * d.meleeRange * 0.6f, 1.2f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);

        var player = PlayerHealth.Instance;
        if (player != null && !player.IsDead)
        {
            Vector2 to = player.HitCenter - Center;
            bool inReach = to.magnitude <= d.meleeRange + player.hitRadius;
            bool inArc = d.meleeArc >= 359f || Vector2.Angle(dir, to) <= d.meleeArc * 0.5f;
            if (inReach && inArc && player.TakeHit(d.meleeDamage, to, d.meleeKnockback))
                PlayerStatus.ApplyHit(d.meleeElement, player.HitCenter);
        }
        yield return new WaitForSeconds(MeleeRecoverTime);
        EndAttack();
    }

    IEnumerator FirePattern()
    {
        var d = atk;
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
        var d = atk;
        int count = Mathf.Max(1, d.bulletsPerVolley);
        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0.5f : i / (float)(count - 1);
            Fire(centerAngle + (t - 0.5f) * d.spreadAngle);
        }
    }

    void Fire(float angleDeg)
    {
        float a = (angleDeg + UnityEngine.Random.Range(-atk.inaccuracy, atk.inaccuracy)) * Mathf.Deg2Rad;
        var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        EnemyBullet.Spawn(atk, Center + dir * 0.25f, dir, material);
        Sfx.Play("enemy_shoot", 0.8f, 1f, 0.1f);
    }

    float AngleToPlayer()
    {
        var p = PlayerHealth.Instance;
        Vector2 to = p != null ? p.HitCenter - Center : (sr.flipX ? Vector2.left : Vector2.right);
        return Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg;
    }

    void TryContactDamage(PlayerHealth player)
    {
        if (Definition.contactDamage <= 0 || state == State.Spawning || IsStunned) return;
        Vector2 d = player.HitCenter - Center;
        if (d.sqrMagnitude <= Sq(Definition.bodyRadius + player.hitRadius)
            && player.TakeHit(Definition.contactDamage, d))
            PlayerStatus.ApplyHit(state == State.Dashing ? atk.damageElement : Definition.damageElement, player.HitCenter);
    }

    // ================= Стихии =================
    /// <summary>Попадание заклинанием игрока: урон с учётом слабостей, статусы и реакции.</summary>
    public void TakeSpellHit(SpellDefinition spell, Vector2 direction)
    {
        ElementReactions.ApplyHit(this, spell.element, spell.damage, direction, spell.knockback);
    }

    public float DamageMultiplier(Element e)
    {
        if (e == Element.None) return 1f;
        if (e == Definition.weakness) return 1.5f;
        if (e == Definition.resistance) return 0.5f;
        return 1f;
    }

    /// <summary>Повесить статус стихии (огонь, лёд, молния). Невосприимчивые к стихии его не получают.</summary>
    public void SetStatus(Element e, float duration)
    {
        if (!IsAlive || e == Definition.resistance) return;
        if (e != Element.Fire && e != Element.Ice && e != Element.Lightning) return;
        if (Status != e) burnTimer = ElementReactions.BurnTickInterval;
        Status = e;
        statusTimer = Mathf.Max(statusTimer, duration);
    }

    public void ClearStatus()
    {
        Status = Element.None;
        statusTimer = 0f;
    }

    public void Stun(float seconds)
    {
        if (!IsAlive) return;
        stunTimer = Mathf.Max(stunTimer, seconds);
    }

    void UpdateStatus(float dt)
    {
        if (Status == Element.None) return;
        statusTimer -= dt;
        if (statusTimer <= 0f) { ClearStatus(); return; }
        if (Status == Element.Fire)
        {
            burnTimer -= dt;
            if (burnTimer <= 0f)
            {
                burnTimer = ElementReactions.BurnTickInterval;
                TakeDamage(ElementReactions.BurnDamagePerTick, Vector2.zero, 0f);
            }
        }
    }

    Color StatusColor()
    {
        if (IsStunned) return new Color(0.7f, 0.7f, 0.75f);
        if (Status == Element.None) return Color.white;
        return Color.Lerp(Color.white, Elements.Tint(Status), 0.6f);
    }

    // ================= Урон и смерть =================
    public void TakeDamage(float amount, Vector2 hitDirection, float knockback)
    {
        if (state == State.Dead || state == State.Spawning) return;
        health -= amount;
        hurtTimer = HurtFlashTime;
        if (hitDirection.sqrMagnitude > 0f)
            knockVelocity += hitDirection.normalized * knockback * Definition.knockbackScale * 2f;
        if (health <= 0f) { Die(); return; }
        if (amount > 0.5f) Sfx.Play("enemy_hit", 0.8f, 1f, 0.12f);
        bool tick = knockback <= 0f && hitDirection.sqrMagnitude == 0f; // горение, пар по области — без отдачи
        if (!tick) Feedback.Impact(Feedback.Tier.Small);

        if (!InPhaseTwo && Definition.phaseTwoAt > 0f && health <= MaxHealth * Definition.phaseTwoAt)
        {
            InPhaseTwo = true;
            Stun(0.6f);
            Sfx.Play("boss_phase", 1f, 1f, 0f);
            CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.steam : null, Center, 2.5f);
            FloatingText.Show("Phase two!", Center + Vector2.up * 0.4f, new Color(1f, 0.5f, 0.4f));
            Feedback.Impact(Feedback.Tier.Large);
        }
    }

    void Die()
    {
        state = State.Dead;
        animTime = 0f;
        StopAllCoroutines();
        ClearStatus();
        body.enabled = false;
        if (rb.bodyType == RigidbodyType2D.Dynamic) rb.linearVelocity = Vector2.zero;
        sr.color = Color.white;
        All.Remove(this);
        bool boss = Definition.phaseTwoAt > 0f;
        Feedback.Impact(boss ? Feedback.Tier.Huge : Feedback.Tier.Medium); // босс — сильнее всех
        Shatter(boss);
        Killed?.Invoke(this);
    }

    // ================= Осколки при смерти =================
    static readonly System.Collections.Generic.Dictionary<Sprite, Color> shardColors = new System.Collections.Generic.Dictionary<Sprite, Color>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetShardColors() => shardColors.Clear();

    /// <summary>Фигура разлетается искрами своего цвета (босс — гуще и дальше) и вспыхивает белым.</summary>
    void Shatter(bool boss)
    {
        Color c = ShardColor(sr.sprite);
        Vector2 at = Center;
        Spark.Spawn(at, Vector2.zero, Color.white, boss ? 0.2f : 0.1f);
        int n = boss ? 28 : 10;
        float speed = boss ? 8f : 5f;
        for (int i = 0; i < n; i++)
        {
            float a = (i + UnityEngine.Random.value * 0.6f) / n * Mathf.PI * 2f;
            Vector2 v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed * UnityEngine.Random.Range(0.5f, 1f);
            Spark.Spawn(at, v, i % 4 == 0 ? Color.white : c, UnityEngine.Random.Range(0.25f, boss ? 0.6f : 0.4f));
        }
    }

    /// <summary>Самый яркий цвет спрайта (фигуры рисуются кодом и читаемы); не вышло — белый.</summary>
    static Color ShardColor(Sprite s)
    {
        if (s == null) return Color.white;
        if (shardColors.TryGetValue(s, out var known)) return known;
        Color best = Color.white;
        try
        {
            if (s.texture != null && s.texture.isReadable)
            {
                var r = s.textureRect;
                var px = s.texture.GetPixels((int)r.x, (int)r.y, (int)r.width, (int)r.height);
                float top = -1f;
                foreach (var p in px)
                {
                    if (p.a < 0.5f) continue;
                    float sat = Mathf.Max(p.r, p.g, p.b) - Mathf.Min(p.r, p.g, p.b);
                    float score = sat + Mathf.Max(p.r, p.g, p.b) * 0.5f; // насыщенный и яркий — «цвет фигуры»
                    if (score > top) { top = score; best = p; }
                }
                best.a = 1f;
            }
        }
        catch (System.Exception) { best = Color.white; }
        shardColors[s] = best;
        return best;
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

        // Кадры атаки: у удара — свои (самого врага), у выстрела/рывка — из ассета текущей атаки
        var frames = meleeSwing ? d.attackFrames : atk.attackFrames;
        if (frames == null || frames.Length < 2) frames = d.attackFrames;
        bool hasAttack = frames != null && frames.Length >= 2;
        if (hasAttack && state == State.Windup) { sr.sprite = frames[0]; return; }
        if (hasAttack && (state == State.Dashing || (state == State.Attacking && animTime < 0.25f))) { sr.sprite = frames[frames.Length - 1]; return; }

        var walk = InPhaseTwo && d.phaseTwoFrames != null && d.phaseTwoFrames.Length > 0 ? d.phaseTwoFrames : d.walkFrames;
        if (walk == null || walk.Length == 0) return;
        sr.sprite = walk[Mathf.FloorToInt(animTime * d.walkFps) % walk.Length];
    }

    static float Sq(float v) => v * v;

    // Хитбокс тела — виден в Game с включённой кнопкой Gizmos
    void OnDrawGizmos()
    {
        if (Definition == null || !IsAlive) return;
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.9f);
        Gizmos.DrawWireSphere(Center, Definition.bodyRadius);
    }

    void OnDrawGizmosSelected()
    {
        if (Definition == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(Center, Definition.attackRange);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(Center, Definition.preferredDistance);
        if (Definition.hasMelee)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(Center, Definition.meleeRange);
        }
    }
}
