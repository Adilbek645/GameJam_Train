using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Анимированный фон главного меню из набора train-hell-art-16px-complete: поезд в горах,
/// 192 кадра 320×180 по 80 мс (день → пасмурно → гроза → «проклятая ночь»), плюс логотип.
/// Кадры лежат в Resources/MenuBackdrop (4 атласа по 48 кадров, 6 в ряд, шаг 322×182, отступ 1 px).
/// Ставится кодом из MainMenu: старый фон сцены (Background, Train) прячется, кнопки и окна остаются.
/// Нет атласов — ничего не меняется.
/// </summary>
public class MenuBackdrop : MonoBehaviour
{
    const int FrameCount = 192, PerAtlas = 48, Columns = 6;
    const int FrameW = 320, FrameH = 180, StepX = 322, StepY = 182;
    const float FrameTime = 0.08f;
    const string Folder = "MenuBackdrop/";

    Sprite[] frames;
    Image image;
    float time;

    public static void Install(Transform canvasRoot)
    {
        if (canvasRoot == null || canvasRoot.GetComponentInChildren<MenuBackdrop>(true) != null) return;
        var frames = LoadFrames();
        if (frames == null) return;

        var oldBackground = FindDeep(canvasRoot, "Background");
        int index = oldBackground != null ? oldBackground.GetSiblingIndex() : 0;
        Transform parent = oldBackground != null ? oldBackground.parent : canvasRoot;
        foreach (var name in new[] { "Background", "Train" })
        {
            var t = FindDeep(canvasRoot, name);
            if (t != null) t.gameObject.SetActive(false);
        }

        var go = new GameObject("PackBackdrop", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.SetSiblingIndex(index);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var backdrop = go.AddComponent<MenuBackdrop>();
        backdrop.frames = frames;
        backdrop.image = go.AddComponent<Image>();
        backdrop.image.sprite = frames[0];
        backdrop.image.preserveAspect = true;
        backdrop.image.raycastTarget = false;

        ReplaceTitle(canvasRoot);
    }

    static Sprite[] LoadFrames()
    {
        var result = new Sprite[FrameCount];
        for (int a = 0; a < FrameCount / PerAtlas; a++)
        {
            var tex = Resources.Load<Texture2D>($"{Folder}train_weather_{a}");
            if (tex == null) return null;
            tex.filterMode = FilterMode.Point;
            for (int k = 0; k < PerAtlas; k++)
            {
                int x = 1 + (k % Columns) * StepX;
                int yTop = 1 + (k / Columns) * StepY;
                // В атласе отсчёт сверху, у текстуры Unity — снизу
                var rect = new Rect(x, tex.height - yTop - FrameH, FrameW, FrameH);
                var s = Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), 16f, 0, SpriteMeshType.FullRect);
                s.name = $"menu_frame_{a * PerAtlas + k}";
                result[a * PerAtlas + k] = s;
            }
        }
        return result;
    }

    /// <summary>Логотип из набора вместо текстового заголовка (подзаголовок остаётся).</summary>
    static void ReplaceTitle(Transform canvasRoot)
    {
        var tex = Resources.Load<Texture2D>($"{Folder}title");
        var title = FindDeep(canvasRoot, "Title") as RectTransform;
        if (tex == null || title == null) return;
        tex.filterMode = FilterMode.Point;
        foreach (var g in title.GetComponents<Graphic>()) g.enabled = false;
        foreach (var b in title.GetComponents<Behaviour>())
            if (b is PixelOutline) b.enabled = false;

        var go = new GameObject("PackTitle", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(title, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(tex.width, tex.height); // 1 пиксель логотипа = 1 пиксель холста 320×180
        rt.anchoredPosition = Vector2.zero;
        var img = go.AddComponent<Image>();
        img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 16f, 0, SpriteMeshType.FullRect);
        img.raycastTarget = false;
    }

    void Update()
    {
        time += Time.unscaledDeltaTime;
        image.sprite = frames[Mathf.FloorToInt(time / FrameTime) % FrameCount];
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name && t != root) return t;
        return null;
    }
}
