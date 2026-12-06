using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Концовка после третьей решённой задачи — пара к катсцене начала (IntroCutscene):
///   1. «Q.E.D.» и три карточки решённых задач, на каждой штамп SOLVED;
///   2. «Three of six. The others are still out there.»;
///   3. итог забега: вагоны, улучшения, время, заработанные π.
/// Любая клавиша / клик / A — дальше, Esc / B / Start — пропустить. Пока идёт, GameHUD не показывает
/// кнопки конца забега (Playing), после неё — обычный экран с Restart и Main Menu.
/// </summary>
public class VictoryEnding : MonoBehaviour
{
    public static bool Playing { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Playing = false;

    public static void Play(Transform parent, int pi)
    {
        var go = new GameObject("VictoryEnding");
        if (parent != null) go.transform.SetParent(parent, false);
        var e = go.AddComponent<VictoryEnding>();
        e.pi = pi;
        Playing = true;
        e.StartCoroutine(e.Run());
    }

    int pi;
    Text caption;
    CanvasGroup root;
    bool skipAll;

    IEnumerator Run()
    {
        // Секунда тишины после «Q.E.D.!» последнего босса — дать увидеть, как он рассыпается
        for (float t = 0f; t < 1.4f; t += Time.unscaledDeltaTime) yield return null;

        var canvas = UIKit.CreateCanvas(transform, "Canvas", 400).transform;
        root = canvas.gameObject.AddComponent<CanvasGroup>();
        root.alpha = 0f;
        UIKit.StretchImage(canvas, "Back", DigitalSkin.Background).raycastTarget = true;
        var stage = UIKit.Stretch(canvas, "Stage");
        var strip = UIKit.Image(canvas, "CaptionStrip", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(400, 30), new Color(0f, 0f, 0f, 0.7f));
        caption = UIKit.Label(strip.transform, "", 8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 24));
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.6f) { root.alpha = t; yield return null; }
        root.alpha = 1f;

        // ---------- 1. Q.E.D. и три решённые задачи ----------
        var title = UIKit.Label(stage, "Q.E.D.", 24, UIKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 54), new Vector2(320, 28));
        yield return Pop(title.rectTransform, 0.25f);
        Sfx.Play("whistle", 1f, 1.1f, 0f);
        var bosses = RunState.Bosses;
        int n = Mathf.Min(3, bosses.Count);
        for (int i = 0; i < n && !skipAll; i++)
        {
            var p = ShapeBestiary.GetProblem(bosses[i]);
            float x = (i - (n - 1) * 0.5f) * 100f;
            Color c = p.spec != null ? p.spec.color : UIKit.Gold;
            var card = UIKit.MakePanel(stage, "Problem" + i, new Vector2(0.5f, 0.5f), new Vector2(x, 18), new Vector2(94, 34), c, UIKit.Fill);
            UIKit.Label(card.Content, p.formula, 8, Color.white, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -3), new Vector2(90, 10));
            UIKit.Fit(UIKit.Label(card.Content, p.title, 8, UIKit.TextDim, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -15), new Vector2(90, 10)));
            Sfx.Play("ui_move", 0.7f, 0.9f + i * 0.1f, 0f);
            yield return Pop(card.root, 0.14f);
        }
        yield return Hold(0.3f);
        for (int i = 0; i < n && !skipAll; i++)
        {
            float x = (i - (n - 1) * 0.5f) * 100f;
            var stamp = UIKit.Label(stage, "SOLVED", 8, UIKit.Good, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(x, -6), new Vector2(60, 10));
            Sfx.Play("ui_confirm", 0.9f, 1f + i * 0.12f, 0f);
            yield return Pop(stamp.rectTransform, 0.12f);
            yield return Hold(0.15f);
        }
        yield return Type(caption, "Three problems. Three proofs.");
        yield return Hold(1.6f);
        yield return Type(caption, "Three of six. The others are still out there.");
        yield return Hold(1.8f);

        // ---------- 2. итог забега ----------
        if (!skipAll)
        {
            float time = Mathf.Max(0f, Time.time - RunState.StartedAt);
            string clock = $"{Mathf.FloorToInt(time / 60f)}:{Mathf.FloorToInt(time % 60f):00}";
            var sum = UIKit.MakePanel(stage, "Summary", new Vector2(0.5f, 0.5f), new Vector2(0, -32), new Vector2(260, 18), UIKit.Border, UIKit.Fill);
            UIKit.Label(sum.Content, $"Cars {RunState.WagonNumber}    Upgrades {Loadout.Total}    Time {clock}    <color=#FFD866>+{pi}π</color>",
                8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(252, 10));
            Sfx.Play("ui_open", 0.8f, 1f, 0f);
            yield return Pop(sum.root, 0.18f);
            yield return Type(caption, "Thanks for riding the Bullet Train.");
            // ждать нажатия, но не вечно
            yield return null;
            for (float t = 0f; t < 8f && !NextPressed() && !SkipAllPressed(); t += Time.unscaledDeltaTime) yield return null;
        }

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.5f) { root.alpha = 1f - t; yield return null; }
        Playing = false;
        Destroy(gameObject);
    }

    void OnDestroy() => Playing = false;

    // ================= помощники (как в IntroCutscene) =================
    static bool SkipAllPressed()
    {
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        return (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
    }

    static bool NextPressed()
    {
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        return (kb != null && kb.anyKey.wasPressedThisFrame) || UIKit.Click || (pad != null && pad.buttonSouth.wasPressedThisFrame);
    }

    IEnumerator Type(Text t, string s, float cps = 34f)
    {
        if (skipAll) yield break;
        t.text = "";
        float shown = 0f;
        yield return null;
        while (t.text.Length < s.Length)
        {
            if (SkipAllPressed()) { skipAll = true; yield break; }
            if (NextPressed()) { t.text = s; yield break; }
            shown += Time.unscaledDeltaTime * cps;
            t.text = s.Substring(0, Mathf.Min(s.Length, Mathf.FloorToInt(shown)));
            yield return null;
        }
    }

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
}
