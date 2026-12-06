using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Рамка полоски босса, нарисованная кодом под каждую задачу тысячелетия (арт на диске не нужен, правило 3).
/// По бокам — «крылья»-орнамент из черт самой задачи, над серединой — медальон, в него GameHUD кладёт
/// уменьшенную фигуру босса:
///   P vs NP — слева ровные дорожки схемы (P), справа ветвящееся дерево перебора (NP);
///   Riemann — спирали и золотая критическая прямая с нулями;
///   Navier-Stokes — завитки волн с пеной;
///   Yang-Mills — цепочка шестиугольников с разрывом у полоски (щель масс);
///   Hodge — сцепленные кольца-циклы и ромб;
///   BSD — эллиптическая кривая y² = x³ − x с рациональными точками и хордой.
/// Координаты внутри рисунка — снизу вверх, 1 пиксель = 1 единица холста 320×180.
/// </summary>
public static class BossBarArt
{
    public const int W = 240, H = 42;
    /// <summary>Жёлоб полоски: левый край, ширина, высота и нижний ряд (снизу).</summary>
    public const int BarLeft = 50, BarWidth = 140, BarHeight = 8, BarY = 12;
    /// <summary>Центр медальона над полоской (снизу) и его радиус.</summary>
    public const int EmblemY = 30, EmblemR = 10;
    const int WingW = 50;
    const float Mid = BarY + BarHeight * 0.5f - 0.5f; // средняя строка полоски

    static readonly Dictionary<string, Sprite> frames = new Dictionary<string, Sprite>();
    static readonly Dictionary<string, Sprite> minis = new Dictionary<string, Sprite>();
    static readonly Dictionary<string, Sprite[]> walks = new Dictionary<string, Sprite[]>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { frames.Clear(); minis.Clear(); walks.Clear(); }

    static readonly Color Ink = new Color(0.03f, 0.03f, 0.07f, 1f);
    static readonly Color Hollow = new Color(0.04f, 0.04f, 0.1f, 0.97f);

    // ================= публичное =================
    /// <summary>Рамка с крыльями и медальоном (W×H) для задачи.</summary>
    public static Sprite Frame(ShapeBestiary.Problem p)
    {
        if (frames.TryGetValue(p.id, out var s) && s != null) return s;
        return frames[p.id] = DrawFrame(p);
    }

    /// <summary>Фигура босса в медальон — та же, что в бою, только меньше.</summary>
    public static Sprite Mini(ShapeBestiary.Problem p)
    {
        if (minis.TryGetValue(p.id, out var s) && s != null) return s;
        var spec = Clone(p.spec);
        spec.radius = EmblemR - 2;
        return minis[p.id] = ShapeArt.EnemyFrames(spec).walk[0];
    }

    /// <summary>Кадры ходьбы босса в полный размер — для плашки появления.</summary>
    public static Sprite[] Walk(ShapeBestiary.Problem p)
    {
        if (walks.TryGetValue(p.id, out var s) && s != null && s.Length > 0 && s[0] != null) return s;
        return walks[p.id] = ShapeArt.EnemyFrames(p.spec).walk;
    }

    static ShapeSpec Clone(ShapeSpec s) => new ShapeSpec
    {
        kind = s.kind, sides = s.sides, radius = s.radius, rotation = s.rotation, aspect = s.aspect,
        color = s.color, accent = s.accent, innerKind = s.innerKind, innerSides = s.innerSides, split = s.split,
    };

    // ================= рисование =================
    class Px
    {
        public readonly int w, h;
        public readonly Color[] px;
        public Px(int w, int h) { this.w = w; this.h = h; px = new Color[w * h]; }
        public void Set(int x, int y, Color c) { if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c; }
        public void Set(float x, float y, Color c) => Set(Mathf.RoundToInt(x), Mathf.RoundToInt(y), c);
        public Color Get(int x, int y) => x >= 0 && y >= 0 && x < w && y < h ? px[y * w + x] : default;
        public void Rect(int x0, int y0, int x1, int y1, Color c) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Set(x, y, c); }

