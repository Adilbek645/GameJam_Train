using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Оформление класса «цифрового» поезда: пол и стены слегка в цвете класса, над полом медленно плывут
/// полупрозрачные символы своего раздела математики (Арифметика: + − × ÷, Матанализ: ∫ ∂ Σ ∞…).
/// Ставит WagonEnvironment при загрузке вагона.
/// </summary>
public class MathTheme : MonoBehaviour
{
    const float Pixel = 1f / 16f;

    class Glyph { public Transform t; public TextMesh text; public Vector2 pos, vel; public float phase, alpha; }
    Glyph[] glyphs;
    Rect area;

    public static void Apply(Scene scene)
    {
        var type = RunState.CurrentType ?? WagonCatalog.TypeForScene(scene.name);
        if (type == null) return;

        // Вагон — в «цифровой» палитре класса
        DigitalSkin.Apply(scene, type.tint);
        // Терминалы-функции на стене: управление окружением
        FunctionTerminal.Place(scene);

        var go = new GameObject("MathTheme");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<MathTheme>().Build(type.id);
    }

    static string[] SymbolsFor(string id) => id switch
    {
        "cargo" => new[] { "+", "−", "×", "÷", "=", "1", "2", "3", "7", "%" },          // Арифметика
        "winter" => new[] { "π", "θ", "°", "∠", "Δ", "r²", "a²+b²", "90°" },           // Геометрия
        "boiler" => new[] { "x", "y²", "λ", "a+b", "x=?", "ax+b", "(x)", "x³" },       // Алгебра
        "luxury" => new[] { "∫", "∂", "dx", "Σ", "∞", "lim", "f'", "e^x" },            // Матанализ
        _ => new[] { "0", "1" },
    };

    void Build(string id)
    {
        area = new Rect(1f, 1.2f, 30f, 7f);
        var spawner = FindAnyObjectByType<WaveSpawner>();
        if (spawner != null) area = spawner.spawnArea;
        var symbols = SymbolsFor(id);
        var type = RunState.CurrentType;
        Color tint = type != null ? Color.Lerp(type.tint, Color.white, 0.4f) : Color.white;
        var rnd = new System.Random(id.GetHashCode());

        glyphs = new Glyph[18];
        for (int i = 0; i < glyphs.Length; i++)
        {
            var g = new Glyph
            {
                pos = new Vector2(area.xMin + (float)rnd.NextDouble() * area.width, area.yMin + (float)rnd.NextDouble() * area.height),
                vel = new Vector2(0.15f + (float)rnd.NextDouble() * 0.25f, 0.05f + (float)rnd.NextDouble() * 0.1f),
                phase = (float)rnd.NextDouble() * 10f,
                alpha = 0.08f + (float)rnd.NextDouble() * 0.1f,
            };
            var child = new GameObject("Symbol");
            child.transform.SetParent(transform, false);
            g.t = child.transform;
            g.text = child.AddComponent<TextMesh>();
            var font = PixelFont.Font;
            g.text.font = font;
            g.text.text = symbols[rnd.Next(symbols.Length)];
            g.text.fontSize = PixelFont.Size;
            g.text.characterSize = 10f * Pixel * (rnd.NextDouble() < 0.3 ? 2f : 1f);
            g.text.anchor = TextAnchor.MiddleCenter;
            g.text.color = new Color(tint.r, tint.g, tint.b, g.alpha);
            var mr = child.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingOrder = -40; // над полом и стенами, под предметами и врагами
            glyphs[i] = g;
        }
    }

    void Update()
    {
        if (glyphs == null) return;
        float dt = Time.deltaTime;
        foreach (var g in glyphs)
        {
            g.pos += g.vel * dt;
            if (g.pos.x > area.xMax) g.pos.x = area.xMin;
            if (g.pos.y > area.yMax) g.pos.y = area.yMin;
            float bob = Mathf.Sin(Time.time * 0.8f + g.phase) * 0.15f;
            g.t.position = new Vector3(Mathf.Round(g.pos.x / Pixel) * Pixel, Mathf.Round((g.pos.y + bob) / Pixel) * Pixel, 0f);
        }
    }
}
