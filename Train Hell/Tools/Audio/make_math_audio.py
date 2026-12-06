"""
Звуки «цифрового» поезда: выстрел квадрата, отскок, сундуки и фанфара мифического улучшения.
Синтез теми же блоками, что и make_audio.py (8-бит: квадрат, треугольник, шум).
Запуск: python make_math_audio.py <Assets/Resources/Audio>
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
src = open(os.path.join(HERE, "make_audio.py"), encoding="utf-8").read()
# Берём только общие блоки (до раздела эффектов), чтобы не пересобирать старые звуки
exec(src.split("# ================= ЭФФЕКТЫ")[0])


def arp(notes, step, kind="square", duty=0.25, tail=0.08, vol=1.0):
    parts = []
    for i, n in enumerate(notes):
        f = note_hz(n) if isinstance(n, str) else n
        parts.append(at(tone(kind, f, step + tail, duty=duty, r=tail) * vol, i * step))
    return mix(*parts)


def make():
    # ---- выстрел квадрата: короткий «блип» вниз ----
    n = int(0.07 * SR)
    shot = osc("square", sweep(1500, 700, n, 0.7), n, duty=0.5) * decay(n, 7) * 0.5
    shot += osc("tri", sweep(900, 400, n), n) * decay(n, 5) * 0.4
    sfx("shoot", crush(shot, 5), 0.5)

    # ---- отскок |x| ----
    n = int(0.06 * SR)
    b = osc("square", sweep(500, 1400, n, 0.5), n, duty=0.125) * decay(n, 6)
    sfx("bounce", b, 0.45)

    # ---- сундук появился: падение и стук ----
    n = int(0.25 * SR)
    fall = osc("tri", sweep(1200, 300, n, 0.6), n) * decay(n, 3) * 0.4
    thud = lowpass(noise(int(0.12 * SR)), 900) * decay(int(0.12 * SR), 8)
    sfx("chest_appear", mix(fall, at(thud, 0.16)), 0.6)

    # ---- редкий сундук появился: то же + звон ----
    bell = arp(["E6", "B6", "E7"], 0.06, "sine", tail=0.25, vol=0.5)
    sfx("chest_appear_rare", mix(fall, at(thud, 0.16), at(bell, 0.2)), 0.65)

    # ---- сундук открылся: щелчок замка и восходящее арпеджио ----
    click = osc("square", 2400, int(0.02 * SR), duty=0.5) * decay(int(0.02 * SR), 5) * 0.6
    up = arp(["C5", "E5", "G5", "C6"], 0.055, "square", 0.25, tail=0.12, vol=0.6)
    sparkle = arp(["G6", "C7"], 0.05, "sine", tail=0.2, vol=0.35)
    sfx("chest_open", mix(click, at(up, 0.04), at(sparkle, 0.26)), 0.7)

    # ---- МИФИЧЕСКОЕ: гул, восходящий вихрь, аккорд-хор и колокола (≈2.6 c) ----
    rise_n = int(0.9 * SR)
    rise = osc("saw", sweep(110, 880, rise_n, 1.6), rise_n) * env(rise_n, a=0.3, r=0.05) * 0.25
    rise += lowpass(noise(rise_n), 2500) * np.linspace(0, 1, rise_n) ** 2 * 0.25
    swirl = arp(["C5", "E5", "G5", "B5", "D6", "E6", "G6", "B6", "D7"], 0.07, "square", 0.125, tail=0.06, vol=0.35)
    # «Хор» — аккорд Cmaj9 из слегка расстроенных пил и треугольников
    chord_n = int(1.6 * SR)
    chord = np.zeros(chord_n)
    for nn in ["C4", "G4", "C5", "E5", "G5", "B5", "D6"]:
        f = note_hz(nn)
        for det in (-0.004, 0.0, 0.004):
            chord += osc("tri", f * (1 + det), chord_n) * 0.08
        chord += osc("saw", f, chord_n) * 0.025
    chord *= env(chord_n, a=0.04, d=0.5, s=0.6, r=0.6)
    chord = lowpass(chord, 5000)
    boom_n = int(0.5 * SR)
    boom = osc("sine", sweep(120, 40, boom_n), boom_n) * decay(boom_n, 5) * 0.9
    boom += lowpass(noise(boom_n), 600) * decay(boom_n, 9) * 0.5
    bells = arp(["C7", "G7", "E7", "C8"], 0.11, "sine", tail=0.6, vol=0.35)
    mythic = mix(rise, at(swirl, 0.25), at(boom, 0.9), at(chord, 0.9), at(bells, 1.05))
    sfx("mythic", mythic, 0.85)

    # ---- КРИТ (n!): звонкий металлический «дзынь» + хруст ----
    n = int(0.28 * SR)
    ping = osc("square", sweep(2600, 1800, n, 0.5), n, duty=0.125) * decay(n, 7) * 0.5
    ping += osc("sine", 3900, n) * decay(n, 10) * 0.35
    crack = highpass(noise(int(0.05 * SR)), 2500) * decay(int(0.05 * SR), 6) * 0.8
    sfx("crit", mix(crack, ping), 0.75)

    # ---- усиленный выстрел (mod 3): глухой удар с подъёмом ----
    n = int(0.12 * SR)
    pw = osc("square", sweep(300, 900, n, 0.6), n, duty=0.5) * decay(n, 5) * 0.6
    pw += lowpass(noise(n), 1200) * decay(n, 9) * 0.5
    sfx("power_shot", crush(pw, 5), 0.6)

    # ---- попадание усиленной пули: плотный «бум» и звон ----
    n = int(0.22 * SR)
    ph = osc("sine", sweep(180, 60, n), n) * decay(n, 6) * 0.9
    ph += osc("tri", note_hz("E6"), n) * decay(n, 8) * 0.3
    sfx("power_hit", ph, 0.7)

    # ---- деление пули (÷2, фрактал): короткий щелчок-раздвоение ----
    n = int(0.05 * SR)
    sp = mix(osc("square", 1700, n, duty=0.25) * decay(n, 8) * 0.4, at(osc("square", 2300, n, duty=0.25) * decay(n, 8) * 0.3, 0.02))
    sfx("split", sp, 0.4)

    # ---- разрыв на пули (∂): хлопок ----
    n = int(0.16 * SR)
    bu = lowpass(noise(n), 3000) * decay(n, 7) * 0.7 + osc("square", sweep(900, 300, n), n, duty=0.5) * decay(n, 9) * 0.3
    sfx("burst", bu, 0.6)


make()
print("ok")
