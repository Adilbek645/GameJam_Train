"""
Фон главного меню «цифрового» поезда: координатная сетка, графики функций вместо гор, ось X вместо рельсов,
неоновый поезд из фигур (машинист — квадрат), дым из цифр, фигуры-враги и формулы задач тысячелетия вдали.
192 кадра по 80 мс, бесшовная петля. Формат атласов тот же, что у make_train_hell_cinematic.py
(MainMenuBackdrop читает Resources/TrainHellWeather/train_weather_0..3.png), поэтому код меню не меняется.

Запуск: python make_digital_menu.py <Assets/Art/UI/Menu/Cinematic/Resources/TrainHellWeather> [папка_превью]
"""
import importlib.util
import math
import os
import random
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
spec = importlib.util.spec_from_file_location("cine", HERE / "make_train_hell_cinematic.py")
cine = importlib.util.module_from_spec(spec)
spec.loader.exec_module(cine)

W, H, N = cine.W, cine.H, cine.N
FONT = str(HERE.parent.parent / "Assets/Resources/Fonts/TrainHellPixel.ttf")
TAU = math.tau

INK = (10, 9, 18)
BG_TOP, BG_BOTTOM = (7, 10, 22), (14, 20, 46)
GRID_MINOR, GRID_MAJOR = (17, 25, 52), (27, 40, 78)
CYAN, CYAN_DIM = (110, 230, 240), (40, 90, 120)
PURPLE_DIM = (70, 52, 120)
GOLD = (250, 214, 116)

CLASSES = [(86, 214, 124), (96, 196, 255), (255, 150, 72), (200, 140, 255)]   # Арифметика, Геометрия, Алгебра, Матанализ
LOCO = (255, 112, 96)
AXIS_Y = 150


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))


_fspec = importlib.util.spec_from_file_location("pixfont", HERE / "make_pixel_font.py")
pixfont = importlib.util.module_from_spec(_fspec)
_fspec.loader.exec_module(pixfont)


