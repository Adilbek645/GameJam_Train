using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Пуля квадрата. Летит прямо или по формуле (синусоида, восьмёрка ∞), попадания — CircleCast по отрезку пути.
/// Улучшения: отскок от стен |x|, пробитие sec, деление ÷2 / фрактал, самонаведение d/dx, взрыв Σ,
/// след ∫, урон от дистанции x².
/// </summary>
public class MathBullet : MonoBehaviour
{
    public const int SortingOrder = 20;

    BulletStats s;
    Transform owner;
    Vector2 dir, basePos, origin, perp;
    float traveled, age, damageScale, nextTrailAt;
    int pierceLeft, bouncesLeft, depth;
    float bouncedAt = -1f;   // |x|: когда был последний отскок (чтобы не «прилипнуть» к стене)
    bool dead, retargeted, noBurst;
    float power = 1f;        // mod 3: усиленная пуля (множитель урона), 1 — обычная
    float extraHoming;
    SpriteRenderer sr;
    TrailRenderer trail;
    Collider2D ignore;
    readonly HashSet<Collider2D> hitAlready = new HashSet<Collider2D>();

    // ∞: пуля долетает до конца дальности и возвращается к квадрату по прямой
    bool returning;

    static readonly RaycastHit2D[] hits = new RaycastHit2D[16];
    /// <summary>Все пули квадрата (враждебный терминал «f(x) = −x» разворачивает их против игрока).</summary>
    public static readonly List<MathBullet> All = new List<MathBullet>();
    public Vector2 Direction => dir;
    static Material spriteMaterial, trailMaterial;

    public static MathBullet Spawn(BulletStats stats, Vector2 at, Vector2 direction, int depth, float damageScale, Transform owner, Collider2D ignore = null)
    {
        var go = new GameObject("MathBullet");
        go.transform.position = at;
        var b = go.AddComponent<MathBullet>();
        b.s = stats;
        b.owner = owner;
        b.dir = direction.normalized;
        b.basePos = b.origin = at;
        b.perp = new Vector2(-b.dir.y, b.dir.x);
        b.depth = depth;
        b.damageScale = damageScale;
        b.pierceLeft = stats.pierce;
        b.bouncesLeft = stats.bounces;
        b.ignore = ignore;
        b.Build();
        All.Add(b);
        return b;
    }

    void Build()
    {
        sr = gameObject.AddComponent<SpriteRenderer>();
        int size = depth > 0 ? Mathf.Max(2, s.size - depth) : s.size;
        sr.sprite = ShapeArt.Bullet(size);
        sr.color = s.color;
        sr.sortingOrder = SortingOrder;
        if (spriteMaterial == null && RunArt.I != null) spriteMaterial = RunArt.I.spriteMaterial;
        if (spriteMaterial != null) sr.sharedMaterial = spriteMaterial;

        // Лазерный след у синусоиды и бесконечности — видно форму полёта
        if (s.sine || s.lemniscate)
        {
            trail = gameObject.AddComponent<TrailRenderer>();
            // Тот же неосвещённый материал, что у спрайтов (URP): цвет следа — из цвета вершин
            if (trailMaterial == null) trailMaterial = spriteMaterial != null ? spriteMaterial : new Material(Shader.Find("Sprites/Default"));
            trail.sharedMaterial = trailMaterial;
            trail.time = s.lemniscate ? 0.35f : 0.18f;
            trail.minVertexDistance = 0.05f;
            float w = (size + 1) / 16f;
            trail.widthCurve = AnimationCurve.Linear(0f, w, 1f, w * 0.3f);
            var c = s.color;
            trail.startColor = new Color(Mathf.Lerp(c.r, 1f, 0.5f), Mathf.Lerp(c.g, 1f, 0.5f), Mathf.Lerp(c.b, 1f, 0.5f), 0.95f);
            trail.endColor = new Color(c.r, c.g, c.b, 0f);
            trail.sortingOrder = SortingOrder - 1;
            trail.numCapVertices = 0;
        }
    }

