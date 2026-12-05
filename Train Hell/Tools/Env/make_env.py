"""
Графика окружения вагона: что под вагоном (тележки с колёсами, рама, насыпь с рельсом и шпалами),
вид в окнах (холмы, лес, столбы — светлые силуэты, окрашиваются в Unity), свет из окон на полу,
лужи (вода / лёд / масло) и разряды тока, бочка с маслом, подсказка клавиши E.
Красный и ярко-жёлтый не используются (они только у вражеских пуль).
Запуск: python make_env.py <Assets/Art/Env>
"""
import math
import os
import random
import sys
from PIL import Image

OUT = sys.argv[1]
PROPS = os.path.join(OUT, "Props")
os.makedirs(PROPS, exist_ok=True)

O = (0x14, 0x10, 0x1c, 255)


def rgba(h, a=255):
    h = h.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def new(w, h):
    return Image.new("RGBA", (w, h), (0, 0, 0, 0))


def rect(img, x0, y0, x1, y1, c):
    for y in range(max(0, y0), min(img.height, y1 + 1)):
        for x in range(max(0, x0), min(img.width, x1 + 1)):
            img.putpixel((x, y), c)


def px(img, x, y, c):
    if 0 <= x < img.width and 0 <= y < img.height:
        img.putpixel((x, y), c)


def save(img, name, folder=OUT):
    img.save(os.path.join(folder, name + ".png"))


# ---------------- насыпь под вагоном (бесшовная по горизонтали) ----------------
def track(name, ground, ground_dark, ground_light, gravel, gravel_dark):
    W, H = 32, 56
    img = new(W, H)
    rnd = random.Random(name)
    shadow = rgba("#0c0a12")
    # тень от вагона
    rect(img, 0, 0, W - 1, 6, shadow)
    # щебень насыпи
    for y in range(7, 24):
        for x in range(W):
            c = gravel if rnd.random() < 0.6 else gravel_dark
            if y < 9:
                c = shadow if rnd.random() < 0.5 else gravel_dark
            px(img, x, y, c)
    # шпалы (торцы) каждые 8 px
    for x0 in range(1, W, 8):
        rect(img, x0, 9, x0 + 4, 14, rgba("#3a302c"))
        rect(img, x0, 9, x0 + 4, 9, rgba("#55453a"))
        rect(img, x0, 14, x0 + 4, 14, rgba("#241c1a"))
    # рельс (колёса стоят на нём)
    rect(img, 0, 7, W - 1, 7, rgba("#c6cbd6"))
    rect(img, 0, 8, W - 1, 8, rgba("#6b707c"))
    rect(img, 0, 9, W - 1, 9, rgba("#3b3d45"))
    # откос насыпи
    for x in range(W):
        edge = 22 + int(1.5 * math.sin(x / W * 2 * math.pi * 2))
        for y in range(edge, 26):
            px(img, x, y, gravel_dark)
    # земля / снег
    for y in range(26, H):
        for x in range(W):
            r = rnd.random()
            c = ground if r < 0.82 else (ground_dark if r < 0.94 else ground_light)
            px(img, x, y, c)
    # кочки и камни
    for _ in range(6):
        x, y = rnd.randrange(W), rnd.randrange(30, H - 2)
        px(img, x, y, ground_light)
        px(img, (x + 1) % W, y, ground_light)
        px(img, x, y + 1, ground_dark)
        px(img, (x + 1) % W, y + 1, ground_dark)
    save(img, name)


track("track_snow", rgba("#c8e0ea"), rgba("#8fb4c8"), rgba("#f2fbff"), rgba("#6b707c"), rgba("#4a4d57"))
track("track_dirt", rgba("#3a3a2e"), rgba("#2b2a22"), rgba("#55553f"), rgba("#5c606b"), rgba("#3b3d45"))

# ---------------- рама под днищем (бесшовная) ----------------
img = new(16, 6)
rect(img, 0, 0, 15, 5, rgba("#1b1c22"))
rect(img, 0, 1, 15, 1, rgba("#3b3d45"))
rect(img, 0, 4, 15, 4, rgba("#24262e"))
px(img, 3, 2, rgba("#6b707c")); px(img, 11, 2, rgba("#6b707c"))
save(img, "underframe")

