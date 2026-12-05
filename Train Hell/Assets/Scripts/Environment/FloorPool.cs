using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Лужа на полу вагона — вода или масло. Окружение, которым управляет маг (и которое не щадит никого):
///   Вода + молния → разряд: бьёт током всех, кто стоит в луже (и мага тоже!), перескакивает на соседние лужи.
///   Вода + лёд → каток: стоящие в луже враги вмерзают; по льду скользят. Через время тает обратно.
///   Вода + огонь → испаряется облаком пара. Лёд + огонь → тает в воду. Горящий враг в воде гаснет.
///   Масло: скользко, враги вязнут; огонь или молния поджигают его — горит всё, что в луже.
/// Лужи появляются: из погашенного льдом огня, из пара клапанов, из разбитых бочек с маслом, и стоят в вагонах с начала.
/// </summary>
public class FloorPool : MonoBehaviour
{
    public enum Liquid { Water, Oil }
    public enum State { Normal, Frozen, Electric, Burning }

    public static readonly List<FloorPool> All = new List<FloorPool>();

    const float FreezeTime = 8f;
    const float ElectricTime = 1.6f;
    const float BurnTime = 4.5f;
    const float ReactCooldown = 0.25f;
    const int SortingOrder = -90; // на полу, под предметами и персонажами

    public Liquid liquid;
    public State state;

    float scale = 1f;
    float life = -1f, age;
    float stateTimer, tickTimer, lastReact = -10f, stateAge;
    bool spread, refired;
    SpriteRenderer sr, zap;

    public Vector2 Position => transform.position;
    Vector2 Half => new Vector2(0.95f, 0.5f) * scale;

    // ================= Создание =================
    public static FloorPool Spawn(Vector2 at, Liquid liquid, float scale = 1f, float life = -1f)
    {
        // Рядом такая же лужа — она растёт, а не плодится
        foreach (var p in All)
            if (p.liquid == liquid && p.state != State.Burning && (p.Position - at).sqrMagnitude < 0.5f)
            {
                p.scale = Mathf.Min(1.8f, p.scale + 0.2f);
                p.transform.localScale = Vector3.one * p.scale;
                if (p.life > 0f) p.life = Mathf.Max(p.life, p.age + (life > 0f ? life : 999f));
                return p;
            }

        var go = new GameObject(liquid == Liquid.Oil ? "OilPool" : "WaterPool");
        go.transform.position = new Vector3(Mathf.Round(at.x * 16f) / 16f, Mathf.Round(at.y * 16f) / 16f, 0f);
        go.transform.localScale = Vector3.one * scale;
        var pool = go.AddComponent<FloorPool>();
        pool.liquid = liquid;
        pool.scale = scale;
        pool.life = life;
        pool.sr = go.AddComponent<SpriteRenderer>();
        pool.sr.sortingOrder = SortingOrder;
        if (RunArt.I.spriteMaterial != null) pool.sr.sharedMaterial = RunArt.I.spriteMaterial;

        var zapGo = new GameObject("Zap");
        zapGo.transform.SetParent(go.transform, false);
        pool.zap = zapGo.AddComponent<SpriteRenderer>();
        pool.zap.sortingOrder = SortingOrder + 1;
        if (RunArt.I.spriteMaterial != null) pool.zap.sharedMaterial = RunArt.I.spriteMaterial;
        pool.zap.enabled = false;

        pool.RefreshSprite();
        All.Add(pool);
        return pool;
    }

    void OnDestroy() => All.Remove(this);

    void RefreshSprite()
    {
        string name = liquid == Liquid.Oil ? "puddle_oil" : state == State.Frozen ? "puddle_ice" : "puddle_water";
        var s = RunArt.Sprite(name);
        sr.sprite = s != null ? s : Fallback();
        if (s == null) sr.color = liquid == Liquid.Oil ? new Color(0.1f, 0.08f, 0.15f, 0.9f) : new Color(0.3f, 0.6f, 0.9f, 0.6f);
    }

    static Sprite fallback;
    static Sprite Fallback()
    {
        if (fallback != null) return fallback;
        var tex = new Texture2D(32, 18) { filterMode = FilterMode.Point };
        var px = new Color32[32 * 18];
        for (int y = 0; y < 18; y++)
            for (int x = 0; x < 32; x++)
            {
                float dx = (x - 15.5f) / 16f, dy = (y - 8.5f) / 9f;
                px[y * 32 + x] = dx * dx + dy * dy <= 0.9f ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            }
        tex.SetPixels32(px);
        tex.Apply();
        return fallback = Sprite.Create(tex, new Rect(0, 0, 32, 18), new Vector2(0.5f, 0.5f), 16f);
    }

