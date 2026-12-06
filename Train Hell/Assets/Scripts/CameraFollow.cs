using UnityEngine;

/// <summary>
/// Камера следует за целью, не выходит за границы вагона и прилипает к пиксельной сетке.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    public Transform target;
    public float smoothing = 10f;
    [Tooltip("Границы вагона в мировых координатах")]
    public Vector2 minBounds = new Vector2(0f, 0f);
    public Vector2 maxBounds = new Vector2(32f, 11f);
    public int pixelsPerUnit = 16;

    [Tooltip("Смещение камеры при максимальной тряске, юниты")]
    public float maxShakeOffset = 0.35f;
    [Tooltip("Сколько «травмы» уходит за секунду реального времени")]
    public float traumaDecay = 1.8f;

    Camera cam;
    static float trauma;
    float noiseTime;

    /// <summary>
    /// Добавить тряски (0..1). Удары складываются, а не сбрасывают друг друга.
    /// Удары в бою зовут её через Feedback.Impact (там же стоп-кадр).
    /// </summary>
    public static void AddTrauma(float amount) => trauma = Mathf.Clamp01(trauma + amount);

    /// <summary>Старый вызов: сила в юнитах (длительность теперь задаёт затухание).</summary>
    public static void Shake(float strength, float duration) => AddTrauma(strength * 2.5f);

    Vector3 smoothPos;

    /// <summary>Добавочный сдвиг кадра (покачивание вагона на стыках рельсов).</summary>
    public static Vector2 RideOffset;

    static Vector2 kick;

    /// <summary>
    /// Толчок кадра в сторону (отдача выстрела: против прицела). Не тряска — один сдвиг, который быстро
    /// возвращается. Складывается, но не больше 0.25 юнита; 0 в настройках тряски — без толчка.
    /// </summary>
    public static void Kick(Vector2 direction, float amount)
    {
        kick = Vector2.ClampMagnitude(kick + direction.normalized * amount, 0.25f);
    }

    void Awake()
    {
        cam = GetComponent<Camera>();
        smoothPos = transform.position;
        trauma = 0f;
        kick = Vector2.zero;
    }

    void LateUpdate()
    {
        if (target == null) return;

        Vector3 p = smoothPos;
        Vector3 goal = new Vector3(target.position.x, target.position.y, p.z);
        p = Vector3.Lerp(p, goal, 1f - Mathf.Exp(-smoothing * Time.deltaTime));

        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        p.x = ClampAxis(p.x, minBounds.x, maxBounds.x, halfW);
        p.y = ClampAxis(p.y, minBounds.y, maxBounds.y, halfH);

        Vector3 shake = Vector3.zero;
        if (trauma > 0f)
        {
            // Реальное время: во время стоп-кадра тряска продолжает затухать, а не замирает со сдвигом.
            // Шум Перлина вместо случайного сдвига каждый кадр — плавно, без «дребезга».
            // Сила линейна от травмы: из-за снапа к пикселям квадратичная прятала бы слабые удары.
            float dt = Time.unscaledDeltaTime;
            trauma = Mathf.Max(0f, trauma - traumaDecay * dt);
            noiseTime += dt * 25f;
            float s = trauma * maxShakeOffset * GameSettings.ScreenShake; // 0 в настройках — без тряски
            shake = new Vector3((Mathf.PerlinNoise(noiseTime, 0.3f) - 0.5f) * 2f * s,
                                (Mathf.PerlinNoise(0.7f, noiseTime) - 0.5f) * 2f * s, 0f);
        }

        // Плавная позиция хранится без тряски, на экран идёт с тряской и снапом к пикселям
        smoothPos = p;
        kick *= Mathf.Exp(-18f * Time.unscaledDeltaTime);
        Vector3 shown = p + shake + (Vector3)RideOffset + (Vector3)(kick * GameSettings.ScreenShake);
        shown.x = Mathf.Round(shown.x * pixelsPerUnit) / pixelsPerUnit;
        shown.y = Mathf.Round(shown.y * pixelsPerUnit) / pixelsPerUnit;
        transform.position = shown;
    }

    static float ClampAxis(float v, float min, float max, float half)
    {
        if (max - min <= half * 2f) return (min + max) * 0.5f;
        return Mathf.Clamp(v, min + half, max - half);
    }
}
