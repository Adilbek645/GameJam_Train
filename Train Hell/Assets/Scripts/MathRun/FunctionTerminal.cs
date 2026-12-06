using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Терминалы-функции на стене вагона — «управляй окружением» по-математически.
/// Включаются кнопкой E (геймпад: Y) рядом с терминалом — эффект за игрока.
/// Если в экран попадёт ВРАЖЕСКАЯ пуля — терминал срабатывает ПРОТИВ игрока (красным):
///   волна ранит квадрат, ось замедляет его, а «−x» разворачивает его же пули на него.
/// Зато после такого срабатывания терминал перезаряжается быстро (8 с) — можно ответить тем же.
/// Терминалы стоят на верхней стене, на нижней или прямо на полу.
/// Эффект привязан к терминалу, а не к игроку:
///   y = sin x  — волна через весь вагон (5 с): ранит врагов, которых касается; пули не трогает;
///   x = 0      — вертикальная ось через вагон там, где стоит терминал (4 с): замораживает врагов, пересекающих её;
///   f(x) = −x  — вражеские пули рядом с терминалом (радиус 4.5) разворачиваются и летят обратно пулями квадрата.
/// Перезарядка 25 с (у босса ×1.5). В каждом вагоне — два терминала разных функций.
/// </summary>
public class FunctionTerminal : MonoBehaviour
{
    public enum Kind { Sine, Axis, Negate, Time, Gradient, Limit }

    public static readonly Kind[] AllKinds = { Kind.Sine, Kind.Axis, Kind.Negate, Kind.Time, Kind.Gradient, Kind.Limit };

    const float UseDistance = 1.5f, Cooldown = 25f, BossCooldownMult = 1.5f, NegateRadius = 4.5f, HitRadius = 0.6f, HostileCooldown = 8f;
    public static readonly Color HostileColor = new Color(1f, 0.3f, 0.3f);

    /// <summary>Для кодекса: что делает терминал за игрока и что — если его взломали.</summary>
    public static string YourEffect(Kind k) => k switch
    {
        Kind.Sine => "A wave across the car burns enemies.",
        Kind.Axis => "An axis at the terminal freezes enemies.",
        Kind.Negate => "Enemy bullets near it turn into yours.",
        Kind.Time => "Enemies and their bullets slow down.",
        Kind.Gradient => "A blast hurts and pushes enemies away.",
        _ => "Pulls enemies toward the terminal.",
    };
    public static string HackedEffect(Kind k) => k switch
    {
        Kind.Sine => "The wave burns you instead.",
        Kind.Axis => "The axis slows you down.",
        Kind.Negate => "Your bullets near it turn on you.",
        Kind.Time => "You slow down instead.",
        Kind.Gradient => "The blast hits and pushes you.",
        _ => "Pulls you toward the terminal.",
    };

    Kind kind;
    float cooldown;
    SpriteRenderer screen;
    TextMesh label, hint;
    Rect area;
    Color color;

    public static string Symbol(Kind k) => k switch
    {
        Kind.Sine => "sin", Kind.Axis => "x=0", Kind.Negate => "−x", Kind.Time => "t/2", Kind.Gradient => "∇f", _ => "→0",
    };
    public static string Formula(Kind k) => k switch
    {
        Kind.Sine => "y = sin x", Kind.Axis => "x = 0", Kind.Negate => "f(x) = −x",
        Kind.Time => "t' = t / 2", Kind.Gradient => "F = ∇f", _ => "lim x→0",
    };
    public static Color ColorOf(Kind k) => k switch
    {
        Kind.Sine => new Color(0.45f, 0.9f, 1f), Kind.Axis => new Color(0.55f, 1f, 0.6f), Kind.Negate => new Color(1f, 0.5f, 0.75f),
        Kind.Time => new Color(1f, 0.9f, 0.4f), Kind.Gradient => new Color(1f, 0.6f, 0.3f), _ => new Color(0.75f, 0.55f, 1f),
    };

