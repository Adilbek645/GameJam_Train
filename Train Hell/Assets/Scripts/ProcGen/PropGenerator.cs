using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Расставляет предметы (ящики, бочки, чемоданы…) по очкам: бюджет вагона тратится на случайные кучки предметов.
/// Пол делится на клетки 1×1; предмет не ставится на стены и мебель, рядом с магом и у двери выхода,
/// и никогда не перегораживает проход: после каждой кучки проверяется, что все свободные клетки достижимы.
/// Запускает WagonEnvironment при загрузке вагона (до бочек с маслом и луж).
/// </summary>
public static class PropGenerator
{
    const int MinY = 1, MaxY = 7;   // ряды пола для предметов (выше — задняя стена с топками и диванами)

    static readonly Collider2D[] overlap = new Collider2D[8];
    static readonly Vector2Int[] Dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    public static void Generate(Scene scene, Tilemap walls, string biome)
    {
        var cfg = ProcGenConfig.I;
        if (cfg == null || !cfg.generateProps || walls == null) return;
        int wagon = ProcGenConfig.WagonNumber;
        var rnd = cfg.NewRandom(biome, wagon, 2);

        if (cfg.replaceSceneProps)
            foreach (var d in Object.FindObjectsByType<Destructible>())
                if (d.gameObject.scene == scene)
                {
                    d.gameObject.SetActive(false); // сразу убрать из физики
                    Object.Destroy(d.gameObject);
                }

        // ---------- карта пола ----------
        var b = walls.cellBounds;
        int w = b.xMax, h = b.yMax;
        var free = new bool[w, h];
        var player = Object.FindAnyObjectByType<PlayerController>();
        Vector2 playerPos = player != null ? (Vector2)player.transform.position : new Vector2(2.5f, 4.2f);
        var exit = Object.FindAnyObjectByType<WagonExit>();
        Vector2Int door = exit != null && exit.doorCells != null && exit.doorCells.Length > 0
            ? (Vector2Int)exit.doorCells[0] : new Vector2Int(w - 1, 4);

        int freeCount = 0;
        for (int x = 1; x < w - 1; x++)
            for (int y = MinY; y <= MaxY && y < h; y++)
            {
                var c = new Vector2Int(x, y);
                bool ok = !walls.HasTile(new Vector3Int(x, y, 0)) && !Occupied(c)
                          && Vector2.Distance(CellCenter(c), playerPos) > cfg.clearAroundPlayer
                          && !(x >= door.x - 3 && Mathf.Abs(y - door.y) <= 1);
                free[x, y] = ok;
                if (ok) freeCount++;
            }

        // Откуда проверять проходимость: клетка мага (или ближайшая к нему проходимая)
        var start = new Vector2Int(Mathf.Clamp(Mathf.FloorToInt(playerPos.x), 1, w - 2), Mathf.Clamp(Mathf.FloorToInt(playerPos.y), MinY, MaxY));
        var walk = (bool[,])free.Clone();
        for (int x = 1; x < w - 1; x++)
            for (int y = MinY; y <= MaxY && y < h; y++)
                if (!walk[x, y] && !walls.HasTile(new Vector3Int(x, y, 0)) && !Occupied(new Vector2Int(x, y))) walk[x, y] = true; // зоны у мага и двери — проходимы, но не для предметов
        int reachable = Reach(walk, start);

        // ---------- трата бюджета ----------
        float budgetF = (cfg.propBudget + cfg.propBudgetPerWagon * (wagon - 1)) * cfg.Biome(biome).props;
        int budget = Mathf.Max(0, Mathf.RoundToInt(budgetF)), left = budget;
        int maxItems = Mathf.Max(1, Mathf.FloorToInt(freeCount * cfg.maxFloorFill)), placed = 0;
        var pool = cfg.props.Where(p => p != null && p.prefab != null && p.weight > 0f
                                        && (string.IsNullOrEmpty(p.biomes) || ProcGenConfig.HomeOf(p.biomes, biome))).ToList();
        var counts = new Dictionary<PropCost, int>();
        var taken = new List<Vector2Int>();
        var root = new GameObject("Props (ProcGen)");
        SceneManager.MoveGameObjectToScene(root, scene);

        for (int attempt = 0; attempt < 80 && left > 0 && placed < maxItems; attempt++)
        {
            var affordable = pool.Where(p => p.cost <= left && Count(counts, p) < p.maxCount).ToList();
            if (affordable.Count == 0) break;
            var pick = EnemyBudget.Pick(affordable, p => p.weight, rnd);
            bool blocks = Blocks(pick.prefab);

            int want = rnd.Next(Mathf.Max(1, pick.cluster.x), Mathf.Max(pick.cluster.x, pick.cluster.y) + 1);
            want = Mathf.Min(want, left / pick.cost, pick.maxCount - Count(counts, pick), maxItems - placed);
            if (want <= 0) continue;

            // Начало кучки — свободная клетка, по возможности не вплотную к другим кучкам
            var starts = Cells(free, w, h).Where(c => !NearTaken(c, taken)).ToList();
            if (starts.Count == 0) starts = Cells(free, w, h).ToList();
            if (starts.Count == 0) break;
            var cells = new List<Vector2Int> { starts[rnd.Next(starts.Count)] };
            while (cells.Count < want)
            {
                var next = cells.SelectMany(c => Dirs.Select(d => c + d))
                                .Where(c => In(c, w, h) && free[c.x, c.y] && !cells.Contains(c)).Distinct().ToList();
                if (next.Count == 0) break;
                cells.Add(next[rnd.Next(next.Count)]);
            }

            // Не перегородить проход: все клетки, куда можно было дойти, должны остаться достижимыми
            if (blocks)
            {
                foreach (var c in cells) walk[c.x, c.y] = false;
                int now = Reach(walk, start);
                if (now < reachable - cells.Count)
                {
                    foreach (var c in cells) walk[c.x, c.y] = true;
                    continue;
                }
                reachable = now;
            }

            foreach (var c in cells)
            {
                free[c.x, c.y] = false;
                taken.Add(c);
                var pos = new Vector3(c.x + 0.5f + (float)(rnd.NextDouble() - 0.5) * 0.16f, c.y + (float)rnd.NextDouble() * 0.2f, 0f);
                var go = Object.Instantiate(pick.prefab, pos, Quaternion.identity, root.transform);
                go.name = pick.prefab.name;
            }
            counts[pick] = Count(counts, pick) + cells.Count;
            left -= pick.cost * cells.Count;
            placed += cells.Count;
        }

        if (cfg.log)
        {
            var sb = new StringBuilder($"[ProcGen] Предметы: {biome}, вагон №{wagon}: {budget - left}/{budget} очков — ");
            sb.Append(counts.Count == 0 ? "ничего" : string.Join(", ", counts.Select(kv => $"{kv.Key.prefab.name} ×{kv.Value}")));
            Debug.Log(sb.ToString());
        }
    }