        public void Line(int x0, int y0, int x1, int y1, Color c)
        {
            int dx = Mathf.Abs(x1 - x0), dy = -Mathf.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy;
            while (true)
            {
                Set(x0, y0, c);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        public void Disc(float cx, float cy, float r, Color c)
        {
            for (int y = Mathf.FloorToInt(cy - r); y <= Mathf.CeilToInt(cy + r); y++)
                for (int x = Mathf.FloorToInt(cx - r); x <= Mathf.CeilToInt(cx + r); x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r + 0.3f) Set(x, y, c);
        }

        public void Circle(float cx, float cy, float r, Color c, float thick = 1f)
        {
            for (int y = Mathf.FloorToInt(cy - r - 1); y <= Mathf.CeilToInt(cy + r + 1); y++)
                for (int x = Mathf.FloorToInt(cx - r - 1); x <= Mathf.CeilToInt(cx + r + 1); x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d <= r + 0.45f && d > r + 0.45f - thick) Set(x, y, c);
                }
        }

        /// <summary>Правильный многоугольник: контур (fill = false) или заливка.</summary>
        public void Poly(float cx, float cy, float r, int sides, float rotDeg, Color c, bool fill)
        {
            var v = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (rotDeg + 360f * i / sides) * Mathf.Deg2Rad;
                v[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
            }
            if (fill)
            {
                for (int y = Mathf.FloorToInt(cy - r); y <= Mathf.CeilToInt(cy + r); y++)
                    for (int x = Mathf.FloorToInt(cx - r); x <= Mathf.CeilToInt(cx + r); x++)
                    {
                        bool inside = true;
                        for (int i = 0; i < sides && inside; i++)
                        {
                            Vector2 a = v[i], b = v[(i + 1) % sides];
                            if ((b.x - a.x) * (y - a.y) - (b.y - a.y) * (x - a.x) < -0.5f) inside = false;
                        }
                        if (inside) Set(x, y, c);
                    }
            }
            for (int i = 0; i < sides; i++)
            {
                Vector2 a = v[i], b = v[(i + 1) % sides];
                Line(Mathf.RoundToInt(a.x), Mathf.RoundToInt(a.y), Mathf.RoundToInt(b.x), Mathf.RoundToInt(b.y), c);
            }
        }

        /// <summary>Тёмная обводка в 1 пиксель вокруг всего непрозрачного.</summary>
        public void Outline(Color c)
        {
            var copy = (Color[])px.Clone();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (copy[y * w + x].a > 0f) continue;
                    bool near = false;
                    for (int k = 0; k < 4 && !near; k++)
                    {
                        int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        if (nx >= 0 && ny >= 0 && nx < w && ny < h && copy[ny * w + nx].a > 0f) near = true;
                    }
                    if (near) px[y * w + x] = c;
                }
        }

        /// <summary>Наложить крыло: слева как есть, справа зеркально.</summary>
        public void Blit(Px wing, bool right)
        {
            for (int y = 0; y < wing.h; y++)
                for (int x = 0; x < wing.w; x++)
                {
                    var c = wing.px[y * wing.w + x];
                    if (c.a > 0f) Set(right ? w - 1 - x : x, y, c);
                }
        }

