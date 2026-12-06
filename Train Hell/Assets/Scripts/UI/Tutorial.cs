using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Короткое обучение в первом вагоне самого первого забега (один раз на сохранение, PlayerPrefs).
/// Подсказки по одной в неоновой плашке над нижней панелью, каждая гаснет, когда игрок сделал дело:
///   1. ходить; 2. целиться и стрелять; 3. терминал рядом — что он делает; 4. сундук — подобрать улучшение.
/// Никаких стрелок и окон поверх боя: только строка внизу, как подсказки в HUD.
/// Обучение не обязательное: при первом Play главное меню спрашивает (Offer), и подсказки идут, только если игрок
/// согласился. Запускается из RunDirector.Start в начале забега.
/// </summary>
public class Tutorial : MonoBehaviour
{
    const string Key = "TrainHell.Meta.TutorialDone";
    const string ChoiceKey = "TrainHell.Meta.TutorialChoice"; // 0 — не спрашивали, 1 — да, 2 — нет

    public static void Begin(Transform parent)
    {
        if (PlayerPrefs.GetInt(Key, 0) == 1 || PlayerPrefs.GetInt(ChoiceKey, 0) != 1) return;
        var go = new GameObject("Tutorial");
        if (parent != null) go.transform.SetParent(parent, false);
        go.AddComponent<Tutorial>();
    }

    /// <summary>Пройдено — больше не показывать (вызывается и при выходе из первого вагона).</summary>
    static void MarkDone()
    {
        PlayerPrefs.SetInt(Key, 1);
        PlayerPrefs.Save();
    }