    /// <summary>mod 3: пуля крупнее, золотая, со следом; при попадании — «бум» и множитель над целью.</summary>
    public void Empower(float mult)
    {
        power = mult;
        sr.sprite = ShapeArt.Bullet(s.size + 2);
        sr.color = ProcFx.PowerColor;
        if (trail == null)
        {
            trail = gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = spriteMaterial != null ? spriteMaterial : new Material(Shader.Find("Sprites/Default"));
            trail.time = 0.12f;
            trail.minVertexDistance = 0.05f;
            trail.widthCurve = AnimationCurve.Linear(0f, (s.size + 2) / 16f, 1f, 0f);
            trail.startColor = ProcFx.PowerColor;
            trail.endColor = new Color(ProcFx.PowerColor.r, ProcFx.PowerColor.g, ProcFx.PowerColor.b, 0f);
            trail.sortingOrder = SortingOrder - 1;
        }
    }

    float Damage
    {
        get
        {
            float d = s.damage * damageScale;
            if (s.distanceBoost > 0f) d *= 1f + s.distanceBoost * Mathf.Clamp01(traveled / s.range);
            return d;
        }
    }

    void Update()
    {
        if (dead) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        age += dt;
        Vector2 from = transform.position;
        Vector2 to;

        if (s.lemniscate && returning)
        {
            // ∞: обратно к квадрату по прямой, сквозь всё; долетела — исчезает
            Vector2 home = owner != null ? (Vector2)owner.position + new Vector2(0f, 0.375f) : origin;
            Vector2 back = home - from;
            float step = s.speed * 1.15f * dt;
            if (back.magnitude <= step + 0.2f || age > 8f) { Die(from, false); return; }
            dir = back.normalized;
            to = from + dir * step;
        }
        else
        {
            if (s.homing > 0f || extraHoming > 0f) Steer(dt);
            float speed = s.speed * (s.accelerate ? 1f + 1.5f * Mathf.Clamp01(traveled / s.range) : 1f);
            float step = speed * dt;
            basePos += dir * step;
            traveled += step;
            to = basePos;
            if (s.sine) to += perp * (Mathf.Sin(traveled * 3.2f) * 0.55f);
            if (s.lemniscate && traveled >= s.range)
            {
                returning = true;
                hitAlready.Clear(); // на обратном пути бьёт снова
            }
        }

        if (Hit(from, to)) return;
        transform.position = to;
        transform.right = (to - from).sqrMagnitude > 1e-6f ? (to - from) : dir;

        // ∫ — урон по площади под траекторией
        if (s.trail && age >= nextTrailAt)
        {
            nextTrailAt = age + 0.07f;
            IntegralZone.Spawn(to, s.damage * 0.9f * damageScale, s.color);
        }

        // ∅: пули стирают вражеские
        if (s.erase) Erase(to);

        if (!s.lemniscate && traveled >= s.range)
        {
            if (s.limit && !retargeted && Retarget()) return;
            Die(to, false);
        }
    }

    /// <summary>lim: промахнувшаяся пуля разворачивается к ближайшему врагу.</summary>
    bool Retarget()
    {
        retargeted = true;
        Spark.Spawn(transform.position, Vector2.zero, Color.white, 0.15f); // lim: вспышка разворота
        Enemy best = null;
        float bestD = 9f * 9f;
        Vector2 p = transform.position;
        foreach (var e in Enemy.All)
        {
            if (e == null || !e.IsAlive) continue;
            float sq = (e.Center - p).sqrMagnitude;
            if (sq < bestD) { bestD = sq; best = e; }
        }
        if (best == null) return false;
        dir = (best.Center - p).normalized;
        perp = new Vector2(-dir.y, dir.x);
        basePos = p;
        traveled = s.range * 0.3f;
        extraHoming = 400f;
        return true;
    }

