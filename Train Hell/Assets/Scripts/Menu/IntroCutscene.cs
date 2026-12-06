using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Катсцена перед первым забегом за сеанс (из главного меню, после затемнения):
///   1. «24 мая 2000, Париж» — семь задач тысячелетия по миллиону долларов;
///   2. семь формул загораются, одна (Пуанкаре) решена — шесть осталось;
///   3. шесть формул краснеют и уходят в «цифровой» поезд (фон меню);
///   4. квадрат падает в кадр — «твоя пушка стреляет доказательствами»;
///   5. заголовок BULLET TRAIN.
/// Любая клавиша / клик / A — дописать строку или перейти дальше; Esc / B / Start — пропустить всё.
/// Всё строится кодом на холсте 320×180, арт — общий с меню (MainMenuBackdrop) и игрой (ShapeArt).
/// </summary>
public class IntroCutscene : MonoBehaviour
{
    static bool seenThisSession;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => seenThisSession = false;

    /// <summary>Показать, если в этом сеансе ещё не показывали. Ждать в корутине: yield return IntroCutscene.PlayOnce(...).</summary>
    public static IEnumerator PlayOnce(Transform parent)
    {
        if (seenThisSession) yield break;
        seenThisSession = true;
        var go = new GameObject("IntroCutscene");
        // Без родителя: холст внутри холста меню становится вложенным и сжимается до его рамки, а нужен весь экран
        var cut = go.AddComponent<IntroCutscene>();
        yield return cut.StartCoroutine(cut.Run());
        Destroy(go);
    }

    static readonly string[] Formulas = { "P = NP ?", "ζ(s) = 0", "∇·u = 0", "Δ > 0", "H(p,p)", "L(E,1)", "S³" };
    const int Solved = 6; // гипотеза Пуанкаре (S³) — доказана в 2003

    Transform canvas;
    Image black;
    Text caption;
    bool skipAll;

    IEnumerator Run()
    {
        canvas = UIKit.CreateCanvas(transform, "Canvas", 500).transform;
        UIKit.StretchImage(canvas, "Back", DigitalSkin.Background).raycastTarget = true;
        var stage = UIKit.Stretch(canvas, "Stage");
        var strip = UIKit.Image(canvas, "CaptionStrip", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(400, 30), new Color(0f, 0f, 0f, 0.7f));
        caption = UIKit.Label(strip.transform, "", 8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 24));
        black = UIKit.StretchImage(canvas, "Fade", Color.black);
        black.raycastTarget = false;

