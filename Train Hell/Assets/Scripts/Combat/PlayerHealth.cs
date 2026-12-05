using System;
using UnityEngine;

/// <summary>
/// Сердца волшебника. 1 попадание = 1 сердце, после удара — короткая неуязвимость с миганием.
/// Хитбокс маленький (как принято в bullet hell): только центр тела.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    public static PlayerHealth Instance { get; private set; }

    [Header("Сердца")]
    public int maxHearts = 5;
    [Tooltip("Неуязвимость после удара, сек")]
    public float invulnerableTime = 1.0f;

    [Header("Хитбокс")]
    [Tooltip("Центр хитбокса относительно ступней")]
    public Vector2 hitCenterOffset = new Vector2(0f, 0.45f);
    [Tooltip("Радиус хитбокса в юнитах (0.18 ≈ 3 пикселя)")]
    public float hitRadius = 0.18f;

    [Tooltip("Сколько сердец восстанавливается при переходе в следующий вагон")]
    public int healBetweenWagons = 1;

    static int carriedHearts = -1;

    /// <summary>Запомнить сердца для следующей сцены (-1 — начать с полными).</summary>
    public static void CarryOver(int hearts) => carriedHearts = hearts;

    public int Hearts { get; private set; }
    public bool IsDead => Hearts <= 0;
    public bool IsInvulnerable => invulnTimer > 0f || IsDead;
    public Vector2 HitCenter => (Vector2)transform.position + hitCenterOffset;

    /// <summary>(текущие, максимум)</summary>
    public event Action<int, int> HeartsChanged;
    public event Action Died;

    float invulnTimer;
    SpriteRenderer sr;
    Rigidbody2D rb;

    void Awake()
    {
        Instance = this;
        // Из прошлого вагона: оставшиеся сердца + одно в награду за зачистку
        Hearts = carriedHearts > 0 ? Mathf.Min(maxHearts, carriedHearts + healBetweenWagons) : maxHearts;
        carriedHearts = -1;
        sr = GetComponentInChildren<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
    }

    void Start() => HeartsChanged?.Invoke(Hearts, maxHearts);

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Получить урон. Возвращает true, если урон прошёл.</summary>
    public bool TakeHit(int damage, Vector2 fromDirection, float push = 4f)
    {
        if (IsInvulnerable || damage <= 0) return false;
        Hearts = Mathf.Max(0, Hearts - damage);
        HeartsChanged?.Invoke(Hearts, maxHearts);
        if (Hearts > 0) Feedback.Impact(Feedback.Tier.Large);
        if (rb != null) rb.linearVelocity += fromDirection.normalized * push;

        if (Hearts <= 0 && RunState.TryRevive())
        {
            // «Second Proof» из магазина: смертельный удар — но доказательство спасает
            Hearts = Mathf.Min(2, maxHearts);
            HeartsChanged?.Invoke(Hearts, maxHearts);
            invulnTimer = 2.5f;
            Feedback.Impact(Feedback.Tier.Huge);
            Sfx.Play("chest_open", 1f, 0.8f, 0f);
            FloatingText.Show("∃! Second proof", HitCenter + Vector2.up * 0.5f, new Color(1f, 0.85f, 0.4f));
            return true;
        }
        if (Hearts <= 0) Die();
        else invulnTimer = invulnerableTime;
        return true;
    }

    /// <summary>Задать сердца и максимум (данные забега между вагонами).</summary>
    public void SetHearts(int current, int max)
    {
        maxHearts = Mathf.Max(1, max);
        Hearts = Mathf.Clamp(current, 1, maxHearts);
        HeartsChanged?.Invoke(Hearts, maxHearts);
    }

    public void Heal(int amount)
    {
        if (IsDead) return;
        Hearts = Mathf.Min(maxHearts, Hearts + amount);
        HeartsChanged?.Invoke(Hearts, maxHearts);
    }

    void Die()
    {
        Feedback.Impact(Feedback.Tier.Huge);
        var pc = GetComponent<PlayerController>(); if (pc) pc.enabled = false;
        var sc = GetComponent<SpellCaster>(); if (sc) sc.enabled = false;
        if (rb != null) { rb.linearVelocity = Vector2.zero; rb.bodyType = RigidbodyType2D.Kinematic; }
        sr.enabled = true;
        sr.color = new Color(0.45f, 0.45f, 0.55f);
        transform.rotation = Quaternion.Euler(0f, 0f, sr.flipX ? -90f : 90f);
        Died?.Invoke();
    }

    void Update()
    {
        if (invulnTimer <= 0f) return;
        invulnTimer -= Time.deltaTime;
        sr.enabled = invulnTimer <= 0f || Mathf.FloorToInt(invulnTimer * 12f) % 2 == 0;
    }

    // Хитбокс видно в сцене и в Game с включённой кнопкой Gizmos
    void OnDrawGizmos()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere((Vector2)transform.position + hitCenterOffset, hitRadius);
    }
}
