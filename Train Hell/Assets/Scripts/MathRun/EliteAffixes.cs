using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Элитные враги: при появлении фигура может получить свойство — символ над головой и своё поведение.
/// Здоровье и урон не меняются: элита опасна поведением.
///   Δt — быстрая: бегает и атакует чаще;      ×2 — двойной залп;
///   ∠  — снайпер: быстрые точные пули дальше;  i  — мнимая: телепортируется к игроку;
///   ÷2 — делится: после смерти — две «дельты»; Σ  — взрывная: после смерти — кольцо пуль.
/// Шанс растёт с глубиной забега.
/// </summary>
public static class EliteAffixes
{
    public class Affix
    {
        public string id, symbol, title;
        public Color color;
        public System.Predicate<EnemyDefinition> fits;
        public System.Action<EnemyDefinition> apply;
    }

    static bool Shoots(EnemyDefinition d) => d.attack == EnemyAttack.Fan || d.attack == EnemyAttack.Ring || d.attack == EnemyAttack.Spiral;

    public static readonly Affix[] All =
    {
        new Affix { id = "swift", symbol = "Δt", title = "Swift", color = new Color(0.55f, 1f, 0.6f), fits = d => true,
            apply = d => { d.moveSpeed *= 1.45f; d.attackCooldown *= 0.75f; d.windupTime *= 0.8f; d.meleeCooldown *= 0.75f; } },
        new Affix { id = "twin", symbol = "×2", title = "Twin Volley", color = new Color(1f, 0.75f, 0.35f), fits = Shoots,
            apply = d => { d.volleys = d.attack == EnemyAttack.Spiral ? d.volleys + 4 : d.volleys + 1; d.volleyInterval = Mathf.Max(d.volleyInterval, 0.18f); } },
        new Affix { id = "sniper", symbol = "∠", title = "Sniper", color = new Color(1f, 0.45f, 0.45f), fits = d => d.attack == EnemyAttack.Fan,
            apply = d => { d.bulletSpeed *= 1.6f; d.inaccuracy = 0f; d.attackRange += 4f; d.spreadAngle *= 0.6f; } },
        new Affix { id = "phantom", symbol = "i", title = "Imaginary", color = new Color(0.75f, 0.6f, 1f), fits = d => true, apply = d => { } },
        new Affix { id = "split", symbol = "÷2", title = "Divisible", color = new Color(0.45f, 0.8f, 1f), fits = d => d.maxHealth >= 15f, apply = d => { } },
        new Affix { id = "volatile", symbol = "Σ", title = "Volatile", color = new Color(1f, 0.85f, 0.3f), fits = d => true, apply = d => { } },
    };

    static readonly Dictionary<(EnemyDefinition, string), EnemyDefinition> cache = new Dictionary<(EnemyDefinition, string), EnemyDefinition>();

    public static Affix Get(string id)
    {
        foreach (var a in All) if (a.id == id) return a;
        return null;
    }

    /// <summary>Может сделать врага элитным: подменяет описание на копию со свойством. Возвращает id свойства или null.</summary>
    public static string Roll(ref EnemyDefinition def)
    {
        if (def == null || !RunState.Started) return null;
        float chance = Mathf.Min(0.45f, 0.1f + 0.03f * RunState.WagonsCleared);
        if (Random.value > chance) return null;

        var options = new List<Affix>();
        foreach (var a in All) if (a.fits(def)) options.Add(a);
        if (options.Count == 0) return null;
        var pick = options[Random.Range(0, options.Count)];

        if (!cache.TryGetValue((def, pick.id), out var copy) || copy == null)
        {
            copy = Object.Instantiate(def);
            copy.name = def.name;
            copy.displayName = pick.title + " " + def.displayName;
            pick.apply(copy);
            cache[(def, pick.id)] = copy;
        }
        def = copy;
        return pick.id;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache() => cache.Clear();
}

/// <summary>Символ свойства над элитным врагом, мерцающий ореол и поведение «мнимых», «делимых» и «взрывных».</summary>
[RequireComponent(typeof(Enemy))]
public class EliteMarker : MonoBehaviour
{
    Enemy enemy;
    EliteAffixes.Affix affix;
    Transform label, aura;
    TextMesh text;
    /// <summary>Символ элиты над врагом — отдельный объект (не ребёнок), его прячет темнота Null Space.</summary>
    public Renderer LabelRenderer => label != null ? label.GetComponent<Renderer>() : null;
    SpriteRenderer auraSr;
    float blinkTimer;
    bool deathHandled;

