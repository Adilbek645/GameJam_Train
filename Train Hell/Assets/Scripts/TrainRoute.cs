using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Маршрут поезда: вагоны по порядку. Последний — локомотив с машинистом-боссом.
/// Сцены должны быть в Build Settings (их добавляет Train Hell → Собрать все вагоны).
/// </summary>
public static class TrainRoute
{
    public static readonly string[] Scenes =
    {
        "Wagon_Winter", "Wagon_Boiler", "Wagon_Cargo", "Wagon_Luxury", "Wagon_Engine",
    };

    public static readonly string[] Titles =
    {
        "Зимний вагон", "Котельная", "Грузовой вагон", "Люкс", "Локомотив",
    };

    /// <summary>Индекс текущего вагона в маршруте (-1 — сцена не из маршрута).</summary>
    public static int CurrentIndex => System.Array.IndexOf(Scenes, SceneManager.GetActiveScene().name);
    public static bool IsLastWagon => CurrentIndex == Scenes.Length - 1;
    public static string CurrentTitle => CurrentIndex >= 0 ? Titles[CurrentIndex] : SceneManager.GetActiveScene().name;

    /// <summary>Перейти в следующий вагон, взяв с собой сердца мага.</summary>
    public static void GoToNextWagon()
    {
        int next = CurrentIndex + 1;
        if (next <= 0 || next >= Scenes.Length) return;
        if (PlayerHealth.Instance != null) PlayerHealth.CarryOver(PlayerHealth.Instance.Hearts);
        SceneManager.LoadScene(Scenes[next]);
    }

    /// <summary>Начать заново этот вагон с полным здоровьем (после смерти).</summary>
    public static void RestartWagon()
    {
        PlayerHealth.CarryOver(-1);
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>Начать поездку с первого вагона (после победы).</summary>
    public static void RestartRun()
    {
        PlayerHealth.CarryOver(-1);
        SceneManager.LoadScene(Scenes[0]);
    }
}
