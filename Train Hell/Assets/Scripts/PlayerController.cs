using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Управление волшебником (вид сверху): WASD / стрелки / левый стик.
/// Смотрит в сторону курсора мыши. Анимацию каста запускает SpellCaster.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerController : MonoBehaviour
{
    [Header("Движение")]
    [Tooltip("Скорость в юнитах (тайлах) в секунду")]
    public float moveSpeed = 5f;
    [Tooltip("Насколько быстро набирает и сбрасывает скорость")]
    public float acceleration = 60f;

    [Header("Анимация (кадры спрайтов)")]
    public Sprite[] idleFrames;
    public Sprite[] walkFrames;
    public Sprite[] castFrames;
    public float idleFps = 3f;
    public float walkFps = 8f;
    public float castFps = 10f;

    enum State { Idle, Walk, Cast }

    Rigidbody2D rb;
    SpriteRenderer sr;
    PlayerStatus status;
    PlayerShield shield;
    Camera cam;
    InputAction moveAction;
    bool ownsActions;

    Vector2 moveInput;
    State state;
    float animTime;
    float castTimer;

    public Vector2 MoveInput => moveInput;
    public bool FacingLeft => sr != null && sr.flipX;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponentInChildren<SpriteRenderer>();
        status = GetComponent<PlayerStatus>();
        shield = GetComponent<PlayerShield>();
        cam = Camera.main;

        // Берём действия из InputSystem_Actions (project-wide), иначе создаём свои.
        var actions = InputSystem.actions;
        moveAction = actions != null ? actions.FindAction("Player/Move") : null;

        if (moveAction == null)
        {
            ownsActions = true;
            moveAction = new InputAction("Move", InputActionType.Value);
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            moveAction.AddBinding("<Gamepad>/leftStick");
        }
    }

    void OnEnable()
    {
        moveAction.Enable();
    }

    void OnDisable()
    {
        if (!ownsActions) return; // общие действия проекта не выключаем
        moveAction.Disable();
    }

    void Update()
    {
        moveInput = moveAction.ReadValue<Vector2>();
        if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();

        castTimer -= Time.deltaTime;

        UpdateFacing();
        UpdateAnimation();
    }

    /// <summary>Проиграть анимацию каста (вызывает SpellCaster при выстреле).</summary>
    public void PlayCastAnimation()
    {
        if (castFrames == null || castFrames.Length == 0) return;
        if (castTimer <= 0f) animTime = 0f;
        castTimer = castFrames.Length / castFps;
    }

    void FixedUpdate()
    {
        // Замедление льдом и вес поднятого телекинезом предмета
        float speedMul = 1f;
        if (status != null) speedMul *= status.SpeedMultiplier;
        if (shield != null && shield.IsHolding) speedMul *= shield.holdSpeedMultiplier;
        Vector2 target = moveInput * (moveSpeed * speedMul);
        // Лёд и масло на полу: маг скользит (меньше сцепления — медленнее разгон и торможение)
        float traction = FloorPool.TractionAt(rb.position);
        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, target, acceleration * traction * Time.fixedDeltaTime);
    }

    void UpdateFacing()
    {
        float dir = moveInput.x;
        if (Mouse.current != null && cam != null)
        {
            Vector3 mouseWorld = cam.ScreenToWorldPoint(Mouse.current.position.ReadValue());
            dir = mouseWorld.x - transform.position.x;
        }
        // Спрайт мага нарисован смотрящим вправо
        if (Mathf.Abs(dir) > 0.05f) sr.flipX = dir < 0f;
    }

    void UpdateAnimation()
    {
        State next = castTimer > 0f ? State.Cast
                   : moveInput.sqrMagnitude > 0.01f ? State.Walk
                   : State.Idle;
        if (next != state) { state = next; animTime = 0f; }
        animTime += Time.deltaTime;

        Sprite[] frames; float fps;
        switch (state)
        {
            case State.Cast: frames = castFrames; fps = castFps; break;
            case State.Walk: frames = walkFrames; fps = walkFps; break;
            default: frames = idleFrames; fps = idleFps; break;
        }
        if (frames == null || frames.Length == 0) return;
        int i = Mathf.FloorToInt(animTime * fps);
        sr.sprite = state == State.Cast
            ? frames[Mathf.Min(i, frames.Length - 1)]
            : frames[i % frames.Length];
    }
}
