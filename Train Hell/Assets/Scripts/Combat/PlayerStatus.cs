using UnityEngine;

/// <summary>
/// Что стихии врагов делают с магом после попадания:
///   Лёд — замедление, Молния — пара секунд без магии, Огонь — под ногами загорается пол (надо уходить).
/// </summary>
public class PlayerStatus : MonoBehaviour
{
    public static PlayerStatus Instance { get; private set; }

    [Tooltip("Множитель скорости при замедлении льдом")]
    [Range(0.1f, 1f)] public float slowMultiplier = 0.55f;
    public float slowTime = 1.8f;
    [Tooltip("Секунд без магии после удара молнией")]
    public float silenceTime = 0.7f;

    float slowTimer, silenceTimer;
    SpriteRenderer sr;

    public float SpeedMultiplier => slowTimer > 0f ? slowMultiplier : 1f;
    public bool Silenced => silenceTimer > 0f;

    void Awake()
    {
        Instance = this;
        sr = GetComponentInChildren<SpriteRenderer>();
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Вызывается после того, как игрок получил урон стихией.</summary>
    public static void ApplyHit(Element element, Vector2 at)
    {
        switch (element)
        {
            case Element.Fire:
                if (PlayerHealth.Instance != null) FirePatch.Spawn(PlayerHealth.Instance.transform.position, true);
                break;
            case Element.Ice:
                if (Instance != null) Instance.slowTimer = Instance.slowTime;
                break;
            case Element.Lightning:
                if (Instance != null) Instance.silenceTimer = Instance.silenceTime;
                break;
        }
    }

    void Update()
    {
        slowTimer -= Time.deltaTime;
        silenceTimer -= Time.deltaTime;
        if (sr == null || (PlayerHealth.Instance != null && PlayerHealth.Instance.IsDead)) return;
        sr.color = Silenced ? Color.Lerp(Color.white, Elements.Tint(Element.Lightning), 0.6f)
                 : slowTimer > 0f ? Color.Lerp(Color.white, Elements.Tint(Element.Ice), 0.6f)
                 : Color.white;
    }
}
