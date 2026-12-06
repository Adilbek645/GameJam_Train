using System.Collections;
using UnityEngine;

/// <summary>
/// Уникальные приёмы боссов — задач тысячелетия. Работают поверх обычных атак босса (веер, кольцо, спираль, рывок):
/// каждые несколько секунд босс объявляет и проводит свой приём, во второй фазе — чаще и плотнее.
/// Сложность — за счёт узоров, предупреждений и движения, без лишнего здоровья и урона.
/// </summary>
[RequireComponent(typeof(Enemy))]
public class BossBrain : MonoBehaviour
{
    Enemy boss;
    EnemyDefinition def;
    Material mat;
    Rect arena;
    int skillIndex;
    string id;

    bool P2 => boss.InPhaseTwo;
    static PlayerHealth Player => PlayerHealth.Instance;
    static bool PlayerAlive => Player != null && !Player.IsDead;

    IEnumerator Start()
    {
        boss = GetComponent<Enemy>();
        def = boss.Definition;
        id = def.name.Substring("boss_".Length);
        mat = RunArt.I != null ? RunArt.I.spriteMaterial : null;
        var spawner = FindAnyObjectByType<WaveSpawner>();
        arena = spawner != null ? spawner.spawnArea : Enemy.FlyBounds;

        yield return new WaitUntil(() => boss == null || boss.IsFree);
        yield return new WaitForSeconds(2.5f);
        while (boss != null && boss.IsAlive)
        {
            yield return new WaitForSeconds(P2 ? 3.6f : 5.5f);
            yield return new WaitUntil(() => boss == null || !boss.IsAlive || (boss.IsFree && PlayerAlive));
            if (boss == null || !boss.IsAlive) yield break;
            boss.HoldAttacks(3.5f);
            yield return StartCoroutine(Skill(skillIndex++ % 2));
        }
    }

    IEnumerator Skill(int which)
    {
        if (!PlayerAlive) return Idle();
        switch (id)
        {
            case "pnp": return which == 0 ? Nondeterminism() : Verify();
            case "riemann": return which == 0 ? CriticalLine() : NontrivialZeros();
            case "navier": return which == 0 ? Vortex() : Turbulence();
            case "yangmills": return which == 0 ? MassGap() : Glueballs();
            case "hodge": return which == 0 ? AlgebraicCycles() : Projection();
            default: return which == 0 ? RationalPoints() : GroupLaw();
        }
    }

    // ================= P vs NP =================
    /// <summary>NP: «угадывает» — вокруг игрока вспыхивают метки (одна — туда, где он будет), потом взрываются кольцами.</summary>
    IEnumerator Nondeterminism()
    {
        Say("Nondeterministic guess!");
        int marks = P2 ? 9 : 6;
        Vector2 predicted = Predict(0.9f);
        for (int i = 0; i < marks; i++)
        {
            Vector2 at = i == 0 ? predicted : Clamp(predicted + Random.insideUnitCircle * 3.6f);
            for (int k = 0; k < 6; k++)
            {
                float a = (k * 60f + i * 17f) * Mathf.Deg2Rad;
                Shot(at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 3.2f).Delay(0.9f + i * 0.05f).PassWalls().Life(5f);
            }
            yield return new WaitForSeconds(0.04f);
        }
        yield return new WaitForSeconds(1.2f);
    }

    /// <summary>P: проверка за полиномиальное время — мгновенно оказывается по другую сторону игрока и бьёт на упреждение.</summary>
    IEnumerator Verify()
    {
        Say("Polynomial verification!");
        Vector2 p = Player.HitCenter;
        Vector2 away = (p - boss.Center).normalized;
        Vector2 target = Clamp(p + away * 4f);
        yield return Blink(target);
        int volleys = P2 ? 5 : 3;
        for (int v = 0; v < volleys; v++)
        {
            Vector2 aim = (Predict((Player.HitCenter - boss.Center).magnitude / 7f) - boss.Center).normalized;
            Fan(boss.Center, aim, 3, 10f, 7f);
            yield return new WaitForSeconds(0.28f);
        }
    }