    // ================= Расстановка =================
    /// <summary>Поставить терминалы в вагон: на верхнюю стену, равномерно по длине вагона.</summary>
    public static void Place(Scene scene)
    {
        var spawner = Object.FindAnyObjectByType<WaveSpawner>();
        var area = spawner != null ? spawner.spawnArea : new Rect(1.5f, 1.5f, 29f, 6.5f);
        var kinds = AllKinds.OrderBy(_ => Random.value).ToList(); // два разных из шести
        const int count = 2;
        var placed = new List<Vector2>();
        for (int i = 0; i < count; i++)
        {
            float x = Mathf.Lerp(area.xMin, area.xMax, (i + 1f) / (count + 1f));
            var pos = Spot(area, x, placed);
            placed.Add(pos);
            var go = new GameObject("Terminal " + Symbol(kinds[i]));
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = pos;
            go.AddComponent<FunctionTerminal>().Init(kinds[i], area);
        }
    }

    /// <summary>Где поставить терминал: на верхнюю стену, на нижнюю или на свободное место пола.</summary>
    static Vector2 Spot(Rect area, float x, List<Vector2> placed)
    {
        float snapX = Mathf.Round(x * 2f) / 2f;
        switch (Random.Range(0, 3))
        {
            case 0: return new Vector2(snapX, area.yMax + 0.45f);   // верхняя стена
            case 1: return new Vector2(snapX, area.yMin - 0.85f);   // нижняя стена
        }
        // Пол: свободно (без мебели), не у входа игрока и не рядом с другим терминалом
        var player = PlayerHealth.Instance;
        for (int tries = 0; tries < 30; tries++)
        {
            var p = new Vector2(Mathf.Round(Random.Range(area.xMin + 1.5f, area.xMax - 1.5f) * 2f) / 2f,
                                Mathf.Round(Random.Range(area.yMin + 0.5f, area.yMax - 1.2f) * 2f) / 2f);
            if (player != null && (p - (Vector2)player.transform.position).sqrMagnitude < 9f) continue;
            bool near = false;
            foreach (var q in placed) if ((p - q).sqrMagnitude < 16f) near = true;
            if (near) continue;
            var col = Physics2D.OverlapBox(p + Vector2.up * 0.55f, new Vector2(1.6f, 1.2f), 0f);
            if (col != null && !col.isTrigger) continue;
            return p;
        }
        return new Vector2(snapX, area.yMax + 0.45f);
    }

    void Init(Kind k, Rect wagonArea)
    {
        kind = k;
        area = wagonArea;
        color = ColorOf(k);
        var mat = RunArt.I != null ? RunArt.I.spriteMaterial : null;

        screen = gameObject.AddComponent<SpriteRenderer>();
        screen.sprite = MonitorSprite();
        screen.sortingOrder = 5;
        if (mat != null) screen.sharedMaterial = mat;

        label = MakeText("Symbol", Symbol(k), new Vector2(0f, 0.5f), 7);
        hint = MakeText("Hint", "[E]  " + Formula(k), new Vector2(0f, 1.25f), 31);
        hint.gameObject.SetActive(false);
    }

    TextMesh MakeText(string name, string text, Vector2 offset, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = offset;
        var t = go.AddComponent<TextMesh>();
        var font = PixelFont.Font;
        t.font = font;
        t.text = text;
        t.fontSize = PixelFont.Size;
        t.characterSize = 10f / 16f;
        t.anchor = TextAnchor.MiddleCenter;
        t.color = color;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;
        mr.sortingOrder = order;
        return t;
    }