def glyph_mask(text, size=8):
    """
    Пиксельный текст прямо из описаний глифов шрифта (make_pixel_font.py), без растеризации TTF:
    мелкие знаки (², λ, ×) не теряют пиксели. size — 8, 16, 24 (масштаб пикселя шрифта).
    """
    k = max(1, size // 8)
    asc, lh = pixfont.ASCENT, pixfont.ASCENT + pixfont.DESCENT
    width = sum(3 if c == " " else pixfont.pixels(c)[1] + 1 for c in text) + 1
    m = Image.new("L", (width * k, lh * k))
    x = 0
    for c in text:
        if c == " ":
            x += 3
            continue
        px, w = pixfont.pixels(c)
        for gx, gy in px:
            yy = asc - 1 - gy
            m.paste(255, ((x + gx) * k, yy * k, (x + gx + 1) * k, (yy + 1) * k))
        x += w + 1
    return m


MASKS = {}


def text(img, s, x, y, color, size=8, alpha=255):
    key = (s, size)
    if key not in MASKS:
        MASKS[key] = glyph_mask(s, size)
    m = MASKS[key]
    if alpha < 255:
        m = m.point(lambda p: alpha if p else 0)
    img.paste(color, (round(x + 1e-6), round(y + 1e-6)), m)  # округление, а не отсечение: петля бесшовна
    return m.width


def background(d, t):
    for y in range(H):
        d.line([(0, y), (W, y)], fill=lerp(BG_TOP, BG_BOTTOM, y / H))
    # Сетка: вертикальные линии едут влево (сдвиг кратен шагу — петля бесшовна)
    shift = round(t * 64)
    for x in range(-32, W + 32, 8):
        xx = x - shift % 32
        major = (x - shift % 32 + shift) % 32 == 0
        d.line([(xx, 0), (xx, AXIS_Y)], fill=GRID_MAJOR if major else GRID_MINOR)
    for y in range(6, AXIS_Y, 8):
        d.line([(0, y), (W, y)], fill=GRID_MAJOR if (AXIS_Y - y) % 32 == 0 else GRID_MINOR)


def stars(d, t):
    rnd = random.Random(5)
    for i in range(46):
        x, y = rnd.randrange(W), rnd.randrange(4, 96)
        ph = rnd.random()
        k = rnd.choice((1, 2, 3))
        v = (math.sin(TAU * (t * k + ph)) + 1) / 2
        if v < 0.25:
            continue
        c = lerp((40, 50, 90), (200, 230, 255), v)
        d.point((x, y), fill=c)
        if i % 9 == 0 and v > 0.8:  # «плюсики» — яркие звёзды
            d.point([(x - 1, y), (x + 1, y), (x, y - 1), (x, y + 1)], fill=lerp(c, (0, 0, 0), 0.4))


def formulas(img, t):
    """Задачи тысячелетия плывут на заднем плане (не мешают заголовку в центре сверху)."""
    items = [("P = NP ?", 18, 0.0), ("ζ(s) = 0", 62, 0.35), ("∇·u = 0", 30, 0.62), ("Δ > 0", 80, 0.8),
             ("H(p,p)", 46, 0.15), ("L(E,1)", 96, 0.5), ("e^iπ + 1 = 0", 74, 0.9)]
    span = W + 80
    for s, y, ph in items:
        x = (ph * span - t * span) % span - 60
        if 70 < x < 230 and y < 50:
            continue  # под заголовком — пусто
        text(img, s, x, y, (60, 70, 130), 8, 200)


def plot(d, t, base, amps, period, speed, color, fill):
    """График периодической функции — «горы». speed — сдвиг за петлю (кратен периоду)."""
    s = t * speed
    pts = []
    for x in range(-2, W + 3):
        u = (x + s) / period * TAU
        y = base + sum(a * math.sin(u * k + p) for a, k, p in amps)
        pts.append((x, round(y)))
    d.polygon(pts + [(W + 2, AXIS_Y), (-2, AXIS_Y)], fill=fill)
    d.line(pts, fill=color)


def shapes_far(d, t):
    """Фигуры-враги летят вдали и отстают от поезда."""
    rnd = random.Random(11)
    kinds = [(3, (255, 150, 72)), (0, (110, 240, 235)), (6, (128, 230, 115)), (4, (128, 216, 255)), (5, (115, 150, 255)), (8, (184, 128, 255))]
    for i in range(9):
        sides, col = kinds[i % len(kinds)]
        y = rnd.randrange(56, 104)
        r = rnd.choice((3, 4, 5))
        ph = rnd.random()
        k = rnd.choice((1, 2))
        x = ((ph - t * k) % 1.0) * (W + 40) - 20
        y += round(2 * math.sin(TAU * (t * 3 + ph)))
        rot = TAU * (t * k * 2 + ph)
        dim = lerp(col, BG_BOTTOM, 0.45)
        if sides == 0:
            d.ellipse([x - r, y - r, x + r, y + r], outline=dim)
        else:
            pts = [(x + r * math.cos(rot + j * TAU / sides), y + r * math.sin(rot + j * TAU / sides)) for j in range(sides)]
            d.polygon(pts, outline=dim)


def axis(d, img, t):
    d.rectangle([0, AXIS_Y + 1, W, H], fill=(8, 11, 26))
    for y in range(AXIS_Y + 6, H, 8):
        d.line([(0, y), (W, y)], fill=(14, 20, 42))
    d.line([(0, AXIS_Y), (W, AXIS_Y)], fill=CYAN)
    d.line([(0, AXIS_Y + 1), (W, AXIS_Y + 1)], fill=CYAN_DIM)
    shift = round(t * 640)
    for i in range(-2, W // 16 + 3):
        x = i * 16 - shift % 16
        d.line([(x, AXIS_Y + 2), (x, AXIS_Y + 4)], fill=CYAN_DIM)
        n = i + shift // 16
        if n % 4 == 0:  # подписи оси: 0, 4, 8… уезжают назад (по модулю 20 — петля бесшовна)
            text(img, str(n % 20), x - 2, AXIS_Y + 6, (50, 80, 120))


def wheel(d, cx, cy, r, t, color):
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=INK)
    d.ellipse([cx - r + 1, cy - r + 1, cx + r - 1, cy + r - 1], fill=lerp(color, INK, 0.55), outline=color)
    a = -TAU * t * 24  # по часовой: поезд едет вправо
    for k in range(2):
        aa = a + k * math.pi / 2
        d.line([(cx - math.cos(aa) * (r - 1), cy - math.sin(aa) * (r - 1)), (cx + math.cos(aa) * (r - 1), cy + math.sin(aa) * (r - 1))], fill=color)
    d.point((cx, cy), fill=(255, 255, 255))


def box(d, x0, y0, x1, y1, color):
    """Вагон: тёмный контур, заливка, блик сверху, тень снизу."""
    d.rounded_rectangle([x0 - 1, y0 - 1, x1 + 1, y1 + 1], 3, fill=INK)
    d.rounded_rectangle([x0, y0, x1, y1], 2, fill=color)
    d.line([(x0 + 2, y0), (x1 - 2, y0)], fill=lerp(color, (255, 255, 255), 0.5))
    d.line([(x0 + 1, y1), (x1 - 1, y1)], fill=lerp(color, INK, 0.4))


def train(d, img, t, frame):
    bob = 1 if (frame // 6) % 4 == 0 else 0       # стук на стыках
    top = AXIS_Y - 6 - 22 - bob
    symbols = [["+", "−", "×"], ["π", "θ", "°"], ["x²", "λ", "="], ["∫", "Σ", "∂"]]
    x = 6
    for wi, col in enumerate(CLASSES[:3]):
        x0, x1 = x, x + 66
        box(d, x0, top, x1, top + 20, col)
        for k in range(3):
            wx = x0 + 6 + k * 20
            d.rectangle([wx, top + 5, wx + 13, top + 13], fill=(12, 14, 30), outline=INK)
            glow = (math.sin(TAU * (t * 2 + wi * 0.3 + k * 0.17)) + 1) / 2
            text(img, symbols[wi][k], wx + 3, top + 4, lerp(col, (255, 255, 255), 0.3 + 0.4 * glow))
        for cx in (x0 + 12, x1 - 12):
            wheel(d, cx, AXIS_Y - 6, 5, t, col)
        d.line([(x1 + 1, top + 15), (x1 + 6, top + 15)], fill=(180, 190, 220))  # сцепка
        x = x1 + 7
    # Локомотив: кабина с квадратом-машинистом, котёл, труба
    lx = x
    box(d, lx, top - 8, lx + 26, top + 20, LOCO)
    d.rectangle([lx + 5, top - 3, lx + 21, top + 11], fill=(12, 14, 30), outline=INK)
    sq = 10
    sx, sy = lx + 8, top + 1
    d.rectangle([sx, sy, sx + sq, sy + sq], fill=(90, 230, 216), outline=INK)
    d.line([(sx + 1, sy + 1), (sx + sq - 1, sy + 1)], fill=(190, 255, 240))
    blink = frame % 64 < 3
    for ex in (sx + 3, sx + 7):
        if blink:
            d.point([(ex, sy + 5), (ex + 1, sy + 5)], fill=INK)
        else:
            d.rectangle([ex, sy + 4, ex + 1, sy + 6], fill=INK)
    box(d, lx + 27, top + 4, lx + 62, top + 20, lerp(LOCO, (255, 190, 90), 0.4))
    d.rectangle([lx + 48, top - 10, lx + 55, top + 3], fill=INK)
    d.rectangle([lx + 49, top - 9, lx + 54, top + 3], fill=(60, 62, 90))
    d.polygon([(lx + 62, top + 20), (lx + 72, top + 20), (lx + 62, top + 12)], fill=INK)  # «скотосбрасыватель»-клин
    d.polygon([(lx + 63, top + 19), (lx + 70, top + 19), (lx + 63, top + 13)], fill=GOLD)
    for cx in (lx + 9, lx + 33, lx + 51):
        wheel(d, cx, AXIS_Y - 6, 6 if cx > lx + 20 else 5, t, LOCO)
    return lx + 51, top - 10


def smoke(img, t, chimney):
    """Дым из цифр: 0 и 1 поднимаются и сносятся назад."""
    cx, cy = chimney
    for i in range(14):
        q = (i / 14 + t * 6) % 1.0
        x = cx - q * 90 + 3 * math.sin(TAU * (q * 2 + i * 0.3))
        y = cy - 4 - q * 34
        v = 1 - q
        col = lerp((40, 50, 80), (220, 240, 255), v)
        text(img, "1" if i % 3 else "0", x, y, col)


def glitch(img, frame):
    """Пару раз за петлю — «цифровой» сдвиг полосы кадра."""
    for start, y0, h, dx in ((40, 60, 6, 4), (41, 62, 3, -3), (131, 118, 5, 5), (132, 120, 2, -2)):
        if frame == start:
            band = img.crop((0, y0, W, y0 + h))
            img.paste(band, (dx, y0))
            d = ImageDraw.Draw(img)
            d.line([(0, y0 + h // 2), (W, y0 + h // 2)], fill=(120, 60, 160))


def image(frame):
    frame %= N              # все узоры периодичны по петле, кадр N совпадает с кадром 0
    t = frame / N
    img = Image.new("RGB", (W, H))
    d = ImageDraw.Draw(img)
    background(d, t)
    stars(d, t)
    formulas(img, t)
    plot(d, t, 100, [(9, 1, 0.0), (4, 3, 1.2)], 160, 160, PURPLE_DIM, (14, 16, 40))
    shapes_far(d, t)
    plot(d, t, 120, [(7, 1, 2.0), (3, 4, 0.4)], 80, 320, CYAN_DIM, (11, 15, 34))
    axis(d, img, t)
    chimney = train(d, img, t, frame)
    smoke(img, t, chimney)
    glitch(img, frame)
    return img


def main():
    out = Path(sys.argv[1])
    frames = [image(i) for i in range(N)]
    assert frames[0].tobytes() == image(N).tobytes(), "петля не бесшовна"
    cine.sheets(frames, out)
    if len(sys.argv) > 2:
        prev = Path(sys.argv[2])
        prev.mkdir(parents=True, exist_ok=True)
        for i in (0, 37, 96, 150):
            frames[i].resize((W * 3, H * 3), Image.NEAREST).save(prev / f"digital_{i:03}.png")
    print(f"{N} frames -> {out}")


if __name__ == "__main__":
    main()
