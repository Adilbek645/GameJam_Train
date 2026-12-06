using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Появление босса-задачи: белая вспышка, кинорамка (чёрные полосы сверху и снизу), через центр экрана
/// пролетает плашка «MILLENNIUM PROBLEM II · P vs NP · P = NP ?» в цвете фигуры босса, звучит удар.
/// На плашке стоит сам босс — его фигура ×2, падает сверху, приземляется и покачивается.
/// Босс в это время не стреляет (HoldAttacks), игрок ходит свободно. Вызывается из Enemy.Spawn.
/// </summary>
public class BossIntro : MonoBehaviour
{
    public const float Duration = 3f;
    /// <summary>Плашка на экране — полоска босса ждёт и заполняется после неё.</summary>
    public static bool Showing { get; private set; }
    public static float ShownAt { get; private set; } = -100f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Showing = false; ShownAt = -100f; }

    static readonly string[] Roman = { "I", "II", "III", "IV", "V", "VI" };

    public static void Show(Enemy boss)
    {
        if (boss == null) return;
        string id = boss.Definition.name.StartsWith("boss_") ? boss.Definition.name.Substring(5) : "";
        var problem = ShapeBestiary.GetProblem(id);
        string title = problem != null ? problem.title : boss.Definition.displayName;
        string formula = problem != null ? problem.formula : "";
        Color color = problem != null && problem.spec != null ? problem.spec.color : UIKit.Bad;
        Sprite[] walk = problem != null && problem.spec != null ? BossBarArt.Walk(problem) : null;

        boss.HoldAttacks(Duration + 0.5f);
        var go = new GameObject("BossIntro");
        go.AddComponent<BossIntro>().StartCoroutine(go.GetComponent<BossIntro>().Run(title, formula, color, walk));
    }

    // Лента ниже центра — над ней помещается фигура босса до верхней кинорамки
    const float BandY = -26f;

    IEnumerator Run(string title, string formula, Color color, Sprite[] walk)
    {
        Showing = true;
        ShownAt = Time.unscaledTime;
        var canvas = UIKit.CreateCanvas(transform, "Canvas", 250).transform;

        var flash = UIKit.StretchImage(canvas, "Flash", new Color(1f, 1f, 1f, 0.55f));
        var top = UIKit.Image(canvas, "BarTop", new Vector2(0.5f, 1f), new Vector2(0, 24), new Vector2(400, 22), Color.black);
        var bottom = UIKit.Image(canvas, "BarBottom", new Vector2(0.5f, 0f), new Vector2(0, -24), new Vector2(400, 22), Color.black);

        // Плашка: тёмная лента с неоновыми краями в цвете босса
        var band = UIKit.Rect(canvas, "Band", new Vector2(0.5f, 0.5f), new Vector2(-400, BandY), new Vector2(400, 46));
        UIKit.StretchImage(band, "Fill", new Color(0.02f, 0.02f, 0.06f, 0.9f));
        Color edge = Color.Lerp(color, Color.white, 0.25f);
        UIKit.Image(band, "EdgeTop", new Vector2(0.5f, 1f), Vector2.zero, new Vector2(400, 1), edge);
        UIKit.Image(band, "EdgeBottom", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(400, 1), edge);
        UIKit.Image(band, "GlowTop", new Vector2(0.5f, 1f), new Vector2(0, -1), new Vector2(400, 1), color * new Color(1, 1, 1, 0.35f));
        UIKit.Image(band, "GlowBottom", new Vector2(0.5f, 0f), new Vector2(0, 1), new Vector2(400, 1), color * new Color(1, 1, 1, 0.35f));

        int number = Mathf.Clamp(RunState.ClassIndex, 0, Roman.Length - 1);
        UIKit.Label(band, $"MILLENNIUM PROBLEM  {Roman[number]}", 8, UIKit.Gold, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -4), new Vector2(300, 10));
        var name = UIKit.Fit(UIKit.Label(band, title.ToUpperInvariant(), 16, Color.white, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(300, 18)));
        var formulaText = UIKit.Label(band, formula, 8, edge, TextAnchor.LowerCenter, new Vector2(0.5f, 0f), new Vector2(0, 3), new Vector2(300, 10));

        // Сам босс стоит на ленте (ребёнок ленты — въезжает и уезжает вместе с ней). Ровно ×2 — пиксели не плывут.
        Image hero = null;
        float heroRest = 0f;
        if (walk != null && walk.Length > 0 && walk[0] != null)
        {
            Vector2 size = walk[0].rect.size * 2f;
            heroRest = -6f; // опора — низ рисунка; внизу 3 пустых пикселя (×2), так фигура касается края ленты
            hero = UIKit.Image(band, "Boss", new Vector2(0.5f, 1f), new Vector2(0, heroRest + 60f), size, Color.white, walk[0]);
            hero.rectTransform.pivot = new Vector2(0.5f, 0f); // сплющивание — от земли
            hero.rectTransform.anchoredPosition = new Vector2(0, heroRest + 60f);
            hero.enabled = false;
        }

        Sfx.Play("boss_intro", 1f, 1f, 0f);
        Feedback.Impact(Feedback.Tier.Large);

        // Въезд: вспышка гаснет, полосы выезжают, плашка влетает слева
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.35f)
        {
            float k = UIKit.EaseOutCubic(t);
            flash.color = new Color(1f, 1f, 1f, 0.55f * (1f - t));
            top.rectTransform.anchoredPosition = new Vector2(0, Mathf.Round(Mathf.Lerp(24, 0, k)));
            bottom.rectTransform.anchoredPosition = new Vector2(0, Mathf.Round(Mathf.Lerp(-24, 0, k)));
            band.anchoredPosition = new Vector2(Mathf.Round(Mathf.Lerp(-400, 0, k)), BandY);
            yield return null;
        }
        flash.enabled = false;
        band.anchoredPosition = new Vector2(0, BandY);

        // Пауза: имя чуть мерцает цветом босса — «живое»
        // Босс падает сверху за 0.25 с, сплющивается при приземлении, дальше дышит кадрами ходьбы.
        float hold = Duration - 0.35f - 0.4f;
        if (hero != null) hero.enabled = true;
        bool landed = false;
        for (float t = 0f; t < hold; t += Time.unscaledDeltaTime)
        {
            name.color = Color.Lerp(Color.white, Color.Lerp(color, Color.white, 0.5f), Mathf.PingPong(t * 2.2f, 1f) * 0.6f);
            formulaText.color = Color.Lerp(edge, Color.white, Mathf.PingPong(t * 3f, 1f) * 0.4f);
            if (hero != null)
            {
                var rt = hero.rectTransform;
                const float fall = 0.25f, squash = 0.16f;
                if (t < fall)
                    rt.anchoredPosition = new Vector2(0, Mathf.Round(Mathf.Lerp(heroRest + 60f, heroRest, UIKit.EaseInCubic(t / fall))));
                else
                {
                    if (!landed)
                    {
                        landed = true;
                        Feedback.Impact(Feedback.Tier.Medium);
                        Sfx.Play("power_shot", 0.8f, 0.7f, 0f);
                    }
                    rt.anchoredPosition = new Vector2(0, heroRest);
                    float k = Mathf.Clamp01((t - fall) / squash);
                    float s = k < 1f ? Mathf.Sin(k * Mathf.PI) * 0.18f : 0f;
                    rt.localScale = new Vector3(1f + s, 1f - s, 1f);
                    hero.sprite = walk[Mathf.FloorToInt(t * 6f) % walk.Length];
                }
            }
            yield return null;
        }

        // Выезд вправо, полосы уходят
        Showing = false;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.4f)
        {
            float k = UIKit.EaseInCubic(t);
            band.anchoredPosition = new Vector2(Mathf.Round(Mathf.Lerp(0, 420, k)), BandY);
            top.rectTransform.anchoredPosition = new Vector2(0, Mathf.Round(Mathf.Lerp(0, 24, k)));
            bottom.rectTransform.anchoredPosition = new Vector2(0, Mathf.Round(Mathf.Lerp(0, -24, k)));
            yield return null;
        }
        Destroy(gameObject);
    }

    void OnDestroy() => Showing = false;
}