    /// <summary>Экран терминала 20×16: тёмный экран в неоновой рамке на ножке (pivot — середина низа).</summary>
    Sprite MonitorSprite()
    {
        const int W = 22, H = 18;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var px = new Color32[W * H];
        Color32 ink = ShapeArt.Ink, frame = color, glass = new Color(0.04f, 0.06f, 0.13f), stand = new Color(0.25f, 0.3f, 0.45f);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                Color32 c = new Color32(0, 0, 0, 0);
                if (y <= 2 && x >= 9 && x <= 12) c = stand;                          // ножка
                else if (y >= 3)
                {
                    bool border = x == 0 || x == W - 1 || y == 3 || y == H - 1;
                    bool rim = x == 1 || x == W - 2 || y == 4 || y == H - 2;
                    c = border ? ink : rim ? frame : glass;
                }
                px[y * W + x] = c;
            }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), 16f);
    }

    // ================= Работа =================
    void Update()
    {
        cooldown -= Time.deltaTime;
        bool ready = cooldown <= 0f;
        var p = PlayerHealth.Instance;
        bool near = p != null && !p.IsDead && Vector2.Distance(p.HitCenter, (Vector2)transform.position + Vector2.up * 0.5f) < UseDistance;

        // Готов — экран мигает; на перезарядке — тусклый
        float blink = ready ? (Mathf.Repeat(Time.time * 2f, 1f) < 0.5f ? 1f : 0.7f) : 0.35f;
        label.color = new Color(color.r, color.g, color.b, blink);
        label.text = ready ? Symbol(kind) : Mathf.CeilToInt(cooldown).ToString();
        hint.gameObject.SetActive(near && ready);

        if (near && ready && !GameMenus.InputBlocked && UsePressed()) { Activate(false); return; }

        // Вражеская пуля попала в экран — терминал срабатывает (пулю экран поглощает)
        Vector2 screenCenter = (Vector2)transform.position + Vector2.up * 0.6f;
        var bullets = EnemyBullet.All;
        for (int i = bullets.Count - 1; i >= 0; i--)
        {
            var b = bullets[i];
            if (b == null || ((Vector2)b.transform.position - screenCenter).sqrMagnitude > HitRadius * HitRadius) continue;
            Spark.Spawn(b.transform.position, Vector2.zero, color, 0.2f);
            Destroy(b.gameObject);
            if (ready) { Activate(true); return; }
        }
    }

    static bool UsePressed()
    {
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        return (kb != null && kb.eKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame);
    }

    /// <summary>byEnemy — включила вражеская пуля: эффект против игрока, зато перезарядка короткая.</summary>
    void Activate(bool byEnemy)
    {
        cooldown = byEnemy ? HostileCooldown : Cooldown * (RunState.Started && RunState.IsBossCar ? BossCooldownMult : 1f);
        Color c = byEnemy ? HostileColor : color;
        FloatingText.Show(byEnemy ? Formula(kind) + "  HACKED!" : Formula(kind), (Vector2)transform.position + Vector2.up * 1.6f, c);
        Sfx.Play(byEnemy ? "enemy_windup" : "chest_open", 0.8f, byEnemy ? 0.6f : 1.4f, 0f);
        CameraFollow.Shake(byEnemy ? 0.1f : 0.06f, 0.15f);
        switch (kind)
        {
            case Kind.Sine: SineBarrier.Spawn(area, c, byEnemy); break;
            case Kind.Axis: AxisLine.Spawn(transform.position.x, area, c, byEnemy); break;
            case Kind.Negate: if (byEnemy) NegateHostile(transform.position); else Negate(transform.position); break;
            case Kind.Time: TimeField.Spawn(area, c, byEnemy); break;
            case Kind.Gradient: GradientBlast(transform.position + Vector3.up * 0.6f, c, byEnemy); break;
            default: LimitPull.Spawn(transform.position + Vector3.up * 0.6f, c, byEnemy); break;
        }
    }

    const float BlastRadius = 4.5f;

    /// <summary>∇f: мгновенный взрыв у терминала — ранит и отбрасывает врагов (взломан — игрока).</summary>
    static void GradientBlast(Vector2 at, Color c, bool hostile)
    {
        Warning.Flash(at, BlastRadius, c);
        Warning.Flash(at, BlastRadius * 0.6f, c);
        Sfx.Play("explosion", 0.7f, 0.8f, 0.05f);
        if (hostile)
        {
            var p = PlayerHealth.Instance;
            if (p != null && !p.IsDead && (p.HitCenter - at).sqrMagnitude <= BlastRadius * BlastRadius)
                p.TakeHit(1, p.HitCenter - at, 12f);
            return;
        }
        float dmg = Loadout.Stats.damage * 1.5f;
        foreach (var e in Enemy.All.ToArray())
            if (e != null && e.IsAlive && (e.Center - at).sqrMagnitude <= BlastRadius * BlastRadius)
                e.TakeDamage(dmg, e.Center - at, 9f);
    }

    // Пуля, которой враждебный терминал стреляет пулями квадрата обратно
    static EnemyDefinition hostileBullet;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => hostileBullet = null;

    /// <summary>Враждебный f(x) = −x: пули квадрата рядом с терминалом разворачиваются и летят в него самого.</summary>
    static void NegateHostile(Vector2 at)
    {
        if (hostileBullet == null)
        {
            hostileBullet = ScriptableObject.CreateInstance<EnemyDefinition>();
            hostileBullet.name = "terminal_bullet";
            hostileBullet.bulletSprite = ShapeArt.EnemyBullet(HostileColor, false);
            hostileBullet.bulletSpeed = 6f;
            hostileBullet.bulletRadius = 0.15f;
            hostileBullet.bulletDamage = 1;
        }
        var mat = RunArt.I != null ? RunArt.I.spriteMaterial : null;
        foreach (var b in MathBullet.All.ToArray())
        {
            if (b == null || ((Vector2)b.transform.position - at).sqrMagnitude > NegateRadius * NegateRadius) continue;
            Spark.Spawn(b.transform.position, Vector2.zero, HostileColor, 0.15f);
            EnemyBullet.Spawn(hostileBullet, b.transform.position, -b.Direction, mat);
            Object.Destroy(b.gameObject);
        }
        Warning.Spawn(at, NegateRadius, 0.35f);
    }

    /// <summary>f(x) = −x: вражеские пули рядом с терминалом разворачиваются и летят обратно пулями квадрата.</summary>
    static void Negate(Vector2 at)
    {
        var p = PlayerHealth.Instance;
        if (p == null) return;
        var stats = Loadout.Stats;
        var list = EnemyBullet.All.ToArray();
        int turned = 0;
        foreach (var b in list)
        {
            if (b == null || ((Vector2)b.transform.position - at).sqrMagnitude > NegateRadius * NegateRadius) continue;
            turned++;
            Vector2 v = b.Velocity;
            Vector2 dir = v.sqrMagnitude > 0.01f ? -v.normalized : ((Vector2)b.transform.position - at).normalized;
            Spark.Spawn(b.transform.position, Vector2.zero, new Color(1f, 0.5f, 0.75f), 0.15f);
            MathBullet.Spawn(stats, b.transform.position, dir, stats.splitDepth, 0.4f, p.transform);
            Object.Destroy(b.gameObject);
        }
        Warning.Spawn(at, NegateRadius, 0.35f);
        if (turned > 0) Feedback.Impact(Feedback.Tier.Medium);
    }
}