    // ================= Гипотеза Римана =================
    /// <summary>Критическая прямая: стена пуль во всю высоту вагона идёт на игрока, проход — только в «нуле».</summary>
    IEnumerator CriticalLine()
    {
        Say("Critical line Re(s) = 1/2");
        int walls = P2 ? 2 : 1;
        for (int w = 0; w < walls; w++)
        {
            float x = boss.Center.x;
            float dir = Mathf.Sign(Player.HitCenter.x - x);
            if (dir == 0f) dir = 1f;
            float gap = Random.Range(arena.yMin + 0.8f, arena.yMax - 0.4f);
            for (float y = arena.yMin - 0.4f; y <= arena.yMax + 0.8f; y += 0.42f)
            {
                if (Mathf.Abs(y - gap) < 0.7f) continue;
                Shot(new Vector2(x, y), new Vector2(dir, 0f), 3.3f).Delay(0.6f).PassWalls().Life(12f);
            }
            yield return new WaitForSeconds(1.4f);
        }
        yield return new WaitForSeconds(0.6f);
    }

    /// <summary>Нетривиальные нули: пули выстраиваются на вертикали над и под боссом и по очереди летят в игрока.</summary>
    IEnumerator NontrivialZeros()
    {
        Say("Nontrivial zeros!");
        int n = P2 ? 18 : 12;
        Vector2 c = boss.Center;
        for (int i = 0; i < n; i++)
        {
            float off = (i - (n - 1) * 0.5f) * 0.45f;
            Vector2 at = new Vector2(c.x, c.y + off);
            Vector2 aim = (Player.HitCenter - at).normalized;
            Shot(at, aim, 6f).Delay(0.5f + i * 0.06f).PassWalls().Life(6f);
        }
        yield return new WaitForSeconds(1.6f);
    }

