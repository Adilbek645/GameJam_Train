using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Пиксельная графика «цифрового» поезда, нарисованная кодом: квадрат-игрок, пули, сундуки, кольца взрывов.
/// 16 пикселей = 1 юнит, без сглаживания. Всё кэшируется — спрайт создаётся один раз.
/// </summary>
public static partial class ShapeArt
{
    public const int PPU = 16;

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    static readonly Color Clear = new Color(0, 0, 0, 0);
    public static readonly Color Ink = new Color(0.04f, 0.035f, 0.07f, 1f);

    // Цвета квадрата-игрока
    public static readonly Color PlayerBody = new Color(0.35f, 0.9f, 0.85f);
    static readonly Color PlayerLight = new Color(0.75f, 1f, 0.95f);
    static readonly Color PlayerShade = new Color(0.16f, 0.55f, 0.6f);

    // ---------- холст ----------
    class Canvas
    {
        public readonly int w, h;
        public readonly Color[] px;
        public Canvas(int w, int h) { this.w = w; this.h = h; px = new Color[w * h]; for (int i = 0; i < px.Length; i++) px[i] = Clear; }
        public void Set(int x, int y, Color c) { if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = c; }
        public Color Get(int x, int y) => x >= 0 && y >= 0 && x < w && y < h ? px[y * w + x] : Clear;
        public void Rect(int x0, int y0, int x1, int y1, Color c) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) Set(x, y, c); }

        /// <summary>Тёмная обводка в 1 пиксель вокруг всего непрозрачного.</summary>
        public void Outline(Color c)
        {
            var copy = (Color[])px.Clone();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (copy[y * w + x].a > 0f) continue;
                    bool near = false;
                    for (int dy = -1; dy <= 1 && !near; dy++)
                        for (int dx = -1; dx <= 1 && !near; dx++)
                        {
                            if (dx != 0 && dy != 0) continue;
                            int nx = x + dx, ny = y + dy;
                            if (nx >= 0 && ny >= 0 && nx < w && ny < h && copy[ny * w + nx].a > 0f) near = true;
                        }
                    if (near) px[y * w + x] = c;
                }
        }

        public Sprite ToSprite(Vector2 pivot, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name };
            tex.SetPixels(px);
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, PPU, 0, SpriteMeshType.FullRect);
            s.name = name;
            return s;
        }
    }

    static Sprite Cached(string key, System.Func<Sprite> make)
    {
        if (cache.TryGetValue(key, out var s) && s != null) return s;
        return cache[key] = make();
    }

    // ================= Игрок-квадрат =================
    /// <summary>
    /// Кадр квадрата 14×14 (pivot — середина низа, как у мага): squash — сплющивание по высоте (−2..+2 px),
    /// blink — моргнуть, look — куда смотрят глаза (−1, 0, 1).
    /// </summary>
    public static Sprite Square(int squash, bool blink, int look, bool recoil = false)
    {
        return Cached($"sq{squash}{blink}{look}{recoil}", () =>
        {
            const int W = 16, H = 16;
            var c = new Canvas(W, H);
            int bw = 10 + Mathf.Max(0, -squash), bh = 10 + squash;
            int x0 = (W - bw) / 2, y0 = 1, x1 = x0 + bw - 1, y1 = y0 + bh - 1;
            c.Rect(x0, y0, x1, y1, PlayerBody);
            c.Rect(x0, y0, x1, y0 + 1, PlayerShade);            // тень снизу
            c.Rect(x0, y1, x1, y1, PlayerLight);               // блик сверху
            c.Rect(x0, y0, x0, y1, PlayerLight);
            if (recoil) c.Rect(x0 + 1, y1 - 1, x1 - 1, y1 - 1, Color.white);
            // Глаза
            int ey = y0 + bh / 2 + 1;
            int ex = W / 2 + look;
            if (blink)
            {
                c.Rect(ex - 3, ey, ex - 2, ey, Ink);
                c.Rect(ex + 1, ey, ex + 2, ey, Ink);
            }
            else
            {
                c.Rect(ex - 3, ey, ex - 2, ey + 2, Ink);
                c.Rect(ex + 1, ey, ex + 2, ey + 2, Ink);
                c.Set(ex - 2, ey + 2, Color.white);
                c.Set(ex + 2, ey + 2, Color.white);
            }
            c.Outline(Ink);
            return c.ToSprite(new Vector2(0.5f, 0f), "square");
        });
    }

    public static Sprite[] PlayerIdle() => new[] { Square(0, false, 0), Square(0, false, 0), Square(-1, false, 0), Square(0, true, 0) };
    public static Sprite[] PlayerWalk() => new[] { Square(1, false, 1), Square(0, false, 1), Square(-1, false, 1), Square(0, false, 1) };
    public static Sprite[] PlayerShoot() => new[] { Square(-2, false, 1, true), Square(-1, false, 1), Square(0, false, 1) };

    // ================= Пули =================
    /// <summary>Пуля-квадратик size×size с белой серединой и цветной каймой (pivot — центр).</summary>
    public static Sprite Bullet(int size)
    {
        return Cached("bullet" + size, () =>
        {
            int n = size + 2;
            var c = new Canvas(n, n);
            c.Rect(1, 1, size, size, Color.white);
            c.Outline(new Color(1, 1, 1, 0.45f));
            return c.ToSprite(new Vector2(0.5f, 0.5f), "bullet");
        });
    }

    /// <summary>Точка 2×2 для искр и частиц.</summary>
    public static Sprite Dot() => Cached("dot", () => { var c = new Canvas(2, 2); c.Rect(0, 0, 1, 1, Color.white); return c.ToSprite(new Vector2(0.5f, 0.5f), "dot"); });

    /// <summary>Кольцо радиуса r пикселей толщиной 1 (взрывы Σ, зоны ∫).</summary>
    public static Sprite Ring(int r, bool filled)
    {
        return Cached($"ring{r}{filled}", () =>
        {
            int n = r * 2 + 3;
            var c = new Canvas(n, n);
            float cx = n / 2f, cy = n / 2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x + 0.5f - cx) * (x + 0.5f - cx) + (y + 0.5f - cy) * (y + 0.5f - cy));
                    if (filled ? d <= r : Mathf.Abs(d - r) < 0.7f) c.Set(x, y, filled ? new Color(1, 1, 1, d > r - 1.2f ? 1f : 0.45f) : Color.white);
                }
            return c.ToSprite(new Vector2(0.5f, 0.5f), "ring");
        });
    }

    // ================= Сундуки =================
    /// <summary>Сундук 16×14 (pivot — середина низа): корпус, крышка, полосы цвета редкости. open — крышка откинута.</summary>
    public static Sprite Chest(Rarity rarity, bool open)
    {
        return Cached($"chest{rarity}{open}", () =>
        {
            const int W = 18, H = 18;
            var c = new Canvas(W, H);
            Color trim = Rarities.Color(rarity);
            Color body = Color.Lerp(new Color(0.16f, 0.15f, 0.24f), trim, 0.18f);
            Color bodyDark = Color.Lerp(body, Color.black, 0.35f);
            Color trimDark = Color.Lerp(trim, Color.black, 0.35f);
            // Корпус
            c.Rect(2, 1, 15, 7, body);
            c.Rect(2, 1, 15, 1, bodyDark);
            c.Rect(2, 7, 15, 7, trim);
            c.Rect(2, 1, 2, 7, trimDark);
            c.Rect(15, 1, 15, 7, trimDark);
            c.Rect(8, 1, 9, 7, trim);
            if (!open)
            {
                // Крышка и замок
                c.Rect(2, 8, 15, 11, body);
                c.Rect(3, 12, 14, 12, body);
                c.Rect(2, 8, 15, 8, trimDark);
                c.Rect(3, 12, 14, 12, trim);
                c.Rect(8, 8, 9, 12, trim);
                c.Rect(7, 6, 10, 9, Color.white);
                c.Rect(8, 7, 9, 7, Ink);
            }
            else
            {
                // Откинутая крышка — узкая полоса сзади, внутри свет
                c.Rect(3, 6, 14, 6, Color.Lerp(trim, Color.white, 0.6f));
                c.Rect(2, 8, 15, 9, bodyDark);
                c.Rect(3, 10, 14, 13, body);
                c.Rect(3, 13, 14, 13, trim);
                c.Rect(8, 10, 9, 13, trim);
            }
            c.Outline(Ink);
            return c.ToSprite(new Vector2(0.5f, 0f), "chest");
        });
    }
}