/// <summary>y = sin x: волна через весь вагон. Ранит врагов, которых касается; пули врагов не трогает.</summary>
public class SineBarrier : MonoBehaviour
{
    const float Life = 5f, HostileLife = 3.5f, Amp = 1.4f, K = 1.1f, Thickness = 0.3f;
    Rect area;
    float age, life = Life, playerHitAt;
    bool hostile;
    LineRenderer line;
    readonly Dictionary<Enemy, float> hitAt = new Dictionary<Enemy, float>();

    public static void Spawn(Rect area, Color color, bool hostile = false)
    {
        var go = new GameObject("SineWave");
        var s = go.AddComponent<SineBarrier>();
        s.area = area;
        s.hostile = hostile;
        s.life = hostile ? HostileLife : Life;
        s.line = go.AddComponent<LineRenderer>();
        var mat = RunArt.I != null && RunArt.I.spriteMaterial != null ? RunArt.I.spriteMaterial : new Material(Shader.Find("Sprites/Default"));
        s.line.sharedMaterial = mat;
        s.line.widthMultiplier = 2f / 16f;
        s.line.positionCount = 96;
        s.line.sortingOrder = 19;
        s.line.startColor = s.line.endColor = color;
        s.line.numCapVertices = 0;
    }

    float Y(float x) => area.center.y + Amp * Mathf.Sin(K * x - age * 2.2f);