    // ================= Навье — Стокс =================
    /// <summary>Вихрь: затягивает игрока к центру и выпускает закрученные пули.</summary>
    IEnumerator Vortex()
    {
        Say("Vortex!");
        Vector2 a = Clamp(Player.HitCenter + Random.insideUnitCircle * 1.5f);
        Vector2? b = P2 ? Clamp(new Vector2(2f * boss.Center.x - a.x, a.y)) : (Vector2?)null;
        Warning.Spawn(a, 1.3f, 0.7f);
        if (b.HasValue) Warning.Spawn(b.Value, 1.3f, 0.7f);
        yield return new WaitForSeconds(0.7f);

        var prb = Player != null ? Player.GetComponent<Rigidbody2D>() : null;
        float t = 0f, emit = 0f, spin = 0f;
        while (t < 2.6f && boss != null && boss.IsAlive)
        {
            yield return new WaitForFixedUpdate();
            float dt = Time.fixedDeltaTime;
            t += dt; emit -= dt; spin += dt * 220f;
            if (prb != null && PlayerAlive)
            {
                // Течение тянет к ближайшему вихрю
                Vector2 c = b.HasValue && (b.Value - prb.position).sqrMagnitude < (a - prb.position).sqrMagnitude ? b.Value : a;
                Vector2 pull = c - prb.position;
                if (pull.sqrMagnitude > 0.04f) prb.position += pull.normalized * 1.5f * dt;
            }
            if (emit <= 0f)
            {
                emit = 0.13f;
                foreach (var c in b.HasValue ? new[] { a, b.Value } : new[] { a })
                    for (int k = 0; k < 2; k++)
                    {
                        float ang = (spin + k * 180f) * Mathf.Deg2Rad;
                        Shot(c, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)), 2.6f).Curve(110f).PassWalls().Life(4f);
                    }
            }
        }
    }

    /// <summary>Турбулентность: веера извивающихся пуль.</summary>
    IEnumerator Turbulence()
    {
        Say("Turbulence!");
        int volleys = P2 ? 6 : 4;
        for (int v = 0; v < volleys; v++)
        {
            Vector2 aim = (Player.HitCenter - boss.Center).normalized;
            float baseA = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg + (v % 2 == 0 ? -6f : 6f);
            for (int i = 0; i < 7; i++)
            {
                float a = (baseA + (i - 3) * 13f) * Mathf.Deg2Rad;
                Shot(boss.Center, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 3.8f).Wave(0.45f, 9f + i);
            }
            yield return new WaitForSeconds(0.35f);
        }
    }

    // ================= Янг — Миллс =================
    /// <summary>Щель масс: кольцо пуль вокруг игрока сжимается; выход — в узкой щели (во второй фазе щель ползёт).</summary>
    IEnumerator MassGap()
    {
        Say("Mass gap!");
        int rings = P2 ? 2 : 1;
        for (int r = 0; r < rings; r++)
        {
            Vector2 c = Player.HitCenter;
            const int n = 30;
            int gap = Random.Range(0, n);
            for (int i = 0; i < n; i++)
            {
                int d = Mathf.Abs(i - gap);
                if (Mathf.Min(d, n - d) <= 2) continue;
                float a = i * Mathf.PI * 2f / n;
                Vector2 radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Shot(c + radial * 4.8f, -radial, 2.4f).Delay(0.8f).Curve(P2 ? 32f : 0f).PassWalls().Life(4.2f);
            }
            yield return new WaitForSeconds(1.5f);
        }
    }

    /// <summary>Глюболы: неподвижные сгустки вокруг игрока отнимают место для манёвра.</summary>
    IEnumerator Glueballs()
    {
        Say("Glueballs!");
        int n = P2 ? 16 : 11;
        Vector2 c = Player.HitCenter;
        for (int i = 0; i < n; i++)
        {
            Vector2 at = Clamp(c + Random.insideUnitCircle.normalized * Random.Range(1.8f, 5f));
            Shot(at, Vector2.right, 0f).Delay(0.7f).PassWalls().Life(5.5f);
        }
        yield return new WaitForSeconds(0.9f);
        // Пока сгустки висят — прицельные очереди
        for (int v = 0; v < 3; v++)
        {
            Fan(boss.Center, (Player.HitCenter - boss.Center).normalized, 3, 14f, 6f);
            yield return new WaitForSeconds(0.35f);
        }
    }

    // ================= Гипотеза Ходжа =================
    /// <summary>Алгебраические циклы: кольца пуль кружат вокруг босса и срываются по касательной.</summary>
    IEnumerator AlgebraicCycles()
    {
        Say("Algebraic cycles!");
        int rings = P2 ? 4 : 3;
        for (int r = 0; r < rings; r++)
        {
            int n = 10 + r * 2;
            float speed = (r % 2 == 0 ? 1f : -1f) * 100f;
            for (int i = 0; i < n; i++)
                Shot(boss.Center, Vector2.right, 3.4f).Orbit(transform, Vector2.up * def.bodyCenterHeight, 1.3f + 0.75f * r, i * 360f / n, speed, 1.4f + 0.35f * r).PassWalls().Life(9f);
        }
        yield return new WaitForSeconds(2.6f);
    }

    /// <summary>Проекция: вращающийся крест из потоков пуль.</summary>
    IEnumerator Projection()
    {
        Say("Projection!");
        int arms = P2 ? 6 : 4;
        float t = 0f, baseA = Random.Range(0f, 360f), spin = Random.value < 0.5f ? 55f : -55f;
        while (t < 2.4f && boss != null && boss.IsAlive)
        {
            for (int k = 0; k < arms; k++)
            {
                float a = (baseA + spin * t + k * 360f / arms) * Mathf.Deg2Rad;
                Shot(boss.Center, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 4.6f);
            }
            yield return new WaitForSeconds(0.1f);
            t += 0.1f;
        }
    }

    // ================= Бёрч — Свиннертон-Дайер =================
    /// <summary>Рациональные точки: серия прыжков по вагону, на каждой точке — кольцо «лепестков».</summary>
    IEnumerator RationalPoints()
    {
        Say("Rational points!");
        int jumps = P2 ? 4 : 3;
        for (int j = 0; j < jumps; j++)
        {
            Vector2 target = boss.Center;
            for (int tries = 0; tries < 12; tries++)
            {
                target = new Vector2(Random.Range(arena.xMin + 1f, arena.xMax - 1f), Random.Range(arena.yMin + 0.6f, arena.yMax - 0.3f));
                if ((target - Player.HitCenter).sqrMagnitude > 3.5f * 3.5f) break;
            }
            yield return Blink(target);
            int n = P2 ? 14 : 10;
            for (int i = 0; i < n; i++)
            {
                float a = (i * 360f / n) * Mathf.Deg2Rad;
                Shot(boss.Center, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 3.5f).Curve(i % 2 == 0 ? 28f : -28f);
            }
            yield return new WaitForSeconds(0.45f);
        }
    }

    /// <summary>Групповой закон: пары пуль летят дугами навстречу друг другу и пересекаются у игрока.</summary>
    IEnumerator GroupLaw()
    {
        Say("Group law!");
        int volleys = P2 ? 4 : 3;
        for (int v = 0; v < volleys; v++)
        {
            Vector2 aim = (Player.HitCenter - boss.Center).normalized;
            float baseA = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
            for (int i = -2; i <= 2; i++)
            {
                float spread = 18f + Mathf.Abs(i) * 14f;
                foreach (int side in new[] { -1, 1 })
                {
                    float a = (baseA + side * spread) * Mathf.Deg2Rad;
                    Shot(boss.Center, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), 4.2f).Curve(-side * (40f + Mathf.Abs(i) * 12f)).Life(5f);
                }
            }
            yield return new WaitForSeconds(0.5f);
        }
    }

    // ================= Общее =================
    static IEnumerator Idle() { yield break; }

    EnemyBullet Shot(Vector2 at, Vector2 dir, float speed) => EnemyBullet.Spawn(def, at, dir, mat).Speed(speed);

    void Fan(Vector2 at, Vector2 aim, int count, float spread, float speed)
    {
        float baseA = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            float a = (baseA + (i - (count - 1) * 0.5f) * spread) * Mathf.Deg2Rad;
            Shot(at, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), speed);
        }
    }

    /// <summary>Где будет игрок через t секунд (по его скорости).</summary>
    Vector2 Predict(float t)
    {
        if (!PlayerAlive) return boss.Center;
        var rb = Player.GetComponent<Rigidbody2D>();
        Vector2 v = rb != null ? rb.linearVelocity : Vector2.zero;
        return Clamp(Player.HitCenter + v * t);
    }

    Vector2 Clamp(Vector2 p) => new Vector2(Mathf.Clamp(p.x, arena.xMin, arena.xMax), Mathf.Clamp(p.y, arena.yMin, arena.yMax + 0.5f));

    /// <summary>Телепорт с предупреждением: метка на месте прибытия, вспышка, перенос.</summary>
    IEnumerator Blink(Vector2 centerTarget)
    {
        Warning.Spawn(centerTarget, 0.8f, 0.4f);
        for (int i = 0; i < 6; i++) Spark.Spawn(boss.Center, Random.insideUnitCircle * 3f, Color.white, 0.3f);
        yield return new WaitForSeconds(0.4f);
        if (boss == null || !boss.IsAlive) yield break;
        boss.Teleport(centerTarget - Vector2.up * def.bodyCenterHeight);
        Sfx.Play("whistle", 0.35f, 2f, 0.05f);
        for (int i = 0; i < 8; i++) Spark.Spawn(boss.Center, Random.insideUnitCircle * 4f, Color.white, 0.35f);
    }

    void Say(string text)
    {
        FloatingText.Show(text, boss.Center + Vector2.up * 0.8f, new Color(1f, 0.55f, 0.45f));
        Sfx.Play("enemy_windup", 0.9f, 0.7f, 0f);
    }
}

