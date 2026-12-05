using UnityEngine;

/// <summary>
/// Данные заклинания-снаряда. Все числа для баланса — здесь (ассет в Assets/Spells).
/// </summary>
[CreateAssetMenu(menuName = "Train Hell/Заклинание (снаряд)", fileName = "NewSpell")]
public class SpellDefinition : ScriptableObject
{
    [Header("Описание")]
    public string displayName = "Святая пуля";
    [TextArea] public string description = "Выпускает сгусток святого света в сторону курсора.";
    public Sprite icon;
    [Tooltip("Школа магии: огонь/лёд/молния вешают статус, вторая стихия поверх даёт реакцию (см. ElementReactions)")]
    public Element element = Element.Holy;

    [Header("Стрельба")]
    [Tooltip("Секунд между выстрелами")]
    public float cooldown = 0.25f;
    [Tooltip("Мана за выстрел (0 — автоматически: 16 маны в секунду непрерывной стрельбы)")]
    public float manaCost = 0f;
    [Tooltip("Снарядов за выстрел")]
    public int projectileCount = 1;
    [Tooltip("Разброс веера в градусах (между крайними снарядами)")]
    public float spreadAngle = 12f;
    [Tooltip("Случайное отклонение каждого снаряда, градусы")]
    public float inaccuracy = 2f;

    [Header("Снаряд")]
    public Projectile projectilePrefab;
    public float damage = 10f;
    [Tooltip("Юнитов (тайлов) в секунду")]
    public float speed = 12f;
    [Tooltip("Секунд до исчезновения")]
    public float lifetime = 1.2f;
    [Tooltip("Радиус попадания в юнитах")]
    public float hitRadius = 0.2f;
    [Tooltip("Сколько целей пробивает насквозь (0 — исчезает на первой)")]
    public int pierce = 0;
    [Tooltip("Отталкивание цели")]
    public float knockback = 2f;
    public float scale = 1f;

    [Header("Анимация")]
    public Sprite[] spawnFrames;
    public Sprite[] loopFrames;
    public Sprite[] impactFrames;
    public float spawnFps = 20f;
    public float loopFps = 16f;
    public float impactFps = 18f;
}
