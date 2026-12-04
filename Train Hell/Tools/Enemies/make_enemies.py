"""
Генератор спрайтов врагов 16x16 для Train Hell.

Теория цвета:
  * Тёплый край круга (0-60°: красный, оранжевый, ярко-жёлтый) зарезервирован под ВРАЖЕСКИЕ ПУЛИ —
    у врагов его нет совсем, поэтому пули всегда читаются поверх них.
  * Каждый вагон-биом владеет своим сектором круга:
      зимний  — циан/бирюза (~190°)     котельная — маджента/фиолет (~300°, «проклятое пламя»)
      грузовой — оливково-зелёный (~100°) люкс — изумруд (~155°) и лаванда (~255°)
  * Рампы с hue-shift: тени уходят в холодный синий/фиолетовый, света — в сторону циана/белого,
    но не в жёлтый. Насыщенность падает к краям рампы.
  * Ценностный контраст: пол и стены тёмные (V~20-35%), поэтому у врагов светлый верх (V 70-95%)
    и общий тёмный контур — силуэт читается на любом вагоне.
  * Маг — индиго; враги не берут индиго как основной тон, чтобы игрок не путал себя с врагами.

Запуск: python make_enemies.py <папка_вывода_спрайтов> <путь_листа.png> <путь_превью.png> <путь_палитры.gpl>
"""
import random
import sys
from PIL import Image, ImageDraw

OUTLINE = (0x14, 0x10, 0x1c)

PALETTES = {
    # d тень, m середина, l свет, h блик, e глаз, w блик глаза, a/b акцент
    "frost": dict(d=(0x1d, 0x3f, 0x66), m=(0x2f, 0x7d, 0xa6), l=(0x74, 0xc6, 0xdc), h=(0xd8, 0xf7, 0xff),
                  e=(0x12, 0x22, 0x44), w=(0xff, 0xff, 0xff), a=(0x4c, 0xa8, 0xc8), b=(0xbf, 0xf3, 0xff)),
    "golem": dict(d=(0x24, 0x2a, 0x42), m=(0x3f, 0x4a, 0x6a), l=(0x6a, 0x7b, 0x9e), h=(0xa6, 0xb6, 0xd2),
                  e=(0x5f, 0xe1, 0xf0), w=(0xff, 0xff, 0xff), a=(0x39, 0x96, 0xbd), b=(0xb9, 0xf2, 0xff)),
    "imp":   dict(d=(0x3b, 0x14, 0x4a), m=(0x7a, 0x2a, 0x82), l=(0xbf, 0x4f, 0xbd), h=(0xf2, 0xa6, 0xe8),
                  e=(0xe8, 0xff, 0xf6), w=(0xff, 0xff, 0xff), a=(0xd0, 0x62, 0xe8), b=(0xf9, 0xd0, 0xff)),
    "stoker": dict(d=(0x26, 0x22, 0x2e), m=(0x45, 0x40, 0x52), l=(0x6d, 0x68, 0x80), h=(0x9d, 0x99, 0xb2),
                   e=(0xf0, 0x9c, 0xf0), w=(0xff, 0xff, 0xff), a=(0x9e, 0x3c, 0xa8), b=(0xe2, 0x8a, 0xec),
                   s=(0x50, 0x3a, 0x4a), t=(0x7d, 0x5e, 0x70)),
    "rat":   dict(d=(0x27, 0x33, 0x2b), m=(0x46, 0x5c, 0x44), l=(0x74, 0x8e, 0x62), h=(0xb0, 0xc4, 0x8c),
                  e=(0xd8, 0xff, 0xf0), w=(0xff, 0xff, 0xff), a=(0x9a, 0x7e, 0x9a), b=(0xc8, 0xaa, 0xc4)),
    "loader": dict(d=(0x1f, 0x36, 0x3c), m=(0x2f, 0x5e, 0x60), l=(0x4f, 0x92, 0x86), h=(0x93, 0xc9, 0xb0),
                   e=(0x9f, 0xff, 0xe6), w=(0xff, 0xff, 0xff), a=(0x5a, 0x4e, 0x46), b=(0x8a, 0x7a, 0x6a),
                   s=(0x3a, 0x3f, 0x52), t=(0x6c, 0x73, 0x8c)),
    "guard": dict(d=(0x17, 0x25, 0x33), m=(0x23, 0x4a, 0x46), l=(0x3c, 0x86, 0x6a), h=(0x9a, 0xe0, 0xb6),
                  e=(0x1a, 0x14, 0x24), w=(0xff, 0xff, 0xff), a=(0xb8, 0xc0, 0xd4), b=(0xe6, 0xea, 0xf4),
                  s=(0x8e, 0x86, 0xa6), t=(0xc6, 0xbe, 0xd6)),
    "ghost": dict(d=(0x38, 0x33, 0x6e), m=(0x67, 0x5f, 0xb0), l=(0xa8, 0xa0, 0xe6), h=(0xec, 0xe8, 0xff),
                  e=(0x2a, 0xf0, 0xc0), w=(0xe0, 0xff, 0xf6), a=(0x52, 0x4a, 0x96), b=(0xc4, 0xbc, 0xf4)),
}

