using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Окружение вагона, которым управляет маг. Ставится само в каждый вагон маршрута при загрузке сцены:
///   везде — анимация езды (RideScenery) и предметы по очкам (PropGenerator);
///   зимний — лужи талой воды; котельная — паровые клапаны и лужи конденсата;
///   грузовой — бочки с маслом вместо обычных и подтёк масла; люкс — пролитая вода; локомотив — масло у топки.
/// </summary>
public class WagonEnvironment : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Ensure(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure(scene);

    static void Ensure(Scene scene)
    {
        if (System.Array.IndexOf(TrainRoute.Scenes, scene.name) < 0) return;
        if (FindAnyObjectByType<WagonEnvironment>() != null) return;
        var go = new GameObject("WagonEnvironment");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<WagonEnvironment>().Setup(scene);
    }

    public static string BiomeOf(string scene)
    {
        switch (scene)
        {
            case "Wagon_Winter": return "winter";
            case "Wagon_Boiler": return "boiler";
            case "Wagon_Cargo": return "cargo";
            case "Wagon_Luxury": return "luxury";
            default: return "engine";
        }
    }

    void Setup(Scene scene)
    {
        string biome = BiomeOf(scene.name);
        var walls = FindObjectsByType<Tilemap>().FirstOrDefault(t => t.gameObject.scene == scene && t.name == "Walls");
        var mat = RunArt.I.spriteMaterial;

        // Ящики и бочки по очкам (ProcGenConfig) — до бочек с маслом и луж, которые на них смотрят
        PropGenerator.Generate(scene, walls, biome);
        gameObject.AddComponent<RideScenery>().Build(biome, walls, mat);

        switch (biome)
        {
            case "winter":
                Puddles(FloorPool.Liquid.Water, (8f, 3f, 1.2f), (16f, 6.2f, 1f), (24.5f, 2.6f, 1.3f));
                break;
            case "boiler":
                RemoveSteamPipes(); // паровые клапаны не вписываются в «цифровой» поезд
                Puddles(FloorPool.Liquid.Water, (15f, 2.2f, 1f), (28.5f, 3f, 0.9f));
                break;
            case "cargo":
                // Масляные бочки и масло убраны — обычные бочки остаются разрушаемыми укрытиями
                Puddles(FloorPool.Liquid.Water, (20f, 2.2f, 0.9f));
                break;
            case "luxury":
                Puddles(FloorPool.Liquid.Water, (12.5f, 5.8f, 1f), (26f, 4.2f, 1f));
                break;
            default:
                Puddles(FloorPool.Liquid.Water, (6f, 4.2f, 1f));
                break;
        }
        MathTheme.Apply(scene); // «цифровой» вагон в цвете класса и плывущие символы
    }

    // ---------- лужи с начала вагона ----------
    static readonly Collider2D[] overlap = new Collider2D[8];

    static void Puddles(FloorPool.Liquid liquid, params (float x, float y, float scale)[] spots)
    {
        foreach (var (x, y, s) in spots)
        {
            var p = new Vector2(x, y);
            if (Blocked(p)) p += Vector2.right * 1.5f;   // под мебелью — сдвинуть
            if (Blocked(p)) continue;
            FloorPool.Spawn(p, liquid, s);
        }
    }

    static bool Blocked(Vector2 p)
    {
        int n = Physics2D.OverlapCircle(p, 0.4f, ContactFilter2D.noFilter, overlap);
        for (int i = 0; i < n; i++)
            if (!overlap[i].isTrigger && overlap[i].GetComponentInParent<Destructible>() == null) return true;
        return false;
    }

    // ---------- котельная: клапаны ----------
    /// <summary>Трубы паровых клапанов в котельной — убрать вместе с коллизией.</summary>
    void RemoveSteamPipes()
    {
        foreach (var r in FindObjectsByType<SpriteRenderer>())
            if (r.gameObject.scene == gameObject.scene && r.sprite != null && r.sprite.name.StartsWith("steam_pipe"))
                r.gameObject.SetActive(false);
    }

    void SetupValves()
    {
        var pipes = FindObjectsByType<SpriteRenderer>()
            .Where(r => r.gameObject.scene == gameObject.scene && r.sprite != null && r.sprite.name.StartsWith("steam_pipe"))
            .ToList();
        if (pipes.Count == 0) return;

        // Ещё два клапана между топками — по клапану на каждый пролёт
        var template = pipes[0];
        foreach (float x in new[] { 15f, 29f })
        {
            if (pipes.Any(p => Mathf.Abs(p.transform.position.x - x) < 2f)) continue;
            var copy = Instantiate(template.gameObject, new Vector3(x, template.transform.position.y, 0f), Quaternion.identity, template.transform.parent);
            copy.name = "steam_pipe_extra";
            pipes.Add(copy.GetComponent<SpriteRenderer>());
        }
        foreach (var p in pipes)
        {
            if (p.GetComponent<SteamValve>() != null) continue;
            if (p.GetComponent<Collider2D>() == null) p.gameObject.AddComponent<BoxCollider2D>();
            p.gameObject.AddComponent<SteamValve>();
        }
    }

    // ---------- грузовой: бочки с маслом ----------
    void SetupOilBarrels()
    {
        var sprite = RunArt.Sprite("oil_barrel");
        foreach (var d in FindObjectsByType<Destructible>())
        {
            if (d.gameObject.scene != gameObject.scene) continue;
            var r = d.GetComponent<SpriteRenderer>();
            if (r == null || r.sprite == null || !r.sprite.name.Contains("barrel")) continue;
            if (sprite != null) r.sprite = sprite;
            if (d.GetComponent<OilBarrel>() == null) d.gameObject.AddComponent<OilBarrel>();
        }
    }
}
