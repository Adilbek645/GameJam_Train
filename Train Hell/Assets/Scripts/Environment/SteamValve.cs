using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Паровой клапан (котельная). Открыть — подойти и нажать E (геймпад: X) или попасть в него заклинанием.
/// Струя пара бьёт вниз: обжигает и расталкивает врагов, гасит их пули и горящий пол, но ранит и мага.
/// Огонь в клапан — перегрев: струя дольше, шире и сильнее. Лёд — клапан замерзает и не откроется.
/// Во время боя клапаны иногда срываются сами (сначала трясутся и шипят — время отойти).
/// После струи внизу остаётся лужа воды — её можно заморозить или ударить молнией.
/// </summary>
public class SteamValve : MonoBehaviour, IElementReceiver
{
    [Tooltip("Откуда бьёт пар, относительно pivot трубы")]
    public Vector2 nozzle = new Vector2(-0.3f, 0.15f);
    public float length = 4.2f;
    public float width = 0.9f;
    public float ventTime = 2.5f;
    public float cooldown = 3.5f;

    enum S { Idle, Warn, Vent, Cooldown, Frozen }
    S state;
    float timer, autoTimer, tick, puffTimer, stateAge;
    bool super;

    SpriteRenderer sr, hint;
    Vector3 basePos;

    class Puff { public SpriteRenderer sr; public Vector2 vel; public float age, life; }
    readonly List<Puff> puffs = new List<Puff>();
    static readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();

    float Width => super ? width * 1.45f : width;
    Vector2 Nozzle => (Vector2)basePos + nozzle;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        basePos = transform.position;
        autoTimer = Random.Range(8f, 14f);

