using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Враги «цифрового» поезда — геометрические фигуры. Ассеты врагов (поведение, атаки, баланс) не меняются:
/// при появлении враг получает копию своего описания с кадрами фигуры (Skin).
/// Боссы — нерешённые задачи тысячелетия: шесть описаний собираются кодом из известных атак (веер, кольцо, спираль, рывок).
/// </summary>
public static class ShapeBestiary
{
    // ---------- обычные враги: ассет → фигура ----------
    static readonly Dictionary<string, (string name, ShapeSpec spec)> Skins = new Dictionary<string, (string, ShapeSpec)>
    {
        { "rat", ("Point", new ShapeSpec { kind = ShapeKind.Circle, radius = 3, color = new Color(1f, 0.42f, 0.52f) }) },
        { "ice_mite", ("Rhombus", new ShapeSpec { kind = ShapeKind.Polygon, sides = 4, radius = 6, color = new Color(0.5f, 0.85f, 1f) }) },
        { "fire_imp", ("Triangle", new ShapeSpec { kind = ShapeKind.Polygon, sides = 3, radius = 8, color = new Color(1f, 0.58f, 0.28f) }) },
        { "snow_spirit", ("Circle", new ShapeSpec { kind = ShapeKind.Circle, radius = 6, color = new Color(0.45f, 0.95f, 0.92f) }) },
        { "ghost", ("Zero", new ShapeSpec { kind = ShapeKind.Ring, radius = 7, color = new Color(0.82f, 0.72f, 1f) }) },
        { "guard", ("Pentagon", new ShapeSpec { kind = ShapeKind.Polygon, sides = 5, radius = 7, color = new Color(0.45f, 0.6f, 1f) }) },
        { "stoker", ("Star", new ShapeSpec { kind = ShapeKind.Star, sides = 5, radius = 8, color = new Color(1f, 0.86f, 0.32f) }) },
        { "loader", ("Hexagon", new ShapeSpec { kind = ShapeKind.Polygon, sides = 6, radius = 8, rotation = 0f, color = new Color(0.5f, 0.9f, 0.45f) }) },
        { "ice_golem", ("Octagon", new ShapeSpec { kind = ShapeKind.Polygon, sides = 8, radius = 10, rotation = 22.5f, color = new Color(0.72f, 0.5f, 1f) }) },
        { "conductor", ("Dodecagon", new ShapeSpec { kind = ShapeKind.Polygon, sides = 12, radius = 12, color = new Color(1f, 0.4f, 0.3f) }) },
    };

    // ================= Бестиарий кодекса =================
    /// <summary>Запись бестиария: ключ убийства (имя описания врага), имя, что делает, облик, босс ли.</summary>
    public class Entry
    {
        public string key, name, desc;
        public ShapeSpec spec;
        public bool boss;
        Sprite icon;
        public Sprite Icon => icon != null ? icon : icon = ShapeArt.EnemyFrames(spec).walk[0];
    }

    static readonly Dictionary<string, string> Lore = new Dictionary<string, string>
    {
        { "rat", "A lone point is harmless. Points come in sets and lunge." },
        { "ice_mite", "Closes in to strike. Each hit slows you down." },
        { "fire_imp", "Charges point-first. Its hits leave a burning patch." },
        { "snow_spirit", "Floats at a distance and fans shots that slow you." },
        { "ghost", "Drifts around. Its spirals pass through walls: nothing stops zero." },
        { "guard", "Rapid bursts. A hit jams your gun for a moment." },
        { "stoker", "Bursts of burning shots, and a five-point swing up close." },
        { "loader", "Slow shots, and a wide six-sided swing up close." },
        { "ice_golem", "Heavy. Rings of slowing shots and a full 360° slam." },
        { "annulus", "Keeps its distance and fires aimed shots in fours." },
        { "hexagram", "Charges you and fires two offset rings of eight." },
        { "delta", "Tiny and fast. Always comes in swarms." },
        { "heptagon", "Keeps its distance and fans five bullets." },
        { "asterisk", "Dashes straight at you, again and again." },
        { "ellipse", "Flies over cover and drops rings of bullets." },
        { "decagon", "Slow tank that spins spiral bullets." },
        { "boss_pnp", "Nondeterministic guess, then polynomial verification." },
        { "boss_riemann", "Critical line walls and nontrivial zeros." },
        { "boss_navier", "Vortex pulls you in; turbulence shakes the air." },
        { "boss_yangmills", "A closing mass gap ring and glueball mines." },
        { "boss_hodge", "Algebraic cycles orbit, then a spinning projection." },
        { "boss_bsd", "Jumps between rational points; the group law crosses at you." },
    };

