using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Стрельба заклинаниями. Зажата ЛКМ — стреляет активным заклинанием в курсор.
/// Выбор школы магии: клавиши 1–5, колесо мыши, на геймпаде — крестовина влево/вправо.
/// Комбинации: повесьте стихию одним заклинанием и добейте другим (см. ElementReactions).
/// Геймпад: отклонить правый стик — стреляет в его сторону.
/// </summary>
public class SpellCaster : MonoBehaviour
{
    public List<SpellDefinition> spells = new List<SpellDefinition>();
    [Tooltip("Откуда вылетают снаряды относительно ступней мага")]
    public Vector2 castOrigin = new Vector2(0f, 0.5f);
    [Tooltip("Насколько впереди мага появляется снаряд")]
    public float muzzleDistance = 0.45f;
    public int projectileSortingOrder = 10;
    [Tooltip("Стрелять всеми заклинаниями сразу (старый режим, без выбора)")]
    public bool fireAllAtOnce = false;

    /// <summary>(индекс активного заклинания)</summary>
    public event Action<int> ActiveSpellChanged;

    public int ActiveIndex { get; private set; }
    public SpellDefinition ActiveSpell => ActiveIndex >= 0 && ActiveIndex < spells.Count ? spells[ActiveIndex] : null;
    /// <summary>Куда целится маг (нормализованное направление).</summary>
    public Vector2 AimDirection { get; private set; } = Vector2.right;

    PlayerController player;
    PlayerStatus status;
    Camera cam;
    InputAction attackAction;
    bool ownsAction;
    readonly Dictionary<SpellDefinition, float> cooldowns = new Dictionary<SpellDefinition, float>();

    static readonly Key[] SelectKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };

    void Awake()
    {
        player = GetComponent<PlayerController>();
        status = GetComponent<PlayerStatus>();
        cam = Camera.main;
        attackAction = InputSystem.actions != null ? InputSystem.actions.FindAction("Player/Attack") : null;
        if (attackAction == null)
        {
            ownsAction = true;
            attackAction = new InputAction("Attack", InputActionType.Button, "<Mouse>/leftButton");
            attackAction.AddBinding("<Gamepad>/rightTrigger");
        }
    }

    void Start() => ActiveSpellChanged?.Invoke(ActiveIndex);

    void OnEnable() => attackAction.Enable();
    void OnDisable() { if (ownsAction) attackAction.Disable(); }

    void Update()
    {
        HandleSelection();

        Vector2 origin = (Vector2)transform.position + castOrigin;
        bool wantsFire = TryGetAim(origin, out Vector2 aim);
        AimDirection = aim;
        if (status != null && status.Silenced) wantsFire = false; // молния врага: пару мгновений без магии

        for (int i = 0; i < spells.Count; i++)
        {
            var spell = spells[i];
            if (spell == null) continue;
            cooldowns.TryGetValue(spell, out float cd);
            cd -= Time.deltaTime;
            bool canFire = fireAllAtOnce || i == ActiveIndex;
            if (wantsFire && canFire && cd <= 0f)
            {
                Cast(spell, origin, aim);
                cd = spell.cooldown;
            }
            cooldowns[spell] = Mathf.Max(cd, -0.1f);
        }
    }

    public void SelectSpell(int index)
    {
        if (spells.Count == 0) return;
        index = (index % spells.Count + spells.Count) % spells.Count;
        if (index == ActiveIndex) return;
        ActiveIndex = index;
        Sfx.Play(SfxId.UiTick, null, 1f, false);
        ActiveSpellChanged?.Invoke(ActiveIndex);
    }

    void HandleSelection()
    {
        var kb = Keyboard.current;
        if (kb != null)
            for (int i = 0; i < spells.Count && i < SelectKeys.Length; i++)
                if (kb[SelectKeys[i]].wasPressedThisFrame) SelectSpell(i);

        var mouse = Mouse.current;
        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll > 0.1f) SelectSpell(ActiveIndex - 1);
            else if (scroll < -0.1f) SelectSpell(ActiveIndex + 1);
        }

        var pad = Gamepad.current;
        if (pad != null)
        {
            if (pad.dpad.left.wasPressedThisFrame) SelectSpell(ActiveIndex - 1);
            if (pad.dpad.right.wasPressedThisFrame) SelectSpell(ActiveIndex + 1);
        }
    }

    bool TryGetAim(Vector2 origin, out Vector2 aim)
    {
        aim = AimDirection;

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
        else if (player != null) aim = player.FacingLeft ? Vector2.left : Vector2.right;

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
            float angle = baseAngle + (t - 0.5f) * spell.spreadAngle + UnityEngine.Random.Range(-spell.inaccuracy, spell.inaccuracy);
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));

            var p = Instantiate(spell.projectilePrefab, origin + aim * muzzleDistance, Quaternion.identity);
            p.GetComponent<SpriteRenderer>().sortingOrder = projectileSortingOrder;
            p.Launch(spell, dir, transform);
        }
        Sfx.Play(CastSound(spell.element), origin, 0.8f);
        if (player != null) player.PlayCastAnimation();
    }

    static SfxId CastSound(Element e)
    {
        switch (e)
        {
            case Element.Fire: return SfxId.CastFire;
            case Element.Ice: return SfxId.CastIce;
            case Element.Wind: return SfxId.CastWind;
            case Element.Lightning: return SfxId.CastLightning;
            default: return SfxId.CastHoly;
        }
    }
}
