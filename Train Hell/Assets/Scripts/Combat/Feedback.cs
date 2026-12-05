using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Единая шкала отдачи ударов: тряска камеры + стоп-кадр (короткое замедление времени).
/// Все события боя зовут Feedback.Impact с одним из уровней, поэтому игра остаётся соразмерной:
/// самая сильная отдача — только у смерти мага и босса.
/// Сила тряски — клавиша N (100% → 50% → 0%), хранится в PlayerPrefs.
/// </summary>
public static class Feedback
{
    public enum Tier
    {
        Tiny,   // мелочь: блок пули
        Small,  // попадание заклинанием, сломанный ящик
        Medium, // убийство, реакция стихий, бросок предмета во врага
        Large,  // маг ранен, взрыв, вторая фаза босса
        Huge,   // смерть мага или босса
    }

    //                                     Tiny   Small  Medium Large  Huge
    static readonly float[] Trauma =     { 0.10f, 0.20f, 0.40f, 0.65f, 1.00f };
    static readonly float[] StopSeconds = { 0.00f, 0.02f, 0.05f, 0.09f, 0.20f };
    const float StopTimeScale = 0.05f;
    const string ShakeKey = "TH.shakeScale";

    static float shakeScale = -1f;
    static float stopUntil;
    static bool stopping;
    static Runner runner;

    /// <summary>Множитель тряски из настроек (0 — выключена).</summary>
    public static float ShakeScale
    {
        get { if (shakeScale < 0f) shakeScale = PlayerPrefs.GetFloat(ShakeKey, 1f); return shakeScale; }
        set { shakeScale = Mathf.Clamp01(value); PlayerPrefs.SetFloat(ShakeKey, shakeScale); }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        shakeScale = -1f;
        stopping = false;
        runner = null;
    }

    public static void Impact(Tier tier)
    {
        CameraFollow.AddTrauma(Trauma[(int)tier]);
        HitStop(StopSeconds[(int)tier]);
    }

    /// <summary>
    /// Стоп-кадр в реальном времени. Удар во время уже идущего стоп-кадра не начинает новый,
    /// а только продлевает текущий, если он длиннее — так очередь попаданий не «залипает».
    /// </summary>
    public static void HitStop(float seconds)
    {
        if (seconds <= 0f) return;
        EnsureRunner();
        float end = Time.unscaledTime + seconds;
        if (stopping) { stopUntil = Mathf.Max(stopUntil, end); return; }
        stopping = true;
        stopUntil = end;
        Time.timeScale = StopTimeScale;
    }

    static void EnsureRunner()
    {
        if (runner != null) return;
        var go = new GameObject("Feedback");
        Object.DontDestroyOnLoad(go);
        runner = go.AddComponent<Runner>();
    }

    static void EndStop()
    {
        if (!stopping) return;
        stopping = false;
        Time.timeScale = 1f;
    }

    class Runner : MonoBehaviour
    {
        void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
        void OnSceneLoaded(Scene s, LoadSceneMode m) => EndStop(); // переход в другой вагон посреди стоп-кадра

        void Update()
        {
            if (stopping && Time.unscaledTime >= stopUntil) EndStop();
        }

        void OnDestroy() => EndStop();
    }
}
