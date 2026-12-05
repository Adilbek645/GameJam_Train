"""
Графика экранов забега: вагоны сбоку (по биомам), локомотив, колёса, слои фона, иконки биомов
и модификаторов, элементы HUD (большое сердце, рамка, кристалл маны, кристалл опыта).
Палитры биомов — те же секторы цветового круга, что у врагов; красный и ярко-жёлтый не используются
(они только у вражеских пуль), кроме сердца в HUD.
Запуск: python make_run_ui.py <Assets/Art/UI>
"""
import math
import os
import sys
from PIL import Image

OUT = sys.argv[1]
TRAIN = os.path.join(OUT, "Train")
ICONS = os.path.join(OUT, "Icons")
os.makedirs(TRAIN, exist_ok=True)
os.makedirs(ICONS, exist_ok=True)

O = (0x14, 0x10, 0x1c, 255)  # общий контур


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


# ---------------- вагоны сбоку ----------------
BIOMES = {
    #           корпус тёмный, корпус, свет, крыша, крыша свет, окно, окно свет, отделка
    "winter":  ("#1d3f66", "#2f7da6", "#74c6dc", "#c8e8f0", "#ffffff", "#12223a", "#bff3ff", "#d8f7ff"),
    "boiler":  ("#3b144a", "#6a2a6e", "#a0469c", "#2b2533", "#45404f", "#1a0f22", "#f0a0e8", "#d062e8"),
    "cargo":   ("#27332b", "#465c44", "#748e62", "#3a3330", "#5a4f46", "#1a2018", "#b0c48c", "#8a7a6a"),
    "luxury":  ("#17252f", "#23524a", "#3c866a", "#2e2a44", "#524a7a", "#141a2a", "#c4bcf4", "#c6bed6"),
    "engine":  ("#24262e", "#3b3d45", "#5c606b", "#1f2026", "#3b3d45", "#10131a", "#5fe1f0", "#8e939e"),
}