# ---------------- тележка (рама с рессорами, без колёс) ----------------
img = new(32, 9)
iron, ironl, irond = rgba("#3b3d45"), rgba("#6b707c"), rgba("#24262e")
rect(img, 2, 1, 29, 5, O)
rect(img, 3, 2, 28, 4, iron)
rect(img, 3, 2, 28, 2, ironl)
for cx in (7, 24):            # буксы над осями колёс
    rect(img, cx - 3, 0, cx + 3, 7, O)
    rect(img, cx - 2, 1, cx + 2, 6, irond)
    px(img, cx, 3, ironl)
for sx in (13, 15, 17):       # рессоры
    rect(img, sx, 2, sx, 6, ironl)
rect(img, 12, 6, 19, 7, O)
save(img, "bogie")

# ---------------- колёса тележки (4 кадра поворота) ----------------
for f in range(4):
    img = new(10, 10)
    c = 4.5
    for y in range(10):
        for x in range(10):
            d = math.hypot(x - c, y - c)
            if d <= 5.0:
                img.putpixel((x, y), O)
            if d <= 4.0:
                img.putpixel((x, y), rgba("#5c606b"))
            if d <= 3.0:
                img.putpixel((x, y), rgba("#2b2d35"))
    for k in range(4):
        a = k * math.pi / 2 + f * math.pi / 8
        for r in (1.2, 2.2, 3.2):
            px(img, round(c + math.cos(a) * r), round(c + math.sin(a) * r), rgba("#8e939e"))
    px(img, 4, 4, rgba("#c6cbd6")); px(img, 5, 5, rgba("#c6cbd6"))
    save(img, f"bogie_wheel_{f}")

# ---------------- вид из окна (белые силуэты) ----------------
W_ = (255, 255, 255, 255)
img = new(64, 6)
for x in range(64):
    h = 3 + 1.6 * math.sin(x / 64 * 2 * math.pi) + 1.2 * math.sin(x / 64 * 2 * math.pi * 3 + 1)
    for y in range(6 - int(round(h)), 6):
        px(img, x, y, W_)
save(img, "view_hills")

img = new(48, 6)
rnd = random.Random(9)
x = 0
while x < 48:
    h = rnd.randint(3, 6)
    for yy in range(h):
        half = yy // 2
        for xx in range(-half, half + 1):
            px(img, (x + xx) % 48, 6 - h + yy, W_)
    x += rnd.randint(3, 7)
rect(img, 0, 5, 47, 5, W_)
save(img, "view_trees")

img = new(3, 12)
rect(img, 1, 0, 1, 11, W_)
rect(img, 0, 1, 2, 1, W_)
save(img, "view_pole")

# ---------------- свет из окна на полу ----------------
img = new(16, 10)
for y in range(10):
    shift = y // 2
    for x in range(2, 14):
        X = x - 2 + shift
        if (x + y) % 2 == 0 or 3 < x < 12:
            px(img, X, y, W_)
save(img, "window_light")


# ---------------- лужи ----------------
def blob_mask(w, h, seed):
    rnd = random.Random(seed)
    cx, cy = (w - 1) / 2, (h - 1) / 2
    k = [rnd.uniform(0, 6.28) for _ in range(3)]
    mask = [[False] * w for _ in range(h)]
    for y in range(h):
        for x in range(w):
            a = math.atan2(y - cy, x - cx)
            r = 1 + 0.12 * math.sin(a * 2 + k[0]) + 0.08 * math.sin(a * 3 + k[1]) + 0.05 * math.sin(a * 5 + k[2])
            dx, dy = (x - cx) / (w / 2 - 0.5), (y - cy) / (h / 2 - 0.5)
            mask[y][x] = dx * dx + dy * dy <= r * r * 0.92
    return mask


def edge(mask, x, y):
    h, w = len(mask), len(mask[0])
    for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        X, Y = x + dx, y + dy
        if not (0 <= X < w and 0 <= Y < h) or not mask[Y][X]:
            return True
    return False


PW, PH = 32, 18
mask = blob_mask(PW, PH, 5)


