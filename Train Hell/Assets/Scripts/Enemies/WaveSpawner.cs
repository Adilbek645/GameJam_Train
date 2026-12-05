using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public class WaveEntry
{
    public EnemyDefinition enemy;
    [Min(1)] public int count = 1;
}

[Serializable]
public class Wave
{
    public List<WaveEntry> enemies = new List<WaveEntry>();
}

/// <summary>
/// Волны врагов в вагоне: следующая волна — когда все враги убиты; после последней — «Вагон зачищен».
/// Враги появляются в случайных свободных местах пола, не ближе minDistanceFromPlayer к игроку.
/// Отладка (в редакторе): клавиши F1–F10 спавнят врагов из debugEnemies рядом с игроком (цифры 1–5 — выбор магии).
/// </summary>
public class WaveSpawner : MonoBehaviour
{
    public static event Action<int, int> WaveStarted;   // (индекс, всего)
    public static event Action AllWavesCleared;

    public List<Wave> waves = new List<Wave>();
    [Tooltip("Материал спрайтов (Sprite-Unlit-Default)")]
    public Material spriteMaterial;
    public float firstWaveDelay = 1.2f;
    public float timeBetweenWaves = 1.5f;

    [Header("Где появляться (пол вагона)")]
    public Rect spawnArea = new Rect(1.5f, 1.5f, 29f, 6.5f);
    [Tooltip("Границы полёта летающих врагов")]
    public Rect flyBounds = new Rect(0.7f, 1.1f, 30.6f, 7.6f);
    public float minDistanceFromPlayer = 5f;

    [Header("Отладка: клавиши F1–F10")]
    public List<EnemyDefinition> debugEnemies = new List<EnemyDefinition>();

    static readonly Collider2D[] overlap = new Collider2D[4];
    static readonly Key[] DebugKeys = { Key.F1, Key.F2, Key.F3, Key.F4, Key.F5, Key.F6, Key.F7, Key.F8, Key.F9, Key.F10 };

    void Awake()
    {
        Enemy.FlyBounds = flyBounds;
    }

    void Start() => StartCoroutine(Run());

    IEnumerator Run()
    {
        // Ждём выбора начального заклинания и закрытия меню
        yield return new WaitUntil(() => (RunState.Started || TrainRoute.CurrentIndex < 0) && !GameMenus.Blocking);
        yield return new WaitForSeconds(firstWaveDelay);
        var plan = BuildPlan(out float countMult);
        for (int w = 0; w < plan.Count; w++)
        {
            if (PlayerDead) yield break;
            WaveStarted?.Invoke(w, plan.Count);
            foreach (var entry in plan[w].enemies)
            {
                if (entry.enemy == null) continue;
                int count = entry.enemy.phaseTwoAt > 0f ? entry.count : Mathf.Max(1, Mathf.RoundToInt(entry.count * countMult));
                for (int i = 0; i < count; i++)
                {
                    SpawnEnemy(entry.enemy);
                    yield return new WaitForSeconds(0.15f);
                }
            }
            yield return new WaitUntil(() => Enemy.All.Count == 0 || PlayerDead);
            if (PlayerDead) yield break;
            if (w < plan.Count - 1) yield return new WaitForSeconds(timeBetweenWaves);
        }
        AllWavesCleared?.Invoke();
    }

