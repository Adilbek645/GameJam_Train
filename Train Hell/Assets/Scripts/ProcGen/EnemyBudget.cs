using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>
/// Волны врагов по очкам: бюджет волны тратится на случайных врагов, пока хватает очков.
/// Вес врага: его weight × бонус «родного» вагона × штраф за повторы (чтобы волна была разной).
/// </summary>
public static class EnemyBudget
{
    public static List<Wave> Generate(ProcGenConfig cfg, string biome, int wagonNumber, int waveCount, float budgetMult)
    {
        var rnd = cfg.NewRandom(biome, wagonNumber, 1);
        var b = cfg.Biome(biome);
        float baseBudget = (cfg.waveBudget + cfg.budgetPerWagon * (wagonNumber - 1)) * b.enemies * budgetMult;
        var waves = new List<Wave>();
        var log = cfg.log ? new StringBuilder() : null;
        log?.Append($"[ProcGen] Враги: {biome}, вагон №{wagonNumber}");

        for (int w = 0; w < waveCount; w++)
        {
            int budget = Mathf.Max(1, Mathf.RoundToInt(baseBudget * (1f + cfg.budgetGrowthPerWave * w)));
            var wave = GenerateWave(cfg, biome, wagonNumber, budget, rnd, out int spent);
            waves.Add(wave);
            if (log != null)
            {
                log.Append($"\n  волна {w + 1}: {spent}/{budget} очков — ");
                log.Append(string.Join(", ", wave.enemies.Select(e => $"{e.enemy.displayName} ×{e.count}")));
            }
        }
        if (log != null) Debug.Log(log.ToString());
        return waves;
    }

    static Wave GenerateWave(ProcGenConfig cfg, string biome, int wagonNumber, int budget, System.Random rnd, out int spent)
    {
        // Кто вообще может прийти в этот вагон
        var pool = cfg.enemies.Concat(ShapeBestiary.ExtraEnemies).Where(e => e != null && e.enemy != null && e.weight > 0f && e.enemy.phaseTwoAt <= 0f
                                          && wagonNumber >= e.fromWagon
                                          && (!e.onlyHome || ProcGenConfig.HomeOf(e.home, biome)))
                              .ToList();
        var counts = new Dictionary<EnemyCost, int>();
        int left = budget, total = 0;
        while (total < cfg.maxEnemiesPerWave)
        {
            var affordable = pool.Where(e => e.cost <= left && Count(counts, e) < e.maxPerWave).ToList();
            if (affordable.Count == 0) break;
            var pick = Pick(affordable, e =>
                e.weight * (ProcGenConfig.HomeOf(e.home, biome) ? cfg.homeBonus : 1f) * Mathf.Pow(cfg.repeatPenalty, Count(counts, e)), rnd);
            counts[pick] = Count(counts, pick) + 1;
            left -= pick.cost;
            total++;
        }
        // Совсем мелкий бюджет — хотя бы один самый дешёвый
        if (total == 0 && pool.Count > 0)
        {
            var cheapest = pool.OrderBy(e => e.cost).First();
            counts[cheapest] = 1;
            left -= cheapest.cost;
        }

        spent = budget - left;
        var wave = new Wave();
        // Сначала дорогие (появятся первыми), потом свита
        foreach (var kv in counts.OrderByDescending(kv => kv.Key.cost))
            wave.enemies.Add(new WaveEntry { enemy = kv.Key.enemy, count = kv.Value });
        return wave;
    }

    static int Count(Dictionary<EnemyCost, int> counts, EnemyCost e) => counts.TryGetValue(e, out int n) ? n : 0;

    /// <summary>Случайный элемент с учётом веса.</summary>
    public static T Pick<T>(List<T> items, System.Func<T, float> weight, System.Random rnd)
    {
        float sum = 0f;
        foreach (var it in items) sum += Mathf.Max(0f, weight(it));
        if (sum <= 0f) return items[rnd.Next(items.Count)];
        float r = (float)rnd.NextDouble() * sum;
        foreach (var it in items)
        {
            r -= Mathf.Max(0f, weight(it));
            if (r <= 0f) return it;
        }
        return items[items.Count - 1];
    }
}