    // ================= Запросы =================
    public bool Contains(Vector2 p, float pad = 0f)
    {
        Vector2 h = Half + Vector2.one * pad;
        Vector2 d = p - Position;
        return (d.x * d.x) / (h.x * h.x) + (d.y * d.y) / (h.y * h.y) <= 1f;
    }

    bool Touches(FloorPool other)
    {
        Vector2 d = other.Position - Position;
        Vector2 h = Half + other.Half;
        return (d.x * d.x) / (h.x * h.x) + (d.y * d.y) / (h.y * h.y) <= 1f;
    }

    /// <summary>Сцепление мага с полом: 1 — обычное, меньше — скользит.</summary>
    public static float TractionAt(Vector2 feet)
    {
        float t = 1f;
        foreach (var p in All)
        {
            if (!p.Contains(feet)) continue;
            if (p.state == State.Frozen) t = Mathf.Min(t, 0.08f);
            else if (p.liquid == Liquid.Oil) t = Mathf.Min(t, 0.2f);
        }
        return t;
    }

    /// <summary>Скорость наземного врага: в масле вязнет, на льду скользит и не может разогнаться.</summary>
    public static float EnemySpeedAt(Vector2 feet)
    {
        float s = 1f;
        foreach (var p in All)
        {
            if (!p.Contains(feet)) continue;
            if (p.state == State.Frozen) s = Mathf.Min(s, 0.5f);
            else if (p.liquid == Liquid.Oil) s = Mathf.Min(s, 0.65f);
            else s = Mathf.Min(s, 0.9f);
        }
        return s;
    }

    /// <summary>Огонь не загорается в воде.</summary>
    public static bool BlocksFire(Vector2 at)
    {
        foreach (var p in All)
            if (p.liquid == Liquid.Water && p.state != State.Frozen && p.Contains(at)) return true;
        return false;
    }

    /// <summary>Стихия прошла над полом (снаряд, пуля, взрыв) — лужи в радиусе реагируют.</summary>
    public static void ApplyElement(Vector2 at, float radius, Element element, bool byPlayer)
    {
        if (element != Element.Fire && element != Element.Ice && element != Element.Lightning) return;
        if (All.Count == 0) return;
        var list = new List<FloorPool>(All);
        foreach (var p in list)
            if (p != null && p.Contains(at, radius)) p.React(element, byPlayer);
    }

    // ================= Реакции =================
    public void React(Element element, bool byPlayer = true)
    {
        if (Time.time - lastReact < ReactCooldown || state == State.Burning) return;
        lastReact = Time.time;

        if (liquid == Liquid.Oil)
        {
            if (element == Element.Fire || element == Element.Lightning) Ignite();
            return;
        }
        switch (element)
        {
            case Element.Lightning:
                if (state != State.Frozen) Electrify();
                break;
            case Element.Ice:
                if (state != State.Frozen) Freeze();
                break;
            case Element.Fire:
                if (state == State.Frozen) Melt();
                else if (byPlayer) Evaporate(); // огненные пули врагов воду не сушат — иначе луж в котельной не останется
                break;
        }
    }

