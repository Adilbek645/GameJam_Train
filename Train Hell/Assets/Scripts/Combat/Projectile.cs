using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Снаряд заклинания. Летит прямо, проверяет попадания CircleCast'ом (не зависит от настроек физики),
/// бьёт IDamageable, гаснет о стены и предметы с коллизией.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class Projectile : MonoBehaviour
{
    const float FirePatchChance = 0.5f;

    SpellDefinition spell;
    Transform owner;
    Vector2 direction;
    float age;
    int hitsLeft;
    bool spawnDone;
    SpriteRenderer sr;
    readonly HashSet<Collider2D> alreadyHit = new HashSet<Collider2D>();
    static readonly RaycastHit2D[] hitBuffer = new RaycastHit2D[16];
    static readonly ContactFilter2D AllContacts = ContactFilter2D.noFilter;

    public void Launch(SpellDefinition def, Vector2 dir, Transform shooter)
    {
        spell = def;
        owner = shooter;
        direction = dir.normalized;
        hitsLeft = def.pierce + 1;
        transform.right = direction;
        transform.localScale = Vector3.one * def.scale;
        sr = GetComponent<SpriteRenderer>();
        spawnDone = def.spawnFrames == null || def.spawnFrames.Length == 0;
        UpdateSprite();
    }

    void Update()
    {
        if (spell == null) return;
        float dt = Time.deltaTime;
        age += dt;

        float distance = spell.speed * dt;
        Vector2 pos = transform.position;
        int n = Physics2D.CircleCast(pos, spell.hitRadius * spell.scale, direction, AllContacts, hitBuffer, distance);

        // Ближайшие попадания — первыми
        System.Array.Sort(hitBuffer, 0, n, HitComparer.Instance);
        for (int i = 0; i < n; i++)
        {
            var hit = hitBuffer[i];
            var col = hit.collider;
            if (col == null || alreadyHit.Contains(col)) continue;
            // Триггеры пропускаем, кроме тел летающих врагов (у них тело — триггер)
            if (col.isTrigger && col.GetComponentInParent<IDamageable>() == null) continue;
            if (owner != null && col.transform.IsChildOf(owner)) continue;

            alreadyHit.Add(col);
            Vector2 hitPoint = hit.distance > 0f ? pos + direction * hit.distance : pos;
            var target = col.GetComponentInParent<IDamageable>();
            if (target != null)
            {
                // Стихии: враги получают статусы и реакции, деревянные предметы горят
                if (target is Enemy enemy) enemy.TakeSpellHit(spell, direction);
                else if (target is Destructible prop) prop.TakeElementalDamage(spell.damage, spell.element, direction);
                else target.TakeDamage(spell.damage, direction, spell.knockback);
                hitsLeft--;
                if (hitsLeft > 0) continue;
            }
            // Клапаны и прочее окружение реагируют на стихию
            var receiver = col.GetComponentInParent<IElementReceiver>();
            if (receiver != null) receiver.ReceiveElement(spell.element, direction, true);
            // Огненный шар, разбившийся о стену или предмет, поджигает пол (горит только для врагов)
            if (spell.element == Element.Fire && !(target is Enemy) && Random.value < FirePatchChance)
                FirePatch.Spawn(hitPoint - direction * 0.3f, false);
            Explode(hitPoint);
            return;
        }

        // Ледяная магия гасит горящий пол по пути
        if (spell.element == Element.Ice) FirePatch.Extinguish(pos, spell.hitRadius * spell.scale);
        // Лужи под снарядом: молния бьёт током, лёд замораживает, огонь испаряет воду и поджигает масло
        FloorPool.ApplyElement(pos, spell.hitRadius * spell.scale, spell.element, true);

        transform.position = pos + direction * distance;
        if (age >= spell.lifetime) { Explode(transform.position); return; }
        UpdateSprite();
    }

    void OnDrawGizmos()
    {
        if (spell == null) return;
        Gizmos.color = new Color(0.4f, 1f, 0.6f, 0.9f);
        Gizmos.DrawWireSphere(transform.position, spell.hitRadius * spell.scale);
    }

    void UpdateSprite()
    {
        if (!spawnDone)
        {
            int si = Mathf.FloorToInt(age * spell.spawnFps);
            if (si < spell.spawnFrames.Length) { sr.sprite = spell.spawnFrames[si]; return; }
            spawnDone = true;
        }
        var loop = spell.loopFrames;
        if (loop == null || loop.Length == 0) return;
        sr.sprite = loop[Mathf.FloorToInt(age * spell.loopFps) % loop.Length];
    }

    void Explode(Vector3 at)
    {
        FloorPool.ApplyElement(at, 0.4f, spell.element, true);
        OneShotAnimation.Spawn(spell.impactFrames, spell.impactFps, at, Quaternion.identity,
                               spell.scale, sr.sharedMaterial, sr.sortingOrder);
        Destroy(gameObject);
    }

    class HitComparer : IComparer<RaycastHit2D>
    {
        public static readonly HitComparer Instance = new HitComparer();
        public int Compare(RaycastHit2D a, RaycastHit2D b) => a.distance.CompareTo(b.distance);
    }
}