# '.' прозрачный, 'o' контур, остальные ключи — из палитры. Все смотрят вправо.
ENEMIES = [
    ("snow_spirit", "frost", True, [
        "................",
        ".....o..o..o....",
        "....oho.oho.oho.",
        "....ohhhhhhhhho.",
        "...ohllllllllho.",
        "...ohlllllewlewo",
        "..ohmllllllllllo",
        ".ohhmmlllllllho.",
        "..oommmmllllmo..",
        "...odmmmmmllmo..",
        "...odmmmmmmmdo..",
        "...odo.odmmmdo..",
        "....o..odmdod...",
        ".......odo.oo...",
        "........o.......",
        "................",
    ]),
    ("ice_golem", "golem", False, [
        "....o.....o.....",
        "...obo...obo....",
        "..oboaoooaboo...",
        ".oaammmmmmlhho..",
        "oammmmmmmmllhho.",
        "odmmmmmmmmewlho.",
        "odmmmmmmmmlllhho",
        "odmdmmmmmmmlllho",
        "oddodmmmmmmmlhho",
        "obaoddmmmmmmllbo",
        "oboodddmmmmmmlao",
        ".o.oddddmmmmdo.o",
        "...oddooooddmo..",
    ], [["...oddo...odmo..", "...oddo...oddo..", "...oooo...oooo.."],
        ["..oddo.....odmo.", "..oddo.....oddo.", "..oooo.....oooo."]]),
    ("fire_imp", "imp", False, [
        "......o...o.....",
        ".....obo.obo....",
        "....obaooabo....",
        "...oaaaaaaabo...",
        "...ohhllllllho..",
        "..ohllllewlewo..",
        "..ohlllllllllo..",
        "...omllooollo...",
        "..oommllllllmo..",
        ".ohommmllllmoho.",
        ".oo.odmmmmmdo.o.",
        "....odmmmmmdo...",
        ".....odddddo....",
    ], [[".....odo.odo....", "....odo...odo...", "....oo.....oo..."],
        ["......odoodo....", ".....odo.odo....", ".....oo...oo...."]]),
    ("stoker", "stoker", False, [
        "....oooooo......",
        "...odmmmmmo.....",
        "..odmmmmmmmoo...",
        "..oooooooooo....",
        "...osttttteo....",
        "...ottttttwo....",
        "...ostttttto..o.",
        "..oommmmmmmo.obo",
        ".ommlllllmmoobao",
        ".omlllallllmoao.",
        ".omlllallllmoo..",
        ".oomlllllllmo...",
        "...odmmmmmmo....",
    ], [["...oddo.oddo....", "...oddo.oddo....", "...oooo.oooo...."],
        ["..oddo...oddo...", "..oddo...oddo...", "..oooo...oooo..."]]),
    ("rat", "rat", False, [
        "................",
        "................",
        "................",
        "................",
        "...........oo...",
        "..........olbo..",
        "......ooooollo..",
        "....oollllllewo.",
        "...ollhhlllllllo",
        "..olmmllllllloao",
        "ooommmmmmmmmlo..",
        "o..odmmmmmmmmo..",
        "....odddddddo...",
    ], [["....oo.o.oo.o...", "...o...o...o....", "................"],
        [".....oo.o.oo....", "....o...o...o...", "................"]]),
    ("loader", "loader", False, [
        ".....oooooo.....",
        "....ottttttto...",
        "....oaaaaaao....",
        "....osseewso....",
        "....osssssso....",
        "...oolllllloo...",
        "..ohllllllllhoo.",
        ".ohlmlllllllmlho",
        ".oblommmmmmmolbo",
        ".obboommmmmmoobo",
        ".oaao.ommmmo.oo.",
        "..oo..ommmmo....",
        "......odddddo...",
    ], [["....oddo.oddo...", "....oaao.oaao...", "....oooo.oooo..."],
        ["...oddo...oddo..", "...oaao...oaao..", "...oooo...oooo.."]]),
    ("guard", "guard", False, [
        "....ooooooo.....",
        "...odddddddo....",
        "..oooohhooooo...",
        "....otttttto....",
        "....otttewto....",
        "....ostttsto....",
        "...oolllllloo...",
        "..ohlhhllllllo..",
        "..olmllllllmo...",
        "..olmllooaaaaaao",
        "..otomllloboooo.",
        "...o.ommmmo.....",
        ".....odddddo....",
    ], [["....oddo.oddo...", "....oddo.oddo...", "....oooo.oooo..."],
        ["...oddo...oddo..", "...oddo...oddo..", "...oooo...oooo.."]]),
    ("ghost", "ghost", True, [
        "................",
        "......ooooo.....",
        ".....ohhhhho....",
        "....ohhllllho...",
        "...ohllllllllo..",
        "...ohllllewlewo.",
        "...ollllllllllo.",
        "..ohllllllllllo.",
        "..ohlllllllllmo.",
        "..olmlllllllmmo.",
        "..ommmllllmmmdo.",
        "..ommmmmmmmmddo.",
        "..odmmmmmmmddo..",
        "..odo.odmo.odo..",
        "...o...oo...o...",
        "................",
    ]),
]

