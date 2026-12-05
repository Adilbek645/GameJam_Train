using System;
using UnityEngine;

/// <summary>
/// Мана мага. Каждое заклинание тратит ману (SpellCaster.ManaCost), она восстанавливается сама.
/// Значения живут в RunState, чтобы переходить между вагонами.
/// </summary>
public class PlayerMana : MonoBehaviour
{
    /// <summary>Попытка выстрела без маны — HUD мигает полоской.</summary>
    public static event Action Empty;

    public float Current => RunState.Mana;
    public float Max => RunState.MaxMana;

    float sinceSpend = 10f;
    float emptyCooldown;

    public bool TrySpend(float cost)
    {
        if (RunState.Mana + 0.001f < cost)
        {
            if (emptyCooldown <= 0f) { Empty?.Invoke(); emptyCooldown = 0.4f; }
            return false;
        }
        RunState.Mana -= cost;
        sinceSpend = 0f;
        return true;
    }

    public void Restore(float amount) => RunState.Mana = Mathf.Min(RunState.MaxMana, RunState.Mana + amount);

    void Update()
    {
        float dt = Time.deltaTime;
        emptyCooldown -= dt;
        sinceSpend += dt;
        // Пока маг не стреляет, мана течёт быстрее
        float rate = RunState.ManaRegen * (sinceSpend > 1f ? 1.6f : 1f);
        RunState.Mana = Mathf.Min(RunState.MaxMana, RunState.Mana + rate * dt);
    }
}
