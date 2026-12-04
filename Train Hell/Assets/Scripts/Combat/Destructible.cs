using UnityEngine;

/// <summary>
/// Разрушаемый предмет (ящик, бочка): мигает от попаданий, при поломке меняет спрайт или исчезает.
/// </summary>
public class Destructible : MonoBehaviour, IDamageable
{
    public float maxHealth = 30f;
    [Tooltip("Спрайт обломков. Пусто — предмет исчезает")]
    public Sprite brokenSprite;
    public float flashTime = 0.08f;

    float health;
    float flashTimer;
    Vector3 basePos;
    SpriteRenderer sr;
    Collider2D col;

    void Awake()
    {
        health = maxHealth;
        sr = GetComponent<SpriteRenderer>();
        col = GetComponent<Collider2D>();
        basePos = transform.position;
    }

    public void TakeDamage(float amount, Vector2 hitDirection, float knockback)
    {
        if (health <= 0f) return;
        health -= amount;
        flashTimer = flashTime;
        if (health <= 0f) Break();
    }

    void Break()
    {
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