    public void Init(string affixId)
    {
        enemy = GetComponent<Enemy>();
        affix = EliteAffixes.Get(affixId);
        if (affix == null) { Destroy(this); return; }
        blinkTimer = Random.Range(2.5f, 4f);

        var lgo = new GameObject("EliteSymbol");
        label = lgo.transform;
        text = lgo.AddComponent<TextMesh>();
        var font = PixelFont.Font;
        text.font = font;
        text.text = affix.symbol;
        text.fontSize = PixelFont.Size;
        text.characterSize = 10f / 16f;
        text.anchor = TextAnchor.LowerCenter;
        text.color = affix.color;
        var mr = lgo.GetComponent<MeshRenderer>();
        mr.sharedMaterial = font.material;
        mr.sortingOrder = 30;

        var ago = new GameObject("EliteAura");
        aura = ago.transform;
        aura.SetParent(transform, false);
        aura.localPosition = Vector2.up * enemy.Definition.bodyCenterHeight;
        auraSr = ago.AddComponent<SpriteRenderer>();
        auraSr.sprite = ShapeArt.Ring(Mathf.RoundToInt(enemy.Definition.bodyRadius * 16f) + 3, false);
        auraSr.sortingOrder = -1;
        if (RunArt.I != null && RunArt.I.spriteMaterial != null) auraSr.sharedMaterial = RunArt.I.spriteMaterial;
    }

    void OnDestroy()
    {
        if (label != null) Destroy(label.gameObject);
    }

    void Update()
    {
        if (enemy == null || affix == null) return;
        if (!enemy.IsAlive)
        {
            if (!deathHandled) { deathHandled = true; OnDeath(); }
            if (label != null) Destroy(label.gameObject);
            if (aura != null) aura.gameObject.SetActive(false);
            return;
        }

        // Символ над головой — по пиксельной сетке
        Vector2 top = enemy.Center + Vector2.up * (enemy.Definition.bodyRadius + 0.15f + Mathf.Round(Mathf.Sin(Time.time * 4f)) / 16f);
        label.position = new Vector3(Mathf.Round(top.x * 16f) / 16f, Mathf.Round(top.y * 16f) / 16f, 0f);
        auraSr.color = new Color(affix.color.r, affix.color.g, affix.color.b, 0.35f + 0.25f * Mathf.Sin(Time.time * 6f));

        if (affix.id == "phantom") Phantom();
    }

    /// <summary>i: мнимая — время от времени исчезает и появляется рядом с игроком (с меткой-предупреждением).</summary>
    void Phantom()
    {
        blinkTimer -= Time.deltaTime;
        var p = PlayerHealth.Instance;
        if (blinkTimer > 0f || p == null || p.IsDead || !enemy.IsFree) return;
        blinkTimer = Random.Range(3.5f, 5f);
        Vector2 target = p.HitCenter + Random.insideUnitCircle.normalized * Random.Range(2.6f, 3.8f);
        var b = Enemy.FlyBounds;
        target = new Vector2(Mathf.Clamp(target.x, b.xMin + 0.5f, b.xMax - 0.5f), Mathf.Clamp(target.y, b.yMin, b.yMax - 0.5f));
        StartCoroutine(Blink(target));
    }

    System.Collections.IEnumerator Blink(Vector2 center)
    {
        Warning.Spawn(center, 0.5f, 0.45f);
        enemy.HoldAttacks(1f);
        yield return new WaitForSeconds(0.45f);
        if (enemy == null || !enemy.IsAlive) yield break;
        for (int i = 0; i < 5; i++) Spark.Spawn(enemy.Center, Random.insideUnitCircle * 3f, affix.color, 0.3f);
        enemy.Teleport(center - Vector2.up * enemy.Definition.bodyCenterHeight);
        for (int i = 0; i < 5; i++) Spark.Spawn(enemy.Center, Random.insideUnitCircle * 3f, affix.color, 0.3f);
    }

    void OnDeath()
    {
        var mat = RunArt.I != null ? RunArt.I.spriteMaterial : null;
        switch (affix.id)
        {
            case "split":
                // ÷2: распадается на две «дельты»
                var delta = ShapeBestiary.ExtraEnemies[0].enemy;
                for (int i = 0; i < 2; i++)
                    Enemy.Spawn(delta, (Vector2)transform.position + new Vector2(i == 0 ? -0.4f : 0.4f, 0f), mat);
                break;
            case "volatile":
                // Σ: кольцо из 8 пуль после короткого мигания
                for (int i = 0; i < 8; i++)
                {
                    float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                    EnemyBullet.Spawn(enemy.Definition, enemy.Center, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), mat).Speed(3f).Delay(0.35f);
                }
                break;
        }
    }
}
