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
        "Winter Car", "Boiler Room", "Cargo Car", "Luxury Car", "The Engine",
    };

    /// <summary>Индекс текущего вагона в маршруте (-1 — сцена не из маршрута).</summary>
    public static int CurrentIndex => System.Array.IndexOf(Scenes, SceneManager.GetActiveScene().name);
    public static bool IsLastWagon => CurrentIndex == Scenes.Length - 1;
    public static string CurrentTitle => CurrentIndex >= 0 ? Titles[CurrentIndex] : SceneManager.GetActiveScene().name;

    /// <summary>
    /// Маг вышел в дверь. В забеге — открыть выбор следующего вагона и модификатора (WagonSelectScreen),
    /// без забега (сцена запущена отдельно) — просто следующий вагон по порядку.
    /// </summary>
    public static void GoToNextWagon()
    {
        if (RunState.Started) { WagonSelectScreen.Open(); return; }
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

    /// <summary>Новый забег с первого вагона: сброс уровня, заклинаний и модификаторов (после смерти или победы).</summary>
    public static void RestartRun()
    {
        PlayerHealth.CarryOver(-1);
        RunState.Reset();
        GameMenus.ResetAll();
        SceneManager.LoadScene(Scenes[0]);
    }
}
