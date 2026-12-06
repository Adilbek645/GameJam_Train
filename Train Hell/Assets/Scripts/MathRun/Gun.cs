using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Оружие квадрата: зажата ЛКМ (правый курок) — стреляет пулями в курсор (правый стик).
/// Параметры пули — Loadout.Stats (базовая пуля + улучшения из сундуков).
/// Заменяет старую магию (SpellCaster): RunDirector ставит его на игрока сам.
/// </summary>
public class Gun : MonoBehaviour
{
    [Tooltip("Откуда вылетают пули — центр квадрата относительно его низа")]
    public Vector2 muzzle = new Vector2(0f, 0.375f);

    public Vector2 AimDirection { get; private set; } = Vector2.right;
    public Vector2 Muzzle => (Vector2)transform.position + muzzle;

    PlayerController player;
    PlayerStatus status;
    PlayerHealth health;
    Camera cam;
    InputAction attackAction;
    bool ownsAction;
    float cooldown;
    int shotIndex;
    readonly List<Orbiter> orbiters = new List<Orbiter>();

    const float GoldenAngle = 137.50776f;

    void Awake()
    {
        player = GetComponent<PlayerController>();
        status = GetComponent<PlayerStatus>();
        health = GetComponent<PlayerHealth>();
        cam = Camera.main;
        attackAction = InputSystem.actions != null ? InputSystem.actions.FindAction("Player/Attack") : null;
        if (attackAction == null)
        {
            ownsAction = true;
            attackAction = new InputAction("Attack", InputActionType.Button, "<Mouse>/leftButton");
            attackAction.AddBinding("<Gamepad>/rightTrigger");
        }
    }

    void OnEnable() => attackAction.Enable();
    void OnDisable() { if (ownsAction) attackAction.Disable(); }

    void OnDestroy()
    {
        foreach (var o in orbiters) if (o != null) Destroy(o.gameObject);
    }

    void Update()
    {
        UpdateOrbiters();
        if (GameMenus.InputBlocked || (health != null && health.IsDead)) return;
        cooldown -= Time.deltaTime;

        bool wantsFire = TryGetAim(out Vector2 aim);
        AimDirection = aim;
        if (status != null && status.Silenced) wantsFire = false;
        if (wantsFire && cooldown <= 0f)
        {
            Fire(Loadout.Stats, aim);
            cooldown = Loadout.Stats.interval;
        }
    }

    bool TryGetAim(out Vector2 aim)
    {
        aim = AimDirection;
        var pad = Gamepad.current;
        if (pad != null)
        {
            Vector2 stick = pad.rightStick.ReadValue();
            if (stick.sqrMagnitude > 0.25f) { aim = stick.normalized; return true; }
        }
        if (Mouse.current != null && cam != null)
        {
            Vector2 mouse = cam.ScreenToWorldPoint(Mouse.current.position.ReadValue());
            Vector2 d = mouse - Muzzle;
            if (d.sqrMagnitude > 0.0001f) aim = d.normalized;
        }
        return attackAction.IsPressed();
    }

    void Fire(BulletStats s, Vector2 aim)
    {
        float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        // mod 3: каждый третий выстрел — усиленный
        float power = s.modBonus > 0f && shotIndex % 3 == 2 ? s.modBonus : 1f;
        int quads = s.quad ? 4 : 1;
        for (int q = 0; q < quads; q++)
        {
            float a0 = baseAngle + q * 90f;
            for (int i = 0; i < s.count; i++)
            {
                float t = s.count == 1 ? 0f : i / (float)(s.count - 1) - 0.5f;
                float a = a0 + t * s.spread * (s.count - 1);
                var b = MathBullet.Spawn(s, Muzzle, Dir(a), 0, (q == 0 ? 1f : 0.6f) * power, transform);
                if (power > 1f) b.Empower(power);
            }
        }
        // −x: пуля назад
        if (s.backShot)
        {
            var back = MathBullet.Spawn(s, Muzzle, Dir(baseAngle + 180f), 0, 0.7f * power, transform);
            if (power > 1f) back.Empower(power);
        }
        // r(θ): каждый пятый выстрел — кольцо из 12 пуль
        if (s.polar && shotIndex % 5 == 4)
            for (int k = 0; k < 12; k++) MathBullet.Spawn(s, Muzzle, Dir(baseAngle + k * 30f), 0, 0.6f, transform);
        // φ: каждый выстрел добавляет пулю, повёрнутую на золотой угол, — получается спираль
        if (s.golden)
            for (int k = 0; k < 2; k++)
                MathBullet.Spawn(s, Muzzle, Dir(baseAngle + (shotIndex * 2 + k) * GoldenAngle), 0, 0.7f, transform);
        shotIndex++;

        Sfx.Play("shoot", s.sine ? 0.7f : 0.55f, s.sine ? 0.8f : 1f, 0.08f);
        if (power > 1f) Sfx.Play("power_shot", 0.9f, 1f, 0.03f); // mod 3: усиленный выстрел слышно
        if (player != null) player.PlayCastAnimation();
        MuzzleFlash(s, aim, power > 1f);
    }

    /// <summary>
    /// Отдача выстрела: вспышка у дула, пара искр по прицелу и толчок кадра назад.
    /// Частая стрельба не трясёт экран — толчок короткий и в одну сторону; усиленный выстрел (mod 3) — сильнее.
    /// </summary>
    void MuzzleFlash(BulletStats s, Vector2 aim, bool empowered)
    {
        Vector2 at = Muzzle + aim * 0.3f;
        Spark.Spawn(at, Vector2.zero, Color.white, empowered ? 0.08f : 0.05f);
        int sparks = empowered ? 5 : 2;
        for (int i = 0; i < sparks; i++)
        {
            Vector2 v = (Vector2)(Quaternion.Euler(0f, 0f, Random.Range(-25f, 25f)) * aim) * Random.Range(3f, 6f);
            Spark.Spawn(at, v, empowered ? ProcFx.PowerColor : s.color, Random.Range(0.08f, 0.14f));
        }
        CameraFollow.Kick(-aim, empowered ? 0.14f : 0.07f);
        if (empowered) Feedback.Impact(Feedback.Tier.Tiny);
    }

    static Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

    // ---------- e^iπ: пули вокруг квадрата ----------
    void UpdateOrbiters()
    {
        int want = Loadout.Stats.orbiters;
        while (orbiters.Count < want) orbiters.Add(Orbiter.Create(this, orbiters.Count));
        while (orbiters.Count > want)
        {
            var last = orbiters[orbiters.Count - 1];
            orbiters.RemoveAt(orbiters.Count - 1);
            if (last != null) Destroy(last.gameObject);
        }
        for (int i = 0; i < orbiters.Count; i++) orbiters[i].Place(i, orbiters.Count);
    }
}