GHOST_ALPHA = 215  # призрак полупрозрачный


def parse(rows):
    rows = [r.ljust(16, ".") for r in rows]
    for r in rows:
        assert len(r) == 16, r
    return rows


def build_base(rows, legs):
    body = parse(rows)
    if legs is None:
        return [parse(body)] * 2
    frames = []
    for leg in legs:
        full = body + leg
        full = (["." * 16] * (16 - len(full))) + full
        frames.append(parse(full))
    return frames


def to_img(rows, pal, alpha=255, dy=0, dx=0, override=None):
    img = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
    for y, r in enumerate(rows):
        for x, ch in enumerate(r):
            if ch == ".":
                continue
            yy, xx = y + dy, x + dx
            if not (0 <= yy < 16 and 0 <= xx < 16):
                continue
            col = OUTLINE if ch == "o" else pal[ch]
            if override and ch != "o":
                col = override(ch, col)
            img.putpixel((xx, yy), col + (alpha,))
    return img


def squash(img, factor):
    """Сплющивает спрайт по вертикали к низу кадра."""
    h = max(1, int(16 * factor))
    small = img.resize((16, h), Image.NEAREST)
    out = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
    out.paste(small, (0, 16 - h))
    return out



def make_frames(name, pal_key, flyer, rows, legs=None):
    pal = PALETTES[pal_key]
    alpha = GHOST_ALPHA if name == "ghost" else 255
    bases = build_base(rows, legs)
    rnd = random.Random(name)
    frames = []

    # --- Ходьба / парение: 4 кадра ---
    if flyer:
        for dy in (0, -1, -1, 0):
            frames.append(to_img(bases[0], pal, alpha, dy=dy))
    else:
        frames.append(to_img(bases[0], pal, alpha))
        frames.append(to_img(bases[0], pal, alpha, dy=-1))
        frames.append(to_img(bases[1], pal, alpha))
        frames.append(to_img(bases[1], pal, alpha, dy=-1))

    # --- Атака: замах (присел, глаза горят) + выпад (вытянулся, вспышка акцентом) ---
    glow = lambda ch, c: pal["b"] if ch in "ew" else c
    windup = to_img(bases[0], pal, alpha, dy=1, override=glow)
    wide = windup.resize((17, 16), Image.NEAREST).crop((0, 0, 16, 16))
    frames.append(wide)
    strike = to_img(bases[0], pal, alpha, dx=1, override=glow)
    d = ImageDraw.Draw(strike)
    for (x, y) in ((15, 7), (14, 6), (15, 9), (14, 10), (13, 8)):
        d.point((x, y), pal["b"] + (255,))
    frames.append(strike)

    # --- Смерть: белая вспышка, сплющивание, распад на пиксели, искры ---
    base = to_img(bases[0], pal, alpha)
    white = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
    for y in range(16):
        for x in range(16):
            if base.getpixel((x, y))[3]:
                white.putpixel((x, y), pal["h"] + (255,))
    frames.append(white)
    frames.append(squash(base, 0.6))
    for keep, spread in ((0.45, 2), (0.12, 4)):
        f = Image.new("RGBA", (16, 16), (0, 0, 0, 0))
        src = squash(base, 0.6)
        for y in range(16):
            for x in range(16):
                p = src.getpixel((x, y))
                if p[3] and rnd.random() < keep:
                    nx = min(15, max(0, x + rnd.randint(-spread, spread)))
                    ny = min(15, max(0, y + rnd.randint(-spread, 1)))
                    c = pal[rnd.choice("lhb")] if spread > 2 else p[:3]
                    f.putpixel((nx, ny), c + (p[3],))
        frames.append(f)
    return frames


