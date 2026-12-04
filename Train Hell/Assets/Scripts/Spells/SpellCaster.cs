using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Стрельба заклинаниями. Зажата ЛКМ — стреляет в курсор.
/// Геймпад: отклонить правый стик — стреляет в его сторону.
/// Все заклинания из списка стреляют одновременно, каждое по своему кулдауну.
/// </summary>
public class SpellCaster : MonoBehaviour
{
    public List<SpellDefinition> spells = new List<SpellDefinition>();
    [Tooltip("Откуда вылетают снаряды относительно ступней мага")]
    public Vector2 castOrigin = new Vector2(0f, 0.5f);
    [Tooltip("Насколько впереди мага появляется снаряд")]
    public float muzzleDistance = 0.45f;
    public int projectileSortingOrder = 10;

    PlayerController player;
    Camera cam;
    InputAction attackAction;
    bool ownsAction;
    readonly Dictionary<SpellDefinition, float> cooldowns = new Dictionary<SpellDefinition, float>();

    void Awake()
    {
        player = GetComponent<PlayerController>();
        cam = Camera.main;
        attackAction = InputSystem.actions != null ? InputSystem.actions.FindAction("Player/Attack") : null;
        if (attackAction == null)
        {
            ownsAction = true;
            attackAction = new InputAction("Attack", InputActionType.Button, "<Mouse>/leftButton");
            attackAction.AddBinding("<Gamepad>/rightTrigger");
        }
    }

    void OnEnable() => attackAction.Enable();
    void OnDisable() { if (ownsAction) attackAction.Disable(); }

    void Update()
    {
        Vector2 origin = (Vector2)transform.position + castOrigin;
        bool wantsFire = TryGetAim(origin, out Vector2 aim);

        foreach (var spell in spells)
        {
            if (spell == null) continue;
            cooldowns.TryGetValue(spell, out float cd);
            cd -= Time.deltaTime;
            if (wantsFire && cd <= 0f)
            {
                Cast(spell, origin, aim);
                cd = spell.cooldown;
            }
            cooldowns[spell] = Mathf.Max(cd, -0.1f);
        }
    }

    bool TryGetAim(Vector2 origin, out Vector2 aim)
    {
        aim = Vector2.right;

        var pad = Gamepad.current;
        if (pad != null)
        {
            Vector2 stick = pad.rightStick.ReadValue();
            if (stick.sqrMagnitude > 0.25f) { aim = stick.normalized; return true; }
        }

        if (Mouse.current != null && cam != null)
        {
            Vector2 mouse = cam.ScreenToWorldPoint(Mouse.current.position.ReadValue());
            Vector2 d = mouse - origin;
            if (d.sqrMagnitude > 0.0001f) aim = d.normalized;
        }
        else if (player != null && player.FacingLeft) aim = Vector2.left;

        return attackAction.IsPressed();
    }

    public void Cast(SpellDefinition spell, Vector2 origin, Vector2 aim)
    {
        if (spell.projectilePrefab == null) { Debug.LogWarning($"У заклинания {spell.name} нет префаба снаряда"); return; }

        int count = Mathf.Max(1, spell.projectileCount);
        float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0.5f : i / (float)(count - 1);
            float angle = baseAngle + (t - 0.5f) * spell.spreadAngle + Random.Range(-spell.inaccuracy, spell.inaccuracy);
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));

            var p = Instantiate(spell.projectilePrefab, origin + aim * muzzleDistance, Quaternion.identity);
            p.GetComponent<SpriteRenderer>().sortingOrder = projectileSortingOrder;
            p.Launch(spell, dir, transform);
        }
        if (player != null) player.PlayCastAnimation();
    }
}