    // ---------- помощники ----------
    static Vector2 CellCenter(Vector2Int c) => new Vector2(c.x + 0.5f, c.y + 0.5f);

    /// <summary>Клетку занимает что-то твёрдое (мебель, стена, оставшийся предмет).</summary>
    static bool Occupied(Vector2Int c)
    {
        int n = Physics2D.OverlapBox(new Vector2(c.x + 0.5f, c.y + 0.45f), new Vector2(0.9f, 0.8f), 0f, ContactFilter2D.noFilter, overlap);
        for (int i = 0; i < n; i++)
        {
            var col = overlap[i];
            if (col.isTrigger || col.GetComponentInParent<PlayerController>() != null) continue;
            return true;
        }
        return false;
    }

    static bool Blocks(GameObject prefab)
    {
        foreach (var c in prefab.GetComponentsInChildren<Collider2D>(true))
            if (!c.isTrigger) return true;
        return false;
    }

    static bool In(Vector2Int c, int w, int h) => c.x >= 1 && c.x < w - 1 && c.y >= MinY && c.y <= MaxY && c.y < h;

    static IEnumerable<Vector2Int> Cells(bool[,] free, int w, int h)
    {
        for (int x = 1; x < w - 1; x++)
            for (int y = MinY; y <= MaxY && y < h; y++)
                if (free[x, y]) yield return new Vector2Int(x, y);
    }

    static bool NearTaken(Vector2Int c, List<Vector2Int> taken)
    {
        foreach (var t in taken)
            if (Mathf.Abs(t.x - c.x) <= 1 && Mathf.Abs(t.y - c.y) <= 1) return true;
        return false;
    }

    /// <summary>Сколько проходимых клеток достижимо из start (поиск в ширину).</summary>
    static int Reach(bool[,] walk, Vector2Int start)
    {
        int w = walk.GetLength(0), h = walk.GetLength(1);
        if (!walk[start.x, start.y])
        {
            // Маг стоит не ровно в клетке — взять ближайшую проходимую
            float best = float.MaxValue;
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    if (walk[x, y] && (new Vector2Int(x, y) - start).sqrMagnitude < best) { best = (new Vector2Int(x, y) - start).sqrMagnitude; start = new Vector2Int(x, y); }
            if (best == float.MaxValue) return 0;
        }
        var seen = new bool[w, h];
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(start);
        seen[start.x, start.y] = true;
        int count = 0;
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            count++;
            foreach (var d in Dirs)
            {
                var n = c + d;
                if (n.x < 0 || n.y < 0 || n.x >= w || n.y >= h || seen[n.x, n.y] || !walk[n.x, n.y]) continue;
                seen[n.x, n.y] = true;
                queue.Enqueue(n);
            }
        }
        return count;
    }

    static int Count(Dictionary<PropCost, int> counts, PropCost p) => counts.TryGetValue(p, out int n) ? n : 0;
}