    void Erase(Vector2 at)
    {
        var list = EnemyBullet.All;
        float r = s.radius + 0.15f;
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var b = list[i];
            if (b == null) continue;
            if (((Vector2)b.transform.position - at).sqrMagnitude > r * r) continue;
            Spark.Spawn(b.transform.position, Vector2.zero, Color.white, 0.12f);
            Destroy(b.gameObject);
        }
    }

    /// <summary>d/dx: плавный поворот к ближайшему врагу впереди.</summary>
    void Steer(float dt)
    {
        Enemy best = null;
        float bestD = 7f * 7f;
        Vector2 p = transform.position;
        foreach (var e in Enemy.All)
        {
            if (e == null || !e.IsAlive) continue;
            Vector2 d = e.Center - p;
            float sq = d.sqrMagnitude;
            if (sq < bestD && Vector2.Dot(d.normalized, dir) > -0.2f) { bestD = sq; best = e; }
        }
        if (best == null) return;
        Vector2 want = (best.Center - p).normalized;
        float ang = Vector2.SignedAngle(dir, want);
        float rate = Mathf.Max(s.homing, extraHoming);
        float turn = Mathf.Clamp(ang, -rate * dt, rate * dt);
        dir = Quaternion.Euler(0f, 0f, turn) * dir;
        perp = new Vector2(-dir.y, dir.x);
    }

    /// <summary>Попадания на отрезке пути. true — пуля исчезла или отскочила (позиция уже выставлена).</summary>
    bool Hit(Vector2 from, Vector2 to)
    {
        Vector2 seg = to - from;
        float len = seg.magnitude;
        if (len < 1e-5f) return false;
        Vector2 d = seg / len;
        int n = Physics2D.CircleCast(from, s.radius, d, ContactFilter2D.noFilter, hits, len);
        System.Array.Sort(hits, 0, n, Comparer.Instance);
        for (int i = 0; i < n; i++)
        {
            var col = hits[i].collider;
            if (col == null || col == ignore || hitAlready.Contains(col)) continue;
            if (owner != null && col.transform.IsChildOf(owner)) continue;
            var target = col.GetComponentInParent<IDamageable>();
            if (col.isTrigger && target == null) continue;
            Vector2 point = from + d * hits[i].distance;

            if (target != null)
            {
                hitAlready.Add(col);
                float dmg = Damage;
                bool crit = s.critChance > 0f && Random.value < s.critChance;
                if (crit) dmg *= 3f;
                if (target is Enemy marked) dmg *= ProductAndRoot(marked);
                target.TakeDamage(dmg, d, s.knockback);
                Sparks(point, d);
                if (crit) ProcFx.Crit(point, dmg);
                if (power > 1f) { ProcFx.Power(point, power); power = 1f; } // «бум» — один раз, на первом попадании
                if (target is Enemy enemy)
                {
                    if (s.slow > 0f && enemy.IsAlive) enemy.SetStatus(Element.Ice, s.slow);
                    if (s.chain > 0) Chain(enemy, dmg * 0.5f, s.chain);
                    if (s.burst > 0 && !noBurst && !enemy.IsAlive) Burst(enemy.Center);
                }
                if (s.explodeRadius > 0f) Explosion.Spawn(point, s.explodeRadius, Damage * 0.6f, s.color);
                Split(point, d, col);
                if (pierceLeft-- > 0) continue;
                Die(point, true);
                return true;
            }

            // Стена или предмет без здоровья
            if (s.lemniscate || s.phase) continue; // ∞ и i проходят сквозь стены
            // Сразу после отскока пуля может ещё касаться стены — такое «касание с места» не считается
            if (hits[i].distance <= 0.0001f && age - bouncedAt < 0.1f) continue;
            if (bouncesLeft > 0)
            {
                bouncesLeft--;
                bouncedAt = age;
                Vector2 normal = hits[i].normal;
                if (Vector2.Dot(normal, d) > 0f) normal = -d; // нормаль «изнутри» — отражаем назад
                dir = Vector2.Reflect(dir, normal).normalized;
                perp = new Vector2(-dir.y, dir.x);
                basePos = point + normal * (s.radius * 0.5f + 0.06f);
                transform.position = basePos;
                hitAlready.Clear();
                // После отскока — снова почти полная дальность: иначе пуля гасла сразу за стеной
                traveled = Mathf.Min(traveled, s.range * 0.25f);
                Warning.Flash(point, 0.3f, s.color);
                Sfx.Play("bounce", 0.45f, 1f, 0.15f);
                return true;
            }
            if (s.explodeRadius > 0f) Explosion.Spawn(point, s.explodeRadius, Damage * 0.6f, s.color);
            Die(point, true);
            return true;
        }
        return false;
    }

    /// <summary>λ: разряд перескакивает на ближайших врагов.</summary>
    void Chain(Enemy from, float dmg, int jumps)
    {
        var hitSet = new HashSet<Enemy> { from };
        Vector2 at = from.Center;
        for (int j = 0; j < jumps; j++)
        {
            Enemy next = null;
            float best = 3.2f * 3.2f;
            foreach (var e in Enemy.All)
            {
                if (e == null || !e.IsAlive || hitSet.Contains(e)) continue;
                float sq = (e.Center - at).sqrMagnitude;
                if (sq < best) { best = sq; next = e; }
            }
            if (next == null) return;
            hitSet.Add(next);
            ChainBolt.Spawn(at, next.Center, s.color);
            if (j == 0) Sfx.Play("zap", 0.5f, 1.3f, 0.1f); // λ: треск разряда
            at = next.Center;
            next.TakeDamage(dmg, Vector2.zero, 0f);
        }
    }

    /// <summary>∂: побеждённый враг разлетается пулями во все стороны.</summary>
    void Burst(Vector2 at)
    {
        ProcFx.Burst(at, s.burst);
        float a0 = Random.Range(0f, 360f);
        for (int k = 0; k < s.burst; k++)
        {
            float a = (a0 + k * 360f / s.burst) * Mathf.Deg2Rad;
            var b = Spawn(s, at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), s.splitDepth, damageScale * 0.5f, owner);
            b.noBurst = true;      // без цепной реакции
            b.traveled = s.range * 0.5f;
        }
    }

    /// <summary>÷2 и фрактал: при попадании пуля делится на части, разлетающиеся веером.</summary>
    void Split(Vector2 at, Vector2 d, Collider2D hitCol)
    {
        if (s.splitPieces <= 0 || depth >= s.splitDepth) return;
        Sfx.Play("split", 0.5f, 1f + depth * 0.15f, 0.05f); // ÷2 / фрактал: щелчок, выше с каждым поколением
        float baseAngle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        float fan = 70f;
        for (int i = 0; i < s.splitPieces; i++)
        {
            float t = s.splitPieces == 1 ? 0f : i / (float)(s.splitPieces - 1) - 0.5f;
            float a = (baseAngle + t * fan) * Mathf.Deg2Rad;
            var child = Spawn(s, at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), depth + 1, damageScale * 0.5f, owner, hitCol);
            child.traveled = s.range * 0.45f; // осколки летят недалеко
        }
    }

    void Sparks(Vector2 at, Vector2 d)
    {
        for (int i = 0; i < 3; i++)
            Spark.Spawn(at, Quaternion.Euler(0, 0, Random.Range(-60f, 60f)) * -d * Random.Range(2f, 4f), s.color);
    }

    /// <summary>
    /// √ и Π: множитель урона по этому врагу. √ — сильнее по раненым (ниже половины здоровья);
    /// Π — каждое попадание подряд (с паузой не больше 1.5 с) на 15% сильнее, до +150%.
    /// </summary>
    float ProductAndRoot(Enemy e)
    {
        float m = 1f;
        if (s.executeBonus > 0f && e.MaxHealth > 0f && e.Health < e.MaxHealth * 0.5f) m *= 1f + s.executeBonus;
        if (s.productStep > 0f)
        {
            e.productStacks = Time.time - e.productTime <= 1.5f ? e.productStacks + 1 : 0;
            e.productTime = Time.time;
            m *= 1f + Mathf.Min(e.productStacks * s.productStep, 1.5f);
        }
        return m;
    }

    void Die(Vector2 at, bool impact)
    {
        dead = true;
        if (impact) Spark.Spawn(at, Vector2.zero, Color.white, 0.08f);
        if (trail != null)
        {
            // След догорает сам
            transform.position = at;
            sr.enabled = false;
            Destroy(gameObject, trail.time);
            enabled = false;
            return;
        }
        Destroy(gameObject);
    }

    void OnDestroy() => All.Remove(this);

    class Comparer : IComparer<RaycastHit2D>
    {
        public static readonly Comparer Instance = new Comparer();
        public int Compare(RaycastHit2D a, RaycastHit2D b) => a.distance.CompareTo(b.distance);
    }
}