        public Sprite ToSprite(string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name };
            tex.SetPixels(px);
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
            s.name = name;
            return s;
        }
    }

    struct Pal
    {
        public Color main, light, dark, accent;
        public Pal(Color main, Color accent)
        {
            this.main = main;
            light = Color.Lerp(main, Color.white, 0.5f);
            dark = Color.Lerp(main, Color.black, 0.5f);
            this.accent = accent;
        }
    }

    static Sprite DrawFrame(ShapeBestiary.Problem p)
    {
        var spec = p.spec;
        Color accent = spec.accent ?? Color.white;
        var pal = new Pal(spec.color, accent);
        // P vs NP разделён: правая сторона — цвета NP
        var palRight = spec.split ? new Pal(accent, spec.color) : pal;

        var c = new Px(W, H);
        var left = new Px(WingW, H);
        var right = new Px(WingW, H);
        Blade(left, pal);
        Blade(right, palRight);
        switch (p.id)
        {
            case "pnp": Circuit(left, pal); Tree(right, palRight); break;
            case "riemann": Spiral(left, pal); Spiral(right, pal); break;
            case "navier": Waves(left, pal); Waves(right, pal); break;
            case "yangmills": Hexes(left, pal); Hexes(right, pal); break;
            case "hodge": Cycles(left, pal); Cycles(right, pal); break;
            case "bsd": Curve(left, pal); Curve(right, pal); break;
            default: Spiral(left, pal); Spiral(right, pal); break;
        }
        Cap(left, pal);
        Cap(right, palRight);
        c.Blit(left, false);
        c.Blit(right, true);

        // Жёлоб полоски: тёмное дно и рамка в 1 пиксель (слева цвет левой стороны, справа — правой)
        c.Rect(BarLeft - 1, BarY - 1, BarLeft + BarWidth, BarY + BarHeight, pal.main);
        if (spec.split) c.Rect(W / 2, BarY - 1, BarLeft + BarWidth, BarY + BarHeight, palRight.main);
        c.Rect(BarLeft, BarY, BarLeft + BarWidth - 1, BarY + BarHeight - 1, Hollow);
        c.Rect(BarLeft, BarY + BarHeight, BarLeft + BarWidth - 1, BarY + BarHeight, Color.Lerp(pal.main, Color.white, 0.25f));

        // Медальон над серединой: скошенные опоры к полоске, кольцо, четыре заклёпки
        for (int k = 0; k <= 9; k++)
        {
            int yTop = Mathf.Max(BarY + BarHeight, EmblemY - 2 - k);
            for (int s = -1; s <= 1; s += 2)
            {
                int x = W / 2 + (s < 0 ? -1 - (EmblemR - 3 + k) : EmblemR - 3 + k);
                c.Rect(x, BarY + BarHeight, x, yTop, k == 9 ? pal.main : pal.dark);
                c.Set(x, yTop, s < 0 ? pal.main : (spec.split ? palRight.main : pal.main));
            }
        }
        c.Disc(W / 2 - 0.5f, EmblemY, EmblemR + 1, pal.main);
        c.Disc(W / 2 - 0.5f, EmblemY, EmblemR, Hollow);
        c.Circle(W / 2 - 0.5f, EmblemY, EmblemR + 1, pal.light);
        if (spec.split)
            for (int y = 0; y < H; y++) for (int x = W / 2; x < W; x++)
                    if (c.Get(x, y) == pal.light) c.Set(x, y, palRight.light);
        for (int k = 0; k < 4; k++)
        {
            float a = (45f + 90f * k) * Mathf.Deg2Rad;
            c.Set(W / 2 - 0.5f + Mathf.Cos(a) * (EmblemR + 3), EmblemY + Mathf.Sin(a) * (EmblemR + 3), pal.accent);
        }
        c.Outline(Ink);
        return c.ToSprite("BossFrame_" + p.id);
    }

    /// <summary>Сплошной тёмный силуэт крыла: широкий у полоски, сужается к острию, с вырезом посередине.</summary>
    static void Blade(Px c, Pal p)
    {
        Color fill = Color.Lerp(p.dark, Color.black, 0.45f), edge = Color.Lerp(p.dark, p.main, 0.35f);
        int x0 = 1, x1 = WingW - 6;
        float y = Mid + 0.5f;
        var top = new int[WingW];
        var bot = new int[WingW];
        for (int x = x0; x <= x1; x++)
        {
            float t = (x - x0) / (float)(x1 - x0);   // 0 — остриё, 1 — у полоски
            float hh = 1.5f + 12f * Mathf.Sin(Mathf.Pow(t, 0.7f) * Mathf.PI * 0.85f);
            hh -= 3f * Mathf.Max(0f, 1f - Mathf.Abs(t - 0.42f) * 9f); // вырез — «перья» крыла
            top[x] = Mathf.RoundToInt(y + hh);
            bot[x] = Mathf.RoundToInt(y - hh);
            c.Rect(x, bot[x], x, top[x], fill);
        }
        for (int x = x0; x <= x1; x++) { c.Set(x, top[x], edge); c.Set(x, bot[x], edge); }
        for (int x = x0 + 1; x <= x1; x++)
        {
            for (int yy = Mathf.Min(top[x], top[x - 1]); yy <= Mathf.Max(top[x], top[x - 1]); yy++) c.Set(x, yy, edge);
            for (int yy = Mathf.Min(bot[x], bot[x - 1]); yy <= Mathf.Max(bot[x], bot[x - 1]); yy++) c.Set(x, yy, edge);
        }
    }

    /// <summary>Торцевая пластина, которая соединяет крыло с полоской.</summary>
    static void Cap(Px c, Pal p)
    {
        int x0 = WingW - 6;
        c.Rect(x0, BarY - 4, WingW - 1, BarY + BarHeight + 3, p.dark);
        c.Rect(x0, BarY - 4, x0, BarY + BarHeight + 3, p.main);
        c.Rect(x0, BarY + BarHeight + 3, WingW - 1, BarY + BarHeight + 3, p.light);
        c.Set(x0 + 3, Mid + 0.5f, p.accent);
    }

    // ---------- P: ровные дорожки схемы со стрелками ----------
    static void Circuit(Px c, Pal p)
    {
        int y = Mathf.RoundToInt(Mid);
        c.Rect(6, y, WingW - 6, y + 1, p.main);
        // верхняя и нижняя дорожки с изломом под 45°
        c.Line(WingW - 6, y + 6, 22, y + 6, p.main); c.Line(22, y + 6, 15, y + 13, p.main);
        c.Line(WingW - 6, y - 5, 22, y - 5, p.main); c.Line(22, y - 5, 15, y - 12, p.main);
        c.Rect(12, y + 12, 15, y + 15, p.light); c.Rect(13, y + 13, 14, y + 14, p.accent);
        c.Rect(12, y - 14, 15, y - 11, p.light); c.Rect(13, y - 13, 14, y - 12, p.accent);
        // стрелки «>» на центральной дорожке — решение за полиномиальное время, прямо
        for (int k = 0; k < 3; k++)
        {
            int ax = 14 + k * 8;
            c.Line(ax, y + 4, ax - 3, y + 1, p.light); c.Line(ax - 3, y, ax, y - 3, p.light);
        }
        c.Rect(2, y - 1, 5, y + 2, p.light);
        c.Rect(3, y, 4, y + 1, p.accent);
    }

    // ---------- NP: дерево перебора, каждая ветка делится надвое ----------
    static void Tree(Px c, Pal p)
    {
        void Branch(int x, int y, int depth, int len, int spread)
        {
            int ex = x - len;
            for (int s = -1; s <= 1; s += 2)
            {
                int ey = y + s * spread;
                c.Line(x, y, ex, ey, depth >= 3 ? p.main : p.light);
                if (depth >= 3) c.Line(x, y + 1, ex, ey + 1, p.main);
                if (depth > 1) Branch(ex, ey, depth - 1, Mathf.Max(3, len - 3), Mathf.Max(1, spread / 2 + 1));
                else { c.Set(ex - 1, ey, p.accent); c.Set(ex - 1, ey + 1, p.accent); }
            }
        }
        Branch(WingW - 6, Mathf.RoundToInt(Mid), 4, 12, 8);
    }

    // ---------- Риман: спирали и критическая прямая ----------
    static void Spiral(Px c, Pal p)
    {
        float cx = 17f, cy = Mid + 0.5f;
        for (float t = 0f; t < Mathf.PI * 5f; t += 0.03f)
        {
            float r = 1f + t * 0.75f;
            if (r > 12f) break;
            float a = t + Mathf.PI;
            c.Set(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r, r > 7f ? p.main : p.light);
            c.Set(cx + Mathf.Cos(a) * r + 1f, cy + Mathf.Sin(a) * r, r > 7f ? p.main : p.light);
        }
        // хвост спирали тянется к полоске
        c.Rect(28, Mathf.RoundToInt(Mid), WingW - 6, Mathf.RoundToInt(Mid) + 1, p.main);
        // критическая прямая Re(s) = 1/2 с нулями
        int lx = 35;
        c.Line(lx, 3, lx, H - 6, p.accent);
        foreach (int zy in new[] { 5, 10, H - 13, H - 8 })
        {
            c.Disc(lx, zy, 1.2f, p.accent);
            c.Set(lx, zy, Color.white);
        }
    }

    // ---------- Навье — Стокс: волны с завитками и пеной ----------
    static void Waves(Px c, Pal p)
    {
        for (int layer = 0; layer < 3; layer++)
        {
            float amp = 5f - layer * 1.4f, off = (layer - 1) * 7f, ph = layer * 1.3f;
            for (int x = 8; x < WingW - 5; x++)
            {
                float y = Mid + 0.5f + off + Mathf.Sin(x * 0.33f + ph) * amp * (x - 6f) / (WingW - 6f);
                float slope = Mathf.Cos(x * 0.33f + ph);
                c.Set(x, y, layer == 1 ? p.main : p.dark);
                c.Set(x, y + 1, layer == 1 ? p.light : p.main);
                if (slope > -0.25f && slope < 0.25f && Mathf.Sin(x * 0.33f + ph) > 0f) c.Set(x, y + 2, p.accent); // пена на гребнях
            }
        }
        // завиток на внешнем конце — вихрь
        for (float t = 0f; t < Mathf.PI * 3.2f; t += 0.04f)
        {
            float r = 0.8f + t * 0.55f;
            c.Set(7f + Mathf.Cos(-t) * r, Mid + 0.5f + Mathf.Sin(-t) * r, t > 6f ? p.main : p.accent);
        }
    }

    // ---------- Янг — Миллс: шестиугольники и щель у полоски ----------
    static void Hexes(Px c, Pal p)
    {
        float y = Mid + 0.5f;
        void Hex(float x, float hy, float r)
        {
            c.Poly(x, hy, r, 6, 0f, p.dark, true);
            c.Poly(x, hy, r, 6, 0f, p.main, false);
            c.Poly(x, hy, Mathf.Max(1f, r - 3f), 6, 0f, p.accent, r - 3f >= 1.5f);
        }
        Hex(33f, y, 6.5f);  // первый — с зазором до пластины: «щель масс» Δ > 0
        Hex(20f, y, 5f);
        Hex(9.5f, y, 4f);
        Hex(26.5f, y + 10f, 3.5f);
        Hex(26.5f, y - 10f, 3.5f);
        // скобки щели над и под зазором
        c.Line(40, (int)y + 9, 43, (int)y + 9, p.light); c.Line(40, (int)y - 9, 43, (int)y - 9, p.light);
        c.Line(40, (int)y + 9, 40, (int)y + 7, p.light); c.Line(43, (int)y + 9, 43, (int)y + 7, p.light);
        c.Line(40, (int)y - 9, 40, (int)y - 7, p.light); c.Line(43, (int)y - 9, 43, (int)y - 7, p.light);
    }

    // ---------- Ходж: сцепленные кольца-циклы и ромб ----------
    static void Cycles(Px c, Pal p)
    {
        float y = Mid + 0.5f;
        c.Circle(36f, y, 6f, p.main, 2f);
        c.Circle(26f, y, 6f, p.light, 2f);
        c.Circle(16.5f, y, 5f, p.main, 2f);
        // сцепление: правое кольцо снова поверх в нижней точке пересечения
        for (int yy = (int)y - 6; yy <= (int)y - 2; yy++)
            for (int x = 29; x <= 33; x++)
            {
                float d = Mathf.Sqrt((x - 36f) * (x - 36f) + (yy - y) * (yy - y));
                if (d <= 6.45f && d > 4.45f) c.Set(x, yy, p.main);
            }
        c.Poly(6f, y, 4.5f, 4, 0f, p.light, true);
        c.Poly(6f, y, 2f, 4, 0f, p.accent, true);
        c.Poly(26f, y + 11f, 2.5f, 4, 0f, p.accent, true);
        c.Poly(26f, y - 11f, 2.5f, 4, 0f, p.accent, true);
    }

    // ---------- BSD: эллиптическая кривая y² = x³ − x ----------
    static void Curve(Px c, Pal p)
    {
        float y0 = Mid + 0.5f;
        // x математический от −1.25 (у полоски) до 2.1 (наружу)
        float PX(float mx) => (WingW - 8) - (mx + 1.25f) * 11f;
        const float sy = 5.4f;
        for (float mx = -1f; mx <= 2.1f; mx += 0.004f)
        {
            float v = mx * mx * mx - mx;
            if (v < 0f) continue;
            float my = Mathf.Sqrt(v) * sy;
            if (my > 15f) continue;
            float px = PX(mx);
            Color col = mx < 0.5f ? p.light : p.main;
            c.Set(px, y0 + my, col); c.Set(px, y0 - my, col);
            c.Set(px - 1f, y0 + my, p.main); c.Set(px - 1f, y0 - my, p.main);
            c.Set(px, y0 + my + 1f, p.main); c.Set(px, y0 - my - 1f, p.main);
        }
        // хорда через три рациональные точки: (−1,0), (0,0), (1,0) и сложение точек
        c.Line(Mathf.RoundToInt(PX(-1f)), Mathf.RoundToInt(y0) + 4, Mathf.RoundToInt(PX(1.6f)), Mathf.RoundToInt(y0) - 7, p.dark);
        foreach (float mx in new[] { -1f, 0f, 1f })
        {
            c.Disc(PX(mx), y0, 1.3f, p.accent);
            c.Set(PX(mx), y0, Color.white);
        }
        float top = Mathf.Sqrt(2f * 2f * 2f - 2f) * sy;
        if (top <= 15f) { c.Disc(PX(2f), y0 + top, 1.2f, p.accent); c.Disc(PX(2f), y0 - top, 1.2f, p.accent); }
    }
}
