using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Горящий пол. Оставляют огненные пули врагов и огненные шары игрока, попавшие в стену или предмет.
/// Поджигает врагов, которые по нему идут (заманивайте их в огонь!).
/// Огонь врагов ранит и игрока. Ледяная магия гасит пламя → облако пара.
/// </summary>
public class FirePatch : MonoBehaviour
{
    public const float Radius = 0.5f;
    public const float Duration = 3f;
    const int MaxPatches = 24;

    static readonly List<FirePatch> all = new List<FirePatch>();

    bool hurtsPlayer;
    float age;
    SpriteRenderer sr;
    Sprite[] frames;

    public static void Spawn(Vector2 at, bool hurtsPlayer)
    {
        // В воду огонь не падает — шипит паром; масло, наоборот, вспыхивает
        if (FloorPool.BlocksFire(at))
        {
            CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.steam : null, at, 1f);
            return;
        }
        FloorPool.ApplyElement(at, Radius * 0.5f, Element.Fire, !hurtsPlayer);
        if (all.Count >= MaxPatches) return;
        foreach (var p in all)
            if ((p.Position - at).sqrMagnitude < Radius * Radius) { p.age = 0f; p.hurtsPlayer |= hurtsPlayer; return; }

        var fx = CombatFx.Instance;
        var go = new GameObject("FirePatch");
        go.transform.position = at;
        var patch = go.AddComponent<FirePatch>();
        patch.hurtsPlayer = hurtsPlayer;
        patch.sr = go.AddComponent<SpriteRenderer>();
        patch.sr.sortingOrder = 1; // на полу, под персонажами
        if (fx != null)
        {
            patch.frames = fx.firePatch;
            patch.sr.sharedMaterial = fx.spriteMaterial;
        }
        all.Add(patch);
    }

    /// <summary>Гасит пламя в радиусе (ледяная магия). Возвращает true, если что-то погасло.</summary>
    public static bool Extinguish(Vector2 at, float radius)
    {
        bool any = false;
        for (int i = all.Count - 1; i >= 0; i--)
        {
            var p = all[i];
            if ((p.Position - at).sqrMagnitude > (radius + Radius) * (radius + Radius)) continue;
            CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.steam : null, p.Position, 1.5f);
            // Растаявший огонь оставляет лужу — её можно заморозить или ударить молнией
            FloorPool.Spawn(p.Position, FloorPool.Liquid.Water, 0.7f, 14f);
            Destroy(p.gameObject);
            any = true;
        }
        if (any) Sfx.Play("sizzle", 0.8f);
        return any;
    }

    Vector2 Position => transform.position;

    void OnDestroy() => all.Remove(this);

    void Update()
    {
        age += Time.deltaTime;
        if (age >= Duration) { Destroy(gameObject); return; }

        if (frames != null && frames.Length > 0)
            sr.sprite = frames[Mathf.FloorToInt(age * 8f) % frames.Length];
        sr.color = new Color(1f, 1f, 1f, age > Duration - 0.5f ? (Duration - age) * 2f : 1f);

        foreach (var e in Enemy.All)
            if (e.IsAlive && (e.transform.position - transform.position).sqrMagnitude <= Radius * Radius)
                e.SetStatus(Element.Fire, 1.5f);

        var player = PlayerHealth.Instance;
        if (hurtsPlayer && player != null && !player.IsDead
            && ((Vector2)player.transform.position - Position).sqrMagnitude <= Radius * Radius)
            player.TakeHit(1, Vector2.zero, 0f);
    }
}
