"""Спрайты вражеских пуль (красный/жёлтый/оранжевый — зарезервированы только под них) и сердца HUD.
Запуск: python make_bullets_ui.py <папка_пуль> <папка_ui>"""
import os
import sys
from PIL import Image

bullets_dir, ui_dir = sys.argv[1], sys.argv[2]
os.makedirs(bullets_dir, exist_ok=True)
os.makedirs(ui_dir, exist_ok=True)


def disc(size, r_out, layers):
    """layers: [(радиус, цвет)] от внешнего к внутреннему."""
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    c = (size - 1) / 2
    for y in range(size):
        for x in range(size):
            d = ((x - c) ** 2 + (y - c) ** 2) ** 0.5
            for rad, col in layers:
                if d <= rad:
                    img.putpixel((x, y), col + (255,))
    return img


# Маленькая — красная
disc(7, 3.4, [(3.4, (0x5a, 0x08, 0x14)), (2.6, (0xff, 0x2e, 0x3a)), (1.1, (0xff, 0xf0, 0xf0))]) \
    .save(os.path.join(bullets_dir, "bullet_small.png"))
# Большая — жёлтая
disc(11, 5.4, [(5.4, (0x5c, 0x3c, 0x00)), (4.5, (0xff, 0xc4, 0x1f)), (3.2, (0xff, 0xe6, 0x6a)), (1.6, (0xff, 0xff, 0xf0))]) \
    .save(os.path.join(bullets_dir, "bullet_big.png"))
# Вытянутая — оранжевая, нарисована летящей вправо
long_rows = [
    "..ooooooo..",
    ".oOOOOOOOo.",
    "oOOyyyyyWWo",
    ".oOOOOOOOo.",
    "..ooooooo..",
]
pal = {"o": (0x5a, 0x1c, 0x00), "O": (0xff, 0x7a, 0x1a), "y": (0xff, 0xc0, 0x5a), "W": (0xff, 0xff, 0xf0)}
img = Image.new("RGBA", (11, 5), (0, 0, 0, 0))
for y, r in enumerate(long_rows):
    for x, ch in enumerate(r):
        if ch != ".":
            img.putpixel((x, y), pal[ch] + (255,))
img.save(os.path.join(bullets_dir, "bullet_long.png"))

# Сердца 9x8
heart = [
    ".oo...oo.",
    "oFFo.oFFo",
    "oFHFoFFFo",
    "oFFFFFFFo",
    ".oFFFFFo.",
    "..oFFFo..",
    "...oFo...",
    "....o....",
]
for name, fill, hi in (("heart_full", (0xe8, 0x3b, 0x5a), (0xff, 0xc8, 0xd4)),
                       ("heart_empty", (0x3a, 0x26, 0x36), (0x52, 0x3a, 0x4c))):
    img = Image.new("RGBA", (9, 8), (0, 0, 0, 0))
    for y, r in enumerate(heart):
        for x, ch in enumerate(r):
            if ch == "o":
                img.putpixel((x, y), (0x14, 0x10, 0x1c, 255))
            elif ch == "F":
                img.putpixel((x, y), fill + (255,))
            elif ch == "H":
                img.putpixel((x, y), hi + (255,))
    img.save(os.path.join(ui_dir, name + ".png"))
print("ok")
