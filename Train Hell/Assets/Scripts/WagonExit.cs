using System;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Дверь в следующий вагон (правый торец). Закрыта, пока не зачищены все волны;
/// потом тайлы двери меняются на открытые (без коллизии), и маг проходит дальше, просто зайдя в проём.
/// </summary>
public class WagonExit : MonoBehaviour
{
    public static event Action Opened;

    [Tooltip("Тайлмап стен, где стоит дверь")]
    public Tilemap walls;
    [Tooltip("Клетки двери")]
    public Vector3Int[] doorCells = { new Vector3Int(31, 4, 0), new Vector3Int(31, 5, 0) };
    [Tooltip("Чем заменить клетки двери при открытии (пусто — убрать тайл, под ним виден пол)")]
    public TileBase[] openTiles;
    [Tooltip("Маг проходит дальше, когда его X больше этого")]
    public float exitX = 31.1f;

    public bool IsOpen { get; private set; }

    void OnEnable() => WaveSpawner.AllWavesCleared += Open;
    void OnDisable() => WaveSpawner.AllWavesCleared -= Open;

    public void Open()
    {
        if (IsOpen || (RunState.Started ? RunState.IsFinalCar : TrainRoute.IsLastWagon)) return;
        IsOpen = true;
        if (walls != null)
            for (int i = 0; i < doorCells.Length; i++)
                walls.SetTile(doorCells[i], openTiles != null && i < openTiles.Length ? openTiles[i] : null);
        Opened?.Invoke();
    }

    void Update()
    {
        if (!IsOpen) return;
        var p = PlayerHealth.Instance;
        if (p == null || p.IsDead) return;
        if (GameMenus.Blocking) return;
        if (p.transform.position.x >= exitX) TrainRoute.GoToNextWagon();
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawLine(new Vector3(exitX, 0f), new Vector3(exitX, 11f));
    }
}