        // ---------- 1. дата и место ----------
        yield return Fade(1f, 0f, 0.4f);
        var date = UIKit.Label(stage, "", 8, UIKit.TextDim, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 12), new Vector2(300, 10));
        yield return Type(date, "MAY 24, 2000.  PARIS.", 22f, "ui_move");
        yield return Type(caption, "Seven problems. A million dollars for each.");
        yield return Hold(1.6f);
        if (skipAll) yield break;

        // ---------- 2. семь формул, одна решена ----------
        date.CrossFadeAlpha(0f, 0.3f, true);
        var cards = new UIKit.Panel[Formulas.Length];
        var labels = new Text[Formulas.Length];
        for (int i = 0; i < Formulas.Length; i++)
        {
            Vector2 pos = new Vector2(-141 + i * 47, 18);
            cards[i] = UIKit.MakePanel(stage, "Problem" + i, new Vector2(0.5f, 0.5f), pos, new Vector2(43, 18), UIKit.Border, UIKit.Fill);
            labels[i] = UIKit.Label(cards[i].Content, Formulas[i], 8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(43, 10));
            Sfx.Play("ui_move", 0.6f, 0.9f + i * 0.06f, 0f);
            yield return Pop(cards[i].root, 0.12f);
            if (skipAll) yield break;
        }
        yield return Type(caption, "In 2003, one of them was proven.");
        cards[Solved].border.color = UIKit.Good;
        labels[Solved].color = UIKit.Good;
        var solved = UIKit.Label(stage, "SOLVED", 8, UIKit.Good, TextAnchor.UpperCenter, new Vector2(0.5f, 0.5f), new Vector2(-141 + Solved * 47, 3), new Vector2(46, 10));
        Sfx.Play("ui_confirm", 0.9f, 1.2f, 0f);
        yield return Hold(0.9f);
        yield return Type(caption, "Six remain unsolved.");
        for (int i = 0; i < Solved; i++) { cards[i].border.color = UIKit.Bad; labels[i].color = UIKit.Bad; }
        CameraShakeLike(stage);
        Sfx.Play("boss_phase", 0.5f, 1.3f, 0f);
        yield return Hold(1.4f);
        if (skipAll) yield break;

        // ---------- 3. они сбежали в цифровой поезд ----------
        var backdropRoot = UIKit.Stretch(stage, "TrainLayer");
        backdropRoot.SetAsFirstSibling();
        var group = backdropRoot.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        MainMenuBackdrop.Attach(backdropRoot);
        solved.CrossFadeAlpha(0f, 0.3f, true);
        cards[Solved].root.gameObject.SetActive(false);
        Sfx.Play("whistle", 0.8f, 0.9f, 0f);
        StartCoroutine(FlyAway(cards, Solved));
        yield return Type(caption, "They escaped into a train made of numbers.");
        for (float t = 0f; t < 1f && !skipAll; t += Time.unscaledDeltaTime / 0.8f) { group.alpha = t; yield return null; }
        group.alpha = 1f;
        yield return Hold(1.4f);
        if (skipAll) yield break;

        // ---------- 4. квадрат ----------
        var dim = UIKit.StretchImage(stage, "Dim", new Color(0f, 0f, 0f, 0.45f));
        dim.transform.SetSiblingIndex(1);
        var heroSprite = ShapeArt.Square(0, false, 1);
        var hero = UIKit.Image(stage, "Square", new Vector2(0.5f, 0.5f), new Vector2(0, 140), heroSprite.rect.size * 4f, Color.white, heroSprite); // ровно ×4 — пиксели не плывут
        yield return Drop(hero.rectTransform, new Vector2(0, 14), 0.35f);
        Sfx.Play("power_shot", 0.9f, 1f, 0f);
        yield return Type(caption, "You are a square. Your gun fires proofs.");
        yield return Hold(1.3f);
        if (skipAll) yield break;

        // ---------- 5. заголовок ----------
        hero.CrossFadeAlpha(0f, 0.25f, true);
        caption.text = "";
        var title = UIKit.Label(stage, "BULLET TRAIN", 24, UIKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 18), new Vector2(320, 28));
        yield return Pop(title.rectTransform, 0.25f);
        Sfx.Play("whistle", 1f, 1f, 0f);
        yield return Type(caption, "Solve your way to the engine.");
        yield return Hold(1.6f);
        yield return Fade(0f, 1f, 0.45f);
    }

    // ================= помощники =================
    bool SkipAllPressed()
    {
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        return (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
    }

    bool NextPressed()
    {
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        return (kb != null && kb.anyKey.wasPressedThisFrame) || UIKit.Click || (pad != null && pad.buttonSouth.wasPressedThisFrame);
    }

    /// <summary>Печать по буквам; клавиша — дописать сразу.</summary>
    IEnumerator Type(Text t, string s, float cps = 34f, string tick = null)
    {
        if (skipAll) yield break;
        t.text = "";
        float shown = 0f;
        int last = 0;
        yield return null; // нажатие, которое начало строку, не дописывает её
        while (last < s.Length)
        {
            if (SkipAllPressed()) { skipAll = true; yield break; }
            if (NextPressed()) { t.text = s; yield break; }
            shown += Time.unscaledDeltaTime * cps;
            int n = Mathf.Min(s.Length, Mathf.FloorToInt(shown));
            if (n != last)
            {
                last = n;
                t.text = s.Substring(0, n);
                if (tick != null && s[n - 1] != ' ') Sfx.Play(tick, 0.35f, 1.4f, 0.1f);
            }
            yield return null;
        }
    }

    /// <summary>Пауза; клавиша — дальше.</summary>
    IEnumerator Hold(float seconds)
    {
        if (skipAll) yield break;
        yield return null;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            if (SkipAllPressed()) { skipAll = true; yield break; }
            if (NextPressed()) yield break;
            yield return null;
        }
    }

    IEnumerator Fade(float from, float to, float time)
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / time)
        {
            black.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t));
            yield return null;
        }
        black.color = new Color(0f, 0f, 0f, to);
    }

    static IEnumerator Pop(RectTransform rt, float time)
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / time)
        {
            float s = UIKit.EaseOutBack(t);
            rt.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    static IEnumerator Drop(RectTransform rt, Vector2 to, float time)
    {
        Vector2 from = rt.anchoredPosition;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / time)
        {
            rt.anchoredPosition = UIKit.Snap(Vector2.LerpUnclamped(from, to, UIKit.EaseInCubic(t)));
            yield return null;
        }
        rt.anchoredPosition = to;
        // Приземление: сплющиться и вернуться
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.18f)
        {
            float k = Mathf.Sin(t * Mathf.PI) * 0.25f;
            rt.localScale = new Vector3(1f + k, 1f - k, 1f);
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    IEnumerator FlyAway(UIKit.Panel[] cards, int count)
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.9f)
        {
            for (int i = 0; i < count; i++)
            {
                var rt = cards[i].root;
                float k = UIKit.EaseInCubic(Mathf.Clamp01(t * 1.4f - i * 0.07f));
                rt.anchoredPosition = UIKit.Snap(new Vector2(-141 + i * 47 + k * 360f, 18 + Mathf.Sin(k * 6f + i) * 4f));
            }
            yield return null;
        }
        for (int i = 0; i < count; i++) cards[i].root.gameObject.SetActive(false);
    }

    /// <summary>Короткая дрожь сцены — камеры в меню нет, трясём сам холст.</summary>
    void CameraShakeLike(RectTransform stage) => StartCoroutine(Shake(stage));

    static IEnumerator Shake(RectTransform rt)
    {
        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            float s = (1f - t / 0.3f) * 3f * GameSettings.ScreenShake;
            rt.anchoredPosition = UIKit.Snap(new Vector2(Random.Range(-s, s), Random.Range(-s, s)));
            yield return null;
        }
        rt.anchoredPosition = Vector2.zero;
    }
}