def puddle(name, rim, fill, light, dark, alpha_fill, detail):
    img = new(PW, PH)
    rnd = random.Random(name)
    for y in range(PH):
        for x in range(PW):
            if not mask[y][x]:
                continue
            if edge(mask, x, y):
                img.putpixel((x, y), rim)
            else:
                c = fill
                if y < PH * 0.4 and rnd.random() < 0.08:
                    c = light
                if y > PH * 0.7 and rnd.random() < 0.15:
                    c = dark
                img.putpixel((x, y), (c[0], c[1], c[2], alpha_fill))
    detail(img, rnd)
    save(img, name)


def water_detail(img, rnd):
    for (x, y, l) in ((8, 5, 5), (18, 4, 3), (22, 11, 4)):
        for i in range(l):
            px(img, x + i, y, rgba("#bff3ff", 230))


def ice_detail(img, rnd):
    for (x, y) in ((6, 6), (15, 9), (23, 5)):
        for i in range(5):
            px(img, x + i, y + (i % 3) - 1, rgba("#ffffff", 255))
    for i in range(6):
        px(img, 10 + i, 3, rgba("#ffffff", 255))


def oil_detail(img, rnd):
    # радужная плёнка: бирюзовые и сиреневые разводы
    for (x, y, l, c) in ((7, 5, 6, "#3c866a"), (9, 6, 4, "#8a6ac8"), (19, 9, 5, "#3a7a8a"), (20, 10, 3, "#a060c0")):
        for i in range(l):
            px(img, x + i, y, rgba(c, 255))
    px(img, 12, 4, rgba("#c4bcf4", 255))


puddle("puddle_water", rgba("#1d3f66", 220), rgba("#2f7da6"), rgba("#74c6dc"), rgba("#1d4f7a"), 170, water_detail)
puddle("puddle_ice", rgba("#5a8aa6", 255), rgba("#a8e0f0"), rgba("#e8fbff"), rgba("#74c6dc"), 235, ice_detail)
puddle("puddle_oil", rgba("#0c0a12", 240), rgba("#1c1626"), rgba("#3a3050"), rgba("#100c18"), 235, oil_detail)

# ---------------- разряд тока по воде (3 кадра) ----------------
for f in range(3):
    img = new(PW, PH)
    rnd = random.Random(100 + f)
    for _ in range(6):
        x, y = rnd.randrange(4, PW - 4), rnd.randrange(3, PH - 3)
        for _ in range(12):
            if 0 <= x < PW and 0 <= y < PH and mask[y][x]:
                img.putpixel((x, y), rgba("#e8fbff") if rnd.random() < 0.4 else rgba("#5fe1f0"))
            x += rnd.choice((-1, 1, 1))
            y += rnd.choice((-1, 0, 1))
    save(img, f"zap_{f}")

# ---------------- бочка с маслом (силуэт как у грузовой бочки) ----------------
src = [
    "................",
    "................",
    ".....AAAAAA.....",
    "...ABCCCCCCBA...",
    "...BCDDDDDDCB...",
    "..ABCCCCCCCCBA..",
    "..ABBCCCCCCBBA..",
    "..ABEFEEEEEEBA..",
    ".ABBBCBBGBCBBBA.",
    ".ABBBBBGGGBBBBA.",
    ".ABBBBBGGGBBBBA.",
    "..ABEFEEEEEEBA..",
    "..ABBBBBBBBBBA..",
    "...ABBBBBBBBAA..",
    "..AAAAAAAAAAAAA.",
    ".....AAAAAAA....",
]
pal = {"A": rgba("#111420"), "B": rgba("#2a2238"), "C": rgba("#1a1424"), "D": rgba("#4a3f5e"),
       "E": rgba("#3c6e73"), "F": rgba("#7fd0c8"), "G": rgba("#c4bcf4")}
img = new(16, 16)
for y, row in enumerate(src):
    for x, ch in enumerate(row):
        if ch in pal:
            img.putpixel((x, y), pal[ch])
save(img, "oil_barrel", PROPS)

# ---------------- подсказка «E» ----------------
img = new(9, 9)
rect(img, 0, 0, 8, 8, O)
rect(img, 1, 1, 7, 7, rgba("#c6cbd6"))
rect(img, 0, 8, 8, 8, rgba("#6b707c"))
for y in range(2, 7):
    px(img, 3, y, O)
for y in (2, 6):
    for x in range(3, 6):
        px(img, x, y, O)
px(img, 4, 4, O)
save(img, "key_e")

print("ok")
