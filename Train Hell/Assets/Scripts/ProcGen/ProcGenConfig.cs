using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Процедурная генерация вагона на очках. У каждого врага и предмета есть цена;
/// вагон получает бюджет и тратит его на случайный набор (дороже враг — реже и меньше их в волне).
/// Ассет — Resources/ProcGen.asset (Train Hell → Процедурная генерация → Открыть настройки).
/// </summary>
[CreateAssetMenu(menuName = "Train Hell/Процедурная генерация", fileName = "ProcGen")]
public class ProcGenConfig : ScriptableObject
{
    [Header("Враги")]
    [Tooltip("Генерировать волны по очкам (выкл — волны из сцены, как раньше)")]
    public bool generateEnemies = true;
    [Tooltip("Очков на первую волну первого вагона")]
    public float waveBudget = 7f;
    [Tooltip("+ очков к волне за каждый пройденный вагон")]
    public float budgetPerWagon = 2f;
    [Tooltip("Каждая следующая волна вагона дороже: волна i получает ×(1 + i × это)")]
    public float budgetGrowthPerWave = 0.5f;
    [Tooltip("Волн в обычном вагоне")]
    [Min(1)] public int waves = 3;
    [Tooltip("Волн перед боссом в вагоне с боссом (сама волна босса берётся из сцены)")]
    [Min(0)] public int wavesBeforeBoss = 1;
    [Tooltip("Не больше врагов в одной волне")]
    [Min(1)] public int maxEnemiesPerWave = 10;
    [Tooltip("Повторы одного врага в волне реже: вес × это^(сколько уже выбрано)")]
    [Range(0.1f, 1f)] public float repeatPenalty = 0.6f;
    [Tooltip("Во сколько раз чаще враг встречается в «родном» вагоне")]
    [Min(1f)] public float homeBonus = 4f;
    public List<EnemyCost> enemies = new List<EnemyCost>();

    [Header("Предметы (укрытия и снаряды для телекинеза)")]
    [Tooltip("Расставлять предметы по очкам")]
    public bool generateProps = true;
    [Tooltip("Убрать ломаемые предметы, расставленные в сцене вручную (ящики, бочки), и поставить сгенерированные")]
    public bool replaceSceneProps = true;
    [Tooltip("Очков на предметы в вагоне")]
    public float propBudget = 16f;
    [Tooltip("+ очков на предметы за каждый пройденный вагон (может быть и минус)")]
    public float propBudgetPerWagon = 0f;
    [Tooltip("Предметы займут не больше этой доли свободного пола")]
    [Range(0.02f, 0.4f)] public float maxFloorFill = 0.14f;
    [Tooltip("Свободно вокруг точки появления мага, юнитов")]
    public float clearAroundPlayer = 2.5f;
    public List<PropCost> props = new List<PropCost>();

    [Header("Вагоны: множители бюджета")]
    public List<BiomeBudget> biomes = new List<BiomeBudget>();

    [Header("Отладка")]
    [Tooltip("0 — каждый раз по-новому; другое число — всегда один и тот же расклад")]
    public int seed;
    [Tooltip("Писать состав волн и предметов в консоль")]
    public bool log = true;

    static ProcGenConfig instance;
    static bool searched;

    public static ProcGenConfig I
    {
        get
        {
            if (instance == null && !searched)
            {
                searched = true;
                instance = Resources.Load<ProcGenConfig>("ProcGen");
            }
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; searched = false; }

    public BiomeBudget Biome(string id)
    {
        foreach (var b in biomes)
            if (b.biome == id) return b;
        return BiomeBudget.Default;
    }

    /// <summary>Случайность для вагона: по seed — повторяемая, иначе новая каждый раз.</summary>
    public System.Random NewRandom(string biome, int wagonNumber, int salt)
    {
        if (seed == 0) return new System.Random(Environment.TickCount ^ (salt * 7919) ^ biome.GetHashCode());
        return new System.Random(seed * 31 + wagonNumber * 7919 + biome.GetHashCode() + salt);
    }

    /// <summary>Номер вагона в забеге (1 — первый); вагон, запущенный отдельно, — по порядку маршрута.</summary>
    public static int WagonNumber => RunState.Started ? RunState.WagonNumber : Mathf.Max(1, TrainRoute.CurrentIndex + 1);

    public static bool HomeOf(string list, string biome)
    {
        if (string.IsNullOrEmpty(list)) return false;
        foreach (var s in list.Split(','))
            if (s.Trim() == biome) return true;
        return false;
    }
}

[Serializable]
public class EnemyCost
{
    public EnemyDefinition enemy;
    [Tooltip("Цена в очках")]
    [Min(1)] public int cost = 2;
    [Tooltip("Насколько часто выбирается (0 — никогда)")]
    [Min(0f)] public float weight = 1f;
    [Tooltip("Появляется начиная с этого вагона забега")]
    [Min(1)] public int fromWagon = 1;
    [Tooltip("Не больше стольких в одной волне")]
    [Min(1)] public int maxPerWave = 6;
    [Tooltip("«Родные» вагоны через запятую: winter, boiler, cargo, luxury, engine — там встречается чаще")]
    public string home = "";
    [Tooltip("Только в родных вагонах")]
    public bool onlyHome;
}

[Serializable]
public class PropCost
{
    [Tooltip("Префаб предмета (Assets/Prefabs/Props): спрайт, коллайдер, Destructible")]
    public GameObject prefab;
    [Tooltip("Цена в очках")]
    [Min(1)] public int cost = 2;
    [Min(0f)] public float weight = 1f;
    [Tooltip("Вагоны через запятую: winter, boiler, cargo, luxury, engine (пусто — везде)")]
    public string biomes = "";
    [Tooltip("Ставится кучкой из стольких штук (от–до), рядом друг с другом")]
    public Vector2Int cluster = new Vector2Int(1, 1);
    [Tooltip("Не больше стольких в вагоне")]
    [Min(1)] public int maxCount = 8;
}

[Serializable]
public class BiomeBudget
{
    [Tooltip("winter, boiler, cargo, luxury, engine")]
    public string biome = "winter";
    [Tooltip("× очков на врагов")]
    public float enemies = 1f;
    [Tooltip("× очков на предметы")]
    public float props = 1f;

    public static readonly BiomeBudget Default = new BiomeBudget { biome = "", enemies = 1f, props = 1f };
}