    static List<Entry> catalog;

    /// <summary>Все враги и боссы для кодекса: обычные, новые фигуры, задачи тысячелетия.</summary>
    public static List<Entry> Catalog
    {
        get
        {
            if (catalog != null) return catalog;
            catalog = new List<Entry>();
            foreach (var kv in Skins)
                if (kv.Key != "conductor")
                    catalog.Add(new Entry { key = kv.Key, name = kv.Value.name, spec = kv.Value.spec, desc = LoreOf(kv.Key) });
            foreach (var (id, name, spec) in ExtraSpecs)
                catalog.Add(new Entry { key = id, name = name, spec = spec, desc = LoreOf(id) });
            foreach (var p in Problems)
                catalog.Add(new Entry { key = "boss_" + p.id, name = p.title, spec = p.spec, desc = LoreOf("boss_" + p.id), boss = true });
            return catalog;
        }
    }

    static string LoreOf(string key) => Lore.TryGetValue(key, out var d) ? d : "";

    /// <summary>Ключ кодекса «убит хотя бы раз» по имени описания врага.</summary>
    public static string KillKey(string defName) => "kill_" + defName;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void TrackKills()
    {
        Enemy.Killed -= OnKilled;
        Enemy.Killed += OnKilled;
    }

    static void OnKilled(Enemy e)
    {
        if (e != null && e.Definition != null) MetaProgress.Discover(KillKey(e.Definition.name));
    }

    static readonly Dictionary<EnemyDefinition, EnemyDefinition> skinned = new Dictionary<EnemyDefinition, EnemyDefinition>();
    static readonly HashSet<EnemyDefinition> runtime = new HashSet<EnemyDefinition>();

    /// <summary>Описание врага в облике фигуры (копия; исходный ассет не меняется). Уже готовые — как есть.</summary>
    public static EnemyDefinition Skin(EnemyDefinition def)
    {
        if (def == null || runtime.Contains(def)) return def;
        if (skinned.TryGetValue(def, out var done) && done != null) return done;
        if (!Skins.TryGetValue(def.name, out var skin))
            skin = (def.displayName, new ShapeSpec { kind = ShapeKind.Polygon, sides = 7, radius = 7, color = new Color(0.9f, 0.9f, 0.95f) });

        var copy = Object.Instantiate(def);
        copy.name = def.name;
        copy.displayName = skin.name;
        Apply(copy, skin.spec);
        // Атаки босса из ассетов — тоже в цветах фигуры
        if (def.attackRotation != null && def.attackRotation.Length > 0)
        {
            copy.attackRotation = new EnemyDefinition[def.attackRotation.Length];
            for (int i = 0; i < def.attackRotation.Length; i++)
            {
                var a = def.attackRotation[i] != null ? Object.Instantiate(def.attackRotation[i]) : null;
                if (a != null) { a.bulletSprite = copy.bulletSprite; a.attackFrames = copy.attackFrames; a.bulletRotates = false; }
                copy.attackRotation[i] = a;
            }
        }
        skinned[def] = copy;
        runtime.Add(copy);
        return copy;
    }

    static void Apply(EnemyDefinition d, ShapeSpec spec)
    {
        var f = ShapeArt.EnemyFrames(spec);
        d.walkFrames = f.walk;
        d.attackFrames = f.attack;
        d.deathFrames = f.death;
        d.phaseTwoFrames = f.phaseTwo;
        d.bulletSprite = f.bullet;
        d.bulletRotates = false;
        d.bodyRadius = f.bodyRadius;
        d.bodyCenterHeight = f.bodyCenterHeight;
        d.walkFps = Mathf.Max(4f, d.walkFps * 0.75f);
        d.deathFps = 14f;
    }

