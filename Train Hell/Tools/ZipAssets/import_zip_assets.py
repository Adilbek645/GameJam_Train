"""
Нарезает нужные кадры из набора train-assets-16px (распакованного) в отдельные PNG проекта:
  * новые враги: ледяной клещ (ice_mite) и машинист-босс (conductor);
  * снаряды и эффекты магии: огонь, лёд, ветер, молния, пар, искры, дым;
  * иконки заклинаний для HUD;
  * кольцо магического барьера (рисуется кодом).

Запуск: python import_zip_assets.py <папка_распакованного_архива> <папка_проекта_Train_Hell>
"""
import json
import os
import sys
from PIL import Image, ImageDraw

src, project = sys.argv[1], sys.argv[2]
atlas = json.load(open(os.path.join(src, "atlas.json"), encoding="utf-8"))["atlases"]

ENEMIES = os.path.join(project, "Assets", "Chaarcters", "Enemies", "Sprites")
FX = os.path.join(project, "Assets", "Art", "FX")
UI = os.path.join(project, "Assets", "Art", "UI")


def frames(sheet, clip):
    img = Image.open(os.path.join(src, sheet)).convert("RGBA")
    return [img.crop((x, y, x + w, y + h)) for x, y, w, h in atlas[sheet]["clips"][clip]["frames"]]


def save(images, folder, prefix):
    os.makedirs(folder, exist_ok=True)
    for i, im in enumerate(images):
        im.save(os.path.join(folder, f"{prefix}{i}.png"))


def silhouette(im):
    """Белый силуэт — проект использует deathFrames[0] как вспышку при попадании."""
    out = Image.new("RGBA", im.size)
    px, po = im.load(), out.load()
    for y in range(im.height):
        for x in range(im.width):
            if px[x, y][3] > 0:
                po[x, y] = (255, 255, 255, 255)
    return out


# ---------- ледяной клещ ----------
d = os.path.join(ENEMIES, "ice_mite")
move = frames("actors/ice_mite.png", "move")
death = frames("actors/ice_mite.png", "death")
save(move, d, "ice_mite_walk")
save(frames("actors/ice_mite.png", "attack"), d, "ice_mite_attack")
save([silhouette(move[0])] + death[1:], d, "ice_mite_death")

# ---------- машинист (босс) ----------
d = os.path.join(ENEMIES, "conductor")
idle = frames("actors/conductor.png", "idle")
save(idle, d, "conductor_walk")
for clip, name in [("attack_steam", "steam"), ("attack_signal", "signal"),
                   ("attack_charge", "charge"), ("phase_two", "phase")]:
    save(frames("actors/conductor.png", clip), d, f"conductor_{name}")
puff = frames("fx/spells_and_particles.png", "death_puff")
save([silhouette(idle[0])] + puff[1:], d, "conductor_death")

# ---------- эффекты ----------
for clip in ["fireball", "fire_impact", "ice_shard", "ice_impact", "wind_wave",
             "lightning", "hit_sparks", "steam", "smoke", "death_puff"]:
    save(frames("fx/spells_and_particles.png", clip), FX, f"{clip}_")

# ---------- иконки заклинаний ----------
os.makedirs(UI, exist_ok=True)
for clip, name in [("fireball", "fire"), ("ice_shard", "ice"), ("wind_wave", "wind"), ("lightning", "lightning")]:
    frames("ui/icons.png", clip)[0].save(os.path.join(UI, f"icon_{name}.png"))

# ---------- кольцо барьера 32x32 ----------
ring = Image.new("RGBA", (32, 32))
dr = ImageDraw.Draw(ring)
dr.ellipse((1, 1, 30, 30), outline=(0xd8, 0xf7, 0xff, 255), width=2)
dr.ellipse((4, 4, 27, 27), outline=(0x74, 0xc6, 0xdc, 160), width=1)
ring.save(os.path.join(FX, "barrier.png"))
print("готово")

# ---------- тайлы и предметы новых вагонов ----------
TILES = os.path.join(project, "Assets", "Art", "Tilesets", "Tiles")
PROPS = os.path.join(project, "Assets", "Art", "Props")
for biome in ["boiler", "cargo", "luxury", "engine"]:
    sheet = f"tiles/{biome}.png"
    folder = os.path.join(TILES, biome)
    os.makedirs(folder, exist_ok=True)
    for clip in atlas[sheet]["clips"]:
        frames(sheet, clip)[0].save(os.path.join(folder, f"{clip}.png"))
for group in ["boiler", "cargo", "luxury", "engine", "common"]:
    sheet = f"props/{group}.png"
    folder = os.path.join(PROPS, group)
    os.makedirs(folder, exist_ok=True)
    for clip in atlas[sheet]["clips"]:
        frames(sheet, clip)[0].save(os.path.join(folder, f"{clip}.png"))
print("вагоны готовы")

# ---------- двери из двух клеток (верх/низ, закрыта/открыта) для вагонов из набора ----------
for biome in ["boiler", "cargo", "luxury", "engine"]:
    sheet = f"tiles/{biome}_doors.png"
    if sheet not in atlas:
        continue
    folder = os.path.join(project, "Assets", "Art", "Tilesets", "Tiles", biome)
    # Дверь в наборе — только створка с прозрачными краями: кладём её поверх торцевой стены,
    # иначе по бокам двери в тайлмапе была бы дыра (у клетки один тайл).
    wall = frames(f"tiles/{biome}.png", "end_wall")[0]
    for clip in atlas[sheet]["clips"]:  # left_top_closed, right_bottom_open, ...
        tile = wall.copy()
        tile.alpha_composite(frames(sheet, clip)[0])
        tile.save(os.path.join(folder, f"door_{clip}.png"))

# ---------- вид из окон: цветной параллакс 320×48 (дальний и ближний слой) ----------
ENV = os.path.join(project, "Assets", "Art", "Env")
for name in ["snow_forest", "steppe", "night"]:
    for layer in ["far", "near"]:
        path = os.path.join(src, "parallax", f"{name}_{layer}.png")
        if os.path.exists(path):
            Image.open(path).convert("RGBA").save(os.path.join(ENV, f"view_{name}_{layer}.png"))
print("двери и параллакс готовы")