/// <summary>Короткоживущая искра-квадратик.</summary>
public class Spark : MonoBehaviour
{
    Vector2 vel;
    float life, age;
    SpriteRenderer sr;
    Color color;

    public static void Spawn(Vector2 at, Vector2 velocity, Color color, float life = 0.25f)
    {
        var go = new GameObject("Spark");
        go.transform.position = at;
        var s = go.AddComponent<Spark>();
        s.vel = velocity;
        s.life = life;
        s.color = color;
        s.sr = go.AddComponent<SpriteRenderer>();
        s.sr.sprite = ShapeArt.Dot();
        s.sr.color = color;
        s.sr.sortingOrder = MathBullet.SortingOrder + 1;
        if (RunArt.I != null && RunArt.I.spriteMaterial != null) s.sr.sharedMaterial = RunArt.I.spriteMaterial;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }
        transform.position += (Vector3)(vel * Time.deltaTime);
        vel *= 1f - Time.deltaTime * 6f;
        sr.color = new Color(color.r, color.g, color.b, 1f - age / life);
    }
}

/// <summary>Σ: вспышка-кольцо, ранит всех врагов в радиусе.</summary>
public class Explosion : MonoBehaviour
{
    float radius, age;
    SpriteRenderer sr;
    Color color;
    const float Life = 0.25f;
    static float lastSound;