    // Описания, созданные в игре, живут до конца сеанса (без перезагрузки домена — сбросить вручную)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache()
    {
        skinned.Clear();
        runtime.Clear();
        bosses.Clear();
        extras = null;
        catalog = null;
    }

    // ================= Новые фигуры (без ассетов, только кодом) =================
    static List<EnemyCost> extras;

    /// <summary>Облик новых фигур для кодекса (без создания описаний врагов).</summary>
    static readonly (string id, string name, ShapeSpec spec)[] ExtraSpecs =
    {
        ("delta", "Delta", new ShapeSpec { kind = ShapeKind.Polygon, sides = 3, radius = 4, color = new Color(1f, 0.35f, 0.3f) }),
        ("heptagon", "Heptagon", new ShapeSpec { kind = ShapeKind.Polygon, sides = 7, radius = 8, color = new Color(0.3f, 0.85f, 0.75f) }),
        ("asterisk", "Asterisk", new ShapeSpec { kind = ShapeKind.Star, sides = 8, radius = 7, color = new Color(1f, 0.45f, 0.75f) }),
        ("ellipse", "Ellipse", new ShapeSpec { kind = ShapeKind.Ellipse, radius = 6, aspect = 1.6f, color = new Color(0.75f, 1f, 0.4f) }),
        ("decagon", "Decagon", new ShapeSpec { kind = ShapeKind.Polygon, sides = 10, radius = 11, color = new Color(1f, 0.7f, 0.35f) }),
        ("annulus", "Annulus", AnnulusSpec),
        ("hexagram", "Hexagram", HexagramSpec),
    };

    // Кольцо: кружит на дистанции и бьёт прицельной очередью — заставляет двигаться, а не стоять в углу
    // Свойства, а не поля: статические поля инициализируются по порядку в файле, и ExtraSpecs выше получил бы null
    static ShapeSpec AnnulusSpec => new ShapeSpec { kind = ShapeKind.Ring, radius = 6, color = new Color(0.45f, 0.75f, 1f), accent = new Color(1f, 1f, 1f), innerKind = ShapeKind.Circle, innerSides = 1 };
    // Гексаграмма: шестиконечная звезда, идёт вперёд и бьёт двойным кольцом — проверка на «окна» между пулями
    static ShapeSpec HexagramSpec => new ShapeSpec { kind = ShapeKind.Star, sides = 6, radius = 9, color = new Color(0.85f, 0.5f, 1f), accent = new Color(1f, 0.85f, 0.4f), innerKind = ShapeKind.Polygon, innerSides = 6 };

