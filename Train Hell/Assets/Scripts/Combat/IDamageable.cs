using UnityEngine;

/// <summary>Всё, что может получать урон от заклинаний: враги, ящики, бочки.</summary>
public interface IDamageable
{
    void TakeDamage(float amount, Vector2 hitDirection, float knockback);
}

/// <summary>
/// Часть окружения, которая реагирует на стихию попавшего в неё снаряда (паровой клапан и т.п.).
/// byPlayer — заклинание мага (иначе пуля врага).
/// </summary>
public interface IElementReceiver
{
    void ReceiveElement(Element element, Vector2 direction, bool byPlayer);
}
