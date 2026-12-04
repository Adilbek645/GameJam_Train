"""
Пиксельные 9-slice спрайты меню: окно, кнопка (обычная / наведена / нажата), ползунок, галочка.
Края (border) для растяжения ставит редактор (MenuBuilder) — см. MenuBuilder.Borders.
Цвета те же, что у HUD (UIKit). Запуск: python make_menu_ui.py <Assets/Art/UI/Menu>
"""
import os
import sys
from PIL import Image

OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)

T = (0, 0, 0, 0)
O = (0x0a, 0x09, 0x12, 255)          # контур
BORDER = (0x8c, 0x6b, 0x47, 255)     # латунь
BORDER_L = (0xc4, 0x9a, 0x62, 255)
GOLD = (0xfa, 0xd6, 0x73, 255)
GOLD_D = (0xb8, 0x8a, 0x3c, 255)
FILL = (0x1c, 0x1a, 0x2b, 245)
FILL_L = (0x2b, 0x26, 0x40, 255)
FILL_LL = (0x3a, 0x33, 0x55, 255)
FILL_D = (0x14, 0x12, 0x1f, 255)
DIM = (0x52, 0x45, 0x5c, 255)
MANA = (0x52, 0xdb, 0xd1, 255)
MANA_L = (0xa8, 0xf4, 0xec, 255)
MANA_D = (0x1a, 0x48, 0x4c, 255)


def new(w, h, c=T):
    return Image.new("RGBA", (w, h), c)


def rect(img, x0, y0, x1, y1, c):
    for y in range(max(0, y0), min(img.height, y1 + 1)):
        for x in range(max(0, x0), min(img.width, x1 + 1)):
            img.putpixel((x, y), c)


def frame(img, x0, y0, x1, y1, c):
    rect(img, x0, y0, x1, y0, c)
    rect(img, x0, y1, x1, y1, c)
    rect(img, x0, y0, x0, y1, c)
    rect(img, x1, y0, x1, y1, c)


def cut_corners(img, inset=0):
    w, h = img.size
    for (x, y) in [(inset, inset), (w - 1 - inset, inset), (inset, h - 1 - inset), (w - 1 - inset, h - 1 - inset)]:
        img.putpixel((x, y), T)


def save(img, name):
    img.save(os.path.join(OUT, name + ".png"))


# ---------- окно: контур, латунная рамка с бликом, тёмная заливка ----------
def window(name, border, light, fill):
    w = h = 16
    img = new(w, h)
    rect(img, 0, 0, w - 1, h - 1, O)
    frame(img, 1, 1, w - 2, h - 2, border)
    rect(img, 2, 1, w - 3, 1, light)          # блик сверху
    rect(img, 2, 2, w - 3, h - 3, O)
    rect(img, 3, 3, w - 4, h - 4, fill)
    rect(img, 3, 3, w - 4, 3, FILL_L)          # внутренняя тень/свет
    cut_corners(img)
    for (x, y) in [(1, 1), (w - 2, 1), (1, h - 2), (w - 2, h - 2)]:
        img.putpixel((x, y), O)
    save(img, name)


window("ui_window", BORDER, BORDER_L, FILL)
window("ui_panel", DIM, (0x6a, 0x5c, 0x78, 255), FILL_D)


# ---------- кнопки: 16×14, низ — «толщина» кнопки ----------
def button(name, border, top, fill, pressed=False):
    w, h = 16, 14
    img = new(w, h)
    off = 1 if pressed else 0
    rect(img, 0, off, w - 1, h - 1, O)
    frame(img, 1, 1 + off, w - 2, h - 2, border)
    rect(img, 2, 2 + off, w - 3, h - 3 - (0 if pressed else 2), fill)
    rect(img, 2, 2 + off, w - 3, 2 + off, top)                # верхний блик
    if not pressed:
        rect(img, 2, h - 4, w - 3, h - 3, FILL_D)              # толщина
    cut_corners(img)
    if pressed:
        for x in range(w):
            img.putpixel((x, 0), T)
        img.putpixel((0, 1), T)
        img.putpixel((w - 1, 1), T)
    save(img, name)


button("ui_button", DIM, FILL_LL, FILL_L)
button("ui_button_hover", GOLD, (0x5a, 0x4c, 0x7a, 255), (0x45, 0x3c, 0x63, 255))
button("ui_button_pressed", GOLD_D, FILL_L, FILL_L, pressed=True)
button("ui_button_disabled", (0x33, 0x2d, 0x3b, 255), FILL_D, FILL_D)

# ---------- ползунок ----------
img = new(8, 6)
rect(img, 0, 0, 7, 5, O)
rect(img, 1, 1, 6, 4, FILL_D)
rect(img, 1, 4, 6, 4, (0x2b, 0x26, 0x40, 255))
cut_corners(img)
save(img, "ui_slider_track")

img = new(8, 6)
rect(img, 0, 0, 7, 5, O)
rect(img, 1, 1, 6, 4, MANA)
rect(img, 1, 1, 6, 1, MANA_L)
rect(img, 1, 4, 6, 4, MANA_D)
cut_corners(img)
save(img, "ui_slider_fill")

img = new(7, 10)
rect(img, 0, 0, 6, 9, O)
rect(img, 1, 1, 5, 8, (0xe8, 0xe2, 0xf4, 255))
rect(img, 1, 1, 5, 1, (0xff, 0xff, 0xff, 255))
rect(img, 1, 7, 5, 8, (0x9c, 0x94, 0xb4, 255))
rect(img, 3, 3, 3, 5, (0x9c, 0x94, 0xb4, 255))
cut_corners(img)
save(img, "ui_slider_knob")

# ---------- галочка ----------
img = new(10, 10)
rect(img, 0, 0, 9, 9, O)
rect(img, 1, 1, 8, 8, FILL_D)
rect(img, 1, 8, 8, 8, (0x2b, 0x26, 0x40, 255))
cut_corners(img)
save(img, "ui_toggle")

img = new(10, 10)
for (x, y) in [(2, 5), (3, 6), (4, 7), (5, 6), (6, 5), (7, 4), (7, 3), (8, 2)]:
    img.putpixel((x, y - 1), GOLD)
    img.putpixel((x, y), GOLD)
    img.putpixel((x, y + 1), GOLD_D)
save(img, "ui_check")

# ---------- клавиша (для окна управления) ----------
img = new(10, 11)
rect(img, 0, 0, 9, 10, O)
rect(img, 1, 1, 8, 7, (0xd8, 0xd2, 0xe6, 255))
rect(img, 1, 1, 8, 1, (0xff, 0xff, 0xff, 255))
rect(img, 1, 8, 8, 9, (0x7c, 0x74, 0x94, 255))
cut_corners(img)
save(img, "ui_key")

print("menu ui ->", OUT)