    /// <summary>Враги, которых нет среди ассетов: добавляются в генерацию по очкам наравне с остальными.</summary>
    public static List<EnemyCost> ExtraEnemies
    {
        get
        {
            if (extras != null) return extras;
            extras = new List<EnemyCost>
            {
                // Дельта: крошечный треугольник, налетает роем
                Cost(New("delta", "Delta", new ShapeSpec { kind = ShapeKind.Polygon, sides = 3, radius = 4, color = new Color(1f, 0.35f, 0.3f) },
                    hp: 6f, move: EnemyMovement.Swarm, speed: 3.8f, attack: EnemyAttack.None, contact: 1), cost: 1, max: 8, home: "boiler,cargo"),
                // Гептагон: держит дистанцию, веер из пяти пуль
                Cost(New("heptagon", "Heptagon", new ShapeSpec { kind = ShapeKind.Polygon, sides = 7, radius = 8, color = new Color(0.3f, 0.85f, 0.75f) },
                    hp: 30f, move: EnemyMovement.KeepDistance, speed: 1.7f, attack: EnemyAttack.Fan, bullets: 5, spread: 50f, bulletSpeed: 4.5f, cooldown: 2.2f), cost: 4, max: 3, home: "cargo,luxury"),
                // Звёздочка-астериск: быстрые рывки
                Cost(New("asterisk", "Asterisk", new ShapeSpec { kind = ShapeKind.Star, sides = 8, radius = 7, color = new Color(1f, 0.45f, 0.75f) },
                    hp: 22f, move: EnemyMovement.Chase, speed: 2.2f, attack: EnemyAttack.Dash, dashSpeed: 11f, cooldown: 1.8f, contact: 1), cost: 3, max: 4, home: "boiler"),
                // Эллипс: летает и бросает кольца
                Cost(New("ellipse", "Ellipse", new ShapeSpec { kind = ShapeKind.Ellipse, radius = 6, aspect = 1.6f, color = new Color(0.75f, 1f, 0.4f) },
                    hp: 26f, move: EnemyMovement.Wander, speed: 1.6f, attack: EnemyAttack.Ring, bullets: 10, bulletSpeed: 3.2f, cooldown: 2.6f, flying: true), cost: 4, max: 3, home: "winter"),
                // Декагон: медленный танк со спиралью
                Cost(New("decagon", "Decagon", new ShapeSpec { kind = ShapeKind.Polygon, sides = 10, radius = 11, color = new Color(1f, 0.7f, 0.35f) },
                    hp: 110f, move: EnemyMovement.Chase, speed: 0.9f, attack: EnemyAttack.Spiral, bullets: 3, volleys: 10, interval: 0.12f, bulletSpeed: 3.2f, rot: 120f, cooldown: 3f, contact: 1), cost: 7, max: 1, from: 4, home: "luxury,winter"),
                // Кольцо: держит дистанцию, очередь из 4 прицельных пуль
                Cost(New("annulus", "Annulus", AnnulusSpec,
                    hp: 24f, move: EnemyMovement.KeepDistance, speed: 2.1f, attack: EnemyAttack.Fan, bullets: 1, volleys: 4, interval: 0.14f, bulletSpeed: 5.5f, cooldown: 2.4f), cost: 3, max: 3, from: 2, home: "winter,luxury"),
                // Гексаграмма: медленно идёт, два кольца по 8 пуль со сдвигом
                Cost(New("hexagram", "Hexagram", HexagramSpec,
                    hp: 60f, move: EnemyMovement.Chase, speed: 1.3f, attack: EnemyAttack.Ring, bullets: 8, volleys: 2, interval: 0.35f, bulletSpeed: 3.4f, rot: 22.5f, cooldown: 3.2f, contact: 1), cost: 5, max: 2, from: 3, home: "cargo,boiler"),
            };
            return extras;
        }
    }

    static EnemyCost Cost(EnemyDefinition d, int cost, int max, string home, int from = 1)
        => new EnemyCost { enemy = d, cost = cost, weight = 1f, maxPerWave = max, home = home, fromWagon = from };

    static EnemyDefinition New(string id, string name, ShapeSpec spec, float hp, EnemyMovement move, float speed, EnemyAttack attack,
                               int bullets = 3, int volleys = 1, float interval = 0.15f, float spread = 40f, float bulletSpeed = 4f, float rot = 15f,
                               float dashSpeed = 10f, float cooldown = 2f, int contact = 0, bool flying = false)
    {
        var d = ScriptableObject.CreateInstance<EnemyDefinition>();
        d.name = id;
        d.displayName = name;
        Apply(d, spec);
        d.walkFps = 6f;
        d.maxHealth = hp;
        d.movement = move;
        d.moveSpeed = speed;
        d.preferredDistance = 4f;
        d.flying = flying;
        d.contactDamage = contact;
        d.attack = attack;
        d.attackRange = 8f;
        d.attackCooldown = cooldown;
        d.windupTime = 0.5f;
        d.bulletsPerVolley = bullets;
        d.volleys = volleys;
        d.volleyInterval = interval;
        d.spreadAngle = spread;
        d.bulletSpeed = bulletSpeed;
        d.rotationStep = rot;
        d.dashSpeed = dashSpeed;
        d.dashDuration = 0.3f;
        runtime.Add(d);
        return d;
    }

    // ================= Боссы: задачи тысячелетия =================
    public class Problem
    {
        public string id, title, formula;
        public ShapeSpec spec;
        public System.Func<EnemyDefinition, EnemyDefinition[]> attacks;
        public EnemyMovement movement = EnemyMovement.KeepDistance;
        public float speed = 1.4f;
    }

