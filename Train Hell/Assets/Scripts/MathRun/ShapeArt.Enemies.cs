using UnityEngine;

/// <summary>Вид геометрической фигуры-врага.</summary>
public enum ShapeKind { Circle, Ring, Polygon, Star, Ellipse }

/// <summary>Описание фигуры: форма, размер в пикселях, цвета, внутренний узор.</summary>
public class ShapeSpec
{
    public ShapeKind kind = ShapeKind.Polygon;
    public int sides = 4;
    public int radius = 6;              // пикселей
    public float rotation = 90f;        // градусов: 90 — вершина вверх
    public float aspect = 1f;           // Ellipse: ширина / высота
    public Color color = Color.white;
    public Color? accent;               // внутренний узор (боссы)
    public ShapeKind innerKind = ShapeKind.Polygon;
    public int innerSides;              // 0 — без узора
    public bool split;                  // P vs NP: левая половина одного цвета, правая — другого
}

/// <summary>Кадры фигуры для EnemyDefinition.</summary>
public class ShapeFrames
{
    public Sprite[] walk, attack, death, phaseTwo;
    public Sprite bullet;
    public float bodyRadius, bodyCenterHeight;
}

public static partial class ShapeArt
{
    /// <summary>Все кадры врага-фигуры: ходьба (покачивание), замах/выпад, вспышка и рассыпание, вторая фаза.</summary>
    public static ShapeFrames EnemyFrames(ShapeSpec s)
    {
        var f = new ShapeFrames
        {
            walk = new Sprite[4],
            attack = new Sprite[2],
            death = new Sprite[4],
            phaseTwo = new Sprite[4],
        };
        for (int i = 0; i < 4; i++)
        {
            float wobble = s.kind == ShapeKind.Circle || s.kind == ShapeKind.Ring ? 0f : Mathf.Sin(i * Mathf.PI / 2f) * 7f;
            int squash = s.kind == ShapeKind.Circle || s.kind == ShapeKind.Ring ? (i == 1 ? 1 : i == 3 ? -1 : 0) : 0;
            f.walk[i] = DrawShape(s, s.color, wobble, squash, 0, Mode.Normal);
            f.phaseTwo[i] = DrawShape(s, Color.Lerp(s.color, new Color(1f, 0.2f, 0.25f), 0.5f), wobble * 1.6f + i * 6f, squash, 0, Mode.Angry);
        }
        f.attack[0] = DrawShape(s, Color.Lerp(s.color, Color.white, 0.45f), 0f, 0, -1, Mode.Windup);
        f.attack[1] = DrawShape(s, s.color, 0f, 0, 1, Mode.Angry);
        f.death[0] = DrawShape(s, Color.white, 0f, 0, 0, Mode.Flash);
        for (int k = 1; k < 4; k++) f.death[k] = DrawShape(s, s.color, k * 12f, 0, -k, (Mode)((int)Mode.Break1 + k - 1));
        f.bullet = EnemyBullet(s.color, s.kind == ShapeKind.Polygon && s.sides == 3);
        f.bodyRadius = s.radius / 16f * 0.92f;
        f.bodyCenterHeight = (s.radius + 3) / 16f;
        return f;
    }

    enum Mode { Normal, Windup, Angry, Flash, Break1, Break2, Break3 }