    // ================= предложение в главном меню =================
    /// <summary>
    /// Один раз на сохранении, перед первым забегом: «First ride? Show a few tips?» — YES / NO.
    /// Влево/вправо, Enter/A — выбрать, Esc/B — нет, мышь — клик. Ждать в корутине: yield return Tutorial.Offer(...).
    /// </summary>
    public static IEnumerator Offer()
    {
        if (PlayerPrefs.GetInt(ChoiceKey, 0) != 0 || PlayerPrefs.GetInt(Key, 0) == 1) yield break;
        var go = new GameObject("TutorialOffer");
        var canvas = UIKit.CreateCanvas(go.transform, "Canvas", 600).transform;
        UIKit.StretchImage(canvas, "Dim", new Color(0f, 0f, 0f, 0.6f)).raycastTarget = true;
        var box = UIKit.MakePanel(canvas, "Box", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(170, 62), UIKit.Border, UIKit.Fill);
        UIKit.Label(box.Content, "FIRST RIDE?", 8, UIKit.Gold, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -4), new Vector2(160, 10));
        UIKit.Label(box.Content, "Show a few tips in the first car?", 8, UIKit.Text, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), new Vector2(0, -18), new Vector2(160, 10));
        var yes = UIKit.MakePanel(box.Content, "Yes", new Vector2(0.5f, 0f), new Vector2(-34, 6), new Vector2(54, 14), UIKit.Border, UIKit.Fill);
        var no = UIKit.MakePanel(box.Content, "No", new Vector2(0.5f, 0f), new Vector2(34, 6), new Vector2(54, 14), UIKit.Border, UIKit.Fill);
        var yesText = UIKit.Label(yes.Content, "YES", 8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50, 10));
        var noText = UIKit.Label(no.Content, "NO", 8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50, 10));
        Sfx.Play("ui_open", 0.7f, 1f, 0f);

        int sel = 0; // по умолчанию — да: новичку подсказки полезнее
        int choice = 0;
        yield return null; // нажатие, которое открыло окно, не выбирает
        while (choice == 0)
        {
            if (UIKit.Left || UIKit.Right) { sel = 1 - sel; Sfx.Play("ui_move", 0.6f, 1f, 0f); }
            if (UIKit.MouseOver(yes.root)) sel = 0;
            else if (UIKit.MouseOver(no.root)) sel = 1;
            var kb = Keyboard.current;
            var pad = Gamepad.current;
            bool back = (kb != null && kb.escapeKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame);
            if (back) choice = 2;
            else if (UIKit.Confirm || (UIKit.Click && (UIKit.MouseOver(yes.root) || UIKit.MouseOver(no.root)))) choice = sel == 0 ? 1 : 2;
            yes.fill.color = sel == 0 ? UIKit.FillLight : UIKit.Fill;
            no.fill.color = sel == 1 ? UIKit.FillLight : UIKit.Fill;
            yes.border.color = sel == 0 ? UIKit.Gold : UIKit.BorderDim;
            no.border.color = sel == 1 ? UIKit.Gold : UIKit.BorderDim;
            yesText.color = sel == 0 ? UIKit.Gold : UIKit.TextDim;
            noText.color = sel == 1 ? UIKit.Gold : UIKit.TextDim;
            yield return null;
        }
        PlayerPrefs.SetInt(ChoiceKey, choice);
        PlayerPrefs.Save();
        Sfx.Play("ui_confirm", 0.8f, 1f, 0f);
        Object.Destroy(go);
    }

    enum Step { Move, Shoot, Terminal, Chest, Done }

    Step step = Step.Move;
    CanvasGroup group;
    Text text;
    RectTransform pill;
    float progress, shown, alpha, delay = 1.2f;
    bool terminalSeen, chestSeen;
    float scanTimer;
    PlayerController player;

    void Start()
    {
        var canvas = UIKit.CreateCanvas(transform, "Canvas", 120).transform;
        var panel = UIKit.MakePanel(canvas, "Tip", new Vector2(0.5f, 0f), new Vector2(0, GameHUD.PanelHeight + 6), new Vector2(220, 16), UIKit.Border, UIKit.Fill);
        pill = panel.root;
        group = pill.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        text = UIKit.Label(panel.Content, "", 8, UIKit.Text, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(212, 10));
        Show(Step.Move);
    }

    void Show(Step s)
    {
        step = s;
        progress = 0f;
        shown = 0f;
        bool pad = Gamepad.current != null && (Keyboard.current == null || Gamepad.current.lastUpdateTime > Keyboard.current.lastUpdateTime);
        const string gold = "<color=#FFD866>";
        switch (s)
        {
            case Step.Move: text.text = pad ? $"{gold}Left stick</color>  move" : $"{gold}WASD</color>  move"; break;
            case Step.Shoot: text.text = pad ? $"{gold}Right stick</color>  aim and shoot" : $"{gold}Mouse</color>  aim and shoot"; break;
            case Step.Terminal: text.text = $"Terminal: {gold}{(pad ? "Y" : "E")}</color> to use. Don't let enemies shoot it"; break;
            case Step.Chest: text.text = $"Walk into the chest: {gold}new bullet upgrade</color>"; break;
        }
        if (s != Step.Done) Sfx.Play("ui_move", 0.5f, 1.3f, 0f);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        delay -= dt;
        bool visible = step != Step.Done && delay <= 0f && !GameMenus.Blocking && !BossIntro.Showing && !GameHUD.EndScreenShown;
        alpha = Mathf.MoveTowards(alpha, visible ? 1f : 0f, dt * 5f);
        group.alpha = alpha;
        // лёгкое «дыхание» плашки, чтобы её замечали, но без мигания
        pill.anchoredPosition = new Vector2(0f, GameHUD.PanelHeight + 6 + Mathf.Round(Mathf.Sin(Time.unscaledTime * 3f) * 0.6f));
        if (step == Step.Done) return; // дальше ждёт LateUpdate: терминал и сундук
        if (GameMenus.Blocking || delay > 0f) return;
        shown += dt;

        var kb = Keyboard.current;
        var pad = Gamepad.current;
        switch (step)
        {
            case Step.Move:
            {
                if (player == null) player = FindAnyObjectByType<PlayerController>();
                if (player != null && player.MoveInput.sqrMagnitude > 0.1f) progress += dt;
                if (progress > 0.8f) Next(Step.Shoot);
                break;
            }
            case Step.Shoot:
            {
                bool firing = (Mouse.current != null && Mouse.current.leftButton.isPressed)
                    || (pad != null && (pad.rightStick.ReadValue().sqrMagnitude > 0.3f || pad.rightTrigger.isPressed));
                if (firing) progress += dt;
                if (progress > 1f) Next(Step.Done);
                break;
            }
            case Step.Terminal:
            case Step.Chest:
                if (shown > 4.5f || (step == Step.Terminal && kb != null && kb.eKey.wasPressedThisFrame)
                    || (step == Step.Terminal && pad != null && pad.buttonNorth.wasPressedThisFrame))
                    Next(Step.Done);
                break;
        }
    }

    void LateUpdate()
    {
        // Ситуативные подсказки: первый раз у терминала и при первом сундуке (после базовых двух)
        if (step != Step.Done || delay > 0f) return;
        scanTimer -= Time.unscaledDeltaTime;
        if (scanTimer > 0f) return;
        scanTimer = 0.25f; // искать в сцене 4 раза в секунду, а не каждый кадр
        var p = PlayerHealth.Instance;
        if (!terminalSeen && p != null)
        {
            foreach (var t in FindObjectsByType<FunctionTerminal>(FindObjectsSortMode.None))
                if (Vector2.Distance(p.HitCenter, t.transform.position) < 3.5f) { terminalSeen = true; Show(Step.Terminal); return; }
        }
        if (!chestSeen && FindAnyObjectByType<Chest>() != null) { chestSeen = true; Show(Step.Chest); return; }
        if (terminalSeen && chestSeen && alpha <= 0f) { MarkDone(); Destroy(gameObject); }
    }

    void Next(Step s)
    {
        if (s == Step.Done) { step = Step.Done; delay = 0.4f; return; }
        Show(s);
    }

    // Ушёл из первого вагона — обучение считается пройденным, даже если терминал или сундук не встретились
    void OnDestroy() { if (step != Step.Move) MarkDone(); }
}
