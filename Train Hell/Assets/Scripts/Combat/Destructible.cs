using UnityEngine;

/// <summary>
/// Разрушаемый предмет (ящик, бочка): мигает от попаданий, при поломке меняет спрайт или исчезает.
/// Маг может поднять его телекинезом (PlayerShield) и закрываться им от пуль, а потом швырнуть во врагов.
/// Деревянные предметы горят: огонь наносит им ×FireMultiplier урона.
/// </summary>
public class Destructible : MonoBehaviour, IDamageable
{
    public const float FireMultiplier = 3f;

    public float maxHealth = 30f;
    [Tooltip("Спрайт обломков. Пусто — предмет исчезает")]
    public Sprite brokenSprite;
    public float flashTime = 0.08f;
    [Tooltip("Деревянный: огонь ломает его быстрее")]
    public bool flammable = true;
    [Tooltip("Можно поднять телекинезом")]
    public bool canBeLifted = true;

    float health;
    float flashTimer;
    Vector3 basePos;
    SpriteRenderer sr;
    Collider2D col;

    public bool IsBroken => health <= 0f;
    /// <summary>Стихия последнего удара (бочка с маслом взрывается от огня и молнии).</summary>
    public Element LastElement { get; private set; }
    /// <summary>Предмет сломан (вызывается один раз).</summary>
    public event System.Action<Destructible> Broken;
    bool brokenFired;
    public bool IsHeld { get; private set; }
    /// <summary>Центр предмета (pivot у предметов — снизу).</summary>
    public Vector2 Center => (Vector2)transform.position + Vector2.up * 0.4f;

    void Awake()
    {
        health = maxHealth;
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        basePos = transform.position;
    }

    public void TakeDamage(float amount, Vector2 hitDirection, float knockback)
    {
        LastElement = Element.None;
        ApplyDamage(amount);
    }

    void ApplyDamage(float amount)
    {
        if (health <= 0f) return;
        health -= amount;
        flashTimer = flashTime;
        enabled = true;
        if (health <= 0f) Break();
    }

    public void TakeElementalDamage(float amount, Element element, Vector2 hitDirection)
    {
        if (element == Element.Fire && flammable) amount *= FireMultiplier;
        LastElement = element;
        ApplyDamage(amount);
    }

    // ---------- телекинез ----------
    public void BeginHold()
    {
        IsHeld = true;
        if (col != null) col.enabled = false; // не толкает мага и не ловит его же снаряды
        if (sr != null) sr.sortingOrder += 5;
    }

    public void HoldAt(Vector2 position)
    {
        basePos = position;
        if (flashTimer <= 0f) transform.position = position;
    }

    /// <summary>Отпустить. solid — вернуть коллизию (предмет снова укрытие на полу).</summary>
    public void EndHold(bool solid)
    {
        if (IsHeld && sr != null) sr.sortingOrder -= 5;
        IsHeld = false;
        if (col != null && !IsBroken) col.enabled = solid;
        basePos = transform.position;
    }

    public void Break()
    {
        health = 0f;
        if (!brokenFired) { brokenFired = true; Sfx.Play("prop_break", 0.8f, 1f, 0.12f); Feedback.Impact(Feedback.Tier.Small); Broken?.Invoke(this); }
        if (brokenSprite != null)
        {
            sr.sprite = brokenSprite;
            if (col != null) col.enabled = false; // обломки не мешают ходить и стрелять
            flashTimer = 0f;
            sr.color = Color.white;
            transform.position = basePos;
            enabled = false;
        }
        else Destroy(gameObject);
    }

    void Update()
    {
        if (flashTimer <= 0f) return;
        flashTimer -= Time.deltaTime;
        bool on = flashTimer > 0f;
        sr.color = on ? new Color(1f, 0.55f, 0.55f) : Color.white;
        // Лёгкая дрожь на 1 пиксель
        transform.position = basePos + (on ? new Vector3(Random.Range(-1, 2), Random.Range(-1, 2)) / 16f : Vector3.zero);
    }
}