    void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }
        for (int i = 0; i < line.positionCount; i++)
        {
            float x = Mathf.Lerp(area.xMin - 0.5f, area.xMax + 0.5f, i / (float)(line.positionCount - 1));
            line.SetPosition(i, new Vector3(x, Y(x), 0f));
        }
        var c = line.startColor;
        c.a = age > life - 1f ? (Mathf.FloorToInt(age * 10f) % 2 == 0 ? 0.3f : 1f) : 1f; // мигает перед концом
        line.startColor = line.endColor = c;

        if (hostile)
        {
            // Враждебная волна ранит квадрат
            var p = PlayerHealth.Instance;
            if (p != null && !p.IsDead && Time.time >= playerHitAt
                && Mathf.Abs(p.HitCenter.y - Y(p.HitCenter.x)) <= Thickness + p.hitRadius)
            {
                playerHitAt = Time.time + 0.5f;
                p.TakeHit(1, Vector2.up * Mathf.Sign(p.HitCenter.y - Y(p.HitCenter.x)));
            }
            return;
        }

        // Враги на волне получают урон (пули — нет)
        foreach (var e in Enemy.All.ToArray())
        {
            if (e == null || !e.IsAlive) continue;
            if (Mathf.Abs(e.Center.y - Y(e.Center.x)) > Thickness + e.Definition.bodyRadius) continue;
            if (hitAt.TryGetValue(e, out float next) && Time.time < next) continue;
            hitAt[e] = Time.time + 0.4f;
            e.TakeDamage(Loadout.Stats.damage * 0.7f, Vector2.zero, 0f);
            Spark.Spawn(e.Center, Vector2.up * 2f, line.startColor, 0.25f);
        }
    }
}

/// <summary>x = 0: вертикальная ось через вагон. Враги, которые её пересекают, ненадолго замерзают.</summary>
public class AxisLine : MonoBehaviour
{
    const float Life = 4f, HalfWidth = 0.3f;
    float x, age, playerSlowAt;
    bool hostile;
    Rect area;
    LineRenderer line;
    readonly HashSet<Enemy> frozen = new HashSet<Enemy>();

    public static void Spawn(float x, Rect area, Color color, bool hostile = false)
    {
        var go = new GameObject("AxisLine");
        var a = go.AddComponent<AxisLine>();
        a.hostile = hostile;
        a.x = Mathf.Round(x * 16f) / 16f;
        a.area = area;
        a.line = go.AddComponent<LineRenderer>();
        var mat = RunArt.I != null && RunArt.I.spriteMaterial != null ? RunArt.I.spriteMaterial : new Material(Shader.Find("Sprites/Default"));
        a.line.sharedMaterial = mat;
        a.line.widthMultiplier = 2f / 16f;
        a.line.positionCount = 2;
        a.line.SetPosition(0, new Vector3(a.x, area.yMin - 0.6f, 0f));
        a.line.SetPosition(1, new Vector3(a.x, area.yMax + 0.8f, 0f));
        a.line.sortingOrder = 19;
        a.line.startColor = a.line.endColor = color;
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= Life) { Destroy(gameObject); return; }
        var c = line.startColor;
        c.a = age > Life - 1f ? (Mathf.FloorToInt(age * 10f) % 2 == 0 ? 0.3f : 1f) : 0.85f + 0.15f * Mathf.Sin(age * 12f);
        line.startColor = line.endColor = c;

        if (hostile)
        {
            // Враждебная ось замедляет квадрат, пока он на ней
            var p = PlayerHealth.Instance;
            if (p != null && !p.IsDead && Time.time >= playerSlowAt && Mathf.Abs(p.HitCenter.x - x) <= HalfWidth + p.hitRadius)
            {
                playerSlowAt = Time.time + 0.5f;
                PlayerStatus.ApplyHit(Element.Ice, p.HitCenter);
                for (int k = 0; k < 4; k++) Spark.Spawn(p.HitCenter, Random.insideUnitCircle * 2f, new Color(1f, 0.5f, 0.5f), 0.3f);
            }
            return;
        }

