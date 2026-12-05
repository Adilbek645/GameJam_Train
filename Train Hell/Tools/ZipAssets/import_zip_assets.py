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

# ---------- остальные враги из набора (porter в проекте — loader) ----------
for name, actor in [("rat", "rat"), ("loader", "porter"), ("guard", "guard"), ("ghost", "ghost"),
                    ("fire_imp", "fire_imp"), ("stoker", "stoker"), ("snow_spirit", "snow_spirit"),
                    ("ice_golem", "ice_golem")]:
    sheet = f"actors/{actor}.png"
    d = os.path.join(ENEMIES, name)
    move = frames(sheet, "move")
    save(move, d, f"{name}_walk")
    save(frames(sheet, "attack"), d, f"{name}_attack")
    save([silhouette(move[0])] + frames(sheet, "death")[1:], d, f"{name}_death")

# ---------- маг: те же 6 файлов, что ждут сцены (покой 0-1, ходьба 2-3, каст 4-5) ----------
PLAYER = os.path.join(project, "Assets", "Chaarcters", "Player", "Sprites")
idle, walk, cast = (frames("actors/wizard.png", c) for c in ("idle", "walk", "cast"))
for i, im in enumerate([idle[0], idle[1], walk[0], walk[2], cast[0], cast[1]]):
    im.save(os.path.join(PLAYER, f"mage_{i}.png"))
print("враги и маг готовы")

# ---------- зимний вагон из набора: Tiles/winter_pack (старые тайлы друга в Tiles/winter не трогаем) ----------
WP = os.path.join(project, "Assets", "Art", "Tilesets", "Tiles", "winter_pack")
os.makedirs(WP, exist_ok=True)
for clip in ["floor_a", "floor_b", "floor_c", "floor_hazard", "wall", "lower_wall", "corner_left",
             "corner_right", "end_wall", "rail", "panel", "threshold"]:
    frames("tiles/winter.png", clip)[0].save(os.path.join(WP, f"{clip}.png"))
# Окно в зимнем вагоне — из двух клеток: левая и правая половина (имена с «window» нужны RideScenery)
frames("tiles/winter.png", "window")[0].save(os.path.join(WP, "wp_window_l.png"))
frames("tiles/winter.png", "window_open")[0].save(os.path.join(WP, "wp_window_r.png"))
for clip in ["floor_d", "runner_end_left", "runner_pattern", "runner_end_right", "wall_lamp", "wall_panel"]:
    frames("tiles/winter_details.png", clip)[0].save(os.path.join(WP, f"{clip}.png"))
floor_a = frames("tiles/winter.png", "floor_a")[0]
for clip, name in [("ice", "floor_ice"), ("ice_edge_right", "floor_ice_edge"), ("ice_break", "floor_ice_break")]:
    tile = floor_a.copy()  # лёд — наклейка с прозрачными краями, кладём на доски
    tile.alpha_composite(frames("tiles/winter_ice.png", clip)[0])
    tile.save(os.path.join(WP, f"{name}.png"))
wall = frames("tiles/winter.png", "end_wall")[0]
for clip in atlas["tiles/winter_doors.png"]["clips"]:
    tile = wall.copy()
    tile.alpha_composite(frames("tiles/winter_doors.png", clip)[0])
    tile.save(os.path.join(WP, f"door_{clip}.png"))
print("зимний вагон готов")

# ---------- предметы зимнего вагона: те же файлы (ссылки в сцене и генераторе сохраняются) ----------
WPROPS = os.path.join(project, "Assets", "Art", "Props", "winter")
for name, (sheet, clip) in {
    "seat": ("props/common.png", "seat"),
    "crate": ("props/cargo.png", "crate_intact"),
    "crate_broken": ("props/cargo.png", "crate_broken"),
    "barrel": ("props/cargo.png", "barrel"),
    "suitcase": ("props/cargo.png", "suitcase"),
    "table": ("props/luxury.png", "table"),
    "bag": ("props/common.png", "luggage_rack"),
    "ice_shards": ("props/winter.png", "icicle_broken"),
    "icicle": ("props/winter.png", "icicle_intact"),
    "light_switch": ("props/common.png", "light_switch"),
    "speed_lever": ("props/common.png", "speed_lever"),
    "wall_lamp": ("props/common.png", "lamp"),
}.items():
    frames(sheet, clip)[0].save(os.path.join(WPROPS, f"{name}.png"))
print("предметы зимнего вагона готовы")

# ---------- главное меню: анимированный фон (4 атласа × 48 кадров 320×180), логотип, кнопки ----------
MB = os.path.join(project, "Assets", "Resources", "MenuBackdrop")
os.makedirs(MB, exist_ok=True)
for i in range(4):
    Image.open(os.path.join(src, "main_menu", "atlases", f"train_weather_{i}.png")).save(os.path.join(MB, f"train_weather_{i}.png"))
Image.open(os.path.join(src, "main_menu", "ui", "title.png")).save(os.path.join(MB, "title.png"))
MENU = os.path.join(project, "Assets", "Art", "UI", "Menu")  # те же файлы — кнопки меню и паузы подхватят сами
idle_btn = Image.open(os.path.join(src, "main_menu", "ui", "button_idle.png")).convert("RGBA")
idle_btn.save(os.path.join(MENU, "ui_button.png"))
Image.open(os.path.join(src, "main_menu", "ui", "button_focus.png")).convert("RGBA").save(os.path.join(MENU, "ui_button_hover.png"))
Image.open(os.path.join(src, "main_menu", "ui", "button_pressed.png")).convert("RGBA").save(os.path.join(MENU, "ui_button_pressed.png"))
gray = Image.new("RGBA", idle_btn.size)
pi, pg = idle_btn.load(), gray.load()
for y in range(idle_btn.height):
    for x in range(idle_btn.width):
        r, g, b, a = pi[x, y]
        v = (r * 3 + g * 6 + b) // 10 // 2 + 20  # серая и тёмная — «недоступна»
        pg[x, y] = (v, v, v + 6, a)
gray.save(os.path.join(MENU, "ui_button_disabled.png"))
print("меню готово")

# ---------- HUD: нижняя рамка (мана слева, опыт справа, медальон с сердцем), сердце, кристалл маны ----------
UI = os.path.join(project, "Assets", "Art", "UI")
HUD = os.path.join(src, "ui", "hud")
Image.open(os.path.join(HUD, "frame.png")).convert("RGBA").save(os.path.join(UI, "hud_frame.png"))
heart = Image.open(os.path.join(HUD, "heart.png")).convert("RGBA")
heart = heart.crop(heart.getbbox())
heart.save(os.path.join(UI, "hud_heart_big.png"))  # те же файлы — GUID в .meta сохраняются
empty = Image.new("RGBA", heart.size)
ph, pe = heart.load(), empty.load()
for y in range(heart.height):
    for x in range(heart.width):
        r, g, b, a = ph[x, y]
        v = (r * 3 + g * 6 + b) // 10
        pe[x, y] = (v // 3 + 18, v // 4 + 12, v // 4 + 20, a)  # пустое сердце — тёмное, чуть сиреневое
empty.save(os.path.join(UI, "hud_heart_big_empty.png"))
Image.open(os.path.join(HUD, "mana_crystals.png")).convert("RGBA").save(os.path.join(UI, "hud_mana.png"))
print("HUD готов")
