using UnityEngine;

/// <summary>Всё, что может получать урон от заклинаний: враги, ящики, бочки.</summary>
public interface IDamageable
{
    void TakeDamage(float amount, Vector2 hitDirection, float knockback);
}