        var hintGo = new GameObject("KeyHint");
        hintGo.transform.SetParent(transform, false);
        hintGo.transform.localPosition = new Vector3(0f, 1.25f, 0f);
        hint = hintGo.AddComponent<SpriteRenderer>();
        hint.sprite = RunArt.Sprite("key_e");
        hint.sortingOrder = 40;
        if (RunArt.I.spriteMaterial != null) hint.sharedMaterial = RunArt.I.spriteMaterial;
        hint.enabled = false;
    }

    // ---------- стихия ----------
    public void ReceiveElement(Element element, Vector2 direction, bool byPlayer)
    {
        if (element == Element.Ice)
        {
            if (state == S.Vent) EndVent(false);
            Set(S.Frozen, 7f);
            Sfx.Play("freeze", 0.8f);
            sr.color = new Color(0.65f, 0.85f, 1f);
            FloatingText.Show("Клапан замёрз", (Vector2)basePos + Vector2.up, Elements.Tint(Element.Ice));
            return;
        }
        if (element == Element.Fire)
        {
            if (state == S.Frozen) { Set(S.Idle, 0f); sr.color = Color.white; return; } // огонь растапливает
            if (state != S.Vent) StartVent(true);
            return;
        }
        // Остальные заклинания мага просто срывают клапан
        if (byPlayer && (state == S.Idle || state == S.Warn)) StartVent(false);
    }

    void StartVent(bool overheat)
    {
        super = overheat;
        Set(S.Vent, overheat ? ventTime * 1.6f : ventTime);
        Sfx.Play("steam", overheat ? 1f : 0.85f, overheat ? 0.85f : 1f);
        tick = 0f;
        CameraFollow.Shake(overheat ? 0.12f : 0.06f, 0.15f);
        if (overheat) FloatingText.Show("Перегрев!", (Vector2)basePos + Vector2.up, Elements.Tint(Element.Fire));
    }

    void EndVent(bool leaveWater)
    {
        if (leaveWater)
            FloorPool.Spawn(Nozzle + Vector2.down * (length - 0.3f), FloorPool.Liquid.Water, super ? 1.1f : 0.85f, 16f);
        super = false;
        Set(S.Cooldown, cooldown);
    }

    void Set(S s, float time)
    {
        state = s;
        timer = time;
        stateAge = 0f;
    }

    // ---------- обновление ----------
    void Update()
    {
        float dt = Time.deltaTime;
        UpdatePuffs(dt);
        if (dt <= 0f) return;
        timer -= dt;
        stateAge += dt;

        var player = PlayerHealth.Instance;
        bool near = player != null && !player.IsDead && Vector2.Distance(player.transform.position, basePos) < 1.7f;
        bool canUse = state == S.Idle || state == S.Warn;
        hint.enabled = near && canUse && !GameMenus.Blocking;
        if (hint.enabled) hint.transform.localPosition = new Vector3(0f, 1.25f + (Mathf.Sin(Time.time * 5f) > 0f ? 1f / 16f : 0f), 0f);
        if (near && canUse && !GameMenus.InputBlocked && UsePressed()) StartVent(false);

        Vector3 shake = Vector3.zero;
        switch (state)
        {
            case S.Idle:
                if (Enemy.All.Count > 0)
                {
                    autoTimer -= dt;
                    if (autoTimer <= 0f) { Set(S.Warn, 0.9f); Sfx.Play("valve_warn", 0.8f); autoTimer = Random.Range(9f, 15f); }
                }
                break;
            case S.Warn:
                // Трясётся и шипит — сейчас сорвёт
                shake = new Vector3(Random.Range(-1, 2), 0f) / 16f;
                puffTimer -= dt;
                if (puffTimer <= 0f) { puffTimer = 0.12f; SpawnPuff(0.4f, 2f); }
                if (timer <= 0f) StartVent(false);
                break;
            case S.Vent:
                shake = new Vector3(Random.Range(-1, 2), Random.Range(0, 2)) / 16f;
                puffTimer -= dt;
                if (puffTimer <= 0f) { puffTimer = super ? 0.035f : 0.055f; SpawnPuff(Width, super ? 11f : 8.5f); }
                tick -= dt;
                if (tick <= 0f) { tick = 0.2f; HurtColumn(); }
                if (timer <= 0f) EndVent(true);
                break;
            case S.Cooldown:
                if (timer <= 0f) Set(S.Idle, 0f);
                break;
            case S.Frozen:
                if (timer <= 0f) { Set(S.Idle, 0f); sr.color = Color.white; }
                break;
        }
        transform.position = basePos + shake;
        if (state == S.Vent) sr.color = super ? new Color(1f, 0.75f, 0.7f) : Color.white;
    }

    static bool UsePressed()
    {
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        return (kb != null && kb.eKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame);
    }

    bool InColumn(Vector2 p)
    {
        Vector2 n = Nozzle;
        float halfW = Width * 0.5f + 0.1f;
        return p.y <= n.y + 0.2f && p.y >= n.y - length && Mathf.Abs(p.x - n.x) <= halfW;
    }

    void HurtColumn()
    {
        Vector2 n = Nozzle;
        float damage = super ? 14f : 8f;
        foreach (var e in Enemy.All.ToArray())
        {
            if (!e.IsAlive || !InColumn(e.Center)) continue;
            Vector2 away = new Vector2(Mathf.Sign(e.Center.x - n.x + 0.01f), -0.4f);
            e.TakeDamage(damage, away, super ? 5f : 3.5f);
        }

        var player = PlayerHealth.Instance;
        if (player != null && !player.IsDead && InColumn(player.HitCenter))
            player.TakeHit(1, new Vector2(Mathf.Sign(player.HitCenter.x - n.x + 0.01f), 0f), 5f);

        // Пар гасит пули врагов и горящий пол
        for (int i = EnemyBullet.All.Count - 1; i >= 0; i--)
        {
            var b = EnemyBullet.All[i];
            if (b == null || !InColumn(b.transform.position)) continue;
            CombatFx.Play(CombatFx.Instance != null ? CombatFx.Instance.steam : null, b.transform.position, 0.6f);
            Destroy(b.gameObject);
        }
        for (float y = 0.5f; y < length; y += 1f)
            FirePatch.Extinguish(n + Vector2.down * y, Width * 0.4f);
    }

    // ---------- клубы пара ----------
    void SpawnPuff(float spread, float speed)
    {
        var p = new Puff
        {
            sr = pool.Count > 0 ? pool.Pop() : NewPuffRenderer(),
            vel = new Vector2(Random.Range(-0.6f, 0.6f), -speed * Random.Range(0.8f, 1.1f)),
            life = Mathf.Max(0.2f, length / Mathf.Max(1f, speed)) * Random.Range(0.85f, 1.05f),
        };
        p.sr.gameObject.SetActive(true);
        p.sr.transform.position = Nozzle + new Vector2(Random.Range(-spread, spread) * 0.25f, 0f);
        puffs.Add(p);
    }

    static SpriteRenderer NewPuffRenderer()
    {
        var go = new GameObject("SteamPuff");
        var r = go.AddComponent<SpriteRenderer>();
        r.sprite = RunArt.Sprite("puff");
        r.sortingOrder = 18; // над персонажами, под пулями
        if (RunArt.I.spriteMaterial != null) r.sharedMaterial = RunArt.I.spriteMaterial;
        return r;
    }

    void UpdatePuffs(float dt)
    {
        for (int i = puffs.Count - 1; i >= 0; i--)
        {
            var p = puffs[i];
            if (p.sr == null) { puffs.RemoveAt(i); continue; }
            p.age += dt;
            float k = p.age / p.life;
            if (k >= 1f)
            {
                p.sr.gameObject.SetActive(false);
                pool.Push(p.sr);
                puffs.RemoveAt(i);
                continue;
            }
            // Струя расширяется книзу
            p.vel.x += Mathf.Sign(p.vel.x) * Width * 1.2f * dt;
            p.sr.transform.position += (Vector3)(p.vel * dt);
            float s = Mathf.Lerp(0.8f, 1.8f + Width, k);
            p.sr.transform.localScale = new Vector3(s, s, 1f);
            p.sr.color = super ? new Color(1f, 0.92f, 0.9f, 0.8f * (1f - k)) : new Color(0.92f, 0.95f, 1f, 0.75f * (1f - k));
        }
    }

    void OnDestroy()
    {
        foreach (var p in puffs) if (p.sr != null) Destroy(p.sr.gameObject);
        puffs.Clear();
        pool.Clear(); // объекты пула принадлежат сцене и уничтожатся вместе с ней
    }

    void OnDrawGizmosSelected()
    {
        Vector2 n = Application.isPlaying ? Nozzle : (Vector2)transform.position + nozzle;
        Gizmos.color = new Color(0.8f, 0.9f, 1f, 0.8f);
        Gizmos.DrawWireCube(n + Vector2.down * length * 0.5f, new Vector3(width, length, 0f));
    }
}
