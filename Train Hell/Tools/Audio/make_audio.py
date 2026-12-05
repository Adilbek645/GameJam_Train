"""
Звуки и музыка Train Hell — синтез в стиле 8-бит (квадрат, треугольник, шум), без внешних сэмплов.
  Sfx/   — эффекты (22 кГц, моно)
  Music/ — бесшовные петли: battle (бой), boss (локомотив), menu (выбор заклинания и вагона), +джинглы
Запуск: python make_audio.py <Assets/Resources/Audio>
"""
import os
import sys
import wave
import numpy as np

OUT = sys.argv[1]
SFX_DIR = os.path.join(OUT, "Sfx")
MUS_DIR = os.path.join(OUT, "Music")
os.makedirs(SFX_DIR, exist_ok=True)
os.makedirs(MUS_DIR, exist_ok=True)

SR = 22050
MSR = 32000
rng = np.random.default_rng(7)


# ================= базовые блоки =================
def t_axis(dur, sr=SR):
    return np.arange(int(dur * sr)) / sr


def phase_of(freq, sr=SR):
    """freq — число или массив частот по времени; возвращает фазу 0..1."""
    f = np.broadcast_to(np.asarray(freq, dtype=float), np.shape(freq) if np.ndim(freq) else (1,))
    return np.cumsum(f) / sr % 1.0


def osc(kind, freq, n, sr=SR, duty=0.5):
    f = np.full(n, freq, dtype=float) if np.ndim(freq) == 0 else np.asarray(freq, dtype=float)[:n]
    ph = np.cumsum(f) / sr % 1.0
    if kind == "square":
        return np.where(ph < duty, 1.0, -1.0)
    if kind == "tri":
        return 4 * np.abs(ph - 0.5) - 1
    if kind == "saw":
        return 2 * ph - 1
    return np.sin(2 * np.pi * ph)


def noise(n, color="white"):
    x = rng.uniform(-1, 1, n)
    if color == "brown":
        x = np.cumsum(x)
        x -= np.convolve(x, np.ones(400) / 400, mode="same")
        x /= np.max(np.abs(x)) + 1e-9
    return x


def sweep(f0, f1, n, curve=1.0):
    k = np.linspace(0, 1, n) ** curve
    return f0 * (f1 / f0) ** k if f0 > 0 and f1 > 0 else f0 + (f1 - f0) * k


def env(n, a=0.005, d=0.0, s=1.0, r=0.05, sr=SR):
    """ADSR на n отсчётов: атака, спад до s, удержание, затухание r в конце."""
    e = np.ones(n) * s
    na, nd, nr = int(a * sr), int(d * sr), int(r * sr)
    na = min(na, n)
    if na > 0:
        e[:na] = np.linspace(0, 1, na)
    if nd > 0 and na < n:
        m = min(nd, n - na)
        e[na:na + m] = np.linspace(1, s, m)
    if nr > 0:
        m = min(nr, n)
        e[n - m:] *= np.linspace(1, 0, m)
    return e


def decay(n, k=6.0):
    return np.exp(-k * np.linspace(0, 1, n))


def lowpass(x, cutoff, sr=SR):
    """Однополюсный фильтр; cutoff — число или массив по времени."""
    c = np.full(len(x), cutoff, dtype=float) if np.ndim(cutoff) == 0 else np.asarray(cutoff, dtype=float)
    a = 1 - np.exp(-2 * np.pi * c / sr)
    y = np.zeros_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc += a[i] * (x[i] - acc)
        y[i] = acc
    return y


def highpass(x, cutoff, sr=SR):
    return x - lowpass(x, cutoff, sr)


def crush(x, bits=6):
    q = 2 ** (bits - 1)
    return np.round(x * q) / q


def pad(x, dur, sr=SR):
    n = int(dur * sr)
    return np.concatenate([x, np.zeros(max(0, n - len(x)))])[:max(n, len(x))]


def mix(*parts):
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts:
        out[:len(p)] += p
    return out


def at(x, delay, sr=SR):
    return np.concatenate([np.zeros(int(delay * sr)), x])


def write(path, x, sr=SR, peak=0.9):
    x = np.asarray(x, dtype=float)
    m = np.max(np.abs(x)) + 1e-9
    x = np.tanh(x / m * 1.2) / np.tanh(1.2) * peak  # мягкое ограничение
    data = (x * 32767).astype(np.int16)
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes(data.tobytes())