    public static void Spawn(Vector2 at, float radius, float damage, Color color)
    {
        foreach (var e in Enemy.All.ToArray())
            if (e != null && e.IsAlive && (e.Center - at).sqrMagnitude <= radius * radius)
                e.TakeDamage(damage, e.Center - at, 2f);
        var go = new GameObject("Explosion");
        go.transform.position = at;
        var x = go.AddComponent<Explosion>();
        x.radius = radius;
        x.color = color;
        x.sr = go.AddComponent<SpriteRenderer>();
        x.sr.sprite = ShapeArt.Ring(Mathf.RoundToInt(radius * 16f), false);
        x.sr.sortingOrder = MathBullet.SortingOrder + 1;
        if (RunArt.I != null && RunArt.I.spriteMaterial != null) x.sr.sharedMaterial = RunArt.I.spriteMaterial;
        if (Time.time - lastSound > 0.08f) { lastSound = Time.time; Sfx.Play("explosion", 0.35f, 1.4f, 0.1f); }
    }

    void Update()
    {
        age += Time.deltaTime;
        float k = age / Life;
        if (k >= 1f) { Destroy(gameObject); return; }
        float scale = Mathf.Lerp(0.4f, 1f, Mathf.Sqrt(k));
        transform.localScale = new Vector3(scale, scale, 1f);
        sr.color = new Color(color.r, color.g, color.b, 1f - k);
    }
}

/// <summary>∫: полупрозрачный квадрат под траекторией, жжёт врагов, пока не погаснет.</summary>
public class IntegralZone : MonoBehaviour
{
    const float Life = 0.9f, Radius = 0.35f, Tick = 0.2f;
    float dps, age, nextTick;
    SpriteRenderer sr;
    Color color;

    public static void Spawn(Vector2 at, float dps, Color color)
    {
        var go = new GameObject("IntegralZone");
        go.transform.position = new Vector3(Mathf.Round(at.x * 16f) / 16f, Mathf.Round(at.y * 16f) / 16f, 0f);
        var z = go.AddComponent<IntegralZone>();
        z.dps = dps;
        z.color = color;
        z.sr = go.AddComponent<SpriteRenderer>();
        z.sr.sprite = ShapeArt.Ring(5, true);
        z.sr.sortingOrder = 2;
        if (RunArt.I != null && RunArt.I.spriteMaterial != null) z.sr.sharedMaterial = RunArt.I.spriteMaterial;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= Life) { Destroy(gameObject); return; }
        sr.color = new Color(color.r, color.g, color.b, 0.35f * (1f - age / Life));
        if (age < nextTick) return;
        nextTick = age + Tick;
        Vector2 p = transform.position;
        foreach (var e in Enemy.All.ToArray())
            if (e != null && e.IsAlive && (e.Center - p).sqrMagnitude <= (Radius + e.Definition.bodyRadius) * (Radius + e.Definition.bodyRadius))
                e.TakeDamage(dps * Tick, Vector2.zero, 0f);
    }
}