def wagon(name, pal):
    dk, md, lt, rf, rfl, win, winl, trim = [rgba(c) for c in pal]
    W, H = 88, 34
    img = new(W, H)
    # крыша
    rect(img, 3, 0, W - 4, 0, O)
    rect(img, 2, 1, W - 3, 4, O)
    rect(img, 3, 1, W - 4, 3, rf)
    rect(img, 4, 1, W - 5, 1, rfl)
    # корпус
    rect(img, 1, 5, W - 2, 27, O)
    rect(img, 2, 5, W - 3, 26, md)
    rect(img, 2, 5, W - 3, 6, lt)
    rect(img, 2, 22, W - 3, 26, dk)
    rect(img, 2, 21, W - 3, 21, trim)
    # окна
    for i in range(6):
        x = 8 + i * 12
        if name == "cargo":
            # грузовой: доски и одна дверь вместо окон
            continue
        rect(img, x, 9, x + 7, 17, O)
        rect(img, x + 1, 10, x + 6, 16, win)
        px(img, x + 1, 10, winl); px(img, x + 2, 10, winl); px(img, x + 1, 11, winl)
    if name == "cargo":
        for y in (9, 13, 17):
            rect(img, 2, y, W - 3, y, dk)
        rect(img, 36, 8, 51, 20, O); rect(img, 37, 9, 50, 19, lt)
        for k in range(12):
            px(img, 38 + k, 10 + k * 9 // 12, dk); px(img, 49 - k, 10 + k * 9 // 12, dk)
    if name == "winter":
        for x in range(4, W - 4, 3):  # сосульки
            px(img, x, 5, rgba("#ffffff")); px(img, x, 6, rgba("#bff3ff"))
        rect(img, 3, 0, W - 4, 0, rgba("#ffffff"))
    if name == "boiler":
        for x in (20, 44, 68):  # трубы на крыше
            rect(img, x, 0, x + 3, 4, O); rect(img, x + 1, 0, x + 2, 3, rgba("#45404f"))
    if name == "luxury":
        for x in range(4, W - 4, 4):
            px(img, x, 21, rgba("#ece8ff"))
    # рама и сцепки
    rect(img, 6, 27, W - 7, 29, O)
    rect(img, 7, 28, W - 8, 28, rgba("#3b3d45"))
    rect(img, 0, 24, 1, 26, O); rect(img, W - 2, 24, W - 1, 26, O)
    img.save(os.path.join(TRAIN, f"wagon_{name}.png"))


for k, v in BIOMES.items():
    wagon(k, v)

# ---------------- локомотив ----------------
def locomotive():
    W, H = 76, 44
    img = new(W, H)
    iron, ironl, irond = rgba("#3b3d45"), rgba("#6b707c"), rgba("#24262e")
    teal, teall = rgba("#2f6f6f"), rgba("#5fb3a9")
    # котёл
    rect(img, 4, 14, 58, 37, O)
    rect(img, 5, 15, 57, 36, iron)
    rect(img, 5, 15, 57, 17, ironl)
    rect(img, 5, 32, 57, 36, irond)
    for x in (16, 30, 44):
        rect(img, x, 15, x, 36, irond)
    # будка машиниста (сзади, слева — поезд едет вправо)
    rect(img, 0, 4, 22, 37, O)
    rect(img, 1, 5, 21, 36, teal)
    rect(img, 1, 5, 21, 7, teall)
    rect(img, 5, 10, 16, 19, O); rect(img, 6, 11, 15, 18, rgba("#10131a"))
    px(img, 6, 11, rgba("#5fe1f0")); px(img, 7, 11, rgba("#5fe1f0"))
    rect(img, 0, 2, 23, 4, O); rect(img, 1, 2, 22, 3, rgba("#1f2026"))
    # труба
    rect(img, 46, 2, 53, 14, O); rect(img, 47, 3, 52, 13, iron); rect(img, 44, 0, 55, 3, O); rect(img, 45, 1, 54, 2, ironl)
    # фонарь и нос
    rect(img, 58, 20, 63, 27, O); rect(img, 59, 21, 62, 26, rgba("#bff3ff")); px(img, 59, 21, rgba("#ffffff"))
    for i in range(10):  # скотосбрасыватель
        rect(img, 58 + i, 36 - i // 2, 58 + i, 37, O)
        if i < 9: px(img, 58 + i, 37 - i // 2, ironl)
    rect(img, 4, 37, 60, 39, O); rect(img, 5, 38, 59, 38, irond)
    img.save(os.path.join(TRAIN, "locomotive.png"))


locomotive()

# ---------------- колёса (2 кадра) ----------------
for f in range(2):
    img = new(11, 11)
    c = 5
    for y in range(11):
        for x in range(11):
            d = math.hypot(x - c, y - c)
            if d <= 5.4:
                img.putpixel((x, y), O)
            if d <= 4.4:
                img.putpixel((x, y), rgba("#5c606b"))
            if d <= 2.2:
                img.putpixel((x, y), rgba("#3b3d45"))
    for k in range(4):
        a = (k * math.pi / 2) + (f * math.pi / 4)
        for r in (2, 3, 4):
            px(img, round(c + math.cos(a) * r), round(c + math.sin(a) * r), rgba("#8e939e"))
    px(img, c, c, rgba("#c6cbd6"))
    img.save(os.path.join(TRAIN, f"wheel_{f}.png"))

# ---------------- фон (бесшовные слои, светлые — окрашиваются в Unity) ----------------
def layer_mountains():
    W, H = 256, 56
    img = new(W, H)
    for x in range(W):
        h = 22 + 12 * math.sin(x / W * 2 * math.pi * 2) + 7 * math.sin(x / W * 2 * math.pi * 5 + 1) \
            + 3 * math.sin(x / W * 2 * math.pi * 11)
        top = int(H - h)
        for y in range(top, H):
            shade = 255 if y > top + 2 else 235
            img.putpixel((x, y), (shade, shade, shade, 255))
        # снежные шапки
        for y in range(top, min(H, top + 3)):
            img.putpixel((x, y), (255, 255, 255, 255))
    img.save(os.path.join(TRAIN, "bg_mountains.png"))


def layer_trees():
    W, H = 256, 40
    img = new(W, H)
    import random
    rnd = random.Random(4)
    x = 0
    while x < W:
        h = rnd.randint(16, 30)
        w = h // 2
        for yy in range(h):
            half = int((yy / h) * w * 0.5) + 1
            y = H - h + yy - 4
            for xx in range(-half, half + 1):
                X = (x + xx) % W
                if 0 <= y < H:
                    img.putpixel((X, y), (255, 255, 255, 255))
        for y in range(H - 4, H):
            img.putpixel((x % W, y), (255, 255, 255, 255))
        x += rnd.randint(7, 14)
    rect(img, 0, H - 3, W - 1, H - 1, (255, 255, 255, 255))
    img.save(os.path.join(TRAIN, "bg_trees.png"))


def layer_rails():
    W, H = 32, 8
    img = new(W, H)
    for x in range(0, W, 8):
        rect(img, x, 2, x + 4, 7, rgba("#3a302c"))
        rect(img, x, 2, x + 4, 2, rgba("#55453a"))
    rect(img, 0, 1, W - 1, 2, rgba("#8e939e"))
    rect(img, 0, 3, W - 1, 3, rgba("#3b3d45"))
    img.save(os.path.join(TRAIN, "bg_rails.png"))


layer_mountains()
layer_trees()
layer_rails()

# клубы пара
img = new(9, 9)
for y in range(9):
    for x in range(9):
        d = math.hypot(x - 4, y - 4)
        if d <= 4.3:
            img.putpixel((x, y), (0xc8, 0xd6, 0xe6, 255) if d > 2.5 else (0xf0, 0xf6, 0xff, 255))
img.save(os.path.join(TRAIN, "puff.png"))


# ---------------- иконки 12x12 ----------------
def icon(name, rows, pal):
    img = new(12, 12)
    for y, r in enumerate(rows):
        for x, ch in enumerate(r.ljust(12, ".")[:12]):
            if ch == ".":
                continue
            img.putpixel((x, y), O if ch == "o" else rgba(pal[ch]))
    img.save(os.path.join(ICONS, name + ".png"))


icon("biome_winter", [
    ".....oo.....", "..o..ll..o..", ".olo.ll.olo.", "..olollolo..", "...ollllo...", "oollllllll oo".replace(" ", ""),
    "oollllllll oo".replace(" ", ""), "...ollllo...", "..olollolo..", ".olo.ll.olo.", "..o..ll..o..", ".....oo.....",
], {"l": "#bff3ff"})
icon("biome_boiler", [
    ".....o......", "....olo.....", "....olo..o..", "...ollo.olo.", "..ollhlooloo", "..olhhllllo.",
    ".olhhhhhllo.", ".olhhhhhhlo.", ".ollhhhhllo.", "..ollllllo..", "...oooooo...", "............",
], {"l": "#a0469c", "h": "#f0a0e8"})
icon("biome_cargo", [
    "............", ".oooooooooo.", ".olmmmmmmlo.", ".omlmmmmlmo.", ".ommlmmlmmo.", ".ommmllmmmo.",
    ".ommmllmmmo.", ".ommlmmlmmo.", ".omlmmmmlmo.", ".olmmmmmmlo.", ".oooooooooo.", "............",
], {"l": "#b0c48c", "m": "#748e62"})
icon("biome_luxury", [
    ".....oo.....", "....ollo....", "...ollllo...", "..olhllhlo..", ".olhhllhhlo.", "oooooooooooo",
    ".olllllllo..", "..ollllllo..", "...olllo....", "....olo.....", ".....o......", "............",
], {"l": "#3c866a", "h": "#9ae0b6"})
icon("biome_engine", [
    "....oooo....", "...ollllo...", "..olhoohlo..", "..olo..olo..", "..olhoohlo..", "...ollllo...",
    "....olo.....", "..oollloo...", ".ollllllllo.", ".olhllllhlo.", ".oooooooooo.", "............",
], {"l": "#5c606b", "h": "#5fe1f0"})

icon("mod_calm", [
    "............", "......ooo...", ".....ollo...", "....ollo....", "...ollo.....", "..ollo......",
    "..olllo.....", "..ollllo....", "...olllo....", "....ooo.....", "............", "............",
], {"l": "#9ae0b6"})
icon("mod_armored", [
    "..oooooooo..", ".ollllllllo.", ".olhhhhhhlo.", ".olhllllhlo.", ".olhllllhlo.", ".olhllllhlo.",
    "..olhllhlo..", "..olhllhlo..", "...olhhlo...", "....ollo....", ".....oo.....", "............",
], {"l": "#6d7aa0", "h": "#c6cbd6"})
icon("mod_haste", [
    "............", "..oo....oo..", "..olo...olo.", "...olo...olo", "....olo...ol", ".....olo..ol",
    "....olo...ol", "...olo...olo", "..olo...olo.", "..oo....oo..", "............", "............",
], {"l": "#5fe1f0"})
icon("mod_crowded", [
    "............", "..oo....oo..", ".olho..olho.", ".olho..olho.", "..oo....oo..", ".ollo..ollo.",
    "ollllooollllo"[:12], "ollllooollll", ".oooo..oooo.", "............", "............", "............",
], {"l": "#a8a0e6", "h": "#ece8ff"})
icon("mod_darkness", [
    "....oooo....", "..oollllo...", ".olllloo....", ".olllo......", "olllo.......", "olllo.......",
    "olllo.......", ".olllo....o.", ".olllloooolo", "..olllllllo.", "...oooooo...", "............",
], {"l": "#675fb0"})
icon("mod_medic", [
    "............", "....oooo....", "....ollo....", "....ollo....", ".ooooll oooo.".replace(" ", "")[:12], ".olllllllo..",
    ".olllllllo..", ".oooollooo..", "....ollo....", "....ollo....", "....oooo....", "............",
], {"l": "#4fd08a"})
icon("mod_glass", [
    "......o.....", ".....olo....", "....ollho...", "...ollllo...", "..olllhllo..", "..olhllllo..",
    "...ollllo...", "....ollo....", ".....oo.....", "..o......o..", ".olo....olo.", "..o......o..",
], {"l": "#b9f2ff", "h": "#ffffff"})
icon("mod_storm", [
    "......ooo...", ".....ollo...", "....ollo....", "...ollo.....", "..olllloo...", "..ooolllo...",
    "....ollo....", "...ollo.....", "..ollo......", "..oo........", "............", "............",
], {"l": "#d062e8"})
icon("star", [
    "............", ".....oo.....", ".....oo.....", "....ollo....", "ooooollooooo", ".ollllllllo.",
    "..ollllllo..", "...ollllo...", "..olloollo..", "..oo....oo..", "............", "............",
], {"l": "#bff3ff"})
icon("star_empty", [
    "............", ".....oo.....", ".....oo.....", "....oddo....", "ooooodd ooooo".replace(" ", "")[:12], ".oddddddddo.",
    "..oddddddo..", "...oddddo...", "..oddoodd o.".replace(" ", "")[:12], "..oo....oo..", "............", "............",
], {"d": "#3a3f55"})

# ---------------- HUD ----------------
heart_big = [
    "....oooo....oooo....",
    "...ohhhho..ollllo...",
    "..ohhwwhhooolllllo..",
    ".ohhwwhhhhllllllllo.",
    ".ohhwhhhhhllllllllo.",
    "ohhhhhhhhhlllllllllo",
    "ohhhhhhhhlllllllllmo",
    "ohhhhhhhllllllllllmo",
    "olhhhhllllllllllllmo",
    ".olllllllllllllllmo.",
    ".olllllllllllllllmo.",
    "..olllllllllllllmo..",
    "...ollllllllllllmo..",
    "....olllllllllmo....",
    ".....ollllllllmo....",
    "......olllllmmo.....",
    ".......ollllmo......",
    "........ollmo.......",
    ".........oo.........",
]
for name, pal in (("hud_heart_big", {"h": "#ff8aa0", "w": "#ffe0e8", "l": "#e83b5a", "m": "#a0203c"}),
                  ("hud_heart_big_empty", {"h": "#3a2636", "w": "#4a3446", "l": "#2e1e2c", "m": "#241722"})):
    img = new(20, 19)
    for y, r in enumerate(heart_big):
        for x, ch in enumerate(r):
            if ch == ".":
                continue
            img.putpixel((x, y), O if ch == "o" else rgba(pal[ch]))
    img.save(os.path.join(OUT, name + ".png"))

# круглая рамка под сердце 34x34
img = new(34, 34)
c = 16.5
for y in range(34):
    for x in range(34):
        d = math.hypot(x - c, y - c)
        if d <= 16.8:
            img.putpixel((x, y), O)
        if d <= 15.6:
            img.putpixel((x, y), rgba("#8a6a4a") if d > 13.6 else rgba("#1b1f33"))
        if 13.6 < d <= 14.4:
            img.putpixel((x, y), rgba("#c49a6c"))
        if d <= 12.6:
            img.putpixel((x, y), rgba("#141726"))
for a in range(0, 360, 90):  # заклёпки
    x = round(c + math.cos(math.radians(a + 45)) * 14.6)
    y = round(c + math.sin(math.radians(a + 45)) * 14.6)
    px(img, x, y, rgba("#e8d0a8"))
img.save(os.path.join(OUT, "hud_heart_frame.png"))

# кристалл маны 10x14 и кристалл опыта (подбор) 6x8
icon_rows = [
    "....oo....", "...ollo...", "..ollhlo..", ".ollhhllo.", ".olhhllmo.", "ollhllllmo", "ollllllmmo",
    "olllllmmmo", ".olllmmmo.", ".ollmmmmo.", "..olmmmo..", "...ommo...", "....oo....", "..........",
]
img = new(10, 14)
pal = {"h": "#d8f7ff", "l": "#5fb3c9", "m": "#2f6f8f"}
for y, r in enumerate(icon_rows):
    for x, ch in enumerate(r):
        if ch != ".":
            img.putpixel((x, y), O if ch == "o" else rgba(pal[ch]))
img.save(os.path.join(OUT, "hud_mana.png"))

gem = ["..oo..", ".ohlo.", "ohhllo", "ohllmo", "ollmmo", ".olmo.", "..oo..", "......"]
img = new(6, 8)
pal = {"h": "#e8fff0", "l": "#4fd08a", "m": "#2a7a5a"}
for y, r in enumerate(gem):
    for x, ch in enumerate(r):
        if ch != ".":
            img.putpixel((x, y), O if ch == "o" else rgba(pal[ch]))
img.save(os.path.join(OUT, "xp_gem.png"))
print("ok")
