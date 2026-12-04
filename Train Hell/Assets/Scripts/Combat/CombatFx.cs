using UnityEngine;

/// <summary>
/// Общие кадры эффектов боя (реакции стихий, искры, горящий пол, барьер).
/// Лежит в Assets/Resources/CombatFx.asset, создаётся Train Hell → Настроить магию и защиту.
/// </summary>
[CreateAssetMenu(menuName = "Train Hell/Эффекты боя", fileName = "CombatFx")]
public class CombatFx : ScriptableObject
{
    public Material spriteMaterial;
    public Sprite[] sparks;
    public Sprite[] steam;
    public Sprite[] explosion;
    public Sprite[] shatter;
    public Sprite[] smoke;
    public Sprite[] lightning;
    public Sprite[] firePatch;
    public Sprite barrier;
    public float fps = 14f;

    static CombatFx instance;
    static bool loaded;

    public static CombatFx Instance
    {
        get
        {
            if (!loaded) { instance = Resources.Load<CombatFx>("CombatFx"); loaded = true; }
            return instance;
        }
    }

    /// <summary>Проиграть эффект один раз (ничего не делает, если кадров нет).</summary>
    public static void Play(Sprite[] frames, Vector2 at, float scale = 1f, float angle = 0f)
    {
        var fx = Instance;
        if (fx == null || frames == null || frames.Length == 0) return;
        OneShotAnimation.Spawn(frames, fx.fps, at, Quaternion.Euler(0f, 0f, angle), scale, fx.spriteMaterial, 30);
    }
}
