using UnityEngine;

public enum EnemyMovement
{
    [Tooltip("Идёт прямо на игрока")] Chase,
    [Tooltip("Держит дистанцию и кружит вокруг игрока")] KeepDistance,
    [Tooltip("Бежит на игрока зигзагом, толкается со стаей")] Swarm,
    [Tooltip("Бродит по вагону, не подходя слишком близко")] Wander,
}

public enum EnemyAttack
{
    None,
    [Tooltip("Веер пуль в сторону игрока (1 пуля + несколько залпов = прицельная очередь)")] Fan,
    [Tooltip("Кольцо пуль во все стороны")] Ring,
    [Tooltip("Вращающаяся спираль пуль")] Spiral,
    [Tooltip("Рывок в игрока, урон касанием")] Dash,
}

/// <summary>
/// Описание врага: внешний вид, характеристики, поведение и атака.
/// Все числа баланса врагов — здесь (ассеты в Assets/Enemies).
/// </summary>
[CreateAssetMenu(menuName = "Train Hell/Враг", fileName = "NewEnemy")]
public class EnemyDefinition : ScriptableObject
{
    [Header("Описание")]
    public string displayName = "Враг";

    [Header("Анимация")]
    public Sprite[] walkFrames;
    [Tooltip("0 — замах, 1 — выстрел/выпад")]
    public Sprite[] attackFrames;
    [Tooltip("0 — белый силуэт (используется и как вспышка при попадании)")]
    public Sprite[] deathFrames;
    public float walkFps = 8f;
    public float deathFps = 12f;

    [Header("Тело")]
    public float maxHealth = 20f;
    [Tooltip("Летает над мебелью (сквозь предметы, но не сквозь стены)")]
    public bool flying;
    [Tooltip("Радиус тела в юнитах")]
    public float bodyRadius = 0.32f;
    [Tooltip("Сердец урона при касании (0 — не ранит касанием)")]
    public int contactDamage = 0;
    [Tooltip("Насколько сильно отлетает от попаданий (0 — не отлетает)")]
    public float knockbackScale = 1f;

    [Header("Движение")]
    public EnemyMovement movement = EnemyMovement.Chase;
    [Tooltip("Юнитов в секунду")]
    public float moveSpeed = 2f;
    [Tooltip("Для KeepDistance / Wander: желаемая дистанция до игрока")]
    public float preferredDistance = 4f;
    [Tooltip("Доля скорости во время стрельбы")]
    [Range(0f, 1f)] public float moveWhileAttacking = 0.2f;

    [Header("Атака")]
    public EnemyAttack attack = EnemyAttack.Fan;
    [Tooltip("Начинает атаку, если игрок ближе этого")]
    public float attackRange = 7f;
    [Tooltip("Секунд между атаками (±20% случайно)")]
    public float attackCooldown = 2f;
    [Tooltip("Замах перед атакой — время игроку среагировать")]
    public float windupTime = 0.5f;

    [Header("Пули (Fan / Ring / Spiral)")]
    public Sprite bulletSprite;
    public bool bulletRotates;
    public float bulletSpeed = 4f;
    [Tooltip("Радиус пули в юнитах")]
    public float bulletRadius = 0.15f;
    public int bulletDamage = 1;
    [Tooltip("Пуль в одном залпе (для Spiral — число рукавов)")]
    public int bulletsPerVolley = 3;
    [Tooltip("Залпов за атаку")]
    public int volleys = 1;
    [Tooltip("Пауза между залпами")]
    public float volleyInterval = 0.15f;
    [Tooltip("Fan: ширина веера в градусах")]
    public float spreadAngle = 40f;
    [Tooltip("Случайное отклонение каждой пули")]
    public float inaccuracy = 0f;
    [Tooltip("Ring: поворот каждого следующего кольца, Spiral: градусов в секунду")]
    public float rotationStep = 15f;

    [Header("Рывок (Dash)")]
    public float dashSpeed = 10f;
    public float dashDuration = 0.3f;
}