    public void Electrify()
    {
        if (state == State.Electric) { stateTimer = Mathf.Max(stateTimer, ElectricTime * 0.75f); return; }
        SetState(State.Electric, ElectricTime);
        tickTimer = 0f;
        spread = false;
        zap.enabled = true;
        Sfx.Play("zap");
        CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.lightning : null, Position, 1.5f * scale);
        CameraFollow.Shake(0.05f, 0.1f);
    }

    public void Freeze()
    {
        SetState(State.Frozen, FreezeTime);
        RefreshSprite();
        Sfx.Play("freeze");
        CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.shatter : null, Position, 1.2f * scale);
        int frozen = 0;
        foreach (var e in Enemy.All)
        {
            if (!e.IsAlive || e.Definition.flying || !Contains(e.transform.position)) continue;
            e.Stun(2.2f);
            e.SetStatus(Element.Ice, 2.5f);
            frozen++;
        }
        if (frozen > 0) FloatingText.Show(frozen > 1 ? $"Frozen x{frozen}!" : "Frozen!", Position + Vector2.up * 0.6f, Elements.Tint(Element.Ice));
    }

    void Melt()
    {
        Sfx.Play("sizzle", 0.7f);
        SetState(State.Normal, 0f);
        RefreshSprite();
        CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.steam : null, Position, 1f * scale);
    }

    void Evaporate()
    {
        Sfx.Play("sizzle");
        CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.steam : null, Position, 2f * scale);
        // Горячий пар обжигает тех, кто стоит в луже
        foreach (var e in Enemy.All)
            if (e.IsAlive && !e.Definition.flying && Contains(e.transform.position)) e.TakeDamage(6f, Vector2.zero, 0f);
        Destroy(gameObject);
    }

    public void Ignite()
    {
        if (state == State.Burning) return;
        SetState(State.Burning, BurnTime);
        Sfx.Play("ignite");
        spread = false;
        refired = false;
        CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.explosion : null, Position, 1.4f * scale);
        CameraFollow.Shake(0.12f, 0.15f);
        FloatingText.Show("Oil is burning!", Position + Vector2.up * 0.6f, Elements.Tint(Element.Fire));
        FillWithFire();
    }

    void FillWithFire()
    {
        // Сетка огня по форме лужи (огонь ранит и врагов, и мага)
        Vector2 h = Half;
        for (float y = -h.y; y <= h.y + 0.01f; y += 0.7f)
            for (float x = -h.x; x <= h.x + 0.01f; x += 0.7f)
            {
                Vector2 p = Position + new Vector2(x, y);
                if (Contains(p, -0.1f)) FirePatch.Spawn(p, true);
            }
        FirePatch.Spawn(Position, true);
    }

    void SetState(State s, float time)
    {
        state = s;
        stateTimer = time;
        stateAge = 0f;
    }

    // ================= Обновление =================
    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        age += dt;
        stateAge += dt;

        switch (state)
        {
            case State.Electric: UpdateElectric(dt); break;
            case State.Frozen:
                stateTimer -= dt;
                // Перед таянием мигает
                sr.color = stateTimer < 1.5f && Mathf.Repeat(stateTimer * 4f, 1f) < 0.5f ? new Color(0.8f, 0.9f, 1f) : Color.white;
                if (stateTimer <= 0f) Melt();
                break;
            case State.Burning: UpdateBurning(dt); break;
            default: UpdateNormal(); break;
        }

        // Временные лужи высыхают
        if (life > 0f && state == State.Normal)
        {
            float left = life - age;
            if (left <= 0f) { Destroy(gameObject); return; }
            var c = sr.color;
            c.a = Mathf.Clamp01(left / 1.5f);
            sr.color = c;
        }
    }

    void UpdateNormal()
    {
        foreach (var e in Enemy.All)
        {
            if (!e.IsAlive || e.Definition.flying || e.Status != Element.Fire || !Contains(e.transform.position)) continue;
            // Горящий враг: в воде гаснет, в масле — поджигает его
            if (liquid == Liquid.Oil) { Ignite(); return; }
            e.ClearStatus();
            CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.steam : null, e.Center, 1f);
        }
    }

    void UpdateElectric(float dt)
    {
        stateTimer -= dt;
        tickTimer -= dt;

        // Разряд перескакивает на соседние лужи
        if (!spread && stateAge > 0.15f)
        {
            spread = true;
            foreach (var p in new List<FloorPool>(All))
                if (p != this && p.liquid == Liquid.Water && p.state == State.Normal && Touches(p)) p.Electrify();
        }

        if (tickTimer <= 0f)
        {
            tickTimer = 0.25f;
            foreach (var e in Enemy.All)
            {
                if (!e.IsAlive || e.Definition.flying || !Contains(e.transform.position)) continue;
                e.TakeDamage(7f, Vector2.zero, 0f);
                e.Stun(0.35f);
                e.SetStatus(Element.Lightning, 1f);
            }
            var player = PlayerHealth.Instance;
            if (player != null && !player.IsDead && Contains(player.transform.position))
                if (player.TakeHit(1, Vector2.zero, 0f)) PlayerStatus.ApplyHit(Element.Lightning, player.HitCenter);
        }

        // Мерцание разряда
        var frames = new[] { RunArt.Sprite("zap_0"), RunArt.Sprite("zap_1"), RunArt.Sprite("zap_2") };
        zap.sprite = frames[Mathf.FloorToInt(stateAge * 18f) % 3];
        sr.color = Mathf.Repeat(stateAge * 9f, 1f) < 0.5f ? new Color(0.75f, 1f, 1f) : Color.white;

        if (stateTimer <= 0f)
        {
            zap.enabled = false;
            sr.color = Color.white;
            SetState(State.Normal, 0f);
        }
    }

    void UpdateBurning(float dt)
    {
        stateTimer -= dt;
        // Огонь перекидывается на соседние лужи масла
        if (!spread && stateAge > 0.2f)
        {
            spread = true;
            foreach (var p in new List<FloorPool>(All))
                if (p != this && p.liquid == Liquid.Oil && p.state != State.Burning && Touches(p)) p.Ignite();
        }
        // Огонь на полу живёт 3 с — подкидываем ещё раз, пока масло не выгорит
        if (!refired && stateAge > FirePatch.Duration - 0.3f) { refired = true; FillWithFire(); }
        // Масло выгорает
        float k = Mathf.Clamp01(stateTimer / BurnTime);
        sr.color = new Color(0.6f + 0.4f * k, 0.6f + 0.4f * k, 0.6f + 0.4f * k, Mathf.Clamp01(stateTimer));
        if (stateTimer <= 0f) Destroy(gameObject);
    }
}