/// <summary>Мигающая метка опасности на полу (куда ударит приём).</summary>
public class Warning : MonoBehaviour
{
    float life, age;
    SpriteRenderer sr;

    public static void Spawn(Vector2 at, float radius, float life)
    {
        var go = new GameObject("Warning");
        go.transform.position = new Vector3(Mathf.Round(at.x * 16f) / 16f, Mathf.Round(at.y * 16f) / 16f, 0f);
        var w = go.AddComponent<Warning>();
        lastSpawned = w;
        w.life = life;
        w.sr = go.AddComponent<SpriteRenderer>();
        w.sr.sprite = ShapeArt.Ring(Mathf.Max(4, Mathf.RoundToInt(radius * 16f)), false);
        w.sr.sortingOrder = 4;
        if (RunArt.I != null && RunArt.I.spriteMaterial != null) w.sr.sharedMaterial = RunArt.I.spriteMaterial;
    }

    Color color = new Color(1f, 0.3f, 0.3f);
    bool flash;

    /// <summary>Короткая вспышка-кольцо своего цвета: расширяется и гаснет (срабатывания улучшений).</summary>
    public static void Flash(Vector2 at, float radius, Color color)
    {
        Spawn(at, radius, 0.22f);
        var w = lastSpawned;
        if (w == null) return;
        w.color = color;
        w.flash = true;
        w.sr.sortingOrder = MathBullet.SortingOrder + 1;
    }

    static Warning lastSpawned;

    void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }
        if (flash)
        {
            float k = age / life;
            float sc = Mathf.Lerp(0.5f, 1.1f, k);
            transform.localScale = new Vector3(sc, sc, 1f);
            sr.color = new Color(color.r, color.g, color.b, 1f - k);
            return;
        }
        bool on = Mathf.FloorToInt(age * 12f) % 2 == 0;
        sr.color = new Color(color.r, color.g, color.b, on ? 0.9f : 0.35f);
    }
}