    public static readonly Problem[] Problems =
    {
        new Problem
        {
            id = "pnp", title = "P vs NP", formula = "P = NP ?",
            spec = new ShapeSpec { kind = ShapeKind.Polygon, sides = 4, radius = 15, rotation = 90f, color = new Color(0.4f, 0.85f, 1f), accent = new Color(1f, 0.4f, 0.5f), split = true },
            // P — быстрый точный веер, NP — огромное медленное кольцо, которое «проверять» долго
            attacks = b => new[]
            {
                Attack(b, EnemyAttack.Fan, cooldown: 1.4f, windup: 0.4f, bullets: 3, volleys: 4, interval: 0.12f, spread: 18f, speed: 8f),
                Attack(b, EnemyAttack.Ring, cooldown: 2.2f, windup: 0.7f, bullets: 28, volleys: 2, interval: 0.45f, speed: 3f, rot: 6.4f),
            },
        },
        new Problem
        {
            id = "riemann", title = "Riemann Hypothesis", formula = "ζ(s) = 0",
            spec = new ShapeSpec { kind = ShapeKind.Circle, radius = 14, color = new Color(0.75f, 0.55f, 1f), accent = new Color(1f, 0.9f, 0.5f), innerKind = ShapeKind.Ring, innerSides = 1 },
            // Нули дзета-функции — спирали и залпы вдоль «критической прямой»
            attacks = b => new[]
            {
                Attack(b, EnemyAttack.Spiral, cooldown: 1.8f, windup: 0.6f, bullets: 3, volleys: 14, interval: 0.1f, speed: 4f, rot: 160f),
                Attack(b, EnemyAttack.Fan, cooldown: 1.6f, windup: 0.5f, bullets: 7, volleys: 2, interval: 0.3f, spread: 70f, speed: 5f),
            },
        },
        new Problem
        {
            id = "navier", title = "Navier-Stokes", formula = "∇·u = 0",
            spec = new ShapeSpec { kind = ShapeKind.Ellipse, radius = 12, aspect = 1.35f, color = new Color(0.35f, 0.7f, 1f), accent = new Color(0.8f, 1f, 1f), innerKind = ShapeKind.Ring, innerSides = 1 },
            movement = EnemyMovement.Wander, speed = 1.8f,
            // Турбулентность: волны колец и рывки потока
            attacks = b => new[]
            {
                Attack(b, EnemyAttack.Ring, cooldown: 1.6f, windup: 0.5f, bullets: 18, volleys: 4, interval: 0.22f, speed: 3.6f, rot: 10f),
                Attack(b, EnemyAttack.Dash, cooldown: 1.8f, windup: 0.6f, dashSpeed: 12f, dashTime: 0.35f),
            },
        },
        new Problem
        {
            id = "yangmills", title = "Yang-Mills Mass Gap", formula = "Δ > 0",
            spec = new ShapeSpec { kind = ShapeKind.Polygon, sides = 6, radius = 14, rotation = 0f, color = new Color(1f, 0.55f, 0.3f), accent = new Color(1f, 0.95f, 0.6f), innerSides = 6 },
            movement = EnemyMovement.Chase, speed = 1.2f,
            // Щель масс: рывки и кольца с промежутками
            attacks = b => new[]
            {
                Attack(b, EnemyAttack.Dash, cooldown: 1.5f, windup: 0.55f, dashSpeed: 14f, dashTime: 0.3f),
                Attack(b, EnemyAttack.Ring, cooldown: 1.8f, windup: 0.6f, bullets: 12, volleys: 3, interval: 0.3f, speed: 4.5f, rot: 15f),
                Attack(b, EnemyAttack.Fan, cooldown: 1.4f, windup: 0.4f, bullets: 5, volleys: 3, interval: 0.15f, spread: 40f, speed: 6f),
            },
        },
        new Problem
        {
            id = "hodge", title = "Hodge Conjecture", formula = "H(p,p)",
            spec = new ShapeSpec { kind = ShapeKind.Polygon, sides = 8, radius = 14, rotation = 22.5f, color = new Color(0.45f, 0.95f, 0.6f), accent = new Color(1f, 1f, 1f), innerSides = 4 },
            // Алгебраические циклы: двойная спираль и прицельные веера
            attacks = b => new[]
            {
                Attack(b, EnemyAttack.Spiral, cooldown: 1.7f, windup: 0.6f, bullets: 4, volleys: 12, interval: 0.12f, speed: 3.8f, rot: -120f),
                Attack(b, EnemyAttack.Fan, cooldown: 1.5f, windup: 0.45f, bullets: 4, volleys: 3, interval: 0.2f, spread: 30f, speed: 7f),
            },
        },
        new Problem
        {
            id = "bsd", title = "Birch & Swinnerton-Dyer", formula = "L(E,1)",
            spec = new ShapeSpec { kind = ShapeKind.Star, sides = 6, radius = 15, color = new Color(1f, 0.85f, 0.35f), accent = new Color(1f, 0.45f, 0.4f), innerKind = ShapeKind.Circle, innerSides = 1 },
            // Эллиптическая кривая: широкие веера и плотные кольца
            attacks = b => new[]
            {
                Attack(b, EnemyAttack.Fan, cooldown: 1.6f, windup: 0.5f, bullets: 9, volleys: 3, interval: 0.25f, spread: 100f, speed: 4.5f),
                Attack(b, EnemyAttack.Ring, cooldown: 2f, windup: 0.6f, bullets: 22, volleys: 3, interval: 0.35f, speed: 3.4f, rot: 8f),
            },
        },
    };

