using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Комбинации пяти школ магии. Огонь, лёд и молния вешают на врага статус (подсветка цветом),
/// следующее заклинание другой стихии поверх статуса вызывает реакцию:
///
///   Огонь + Лёд     → ПАР:     облако урона вокруг цели, всех в нём оглушает
///   Огонь + Молния  → ВЗРЫВ:   большой урон по области, ломает ящики и бочки рядом
///   Лёд + Молния    → РАСКОЛ:  тройной урон по одной цели
///   Ветер + статус  → ВИХРЬ:   разносит статус цели на всех врагов вокруг
///   Свет + статус   → КАРА:    снимает статус и наносит большой урон
///
/// Сами по себе: огонь жжёт со временем, лёд замедляет, молния бьёт соседа,
/// ветер сильно отбрасывает, свет просто сильный (×1.5 по теням).
/// Все числа баланса реакций — здесь.
/// </summary>
public static class ElementReactions
{
    // --- статусы ---
    public const float StatusDuration = 3f;
    public const float BurnTickInterval = 0.5f;
    public const float BurnDamagePerTick = 2f;
    public const float ChillSpeedMultiplier = 0.5f;
    // --- молния сама по себе ---
    public const float ChainRadius = 3f;
    public const float ChainDamageFraction = 0.6f;
    // --- реакции ---
    public const float SteamRadius = 1.8f, SteamDamage = 12f, SteamStun = 1.2f;
    public const float ExplosionRadius = 2.2f, ExplosionDamage = 25f, ExplosionKnockback = 6f, ExplosionPropDamage = 40f;
    public const float ShatterMultiplier = 3f, ShatterBonus = 10f;
    public const float GustRadius = 3f;
    public const float SmiteBonus = 20f;

    static readonly List<Enemy> buffer = new List<Enemy>();
    static readonly Collider2D[] propHits = new Collider2D[16];

    public static void ApplyHit(Enemy target, Element element, float damage, Vector2 direction, float knockback)
    {
        if (target == null || !target.IsAlive) return;
        damage *= target.DamageMultiplier(element);
        Element status = target.Status;
        Vector2 at = target.Center;

        // ---------- реакции ----------
        if (IsPair(status, element, Element.Fire, Element.Ice))
        {
            target.ClearStatus();
            target.TakeDamage(damage, direction, knockback);
            Announce("Пар!", at, Element.Ice);
            Sfx.Play(SfxId.Steam, at);
            Feedback.Impact(Feedback.Tier.Medium);
            Fx(f => f.steam, at, 2.2f);
            foreach (var e in EnemiesAround(at, SteamRadius))
            {
                e.TakeDamage(SteamDamage, Vector2.zero, 0f);
                e.Stun(SteamStun);
            }
            return;
        }
        if (IsPair(status, element, Element.Fire, Element.Lightning))
        {
            target.ClearStatus();
            target.TakeDamage(damage, direction, knockback);
            Explosion(at, ExplosionRadius, ExplosionDamage);
            Announce("Взрыв!", at, Element.Fire);
            return;
        }
        if (IsPair(status, element, Element.Ice, Element.Lightning))
        {
            target.ClearStatus();
            target.TakeDamage(damage * ShatterMultiplier + ShatterBonus, direction, knockback);
            Announce("Раскол!", at, Element.Ice);
            Fx(f => f.shatter, at, 2f);
            Sfx.Play(SfxId.Shatter, at);
            Feedback.Impact(Feedback.Tier.Medium);
            return;
        }
        if (element == Element.Wind && IsStatus(status))
        {
            target.TakeDamage(damage, direction, knockback);
            foreach (var e in EnemiesAround(at, GustRadius))
                if (e != target) e.SetStatus(status, StatusDuration);
            Announce("Вихрь!", at, status);
            Fx(f => f.smoke, at, 2.5f);
            Sfx.Play(SfxId.Gust, at);
            Feedback.Impact(Feedback.Tier.Medium);
            return;
        }
        if (element == Element.Holy && IsStatus(status))
        {
            target.ClearStatus();
            target.TakeDamage(damage + SmiteBonus, direction, knockback);
            Announce("Кара!", at, Element.Holy);
            Sfx.Play(SfxId.Smite, at);
            Feedback.Impact(Feedback.Tier.Medium);
            Fx(f => f.sparks, at, 2f);
            return;
        }

        // ---------- одиночная стихия ----------
        target.TakeDamage(damage, direction, knockback);
        if (IsStatus(element)) target.SetStatus(element, StatusDuration);
        if (element == Element.Lightning) Chain(target, damage * ChainDamageFraction);
    }

    /// <summary>Взрыв: урон врагам и ломает предметы вокруг (окружение!).</summary>
    public static void Explosion(Vector2 at, float radius, float damage)
    {
        Fx(f => f.explosion, at, radius * 1.2f);
        Sfx.Play(SfxId.Explosion, at, 1f, false);
        Feedback.Impact(Feedback.Tier.Large);
        foreach (var e in EnemiesAround(at, radius))
            e.TakeDamage(damage, e.Center - at, ExplosionKnockback);

        int n = Physics2D.OverlapCircle(at, radius, ContactFilter2D.noFilter, propHits);
        for (int i = 0; i < n; i++)
        {
            var d = propHits[i] != null ? propHits[i].GetComponentInParent<Destructible>() : null;
            if (d != null) d.TakeElementalDamage(ExplosionPropDamage, Element.Fire, (Vector2)d.transform.position - at);
        }
    }

    static void Chain(Enemy from, float damage)
    {
        Enemy best = null;
        float bestDist = ChainRadius;
        foreach (var e in Enemy.All)
        {
            if (e == from || !e.IsAlive) continue;
            float d = Vector2.Distance(e.Center, from.Center);
            if (d < bestDist) { bestDist = d; best = e; }
        }
        if (best == null) return;
        Sfx.Play(SfxId.Zap, best.Center);

        Vector2 a = from.Center, b = best.Center;
        var fx = CombatFx.Instance;
        if (fx != null && fx.lightning != null && fx.lightning.Length > 0)
        {
            Vector2 d = b - a;
            var anim = OneShotAnimation.Spawn(fx.lightning, fx.fps * 1.5f, (a + b) * 0.5f,
                Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg), 1f, fx.spriteMaterial, 30);
            if (anim != null) anim.transform.localScale = new Vector3(d.magnitude, 1f, 1f);
        }
        best.TakeDamage(damage * best.DamageMultiplier(Element.Lightning), b - a, 0.5f);
        best.SetStatus(Element.Lightning, StatusDuration);
    }

    static bool IsStatus(Element e) => e == Element.Fire || e == Element.Ice || e == Element.Lightning;

    static bool IsPair(Element status, Element hit, Element a, Element b) =>
        (status == a && hit == b) || (status == b && hit == a);

    static List<Enemy> EnemiesAround(Vector2 at, float radius)
    {
        buffer.Clear();
        foreach (var e in Enemy.All)
            if (e.IsAlive && (e.Center - at).sqrMagnitude <= radius * radius) buffer.Add(e);
        return new List<Enemy>(buffer); // копия: урон может убить врага и изменить Enemy.All
    }

    static void Announce(string text, Vector2 at, Element color) => FloatingText.Show(text, at, Elements.Tint(color));

    static void Fx(System.Func<CombatFx, Sprite[]> pick, Vector2 at, float scale)
    {
        var fx = CombatFx.Instance;
        if (fx != null) CombatFx.Play(pick(fx), at, scale);
    }
}
