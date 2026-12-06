using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Сохранение забега: при входе в каждый вагон (RunDirector.Start) в PlayerPrefs пишется снимок —
/// номер вагона, класс, модификатор, задачи-боссы, сердца, улучшения, время. Вышел посреди боя или закрыл игру —
/// в главном меню появляется «Continue», и забег продолжается с начала этого же вагона.
/// Снимок стирается, когда забег кончился (смерть или победа, RunState.EndRun) и при новом забеге / Restart.
/// Выход в меню из паузы снимок НЕ стирает — ради этого он и нужен.
/// </summary>
public static class RunSave
{
    const string Key = "TrainHell.Run.Save";
    const int Version = 1;

    [Serializable]
    public class Data
    {
        public int version;
        public int wagon, classIndex, carInClass, hearts, bonusHearts, problems;
        public string type, modifier, boss;
        public bool reviveUsed;
        public float elapsed;
        public List<string> usedClasses = new List<string>();
        public List<string> usedBosses = new List<string>();
        public List<string> upgrades = new List<string>();
        public List<int> stacks = new List<int>();
    }

    public static bool Exists => Load() != null;

    /// <summary>Короткая строка для меню: «Car 7 · Geometry».</summary>
    public static string Summary
    {
        get
        {
            var d = Load();
            if (d == null) return "";
            var t = Array.Find(WagonCatalog.Types, x => x.id == d.type);
            return $"Car {d.wagon}" + (t != null ? $" · {t.title}" : "");
        }
    }

    /// <summary>Записать снимок текущего вагона (вызывается после настройки игрока в вагоне).</summary>
    public static void Save(int heartsNow)
    {
        if (!RunState.Started || RunState.Ended) return;
        var d = RunState.Snapshot();
        d.version = Version;
        d.hearts = heartsNow;
        Loadout.WriteTo(d.upgrades, d.stacks);
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(d));
        PlayerPrefs.Save();
    }

    public static void Clear()
    {
        if (!PlayerPrefs.HasKey(Key)) return;
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
    }

    static Data Load()
    {
        string json = PlayerPrefs.GetString(Key, "");
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            var d = JsonUtility.FromJson<Data>(json);
            if (d == null || d.version != Version || string.IsNullOrEmpty(d.type)) return null;
            if (Array.Find(WagonCatalog.Types, x => x.id == d.type) == null) return null;
            return d;
        }
        catch (Exception) { return null; } // битое сохранение — как будто его нет
    }

    /// <summary>Восстановить забег из снимка. Возвращает сцену вагона или null, если снимка нет.</summary>
    public static string Restore()
    {
        var d = Load();
        if (d == null) return null;
        RunState.Restore(d);
        Loadout.ReadFrom(d.upgrades, d.stacks);
        return RunState.CurrentType.scene;
    }
}