    /// <summary>
    /// Волны вагона: по очкам (ProcGenConfig) или из сцены. Волна босса всегда из сцены — последней.
    /// Модификатор «Час пик»: врагов больше (больше очков) и одна лишняя волна.
    /// </summary>
    List<Wave> BuildPlan(out float countMult)
    {
        countMult = RunState.EnemyCountMult;
        var cfg = ProcGenConfig.I;

        // Забег: не волны, а вагоны. Обычный вагон — один бой по очкам (чем дальше в классе, тем больше),
        // последний вагон класса — босс-задача тысячелетия.
        if (RunState.Started && TrainRoute.CurrentIndex >= 0)
        {
            if (RunState.IsBossCar)
            {
                countMult = 1f;
                var bossWave = new Wave();
                bossWave.enemies.Add(new WaveEntry { enemy = ShapeBestiary.Boss(RunState.CurrentBoss), count = 1 });
                return new List<Wave> { bossWave };
            }
            if (cfg != null)
            {
                float carMult = 1.5f + 0.25f * (RunState.CarInClass - 1);
                var plan = EnemyBudget.Generate(cfg, WagonEnvironment.BiomeOf(gameObject.scene.name), ProcGenConfig.WagonNumber, 1, countMult * carMult);
                plan.RemoveAll(w => w.enemies.Count == 0);
                if (plan.Count > 0) { countMult = 1f; return plan; }
            }
        }
        if (cfg != null && cfg.generateEnemies && TrainRoute.CurrentIndex >= 0)
        {
            var boss = waves.Where(w => w.enemies.Any(e => e.enemy != null && e.enemy.phaseTwoAt > 0f)).ToList();
            int count = (boss.Count > 0 ? cfg.wavesBeforeBoss : cfg.waves) + (RunState.ExtraWave ? 1 : 0);
            var plan = EnemyBudget.Generate(cfg, WagonEnvironment.BiomeOf(gameObject.scene.name), ProcGenConfig.WagonNumber, count, countMult);
            plan.RemoveAll(w => w.enemies.Count == 0);
            plan.AddRange(boss);
            if (plan.Count > 0)
            {
                countMult = 1f; // уже учтено в бюджете
                return plan;
            }
        }
        var fixedPlan = new List<Wave>(waves);
        if (RunState.ExtraWave && waves.Count > 0) fixedPlan.Add(waves[waves.Count - 1]);
        return fixedPlan;
    }

    static bool PlayerDead => PlayerHealth.Instance == null || PlayerHealth.Instance.IsDead;

    public Enemy SpawnEnemy(EnemyDefinition def)
    {
        Vector2 player = PlayerHealth.Instance != null ? PlayerHealth.Instance.HitCenter : spawnArea.center;
        Vector2 best = spawnArea.center;
        float bestDist = -1f;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            var p = new Vector2(UnityEngine.Random.Range(spawnArea.xMin, spawnArea.xMax),
                                UnityEngine.Random.Range(spawnArea.yMin, spawnArea.yMax));
            if (!def.flying && IsBlocked(p)) continue;
            float d = Vector2.Distance(p, player);
            if (d >= minDistanceFromPlayer) { best = p; break; }
            if (d > bestDist) { bestDist = d; best = p; }
        }
        return Enemy.Spawn(def, best, spriteMaterial);
    }

    static bool IsBlocked(Vector2 feet)
    {
        int n = Physics2D.OverlapCircle(feet + Vector2.up * 0.45f, 0.45f, ContactFilter2D.noFilter, overlap);
        for (int i = 0; i < n; i++)
            if (!overlap[i].isTrigger) return true;
        return false;
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    void Update()
    {
        var kb = Keyboard.current;
        if (kb == null || PlayerHealth.Instance == null) return;
        for (int i = 0; i < debugEnemies.Count && i < DebugKeys.Length; i++)
        {
            if (!kb[DebugKeys[i]].wasPressedThisFrame || debugEnemies[i] == null) continue;
            Vector2 around = PlayerHealth.Instance.transform.position;
            Vector2 p = around + UnityEngine.Random.insideUnitCircle.normalized * 4f;
            p.x = Mathf.Clamp(p.x, spawnArea.xMin, spawnArea.xMax);
            p.y = Mathf.Clamp(p.y, spawnArea.yMin, spawnArea.yMax);
            Enemy.Spawn(debugEnemies[i], p, spriteMaterial);
        }
    }
#endif

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
        Gizmos.DrawWireCube(spawnArea.center, spawnArea.size);
        Gizmos.color = new Color(0f, 0.8f, 1f, 0.4f);
        Gizmos.DrawWireCube(flyBounds.center, flyBounds.size);
    }
}
