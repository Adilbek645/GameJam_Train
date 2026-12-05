using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Защита мага, завязанная на окружение. ПКМ / левый бампер:
///   • Рядом есть ящик или бочка — маг поднимает его телекинезом и держит перед собой в сторону прицела.
///     Предмет — щит: ловит пули и удары врагов, пока не сломается (огненные пули жгут дерево втрое быстрее,
///     теневые пролетают насквозь). Отпустили кнопку — предмет летит в прицел и бьёт врагов.
///     Брошенный предмет, ни во что не попав, падает и снова становится укрытием.
///   • Рядом ничего нет — короткий магический барьер вокруг мага (с перезарядкой).
/// </summary>
public class PlayerShield : MonoBehaviour
{
    public static PlayerShield Instance { get; private set; }
    public static bool BarrierActive => Instance != null && Instance.barrierTimer > 0f;

    [Header("Телекинез")]
    [Tooltip("Как далеко можно дотянуться до предмета")]
    public float grabRadius = 2.2f;
    [Tooltip("Как далеко перед магом висит предмет")]
    public float holdDistance = 0.95f;
    [Tooltip("Радиус предмета-щита для пуль")]
    public float shieldRadius = 0.55f;
    [Tooltip("Скорость мага, пока он держит предмет")]
    [Range(0.1f, 1f)] public float holdSpeedMultiplier = 0.75f;
    [Tooltip("Урон предмету от удара врага в ближнем бою")]
    public float meleeDamageToProp = 12f;
    [Tooltip("Урон предмету от пули")]
    public float bulletDamageToProp = 5f;

    [Header("Бросок")]
    public float throwSpeed = 13f;
    public float throwDamage = 20f;
    public float throwKnockback = 7f;
    [Tooltip("Сколько летит, прежде чем упасть")]
    public float throwTime = 0.6f;

    [Header("Барьер (если рядом нечего поднять)")]
    public float barrierDuration = 0.6f;
    public float barrierCooldown = 3f;
    public float barrierRadius = 1.0f;

    public Destructible Held { get; private set; }
    public bool IsHolding => Held != null;
    public float BarrierCooldownLeft => Mathf.Max(0f, barrierCdTimer);

    InputAction defendAction;
    SpellCaster caster;
    PlayerHealth health;
    float barrierTimer, barrierCdTimer;
    SpriteRenderer barrierVisual;

    void Awake()
    {
        Instance = this;
        caster = GetComponent<SpellCaster>();
        health = GetComponent<PlayerHealth>();
        defendAction = new InputAction("Defend", InputActionType.Button, "<Mouse>/rightButton");
        defendAction.AddBinding("<Gamepad>/leftShoulder");
    }

    void OnEnable() => defendAction.Enable();

    void OnDisable()
    {
        defendAction.Disable();
        if (Held != null) Drop();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        defendAction.Dispose();
    }

    Vector2 PlayerCenter => health != null ? health.HitCenter : (Vector2)transform.position + Vector2.up * 0.45f;
    Vector2 Aim => caster != null ? caster.AimDirection : Vector2.right;

    void Update()
    {
        float dt = Time.deltaTime;
        barrierTimer -= dt;
        barrierCdTimer -= dt;
        UpdateBarrierVisual();

        if (health != null && health.IsDead) { if (Held != null) Drop(); return; }

        if (Held != null && (Held.IsBroken || !Held.gameObject.activeInHierarchy)) Held = null;

        if (defendAction.WasPressedThisFrame() && Held == null)
        {
            if (!TryGrab()) TryBarrier();
        }

        if (Held != null)
        {
            if (!defendAction.IsPressed()) Throw();
            else Held.HoldAt(PlayerCenter + Aim * holdDistance - Vector2.up * 0.4f);
        }
    }