        foreach (var e in Enemy.All)
        {
            if (e == null || !e.IsAlive || frozen.Contains(e)) continue;
            if (Mathf.Abs(e.Center.x - x) > HalfWidth + e.Definition.bodyRadius) continue;
            frozen.Add(e); // каждого — один раз за включение
            e.Stun(1.2f);
            e.SetStatus(Element.Ice, 2f);
            for (int k = 0; k < 4; k++) Spark.Spawn(e.Center, Random.insideUnitCircle * 2f, new Color(0.6f, 0.95f, 1f), 0.3f);
        }
    }
}

/// <summary>
/// t' = t / 2: время в вагоне замедляется — враги и их пули вдвое медленнее (взломан — медленнее игрок).
/// Пока действует, музыка звучит чуть медленнее и ниже — так слышно, что время «другое».
/// </summary>
public class TimeField : MonoBehaviour
{
    const float Life = 4f, HostileLife = 3f, MusicPitch = 0.85f;
    float age, life, tick;
    bool hostile;
    readonly HashSet<EnemyBullet> slowed = new HashSet<EnemyBullet>();

    public static void Spawn(Rect area, Color color, bool hostile)
    {
        var go = new GameObject("TimeField");
        var f = go.AddComponent<TimeField>();
        f.hostile = hostile;
        f.life = hostile ? HostileLife : Life;
        AudioDirector.MusicPitchTarget = MusicPitch;
        Sfx.Play("freeze", 0.6f, 0.7f, 0f);
    }

    void Update()
    {
        age += Time.deltaTime;
        tick -= Time.deltaTime;
        if (age >= life) { End(); return; }
        if (tick > 0f) return;
        tick = 0.3f;
        if (hostile)
        {
            var p = PlayerHealth.Instance;
            if (p != null && !p.IsDead) PlayerStatus.ApplyHit(Element.Ice, p.HitCenter);
            return;
        }
        foreach (var e in Enemy.All)
            if (e != null && e.IsAlive) e.SetStatus(Element.Ice, 0.5f);
        foreach (var b in EnemyBullet.All)
            if (b != null && slowed.Add(b)) b.ScaleSpeed(0.5f);
    }

    void End()
    {
        // Пули, что ещё летят, — снова на прежней скорости
        foreach (var b in slowed) if (b != null) b.ScaleSpeed(2f);
        Destroy(gameObject);
    }

    // Музыка возвращается к обычной скорости и при конце эффекта, и если вагон выгрузился раньше
    void OnDestroy() => AudioDirector.MusicPitchTarget = 1f;
}

/// <summary>lim x→0: терминал тянет к себе врагов (взломан — игрока); видно по сходящимся кольцам.</summary>
public class LimitPull : MonoBehaviour
{
    const float Life = 3f, HostileLife = 2.5f, Radius = 8f, EnemyPull = 2.6f, PlayerPull = 2.2f;
    Vector2 center;
    Color color;
    float age, life, ring;
    bool hostile;

    public static void Spawn(Vector2 at, Color color, bool hostile)
    {
        var f = new GameObject("LimitPull").AddComponent<LimitPull>();
        f.center = at;
        f.color = color;
        f.hostile = hostile;
        f.life = hostile ? HostileLife : Life;
        Sfx.Play("zap", 0.6f, 0.6f, 0f);
    }

    void Update()
    {
        age += Time.deltaTime;
        if (age >= life) { Destroy(gameObject); return; }
        ring -= Time.deltaTime;
        if (ring <= 0f)
        {
            ring = 0.35f;
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f + age;
                Vector2 from = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 3f;
                Spark.Spawn(from, (center - from) * 2.2f, color, 0.45f);
            }
        }
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        if (hostile)
        {
            var p = PlayerHealth.Instance;
            var rb = p != null ? p.GetComponent<Rigidbody2D>() : null;
            if (rb == null || p.IsDead) return;
            Vector2 to = center - rb.position;
            if (to.sqrMagnitude > 0.09f && to.sqrMagnitude < Radius * Radius) rb.position += to.normalized * PlayerPull * dt;
            return;
        }
        foreach (var e in Enemy.All)
        {
            if (e == null || !e.IsAlive) continue;
            Vector2 to = center - e.Center;
            if (to.sqrMagnitude > 0.25f && to.sqrMagnitude < Radius * Radius) e.Nudge(to.normalized * EnemyPull * dt);
        }
    }
}
