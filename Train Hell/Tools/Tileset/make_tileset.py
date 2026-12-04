import random, sys
from PIL import Image, ImageDraw

OUT = sys.argv[1]
T = 16
COLS, ROWS = 8, 6

# --- palette (16 colours, winter wagon) ---
P = dict(
    out=(0x1c, 0x1a, 0x20), wd=(0x3a, 0x30, 0x2c), wm=(0x55, 0x45, 0x3a), wl=(0x74, 0x5e, 0x4b),
    md=(0x3b, 0x3d, 0x45), mm=(0x5c, 0x60, 0x6b), ml=(0x8e, 0x93, 0x9e),
    fr=(0x8f, 0xc3, 0xdb), fb=(0xdc, 0xf3, 0xfb), gl=(0x1f, 0x2d, 0x4a), gs=(0x34, 0x4f, 0x78),
    pd=(0x4b, 0x2a, 0x2c), pm=(0x6e, 0x3a, 0x36), red=(0xc0, 0x3c, 0x3c), brass=(0xd6, 0xa8, 0x4a),
    lamp=(0xff, 0xe2, 0x8a),
)
C = {k: v + (255,) for k, v in P.items()}

img = Image.new("RGBA", (COLS * T, ROWS * T), (0, 0, 0, 0))
d = ImageDraw.Draw(img)


def org(cx, cy):
    return cx * T, cy * T


def px(cx, cy, x, y, c):
    ox, oy = org(cx, cy)
    if 0 <= x < T and 0 <= y < T:
        d.point((ox + x, oy + y), C[c])


def rect(cx, cy, x0, y0, x1, y1, c):  # inclusive
    ox, oy = org(cx, cy)
    d.rectangle((ox + x0, oy + y0, ox + x1, oy + y1), C[c])


# ---------------- floors (row 0) ----------------
def planks(cx, cy, seed, frost=0.0):
    r = random.Random(seed)
    for i in range(4):
        y0 = i * 4
        rect(cx, cy, 0, y0, 15, y0, "out")
        rect(cx, cy, 0, y0 + 1, 15, y0 + 1, "wl")
        rect(cx, cy, 0, y0 + 2, 15, y0 + 3, "wm")
        j = (i * 7 + seed * 3) % 16
        px(cx, cy, j, y0 + 1, "out"); px(cx, cy, j, y0 + 2, "out"); px(cx, cy, j, y0 + 3, "out")
        for _ in range(3):
            px(cx, cy, r.randrange(16), y0 + r.choice((2, 3)), "wd")
        if r.random() < 0.5:
            px(cx, cy, (j + 2) % 16, y0 + 2, "ml")  # nail
    for _ in range(int(frost * 60)):
        x, y = r.randrange(16), r.randrange(16)
        px(cx, cy, x, y, r.choice(("fr", "fr", "fb")))


planks(0, 0, 1)
planks(1, 0, 2)
planks(2, 0, 3, frost=0.45)