/// <summary>
/// e^iπ + 1 = 0: пять констант тождества (e, i, π, 1, 0) кружат вокруг квадрата.
/// Орбита «дышит» (то ближе, то дальше), константы ранят врагов при касании, гасят вражеские пули
/// и по очереди стреляют твоими пулями — со всеми улучшениями — в ближайшего врага.
/// </summary>
public class Orbiter : MonoBehaviour
{
    static readonly string[] Constants = { "e", "i", "π", "1", "0" };
    const float Speed = 2.6f, MinRadius = 1.1f, MaxRadius = 2.3f, BreathPeriod = 3.2f;
    const float FireEvery = 1.5f, HitCooldown = 0.3f, BlockRadius = 0.32f;

    Gun gun;
    SpriteRenderer sr;
    TextMesh glyph;
    int index;
    float fireTimer;
    readonly Dictionary<Enemy, float> cooldowns = new Dictionary<Enemy, float>();

    public static Orbiter Create(Gun gun, int index)
    {
        var go = new GameObject("Orbiter " + Constants[index % Constants.Length]);
        var o = go.AddComponent<Orbiter>();
        o.gun = gun;
        o.index = index;
        o.fireTimer = FireEvery * (index + 1) / Constants.Length; // стреляют по очереди
        o.sr = go.AddComponent<SpriteRenderer>();
        o.sr.sprite = ShapeArt.Ring(5, true);
        o.sr.sortingOrder = MathBullet.SortingOrder;
        if (RunArt.I != null && RunArt.I.spriteMaterial != null) o.sr.sharedMaterial = RunArt.I.spriteMaterial;

        // Сама константа — пиксельной буквой поверх светящегося кружка
        var t = new GameObject("Glyph");
        t.transform.SetParent(go.transform, false);
        o.glyph = t.AddComponent<TextMesh>();
        var font = PixelFont.Font;
        o.glyph.font = font;
        o.glyph.text = Constants[index % Constants.Length];
        o.glyph.fontSize = PixelFont.Size;
        o.glyph.characterSize = 10f / 16f;
        o.glyph.anchor = TextAnchor.MiddleCenter;
        o.glyph.color = ShapeArt.Ink;
        var mr = t.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;
        mr.sortingOrder = MathBullet.SortingOrder + 1;
        return o;
    }

    public void Place(int i, int count)
    {
        if (gun == null) { Destroy(gameObject); return; }
        float breath = (Mathf.Sin(Time.time * Mathf.PI * 2f / BreathPeriod) + 1f) * 0.5f;
        float radius = Mathf.Lerp(MinRadius, MaxRadius, breath);
        float a = Time.time * Speed + i * Mathf.PI * 2f / count;
        Vector2 p = gun.Muzzle + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
        transform.position = new Vector3(Mathf.Round(p.x * 16f) / 16f, Mathf.Round(p.y * 16f) / 16f, 0f);
        sr.color = Rarities.Display(Rarity.Mythic, Time.time + i * 0.2f);

        var stats = Loadout.Stats;
        // Касание: полный урон пули
        foreach (var e in Enemy.All.ToArray()) // враг может умереть от удара и выйти из списка
        {
            if (e == null || !e.IsAlive) continue;
            float r = 0.3f + e.Definition.bodyRadius;
            if ((e.Center - p).sqrMagnitude > r * r) continue;
            cooldowns.TryGetValue(e, out float next);
            if (Time.time < next) continue;
            cooldowns[e] = Time.time + HitCooldown;
            e.TakeDamage(stats.damage, e.Center - gun.Muzzle, 2.5f);
            Spark.Spawn(p, (e.Center - p).normalized * 3f, sr.color, 0.2f);
        }

        // Щит: вражеские пули гаснут о константы
        var bullets = EnemyBullet.All;
        for (int k = bullets.Count - 1; k >= 0; k--)
        {
            var b = bullets[k];
            if (b == null || ((Vector2)b.transform.position - p).sqrMagnitude > BlockRadius * BlockRadius) continue;
            Spark.Spawn(b.transform.position, Vector2.zero, Color.white, 0.12f);
            Destroy(b.gameObject);
        }

        // Залп: своей пулей со всеми улучшениями в ближайшего врага
        fireTimer -= Time.deltaTime;
        if (fireTimer > 0f || GameMenus.Blocking) return;
        fireTimer = FireEvery;
        Enemy target = null;
        float best = 9f * 9f;
        foreach (var e in Enemy.All)
        {
            if (e == null || !e.IsAlive) continue;
            float sq = (e.Center - p).sqrMagnitude;
            if (sq < best) { best = sq; target = e; }
        }
        if (target == null) return;
        MathBullet.Spawn(stats, p, (target.Center - p).normalized, 0, 0.7f, gun.transform);
    }
}

