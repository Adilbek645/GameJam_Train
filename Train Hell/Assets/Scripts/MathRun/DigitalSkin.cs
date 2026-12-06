using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// «Цифровой» вид вагона: всё окружение (тайлы пола и стен, мебель, виды из окон, тележки) перекрашивается
/// в палитру класса — тёмно-синий фон и неоновые контуры, на полу — клетка, как в тетради.
/// Арт не меняется: перекрашенные копии спрайтов создаются при загрузке вагона.
/// Враги, пули, сундуки, лужи, огонь, бочки с маслом и клапаны остаются своих цветов — их нужно читать в бою.
/// Спрайты, которые сцена подменяет на ходу (разбитый ящик, кадры колёс), перекрашиваются тоже.
/// Recolor / RecolorTexture — то же для интерфейса (экран выбора вагона).
/// </summary>
public class DigitalSkin : MonoBehaviour
{
    public static readonly Color Background = new Color(0.03f, 0.035f, 0.08f);

    /// <summary>Как перекрашивать: стены и предметы (неоновые контуры), пол (клетка), пейзаж (каркас).</summary>
    public enum Mode { Wall, Floor, View }

    Color tint;
    readonly HashSet<Sprite> made = new HashSet<Sprite>();
    readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
    Scene scene;
    float rescan;

    public static void Apply(Scene scene, Color tint)
    {
        var go = new GameObject("DigitalSkin");
        SceneManager.MoveGameObjectToScene(go, scene);
        var skin = go.AddComponent<DigitalSkin>();
        skin.scene = scene;
        skin.tint = tint;
        try { skin.SkinTilemaps(); }
        catch (System.Exception e) { Debug.LogException(e); }
        skin.Rescan();
        skin.SkinRenderers();

        var cam = Camera.main;
        if (cam != null) cam.backgroundColor = Background;
    }

    // ================= тайлы =================
    void SkinTilemaps()
    {
        var swapped = new Dictionary<TileBase, TileBase>();
        foreach (var tm in FindObjectsByType<Tilemap>())
        {
            if (tm.gameObject.scene != scene) continue;
            tm.color = Color.white;
            var mode = tm.name == "Floor" ? Mode.Floor : Mode.Wall;
            var used = new TileBase[tm.GetUsedTilesCount()];
            tm.GetUsedTilesNonAlloc(used);
            foreach (var t in used)
            {
                if (!(t is Tile tile) || tile.sprite == null) continue;
                if (!swapped.TryGetValue(t, out var copy))
                    swapped[t] = copy = CopyTile(tile, mode);
                if (copy != t) tm.SwapTile(t, copy);
            }
        }
        // Дверь при открытии ставит свои тайлы — их тоже в цифровом виде
        foreach (var exit in FindObjectsByType<WagonExit>())
            if (exit.openTiles != null)
                for (int i = 0; i < exit.openTiles.Length; i++)
                    if (exit.openTiles[i] is Tile ot && ot.sprite != null)
                    {
                        if (!swapped.TryGetValue(ot, out var copy)) swapped[ot] = copy = CopyTile(ot, Mode.Wall);
                        exit.openTiles[i] = copy;
                    }
    }

    TileBase CopyTile(Tile src, Mode mode)
    {
        var sprite = Recolor(src.sprite, tint, mode);
        if (sprite == src.sprite) return src; // не вышло перекрасить — оставляем как есть
        var t = ScriptableObject.CreateInstance<Tile>();
        t.name = src.name;
        t.sprite = sprite;
        t.color = src.color;
        t.transform = src.transform;
        t.flags = src.flags;
        t.colliderType = src.colliderType;
        t.gameObject = src.gameObject;
        return t;
    }

    // ================= спрайты сцены =================
    void Rescan()
    {
        renderers.Clear();
        foreach (var sr in FindObjectsByType<SpriteRenderer>())
            if (sr.gameObject.scene == scene && Eligible(sr)) renderers.Add(sr);
    }

    /// <summary>Только окружение: бойцы, пули, сундуки, опасное и интерактивное — своих цветов.</summary>
    static bool Eligible(SpriteRenderer sr)
    {
        var go = sr.gameObject;
        return go.GetComponentInParent<Enemy>() == null && go.GetComponentInParent<PlayerHealth>() == null
            && go.GetComponentInParent<MathBullet>() == null && go.GetComponentInParent<EnemyBullet>() == null
            && go.GetComponentInParent<Chest>() == null && go.GetComponentInParent<Spark>() == null
            && go.GetComponentInParent<Explosion>() == null && go.GetComponentInParent<IntegralZone>() == null
            && go.GetComponentInParent<Orbiter>() == null && go.GetComponentInParent<Warning>() == null
            && go.GetComponentInParent<FloorPool>() == null && go.GetComponentInParent<FirePatch>() == null
            && go.GetComponentInParent<OilBarrel>() == null && go.GetComponentInParent<SteamValve>() == null
            && go.GetComponentInParent<FunctionTerminal>() == null && go.GetComponentInParent<TimeField>() == null;
    }