    bool TryGrab()
    {
        Destructible best = null;
        float bestDist = grabRadius;
        foreach (var d in FindObjectsByType<Destructible>())
        {
            if (!d.canBeLifted || d.IsBroken || d.IsHeld || d.GetComponent<ThrownProp>() != null) continue;
            float dist = Vector2.Distance(d.Center, PlayerCenter);
            if (dist < bestDist) { bestDist = dist; best = d; }
        }
        if (best == null) return false;
        Held = best;
        Held.BeginHold();
        Sfx.Play(SfxId.Grab, best.Center);
        CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.sparks : null, best.Center, 1f);
        return true;
    }

    void TryBarrier()
    {
        if (barrierCdTimer > 0f) return;
        barrierTimer = barrierDuration;
        barrierCdTimer = barrierCooldown;
        Sfx.Play(SfxId.Barrier, PlayerCenter);
    }

    void Throw()
    {
        var prop = Held;
        Held = null;
        prop.EndHold(false);
        Sfx.Play(SfxId.Throw, prop.Center);
        prop.gameObject.AddComponent<ThrownProp>().Launch(prop, Aim, this);
    }

    void Drop()
    {
        var prop = Held;
        Held = null;
        if (prop != null) prop.EndHold(true);
    }

    // ---------- проверки для пуль и ударов врагов ----------
    /// <summary>Пуля врага попала в щит (поднятый предмет или барьер)? Тогда её надо уничтожить.</summary>
    public static bool TryBlockBullet(Vector2 bulletPos, float bulletRadius, Element element)
    {
        var s = Instance;
        if (s == null || element == Element.Shadow) return false;

        if (s.barrierTimer > 0f && (bulletPos - s.PlayerCenter).sqrMagnitude <= Sq(s.barrierRadius + bulletRadius))
        {
            Sfx.Play(SfxId.Block, bulletPos, 0.7f);
            CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.sparks : null, bulletPos, 0.6f);
            return true;
        }
        if (s.Held != null && (bulletPos - s.Held.Center).sqrMagnitude <= Sq(s.shieldRadius + bulletRadius))
        {
            s.Held.TakeElementalDamage(s.bulletDamageToProp, element, Vector2.zero);
            Sfx.Play(SfxId.Block, bulletPos, 0.7f);
            CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.sparks : null, bulletPos, 0.6f);
            return true;
        }
        return false;
    }

    /// <summary>Удар врага вблизи принял щит? Предмет закрывает сектор в сторону прицела.</summary>
    public static bool TryBlockMelee(Vector2 attackerCenter, Element element)
    {
        var s = Instance;
        if (s == null || element == Element.Shadow) return false;
        if (s.barrierTimer > 0f) { Sfx.Play(SfxId.Block, s.PlayerCenter); Feedback.Impact(Feedback.Tier.Small); return true; }
        if (s.Held == null) return false;
        Vector2 toAttacker = attackerCenter - s.PlayerCenter;
        if (Vector2.Angle(s.Aim, toAttacker) > 70f) return false;
        s.Held.TakeElementalDamage(s.meleeDamageToProp, element, -toAttacker);
        Sfx.Play(SfxId.Block, s.Held.Center);
        Feedback.Impact(Feedback.Tier.Small);
        CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.sparks : null, s.Held.Center, 1f);
        return true;
    }

    void UpdateBarrierVisual()
    {
        bool on = barrierTimer > 0f;
        if (on && barrierVisual == null)
        {
            var fx = CombatFx.Instance;
            var go = new GameObject("Barrier");
            go.transform.SetParent(transform, false);
            barrierVisual = go.AddComponent<SpriteRenderer>();
            barrierVisual.sortingOrder = 25;
            if (fx != null) { barrierVisual.sprite = fx.barrier; barrierVisual.sharedMaterial = fx.spriteMaterial; }
        }
        if (barrierVisual == null) return;
        barrierVisual.enabled = on;
        if (!on) return;
        barrierVisual.transform.position = PlayerCenter;
        // спрайт 32 px = 2 юнита в диаметре
        barrierVisual.transform.localScale = Vector3.one * barrierRadius;
        barrierVisual.color = new Color(1f, 1f, 1f, barrierTimer < 0.2f ? barrierTimer * 5f : 1f);
    }

    static float Sq(float v) => v * v;

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.45f, grabRadius);
    }
}