/// <summary>λ: короткая ломаная молния между врагами.</summary>
public class ChainBolt : MonoBehaviour
{
    LineRenderer line;
    float age;
    const float Life = 0.15f;
    static Material mat;

    public static void Spawn(Vector2 from, Vector2 to, Color color)
    {
        var go = new GameObject("ChainBolt");
        var b = go.AddComponent<ChainBolt>();
        b.line = go.AddComponent<LineRenderer>();
        if (mat == null) mat = RunArt.I != null && RunArt.I.spriteMaterial != null ? RunArt.I.spriteMaterial : new Material(Shader.Find("Sprites/Default"));
        b.line.sharedMaterial = mat;
        b.line.widthMultiplier = 1f / 16f;
        b.line.sortingOrder = MathBullet.SortingOrder + 1;
        b.line.positionCount = 5;
        Vector2 d = to - from, n = new Vector2(-d.y, d.x).normalized;
        for (int i = 0; i < 5; i++)
        {
            float t = i / 4f;
            float jitter = i == 0 || i == 4 ? 0f : Random.Range(-0.18f, 0.18f);
            b.line.SetPosition(i, from + d * t + n * jitter);
        }
        b.line.startColor = b.line.endColor = Color.Lerp(color, Color.white, 0.5f);
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= Life) { Destroy(gameObject); return; }
        var c = line.startColor;
        c.a = 1f - age / Life;
        line.startColor = line.endColor = c;
    }
}

/// <summary>
/// Понятные срабатывания улучшений: свой цвет, вспышка, подпись над целью и звук.
///   n! — крит: золотая звезда искр, «CRIT 48», звонкий «дзынь»;
///   mod 3 — усиленный выстрел: оранжевое кольцо, «×2.1», глухой «бум»;
///   ∂ — разрыв: кольцо искр и хлопок.
/// Подписей не больше нескольких в секунду, чтобы не было каши.
/// </summary>
public static class ProcFx
{
    public static readonly Color CritColor = new Color(1f, 0.86f, 0.3f);
    public static readonly Color PowerColor = new Color(1f, 0.55f, 0.2f);
    static float lastText;

    static bool TextAllowed()
    {
        if (Time.time - lastText < 0.12f) return false;
        lastText = Time.time;
        return true;
    }

    public static void Crit(Vector2 at, float damage)
    {
        for (int k = 0; k < 8; k++)
        {
            float a = k * Mathf.PI / 4f;
            Spark.Spawn(at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (k % 2 == 0 ? 5f : 3f), CritColor, 0.35f);
        }
        if (TextAllowed()) FloatingText.Show("CRIT " + Mathf.RoundToInt(damage), at + Vector2.up * 0.4f, CritColor);
        Sfx.Play("crit", 0.8f, 1f, 0.05f);
        Feedback.Impact(Feedback.Tier.Small);
    }

    public static void Power(Vector2 at, float mult)
    {
        Warning.Flash(at, 0.55f, PowerColor);
        for (int k = 0; k < 6; k++) Spark.Spawn(at, Random.insideUnitCircle.normalized * 4f, PowerColor, 0.3f);
        if (TextAllowed()) FloatingText.Show("×" + mult.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture), at + Vector2.up * 0.4f, PowerColor);
        Sfx.Play("power_hit", 0.85f, 1f, 0.05f);
        Feedback.Impact(Feedback.Tier.Small);
    }

    public static void Burst(Vector2 at, int pieces)
    {
        Warning.Flash(at, 0.4f, new Color(0.75f, 0.5f, 1f));
        Sfx.Play("burst", 0.7f, 1f, 0.08f);
    }
}