    void LateUpdate()
    {
        rescan -= Time.deltaTime;
        if (rescan <= 0f) { rescan = 0.5f; Rescan(); } // новые предметы и клубы пара
        SkinRenderers();
    }

    void SkinRenderers()
    {
        for (int i = renderers.Count - 1; i >= 0; i--)
        {
            var sr = renderers[i];
            if (sr == null) { renderers.RemoveAt(i); continue; }
            var s = sr.sprite;
            if (s == null || made.Contains(s)) continue;
            var mode = s.name.StartsWith("view_") || (s.texture != null && s.texture.name.StartsWith("view_")) ? Mode.View : Mode.Wall;
            var skinned = Recolor(s, tint, mode);
            made.Add(skinned);
            sr.sprite = skinned;
        }
    }

    // ================= перекраска (общая) =================
    static readonly Dictionary<(Sprite, Color, Mode, bool), Sprite> spriteCache = new Dictionary<(Sprite, Color, Mode, bool), Sprite>();
    static readonly Dictionary<(Texture, Color, Mode), Texture2D> textureCache = new Dictionary<(Texture, Color, Mode), Texture2D>();
    static readonly Dictionary<Texture, Color32[]> pixelCache = new Dictionary<Texture, Color32[]>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCache() { spriteCache.Clear(); textureCache.Clear(); pixelCache.Clear(); }

    public static Color[] Palette(Color tint) => new[]
    {
        Background,
        new Color(0.06f, 0.075f, 0.15f),
        Color.Lerp(new Color(0.1f, 0.13f, 0.25f), tint, 0.3f),
        Color.Lerp(new Color(0.12f, 0.14f, 0.28f), tint, 0.7f),
        Color.Lerp(tint, Color.white, 0.45f),
    };

    /// <summary>Перекрашенная копия спрайта (кэш). Не получилось — возвращается исходный.</summary>
    /// <param name="eraseLeft">Стереть рисунок у левого края (стрелку выбранной кнопки) — закрасить заливкой.</param>
    public static Sprite Recolor(Sprite src, Color tint, Mode mode, bool eraseLeft = false)
    {
        if (src == null) return null;
        if (spriteCache.TryGetValue((src, tint, mode, eraseLeft), out var done) && done != null) return done;
        Sprite s = src;
        try
        {
            var tex = src.texture;
            var r = src.textureRect;
            var rect = new RectInt(Mathf.RoundToInt(r.x), Mathf.RoundToInt(r.y), Mathf.RoundToInt(r.width), Mathf.RoundToInt(r.height));
            var t = Build(tex, rect, tint, mode, src.name, eraseLeft);
            var pivot = new Vector2(src.pivot.x / src.rect.width, src.pivot.y / src.rect.height);
            s = Sprite.Create(t, new Rect(0, 0, rect.width, rect.height), pivot, src.pixelsPerUnit, 0, SpriteMeshType.FullRect, src.border);
            s.name = src.name;
            CopyPhysicsShape(src, s);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[DigitalSkin] {src.name}: {e.Message}");
            s = src;
        }
        spriteCache[(src, tint, mode, eraseLeft)] = s;
        return s;
    }

    /// <summary>Перекрашенная копия целой текстуры (для RawImage интерфейса). Не получилось — исходная.</summary>
    public static Texture2D RecolorTexture(Texture2D src, Color tint, Mode mode)
    {
        if (src == null) return null;
        if (textureCache.TryGetValue((src, tint, mode), out var done) && done != null) return done;
        Texture2D t = src;
        try
        {
            t = Build(src, new RectInt(0, 0, src.width, src.height), tint, mode, src.name);
            t.wrapMode = src.wrapMode;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[DigitalSkin] {src.name}: {e.Message}");
        }
        textureCache[(src, tint, mode)] = t;
        return t;
    }

