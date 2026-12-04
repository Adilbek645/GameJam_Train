using UnityEngine;

/// <summary>Проигрывает кадры один раз и уничтожает объект (вспышки, попадания).</summary>
[RequireComponent(typeof(SpriteRenderer))]
public class OneShotAnimation : MonoBehaviour
{
    public Sprite[] frames;
    public float fps = 18f;

    SpriteRenderer sr;
    float t;

    public static OneShotAnimation Spawn(Sprite[] frames, float fps, Vector3 position, Quaternion rotation,
                                         float scale, Material material, int sortingOrder)
    {
        if (frames == null || frames.Length == 0) return null;
        var go = new GameObject("VFX");
        go.transform.SetPositionAndRotation(position, rotation);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        if (material != null) sr.sharedMaterial = material;
        sr.sortingOrder = sortingOrder;
        sr.sprite = frames[0];
        var anim = go.AddComponent<OneShotAnimation>();
        anim.frames = frames;
        anim.fps = fps;
        return anim;
    }

    void Awake() => sr = GetComponent<SpriteRenderer>();

    void Update()
    {
        t += Time.deltaTime;
        int i = Mathf.FloorToInt(t * fps);
        if (frames == null || i >= frames.Length) { Destroy(gameObject); return; }
        sr.sprite = frames[i];
    }
}
