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
    [Tooltip("Центр тела мага относительно ступней (от него считается прицел)")]
    public Vector2 castOrigin = new Vector2(0f, 0.5f);
    [Tooltip("Рука со сферой в кадре каста, относительно ступней, когда маг смотрит вправо (влево — зеркально)")]
    public Vector2 handOffset = new Vector2(0.38f, 0.62f);
    [Tooltip("На сколько впереди руки появляется хвост снаряда")]
    public float muzzleGap = 0.05f;
    public int projectileSortingOrder = 10;
    [Tooltip("Стрелять всеми заклинаниями сразу (старый режим, без выбора)")]
    public bool fireAllAtOnce = false;

    /// <summary>(индекс активного заклинания)</summary>
    public event Action<int> ActiveSpellChanged;
    /// <summary>Список заклинаний изменился (выбрано новое или прокачано).</summary>
    public event Action SpellsChanged;

    public int ActiveIndex { get; private set; }
    public SpellDefinition ActiveSpell => ActiveIndex >= 0 && ActiveIndex < spells.Count ? spells[ActiveIndex] : null;
    /// <summary>Куда целится маг (нормализованное направление).</summary>
    public Vector2 AimDirection { get; private set; } = Vector2.right;

    PlayerController player;
    PlayerStatus status;
    PlayerMana mana;
    Camera cam;
    InputAction attackAction;
    bool ownsAction;
    readonly Dictionary<SpellDefinition, float> cooldowns = new Dictionary<SpellDefinition, float>();

    static readonly Key[] SelectKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };

    void Awake()
    {
        player = GetComponent<PlayerController>();
        status = GetComponent<PlayerStatus>();
        mana = GetComponent<PlayerMana>();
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
        if (GameMenus.InputBlocked) return; // пауза: меню выбора
        if (mana == null) mana = GetComponent<PlayerMana>();
        HandleSelection();

        Vector2 body = (Vector2)transform.position + castOrigin;
        bool wantsFire = TryGetAim(body, out Vector2 aim, out Vector2? cursor);
        Vector2 origin = HandPosition(aim);
        // Целимся из руки, чтобы снаряд летел точно в курсор
        if (cursor.HasValue && (cursor.Value - origin).sqrMagnitude > 0.25f) aim = (cursor.Value - origin).normalized;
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
                if (mana == null || mana.TrySpend(ManaCost(spell)))
                {
                    Cast(spell, origin, aim);
                    cd = spell.cooldown;
                }
                else cd = 0.15f; // маны нет — полоска мигает, ждём регенерацию
            }
            cooldowns[spell] = Mathf.Max(cd, -0.1f);
        }
    }

    /// <summary>Сколько маны стоит выстрел.</summary>
    public static float ManaCost(SpellDefinition spell)
    {
        if (spell == null) return 0f;
        return spell.manaCost > 0f ? spell.manaCost : Mathf.Max(0.5f, spell.cooldown * 16f);
    }

    /// <summary>Заменить набор заклинаний (данные забега). Активным остаётся то же по имени, если есть.</summary>
    public void SetSpells(List<SpellDefinition> list)
    {
        string activeName = ActiveSpell != null ? ActiveSpell.displayName : null;
        spells = new List<SpellDefinition>(list);
        cooldowns.Clear();
        ActiveIndex = 0;
        for (int i = 0; i < spells.Count; i++)
            if (spells[i] != null && spells[i].displayName == activeName) { ActiveIndex = i; break; }
        SpellsChanged?.Invoke();
        ActiveSpellChanged?.Invoke(ActiveIndex);
    }

    public void SelectSpell(int index)
    {
        if (spells.Count == 0) return;
        index = (index % spells.Count + spells.Count) % spells.Count;
        if (index == ActiveIndex) return;
        ActiveIndex = index;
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

    /// <summary>Где рука мага: сбоку тела, со стороны прицела.</summary>
    public Vector2 HandPosition(Vector2 aim)
    {
        bool left = Mathf.Abs(aim.x) > 0.05f ? aim.x < 0f : (player != null && player.FacingLeft);
        return (Vector2)transform.position + new Vector2(left ? -handOffset.x : handOffset.x, handOffset.y);
    }

    bool TryGetAim(Vector2 origin, out Vector2 aim, out Vector2? cursor)
    {
        aim = AimDirection;
        cursor = null;

        var pad = Gamepad.current;
        if (pad != null)
        {
            Vector2 stick = pad.rightStick.ReadValue();
            if (stick.sqrMagnitude > 0.25f) { aim = stick.normalized; return true; }
        }

        if (Mouse.current != null && cam != null)
        {
            Vector2 mouse = cam.ScreenToWorldPoint(Mouse.current.position.ReadValue());
            cursor = mouse;
            Vector2 d = mouse - origin;
            if (d.sqrMagnitude > 0.0001f) aim = d.normalized;
        }
        else if (player != null) aim = player.FacingLeft ? Vector2.left : Vector2.right;

        return attackAction.IsPressed();
    }

    public void Cast(SpellDefinition spell, Vector2 origin, Vector2 aim)
    {
        if (spell.projectilePrefab == null) { Debug.LogWarning($"У заклинания {spell.name} нет префаба снаряда"); return; }

        Sfx.Cast(spell.element);
        int count = Mathf.Max(1, spell.projectileCount);
        float baseAngle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            float t = count == 1 ? 0.5f : i / (float)(count - 1);
            float angle = baseAngle + (t - 0.5f) * spell.spreadAngle + UnityEngine.Random.Range(-spell.inaccuracy, spell.inaccuracy);
            Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));

            // Хвост снаряда начинается у руки: сдвигаем точку появления вперёд на длину хвоста за pivot
            float tail = TailLength(FirstFrame(spell)) * spell.scale;
            Vector2 spawn = origin + dir * (tail + muzzleGap);
            // Вплотную к стене или врагу — появляемся у руки, чтобы не проскочить сквозь них
            if (IsBlocked(origin, spawn)) spawn = origin;
            var p = Instantiate(spell.projectilePrefab, spawn, Quaternion.identity);
            p.GetComponent<SpriteRenderer>().sortingOrder = projectileSortingOrder;
            p.Launch(spell, dir, transform);
        }
        if (player != null) player.PlayCastAnimation();
    }

    static readonly RaycastHit2D[] blockHits = new RaycastHit2D[8];

    bool IsBlocked(Vector2 from, Vector2 to)
    {
        int n = Physics2D.Linecast(from, to, ContactFilter2D.noFilter, blockHits);
        for (int i = 0; i < n; i++)
        {
            var col = blockHits[i].collider;
            if (col == null || col.transform.IsChildOf(transform)) continue;
            if (col.isTrigger && col.GetComponentInParent<IDamageable>() == null) continue;
            return true;
        }
        return false;
    }

    // ---------- длина хвоста снаряда ----------
    static readonly Dictionary<Sprite, float> tailCache = new Dictionary<Sprite, float>();
    static readonly List<Vector2> shapePoints = new List<Vector2>();

    static Sprite FirstFrame(SpellDefinition spell)
    {
        if (spell.spawnFrames != null && spell.spawnFrames.Length > 0 && spell.spawnFrames[0] != null) return spell.spawnFrames[0];
        if (spell.loopFrames != null && spell.loopFrames.Length > 0) return spell.loopFrames[0];
        return null;
    }

    /// <summary>
    /// Насколько видимая часть спрайта тянется назад от pivot (в юнитах). Считается по физической форме
    /// спрайта — она повторяет непрозрачные пиксели, поэтому прозрачные поля кадра не учитываются.
    /// </summary>
    static float TailLength(Sprite s)
    {
        if (s == null) return 0f;
        if (tailCache.TryGetValue(s, out float cached)) return cached;
        float minX = s.bounds.min.x;
        int shapes = s.GetPhysicsShapeCount();
        if (shapes > 0)
        {
            float m = float.MaxValue;
            for (int i = 0; i < shapes; i++)
            {
                shapePoints.Clear();
                s.GetPhysicsShape(i, shapePoints);
                foreach (var pt in shapePoints) m = Mathf.Min(m, pt.x);
            }
            if (m < float.MaxValue) minX = m;
        }
        float tail = Mathf.Max(0f, -minX);
        tailCache[s] = tail;
        return tail;
    }
}