    static Sprite DrawShape(ShapeSpec s, Color fill, float extraRot, int squash, int grow, Mode mode)
    {
        int R = s.radius;
        int n = R * 2 + 8;
        var c = new Canvas(n, n);
        float cx = n / 2f, cy = R + 3 + 0.5f;
        float R2 = R + grow;
        Color light = Color.Lerp(fill, Color.white, 0.4f), shade = Color.Lerp(fill, Color.black, 0.35f);
        var rnd = new System.Random(R * 31 + (int)mode);

        bool Inside(float x, float y, ShapeKind kind, int sides, float radius, float rot)
        {
            float dx = x - cx, dy = (y - cy) * (radius + squash > 0 ? radius / (radius + squash) : 1f);
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Atan2(dy, dx) - rot * Mathf.Deg2Rad;
            switch (kind)
            {
                case ShapeKind.Circle: return d <= radius;
                case ShapeKind.Ring: return d <= radius && d >= radius - 2.2f;
                case ShapeKind.Ellipse:
                {
                    float ex = dx / (radius * s.aspect), ey = dy / radius;
                    return ex * ex + ey * ey <= 1f;
                }
                case ShapeKind.Star:
                {
                    float sector = Mathf.PI * 2f / sides;
                    float m = Mathf.Repeat(a, sector) - sector * 0.5f;
                    float t = Mathf.Abs(m) / (sector * 0.5f);   // 0 — на луче, 1 — между лучами
                    return d <= Mathf.Lerp(radius, radius * 0.48f, t);
                }
                default:
                {
                    float sector = Mathf.PI * 2f / sides;
                    float m = Mathf.Repeat(a, sector) - sector * 0.5f;
                    return d <= radius * Mathf.Cos(Mathf.PI / sides) / Mathf.Cos(m);
                }
            }
        }

        float rotation = s.rotation + extraRot;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                if (!Inside(px, py, s.kind, s.sides, R2, rotation)) continue;
                // Рассыпание: часть пикселей пропадает, остальное разлетается
                if (mode >= Mode.Break1)
                {
                    int k = mode - Mode.Break1 + 1;
                    if (rnd.NextDouble() < 0.25 * k + 0.15) continue;
                }
                Color col = fill;
                if (s.split && px > cx && mode != Mode.Flash) col = s.accent ?? fill;
                bool top = !Inside(px, py + 1f, s.kind, s.sides, R2, rotation);
                bool bottom = !Inside(px, py - 1f, s.kind, s.sides, R2, rotation);
                if (mode != Mode.Flash)
                {
                    if (top) col = Color.Lerp(col, Color.white, 0.4f);
                    else if (bottom) col = Color.Lerp(col, Color.black, 0.35f);
                }
                // Внутренний узор босса
                if (s.innerSides > 0 && mode != Mode.Flash && Inside(px, py, s.innerKind, s.innerSides, R2 * 0.55f, -rotation * 1.5f)
                    && !Inside(px, py, s.innerKind, s.innerSides, R2 * 0.55f - 1.6f, -rotation * 1.5f))
                    col = s.accent ?? light;
                c.Set(x, y, col);
            }

        // Глаза: у крупных — два злых, у мелких — один
        if (mode != Mode.Flash && mode < Mode.Break1 && s.kind != ShapeKind.Ring)
        {
            int ex = Mathf.RoundToInt(cx), ey = Mathf.RoundToInt(cy);
            Color eye = mode == Mode.Windup ? new Color(1f, 0.95f, 0.6f) : Ink;
            if (R >= 5)
            {
                int gap = R >= 9 ? 3 : 2;
                c.Rect(ex - gap - 1, ey, ex - gap, ey + 1, eye);
                c.Rect(ex + gap - 1, ey, ex + gap, ey + 1, eye);
                if (mode == Mode.Angry || mode == Mode.Windup)
                {
                    c.Set(ex - gap - 2, ey + 3, Ink); c.Set(ex - gap - 1, ey + 2, Ink);
                    c.Set(ex + gap + 1, ey + 3, Ink); c.Set(ex + gap, ey + 2, Ink);
                }
            }
            else c.Set(ex, ey, eye);
        }
        if (mode != Mode.Flash && mode < Mode.Break2) c.Outline(Ink);
        return c.ToSprite(new Vector2(0.5f, 0f), "enemy");
    }

    /// <summary>Пуля врага: ромбик (у треугольников — треугольник) цвета фигуры с белой серединой.</summary>
    public static Sprite EnemyBullet(Color color, bool triangle)
    {
        return Cached($"ebullet{ColorUtility.ToHtmlStringRGB(color)}{triangle}", () =>
        {
            var c = new Canvas(9, 9);
            for (int y = 0; y < 9; y++)
                for (int x = 0; x < 9; x++)
                {
                    int dx = Mathf.Abs(x - 4), dy = Mathf.Abs(y - 4);
                    bool inside = triangle ? (y >= 1 && y <= 7 && dx <= (7 - y) / 2 + 1) : dx + dy <= 3;
                    if (inside) c.Set(x, y, dx + dy <= 1 ? Color.white : color);
                }
            c.Outline(Ink);
            return c.ToSprite(new Vector2(0.5f, 0.5f), "ebullet");
        });
    }
}
