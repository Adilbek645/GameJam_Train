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

    void Awake() => cam = GetComponent<Camera>();

    void LateUpdate()
    {
        if (target == null) return;

        Vector3 p = transform.position;
        Vector3 goal = new Vector3(target.position.x, target.position.y, p.z);
        p = Vector3.Lerp(p, goal, 1f - Mathf.Exp(-smoothing * Time.deltaTime));

        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        p.x = ClampAxis(p.x, minBounds.x, maxBounds.x, halfW);
        p.y = ClampAxis(p.y, minBounds.y, maxBounds.y, halfH);

        p.x = Mathf.Round(p.x * pixelsPerUnit) / pixelsPerUnit;
        p.y = Mathf.Round(p.y * pixelsPerUnit) / pixelsPerUnit;
        transform.position = p;
    }

    static float ClampAxis(float v, float min, float max, float half)
    {
        if (max - min <= half * 2f) return (min + max) * 0.5f;
        return Mathf.Clamp(v, min + half, max - half);
    }
}