    /// <summary>Форма столкновений — как у исходного (стены и мебель не меняют коллизию). Вырожденные контуры пропускаются.</summary>
    static void CopyPhysicsShape(Sprite src, Sprite dst)
    {
        int shapes = src.GetPhysicsShapeCount();
        if (shapes <= 0) return;
        var list = new List<Vector2[]>();
        var tmp = new List<Vector2>();
        for (int i = 0; i < shapes; i++)
        {
            tmp.Clear();
            src.GetPhysicsShape(i, tmp);
            if (tmp.Count >= 3) list.Add(tmp.ToArray());
        }
        if (list.Count > 0) dst.OverridePhysicsShape(list);
    }

    static Texture2D Build(Texture2D tex, RectInt r, Color tint, Mode mode, string name, bool eraseLeft = false)
    {
        var px = Pixels(tex);
        if (eraseLeft) px = EraseLeft(px, tex.width, r);
        var pal = Palette(tint);
        int w = r.width, h = r.height, tw = tex.width;
        var outPx = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = px[(r.y + y) * tw + r.x + x];
                if (c.a == 0) { outPx[y * w + x] = c; continue; }
                float lum = Lum(c);
                int level = lum < 0.12f ? 0 : lum < 0.25f ? 1 : lum < 0.42f ? 2 : lum < 0.62f ? 3 : 4;
                // Контуры: резкий перепад яркости с соседом светится неоном
                // Контур: светится только БОЛЕЕ СВЕТЛЫЙ пиксель перепада (сравнение со всеми четырьмя соседями).
                // Раньше светились обе стороны перепада — линии в 1 пиксель становились двойными, «жирными».
                float edge = 0f;
                if (x > 0) edge = Mathf.Max(edge, lum - NeighborLum(px, tw, r.x + x - 1, r.y + y));
                if (x < w - 1) edge = Mathf.Max(edge, lum - NeighborLum(px, tw, r.x + x + 1, r.y + y));
                if (y > 0) edge = Mathf.Max(edge, lum - NeighborLum(px, tw, r.x + x, r.y + y - 1));
                if (y < h - 1) edge = Mathf.Max(edge, lum - NeighborLum(px, tw, r.x + x, r.y + y + 1));
                switch (mode)
                {
                    case Mode.Floor:
                        level = Mathf.Min(level, 2) > 0 ? 1 : 0;
                        if (x == 0 || y == 0 || (x == w / 2 && y == h / 2)) level = 2; // клетка тетради
                        break;
                    case Mode.View:
                        level = edge > 0.1f ? 4 : Mathf.Min(level, 1) + (lum > 0.5f ? 1 : 0);
                        break;
                    default:
                        if (edge > 0.2f) level = Mathf.Max(level, 3);
                        break;
                }
                Color col = pal[level];
                outPx[y * w + x] = new Color32((byte)(col.r * 255), (byte)(col.g * 255), (byte)(col.b * 255), c.a);
            }
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name + "_digital" };
        t.SetPixels32(outPx);
        t.Apply();
        return t;
    }

    /// <summary>
    /// Копия пикселей, где у левого края спрайта (x 2..11, внутри рамки) рисунок закрашен заливкой той же строки
    /// (берётся пиксель правее, x = 13) — так со спрайта выбранной кнопки пропадает стрелка.
    /// </summary>
    static Color32[] EraseLeft(Color32[] src, int tw, RectInt r)
    {
        var px = (Color32[])src.Clone();
        for (int y = r.y + 2; y < r.y + r.height - 2; y++)
        {
            var fill = px[y * tw + r.x + 13];
            for (int x = r.x + 2; x <= r.x + 11 && x < r.x + r.width - 2; x++)
                if (px[y * tw + x].a > 0) px[y * tw + x] = fill;
        }
        return px;
    }

    /// <summary>Яркость соседа; прозрачный сосед — тёмный (силуэт спрайта получает тонкую обводку).</summary>
    static float NeighborLum(Color32[] px, int tw, int x, int y)
    {
        var c = px[y * tw + x];
        return c.a == 0 ? 0f : Lum(c);
    }

    static float Lum(Color32 c) => (0.3f * c.r + 0.59f * c.g + 0.11f * c.b) / 255f;

    /// <summary>Пиксели текстуры (нечитаемые — через RenderTexture).</summary>
    static Color32[] Pixels(Texture2D tex)
    {
        if (pixelCache.TryGetValue(tex, out var cached)) return cached;
        Color32[] data;
        if (tex.isReadable) data = tex.GetPixels32();
        else
        {
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active;
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false, false);
            copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
            copy.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            data = copy.GetPixels32();
            Object.Destroy(copy);
        }
        pixelCache[tex] = data;
        return data;
    }
}