def sfx(name, x, peak=0.9):
    # Короткие щелчки на краях убираем
    n = min(len(x), 64)
    x = np.array(x, dtype=float)
    x[:n] *= np.linspace(0, 1, n)
    x[-n:] *= np.linspace(1, 0, n)
    write(os.path.join(SFX_DIR, name + ".wav"), x, SR, peak)


def note_hz(name):
    names = {"C": 0, "C#": 1, "Db": 1, "D": 2, "D#": 3, "Eb": 3, "E": 4, "F": 5, "F#": 6, "Gb": 6,
             "G": 7, "G#": 8, "Ab": 8, "A": 9, "A#": 10, "Bb": 10, "B": 11}
    pitch, octave = name[:-1], int(name[-1])
    midi = 12 * (octave + 1) + names[pitch]
    return 440.0 * 2 ** ((midi - 69) / 12)


def tone(kind, f, dur, duty=0.5, a=0.003, r=0.04, sr=SR):
    n = int(dur * sr)
    return osc(kind, f, n, sr, duty) * env(n, a=a, r=r, sr=sr)


# ================= ЭФФЕКТЫ =================
def make_sfx():
    # ---- заклинания мага ----
    n = int(0.13 * SR)
    holy = osc("square", sweep(1100, 1900, n, 0.6), n, duty=0.25) * decay(n, 5) * 0.5
    holy += osc("sine", 2600, n) * decay(n, 9) * 0.3
    sfx("cast_holy", holy, 0.55)

    n = int(0.2 * SR)
    fire = lowpass(noise(n), sweep(3500, 600, n)) * decay(n, 4) * 1.2
    fire += osc("square", sweep(320, 120, n), n, duty=0.5) * decay(n, 7) * 0.35
    sfx("cast_fire", fire, 0.6)

    n = int(0.16 * SR)
    ice = (osc("sine", sweep(2100, 1500, n), n) + osc("sine", sweep(2150, 1530, n), n)) * decay(n, 5) * 0.4
    ice += highpass(noise(n), 3000) * decay(n, 25) * 0.4
    sfx("cast_ice", ice, 0.5)

    n = int(0.14 * SR)
    jitter = 900 + rng.uniform(-400, 400, n // 200 + 1).repeat(200)[:n]
    zapc = osc("square", jitter, n, duty=0.3) * 0.5 + crush(noise(n), 3) * 0.5
    sfx("cast_lightning", zapc * decay(n, 5), 0.55)

    n = int(0.28 * SR)
    wind = highpass(lowpass(noise(n), sweep(800, 4000, n)), 400) * env(n, a=0.06, r=0.15) * 1.5
    sfx("cast_wind", wind, 0.5)

    # ---- враги ----
    n = int(0.08 * SR)
    hit = lowpass(noise(n), 1800) * decay(n, 8) + osc("square", sweep(200, 80, n), n) * decay(n, 10) * 0.6
    sfx("enemy_hit", hit, 0.6)

    n = int(0.3 * SR)
    death = crush(lowpass(noise(n), sweep(5000, 400, n)), 5) * decay(n, 5)
    death += osc("square", sweep(420, 55, n, 0.7), n, duty=0.5) * decay(n, 4) * 0.5
    sfx("enemy_death", death, 0.7)

    n = int(0.09 * SR)
    shoot = osc("square", sweep(700, 380, n), n, duty=0.5) * decay(n, 6) * 0.6
    sfx("enemy_shoot", shoot, 0.35)

    n = int(0.32 * SR)
    windup = osc("tri", sweep(180, 560, n, 1.5), n) * env(n, a=0.05, r=0.04) * 0.6
    sfx("enemy_windup", windup, 0.3)

    n = int(0.22 * SR)
    dash = highpass(lowpass(noise(n), sweep(5000, 900, n)), 300) * env(n, a=0.01, r=0.12) * 1.4
    sfx("enemy_dash", dash, 0.45)

    n = int(1.0 * SR)
    vib = 75 + 8 * np.sin(2 * np.pi * 7 * t_axis(1.0))
    roar = osc("saw", vib, n) * 0.6 + lowpass(noise(n), 900) * 0.8
    sfx("boss_phase", crush(roar * env(n, a=0.08, r=0.4), 6), 0.8)

    # ---- маг ----
    n = int(0.28 * SR)
    hurt = osc("square", sweep(560, 140, n), n, duty=0.5) * decay(n, 4) * 0.6 + crush(noise(n), 4) * decay(n, 10) * 0.5
    sfx("player_hurt", hurt, 0.8)

    death = mix(*[at(tone("square", note_hz(nm), 0.16, duty=0.5, r=0.05), i * 0.13)
                  for i, nm in enumerate(["E5", "C5", "A4", "F4", "D4"])])
    death = mix(death, at(lowpass(noise(int(0.6 * SR)), 1200) * decay(int(0.6 * SR), 4) * 0.5, 0.55))
    sfx("player_death", death, 0.7)

    blip = tone("square", 150, 0.05, duty=0.5, r=0.02)
    sfx("mana_empty", mix(blip, at(blip, 0.07)), 0.4)

    n = int(0.07 * SR)
    pick = osc("square", sweep(1000, 1500, n), n, duty=0.25) * decay(n, 4) * 0.5
    sfx("pickup_xp", pick, 0.35)

    up = mix(*[at(tone("square", note_hz(nm), 0.12, duty=0.25, r=0.04), i * 0.07)
               for i, nm in enumerate(["C5", "E5", "G5", "C6", "E6"])])
    up = mix(up, at(osc("sine", 2093, int(0.5 * SR)) * decay(int(0.5 * SR), 5) * 0.4, 0.3))
    sfx("level_up", up, 0.7)

    n = int(0.22 * SR)
    grab = osc("sine", sweep(300, 900, n) + 30 * np.sin(2 * np.pi * 25 * t_axis(0.22)), n) * env(n, a=0.02, r=0.08) * 0.6
    sfx("tk_grab", grab, 0.45)
    n = int(0.2 * SR)
    sfx("tk_throw", highpass(lowpass(noise(n), sweep(6000, 800, n)), 300) * env(n, a=0.005, r=0.1) * 1.3, 0.55)
    n = int(0.3 * SR)
    barrier = (osc("sine", 880, n) + osc("sine", 1320, n) * 0.6 + osc("sine", 1760, n) * 0.3) * decay(n, 5) * 0.5
    sfx("barrier", barrier, 0.45)

    # ---- реакции и окружение ----
    n = int(0.8 * SR)
    expl = lowpass(noise(n), sweep(6000, 150, n, 0.5)) * decay(n, 4) * 1.6
    expl += osc("sine", sweep(110, 35, n), n) * decay(n, 5) * 1.2
    sfx("explosion", crush(expl, 7), 0.95)

    n = int(0.25 * SR)
    react = osc("square", sweep(500, 1400, n, 0.5), n, duty=0.25) * decay(n, 5) * 0.4 + lowpass(noise(n), 3000) * decay(n, 12) * 0.5
    sfx("reaction", react, 0.6)

    n = int(1.6 * SR)
    hiss = highpass(noise(n), 2500) * env(n, a=0.04, d=0.3, s=0.7, r=0.5) * 1.2
    hiss *= 1 + 0.15 * np.sin(2 * np.pi * 9 * t_axis(1.6))
    sfx("steam", hiss, 0.6)

    n = int(0.7 * SR)
    sput = highpass(noise(n), 2000) * (0.5 + 0.5 * (np.sin(2 * np.pi * 14 * t_axis(0.7)) > 0)) * env(n, a=0.02, r=0.1)
    sfx("valve_warn", sput, 0.4)

    n = int(0.55 * SR)
    buzz = osc("square", 110, n, duty=0.4) * 0.5 + crush(noise(n), 2) * 0.5
    buzz *= (0.55 + 0.45 * (np.sin(2 * np.pi * 47 * t_axis(0.55)) > 0)) * env(n, a=0.005, r=0.15)
    sfx("zap", buzz, 0.6)

    n = int(0.45 * SR)
    crackle = np.zeros(n)
    for _ in range(14):
        p = rng.integers(0, n - 300)
        crackle[p:p + 200] += highpass(noise(200), 3000) * decay(200, 8)
    shimmer = osc("sine", sweep(2600, 1700, n), n) * decay(n, 4) * 0.35
    sfx("freeze", crackle * 0.9 + shimmer, 0.55)

    n = int(0.3 * SR)
    glass = highpass(noise(n), 4000) * decay(n, 9) + sum(osc("sine", f, n) * decay(n, 10) * 0.2 for f in (3100, 4300, 5200))
    sfx("shatter", glass, 0.55)

    n = int(0.55 * SR)
    sizzle = highpass(noise(n), 3500) * env(n, a=0.01, r=0.3) * (0.7 + 0.3 * rng.uniform(0, 1, n))
    sfx("sizzle", sizzle, 0.45)

    n = int(0.6 * SR)
    whoomph = lowpass(noise(n), sweep(200, 3000, n, 0.5)) * env(n, a=0.12, r=0.3) * 1.6
    whoomph += osc("sine", sweep(60, 120, n), n) * env(n, a=0.1, r=0.3) * 0.6
    sfx("ignite", whoomph, 0.7)

    n = int(0.22 * SR)
    wood = lowpass(highpass(noise(n), 500), 2500) * decay(n, 10) * 1.2
    wood = mix(wood, at(lowpass(noise(int(0.06 * SR)), 900) * decay(int(0.06 * SR), 8), 0.05))
    sfx("prop_break", wood, 0.6)

    # ---- поезд ----
    n = int(0.07 * SR)
    clack = lowpass(noise(n), 700) * decay(n, 12) * 0.8 + osc("sine", 95, n) * decay(n, 9) * 0.8
    sfx("clack", clack, 0.5)

    n = int(0.35 * SR)
    metal = sum(osc("sine", f, n) * decay(n, k) * 0.3 for f, k in ((523, 7), (1187, 9), (1740, 11), (2630, 13)))
    metal += lowpass(noise(n), 3000) * decay(n, 20) * 0.6
    sfx("coupling", metal, 0.6)

    n = int(1.3 * SR)
    t = t_axis(1.3)
    breath = highpass(noise(n), 1500) * 0.25
    chord = sum(osc("sine", f * (1 + 0.004 * np.sin(2 * np.pi * 5 * t)), n) for f in (466, 554, 698)) / 3
    sfx("whistle", (chord + breath) * env(n, a=0.12, d=0.2, s=0.85, r=0.35), 0.6)

    n = int(0.16 * SR)
    stamp = lowpass(noise(n), 900) * decay(n, 10) + osc("square", sweep(160, 70, n), n) * decay(n, 12) * 0.5
    sfx("stamp", stamp, 0.6)

    n = int(0.45 * SR)
    door = lowpass(noise(n), sweep(400, 2000, n)) * env(n, a=0.05, r=0.1) * 0.8
    door = mix(door, at(osc("square", 90, int(0.08 * SR)) * decay(int(0.08 * SR), 8), 0.36))
    sfx("door_open", door, 0.55)

    # ---- интерфейс ----
    sfx("ui_move", tone("square", 820, 0.035, duty=0.25, r=0.015), 0.3)
    sfx("ui_confirm", mix(tone("square", 700, 0.06, duty=0.25, r=0.02), at(tone("square", 1050, 0.09, duty=0.25, r=0.04), 0.05)), 0.4)
    n = int(0.3 * SR)
    sfx("ui_open", highpass(lowpass(noise(n), sweep(600, 5000, n)), 300) * env(n, a=0.05, r=0.15) + osc("sine", 1568, n) * decay(n, 6) * 0.3, 0.45)
    chord = mix(*[tone("square", note_hz(nm), 0.4, duty=0.25, r=0.3) * 0.4 for nm in ("C5", "E5", "G5")])
    sfx("card_pick", mix(chord, osc("sine", 2093, int(0.4 * SR)) * decay(int(0.4 * SR), 6) * 0.3), 0.55)

    # ---- игровые события ----
    sfx("wave_start", mix(tone("square", note_hz("A4"), 0.14, duty=0.5, r=0.05), at(tone("square", note_hz("E5"), 0.3, duty=0.5, r=0.2), 0.14)), 0.5)
    jingle = [("C5", 0.1), ("E5", 0.1), ("G5", 0.1), ("C6", 0.35)]
    sfx("wagon_clear", seq(jingle, "square", 0.25), 0.6)
    fanfare = [("G4", 0.12), ("C5", 0.12), ("E5", 0.12), ("G5", 0.3), ("E5", 0.12), ("G5", 0.12), ("C6", 0.8)]
    sfx("victory", mix(seq(fanfare, "square", 0.5), seq([("C3", 0.36), ("G3", 0.42), ("C3", 1.0)], "tri", 0.5) * 0.7), 0.7)
    over = [("A4", 0.22), ("G4", 0.22), ("E4", 0.22), ("C4", 0.25), ("A3", 0.9)]
    sfx("game_over", mix(seq(over, "square", 0.5), seq([("A2", 0.66), ("E2", 0.25), ("A2", 0.9)], "tri", 0.5) * 0.8), 0.7)

    # ---- гул поезда (бесшовная петля 4 с) ----
    dur = 4.0
    n = int(dur * SR)
    m = int(0.5 * SR)
    raw = lowpass(noise(n + m, "brown"), 160) * 0.9
    # Бесшовность: начало петли плавно смешано с продолжением после её конца
    rum = raw[:n].copy()
    rum[:m] = raw[:m] * np.linspace(0, 1, m) + raw[n:n + m] * np.linspace(1, 0, m)
    rum *= 1 + 0.12 * np.sin(2 * np.pi * 2 * t_axis(dur))  # мягкое «дыхание», целое число периодов в петле
    write(os.path.join(SFX_DIR, "train_rumble.wav"), rum, SR, 0.5)


def seq(notes, kind, duty, sr=SR):
    parts, tpos = [], 0.0
    for nm, d in notes:
        parts.append(at(tone(kind, note_hz(nm), d * 0.95, duty=duty, r=min(0.08, d * 0.5), sr=sr), tpos, sr))
        tpos += d
    return mix(*parts)


# ================= МУЗЫКА =================
CHORDS = {
    "Am": ["A", "C", "E"], "F": ["F", "A", "C"], "C": ["C", "E", "G"], "G": ["G", "B", "D"],
    "Dm": ["D", "F", "A"], "E": ["E", "G#", "B"], "Bb": ["Bb", "D", "F"], "A": ["A", "C#", "E"],
}


def render_song(bpm, bars, chords, melody, sr=MSR, style="battle"):
    beat = 60.0 / bpm
    bar = beat * 4
    total = bar * bars
    n = int(round(total * sr))
    out = np.zeros(n)

    def place(sig, start):
        # Петля: то, что вылезает за конец (эхо, хвосты нот), продолжается с начала — стык без щелчка
        i = int(round(start * sr)) % n
        m = min(len(sig), n - i)
        out[i:i + m] += sig[:m]
        if len(sig) > m:
            out[:len(sig) - m] += sig[m:]

    s16 = beat / 4
    for b in range(bars):
        ch = CHORDS[chords[b]]
        t0 = b * bar
        root = ch[0]
        # ---- бас ----
        if style == "menu":
            for k in range(2):
                place(tone("tri", note_hz(root + "2"), beat * 1.9, r=0.1, sr=sr) * 0.55, t0 + k * beat * 2)
        else:
            pattern = [0, 0, 1, 0, 0, 0, 1, 0] if style == "battle" else [0, 1, 0, 1, 0, 1, 0, 1]
            for k, octv in enumerate(pattern):
                place(tone("square", note_hz(root + ("3" if octv else "2")), beat * 0.45, duty=0.125, r=0.03, sr=sr) * 0.32, t0 + k * beat / 2)
        # ---- арпеджио ----
        arp_oct = "4" if style != "menu" else "5"
        steps = 16 if style != "menu" else 8
        for k in range(steps):
            nm = ch[[0, 1, 2, 1][k % 4]] + arp_oct
            dur = s16 * 0.8 if steps == 16 else beat * 0.45
            vol = 0.09 if style != "menu" else 0.11
            kind = "square" if style != "menu" else "tri"
            place(tone(kind, note_hz(nm), dur, duty=0.25, r=0.02, sr=sr) * vol, t0 + k * (bar / steps))
        # ---- барабаны ----
        if style != "menu":
            for k in range(8):
                tt = t0 + k * beat / 2
                if k in (0, 4) or (style == "boss" and k in (3, 6)):
                    kn = int(0.12 * sr)
                    kick = osc("sine", sweep(150, 45, kn), kn, sr) * decay(kn, 6)
                    place(kick * 0.55, tt)
                if k in (2, 6):
                    sn = int(0.12 * sr)
                    place(highpass(noise(sn), 1200, sr) * decay(sn, 9) * 0.28, tt)
                hn = int(0.03 * sr)
                place(highpass(noise(hn), 6000, sr) * decay(hn, 10) * (0.1 if k % 2 else 0.06), tt)
        else:
            # Мягкое «чух-чух» поезда вместо барабанов
            for k in range(4):
                hn = int(0.06 * sr)
                place(lowpass(noise(hn), 2500, sr) * decay(hn, 7) * (0.09 if k % 2 == 0 else 0.05), t0 + k * beat)
                place(lowpass(noise(hn), 2500, sr) * decay(hn, 7) * 0.035, t0 + k * beat + beat * 0.5)

    # ---- мелодия ----
    pos = 0.0
    eighth = beat / 2
    for nm, ln in melody:
        d = ln * eighth
        if nm != "-":
            kind = "square" if style != "menu" else "tri"
            duty = 0.5 if style == "battle" else 0.25
            vib = 0
            sig = tone(kind, note_hz(nm), d * 0.92, duty=duty, a=0.004, r=min(0.06, d * 0.4), sr=sr)
            place(sig * (0.2 if style != "menu" else 0.3), pos)
            # эхо-отражение — объём без реверба
            place(sig * (0.06 if style != "menu" else 0.1), pos + eighth * 1.5)
        pos += d
    return out


def make_music():
    battle_chords = ["Am", "Am", "F", "F", "C", "C", "G", "G", "Am", "Am", "F", "F", "Dm", "Dm", "E", "E"]
    battle_mel = [
        ("A4", 2), ("C5", 1), ("E5", 1), ("D5", 2), ("C5", 2),
        ("B4", 2), ("C5", 2), ("A4", 4),
        ("A4", 2), ("C5", 1), ("F5", 1), ("E5", 2), ("C5", 2),
        ("D5", 2), ("C5", 2), ("A4", 4),
        ("G4", 2), ("C5", 1), ("E5", 1), ("G5", 2), ("E5", 2),
        ("F5", 2), ("E5", 2), ("C5", 4),
        ("D5", 2), ("B4", 1), ("D5", 1), ("G5", 2), ("F5", 2),
        ("E5", 2), ("D5", 2), ("B4", 4),
        ("E5", 1), ("E5", 1), ("A5", 2), ("G5", 1), ("E5", 1), ("C5", 2),
        ("D5", 2), ("E5", 2), ("A4", 4),
        ("F5", 1), ("F5", 1), ("A5", 2), ("G5", 1), ("F5", 1), ("C5", 2),
        ("D5", 2), ("C5", 2), ("A4", 4),
        ("D5", 2), ("F5", 2), ("A5", 2), ("F5", 2),
        ("G5", 2), ("F5", 2), ("D5", 4),
        ("E5", 2), ("G#5", 2), ("B5", 2), ("G#5", 2),
        ("A5", 2), ("G#5", 2), ("E5", 4),
    ]
    song = render_song(144, 16, battle_chords, battle_mel, style="battle")
    write(os.path.join(MUS_DIR, "music_battle.wav"), song, MSR, 0.75)

    boss_chords = ["Dm", "Dm", "Bb", "Bb", "C", "C", "A", "A"] * 2
    phrase = [
        ("D5", 1), ("D5", 1), ("F5", 1), ("D5", 1), ("A5", 2), ("G5", 1), ("F5", 1),
        ("E5", 2), ("F5", 1), ("E5", 1), ("D5", 4),
        ("D5", 1), ("D5", 1), ("F5", 1), ("D5", 1), ("Bb5", 2), ("A5", 1), ("G5", 1),
        ("F5", 2), ("G5", 1), ("F5", 1), ("D5", 4),
        ("E5", 1), ("E5", 1), ("G5", 1), ("E5", 1), ("C6", 2), ("Bb5", 1), ("A5", 1),
        ("G5", 2), ("A5", 1), ("G5", 1), ("E5", 4),
        ("C#5", 1), ("E5", 1), ("A5", 1), ("E5", 1), ("C#6", 2), ("A5", 2),
        ("G5", 2), ("E5", 2), ("C#5", 2), ("A4", 2),
    ]
    song = render_song(168, 16, boss_chords, phrase * 2, style="boss")
    write(os.path.join(MUS_DIR, "music_boss.wav"), song, MSR, 0.8)

    menu_chords = ["Am", "F", "C", "G", "Am", "F", "C", "G"]
    menu_mel = [
        ("E5", 4), ("C5", 2), ("D5", 2),
        ("C5", 4), ("A4", 4),
        ("G4", 2), ("C5", 2), ("E5", 2), ("D5", 2),
        ("D5", 8),
        ("E5", 2), ("A5", 2), ("G5", 2), ("E5", 2),
        ("F5", 4), ("E5", 2), ("C5", 2),
        ("D5", 2), ("E5", 2), ("G5", 2), ("E5", 2),
        ("D5", 6), ("B4", 2),
    ]
    song = render_song(92, 8, menu_chords, menu_mel, style="menu")
    write(os.path.join(MUS_DIR, "music_menu.wav"), song, MSR, 0.65)


make_sfx()
make_music()
print("ok")
