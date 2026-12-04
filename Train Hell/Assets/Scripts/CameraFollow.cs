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

    Camera cam;
    static float shakeStrength, shakeTimer;

    /// <summary>Тряска экрана: сила в юнитах, длительность в секундах.</summary>
    public static void Shake(float strength, float duration)
    {
        strength *= GameSettings.ScreenShake; // сила тряски из настроек (0 — выключена)
        shakeStrength = Mathf.Max(shakeStrength, strength);
        shakeTimer = Mathf.Max(shakeTimer, duration);
    }

    Vector3 smoothPos;

    /// <summary>Добавочный сдвиг кадра (покачивание вагона на стыках рельсов).</summary>
    public static Vector2 RideOffset;

    void Awake()
    {
        cam = GetComponent<Camera>();
        smoothPos = transform.position;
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
        if (shakeTimer > 0f)
        {
            shakeTimer -= Time.unscaledDeltaTime;
            shake = (Vector3)(Random.insideUnitCircle * shakeStrength);
            if (shakeTimer <= 0f) shakeStrength = 0f;
        }

        // Плавная позиция хранится без тряски, на экран идёт с тряской и снапом к пикселям
        smoothPos = p;
        Vector3 shown = p + shake + (Vector3)RideOffset;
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
