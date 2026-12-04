using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Надёжные стены вагона: невидимые BoxCollider2D вокруг пола, не зависящие от формы спрайтов тайлов.
/// В правой стене — проём двери, он открывается вместе с WagonExit после зачистки.
/// Страховка: если мага или наземного врага всё же вытолкнет за границы (отбрасывание, рывок),
/// его возвращает на пол.
/// Ставится сам в каждый вагон из TrainRoute при загрузке сцены; можно добавить и вручную, чтобы поправить границы.
/// </summary>
public class WagonBounds : MonoBehaviour
{
    [Tooltip("Пол вагона в мировых координатах (куда можно ставить ноги)")]
    public Rect area = new Rect(1f, 1f, 30f, 8f);
    [Tooltip("Проём двери в правой стене: от Y до Y")]
    public Vector2 doorRange = new Vector2(4f, 6f);
    [Tooltip("Толщина невидимых стен")]
    public float thickness = 2f;
    [Tooltip("На сколько можно вылезти за границу, прежде чем вернёт обратно")]
    public float rescueMargin = 0.35f;

    BoxCollider2D doorCollider;
    bool doorOpen;
    Rigidbody2D playerBody;

    // ---------- автоустановка ----------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void InstallForFirstScene()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        EnsureFor(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => EnsureFor(scene);

    static void EnsureFor(Scene scene)
    {
        if (System.Array.IndexOf(TrainRoute.Scenes, scene.name) < 0) return;
        foreach (var root in scene.GetRootGameObjects())
            if (root.GetComponentInChildren<WagonBounds>() != null) return;

        var go = new GameObject("WagonBounds");
        SceneManager.MoveGameObjectToScene(go, scene);
        var b = go.AddComponent<WagonBounds>();
        // У зимнего вагона торцевые стены тонкие (6 px), у остальных — во всю клетку
        float side = scene.name == "Wagon_Winter" ? 0.375f : 1f;
        b.area = new Rect(side, 1f, 32f - side * 2f, 8f);

        var exit = Object.FindAnyObjectByType<WagonExit>();
        if (exit != null && exit.doorCells != null && exit.doorCells.Length > 0)
        {
            int min = int.MaxValue, max = int.MinValue;
            foreach (var c in exit.doorCells) { min = Mathf.Min(min, c.y); max = Mathf.Max(max, c.y); }
            b.doorRange = new Vector2(min, max + 1);
        }
        b.Build();
    }

    // ---------- стены ----------
    bool built;

    void Start() => Build();

    void OnEnable() => WagonExit.Opened += OpenDoor;
    void OnDisable() => WagonExit.Opened -= OpenDoor;

    public void Build()
    {
        if (built) return;
        built = true;
        float t = thickness;
        float midX = area.center.x, midY = area.center.y;
        float w = area.width + t * 2f, h = area.height + t * 2f;

        Box("Bottom", new Vector2(midX, area.yMin - t * 0.5f), new Vector2(w, t));
        Box("Top", new Vector2(midX, area.yMax + t * 0.5f), new Vector2(w, t));
        Box("Left", new Vector2(area.xMin - t * 0.5f, midY), new Vector2(t, h));

        // Правая стена: ниже двери, выше двери и сама дверь
        float rx = area.xMax + t * 0.5f;
        float bottom = area.yMin - t, top = area.yMax + t;
        float d0 = Mathf.Clamp(doorRange.x, bottom, top), d1 = Mathf.Clamp(doorRange.y, bottom, top);
        if (d0 > bottom) Box("RightLow", new Vector2(rx, (bottom + d0) * 0.5f), new Vector2(t, d0 - bottom));
        if (top > d1) Box("RightHigh", new Vector2(rx, (d1 + top) * 0.5f), new Vector2(t, top - d1));
        if (d1 > d0) doorCollider = Box("Door", new Vector2(rx, (d0 + d1) * 0.5f), new Vector2(t, d1 - d0));

        var exit = Object.FindAnyObjectByType<WagonExit>();
        if (exit != null && exit.IsOpen) OpenDoor();
    }

    BoxCollider2D Box(string name, Vector2 center, Vector2 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.position = center;
        var box = go.AddComponent<BoxCollider2D>();
        box.size = size;
        return box;
    }

    void OpenDoor()
    {
        doorOpen = true;
        if (doorCollider != null) doorCollider.enabled = false;
    }

    // ---------- страховка ----------
    void FixedUpdate()
    {
        if (playerBody == null && PlayerHealth.Instance != null)
            playerBody = PlayerHealth.Instance.GetComponent<Rigidbody2D>();
        if (playerBody != null) Rescue(playerBody, true);

        foreach (var e in Enemy.All)
        {
            if (e == null || e.Definition == null || e.Definition.flying) continue;
            var rb = e.GetComponent<Rigidbody2D>();
            if (rb != null) Rescue(rb, false);
        }
    }

    void Rescue(Rigidbody2D rb, bool isPlayer)
    {
        Vector2 p = rb.position;
        float m = rescueMargin;
        bool inDoorway = isPlayer && doorOpen && p.y >= doorRange.x - m && p.y <= doorRange.y + m;
        float maxX = inDoorway ? area.xMax + thickness : area.xMax + m;

        if (p.x >= area.xMin - m && p.x <= maxX && p.y >= area.yMin - m && p.y <= area.yMax + m) return;

        p.x = Mathf.Clamp(p.x, area.xMin + 0.1f, inDoorway ? maxX : area.xMax - 0.1f);
        p.y = Mathf.Clamp(p.y, area.yMin + 0.1f, area.yMax - 0.5f);
        rb.position = p;
        rb.linearVelocity = Vector2.zero;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.8f);
        Gizmos.DrawWireCube(area.center, area.size);
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.9f);
        Gizmos.DrawLine(new Vector3(area.xMax, doorRange.x), new Vector3(area.xMax, doorRange.y));
    }
}