FRAME_NAMES = ["walk0", "walk1", "walk2", "walk3", "attack0", "attack1", "death0", "death1", "death2", "death3"]


def main():
    out_dir, sheet_path, preview_path, gpl_path = sys.argv[1:5]
    import os
    cols = len(FRAME_NAMES)
    sheet = Image.new("RGBA", (cols * 16, len(ENEMIES) * 16), (0, 0, 0, 0))
    for row, spec in enumerate(ENEMIES):
        name, pal_key, flyer, rows = spec[:4]
        legs = spec[4] if len(spec) > 4 else None
        frames = make_frames(name, pal_key, flyer, rows, legs)
        os.makedirs(os.path.join(out_dir, name), exist_ok=True)
        for i, (f, fname) in enumerate(zip(frames, FRAME_NAMES)):
            f.save(os.path.join(out_dir, name, f"{name}_{fname}.png"))
            sheet.alpha_composite(f, (i * 16, row * 16))
    sheet.save(sheet_path)

    # Превью: на цвете пола вагона, x5, с подписями и примерами пуль
    S = 5
    pad_l = 90
    bg = Image.new("RGBA", (pad_l + cols * 16 * S + 20, len(ENEMIES) * 16 * S + 60), (0x3a, 0x30, 0x2c, 255))
    big = sheet.resize((sheet.width * S, sheet.height * S), Image.NEAREST)
    bg.alpha_composite(big, (pad_l, 10))
    d = ImageDraw.Draw(bg)
    for row, spec in enumerate(ENEMIES):
        d.text((6, 10 + row * 16 * S + 34), spec[0], fill=(230, 230, 230, 255))
    y = bg.height - 40
    d.text((6, y + 8), "enemy bullets", fill=(230, 230, 230, 255))
    for i, c in enumerate([(0xff, 0x2e, 0x3a), (0xff, 0xd2, 0x3f), (0xff, 0x8a, 0x1f)]):
        cx = pad_l + 20 + i * 40
        d.ellipse((cx - 10, y, cx + 10, y + 20), fill=c + (255,), outline=(255, 255, 255, 255))
    bg.save(preview_path)

    # Палитра для Aseprite (.gpl)
    seen = [OUTLINE]
    for pal in PALETTES.values():
        for c in pal.values():
            if c not in seen:
                seen.append(c)
    with open(gpl_path, "w", encoding="utf-8") as fh:
        fh.write("GIMP Palette\nName: Train Hell Enemies\nColumns: 8\n#\n")
        for c in seen:
            fh.write(f"{c[0]:3d} {c[1]:3d} {c[2]:3d}\n")
    print("ok", sheet.size, len(seen), "colors")


if __name__ == "__main__":
    main()