    static readonly Dictionary<string, EnemyDefinition> bosses = new Dictionary<string, EnemyDefinition>();

    public static Problem GetProblem(string id)
    {
        foreach (var p in Problems) if (p.id == id) return p;
        return Problems[0];
    }

    /// <summary>Формула задачи для полоски босса (пусто — не босс-задача).</summary>
    public static string FormulaOf(EnemyDefinition def)
    {
        if (def == null || !def.name.StartsWith("boss_")) return "";
        return GetProblem(def.name.Substring(5)).formula;
    }

    /// <summary>Описание босса-задачи (создаётся один раз).</summary>
    public static EnemyDefinition Boss(string id)
    {
        if (bosses.TryGetValue(id, out var ready) && ready != null) return ready;
        var p = GetProblem(id);
        var b = ScriptableObject.CreateInstance<EnemyDefinition>();
        b.name = "boss_" + p.id;
        b.displayName = p.title;
        Apply(b, p.spec);
        b.walkFps = 5f;
        b.deathFps = 8f;
        b.maxHealth = 380f; // × глубина × RunState.BossHealthMult
        b.contactDamage = 1;
        b.knockbackScale = 0.1f;
        b.movement = p.movement;
        b.moveSpeed = p.speed;
        b.preferredDistance = 4.5f;
        b.attackRange = 13f;
        b.attack = EnemyAttack.Fan;
        b.phaseTwoAt = 0.5f;
        b.phaseTwoCooldownMultiplier = 0.6f;
        b.phaseTwoSpeedMultiplier = 1.3f;
        b.attackRotation = p.attacks(b);
        bosses[id] = b;
        runtime.Add(b);
        return b;
    }

    static EnemyDefinition Attack(EnemyDefinition boss, EnemyAttack kind, float cooldown, float windup, int bullets = 1, int volleys = 1,
                                  float interval = 0.15f, float spread = 40f, float speed = 4f, float rot = 15f, float dashSpeed = 10f, float dashTime = 0.3f)
    {
        var a = ScriptableObject.CreateInstance<EnemyDefinition>();
        a.name = boss.name + "_" + kind;
        a.attack = kind;
        a.attackCooldown = cooldown;
        a.windupTime = windup;
        a.attackRange = 13f;
        a.bulletSprite = boss.bulletSprite;
        a.bulletSpeed = speed;
        a.bulletRadius = 0.15f;
        a.bulletDamage = 1;
        a.bulletsPerVolley = bullets;
        a.volleys = volleys;
        a.volleyInterval = interval;
        a.spreadAngle = spread;
        a.rotationStep = rot;
        a.dashSpeed = dashSpeed;
        a.dashDuration = dashTime;
        a.attackFrames = boss.attackFrames;
        runtime.Add(a);
        return a;
    }
}