def ice(cx, cy, cracked):
    rect(cx, cy, 0, 0, 15, 15, "fr")
    for k in range(-16, 16, 7):
        for t in range(16):
            x, y = t, t + k
            if 0 <= y < 16 and (t % 5) < 3:
                px(cx, cy, x, y, "fb")
    if cracked:
        path = [(2, 3), (4, 5), (5, 8), (8, 9), (10, 12), (13, 13), (8, 9), (9, 6), (12, 4)]
        for a, b in zip(path, path[1:]):
            x0, y0 = a; x1, y1 = b
            n = max(abs(x1 - x0), abs(y1 - y0))
            for s in range(n + 1):
                px(cx, cy, x0 + (x1 - x0) * s // n, y0 + (y1 - y0) * s // n, "gs")


ice(3, 0, False)
ice(4, 0, True)

# metal grate
rect(5, 0, 0, 0, 15, 15, "md")
for y in range(1, 16, 4):
    rect(5, 0, 0, y, 15, y + 1, "out")
for x in range(0, 16, 4):
    rect(5, 0, x, 0, x, 15, "mm")
# gangway tread plate
rect(6, 0, 0, 0, 15, 15, "mm")
for y in range(0, 16, 4):
    for x in range(0, 16, 4):
        o = 2 if (y // 4) % 2 else 0
        px(6, 0, (x + o) % 16, y + 1, "ml"); px(6, 0, (x + o + 1) % 16, y + 2, "md")
# snow drift on planks
planks(7, 0, 4)
r = random.Random(9)
for x in range(16):
    h = 5 + int(3 * abs(((x * 37) % 11) - 5) / 5)
    for y in range(16 - h, 16):
        px(7, 0, x, y, "fb" if y > 16 - h else "fr")

# ---------------- upper wall face (row 1) ----------------
def wall_upper(cx, cy):
    rect(cx, cy, 0, 0, 15, 15, "pm")
    rect(cx, cy, 0, 0, 15, 1, "out")      # ceiling edge
    rect(cx, cy, 0, 2, 15, 2, "pd")
    for x in (0, 8):
        rect(cx, cy, x, 3, x, 15, "pd")
    for x in (1, 9):
        rect(cx, cy, x, 3, x, 15, (0x8a, 0x4a, 0x42) and "pm")


def window(cx, cy, frosty):
    wall_upper(cx, cy)
    rect(cx, cy, 2, 3, 13, 14, "out")
    rect(cx, cy, 3, 4, 12, 13, "mm")
    rect(cx, cy, 4, 5, 11, 12, "gl")
    rect(cx, cy, 4, 9, 11, 12, "gs")       # snowy horizon outside
    rect(cx, cy, 4, 11, 11, 12, "fr")
    for (x, y) in ((5, 6), (9, 5), (7, 7), (10, 8)):
        px(cx, cy, x, y, "fb")
    px(cx, cy, 5, 5, "ml"); px(cx, cy, 6, 5, "ml")  # glare
    if frosty:
        for (x, y) in ((4, 5), (5, 5), (4, 6), (11, 5), (10, 5), (11, 6), (4, 12), (5, 12), (11, 12), (10, 12), (11, 11)):
            px(cx, cy, x, y, "fb")


wall_upper(0, 1)
window(1, 1, False)
window(2, 1, True)
# lamp sconce
wall_upper(3, 1)
rect(3, 1, 6, 6, 9, 6, "brass"); rect(3, 1, 6, 7, 9, 9, "lamp"); rect(3, 1, 7, 10, 8, 10, "brass")
px(3, 1, 5, 7, "lamp"); px(3, 1, 10, 7, "lamp")
# icicles hanging from ceiling edge
wall_upper(4, 1)
for x, L in ((1, 5), (3, 3), (6, 7), (9, 4), (12, 6), (14, 3)):
    for y in range(2, 2 + L):
        px(4, 1, x, y, "fb" if y < 2 + L - 1 else "fr")
        if y < 2 + L - 2:
            px(4, 1, x + 1, y, "fr")
# luggage rack
wall_upper(5, 1)
rect(5, 1, 0, 5, 15, 5, "ml"); rect(5, 1, 0, 8, 15, 8, "mm")
for x in (2, 13):
    rect(5, 1, x, 5, x, 9, "mm")
rect(5, 1, 4, 2, 10, 4, "wm"); rect(5, 1, 4, 2, 10, 2, "wl"); px(5, 1, 7, 3, "brass")
# corners (upper) – left & right end walls meet the face
for cx, side in ((6, 0), (7, 1)):
    wall_upper(cx, 1)
    x0 = 0 if side == 0 else 10
    rect(cx, 1, x0, 0, x0 + 5, 15, "md")
    rect(cx, 1, x0 + (4 if side == 0 else 0), 0, x0 + (5 if side == 0 else 1), 15, "out")
    rect(cx, 1, x0 + (1 if side == 0 else 2), 0, x0 + (2 if side == 0 else 3), 15, "mm")

# ---------------- lower wall face (row 2) ----------------
def wall_lower(cx, cy):
    rect(cx, cy, 0, 0, 15, 15, "pd")
    rect(cx, cy, 0, 0, 15, 1, "wl")        # chair rail
    rect(cx, cy, 0, 2, 15, 2, "out")
    for x in (1, 9):
        rect(cx, cy, x, 4, x + 5, 11, "pm")
        rect(cx, cy, x, 4, x + 5, 4, "out")
    rect(cx, cy, 0, 13, 15, 14, "wd")      # baseboard
    rect(cx, cy, 0, 15, 15, 15, "out")


wall_lower(0, 2)
# radiator
wall_lower(1, 2)
rect(1, 2, 2, 5, 13, 13, "mm")
for x in range(3, 13, 2):
    rect(1, 2, x, 5, x, 13, "md")
rect(1, 2, 2, 5, 13, 5, "ml")
# stop-crane (emergency brake handle)
wall_lower(2, 2)
rect(2, 2, 5, 3, 10, 12, "out"); rect(2, 2, 6, 4, 9, 11, "red")
rect(2, 2, 7, 5, 8, 9, "fb"); rect(2, 2, 7, 10, 8, 10, "brass")
px(2, 2, 6, 4, "fb")
# light switch
wall_lower(3, 2)
rect(3, 2, 6, 5, 9, 10, "ml"); rect(3, 2, 7, 6, 8, 9, "md"); rect(3, 2, 7, 6, 8, 7, "brass")
# speed lever
wall_lower(4, 2)
rect(4, 2, 3, 9, 12, 12, "md"); rect(4, 2, 3, 9, 12, 9, "ml")
for i in range(5):
    px(4, 2, 7 + i, 8 - i, "ml")
rect(4, 2, 11, 2, 13, 4, "red")
px(4, 2, 4, 10, "red"); px(4, 2, 7, 10, "brass"); px(4, 2, 10, 10, "fr")
# vent grille
wall_lower(5, 2)
rect(5, 2, 4, 5, 11, 10, "out")
for y in (6, 8, 10):
    rect(5, 2, 5, y, 10, y, "mm")
# corners (lower)
for cx, side in ((6, 0), (7, 1)):
    wall_lower(cx, 2)
    x0 = 0 if side == 0 else 10
    rect(cx, 2, x0, 0, x0 + 5, 15, "md")
    rect(cx, 2, x0 + (4 if side == 0 else 0), 0, x0 + (5 if side == 0 else 1), 15, "out")
    rect(cx, 2, x0 + (1 if side == 0 else 2), 0, x0 + (2 if side == 0 else 3), 15, "mm")

# ---------------- end walls, doors, near wall (row 3) ----------------
def end_wall(cx, cy, side):
    x0 = 0 if side == 0 else 10
    rect(cx, cy, x0, 0, x0 + 5, 15, "md")
    rect(cx, cy, x0 + (4 if side == 0 else 0), 0, x0 + (5 if side == 0 else 1), 15, "out")
    rect(cx, cy, x0 + (1 if side == 0 else 2), 0, x0 + (2 if side == 0 else 3), 15, "mm")
    for y in (3, 11):
        px(cx, cy, x0 + (1 if side == 0 else 3), y, "ml")


end_wall(0, 3, 0)
end_wall(1, 3, 1)


def door(cx, cy, side, top):
    x0 = 0 if side == 0 else 10
    rect(cx, cy, x0, 0, x0 + 5, 15, "out")
    rect(cx, cy, x0 + 1, 0, x0 + 4, 15, "mm")
    rect(cx, cy, x0 + 2, 0, x0 + 3, 15, "ml")
    if top:
        rect(cx, cy, x0, 0, x0 + 5, 1, "out")
        rect(cx, cy, x0 + 1, 5, x0 + 4, 9, "gs"); rect(cx, cy, x0 + 1, 5, x0 + 4, 5, "fb")
    else:
        rect(cx, cy, x0, 14, x0 + 5, 15, "out")
        rect(cx, cy, x0 + 1, 2, x0 + 4, 3, "brass")


door(2, 3, 0, True); door(3, 3, 0, False)
door(4, 3, 1, True); door(5, 3, 1, False)
# near (bottom) wall: top of wall seen from above + face edge
rect(6, 3, 0, 0, 15, 15, "md")
rect(6, 3, 0, 0, 15, 0, "out"); rect(6, 3, 0, 1, 15, 2, "ml"); rect(6, 3, 0, 3, 15, 3, "mm")
rect(6, 3, 0, 9, 15, 9, "out")
for x in range(2, 16, 6):
    px(6, 3, x, 6, "ml")
# bottom corner pieces: left and right
for cx, side in ((7, 0),):
    pass
rect(7, 3, 0, 0, 15, 15, "md")
rect(7, 3, 0, 0, 15, 0, "out"); rect(7, 3, 0, 1, 15, 2, "ml")
rect(7, 3, 0, 0, 1, 15, "out")
rect(7, 3, 0, 9, 15, 9, "out")

# ---------------- props (rows 4-5) ----------------
def shadow(cx, cy, x0, x1, y):
    ox, oy = org(cx, cy)
    for x in range(x0, x1 + 1):
        img.putpixel((ox + x, oy + y), (0, 0, 0, 90))


def crate(cx, cy, broken):
    shadow(cx, cy, 2, 14, 15)
    rect(cx, cy, 1, 2, 14, 14, "out")
    rect(cx, cy, 2, 3, 13, 13, "wm")
    rect(cx, cy, 2, 3, 13, 4, "wl")
    rect(cx, cy, 2, 8, 13, 8, "wd")
    for i in range(10):
        px(cx, cy, 3 + i, 12 - i, "wd")
    if broken:
        rect(cx, cy, 5, 2, 10, 6, (0, 0, 0) and "out")
        for (x, y) in ((4, 3), (11, 4), (6, 7), (9, 6)):
            px(cx, cy, x, y, "wl")
        rect(cx, cy, 5, 2, 9, 5, "wd")


crate(0, 4, False)
crate(1, 4, True)
# barrel (seen from 3/4 top)
shadow(2, 4, 3, 13, 15)
rect(2, 4, 3, 2, 12, 14, "out"); rect(2, 4, 4, 3, 11, 13, "wm")
rect(2, 4, 4, 3, 11, 5, "wl"); rect(2, 4, 5, 3, 10, 4, "wd")
for y in (7, 11):
    rect(2, 4, 4, y, 11, y, "mm")
px(2, 4, 4, 7, "ml")
# suitcase
shadow(3, 4, 2, 14, 15)
rect(3, 4, 6, 4, 9, 6, "out"); rect(3, 4, 7, 5, 8, 6, (0, 0, 0) and "md")
rect(3, 4, 2, 6, 13, 14, "out"); rect(3, 4, 3, 7, 12, 13, "pm"); rect(3, 4, 3, 7, 12, 7, "red")
rect(3, 4, 3, 10, 12, 10, "brass")
# seat / bench
shadow(4, 4, 1, 14, 15)
rect(4, 4, 1, 1, 14, 14, "out"); rect(4, 4, 2, 2, 13, 5, "pd"); rect(4, 4, 2, 6, 13, 13, "pm")
rect(4, 4, 2, 6, 13, 6, "red")
for x in (5, 10):
    rect(4, 4, x, 7, x, 12, "pd")
# icicle (intact, hanging object / projectile)
for y in range(1, 14):
    w = max(0, (14 - y) // 4)
    rect(5, 4, 8 - w, y, 8 + w, y, "fr")
    px(5, 4, 8 - w, y, "fb")
rect(5, 4, 5, 1, 11, 1, "fb")
# icicle broken (shards on floor)
for (x, y, c) in ((3, 10, "fb"), (4, 11, "fr"), (8, 12, "fb"), (9, 12, "fr"), (12, 9, "fb"), (12, 10, "fr"),
                  (6, 8, "fr"), (10, 6, "fb"), (5, 13, "fr"), (11, 13, "fb")):
    px(6, 4, x, y, c)
shadow(6, 4, 3, 13, 14)
# frost puddle / small ice decal
rect(7, 4, 3, 5, 12, 11, "fr"); rect(7, 4, 4, 4, 11, 12, "fr"); rect(7, 4, 5, 6, 8, 7, "fb")

# row 5: stop-crane floor lever, coal/box small, lamp floor light pool (decals)
# small box
shadow(0, 5, 4, 12, 15)
rect(0, 5, 4, 7, 12, 14, "out"); rect(0, 5, 5, 8, 11, 13, "wl"); rect(0, 5, 5, 8, 11, 9, (0, 0, 0) and "wm")
# bag
shadow(1, 5, 3, 13, 15)
rect(1, 5, 3, 6, 13, 14, "out"); rect(1, 5, 4, 7, 12, 13, "md"); rect(1, 5, 4, 7, 12, 8, "mm")
rect(1, 5, 7, 4, 9, 6, "out")
# table
shadow(2, 5, 1, 14, 15)
rect(2, 5, 1, 3, 14, 11, "out"); rect(2, 5, 2, 4, 13, 10, "wl"); rect(2, 5, 2, 9, 13, 10, "wm")
rect(2, 5, 2, 12, 3, 14, "out"); rect(2, 5, 12, 12, 13, 14, "out")
rect(2, 5, 6, 5, 8, 7, "fb")  # cup
# light pool decal (semi-transparent)
ox, oy = org(3, 5)
for y in range(16):
    for x in range(16):
        if (x - 7.5) ** 2 / 64 + (y - 7.5) ** 2 / 30 < 1:
            img.putpixel((ox + x, oy + y), (0xff, 0xe2, 0x8a, 60))
# floor shadow decal (lights off)
ox, oy = org(4, 5)
for y in range(16):
    for x in range(16):
        img.putpixel((ox + x, oy + y), (0x0a, 0x0a, 0x18, 140))

img.save(OUT)
print("saved", OUT, img.size)
